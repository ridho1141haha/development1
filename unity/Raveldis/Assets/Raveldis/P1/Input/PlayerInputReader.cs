using Raveldis.P1.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Raveldis.P1.Input
{
    /// <summary>
    /// Menggabungkan input Keyboard, Mouse, dan TouchInputReader menjadi satu PlayerInputFrame per frame.
    /// </summary>
    public sealed class PlayerInputReader
    {
        public readonly TouchInputReader Touch;

        public PlayerInputReader(TouchInputReader touch)
        {
            Touch = touch;
        }

        public PlayerInputFrame ReadFrame()
        {
            Vector2 kbMove = Vector2.zero;
            Vector2 look = Vector2.zero;
            bool jump = false;
            bool walkHeld = false;
            bool sprintHeld = false;

            var kb = Keyboard.current;
            if (kb != null)
            {
                kbMove = new Vector2(
                    (kb.dKey.isPressed ? 1 : 0) - (kb.aKey.isPressed ? 1 : 0),
                    (kb.wKey.isPressed ? 1 : 0) - (kb.sKey.isPressed ? 1 : 0));
                jump = kb.spaceKey.wasPressedThisFrame;
                walkHeld = kb.leftCtrlKey.isPressed;
                sprintHeld = kb.leftShiftKey.isPressed;
            }

            var mouse = Mouse.current;
            if (mouse != null && mouse.rightButton.isPressed)
                look = mouse.delta.ReadValue() * 0.16f;

            Touch.Read(ref look, ref jump);
            Vector2 stick = Touch.Stick;
            bool hasAnalog = Touch.LeftTouchId >= 0 && kbMove.sqrMagnitude < 0.0001f;
            float analogMag = hasAnalog ? stick.magnitude : 0f;

            Vector2 combined = Vector2.ClampMagnitude(kbMove + stick, 1f);
            return new PlayerInputFrame(combined, look, jump, walkHeld, sprintHeld, hasAnalog, analogMag);
        }

        public void Reset() => Touch.Reset();
    }
}
