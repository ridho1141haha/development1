using UnityEngine;

namespace Raveldis.P1.Character
{
    public enum MovementProfileType
    {
        Legacy,
        Responsive,
        Weighted
    }

    public enum AirControlProfileType
    {
        LegacyAir,
        BalancedAir,
        AgileAir
    }

    public enum GroundMovementState
    {
        Idle,
        Walking,
        Jogging,
        Sprinting
    }

    /// <summary>
    /// Konfigurasi movement P1.1-004: 3 profil ground (Legacy/Responsive/Weighted),
    /// 3 profil air control (LegacyAir/BalancedAir/AgileAir), dan parameter rotasi karakter.
    /// Parameter lompatan, gravitasi, coyote time, jump buffer, dan dimensi karakter tetap terkunci ke baseline P1.
    /// </summary>
    [System.Serializable]
    public sealed class MovementSettings
    {
        public MovementProfileType Profile = MovementProfileType.Responsive;
        public AirControlProfileType AirProfile = AirControlProfileType.BalancedAir;
        public bool EnableSprint = false;

        // Ground movement speeds (locked from P1.1-003)
        public float WalkSpeed = 1.8f;
        public float MoveSpeed = 4.7f;
        public float SprintSpeed = 6.2f;

        // Ground acceleration rates (m/s^2, locked from P1.1-003)
        public float Acceleration = 24f;
        public float Deceleration = 32f;
        public float DirectionReversal = 38f;

        // Air control rates (m/s^2)
        public float AirAcceleration = 8f;
        public float AirDeceleration = 6f;
        public float AirReversal = 8f;

        // Character visual rotation (deg/s)
        public float WalkRotationSpeed = 420f;
        public float JogRotationSpeed = 540f;
        public float SprintRotationSpeed = 420f;
        public float AirRotationSpeed = 270f;
        public float RotationMinSpeed = 0.10f;
        public bool ShowOrientationIndicator = true;

        // Analog joystick curve & sprint hysteresis
        public float JoystickDeadzone = 0.12f;
        public float WalkUpperThreshold = 0.40f;
        public float SprintThreshold = 0.90f;
        public float SprintReleaseThreshold = 0.78f;

        // Locked P1 baseline jump/physics constants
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

        public void ApplyProfile(
            MovementProfileType profile,
            bool enableSprint = false,
            AirControlProfileType airProfile = AirControlProfileType.BalancedAir)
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

            ApplyAirProfile(airProfile);
        }

        public void ApplyAirProfile(AirControlProfileType airProfile)
        {
            AirProfile = airProfile;
            switch (airProfile)
            {
                case AirControlProfileType.LegacyAir:
                    AirAcceleration = 0f;
                    AirDeceleration = 0f;
                    AirReversal = 0f;
                    AirRotationSpeed = 270f;
                    break;
                case AirControlProfileType.BalancedAir:
                    AirAcceleration = 8f;
                    AirDeceleration = 6f;
                    AirReversal = 8f;
                    AirRotationSpeed = 270f;
                    break;
                case AirControlProfileType.AgileAir:
                    AirAcceleration = 12f;
                    AirDeceleration = 9f;
                    AirReversal = 12f;
                    AirRotationSpeed = 360f;
                    break;
            }
        }
    }
}
