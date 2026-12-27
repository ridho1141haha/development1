using UnityEngine;

namespace Raveldis.P1.UI
{
    public enum HUDMode
    {
        Player,
        Minimal,
        Debug
    }

    public enum FeedbackAccent
    {
        Neutral,
        Discovery,
        Success,
        Warning
    }

    /// <summary>
    /// Konfigurasi visual & perilaku HUD P1.1-008 (gaya anime-painterly fantasy transparan).
    /// </summary>
    [System.Serializable]
    public sealed class HUDSettings
    {
        public HUDMode Mode = HUDMode.Player;

        // Palet warna sementara Raveldis P1.1-008
        public static readonly Color BackgroundTranslucent = new Color(0.090f, 0.145f, 0.169f, 0.72f); // #17252B
        public static readonly Color BackgroundSubtle = new Color(0.090f, 0.145f, 0.169f, 0.48f);
        public static readonly Color TextPrimary = new Color(0.945f, 0.918f, 0.843f, 1f);            // #F1EAD7
        public static readonly Color TextSecondary = new Color(0.718f, 0.780f, 0.773f, 1f);          // #B7C7C5
        public static readonly Color AccentDiscovery = new Color(0.847f, 0.722f, 0.459f, 1f);        // #D8B875
        public static readonly Color AccentSuccess = new Color(0.514f, 0.714f, 0.631f, 1f);          // #83B6A1
        public static readonly Color AccentWarning = new Color(0.851f, 0.604f, 0.463f, 1f);          // #D99A76

        // Location banner timing (detik)
        public float BannerFadeIn = 0.35f;
        public float BannerHold = 2.20f;
        public float BannerFadeOut = 0.60f;
        public float BannerRepeatCooldown = 60f;

        // Notification manager limits
        public int MaxVisibleNotifications = 2;
        public int MaxQueuedNotifications = 6;
        public float DuplicateSuppressionSeconds = 3.0f;
        public float DefaultNotificationDuration = 2.6f;

        public static Color GetAccentColor(FeedbackAccent accent)
        {
            switch (accent)
            {
                case FeedbackAccent.Discovery: return AccentDiscovery;
                case FeedbackAccent.Success: return AccentSuccess;
                case FeedbackAccent.Warning: return AccentWarning;
                default: return TextSecondary;
            }
        }

        public static string GetAccentGlyph(FeedbackAccent accent)
        {
            // Simbol geometris sederhana agar status tidak bergantung pada warna saja
            switch (accent)
            {
                case FeedbackAccent.Discovery: return "◆";
                case FeedbackAccent.Success: return "●";
                case FeedbackAccent.Warning: return "▲";
                default: return "·";
            }
        }
    }
}
