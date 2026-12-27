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

        public PlayerInputFrame(Vector2 move, Vector2 look, bool jumpPressed)
        {
            Move = move;
            Look = look;
            JumpPressed = jumpPressed;
        }
    }
}
