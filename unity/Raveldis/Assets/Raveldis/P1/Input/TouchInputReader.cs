using UnityEngine;
using UnityEngine.InputSystem.EnhancedTouch;
using FingerTouch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace Raveldis.P1.Input
{
    /// <summary>
    /// Membaca input sentuhan (EnhancedTouch): finger ID kiri (joystick), kanan (kamera), dan pojok kanan bawah (lompat).
    /// </summary>
    public sealed class TouchInputReader
    {
        public int LeftTouchId { get; private set; } = -1;
        public int RightTouchId { get; private set; } = -1;
        public Vector2 Stick { get; private set; }

        private Vector2 origin;

        public void Enable() => EnhancedTouchSupport.Enable();
        public void Disable() => EnhancedTouchSupport.Disable();

        public void Reset()
        {
            LeftTouchId = -1;
            RightTouchId = -1;
            Stick = Vector2.zero;
        }

        public void Read(ref Vector2 look, ref bool jumpPressed)
        {
            foreach (var t in FingerTouch.activeTouches)
            {
                int id = t.touchId;
                var pos = t.screenPosition;
                if (t.phase == UnityEngine.InputSystem.TouchPhase.Began)
                {
                    if (pos.x > Screen.width * 0.78f && pos.y < Screen.height * 0.28f)
                        jumpPressed = true;
                    else if (pos.x < Screen.width * 0.5f && LeftTouchId < 0)
                    {
                        LeftTouchId = id;
                        origin = pos;
                    }
                    else if (pos.x >= Screen.width * 0.5f && RightTouchId < 0)
                    {
                        RightTouchId = id;
                    }
                }

                if (t.phase == UnityEngine.InputSystem.TouchPhase.Ended ||
                    t.phase == UnityEngine.InputSystem.TouchPhase.Canceled)
                {
                    if (LeftTouchId == id)
                    {
                        LeftTouchId = -1;
                        Stick = Vector2.zero;
                    }
                    if (RightTouchId == id)
                        RightTouchId = -1;
                    continue;
                }

                if (LeftTouchId == id)
                    Stick = Vector2.ClampMagnitude((pos - origin) / (Screen.height * 0.14f), 1f);
                if (RightTouchId == id)
                    look = t.delta * (110f / Screen.height);
            }
        }
    }
}
