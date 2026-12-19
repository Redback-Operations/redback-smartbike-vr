using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using uPLibrary.Networking.M2Mqtt.Messages;

// Shared by the player input and standalone listener. No Unity APIs on receipt.
public sealed class BikeTelemetry : IDisposable
{
    private readonly object gate = new object();
    private readonly Mqtt mqtt;
    private readonly Func<object> currentClient;
    private readonly Func<long> clock;
    private readonly float maximum;
    private readonly double timeout;
    private readonly string speedTopic, cadenceTopic, controlTopic;
    private readonly string device;
    private object session;
    private bool disposed, braking;
    private Sample speed, cadence, turn, left, right;

    private struct Sample
    {
        public float Value;
        public long Time;

        public Sample(float value, long time)
        {
            Value = value;
            Time = time;
        }

        public float Read(long now, double seconds)
        {
            return (now - Time) / (double)Stopwatch.Frequency < seconds ? Value : 0f;
        }
    }

    public BikeTelemetry(Mqtt source)
        : this(() => source.ActiveClient, Stopwatch.GetTimestamp,
            source.maxSpeedMetresPerSecond, source.telemetryTimeoutSeconds)
    {
        mqtt = source;
        if (ValidDevice(device))
            mqtt.Subscribe(Receive, speedTopic, cadenceTopic, controlTopic,
                Mqtt.LeftTurnTopic, Mqtt.RightTurnTopic);
    }

    public BikeTelemetry(Func<object> client, Func<long> ticks, float maxSpeed, double seconds)
    {
        currentClient = client;
        clock = ticks;
        maximum = maxSpeed > 0 && !float.IsInfinity(maxSpeed) ? maxSpeed : 0;
        timeout = seconds > 0 && !double.IsInfinity(seconds) ? seconds : 0;
        device = Mqtt.DeviceId;
        speedTopic = Mqtt.SpeedTopic;
        cadenceTopic = Mqtt.CadenceTopic;
        controlTopic = Mqtt.ControlTopic;
    }

    private static bool ValidDevice(string id)
    {
        return !string.IsNullOrWhiteSpace(id) && id.IndexOfAny(new[] { '/', '#', '+', '\0' }) < 0;
    }

    private object SyncSession()
    {
        object client = disposed || device != Mqtt.DeviceId ? null : currentClient();
        if (!ReferenceEquals(session, client))
        {
            session = client;
            speed = cadence = turn = left = right = default;
            braking = false;
        }
        return client;
    }

    public void Receive(object sender, MqttMsgPublishEventArgs e)
    {
        if (sender == null || e == null || e.Retain || e.Message == null ||
            e.Message.Length > 4096 || !ValidDevice(device))
            return;

        lock (gate)
        {
            if (!ReferenceEquals(sender, SyncSession()))
                return;

            string topic = e.Topic;
            bool isLeft = topic == Mqtt.LeftTurnTopic;
            bool isRight = topic == Mqtt.RightTurnTopic;
            if (!isLeft && !isRight && topic != speedTopic &&
                topic != cadenceTopic && topic != controlTopic)
                return;

            long now = clock();
            string text;
            try { text = Utf8.GetString(e.Message); }
            catch (DecoderFallbackException) { return; }

            if (isLeft || isRight)
            {
                string signal = text.Trim();
                if (signal != "LOW" && signal != (isLeft ? "LEFT" : "RIGHT"))
                    return;
                if (isLeft) left = new Sample(signal == "LEFT" ? -1 : 0, now);
                else right = new Sample(signal == "RIGHT" ? 1 : 0, now);
                return;
            }

            if (!TryParse(text, out var packet))
                return;

            if (topic == cadenceTopic)
            {
                // Pedal animation multiplies RPM by six.
                if (packet.Value.HasValue && packet.Value.Value <= float.MaxValue / 6f &&
                    !packet.Speed.HasValue && !packet.Turn.HasValue && !packet.Brake.HasValue)
                    cadence = new Sample(packet.Value.Value, now);
                return;
            }

            if (packet.Value.HasValue && (topic != speedTopic || packet.Speed.HasValue))
                return;
            float? measured = packet.Speed ?? packet.Value;
            if (measured > maximum)
                return;

            // Brake stays latched until explicit release. Release never restores speed.
            braking = packet.Brake ?? braking;
            if (braking) speed = default;
            else if (measured.HasValue) speed = new Sample(measured.Value, now);
            if (packet.Turn.HasValue) turn = new Sample(Math.Sign(packet.Turn.Value), now);
        }
    }

    public void Read(out float metresPerSecond, out float steering, out float rpm)
    {
        lock (gate)
        {
            SyncSession();
            long now = clock();
            metresPerSecond = speed.Read(now, timeout);
            rpm = cadence.Read(now, timeout);
            steering = right.Read(now, timeout);
            if (steering == 0) steering = left.Read(now, timeout);
            if (steering == 0) steering = turn.Read(now, timeout);
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
            SyncSession();
        }
        if (mqtt != null) mqtt.Unsubscribe(Receive);
    }

    private struct Packet
    {
        public float? Speed, Turn, Value;
        public bool? Brake;
    }

    private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);

    // Flat telemetry objects only. Anchor each member to the previous delimiter.
    private const string Space = @"[ \t\r\n]*";
    private const string Number = @"-?(?:0|[1-9][0-9]*)(?:\.[0-9]+)?(?:[eE][+-]?[0-9]+)?";
    private const string JsonString = @"""(?:[^""\\\x00-\x1f]|\\(?:[""\\/bfnrt]|u[0-9a-fA-F]{4}))*""";
    private static readonly Regex Member = new Regex(
        @"\G" + Space + @"""([a-zA-Z0-9_.-]+)""" + Space + ":" + Space +
        "(" + Number + "|true|false|null|" + JsonString + ")" + Space + "([,}])");

    private static bool TryParse(string text, out Packet packet)
    {
        packet = default;
        text = text.Trim(' ', '\t', '\r', '\n');
        if (text.Length < 2 || text[0] != '{') return false;
        var keys = new HashSet<string>(StringComparer.Ordinal);
        int index = 1;
        while (index < text.Length)
        {
            Match member = Member.Match(text, index);
            if (!member.Success) return false;
            string key = member.Groups[1].Value;
            string token = member.Groups[2].Value;
            if (!keys.Add(key)) return false;
            switch (key)
            {
                case "brake":
                    if (token != "true" && token != "false") return false;
                    packet.Brake = token == "true";
                    break;
                case "speed":
                case "turn":
                case "value":
                    if (!float.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture,
                        out float number) || float.IsInfinity(number) || float.IsNaN(number) ||
                        (key != "turn" && number < 0)) return false;
                    if (key == "speed") packet.Speed = number;
                    else if (key == "turn") packet.Turn = number;
                    else packet.Value = number;
                    break;
            }
            index += member.Length;
            if (member.Groups[3].Value == "}")
                return index == text.Length && (packet.Speed.HasValue || packet.Value.HasValue ||
                    packet.Turn.HasValue || packet.Brake.HasValue);
        }
        return false;
    }
}
