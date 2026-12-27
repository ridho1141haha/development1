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
            Vector2 move = Vector2.zero;
            Vector2 look = Vector2.zero;
            bool jump = false;

            var kb = Keyboard.current;
            if (kb != null)
            {
                move = new Vector2(
                    (kb.dKey.isPressed ? 1 : 0) - (kb.aKey.isPressed ? 1 : 0),
                    (kb.wKey.isPressed ? 1 : 0) - (kb.sKey.isPressed ? 1 : 0));
                jump = kb.spaceKey.wasPressedThisFrame;
            }

            var mouse = Mouse.current;
            if (mouse != null && mouse.rightButton.isPressed)
                look = mouse.delta.ReadValue() * 0.16f;

            Touch.Read(ref look, ref jump);
            move = Vector2.ClampMagnitude(move + Touch.Stick, 1f);
            return new PlayerInputFrame(move, look, jump);
        }

        public void Reset() => Touch.Reset();
    }
}
