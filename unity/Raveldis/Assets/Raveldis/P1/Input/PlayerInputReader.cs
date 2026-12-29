using Raveldis.P1.Cam;
using Raveldis.P1.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Raveldis.P1.Input
{
    /// <summary>
    /// Menggabungkan input Keyboard, Mouse (look & scroll zoom), dan TouchInputReader (joystick, orbit, jump, pinch zoom)
    /// menjadi satu PlayerInputFrame per frame.
    /// </summary>
    public sealed class PlayerInputReader
    {
        public readonly TouchInputReader Touch;
        private readonly CameraSettings cameraSettings;

        public PlayerInputReader(TouchInputReader touch, CameraSettings cameraSettings = null)
        {
            Touch = touch;
            this.cameraSettings = cameraSettings ?? new CameraSettings();
        }

        public PlayerInputFrame ReadFrame()
        {
            Vector2 kbMove = Vector2.zero;
            Vector2 look = Vector2.zero;
            float zoomDelta = 0f;
            bool jump = false;
            bool walkHeld = false;
            bool sprintHeld = false;
            bool interact = false;

            var kb = Keyboard.current;
            if (kb != null)
            {
                kbMove = new Vector2(
                    (kb.dKey.isPressed ? 1 : 0) - (kb.aKey.isPressed ? 1 : 0),
                    (kb.wKey.isPressed ? 1 : 0) - (kb.sKey.isPressed ? 1 : 0));
                jump = kb.spaceKey.wasPressedThisFrame;
                walkHeld = kb.leftCtrlKey.isPressed;
                sprintHeld = kb.leftShiftKey.isPressed;
                interact = kb.eKey.wasPressedThisFrame;
            }

            var mouse = Mouse.current;
            if (mouse != null)
            {
                if (mouse.rightButton.isPressed)
                    look = mouse.delta.ReadValue() * cameraSettings.MouseLookSensitivity;

                float scrollY = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scrollY) > 0.001f)
                {
                    float normalizedScroll = Mathf.Abs(scrollY) > 10f ? (scrollY / 120f) : scrollY;
                    zoomDelta += normalizedScroll * cameraSettings.MouseZoomSensitivity;
                }
            }

            Touch.Read(
                ref look,
                ref jump,
                ref zoomDelta,
                ref interact,
                cameraSettings.TouchLookSensitivity,
                cameraSettings.TouchPinchZoomSensitivity);

            Vector2 stick = Touch.Stick;
            bool hasAnalog = Touch.LeftTouchId >= 0 && kbMove.sqrMagnitude < 0.0001f;
            float analogMag = hasAnalog ? stick.magnitude : 0f;

            Vector2 combined = Vector2.ClampMagnitude(kbMove + stick, 1f);
            return new PlayerInputFrame(combined, look, jump, walkHeld, sprintHeld, hasAnalog, analogMag, zoomDelta, interact);
        }

        public void Reset() => Touch.Reset();
    }
}
