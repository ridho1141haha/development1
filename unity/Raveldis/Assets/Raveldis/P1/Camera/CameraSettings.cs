using UnityEngine;

namespace Raveldis.P1.Cam
{
    public enum CameraProfileType
    {
        Responsive,
        Balanced,
        Smooth
    }

    /// <summary>
    /// Konfigurasi kamera eksplorasi third-person P1.1-006.
    /// Mendukung 3 profil pembanding (Responsive, Balanced [default], Smooth) serta kontrol comfort CAM-6.
    /// </summary>
    [System.Serializable]
    public sealed class CameraSettings
    {
        public CameraProfileType Profile = CameraProfileType.Balanced;

        // Jarak & framing dasar
        public float DefaultDistance = 4.5f;
        public float MinZoom = 2.0f;
        public float MaxZoom = 7.0f;
        public float PivotHeight = 1.35f;
        public float FieldOfView = 60f;

        // Batas sudut orbit (pitch positif = menunduk ke bawah, negatif = mendongak ke atas)
        public float DefaultPitch = 15f;
        public float MaxDownwardPitch = 65f;
        public float MaxUpwardPitch = 35f;

        // Smoothing terpisah horizontal, vertikal, dan pemulihan kolisi (detik, time-constant eksponensial)
        public float FollowSmoothing = 0.10f;
        public float VerticalSmoothing = 0.14f;
        public float CollisionRecovery = 0.20f;

        // Kolisi & proteksi near clipping plane
        public float CollisionRadius = 0.20f;
        public float CollisionPadding = 0.08f;
        public float NearClipPlane = 0.05f;
        public float MinCollisionDistance = 0.18f;

        // Redaman vertikal saat melompat & mendarat (CAM-4)
        public float JumpVerticalDeadband = 0.35f;
        public float JumpAirVerticalSmoothingMultiplier = 2.2f;
        public float LandingVerticalSmoothingMultiplier = 1.35f;

        // Sensitivitas terpisah PC (mouse) dan Mobile (sentuh) (CAM-2 & CAM-5)
        public float MouseLookSensitivity = 0.16f;
        public float TouchLookSensitivity = 110f;
        public float MouseZoomSensitivity = 0.45f;
        public float TouchPinchZoomSensitivity = 0.012f;

        // CAM-6 Comfort — dinonaktifkan seluruhnya untuk kamera eksplorasi dasar
        public bool EnableCameraShake = false;
        public bool EnableHeadBob = false;
        public bool EnableMotionBlur = false;
        public bool EnableDynamicFov = false;
        public bool EnableAutoRecenter = false;
        public bool EnableCameraRoll = false;
        public bool EnableCinematicCamera = false;
        public bool EnableLockOnCombat = false;

        public float MinPitch => -MaxUpwardPitch;
        public float MaxPitch => MaxDownwardPitch;

        public void ApplyProfile(CameraProfileType profile)
        {
            Profile = profile;
            DefaultDistance = 4.5f;
            FieldOfView = 60f;
            MinZoom = 2.0f;
            MaxZoom = 7.0f;
            PivotHeight = 1.35f;
            DefaultPitch = 15f;
            MaxDownwardPitch = 65f;
            MaxUpwardPitch = 35f;
            CollisionRadius = 0.20f;
            CollisionPadding = 0.08f;
            NearClipPlane = 0.05f;
            MinCollisionDistance = 0.18f;

            switch (profile)
            {
                case CameraProfileType.Responsive:
                    FollowSmoothing = 0.05f;
                    VerticalSmoothing = 0.08f;
                    CollisionRecovery = 0.12f;
                    break;
                case CameraProfileType.Balanced:
                    FollowSmoothing = 0.10f;
                    VerticalSmoothing = 0.14f;
                    CollisionRecovery = 0.20f;
                    break;
                case CameraProfileType.Smooth:
                    FollowSmoothing = 0.16f;
                    VerticalSmoothing = 0.22f;
                    CollisionRecovery = 0.30f;
                    break;
            }
        }
    }
}
