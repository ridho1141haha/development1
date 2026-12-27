using UnityEngine;

namespace Raveldis.P1.Character
{
    /// <summary>
    /// Mengatur rotasi visual tubuh karakter agar menghadap arah gerak horizontal aktual.
    /// Terpisah sepenuhnya dari orientasi kamera dan perhitungan kecepatan CharacterMotor.
    /// </summary>
    public sealed class CharacterRotation
    {
        private readonly Transform bodyVisual;
        private readonly MovementSettings settings;

        public Quaternion CurrentRotation => bodyVisual != null ? bodyVisual.rotation : Quaternion.identity;
        public float FacingYaw => bodyVisual != null ? bodyVisual.eulerAngles.y : 0f;

        public CharacterRotation(Transform bodyVisual, MovementSettings settings)
        {
            this.bodyVisual = bodyVisual;
            this.settings = settings;
        }

        public void Tick(Vector3 horizontalVelocity, GroundMovementState state, bool isGrounded, float dt)
        {
            if (bodyVisual == null) return;

            // Saat diam atau kecepatan di bawah ambang minimum, pertahankan orientasi terakhir (tanpa jitter)
            float speedSq = horizontalVelocity.x * horizontalVelocity.x + horizontalVelocity.z * horizontalVelocity.z;
            float minSq = settings.RotationMinSpeed * settings.RotationMinSpeed;
            if (speedSq < minSq) return;

            Vector3 flatDir = new Vector3(horizontalVelocity.x, 0f, horizontalVelocity.z);
            Quaternion targetRot = Quaternion.LookRotation(flatDir, Vector3.up);

            float rotSpeed;
            if (!isGrounded)
            {
                rotSpeed = settings.AirRotationSpeed;
            }
            else
            {
                switch (state)
                {
                    case GroundMovementState.Walking:
                        rotSpeed = settings.WalkRotationSpeed;
                        break;
                    case GroundMovementState.Sprinting:
                        rotSpeed = settings.SprintRotationSpeed;
                        break;
                    default:
                        rotSpeed = settings.JogRotationSpeed;
                        break;
                }
            }

            bodyVisual.rotation = Quaternion.RotateTowards(bodyVisual.rotation, targetRot, rotSpeed * dt);
        }

        public void ResetFacing(bool isNorth)
        {
            if (bodyVisual == null) return;
            // Dari selatan menghadap utara (+Z, yaw 0); dari utara menghadap selatan (-Z, yaw 180)
            bodyVisual.rotation = isNorth ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
        }
    }
}
