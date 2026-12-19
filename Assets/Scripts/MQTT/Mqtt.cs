
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using uPLibrary.Networking.M2Mqtt;
using uPLibrary.Networking.M2Mqtt.Messages;

public class Mqtt : MonoBehaviour
{
    // Never commit MQTT credentials.
    public string MqttHostname = "localhost";
    public int MqttPort = 1883;
    public string MqttUsername = "";
    public string MqttPassword = "";
    public bool AutoConnect = false;

    public static string DeviceId = "000001";

    public static string ControlTopic => $"bike/{DeviceId}/control";
    public static string ResistanceTopic => $"bike/{DeviceId}/resistance";
    public static string InclineTopic => $"bike/{DeviceId}/incline/control";
    public static string FanTopic => $"bike/{DeviceId}/fan";

    public static string HeartRateTopic => $"bike/{DeviceId}/heartrate";
    public static string CadenceTopic => $"bike/{DeviceId}/cadence";
    public static string SpeedTopic => $"bike/{DeviceId}/speed";
    public static string PowerTopic => $"bike/{DeviceId}/power";

    public string WildcardTopic => $"bike/{DeviceId}/#";

    public static string LeftTurnTopic => "Turn/Left";
    public static string RightTurnTopic => "Turn/Right";

    private readonly string _connectionId = Guid.NewGuid().ToString();
    public string ConnectionID => _connectionId;

    private static Mqtt _instance;
    public static Mqtt Instance => _instance;

    [Min(0f)] public float maxSpeedMetresPerSecond = 30f;
    [Min(0.01f)] public float telemetryTimeoutSeconds = 3f;

    private volatile MqttClient _client;
    internal MqttClient ActiveClient
    {
        get
        {
            var client = _client;
            return client != null && client.IsConnected ? client : null;
        }
    }

    public bool IsConnected =>
        ActiveClient != null;

    private bool _reconnectEnabled;
    private float _nextReconnectTime;

    private const float ReconnectInterval = 5f;

    private Task<MqttClient> _reconnectTask;

    private readonly Dictionary<
        MqttClient.MqttMsgPublishEventHandler,
        HashSet<string>> _subscriptions =
        new Dictionary<
            MqttClient.MqttMsgPublishEventHandler,
            HashSet<string>>();

    void Start()
    {
        if (_instance == null)
        {
            _instance = this;

            if (transform.parent == null)
                DontDestroyOnLoad(gameObject);
        }

        if (!string.IsNullOrWhiteSpace(
            PlayerPrefs.GetString("MQTTHost")))
        {
            MqttHostname = PlayerPrefs.GetString("MQTTHost");
        }

        if (!string.IsNullOrWhiteSpace(
            PlayerPrefs.GetString("MQTTUsername")))
        {
            MqttUsername = PlayerPrefs.GetString("MQTTUsername");
        }

        if (!string.IsNullOrWhiteSpace(
            PlayerPrefs.GetString("MQTTPassword")))
        {
            MqttPassword = PlayerPrefs.GetString("MQTTPassword");
        }

        if (AutoConnect)
            Connect();
    }

    void Update()
    {
        // Process completed background connection attempts.
        if (_reconnectTask != null)
        {
            if (!_reconnectTask.IsCompleted)
                return;

            CompleteReconnect();
            return;
        }

        if (!_reconnectEnabled || IsConnected)
            return;

        if (Time.realtimeSinceStartup < _nextReconnectTime)
            return;

        BeginReconnect();
    }

    // Preserve the existing synchronous public connection method.
    public bool Connect()
    {
        _reconnectEnabled = true;

        _nextReconnectTime =
            Time.realtimeSinceStartup + ReconnectInterval;

        if (IsConnected)
            return true;

        if (_reconnectTask != null)
            return false;

        try
        {
            Debug.Log(
                $"Trying to connect to {MqttHostname}:{MqttPort}"
            );

            MqttClient connectedClient = CreateConnectedClient(
                MqttHostname,
                MqttPort,
                MqttUsername,
                MqttPassword,
                ConnectionID
            );

            InstallClient(connectedClient);

            Debug.Log("Connection successful: " + IsConnected);

            return IsConnected;
        }
        catch (Exception e)
        {
            Debug.LogWarning(
                "MQTT connection error: " + e.Message
            );

            return false;
        }
    }

    // Start automatic reconnection on a background thread.
    private void BeginReconnect()
    {
        if (_reconnectTask != null)
            return;

        Debug.Log(
            "MQTT disconnected. Attempting background reconnection..."
        );

        // Capture settings before entering the background thread.
        string hostname = MqttHostname;
        int port = MqttPort;
        string username = MqttUsername;
        string password = MqttPassword;
        string clientId = ConnectionID;

        _reconnectTask = Task.Run(() =>
            CreateConnectedClient(
                hostname,
                port,
                username,
                password,
                clientId
            )
        );
    }

    // This method does not access Unity APIs.
    private static MqttClient CreateConnectedClient(
        string hostname,
        int port,
        string username,
        string password,
        string clientId)
    {
        MqttClient client = new MqttClient(
            hostname,
            port,
            false,
            null,
            null,
            MqttSslProtocols.None
        );

        try
        {
            if (string.IsNullOrWhiteSpace(username))
            {
                client.Connect(clientId);
            }
            else
            {
                client.Connect(clientId, username, password);
            }

            if (!client.IsConnected)
            {
                throw new InvalidOperationException(
                    "MQTT broker did not accept the connection."
                );
            }

            return client;
        }
        catch
        {
            DisconnectClient(client);
            throw;
        }
    }

    // Runs on Unity's main thread.
    private void CompleteReconnect()
    {
        Task<MqttClient> completedTask = _reconnectTask;
        _reconnectTask = null;

        _nextReconnectTime =
            Time.realtimeSinceStartup + ReconnectInterval;

        if (completedTask.IsCanceled)
            return;

        if (completedTask.IsFaulted)
        {
            Debug.LogWarning(
                "MQTT reconnection failed: " +
                completedTask.Exception.GetBaseException().Message
            );

            return;
        }

        try
        {
            InstallClient(completedTask.Result);

            Debug.Log(
                "MQTT reconnection successful: " + IsConnected
            );
        }
        catch (Exception e)
        {
            Debug.LogWarning(
                "MQTT subscription restoration failed: " +
                e.Message
            );
        }
    }

    private void InstallClient(MqttClient newClient)
    {
        MqttClient oldClient = _client;

        if (oldClient != null)
        {
            foreach (var handler in _subscriptions.Keys)
            {
                oldClient.MqttMsgPublishReceived -= handler;
            }

            // Avoid blocking Unity during old-client cleanup.
            _ = Task.Run(() => DisconnectClient(oldClient));
        }

        _client = newClient;

        foreach (var handler in _subscriptions.Keys)
        {
            _client.MqttMsgPublishReceived += handler;
        }

        try
        {
            RestoreSubscriptions();
        }
        catch
        {
            foreach (var handler in _subscriptions.Keys)
            {
                newClient.MqttMsgPublishReceived -= handler;
            }

            _client = null;

            _ = Task.Run(() => DisconnectClient(newClient));

            throw;
        }
    }

    public void Subscribe(
        MqttClient.MqttMsgPublishEventHandler handler,
        params string[] subscriptions)
    {
        if (subscriptions.Length == 0)
            subscriptions = new[] { WildcardTopic };

        // Multiple local handlers share a single broker subscription per topic.
        var added = UnclaimedTopics(subscriptions);
        if (!_subscriptions.TryGetValue(handler, out var topics))
        {
            topics = new HashSet<string>();
            _subscriptions.Add(handler, topics);

            if (_client != null)
            {
                _client.MqttMsgPublishReceived += handler;
            }
        }

        try
        {
            SubscribeToTopics(added);
            topics.UnionWith(subscriptions);
        }
        catch
        {
            if (topics.Count == 0)
                Unsubscribe(handler);
            throw;
        }
    }

    private string[] UnclaimedTopics(IEnumerable<string> candidates)
    {
        var remaining = new HashSet<string>(candidates);
        foreach (var active in _subscriptions.Values)
            remaining.ExceptWith(active);
        var result = new string[remaining.Count];
        remaining.CopyTo(result);
        return result;
    }

    private void SubscribeToTopics(string[] topics)
    {
        if (!IsConnected || topics.Length == 0)
            return;

        byte[] qosLevels = new byte[topics.Length];

        for (int i = 0; i < topics.Length; i++)
        {
            qosLevels[i] =
                MqttMsgBase.QOS_LEVEL_AT_LEAST_ONCE;
        }

        _client.Subscribe(topics, qosLevels);

        Debug.Log(
            $"Subscribed to messages: {string.Join(", ", topics)}"
        );
    }

    private void RestoreSubscriptions()
    {
        HashSet<string> allTopics = new HashSet<string>();

        foreach (var topics in _subscriptions.Values)
        {
            foreach (string topic in topics)
                allTopics.Add(topic);
        }

        if (allTopics.Count == 0)
            return;

        string[] topicsToRestore = new string[allTopics.Count];

        allTopics.CopyTo(topicsToRestore);

        SubscribeToTopics(topicsToRestore);

        Debug.Log("MQTT subscription restoration requested.");
    }

    public void Unsubscribe(
        MqttClient.MqttMsgPublishEventHandler handler)
    {
        if (!_subscriptions.TryGetValue(handler, out var topics))
            return;

        _subscriptions.Remove(handler);
        var client = _client;
        if (client != null)
            client.MqttMsgPublishReceived -= handler;

        var unused = UnclaimedTopics(topics);
        if (unused.Length > 0 && client != null && client.IsConnected)
        {
            try
            {
                client.Unsubscribe(unused);
            }
            catch (Exception e)
            {
                // Local disposal must still finish if the transport drops during teardown.
                Debug.LogWarning("MQTT unsubscribe failed: " + e.Message);
            }
        }

        Debug.Log("Unsubscribed from messages");
    }

    public void Publish(string topic, string msg)
    {
        if (!IsConnected)
            return;

        try
        {
            _client.Publish(
                topic,
                System.Text.Encoding.UTF8.GetBytes(msg),
                MqttMsgBase.QOS_LEVEL_AT_MOST_ONCE,
                false
            );
        }
        catch (Exception e)
        {
            Debug.LogWarning(
                "MQTT publish failed: " + e.Message
            );
        }
    }

    // Network cleanup without Unity API calls.
    private static void DisconnectClient(MqttClient client)
    {
        if (client == null)
            return;

        try
        {
            if (client.IsConnected)
                client.Disconnect();
        }
        catch
        {
            // Best-effort network cleanup.
        }
    }

    void OnDestroy()
    {
        _reconnectEnabled = false;

        MqttClient clientToClose = _client;
        _client = null;

        if (clientToClose != null)
        {
            foreach (var handler in _subscriptions.Keys)
            {
                clientToClose.MqttMsgPublishReceived -= handler;
            }

            _ = Task.Run(() => DisconnectClient(clientToClose));
        }

        // Clean up any connection attempt that finishes
        // after the Unity object has been destroyed.
        Task<MqttClient> pendingTask = _reconnectTask;
        _reconnectTask = null;

        if (pendingTask != null)
        {
            _ = pendingTask.ContinueWith(task =>
            {
                if (task.Status == TaskStatus.RanToCompletion)
                {
                    DisconnectClient(task.Result);
                }
                else if (task.IsFaulted)
                {
                    // Observe the exception.
                    _ = task.Exception;
                }
            }, TaskScheduler.Default);
        }

        _subscriptions.Clear();

        if (_instance == this)
            _instance = null;
    }
}

