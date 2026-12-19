#!/usr/bin/env python3
"""Local-only PR #156 message replay; does not assert Unity behavior."""
import argparse
import datetime
import json
import os
import pathlib
import re
import shutil
import subprocess
import tempfile
import time

CASES = (
    ("G01", "control", {"speed": 0, "turn": 0, "brake": False}, "Reset to stationary and neutral."),
    ("G02", "speed", {"speed": 15.5}, "Observe forward movement / parsed speed 15.5."),
    ("G03", "control", {"turn": 1}, "Observe turn; stored speed should remain 15.5."),
    ("G04", "control", {"turn": 0}, "Observe neutral turn; speed should remain 15.5."),
    ("G05", "speed", {"speed": 25}, "Observe speed change if mapping supports it."),
    ("G06", "control", {"brake": True, "turn": 0}, "Observe brake and effective speed zero."),
    ("G07", "control", {"brake": False}, "Release brake; send fresh speed next."),
    ("G08", "speed", {"speed": 15.5}, "Observe forward movement after fresh speed."),
    ("G09", "speed", {"speed": 0}, "Observe zero-speed response."),
)

def wire_payload(kind, fields, now=None):
    data = dict(fields)
    if kind == "speed":
        data["ts"] = int(time.time()) if now is None else now
    return json.dumps(data, separators=(",", ":"), allow_nan=False)

def topic(bike, kind):
    if not re.fullmatch(r"[A-Za-z0-9_-]+", bike):
        raise ValueError("Bike ID must contain only letters, digits, _ or -")
    if kind not in ("speed", "control"):
        raise ValueError("Unexpected topic type")
    return f"bike/{bike}/{kind}"

def command(port, bike, kind, payload):
    if not 1 <= port <= 65535:
        raise ValueError("Invalid port")
    return ["mosquitto_pub", "-h", "127.0.0.1", "-p", str(port),
            "-V", "mqttv311", "-q", "1", "-t", topic(bike, kind), "-m", payload]

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group(required=True)
    mode.add_argument("--dry-run", action="store_true", help="Print only; does not publish.")
    mode.add_argument("--run", action="store_true", help="Publish the timed sequence after confirmation.")
    parser.add_argument("--bike", default="000001")
    parser.add_argument("--port", type=int, default=1883)
    parser.add_argument("--log", type=pathlib.Path,
                        default=pathlib.Path.home() / "redback-mqtt-lab" / "publish-log.jsonl")
    args = parser.parse_args()
    try:
        topic(args.bike, "speed")
        command(args.port, args.bike, "speed", "{}")
    except ValueError as ex:
        parser.error(str(ex))
    if args.dry_run:
        print("DRY RUN ONLY - no MQTT messages sent; no Unity tests executed.")
        for case, kind, values, expected in CASES:
            print(f"{case} {topic(args.bike,kind)} {wire_payload(kind,values,1700000000)}")
            print(f"    Expected observation: {expected}")
        return 0
    if shutil.which("mosquitto_pub") is None:
        parser.error("Install Eclipse Mosquitto (brew install mosquitto).")
    args.log = args.log.expanduser()
    args.log.parent.mkdir(parents=True, exist_ok=True)
    with args.log.open("a", encoding="utf-8"):
        pass
    print("LOCAL TEST ONLY: 127.0.0.1. MQTT publication is not proof of Unity acceptance.")
    print(f"Publish log: {args.log}")
    try:
        answer = input("Confirm dedicated local broker and monitor are ready for all 9 steps (type YES): ")
    except (EOFError, KeyboardInterrupt):
        return 1
    if answer != "YES":
        print("Cancelled; no messages sent.")
        return 1
    failed = False

    def send(case, kind, values):
        payload = wire_payload(kind, values)
        t = topic(args.bike, kind)
        try:
            # Ignore saved Mosquitto client options, including credentials and retain flags.
            with tempfile.TemporaryDirectory() as home:
                result = subprocess.run(
                    command(args.port, args.bike, kind, payload),
                    env=dict(os.environ, HOME=home, XDG_CONFIG_HOME=home),
                    capture_output=True, text=True, timeout=8)
            status = "PUBLISHED" if result.returncode == 0 else "PUBLISH_FAILED"
            error = result.stderr.strip()
        except (OSError, subprocess.TimeoutExpired) as ex:
            status, error = "PUBLISH_FAILED", str(ex)
        entry = {"utc": datetime.datetime.now(datetime.timezone.utc).isoformat(),
                 "case": case, "topic": t, "payload": payload, "status": status,
                 "error": error}
        try:
            with args.log.open("a", encoding="utf-8") as handle:
                handle.write(json.dumps(entry) + "\n")
        except OSError as exc:
            print(f"Log write failed: {exc}")
            return False
        print(f"{case} {status}: {t} {payload}", flush=True)
        if error:
            print(error)
        return status == "PUBLISHED"

    try:
        for case, kind, values, expected in CASES:
            print(f"\n{case} - {expected}")
            if not send(case, kind, values):
                failed = True
                print("Stop and investigate broker before continuing.")
                break
            # Keep the steering pair inside the default three-second speed lifetime.
            time.sleep(0.5)
    except (OSError, KeyboardInterrupt) as exc:
        print(exc)
        failed = True
        print("\nInterrupted.")
    finally:
        # Best effort only; stopping Play Mode is required if cleanup cannot publish.
        if not send("CLEANUP", "control", {"speed": 0, "turn": 0, "brake": False}):
            failed = True
            print("Cleanup could not publish. Stop Unity Play Mode.")
        print("Record Unity observations manually. Stop Unity Play Mode when finished.")
    return int(failed)

if __name__ == "__main__":
    raise SystemExit(main())
