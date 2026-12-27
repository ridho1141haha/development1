using UnityEngine;

namespace Raveldis.P1.Cam
{
    /// <summary>
    /// Kamera orbit third-person dengan batas pitch dan sphere-cast anti-tembus dinding.
    /// </summary>
    public sealed class ThirdPersonCamera
    {
        private readonly Camera view;
        private readonly float distance;
        private readonly float minPitch;
        private readonly float maxPitch;
        private readonly float collisionRadius;

        public float Yaw { get; private set; }
        public float Pitch { get; private set; }

        public ThirdPersonCamera(
            Camera view,
            float initialPitch = 22f,
            float minPitch = 12f,
            float maxPitch = 62f,
            float distance = 5.5f,
            float collisionRadius = 0.18f)
        {
            this.view = view;
            this.Pitch = initialPitch;
            this.minPitch = minPitch;
            this.maxPitch = maxPitch;
            this.distance = distance;
            this.collisionRadius = collisionRadius;
        }

        public void ApplyLook(Vector2 look)
        {
            Yaw += look.x;
            Pitch = Mathf.Clamp(Pitch - look.y, minPitch, maxPitch);
        }

        public void UpdateTransform(Vector3 playerPosition)
        {
            Quaternion rot = Quaternion.Euler(Pitch, Yaw, 0f);
            Vector3 pivot = playerPosition + Vector3.up * 1.4f;
            Vector3 back = rot * Vector3.back;
            float dist = Physics.SphereCast(pivot, collisionRadius, back, out var wall, distance)
                ? Mathf.Max(0.1f, wall.distance - 0.1f)
                : distance;
            view.transform.SetPositionAndRotation(pivot + back * dist, rot);
        }
    }
}
