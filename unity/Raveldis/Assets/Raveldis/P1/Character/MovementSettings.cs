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
        SoftAir,
        BalancedAir,
        BalancedPlus,
        AgileAir
    }

    public enum JumpTimingProfileType
    {
        Baseline,
        TimingA,
        TimingB,
        Forgiving
    }

    public enum GroundMovementState
    {
        Idle,
        Walking,
        Jogging,
        Sprinting
    }

    /// <summary>
    /// Konfigurasi movement P1.1-005: 3 profil ground, 5 profil air control (termasuk SoftAir & BalancedPlus),
    /// 4 profil jump timing (Baseline/TimingA/TimingB/Forgiving), dan parameter rotasi karakter.
    /// JumpVelocity (6.8), Gravity (20), GroundVerticalVelocity (-2), dan dimensi karakter tetap terkunci.
    /// </summary>
    [System.Serializable]
    public sealed class MovementSettings
    {
        public MovementProfileType Profile = MovementProfileType.Responsive;
        public AirControlProfileType AirProfile = AirControlProfileType.BalancedAir;
        public JumpTimingProfileType JumpTimingProfile = JumpTimingProfileType.Forgiving;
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

        // Jump timing (configurable via JumpTimingProfileType — default Forgiving for Build B)
        public float CoyoteTime = 0.11f;
        public float JumpBuffer = 0.14f;

        // Locked P1 baseline physics & dimensions
        public float JumpVelocity = 6.8f;
        public float Gravity = 20f;
        public float GroundVerticalVelocity = -2f;
        public float MaxDeltaTime = 0.05f;
        public float MinSupportNormalY = 0.70f;

        public float CharacterHeight = 1.8f;
        public float CharacterRadius = 0.32f;
        public float StepOffset = 0.2f;
        public Vector3 SouthSpawn = new Vector3(0f, 0.08f, -9f);
        public Vector3 NorthSpawn = new Vector3(0f, 0.08f, 7f);
        public float FallThresholdY = -0.85f;
        public float RiverSurfaceY = -0.18f;
        public float RiverFallThresholdY = -0.58f;
        public float SafeRiverEdgeZ = 7.05f;
        public float SafePerimeterMaxX = 12.6f;
        public float SafePerimeterMaxZ = 13.6f;

        public void ApplyProfile(
            MovementProfileType profile,
            bool enableSprint = false,
            AirControlProfileType airProfile = AirControlProfileType.BalancedAir,
            JumpTimingProfileType timingProfile = JumpTimingProfileType.Baseline)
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
            ApplyJumpTimingProfile(timingProfile);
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
                case AirControlProfileType.SoftAir:
                    AirAcceleration = 8f;
                    AirDeceleration = 5f;
                    AirReversal = 8f;
                    AirRotationSpeed = 270f;
                    break;
                case AirControlProfileType.BalancedAir:
                    AirAcceleration = 8f;
                    AirDeceleration = 6f;
                    AirReversal = 8f;
                    AirRotationSpeed = 270f;
                    break;
                case AirControlProfileType.BalancedPlus:
                    AirAcceleration = 8f;
                    AirDeceleration = 7.5f;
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

        public void ApplyJumpTimingProfile(JumpTimingProfileType timingProfile)
        {
            JumpTimingProfile = timingProfile;
            switch (timingProfile)
            {
                case JumpTimingProfileType.Baseline:
                    CoyoteTime = 0.09f;
                    JumpBuffer = 0.12f;
                    break;
                case JumpTimingProfileType.TimingA:
                    CoyoteTime = 0.11f;
                    JumpBuffer = 0.12f;
                    break;
                case JumpTimingProfileType.TimingB:
                    CoyoteTime = 0.09f;
                    JumpBuffer = 0.14f;
                    break;
                case JumpTimingProfileType.Forgiving:
                    CoyoteTime = 0.11f;
                    JumpBuffer = 0.14f;
                    break;
            }
        }
    }
}
