using System;
using System.Globalization;
using UnityEngine;
using uPLibrary.Networking.M2Mqtt.Messages;

public class SpeedListener : MonoBehaviour
{
    public bool subscribed = false;
    public float speed = 0.0f;
    public float turnSpeed = 60.0f;
    public bool logMessages = true;

    private PlayerController playerController;
    private Mqtt mqtt;

    private readonly object controlLock = new object();
    private float controlSpeed = 0.0f;
    private float controlTurn = 0.0f;
    private bool controlBrake = false;

    private void Awake()
    {
        playerController = GetComponentInParent<PlayerController>();
    }

    void Update()
    {
        if (playerController != null &&
            playerController.UsingLiveTelemetry)
        {
            speed = playerController.LiveSpeed;
            return;
        }

        if (Mqtt.Instance == null)
            return;

        if (Mqtt.Instance.IsConnected && !subscribed)
        {
            mqtt = Mqtt.Instance;
            mqtt.Subscribe(OnMessage, Mqtt.SpeedTopic, Mqtt.ControlTopic);
            subscribed = true;
            Debug.Log($"SpeedListener subscribed to {Mqtt.SpeedTopic} and {Mqtt.ControlTopic}.");
        }
        else if (!Mqtt.Instance.IsConnected && subscribed)
        {
            subscribed = false;
        }

        float turn;
        bool brake;

        lock (controlLock)
        {
            speed = controlSpeed;
            turn = controlTurn;
            brake = controlBrake;
        }

        if (brake || !Mqtt.Instance.IsConnected)
            speed = 0f;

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

    public void OnMessage(
        object sender,
        MqttMsgPublishEventArgs e)
    {
        string topic = e.Topic;

        if (topic != Mqtt.SpeedTopic && topic != Mqtt.ControlTopic)
            return;

        string msg =
            System.Text.Encoding.UTF8.GetString(e.Message);

        if (logMessages)
        {
            Debug.Log(
                $"MQTT received | Topic: {topic} | Message: {msg}"
            );
        }

        TryReadControl(msg);
    }

    private void TryReadControl(string msg)
    {
        try
        {
            bool hasSpeed = HasField(msg, "speed");
            bool hasTurn = HasField(msg, "turn");
            bool hasBrake = HasField(msg, "brake");

            float newSpeed = hasSpeed ? ReadFloatField(msg, "speed") : 0f;
            float newTurn = hasTurn ? ReadFloatField(msg, "turn") : 0f;
            bool newBrake = hasBrake && ReadBoolField(msg, "brake");

            if ((hasSpeed && (float.IsNaN(newSpeed) || float.IsInfinity(newSpeed))) ||
                (hasTurn && (float.IsNaN(newTurn) || float.IsInfinity(newTurn))))
            {
                return;
            }

            float currentSpeed;
            float currentTurn;
            bool currentBrake;

            lock (controlLock)
            {
                if (hasSpeed)
                    controlSpeed = newSpeed;
                if (hasTurn)
                    controlTurn = newTurn;
                if (hasBrake)
                    controlBrake = newBrake;
                if (controlBrake)
                    controlSpeed = 0f;

                currentSpeed = controlSpeed;
                currentTurn = controlTurn;
                currentBrake = controlBrake;
            }

            if (logMessages)
            {
                Debug.Log($"Parsed control | speed: {currentSpeed}, turn: {currentTurn}, brake: {currentBrake}");
            }
        }
        catch (Exception ex)
        {
            Debug.LogError(
                "Control parse error: " + ex.Message
            );
        }
    }

    private bool HasField(string msg, string fieldName)
    {
        return msg.IndexOf($"'{fieldName}'") != -1 ||
               msg.IndexOf($"\"{fieldName}\"") != -1;
    }

    private float ReadFloatField(
        string msg,
        string fieldName)
    {
        int keyIndex = msg.IndexOf($"'{fieldName}'");

        if (keyIndex == -1)
            keyIndex = msg.IndexOf($"\"{fieldName}\"");

        if (keyIndex == -1)
            return 0f;

        int colonIndex = msg.IndexOf(':', keyIndex);

        if (colonIndex == -1)
            return 0f;

        int endIndex = msg.IndexOfAny(
            new char[] { ',', '}' },
            colonIndex + 1
        );

        if (endIndex == -1)
            return 0f;

        string rawValue = msg.Substring(
            colonIndex + 1,
            endIndex - colonIndex - 1
        ).Trim().Trim('\'', '"');

        if (float.TryParse(
            rawValue,
            NumberStyles.Float,
            CultureInfo.InvariantCulture,
            out float value))
        {
            return value;
        }

        return 0f;
    }

    private bool ReadBoolField(
        string msg,
        string fieldName)
    {
        int keyIndex = msg.IndexOf($"'{fieldName}'");

        if (keyIndex == -1)
            keyIndex = msg.IndexOf($"\"{fieldName}\"");

        if (keyIndex == -1)
            return false;

        int colonIndex = msg.IndexOf(':', keyIndex);

        if (colonIndex == -1)
            return false;

        int endIndex = msg.IndexOfAny(
            new char[] { ',', '}' },
            colonIndex + 1
        );

        if (endIndex == -1)
            return false;

        string rawValue = msg.Substring(
            colonIndex + 1,
            endIndex - colonIndex - 1
        ).Trim().Trim('\'', '"');

        return rawValue.Equals(
            "true",
            StringComparison.OrdinalIgnoreCase
        );
    }

    private void UnsubscribeAndReset()
    {
        if (subscribed && mqtt != null)
        {
            mqtt.Unsubscribe(OnMessage);
        }

        subscribed = false;
        speed = 0f;

        lock (controlLock)
        {
            controlSpeed = 0f;
            controlTurn = 0f;
            controlBrake = false;
        }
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