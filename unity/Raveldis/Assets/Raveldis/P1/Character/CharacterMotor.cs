using Raveldis.P1.Core;
using UnityEngine;

namespace Raveldis.P1.Character
{
    /// <summary>
    /// Menjalankan simulasi gerak (ground & air control terpisah), gravitasi, coyote time, jump buffer,
    /// dan pelacakan eksplisit status Grounded vs JustLanded vs JumpCount.
    /// </summary>
    public sealed class CharacterMotor
    {
        private readonly CharacterController controller;
        private readonly MovementSettings settings;

        private Vector3 horizontalVelocity;
        private float maxAllowedAirSpeed;
        private bool wasGrounded = true;
        private bool hasJumpedSinceGrounded;
        private bool analogSprintActive;
        private float vertical;
        private float grace;
        private float buffered;

        public CharacterController Controller => controller;
        public bool IsGrounded => controller.isGrounded;
        public bool JustLanded { get; private set; }
        public bool JumpedThisFrame { get; private set; }
        public int TotalJumps { get; private set; }
        public float VerticalVelocity => vertical;
        public Vector3 Position => controller.transform.position;
        public Vector3 HorizontalVelocity => horizontalVelocity;
        public float HorizontalSpeed => horizontalVelocity.magnitude;
        public GroundMovementState MovementState { get; private set; } = GroundMovementState.Idle;

        public CharacterMotor(CharacterController controller, MovementSettings settings)
        {
            this.controller = controller;
            this.settings = settings;
            maxAllowedAirSpeed = settings.MoveSpeed;
        }

        public void Step(in PlayerInputFrame input, float yaw, float dt)
        {
            bool groundedNow = controller.isGrounded;

            // Refresh coyote time hanya saat benar-benar menapak tanah (bukan saat melayang atau baru melompat)
            if (groundedNow && vertical <= 0.05f)
            {
                grace = settings.CoyoteTime;
                hasJumpedSinceGrounded = false;
            }
            else
            {
                grace = Mathf.Max(0f, grace - dt);
            }

            // Satu tekanan menghasilkan satu buffer yang dikonsumsi sekali
            if (input.JumpPressed)
                buffered = settings.JumpBuffer;
            else
                buffered = Mathf.Max(0f, buffered - dt);

            if (groundedNow && vertical < 0f)
                vertical = settings.GroundVerticalVelocity;

            JumpedThisFrame = false;
            if (buffered > 0f && grace > 0f && !hasJumpedSinceGrounded)
            {
                vertical = settings.JumpVelocity;
                grace = 0f;
                buffered = 0f;
                hasJumpedSinceGrounded = true;
                JumpedThisFrame = true;
                TotalJumps++;
            }

            vertical -= settings.Gravity * dt;

            bool airborne = !groundedNow || JumpedThisFrame;
            if (airborne && wasGrounded)
            {
                float capBase = settings.EnableSprint ? settings.SprintSpeed : settings.MoveSpeed;
                maxAllowedAirSpeed = Mathf.Max(horizontalVelocity.magnitude, settings.MoveSpeed);
                maxAllowedAirSpeed = Mathf.Min(maxAllowedAirSpeed, capBase);
            }

            Vector3 horizontalStep;
            if (settings.Profile == MovementProfileType.Legacy && settings.AirProfile == AirControlProfileType.LegacyAir)
            {
                Vector3 forward = Quaternion.Euler(0f, yaw, 0f) * new Vector3(input.Move.x, 0f, input.Move.y);
                horizontalVelocity = forward * settings.MoveSpeed;
                MovementState = horizontalVelocity.sqrMagnitude > 0.0001f ? GroundMovementState.Jogging : GroundMovementState.Idle;
                horizontalStep = horizontalVelocity;
            }
            else if (airborne && settings.AirProfile != AirControlProfileType.LegacyAir)
            {
                Vector3 targetVelocity = ComputeTargetHorizontalVelocity(in input, yaw);
                float rate;
                if (targetVelocity.sqrMagnitude < 0.0001f)
                    rate = settings.AirDeceleration;
                else if (horizontalVelocity.sqrMagnitude > 0.0001f && Vector3.Dot(horizontalVelocity, targetVelocity) < 0f)
                    rate = settings.AirReversal;
                else if (targetVelocity.sqrMagnitude < horizontalVelocity.sqrMagnitude)
                    rate = settings.AirDeceleration;
                else
                    rate = settings.AirAcceleration;

                horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, targetVelocity, rate * dt);
                float curSpeed = horizontalVelocity.magnitude;
                if (curSpeed > maxAllowedAirSpeed)
                    horizontalVelocity = horizontalVelocity * (maxAllowedAirSpeed / curSpeed);
                if (horizontalVelocity.sqrMagnitude < 0.000001f)
                    horizontalVelocity = Vector3.zero;

                horizontalStep = horizontalVelocity;
            }
            else if (settings.Profile == MovementProfileType.Legacy)
            {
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
                    rate = settings.Deceleration;
                else if (horizontalVelocity.sqrMagnitude > 0.0001f && Vector3.Dot(horizontalVelocity, targetVelocity) < 0f)
                    rate = settings.DirectionReversal;
                else if (targetVelocity.sqrMagnitude < horizontalVelocity.sqrMagnitude)
                    rate = settings.Deceleration;
                else
                    rate = settings.Acceleration;

                horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, targetVelocity, rate * dt);
                if (horizontalVelocity.sqrMagnitude < 0.000001f)
                    horizontalVelocity = Vector3.zero;

                horizontalStep = horizontalVelocity;
            }

            controller.Move((horizontalStep + Vector3.up * vertical) * dt);

            bool groundedAfter = controller.isGrounded;
            JustLanded = !wasGrounded && groundedAfter && vertical <= 0.05f;
            wasGrounded = groundedAfter;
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

            analogSprintActive = false;
            if (input.Move.sqrMagnitude < 0.0001f)
            {
                MovementState = GroundMovementState.Idle;
                return Vector3.zero;
            }

            Vector3 kbDir = Quaternion.Euler(0f, yaw, 0f) * new Vector3(input.Move.x, 0f, input.Move.y);
            if (kbDir.sqrMagnitude > 0.0001f) kbDir.Normalize();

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
            grace = 0f;
            buffered = 0f;
            JustLanded = false;
            JumpedThisFrame = false;
            maxAllowedAirSpeed = settings.MoveSpeed;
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
            wasGrounded = true;
            hasJumpedSinceGrounded = false;
            JustLanded = false;
            JumpedThisFrame = false;
            maxAllowedAirSpeed = settings.MoveSpeed;
        }
    }
}
