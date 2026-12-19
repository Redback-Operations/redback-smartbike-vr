using System;
using UnityEngine;
using UnityEngine.XR;

namespace Gameplay.BikeMovement
{
    public interface IPlayerInput
    {
        Vector2 GetDirection();
    }

    public class AxisInput : IPlayerInput
    {
        public Vector2 GetDirection()
        {
            return new Vector2(
                Input.GetAxis("Horizontal"),
                Input.GetAxis("Vertical")
            );
        }
    }

    public class MQTTInput : IPlayerInput, IDisposable
    {
        private readonly BikeTelemetry telemetry = new BikeTelemetry(Mqtt.Instance);

        public float LiveSpeed
        {
            get
            {
                telemetry.Read(out float speed, out _, out _);
                return speed;
            }
        }

        public float LiveCadence
        {
            get
            {
                telemetry.Read(out _, out _, out float cadence);
                return cadence;
            }
        }

        public Vector2 GetDirection()
        {
            telemetry.Read(out float speed, out float turn, out _);
            return new Vector2(turn, speed);
        }

        public void Dispose() => telemetry.Dispose();
    }

    public class XRInput : IPlayerInput
    {
        private InputDevice _controller;

        public XRInput(InputDevice inputDevice)
        {
            _controller = inputDevice;
        }

        public Vector2 GetDirection()
        {
            if (_controller.TryGetFeatureValue(
                CommonUsages.primary2DAxis,
                out var direction))
            {
                return direction;
            }

            return Vector2.zero;
        }
    }
}

