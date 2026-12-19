using System.Diagnostics;
using System.Text;
using NUnit.Framework;
using uPLibrary.Networking.M2Mqtt.Messages;

public class BikeTelemetryTests
{
    private object client;
    private long ticks;
    private BikeTelemetry telemetry;

    [SetUp]
    public void Setup()
    {
        client = new object();
        ticks = 0;
        telemetry = new BikeTelemetry(() => client, () => ticks, 12, 2);
    }

    private void Send(string json, string topic = null, bool retained = false, object sender = null)
    {
        telemetry.Receive(sender ?? client, new MqttMsgPublishEventArgs(
            topic ?? Mqtt.SpeedTopic, Encoding.UTF8.GetBytes(json), false, 1, retained));
    }

    private void Check(float speed, float steering = 0, float cadence = 0)
    {
        telemetry.Read(out float actual, out float turn, out float rpm);
        Assert.AreEqual(speed, actual);
        Assert.AreEqual(steering, turn);
        Assert.AreEqual(cadence, rpm);
    }

    [TestCase("{'speed':7}")]
    [TestCase("{\"speed\":7,}")]
    [TestCase("{\"speed\":7")]
    [TestCase("{\"speed\":7} extra")]
    [TestCase("{\"speed\":7,\"speed\":8}")]
    [TestCase("{\"speed\":7,\"brake\":1}")]
    [TestCase("{\"speed\":7,\"turn\":null}")]
    [TestCase("{\"speed\":\"7\"}")]
    [TestCase("{\"speed\":01}")]
    [TestCase("{\"speed\":NaN}")]
    [TestCase("{\"speed\":Infinity}")]
    [TestCase("{\"speed\":1e999}")]
    [TestCase("{\"speed\":-1}")]
    [TestCase("{\"speed\":12.1}")]
    [TestCase("{\"nested\":{\"speed\":3}}")]
    [TestCase("{\"ts\":1}")]
    public void InvalidDoesNotChangeOrRefresh(string packet)
    {
        Send("{\"value\":5}");
        ticks = Stopwatch.Frequency;
        Send(packet);
        Check(5);
        ticks *= 2;
        Check(0);
    }

    [Test]
    public void PartialControlsAndBraking()
    {
        Send(" { \"ts\":123, \"speed\":1.2e1 } ");
        Send("{\"turn\":-2}", Mqtt.ControlTopic);
        Check(12, -1);
        Send("{\"brake\":true}", Mqtt.ControlTopic);
        Send("{\"value\":8}");
        Check(0, -1);
        Send("{\"brake\":false}", Mqtt.ControlTopic);
        Check(0, -1);
        Send("{\"speed\":4.5}");
        Check(4.5f, -1);
    }

    [Test]
    public void ChannelsExpireIndependently()
    {
        Send("{\"value\":6}");
        ticks = Stopwatch.Frequency;
        Send("{\"value\":80}", Mqtt.CadenceTopic);
        Send("RIGHT", Mqtt.RightTurnTopic);
        ticks *= 2;
        Check(0, 1, 80);
        Send("{\"turn\":0}", Mqtt.ControlTopic);
        Check(0, 1, 80);
        ticks += Stopwatch.Frequency;
        Check(0);
        Send("{\"value\":3}");
        Check(3);
    }

    [Test]
    public void DisconnectAndFastReplacementInvalidateAllChannels()
    {
        Send("{\"speed\":5,\"turn\":1}");
        Send("{\"value\":60}", Mqtt.CadenceTopic);
        object old = client;
        client = new object();
        Send("{\"speed\":8}", sender: old);
        Send("{\"speed\":7}", retained: true);
        Send("{\"value\":6}", "bike/other/speed");
        Check(0);
        Send("{\"speed\":3}");
        Check(3);
        client = null;
        Check(0);
        client = new object();
        Send("{\"turn\":-1}", Mqtt.ControlTopic);
        Check(0, -1);
        telemetry.Dispose();
        Send("{\"speed\":5}");
        Check(0);
    }

    [Test]
    public void InvalidUtf8OrOversizedMetadataCannotHideInValidControls()
    {
        byte[] bytes = Encoding.UTF8.GetBytes("{\"speed\":4,\"name\":\"X\"}");
        bytes[bytes.Length - 3] = 0xff;
        telemetry.Receive(client, new MqttMsgPublishEventArgs(
            Mqtt.SpeedTopic, bytes, false, 1, false));
        Send("{\"speed\":5,\"name\":\"" + new string('x', 4096) + "\"}");
        Check(0);
    }

    [TestCase("+")]
    [TestCase("bike/#")]
    [TestCase("a/b")]
    [TestCase("")]
    public void InvalidDeviceCannotAcceptEvenMatchingTopic(string id)
    {
        string original = Mqtt.DeviceId;
        try
        {
            Mqtt.DeviceId = id;
            Setup();
            Send("{\"speed\":5}");
            Check(0);
        }
        finally
        {
            Mqtt.DeviceId = original;
        }
    }

    [Test]
    public void PartialUpdateAfterPauseCannotReviveSpeed()
    {
        Send("{\"speed\":12}");
        ticks = 10 * Stopwatch.Frequency;
        Send("{\"turn\":1}", Mqtt.ControlTopic);
        Check(0, 1);
        Send("{\"speed\":2}");
        Check(2, 1);
    }

    [Test]
    public void SteeringCannotExtendSpeedLifetime()
    {
        Send("{\"speed\":12}");
        ticks = 2 * Stopwatch.Frequency - 1;
        Send("{\"turn\":1}", Mqtt.ControlTopic);
        Check(12, 1);
        ticks++;
        Check(0, 1);
    }

    [TestCase(0f, 3d)]
    [TestCase(float.PositiveInfinity, 3d)]
    [TestCase(float.NaN, 3d)]
    [TestCase(12f, 0d)]
    [TestCase(12f, double.NaN)]
    [TestCase(12f, double.PositiveInfinity)]
    public void InvalidSettingsPreventForwardMotion(float maximum, double timeout)
    {
        telemetry = new BikeTelemetry(() => client, () => ticks, maximum, timeout);
        Send("{\"speed\":5}");
        Check(0);
    }

    [Test]
    public void RejectWrongTopicsAndAmbiguousSpeedWithoutClearingBrake()
    {
        Send("{\"brake\":true}", Mqtt.ControlTopic);
        Send("{\"brake\":false}", Mqtt.ControlTopic + "/other");
        Send("{\"brake\":false}", "bike/another/control");
        Send("{\"brake\":false,\"value\":5,\"speed\":6}");
        Send("{\"speed\":5}");
        Check(0);
        Send("{\"brake\":false}", Mqtt.ControlTopic);
        Send("{\"speed\":5}");
        Check(5);
    }
}
