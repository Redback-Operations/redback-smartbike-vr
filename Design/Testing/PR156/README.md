# MQTT regression checks for PR #156 and PR #163

Use this folder to reproduce the publisher, transport and movement checks separately. [Results and acceptance criteria](TEST_RESULTS.md) distinguish each layer. [PR description](PR_DESCRIPTION.md) is a local draft for the existing PR.

## Provenance and scope

Gavin Nguyen's [#155](https://github.com/Redback-Operations/redback-smartbike-vr/pull/155) supplied live player input and reconnect handling. Dan (`trandang672002`) committed [#156](https://github.com/Redback-Operations/redback-smartbike-vr/pull/156) on the Sprint task shared with Aminah. That change extended SpeedListener topic handling, partial controls and cleanup. To inspect it without changing branches, run `git diff 2fc913a 880d0af -- Assets/Scripts/MQTT/SpeedListener.cs`.

Aminah's enhancements in [#163](https://github.com/Redback-Operations/redback-smartbike-vr/pull/163) include the shared [telemetry contract](../../../MQTT_TELEMETRY.md), limits and per-channel expiry. Aminah supplied the requirements, requested the execution evidence and approved this testing plan. The supplied starter pack credits ChatGPT for the guide and templates. Codex assisted with the implementation, adapted the replay, wrote tests and documentation, and executed the checks recorded here. No independent hands-on run by Aminah is claimed.

CityScene spawns Player_New. NetworkPlayer.FixedUpdateNetwork calls PlayerController.Tick for the local authority. MQTTInput reads BikeTelemetry and supplies the target in m/s with a forward factor of one or zero. The prefab overrides player preferences and selects RealisticBikeController. Its motor and brake torque change physical velocity over time. SpeedListener mirrors the live player's speed. Testing only its standalone transform path misses this behaviour.

## Offline commands

Run from the repository root with Python 3.10 or later. These commands need no broker.

```sh
P=Design/Testing/PR156
python3 -B -m unittest discover -s "$P" -p test_replay.py -v
python3 -B "$P/replay.py" --dry-run
```

## Unity and real local broker

On macOS use Unity 2022.3.22f1 and Mosquitto with its CLI clients (`brew install mosquitto` if missing). Use a closed, disposable project copy with a clean Editor session. Leave TCP 1883 free. Do not start a service. Run from the project root.

```sh
bash Design/Testing/PR156/run_unity.sh
```

The runner starts an anonymous, nonpersistent broker bound to 127.0.0.1 only. It stops and restarts its own process when the rig signals readiness. It prints an evidence directory with results.xml, broker.log and unity.log. Override UNITY_EDITOR or MOSQUITTO with an absolute executable path if needed. The network test requires the runner's opt-in flag. Normal Edit Mode runs skip it. The scene check loads CityScene additively in Edit Mode. The rig uses a clean Mqtt component without calling Start, so it never reads saved connection settings. It drives Update during reconnect and Tick during movement. A synthetic rigidbody velocity exercises the brake branch. No Fusion session or road simulation runs here.

## Manual CityScene procedure

1. Stop the automated runner. In a fresh terminal create a dedicated lab broker. If binding fails, stop here. Do not use an unknown existing listener.

```sh
lab=$(mktemp -d)
printf 'listener 1883 127.0.0.1\nallow_anonymous true\npersistence false\n' > "$lab/local.conf"
"$(brew --prefix mosquitto)/sbin/mosquitto" -c "$lab/local.conf" -v
```

2. In another terminal monitor both the correct and wrong IDs. Use a clean CLI configuration.

```sh
lab=$(mktemp -d)
HOME="$lab" XDG_CONFIG_HOME="$lab" mosquitto_sub -h 127.0.0.1 -p 1883 -t 'bike/+/#' -v
```

3. Use a disposable Unity project and isolated user settings. Before Play, inspect MQTT → Host Settings and all auto-connecting scene and prefab Mqtt instances. Ensure the only broker is 127.0.0.1 on 1883 and both saved and serialized credentials are empty. Blank preferences can fall back to serialized values. Confirm ID 000001, 30 m/s maximum and 3 s timeout. Disable competing publishers. Keep overrides out of Git.
4. Use the team's approved test Fusion session and loading workflow. Confirm CityScene has a locally controlled Player_New with the Realistic mover and a complete wheel rig. Confirm speed and control subscriptions in broker output. Record the starting position, rotation, target speed, wheel torque and Console state.
5. From the repository root run `python3 -B Design/Testing/PR156/replay.py --run`. Type YES once ready. Record the Game view and Inspector. G01–G09 correspond to guide T01–T09. Messages are spaced by approximately 0.5 seconds to avoid a human pause expiring speed during steering. Verify timing from the JSONL file in ~/redback-mqtt-lab. Ctrl+C requests neutral cleanup. If delivery fails, stop Play Mode.
6. For the remaining cases use the table in TEST_RESULTS.md. In a fresh terminal use this helper only while the dedicated broker is running.

```sh
lab=$(mktemp -d)
publish_local() {
  HOME="$lab" XDG_CONFIG_HOME="$lab" mosquitto_pub -h 127.0.0.1 -p 1883 -q 1 -t "bike/$1/$2" -m "$3"
}
fresh_speed() {
  publish_local 000001 speed "{\"ts\":$(date +%s),\"speed\":6}"
}
fresh_speed
publish_local 000001 speed '{"speed":-1}'
publish_local 000001 speed '{"speed":45}'
publish_local 000001 speed '{"speed":2,}'
publish_local 000001 speed '{"speed":"4"}'
publish_local 000002 speed '{"speed":9}'
```

7. Repeat fresh_speed, send only turn updates and let three seconds elapse. Check zero demand and braking. Send fresh_speed again. For the outage test stop only the lab broker with Ctrl+C during movement. Restart with the same config and restart the monitor. Wait for automatic reconnect, check zero demand before fresh_speed, then verify movement resumes. Disable and re-enable the player and listener separately. Count effective callbacks and inspect disposal errors on exiting Play Mode.
8. Stop Play Mode, the monitor and the lab broker. Restore local settings. Save redacted screenshots, timings and logs outside the repository. Check git status before staging.

A successful publisher exit proves only command completion. Topic matching does not authenticate a device. Legacy Turn/Left and Turn/Right are global. TLS, broker identities, ACLs, physical limits and replay protection need separate agreement. Logging changes remain outside scope pending [#154](https://github.com/Redback-Operations/redback-smartbike-vr/pull/154).

## Files and handoff

The existing feature changes are in `Assets/Scripts/MQTT/{Mqtt,SpeedListener,BikeTelemetry}.cs`, `Assets/Scripts/Gameplay/BikeMovement/IPlayerInput.cs`, `Assets/Editor/BikeTelemetryTests.cs`, the new script metadata and the three MQTT Markdown files at the root. This local revision changes Mqtt.cs and BikeTelemetryTests.cs, adds `Assets/Editor/MqttMovementIntegrationTests.cs` with its .meta and adds the six files here (README.md, PR_DESCRIPTION.md, TEST_RESULTS.md, replay.py, test_replay.py and run_unity.sh).

Before publishing, review the new files as well as tracked changes. The commands below are for use after approval on feature/mqtt-telemetry-hardening. Check that origin is Aminah's fork and that the branch tip has not diverged. The existing [#163](https://github.com/Redback-Operations/redback-smartbike-vr/pull/163) tracks that branch. A normal push updates it. Do not create a duplicate or force-push. If a draft is needed, convert the existing PR after agreement. Use repository links to the two documents when copying the description into GitHub.

```sh
git status -sb
git remote get-url origin
git diff --check
git add -- Assets/Scripts/MQTT/Mqtt.cs Assets/Editor/BikeTelemetryTests.cs \
  Assets/Editor/MqttMovementIntegrationTests.cs Assets/Editor/MqttMovementIntegrationTests.cs.meta \
  Design/Testing/PR156/{README.md,TEST_RESULTS.md,PR_DESCRIPTION.md,replay.py,test_replay.py,run_unity.sh}
git diff --cached --check
git diff --cached
git commit -m "Share MQTT topic subscriptions and test broker recovery on the Realistic mover"
git push origin feature/mqtt-telemetry-hardening
gh pr view 163 --repo Redback-Operations/redback-smartbike-vr
# Optional conversion, only if requested
gh pr ready 163 --undo --repo Redback-Operations/redback-smartbike-vr
```
