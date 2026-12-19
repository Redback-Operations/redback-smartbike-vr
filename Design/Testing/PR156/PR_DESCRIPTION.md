# Enhance MQTT SpeedListener payload validation, telemetry resilience and regression testing

## Context

This follow-up builds on the shared Sprint work merged in #156 and the live input and reconnect support in #155. CityScene's Player_New prefab selects the Realistic controller. The live input must stop issuing forward demand when speed expires, even if steering continues.

## Aminah's enhancements

- Validate flat JSON and partial controls atomically. Keep the simulator-derived maximum of 30 m/s and the three-second freshness interval configurable.
- Share the reader across MQTTInput and SpeedListener. Reject retained packets and old-client events. Require fresh speed after braking, expiry or disconnection.
- Share broker subscriptions across handlers. Release a topic only after its last local consumer leaves. Keep the existing reconnect worker and subscription restoration.
- Add a timed localhost replay, offline tests, a CityScene wiring check and a Realistic wheel rig test with a real Mosquitto restart.

## Local verification

- Unity 2022.3.22f1 passed 35/35 Edit Mode tests with zero skips. Python passed 10/10 offline checks.
- Mosquitto delivered all nine replay messages and neutral cleanup. Overlapping handlers produced one initial subscription request instead of three, one restoration after restart and one final unsubscribe.
- CityScene ran in Play Mode with Fusion Single and simulated MQTT input. Malformed JSON and another bike’s speed left the target unchanged. Expiry and disconnection cleared it. Automatic reconnect held zero demand until fresh speed arrived.

## Review and verification

See the [test record](TEST_RESULTS.md) for observed values and the [runbook](README.md) for attribution, setup and test scope. Review the shared subscription lifecycle, control-topic publishing permissions, flat payload contract and maximum speed with the IoT team. Logging policy remains with #154.

The Play Mode run used temporary loopback settings and a measurement panel. Full mission coverage, stopping distance, multiplayer, headset and physical bike validation remain open. Topic filtering provides no device authentication. No production broker, dependency manifest, scene or prefab changes are included.
