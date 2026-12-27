using Raveldis.P1.Core;
using UnityEngine;

namespace Raveldis.P1.Character
{
    /// <summary>
    /// Menjalankan simulasi gerak (Legacy instan atau Responsive/Weighted dengan acceleration/deceleration/reversal),
    /// gravitasi, coyote time, dan jump buffer pada CharacterController.
    /// </summary>
    public sealed class CharacterMotor
    {
        private readonly CharacterController controller;
        private readonly MovementSettings settings;

        private Vector3 horizontalVelocity;
        private bool analogSprintActive;
        private float vertical;
        private float grace;
        private float buffered;

        public CharacterController Controller => controller;
        public bool IsGrounded => controller.isGrounded;
        public Vector3 Position => controller.transform.position;
        public Vector3 HorizontalVelocity => horizontalVelocity;
        public float HorizontalSpeed => horizontalVelocity.magnitude;
        public GroundMovementState MovementState { get; private set; } = GroundMovementState.Idle;

        public CharacterMotor(CharacterController controller, MovementSettings settings)
        {
            this.controller = controller;
            this.settings = settings;
        }

        public void Step(in PlayerInputFrame input, float yaw, float dt)
        {
            buffered = input.JumpPressed ? settings.JumpBuffer : buffered - dt;
            grace = controller.isGrounded ? settings.CoyoteTime : grace - dt;

            if (controller.isGrounded && vertical < 0f)
                vertical = settings.GroundVerticalVelocity;

            if (buffered > 0f && grace > 0f)
            {
                vertical = settings.JumpVelocity;
                grace = buffered = 0f;
            }

            vertical -= settings.Gravity * dt;

            Vector3 horizontalStep;
            if (settings.Profile == MovementProfileType.Legacy)
            {
                // Jalur Legacy identik 100% dengan baseline P1
                Vector3 forward = Quaternion.Euler(0f, yaw, 0f) * new Vector3(input.Move.x, 0f, input.Move.y);
                horizontalVelocity = forward * settings.MoveSpeed;
                MovementState = horizontalVelocity.sqrMagnitude > 0.0001f ? GroundMovementState.Jogging : GroundMovementState.Idle;
                horizontalStep = horizontalVelocity;
            }
            else
            {
                Vector3 targetVelocity = ComputeTargetHorizontalVelocity(in input, yaw);
                float rate;
                if (targetVelocity.sqrMagnitude < 0.0001f)
                {
                    rate = settings.Deceleration;
                }
                else if (horizontalVelocity.sqrMagnitude > 0.0001f && Vector3.Dot(horizontalVelocity, targetVelocity) < 0f)
                {
                    rate = settings.DirectionReversal;
                }
                else if (targetVelocity.sqrMagnitude < horizontalVelocity.sqrMagnitude)
                {
                    rate = settings.Deceleration;
                }
                else
                {
                    rate = settings.Acceleration;
                }

                horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, targetVelocity, rate * dt);
                if (horizontalVelocity.sqrMagnitude < 0.000001f)
                    horizontalVelocity = Vector3.zero;

                horizontalStep = horizontalVelocity;
            }

            controller.Move((horizontalStep + Vector3.up * vertical) * dt);
        }

        private Vector3 ComputeTargetHorizontalVelocity(in PlayerInputFrame input, float yaw)
        {
            if (input.HasAnalogStick)
            {
                float mag = Mathf.Clamp01(input.AnalogMagnitude);
                if (mag <= settings.JoystickDeadzone)
                {
                    analogSprintActive = false;
                    MovementState = GroundMovementState.Idle;
                    return Vector3.zero;
                }

                // Sprint hysteresis untuk analog joystick
                if (settings.EnableSprint)
                {
                    if (!analogSprintActive && mag >= settings.SprintThreshold)
                        analogSprintActive = true;
                    else if (analogSprintActive && mag < settings.SprintReleaseThreshold)
                        analogSprintActive = false;
                }
                else
                {
                    analogSprintActive = false;
                }

                float targetSpeed;
                if (analogSprintActive)
                {
                    targetSpeed = settings.SprintSpeed;
                    MovementState = GroundMovementState.Sprinting;
                }
                else if (mag <= settings.WalkUpperThreshold)
                {
                    float t = Mathf.InverseLerp(settings.JoystickDeadzone, settings.WalkUpperThreshold, mag);
                    targetSpeed = Mathf.Lerp(0f, settings.WalkSpeed, t);
                    MovementState = GroundMovementState.Walking;
                }
                else
                {
                    float upper = settings.EnableSprint ? settings.SprintThreshold : 1f;
                    float t = Mathf.InverseLerp(settings.WalkUpperThreshold, upper, mag);
                    targetSpeed = Mathf.Lerp(settings.WalkSpeed, settings.MoveSpeed, t);
                    MovementState = GroundMovementState.Jogging;
                }

                Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * new Vector3(input.Move.x, 0f, input.Move.y);
                if (dir.sqrMagnitude > 0.0001f) dir.Normalize();
                return dir * targetSpeed;
            }

            // Keyboard input
            analogSprintActive = false;
            if (input.Move.sqrMagnitude < 0.0001f)
            {
                MovementState = GroundMovementState.Idle;
                return Vector3.zero;
            }

            Vector3 kbDir = Quaternion.Euler(0f, yaw, 0f) * new Vector3(input.Move.x, 0f, input.Move.y);
            if (kbDir.sqrMagnitude > 0.0001f) kbDir.Normalize();

            // Prioritaskan Walk jika LeftCtrl dan LeftShift ditekan bersamaan
            if (input.WalkHeld)
            {
                MovementState = GroundMovementState.Walking;
                return kbDir * settings.WalkSpeed;
            }
            if (settings.EnableSprint && input.SprintHeld)
            {
                MovementState = GroundMovementState.Sprinting;
                return kbDir * settings.SprintSpeed;
            }

            MovementState = GroundMovementState.Jogging;
            return kbDir * settings.MoveSpeed;
        }

        public void ResetMomentum()
        {
            horizontalVelocity = Vector3.zero;
            analogSprintActive = false;
            MovementState = GroundMovementState.Idle;
            buffered = 0f;
        }

        public void ClearJumpBuffer() => buffered = 0f;

        public void TeleportAndResetVelocity(Vector3 position)
        {
            controller.enabled = false;
            controller.transform.position = position;
            controller.enabled = true;
            horizontalVelocity = Vector3.zero;
            analogSprintActive = false;
            MovementState = GroundMovementState.Idle;
            vertical = 0f;
            grace = 0f;
            buffered = 0f;
        }
    }
}
