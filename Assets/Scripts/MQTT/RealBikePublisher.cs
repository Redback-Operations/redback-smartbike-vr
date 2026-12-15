
using System;
using UnityEngine;
using System.Globalization;

public class RealBikePublisher : MonoBehaviour
{
    public float publishPeriod = 1.0f;

    private float timeInterval;

    private float actualSpeed;
    private float actualCadence;

    private bool hasSpeed;
    private bool hasCadence;

    // Receives actual bike speed in metres per second.
    public void SetSpeed(float speed)
    {
        if (float.IsNaN(speed) ||
            float.IsInfinity(speed) || speed < 0)
            return;

        actualSpeed = speed;
        hasSpeed = true;
    }

    // Receives actual bike cadence in RPM.
    public void SetCadence(float cadence)
    {
        if (float.IsNaN(cadence) ||
            float.IsInfinity(cadence) || cadence < 0)
            return;

        actualCadence = cadence;
        hasCadence = true;
    }

    private void Update()
    {
        if (Mqtt.Instance == null ||
            !Mqtt.Instance.IsConnected)
            return;

        timeInterval += Time.deltaTime;

        if (timeInterval < publishPeriod)
            return;

        timeInterval = 0f;

        long ts = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        if (hasSpeed)
        {
            string payload =
                "{\"ts\":" + ts +
                ",\"speed\":" +
                actualSpeed.ToString(CultureInfo.InvariantCulture) +
                "}";

            Mqtt.Instance.Publish(Mqtt.SpeedTopic, payload);
        }

        if (hasCadence)
        {
            string payload =
                "{\"ts\":" + ts +
                ",\"cadence\":" +
                actualCadence.ToString(CultureInfo.InvariantCulture) +
                "}";

            Mqtt.Instance.Publish(Mqtt.CadenceTopic, payload);
        }
<<<<<<< Updated upstream

=======
>>>>>>> Stashed changes
    }
}
