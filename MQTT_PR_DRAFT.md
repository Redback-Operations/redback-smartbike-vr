# Harden live MQTT bike input and expire stale movement after PR #156

## Background

This follow-up builds on the shared Sprint work in PR #156 (`edcf4cd`). It preserves the existing SpeedListener main-thread movement, partial controls, live player input and reconnect handling.

## Aminah's enhancements

- Replace substring parsing in both consumers with one bounded, strict flat JSON reader. Reject malformed or out-of-range packets atomically.
- Apply an Inspector speed limit and monotonic timeout on the input that actually drives both movers. Default to 30 m/s and three seconds.
- Require fresh non-retained speed from the active client after disconnect or expiry. Keep independent timestamps for cadence and steering.
- Route partial controls to live input as well as the standalone listener. Brake clears speed and explicit release alone does not resume motion.
- Preserve the existing reconnect loop, subscription restoration, main-thread physics and keyboard/XR fallback. No broker, credential, dependency or scene changes.

## Review and validation

Confirm the producer uses the [documented flat schema](MQTT_TELEMETRY.md), that control-topic publishers are trusted to command motion, and that the legacy global steering topics are appropriate for the deployment. Check the default limit against the intended bike. The Realistic mover brakes toward zero rather than snapping to rest.

Run BikeTelemetryTests in Edit Mode and complete the [functional checklist](MQTT_FUNCTIONAL_TESTS.md) with a local broker before deployment. Hardware and VR acceptance remain outstanding.

Unity 2022.3.22f1 Edit Mode on an isolated project copy passed all 25 BikeTelemetryTests cases with zero failures or skips. The separate Mono run also passed 25 cases. `git diff --check` passed.
