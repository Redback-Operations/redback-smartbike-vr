using UnityEngine;

public class SpeedListener : MonoBehaviour
{
    public bool subscribed = false;
    public float speed = 0.0f;
    public float turnSpeed = 60.0f;
    public bool logMessages = true;

    private PlayerController playerController;
    private Mqtt mqtt;

    private BikeTelemetry telemetry;

    private void Awake()
    {
        playerController = GetComponentInParent<PlayerController>();
    }

    void Update()
    {
        if (playerController != null &&
            playerController.UsingLiveTelemetry)
        {
            if (telemetry != null) UnsubscribeAndReset();
            speed = playerController.LiveSpeed;
            return;
        }

        if (mqtt != Mqtt.Instance || Mqtt.Instance == null)
            UnsubscribeAndReset();

        if (Mqtt.Instance == null) return;
        if (telemetry == null)
        {
            mqtt = Mqtt.Instance;
            telemetry = new BikeTelemetry(mqtt);
            subscribed = true;
            if (logMessages) Debug.Log("SpeedListener initialized.");
        }

        telemetry.Read(out speed, out float turn, out _);

        if (playerController != null &&
            playerController.BikeMover != null)
        {
            return;
        }

        if (!Mqtt.Instance.IsConnected)
            return;

        transform.Translate(
            Vector3.forward * speed * Time.deltaTime
        );

        if (turn < 0f)
        {
            transform.Rotate(
                0f, -turnSpeed * Time.deltaTime, 0f
            );
        }
        else if (turn > 0f)
        {
            transform.Rotate(
                0f, turnSpeed * Time.deltaTime, 0f
            );
        }
    }

    private void UnsubscribeAndReset()
    {
        telemetry?.Dispose();
        telemetry = null;
        mqtt = null;
        subscribed = false;
        speed = 0f;
    }

    private void OnDisable()
    {
        UnsubscribeAndReset();
    }

    private void OnDestroy()
    {
        UnsubscribeAndReset();
    }
}