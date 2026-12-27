using Raveldis.P1.Traversal;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Raveldis.P1.UI
{
    /// <summary>
    /// Menampilkan HUD status lintasan dan tombol Lompat sementara pada perangkat sentuh.
    /// </summary>
    public sealed class DebugHUD
    {
        private GUIStyle cachedStyle;

        public void Draw(CrossingTracker tracker, RespawnController respawn)
        {
            if (cachedStyle == null)
                cachedStyle = new GUIStyle(GUI.skin.box);

            cachedStyle.fontSize = Mathf.Clamp(Screen.height / 37, 13, 30);
            GUI.Box(
                new Rect(0f, 0f, Screen.width, cachedStyle.fontSize * 3f),
                tracker.ResultMessage +
                "\nBatu " + (tracker.Stone ? "OK" : "-") +
                "   Pulau " + (tracker.Island ? "OK" : "-") +
                "   Jatuh " + respawn.Falls,
                cachedStyle);

            if (Touchscreen.current != null)
            {
                GUI.Box(
                    new Rect(Screen.width * 0.78f, Screen.height * 0.72f, Screen.width * 0.22f, Screen.height * 0.28f),
                    "Lompat",
                    cachedStyle);
            }
        }
    }
}
