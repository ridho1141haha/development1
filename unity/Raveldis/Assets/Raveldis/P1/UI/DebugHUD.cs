using Raveldis.P1.Cam;
using Raveldis.P1.Character;
using Raveldis.P1.Input;
using Raveldis.P1.Traversal;
using UnityEngine;

namespace Raveldis.P1.UI
{
    /// <summary>
    /// Menampilkan diagnostik pengembangan lengkap hanya ketika HUDMode == Debug (toggle F3 pada Windows).
    /// File dan GUID asli dipertahankan untuk kompatibilitas.
    /// </summary>
    public sealed class DebugHUD
    {
        private GUIStyle cachedStyle;
        private float smoothedDt = 1f / 60f;

        public void Draw(
            HUDMode mode,
            CrossingTracker tracker,
            RespawnController respawn,
            CharacterMotor motor,
            MovementSettings moveSettings,
            CameraSettings camSettings,
            TouchInputReader touchReader)
        {
            if (mode != HUDMode.Debug)
                return;

            smoothedDt = Mathf.Lerp(smoothedDt, Mathf.Max(0.0001f, Time.unscaledDeltaTime), 0.12f);
            float fps = 1f / smoothedDt;
            float ms = smoothedDt * 1000f;

            if (cachedStyle == null)
            {
                cachedStyle = new GUIStyle(GUI.skin.box)
                {
                    alignment = TextAnchor.UpperLeft,
                    wordWrap = true
                };
            }

            cachedStyle.fontSize = Mathf.Clamp(Screen.height / 44, 12, 22);
            Vector3 pos = motor != null ? motor.Position : Vector3.zero;
            Vector3 hVel = motor != null ? motor.HorizontalVelocity : Vector3.zero;
            float vVel = motor != null ? motor.VerticalVelocity : 0f;
            bool grounded = motor != null && motor.IsGrounded;
            bool justLanded = motor != null && motor.JustLanded;
            float stickMag = touchReader != null ? touchReader.Stick.magnitude * 100f : 0f;

            string text =
                $"[RAVELDIS DEBUG — F3 Toggle]  FPS: {fps:F1} ({ms:F1} ms)\n" +
                $"Pos: ({pos.x:F2}, {pos.y:F2}, {pos.z:F2}) | HVel: {hVel.magnitude:F2} m/s | VVel: {vVel:F2} m/s | Grounded: {grounded} | JustLanded: {justLanded}\n" +
                $"Profiles: Ground={moveSettings?.Profile} | Air={moveSettings?.AirProfile} | Jump={moveSettings?.JumpTimingProfile} (Coyote {moveSettings?.CoyoteTime * 1000f:F0}ms / Buf {moveSettings?.JumpBuffer * 1000f:F0}ms) | Cam={camSettings?.Profile}\n" +
                $"Crossing: {tracker?.ResultMessage} | Stone={tracker?.Stone} Island={tracker?.Island} Bridge={tracker?.Bridge} North={tracker?.IsNorth} | Falls={respawn?.Falls}\n" +
                $"Touch: Stick={stickMag:F0}% | Left={touchReader?.LeftTouchId} Right={touchReader?.RightTouchId} Pinch={touchReader?.PinchTouchId} Jump={touchReader?.JumpTouchId}";

            GUI.Box(new Rect(10f, 10f, Mathf.Min(Screen.width - 20f, 940f), cachedStyle.fontSize * 8.2f), text, cachedStyle);
        }
    }
}
