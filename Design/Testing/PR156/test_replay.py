"""Offline helper unit tests; no network or Unity."""
import json
import unittest
from unittest.mock import patch
import replay
from replay import CASES, command, topic, wire_payload

class ReplayTests(unittest.TestCase):
    def test_speed_timestamp(self):
        self.assertEqual(json.loads(wire_payload("speed", {"speed":15.5}, 42)),
                         {"ts":42, "speed":15.5})
    def test_partial_control(self):
        self.assertEqual(json.loads(wire_payload("control", {"turn":1})), {"turn":1})
    def test_brake_and_release_cases(self):
        self.assertEqual(CASES[5][2]["brake"], True)
        self.assertEqual(CASES[6][2]["brake"], False)
    def test_topic_and_loopback(self):
        self.assertEqual(topic("000001", "speed"), "bike/000001/speed")
        argv = command(1883, "000001", "control", '{"brake":true}')
        self.assertEqual(argv[argv.index("-h")+1], "127.0.0.1")
        self.assertNotIn("-r", argv)
    def test_bad_bike_id(self):
        for invalid in ("", "bike/#", "+", "a/b"):
            with self.assertRaises(ValueError):
                topic(invalid, "speed")
    def test_invalid_port(self):
        with self.assertRaises(ValueError):
            command(0, "000001", "speed", "{}")

    def test_invalid_topic_or_nonfinite_payload(self):
        with self.assertRaises(ValueError):
            topic("000001", "#")
        with self.assertRaises(ValueError):
            wire_payload("speed", {"speed": float("nan")})

    def test_live_timestamp_replaces_stale_input(self):
        with patch("replay.time.time", return_value=123.9):
            self.assertEqual(json.loads(wire_payload("speed", {"ts": 1, "speed": 5})),
                             {"ts": 123, "speed": 5})

    def test_dry_run_never_publishes(self):
        with patch("sys.argv", ["replay.py", "--dry-run"]), patch("builtins.print"), \
                patch("replay.subprocess.run") as run:
            self.assertEqual(replay.main(), 0)
            run.assert_not_called()

    def test_interruption_sends_neutral_cleanup(self):
        with replay.tempfile.TemporaryDirectory() as home, \
                patch("sys.argv", ["replay.py", "--run", "--log", home + "/log"]), \
                patch("builtins.input", return_value="YES"), patch("builtins.print"), \
                patch("replay.shutil.which", return_value="mosquitto_pub"), \
                patch("replay.time.sleep", side_effect=KeyboardInterrupt), \
                patch("replay.subprocess.run") as run:
            run.return_value.returncode = 0
            run.return_value.stderr = ""
            self.assertEqual(replay.main(), 1)
            self.assertEqual(run.call_count, 2)
            self.assertEqual(json.loads(run.call_args.args[0][-1]),
                             {"speed": 0, "turn": 0, "brake": False})

if __name__ == "__main__":
    unittest.main()
