using UnityEngine;

namespace Raveldis.P1.Core
{
    /// <summary>
    /// Struktur data ringan (value type) untuk input satu frame agar tidak memicu alokasi heap.
    /// </summary>
    public readonly struct PlayerInputFrame
    {
        public readonly Vector2 Move;
        public readonly Vector2 Look;
        public readonly bool JumpPressed;
        public readonly bool WalkHeld;
        public readonly bool SprintHeld;
        public readonly bool HasAnalogStick;
        public readonly float AnalogMagnitude;
        public readonly float ZoomDelta;
        public readonly bool InteractPressed;

        public PlayerInputFrame(
            Vector2 move,
            Vector2 look,
            bool jumpPressed,
            bool walkHeld = false,
            bool sprintHeld = false,
            bool hasAnalogStick = false,
            float analogMagnitude = 0f,
            float zoomDelta = 0f,
            bool interactPressed = false)
        {
            Move = move;
            Look = look;
            JumpPressed = jumpPressed;
            WalkHeld = walkHeld;
            SprintHeld = sprintHeld;
            HasAnalogStick = hasAnalogStick;
            AnalogMagnitude = analogMagnitude;
            ZoomDelta = zoomDelta;
            InteractPressed = interactPressed;
        }
    }
}
