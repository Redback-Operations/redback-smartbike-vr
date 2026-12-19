# Functional checks for PR #156 follow-up

Use a disposable local broker and test bike ID only. Record the Unity version, mover, actual results and observed stopping distance. These boxes are manual checks.

- [ ] In Unity 2022.3.22f1 run Edit Mode tests filtered to BikeTelemetryTests. Confirm all pass.
- [ ] Start offline. Verify keyboard or XR movement. Connect after startup. Check that live input takes over once.
- [ ] Repeat with Simple and Realistic. Publish `{"value":5}` on the selected speed topic repeatedly. Verify a 5 m/s target, no double scaling and no second translation by SpeedListener. Check standalone listener with `{"speed":5}` too.
- [ ] Set maximum to 12 and timeout to 2 before starting. Accept 0 and 12. Reject 12.1, negative speed, quoted numbers, malformed UTF-8, duplicate keys and trailing junk. Flood invalid messages after one good reading. Demand must reach zero at two seconds.
- [ ] Publish turn-only and brake-only controls while moving. Verify left, right, neutral and braking. Continue sending speed under brake. Stop speed, release brake and verify motion waits for fresh speed.
- [ ] Send cadence 80 RPM and legacy LEFT, LOW, RIGHT, LOW. Confirm pedal animation and steering. Keep cadence running with no speed. Forward demand must expire. Repeat with only speed and verify cadence and steering expire.
- [ ] Send another device’s speed and an unrelated topic. Verify neither changes motion. Check that retained speed on subscription cannot start movement.
- [ ] Interrupt the broker while moving. Check zero target and neutral steering. Restart within the timeout and again after it. Confirm existing retries restore subscriptions without duplicate callbacks. Require fresh speed after each reconnect.
- [ ] Disable and re-enable the player and standalone listener. Verify old controls do not return. Check the Console for thread errors, callback exceptions or raw payload logging.
