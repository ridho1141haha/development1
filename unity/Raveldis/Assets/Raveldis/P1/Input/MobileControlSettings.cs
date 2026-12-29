using UnityEngine;

namespace Raveldis.P1.Input
{
    public enum JoystickMode
    {
        Floating,
        Fixed
    }

    public enum CameraTouchSensitivityPreset
    {
        Low,
        Normal,
        High
    }

    public enum TouchRole
    {
        Unassigned,
        Movement,
        CameraOrbit,
        Jump,
        CameraPinch,
        Interact
    }

    /// <summary>
    /// Konfigurasi kontrol mobile P1.1-007 (referensi resolusi 1920x1080 dengan CanvasScaler & Safe Area).
    /// Mendukung mode Floating (default) / Fixed, 3 preset sensitivitas kamera, dan umpan balik visual minimalis.
    /// </summary>
    [System.Serializable]
    public sealed class MobileControlSettings
    {
        public const float ReferenceWidth = 1920f;
        public const float ReferenceHeight = 1080f;

        // Mode & deadzone joystick
        public JoystickMode JoystickMode = JoystickMode.Floating;
        public float JoystickDeadzone = 0.12f;

        // Dimensi & tampilan joystick (unit UI pada referensi 1920x1080)
        public float JoystickOuterRadius = 110f;
        public float JoystickThumbRadius = 46f;
        public float JoystickMaxDisplacement = 90f;
        public float JoystickIdleOpacity = 0.25f;
        public float JoystickActiveOpacity = 0.60f;
        public float JoystickFadeDuration = 0.12f;
        public float SweetSpotMarkerNormalized = 0.80f;
        public bool ShowDebugMagnitude = false;

        // Anchor default dalam safe area (unit UI dari sudut kiri bawah / kanan bawah)
        public Vector2 FixedJoystickSafeOffset = new Vector2(210f, 190f);
        public Vector2 JumpButtonSafeOffset = new Vector2(180f, 175f);

        // Dimensi & tampilan tombol lompat (unit UI pada referensi 1920x1080)
        public float JumpVisualDiameter = 140f;
        public float JumpTouchDiameter = 164f;
        public float JumpIdleOpacity = 0.45f;
        public float JumpPressedOpacity = 0.85f;
        public float JumpPressedScale = 0.92f;
        public float JumpFeedbackDuration = 0.08f;

        // Dimensi & posisi tombol interaksi kontekstual P2A.2 (relatif kiri-atas dari tombol Jump, jarak pusat >= 170 UI px)
        public float InteractVisualDiameter = 124f;
        public float InteractTouchDiameter = 148f;
        public Vector2 InteractOffsetFromJump = new Vector2(-148f, 118f);
        public float MinInteractJumpCenterDistance = 170f;
        public float InteractIdleOpacity = 0.88f;
        public float InteractPressedOpacity = 1.0f;
        public float InteractPressedScale = 0.92f;
        public float InteractFeedbackDuration = 0.08f;

        // Kamera sentuh & sensitivitas
        public CameraTouchSensitivityPreset SensitivityPreset = CameraTouchSensitivityPreset.Normal;
        public float BaseTouchLookDegrees = 110f;
        public float HorizontalSensitivity = 1.0f;
        public float VerticalSensitivity = 1.0f;
        public bool InvertY = false;
        public float PinchSensitivity = 0.012f;

        public float GetPresetMultiplier()
        {
            switch (SensitivityPreset)
            {
                case CameraTouchSensitivityPreset.Low: return 0.70f;
                case CameraTouchSensitivityPreset.High: return 1.35f;
                default: return 1.00f;
            }
        }

        public Vector2 GetEnforcedInteractOffsetFromJump()
        {
            Vector2 offset = InteractOffsetFromJump;
            if (offset.x > -1f) offset.x = -Mathf.Abs(offset.x) - 1f;
            if (offset.y < 1f) offset.y = Mathf.Abs(offset.y) + 1f;
            float minDist = Mathf.Max(170f, MinInteractJumpCenterDistance);
            float mag = offset.magnitude;
            if (mag < minDist)
                offset = mag > 0.001f ? offset * (minDist / mag) : new Vector2(-148f, 118f);
            return offset;
        }

        public Vector2 GetInteractSafeOffsetFromBottomRight()
        {
            Vector2 rel = GetEnforcedInteractOffsetFromJump();
            return new Vector2(JumpButtonSafeOffset.x - rel.x, JumpButtonSafeOffset.y + rel.y);
        }

        public static float ComputeCanvasScale(float screenWidth, float screenHeight, float matchWidthOrHeight = 0.5f)
        {
            if (screenWidth <= 1f || screenHeight <= 1f) return 1f;
            float logW = Mathf.Log(screenWidth / ReferenceWidth, 2f);
            float logH = Mathf.Log(screenHeight / ReferenceHeight, 2f);
            return Mathf.Pow(2f, Mathf.Lerp(logW, logH, matchWidthOrHeight));
        }
    }
}
