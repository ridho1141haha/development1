using UnityEngine;

namespace Raveldis.P1.Character
{
    public enum MovementProfileType
    {
        Legacy,
        Responsive,
        Weighted
    }

    public enum GroundMovementState
    {
        Idle,
        Walking,
        Jogging,
        Sprinting
    }

    /// <summary>
    /// Konfigurasi movement P1.1-003 dengan 3 profil terukur: Legacy (kontrol baseline), Responsive (default), dan Weighted.
    /// Parameter lompatan, gravitasi, coyote time, jump buffer, dan dimensi karakter tetap dikunci ke baseline P1.
    /// </summary>
    [System.Serializable]
    public sealed class MovementSettings
    {
        public MovementProfileType Profile = MovementProfileType.Responsive;
        public bool EnableSprint = false;

        // Ground movement speeds
        public float WalkSpeed = 1.8f;
        public float MoveSpeed = 4.7f; // Jog speed (baseline 4.7 m/s)
        public float SprintSpeed = 6.2f;

        // Ground acceleration rates (m/s^2)
        public float Acceleration = 24f;
        public float Deceleration = 32f;
        public float DirectionReversal = 38f;

        // Analog joystick curve & sprint hysteresis
        public float JoystickDeadzone = 0.12f;
        public float WalkUpperThreshold = 0.40f;
        public float SprintThreshold = 0.90f;
        public float SprintReleaseThreshold = 0.78f;

        // Locked P1 baseline jump/physics constants (DO NOT CHANGE in P1.1-003)
        public float JumpVelocity = 6.8f;
        public float Gravity = 20f;
        public float CoyoteTime = 0.09f;
        public float JumpBuffer = 0.12f;
        public float GroundVerticalVelocity = -2f;
        public float MaxDeltaTime = 0.05f;

        public float CharacterHeight = 1.8f;
        public float CharacterRadius = 0.32f;
        public float StepOffset = 0.2f;
        public Vector3 SouthSpawn = new Vector3(0f, 0.08f, -9f);
        public Vector3 NorthSpawn = new Vector3(0f, 0.08f, 7f);
        public float FallThresholdY = -0.85f;

        public static MovementSettings CreateProfile(MovementProfileType profile, bool enableSprint = false)
        {
            var s = new MovementSettings
            {
                Profile = profile,
                EnableSprint = enableSprint
            };
            s.ApplyProfile(profile, enableSprint);
            return s;
        }

        public void ApplyProfile(MovementProfileType profile, bool enableSprint)
        {
            Profile = profile;
            EnableSprint = enableSprint;
            WalkSpeed = 1.8f;
            MoveSpeed = 4.7f;
            SprintSpeed = 6.2f;
            SprintThreshold = 0.90f;
            SprintReleaseThreshold = 0.78f;

            switch (profile)
            {
                case MovementProfileType.Legacy:
                    JoystickDeadzone = 0f;
                    Acceleration = 0f;
                    Deceleration = 0f;
                    DirectionReversal = 0f;
                    break;
                case MovementProfileType.Responsive:
                    JoystickDeadzone = 0.12f;
                    Acceleration = 24f;
                    Deceleration = 32f;
                    DirectionReversal = 38f;
                    break;
                case MovementProfileType.Weighted:
                    JoystickDeadzone = 0.12f;
                    Acceleration = 16f;
                    Deceleration = 20f;
                    DirectionReversal = 26f;
                    break;
            }
        }
    }
}
