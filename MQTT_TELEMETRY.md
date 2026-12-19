# MQTT movement telemetry

## Origin and scope

PR #156 (`edcf4cd`) provides the shared Sprint implementation of SpeedListener, live speed and cadence input, and reconnection handling.

## Aminah's enhancements

Both movement paths now use one bounded parser and the same freshness rules. Regression tests cover both changes. Broker settings, authentication, scenes and physics tuning remain unchanged.

## Movement and configuration

Set the following fields on the active Mqtt component before starting a ride. Each reader snapshots them at construction.

| Field | Default | Meaning |
| --- | --- | --- |
| maxSpeedMetresPerSecond | 30 | Inclusive upper bound from FakeSpeedPublisher. Higher readings invalidate the entire packet. Zero disables forward motion. |
| telemetryTimeoutSeconds | 3 | Existing MQTTInput interval. At or beyond this age each stale channel reads zero. Nonpositive or nonfinite timeouts disable telemetry. |

PlayerController.Tick takes MQTTInput.GetDirection().y in m/s, assigns it directly to the mover’s Speed, then passes a forward factor of one or zero. Simple multiplies by elapsed time. Realistic applies torque and braking toward that target, so zero demand allows physical stopping distance. Neither needs a km/h conversion. SpeedListener mirrors LiveSpeed with a live player and only translates or rotates in Update without a mover. BikeAchievementTracker separately labels this value as km/h. Its scoring was left unchanged.

## Wire contract

Accept non-retained, strict UTF-8 payloads up to 4096 bytes. JSON is a flat object with unique, case-sensitive unescaped keys using ASCII letters, digits, dot, dash or underscore. Extra scalar metadata such as `ts` is allowed. Arrays, nested objects, duplicate keys, malformed syntax, numeric strings and nonfinite measurements are rejected. The anchored member grammar consumes the complete object without a new dependency. At least one recognized field is required.

| Exact topic | Accepted data |
| --- | --- |
| bike/{DeviceId}/speed | Numeric `value` or `speed`, never both. Also supports partial `turn` and `brake` fields. |
| bike/{DeviceId}/control | Any subset of `speed`, `turn`, `brake`. This now reaches the live player too. |
| bike/{DeviceId}/cadence | Nonnegative numeric `value` in RPM with room for the pedal animation multiplier. |
| Turn/Left and Turn/Right | Legacy plain LEFT or RIGHT on the respective topic, LOW to release. Right takes precedence, then left, then signed numeric turn. |

A boolean brake clears speed and stays engaged until explicit release within that session. Releasing alone cannot restore motion. Numeric turn uses its sign. Missing fields retain their own timestamps. A rejected packet changes no controls and refreshes no timer.

## Connection and trust boundaries

BikeTelemetry locks receipt, reads and disposal together. Stopwatch ticks are independent of Unity time scale. Speed, cadence, turn and both legacy signals expire independently. No callback touches transforms or Unity time. A disconnected or replaced client clears state even when reconnect occurs between frames. Only a new accepted speed reading from the current client can resume forward demand. Mqtt still owns its five-second retry, background connection, handler registry and subscription restoration. The bundled M2Mqtt library passes the client as event sender.

The reader rejects empty IDs and MQTT separators, wildcards or NUL before subscribing. The project has one static ID. Changing it requires recreating the input. Topic matching does not authenticate publishers. Legacy turn topics remain global for compatibility. Freshness measures local receipt, so delayed or replayed non-retained publications from the current session cannot be distinguished from live samples without a producer protocol change. Confirm broker permissions and producer schema before deployment.
