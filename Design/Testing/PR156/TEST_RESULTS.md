# MQTT telemetry test record

**19 December 2026, Melbourne (AEDT)** · Unity 2022.3.22f1 · Mosquitto 2.1.4 · 127.0.0.1:1883 · bike 000001 · simulated input

Codex ran these checks locally. The working branch was `feature/mqtt-telemetry-hardening` at `83165a7` with uncommitted changes. An isolated project copy included the upstream changes from common ancestor `edcf4cd` to `4e23765` plus the feature and the local test and subscription changes. No branch history was rewritten. See [setup and commands](README.md).

## Evidence by layer

- Historical check — applying the #156 diff to the file at `2fc913a` reproduced the merged SpeedListener at `880d0af` byte for byte. This checks source history only.
- U01 — 10/10 Python tests passed, including interruption cleanup and dry-run isolation. The original six starter tests also passed before adaptation.
- U02 — dry run printed nine guide steps. The mock verified no publish command was executed.
- Broker replay — a separate mosquitto_sub recorded all nine timed messages and one neutral cleanup. All ten topics and payloads matched the publisher JSONL in order. Speed timestamps were within two seconds of the corresponding UTC log entries. Unity was not running in this replay.
- Unity baseline — 25/25 existing Edit Mode tests passed before changes. The final run at 09:29:38–09:29:44 UTC passed 35/35 with zero skips. It includes 33 telemetry cases, one scene configuration check and one local broker integration case. The integration test uses its own messages and the bundled MQTT client.
- Earlier attempts exposed unsupported Editor APIs, a mock stderr error and a Unity teardown assertion. These test issues were corrected. The broker also showed three initial SUBSCRIBE requests when handlers overlapped. After the runtime fix it recorded one initial request, one restoration and one final unsubscribe. No duplicate callback was observed.

## Functional results

The T numbers below follow the Sprint requirements. G numbers refer to the PDF's original test numbering. A pass applies only to the measurement in that row. The wheel rig runs PlayerController.Tick and RealisticBikeController with a synthetic Rigidbody and two WheelColliders. Velocity is set to 4 m/s for the braking checks. It measures commands, not a ridden trajectory.

| ID | Expected | Observed | Scope |
| --- | --- | --- | --- |
| T01 / G02 | Positive speed drives the motor | 6 m/s target and 43.05 Nm rear torque | Rig pass |
| T02 / G05 | Higher speed increases target | 6 to 12 m/s. Torque remained acceleration-limited at 43.05 Nm | Rig target pass, see Play Mode below |
| T03 / G03 | Turn keeps current speed | +45° wheel angle at 12 m/s | Rig pass |
| T04 / G06 | Brake stops forward demand | 0 m/s, 0 Nm motor and 90.405 Nm front brake | Rig pass |
| T05 / G07–08 | Release requires fresh speed | Release held zero, then 8 m/s cleared braking | Rig pass |
| T06 | Reject negative speed | −1 left target at 12 m/s | Rig pass |
| T07 | Reject excessive speed | 45 exceeded the 30 m/s maximum, target stayed 12 | Rig pass |
| T08 / G14 | Reject malformed JSON | Trailing comma left target at 12. Subsequent brake worked | Rig pass |
| T09 | Reject string speed | Quoted 4 left target at 12 | Rig pass |
| T10 | Expire stale demand | The 3 s timeout cleared 8 m/s and applied braking. A separate fake-clock case verified steering did not extend expiry | Rig and unit pass |
| T11 | Accept fresh speed after expiry | 7 m/s restored torque | Rig pass |
| T12 / G15 | Ignore another bike | Broker received bike/000002/speed without forwarding it to the 000001 subscriber. Target remained 12 m/s. Direct tests rejected the wrong ID and suffix | Unit and rig pass |
| T13 / G10–11 | Clear on outage and recover automatically | Stopping Mosquitto cleared 7 m/s. Reconnect and left turn alone gave zero. Fresh 9 m/s restored torque | Rig pass |
| T14 / G03–04 | Preserve omitted controls | Partial steering preserved speed. Brake release did not resurrect speed | Unit and rig pass |
| T15 / G00, G12–13 | Share subscriptions and detach cleanly | Repeated observer registration delivered one callback per expected message. Double removal preserved live input. Broker recorded last-listener removal | Rig pass, Play Mode lifecycle pending |
| T16 | Preserve CityScene gameplay | Editor opened CityScene and confirmed Player_New, override and Realistic mover wiring | Local ride verified below, full mission coverage pending |

G01 and G09 are the neutral start and stop steps. G04 neutral turn alone was delivered in replay. The rig also tested neutral turn with braking. G16, the optional logging change, was deferred pending #154. No changes were made to logging defaults.

## CityScene Play Mode follow-up

On 19 December 2026 the isolated copy ran CityScene with Fusion Single, Player_1, MQTTInput and RealisticBikeController. Temporary changes selected single-player mode, pinned MQTT to loopback without saved credentials and displayed a measurement panel. These overrides are excluded from the PR. The input came from simulated publishers. The Game view and the following samples show a moving Rigidbody. Speed is its velocity magnitude, and brake torque is from the front wheel.

| Time (UTC) | Event | Target (m/s) | Measured (m/s) | Brake (Nm) |
| --- | --- | ---: | ---: | ---: |
| 09:42:15.816 | Accelerate | 4.0 | 2.56 | 0 |
| 09:42:17.076 | Right turn, 68.4° steering | 4.0 | 0.99 | 0 |
| 09:42:36.940 | Brake with no speed field | 0 | 1.54 | 135.7 |
| 09:42:51.783 | Malformed JSON | 0.8 | 0.64 | 0 |
| 09:42:52.792 | Speed for bike 000002 | 0.8 | 0.75 | 0 |
| 09:42:53.797 | Three-second timeout | 0 | 0.20 | 17.5 |
| 09:43:16.278 | Before broker stop | 1.5 | 1.42 | 0 |
| 09:43:16.531 | First offline sample | 0 | 1.41 | 124.1 |
| 09:43:17.286 | Still offline | 0 | 0.01 | 0 |
| 09:43:26.879 | Automatic reconnect before fresh speed | 0 | 0.01 | 0 |
| 09:43:35.461 | Fresh speed after reconnect | 2.0 | 1.64 | 0 |

Play Mode restarted during the first invalid-message sequence. The table uses the repeat run beginning at 09:42:50 UTC. Samples were roughly 250 ms apart, so they do not establish exact disconnect latency or stopping distance. Steering preserved the target while actual velocity varied. The broker log also contained rejected non-MQTT loopback connections of unknown origin.

## Outstanding acceptance

Check the existing missions and listener disable/re-enable lifecycle in Play Mode. Multiplayer, headset, physical bike, team broker, authentication, ACLs and TLS remain untested. The local broker used anonymous loopback only. The default 30 m/s comes from FakeSpeedPublisher and still needs IoT team confirmation.
