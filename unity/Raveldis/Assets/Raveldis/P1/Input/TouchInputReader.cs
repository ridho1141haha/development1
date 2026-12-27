using UnityEngine;
using UnityEngine.InputSystem.EnhancedTouch;
using FingerTouch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace Raveldis.P1.Input
{
    /// <summary>
    /// Membaca input sentuhan (EnhancedTouch):
    /// - Finger ID kiri: joystick analog
    /// - Pojok kanan bawah: tombol lompat
    /// - Finger ID kanan: orbit kamera 360 derajat
    /// - Finger ID kanan kedua (PinchTouchId): pinch-to-zoom tanpa mengganggu joystick, lompat, atau orbit
    /// </summary>
    public sealed class TouchInputReader
    {
        public int LeftTouchId { get; private set; } = -1;
        public int RightTouchId { get; private set; } = -1;
        public int PinchTouchId { get; private set; } = -1;
        public Vector2 Stick { get; private set; }

        private Vector2 origin;
        private Vector2 rightPos;
        private Vector2 pinchPos;
        private float lastPinchDistance = -1f;

        public void Enable() => EnhancedTouchSupport.Enable();
        public void Disable() => EnhancedTouchSupport.Disable();

        public void Reset()
        {
            LeftTouchId = -1;
            RightTouchId = -1;
            PinchTouchId = -1;
            Stick = Vector2.zero;
            lastPinchDistance = -1f;
        }

        public void Read(
            ref Vector2 look,
            ref bool jumpPressed,
            ref float zoomDelta,
            float touchLookSensitivity = 110f,
            float touchPinchSensitivity = 0.012f)
        {
            bool rightMoved = false;
            bool pinchActiveNow = false;
            Vector2 rightDelta = Vector2.zero;

            foreach (var t in FingerTouch.activeTouches)
            {
                int id = t.touchId;
                var pos = t.screenPosition;
                if (t.phase == UnityEngine.InputSystem.TouchPhase.Began)
                {
                    if (pos.x > Screen.width * 0.78f && pos.y < Screen.height * 0.28f)
                    {
                        jumpPressed = true;
                    }
                    else if (pos.x < Screen.width * 0.5f && LeftTouchId < 0)
                    {
                        LeftTouchId = id;
                        origin = pos;
                    }
                    else if (pos.x >= Screen.width * 0.5f && RightTouchId < 0)
                    {
                        RightTouchId = id;
                        rightPos = pos;
                        lastPinchDistance = -1f;
                    }
                    else if (pos.x >= Screen.width * 0.5f && RightTouchId >= 0 && PinchTouchId < 0 && id != RightTouchId && id != LeftTouchId)
                    {
                        PinchTouchId = id;
                        pinchPos = pos;
                        lastPinchDistance = Vector2.Distance(rightPos, pinchPos);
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
                    {
                        RightTouchId = -1;
                        lastPinchDistance = -1f;
                    }
                    if (PinchTouchId == id)
                    {
                        PinchTouchId = -1;
                        lastPinchDistance = -1f;
                    }
                    continue;
                }

                if (LeftTouchId == id)
                    Stick = Vector2.ClampMagnitude((pos - origin) / (Screen.height * 0.14f), 1f);
                if (RightTouchId == id)
                {
                    rightPos = pos;
                    rightDelta = t.delta;
                    rightMoved = true;
                }
                if (PinchTouchId == id)
                {
                    pinchPos = pos;
                    pinchActiveNow = true;
                }
            }

            if (RightTouchId >= 0 && PinchTouchId >= 0 && pinchActiveNow)
            {
                float dist = Vector2.Distance(rightPos, pinchPos);
                if (lastPinchDistance > 0f)
                {
                    zoomDelta += (dist - lastPinchDistance) * touchPinchSensitivity;
                }
                lastPinchDistance = dist;
            }
            else if (RightTouchId >= 0 && rightMoved)
            {
                look = rightDelta * (touchLookSensitivity / Mathf.Max(1f, Screen.height));
            }
        }
    }
}
