using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using Gameplay.BikeMovement;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using uPLibrary.Networking.M2Mqtt;
using Object = UnityEngine.Object;

public class MqttMovementIntegrationTests
{
    [Test]
    public void CitySceneSelectsRealisticMover()
    {
        const string path = "Assets/Scenes/CityScene.unity";
        var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path);
        bool openedHere = !scene.IsValid();
        if (openedHere)
            scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        else if (!scene.isLoaded)
            Assert.Ignore("CityScene is unloaded in the current scene setup.");
        try
        {
            var manager = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<NetworkManagement>(true))
                .Single(m => m.NetworkPlayer != null);
            var prefab = manager.NetworkPlayer;
            Assert.AreEqual("Assets/Prefabs/Player_New.prefab", AssetDatabase.GetAssetPath(prefab));
            Assert.IsNotNull(prefab.GetComponent<NetworkPlayer>());
            var player = new SerializedObject(prefab.GetComponent<PlayerController>());
            Assert.IsTrue(player.FindProperty("overridePlayerPrefs").boolValue);
            var handler = (GameObject)player.FindProperty("bikeMovementHandler").objectReferenceValue;
            Assert.IsNotNull(handler.GetComponent<RealisticBikeController>());
        }
        finally
        {
            if (openedHere) EditorSceneManager.CloseScene(scene, true);
        }
    }

    // Inject the rig without running Start, which would read saved broker credentials.
    private static void SetField(object target, string name, object value)
    {
        target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)
            .SetValue(target, value);
    }

    private static WheelCollider Wheel(Transform parent, float z)
    {
        var wheel = new GameObject("Test wheel").AddComponent<WheelCollider>();
        wheel.transform.SetParent(parent);
        wheel.transform.localPosition = Vector3.forward * z;
        wheel.radius = 0.35f;
        return wheel;
    }

    [Test]
    public void LoopbackRealisticMovementAndRecovery()
    {
        if (Environment.GetEnvironmentVariable("REDBACK_LOCAL_MQTT") != "1")
            Assert.Ignore("Opt in only with a dedicated loopback broker. See Design/Testing/PR156.");

        Assert.IsNull(Mqtt.Instance, "Run in a clean Edit Mode session.");
        var singleton = typeof(Mqtt).GetField("_instance", BindingFlags.NonPublic | BindingFlags.Static);
        var root = new GameObject("Local MQTT test");
        MQTTInput input = null;
        var mqtt = root.AddComponent<Mqtt>();
        try
        {
            singleton.SetValue(null, mqtt);
            mqtt.MqttHostname = "127.0.0.1";
            mqtt.MqttPort = 1883;
            Assert.IsTrue(mqtt.Connect());
            var body = root.AddComponent<Rigidbody>();
            var player = root.AddComponent<PlayerController>();
            var bike = root.AddComponent<Bike>();
            var front = bike.frontWheelCollider = Wheel(root.transform, 0.6f);
            var rear = bike.rearWheelCollider = Wheel(root.transform, -0.6f);
            bike.frontWheelTransform = front.transform;
            bike.rearWheelTransform = rear.transform;
            bike.frontHandlePivot = front.transform;
            bike.pedalTransform = new GameObject("Pedal").transform;
            bike.pedalTransform.SetParent(root.transform);
            SetField(root.AddComponent<BikeSelector>(), "_currentBike", bike);
            var mover = root.AddComponent<RealisticBikeController>();
            mover.Init(root);
            SetField(player, "_bikeMover", mover);
            input = new MQTTInput();
            SetField(player, "_playerInput", input);

            int received = 0;
            MqttClient.MqttMsgPublishEventHandler count = (_, e) =>
            {
                if (e.Topic == Mqtt.SpeedTopic || e.Topic == Mqtt.ControlTopic)
                    Interlocked.Increment(ref received);
            };
            mqtt.Subscribe(count, Mqtt.SpeedTopic, Mqtt.ControlTopic);
            mqtt.Subscribe(count, Mqtt.SpeedTopic, Mqtt.ControlTopic);

            void Tick(float expected)
            {
                player.Tick(0.02f);
                Assert.AreEqual(expected, mover.Speed);
                Debug.Log($"Rig target {mover.Speed} m/s, motor {rear.motorTorque} Nm, " +
                    $"front brake {front.brakeTorque} Nm, steer {front.steerAngle} degrees");
            }

            int sent = 0;
            void Send(string topic, string payload, float expected)
            {
                sent++;
                mqtt.Publish(topic, payload);
                Assert.IsTrue(SpinWait.SpinUntil(() => Volatile.Read(ref received) >= sent, 2000),
                    "No loopback delivery for " + payload);
                Assert.AreEqual(sent, Volatile.Read(ref received));
                Tick(expected);
            }

            void Speed(int speed)
            {
                long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                Send(Mqtt.SpeedTopic, "{\"ts\":" + now + ",\"speed\":" + speed + "}", speed);
            }

            Tick(0);
            Speed(6);
            Assert.Greater(rear.motorTorque, 0);
            Speed(12);
            // The following turn publish acts as an ordered delivery marker.
            mqtt.Publish("bike/000002/speed", "{\"speed\":9}");
            Send(Mqtt.ControlTopic, "{\"turn\":1}", 12);
            Assert.Greater(front.steerAngle, 0);
            Send(Mqtt.SpeedTopic, "{\"speed\":-1}", 12);
            Send(Mqtt.SpeedTopic, "{\"speed\":45}", 12);
            Send(Mqtt.SpeedTopic, "{\"speed\":2,}", 12);
            Send(Mqtt.SpeedTopic, "{\"speed\":\"4\"}", 12);
            body.velocity = Vector3.forward * 4;
            Send(Mqtt.ControlTopic, "{\"brake\":true,\"turn\":0}", 0);
            Assert.AreEqual(0, front.steerAngle);
            Assert.AreEqual(0, rear.motorTorque);
            Assert.Greater(front.brakeTorque, 0);
            Send(Mqtt.ControlTopic, "{\"brake\":false}", 0);
            Speed(8);
            Assert.AreEqual(0, front.brakeTorque);
            Assert.IsTrue(SpinWait.SpinUntil(() => input.LiveSpeed == 0, 4000));
            Tick(0);
            Assert.Greater(front.brakeTorque, 0);
            Speed(7);

            // The test driver stops and restarts its own broker on this signal.
            Debug.Log("PR156 awaiting local broker restart");
            Assert.IsTrue(SpinWait.SpinUntil(() => !mqtt.IsConnected, 15000));
            Tick(0);
            Assert.Greater(front.brakeTorque, 0);
            var update = typeof(Mqtt).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsTrue(SpinWait.SpinUntil(() =>
            {
                update.Invoke(mqtt, null);
                return mqtt.IsConnected;
            }, 15000), "Automatic reconnect failed");
            Tick(0);
            Send(Mqtt.ControlTopic, "{\"turn\":-1}", 0);
            Assert.Less(front.steerAngle, 0);
            Speed(9);
            Speed(0);
            mqtt.Unsubscribe(count);
            mqtt.Unsubscribe(count); // Idempotent, with the movement consumer still active.
            mqtt.Publish(Mqtt.ControlTopic, "{\"turn\":0,\"speed\":1}");
            Assert.IsTrue(SpinWait.SpinUntil(() => input.LiveSpeed == 1, 2000));
            mqtt.Publish(Mqtt.ControlTopic, "{\"speed\":0}");
            Assert.IsTrue(SpinWait.SpinUntil(() => input.LiveSpeed == 0, 2000));
            Assert.AreEqual(sent, Volatile.Read(ref received));
        }
        finally
        {
            input?.Dispose();
            typeof(Mqtt).GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(mqtt, null);
            singleton.SetValue(null, null);
            Object.DestroyImmediate(root);
        }
    }
}
