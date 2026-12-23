using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System;

using Random = UnityEngine.Random;

public class FakeSpeedPublisher : MonoBehaviour
{
    private float timeInterval = 0.0F;
    public float simulatedSpeed = 0.0F;
    public float publishPeriod = 1.0F;

    private bool mqttMissingWarningLogged = false;

    // Update is called once per frame
    // Roughly once every publishPeriod, publish a random speed value
    void Update()
    {
        // Prevent reference exceptions while MQTT is unavailable
        if (Mqtt.Instance == null)
        {
            // Log once to avoid flooding the console every frame
            if (!mqttMissingWarningLogged)
            {
                Debug.LogWarning(
                    "FakeSpeedPublisher: Mqtt.Instance is null. " +
                    "Simulated speed cannot be published until MQTT is initialised.",
                    this);

                mqttMissingWarningLogged = true;
            }

            return;
        }

        // Allow future warnings if the MQTT instance becomes unavailable again
        mqttMissingWarningLogged = false;

        timeInterval += Time.deltaTime;
        if (timeInterval >= publishPeriod)
        {
            var ts = new DateTimeOffset(DateTime.UtcNow).ToUnixTimeSeconds();
            // Randomly increase or decease the speed by up to 1 m/s, clamping it between the valid range
            float speed = Mathf.Clamp(simulatedSpeed + Random.Range(-1.0F, 1.0F), 0.0F, 30.0F);
            string payload = "{\"ts\": " + ts + ", \"speed\": " + speed + "}";

            Mqtt.Instance.Publish(Mqtt.SpeedTopic, payload);

            // Save the new speed for the next run of the simulation
            // and reset the publishing timer
            simulatedSpeed = speed;
            timeInterval = 0.0F;
        }
    }
}
