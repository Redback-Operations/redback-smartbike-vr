#!/bin/bash
# Run from a clean, closed Unity project. All evidence stays outside Assets.
set -eu
project=$(cd "$(dirname "$0")/../../.." && pwd)
editor=${UNITY_EDITOR:-/Applications/Unity/Hub/Editor/2022.3.22f1/Unity.app/Contents/MacOS/Unity}
broker=${MOSQUITTO:-$(command -v mosquitto || echo "$(brew --prefix mosquitto)/sbin/mosquitto")}
test -x "$editor" && test -x "$broker" || { echo "Check UNITY_EDITOR and MOSQUITTO"; exit 1; }
lab=$(mktemp -d "${TMPDIR:-/tmp}/pr156.XXXXXX")
echo "Evidence in $lab"
printf 'listener 1883 127.0.0.1\nallow_anonymous true\npersistence false\n' > "$lab/local.conf"
pid=
stop_broker() {
    if [ -n "$pid" ]; then
        kill "$pid" 2>/dev/null || true
        wait "$pid" || true
        pid=
    fi
}
trap stop_broker EXIT
start_broker() {
    "$broker" -c "$lab/local.conf" -v >> "$lab/broker.log" 2>&1 &
    pid=$!
    sleep 1
    kill -0 "$pid" 2>/dev/null || { cat "$lab/broker.log"; exit 1; }
}
start_broker
REDBACK_LOCAL_MQTT=1 "$editor" -batchmode -nographics -projectPath "$project" \
    -runTests -testPlatform EditMode -testFilter 'BikeTelemetryTests;MqttMovementIntegrationTests' \
    -testResults "$lab/results.xml" -logFile "$lab/unity.log" &
runner=$!
while kill -0 "$runner" 2>/dev/null; do
    if grep -q '^PR156 awaiting local broker restart' "$lab/unity.log" 2>/dev/null; then
        stop_broker
        sleep 0.5
        start_broker
        break
    fi
    sleep 0.2
done
wait "$runner"
python3 - "$lab/results.xml" <<'PY'
import sys
import xml.etree.ElementTree as ET
root = ET.parse(sys.argv[1]).getroot()
print({k: root.get(k) for k in ('result', 'passed', 'failed', 'skipped')})
for name in ('LoopbackRealisticMovementAndRecovery', 'CitySceneSelectsRealisticMover'):
    if root.find(f".//test-case[@name='{name}'][@result='Passed']") is None:
        sys.exit(f'{name} did not pass')
PY
# One initial SUBSCRIBE and one restoration, despite repeated registrations.
requests=$(grep -c 'Received SUBSCRIBE from' "$lab/broker.log" || true)
if [ "$requests" != 2 ]; then
    echo "Expected two SUBSCRIBE packets across both connections, got $requests"
    exit 1
fi
releases=$(grep -c 'Received UNSUBSCRIBE from' "$lab/broker.log" || true)
if [ "$releases" != 1 ]; then
    echo "Expected one final UNSUBSCRIBE packet, got $releases"
    exit 1
fi
echo "Broker verified one initial subscription, one restoration and one final unsubscribe."
