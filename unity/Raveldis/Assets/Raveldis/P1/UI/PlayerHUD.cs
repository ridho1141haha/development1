using UnityEngine;
using UnityEngine.UI;

namespace Raveldis.P1.UI
{
    /// <summary>
    /// Antarmuka Player HUD & Minimal HUD P1.1-008 berbasis UGUI transparan (#17252B).
    /// Tidak menampilkan koordinat, kecepatan, ataupun informasi teknis pada mode Player/Minimal.
    /// </summary>
    public sealed class PlayerHUD
    {
        private readonly HUDSettings settings;
        private readonly LocationBanner banner;
        private readonly NotificationManager notifications;

        private readonly GameObject canvasObj;
        private readonly RectTransform safeAreaRoot;

        private readonly CanvasGroup bannerGroup;
        private readonly Text bannerRegionText;
        private readonly Text bannerAreaText;

        private readonly CanvasGroup[] notifGroups = new CanvasGroup[2];
        private readonly Image[] notifAccents = new Image[2];
        private readonly Text[] notifTexts = new Text[2];
        private readonly string[] cachedNotifMessages = new string[2];
        private readonly FeedbackAccent[] cachedNotifAccents = new FeedbackAccent[2];
        private readonly bool[] hasCachedNotifAppearance = new bool[2];
        private string cachedBannerRegion;
        private string cachedBannerArea;

        private readonly RectTransform promptRect;
        private readonly CanvasGroup promptGroup;
        private readonly Text promptText;
        private bool promptVisible;
        private string cachedPromptVerb;
        private string cachedPromptLabel;
        private string cachedPromptDisplay;

        private float cachedW = -1f;
        private float cachedH = -1f;
        private Rect cachedSafe;

        public GameObject Root => canvasObj;
        public LocationBanner Banner => banner;
        public NotificationManager Notifications => notifications;
        public RectTransform ContextualPromptRect => promptRect;
        public bool IsContextualPromptVisible => promptVisible;
        public string CurrentContextualPromptText => cachedPromptDisplay ?? string.Empty;
        public float ContextualPromptAlpha => promptGroup != null ? promptGroup.alpha : 0f;

        public PlayerHUD(Transform parent, HUDSettings settings, LocationBanner banner, NotificationManager notifications)
        {
            this.settings = settings ?? new HUDSettings();
            this.banner = banner;
            this.notifications = notifications;

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            canvasObj = new GameObject("P1PlayerHUDCanvas");
            canvasObj.transform.SetParent(parent, false);
            var canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 15;

            var scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var safeObj = new GameObject("SafeArea");
            safeAreaRoot = safeObj.AddComponent<RectTransform>();
            safeAreaRoot.SetParent(canvasObj.transform, false);
            safeAreaRoot.anchorMin = Vector2.zero;
            safeAreaRoot.anchorMax = Vector2.one;
            safeAreaRoot.offsetMin = Vector2.zero;
            safeAreaRoot.offsetMax = Vector2.zero;

            // --- Location Banner (Top-Center, tipis & elegan) ---
            var bObj = new GameObject("LocationBanner");
            var bRect = bObj.AddComponent<RectTransform>();
            bRect.SetParent(safeAreaRoot, false);
            bRect.anchorMin = new Vector2(0.5f, 1f);
            bRect.anchorMax = new Vector2(0.5f, 1f);
            bRect.pivot = new Vector2(0.5f, 1f);
            bRect.anchoredPosition = new Vector2(0f, -38f);
            bRect.sizeDelta = new Vector2(440f, 86f);
            bannerGroup = bObj.AddComponent<CanvasGroup>();
            bannerGroup.blocksRaycasts = false;
            bannerGroup.interactable = false;
            bannerGroup.alpha = 0f;

            var bBg = bObj.AddComponent<Image>();
            bBg.color = HUDSettings.BackgroundSubtle;
            bBg.raycastTarget = false;

            // Thin gold hairline accent at top
            var lineObj = new GameObject("TopAccentLine");
            var lineRect = lineObj.AddComponent<RectTransform>();
            lineRect.SetParent(bRect, false);
            lineRect.anchorMin = new Vector2(0.15f, 1f);
            lineRect.anchorMax = new Vector2(0.85f, 1f);
            lineRect.pivot = new Vector2(0.5f, 1f);
            lineRect.sizeDelta = new Vector2(0f, 2f);
            var lineImg = lineObj.AddComponent<Image>();
            lineImg.color = HUDSettings.AccentDiscovery;
            lineImg.raycastTarget = false;

            bannerRegionText = CreateText("RegionTitle", bRect, font, 17, HUDSettings.AccentDiscovery, TextAnchor.MiddleCenter, new Vector2(0f, 18f), new Vector2(400f, 26f));
            bannerAreaText = CreateText("AreaSubtitle", bRect, font, 28, HUDSettings.TextPrimary, TextAnchor.MiddleCenter, new Vector2(0f, -13f), new Vector2(400f, 38f));

            // --- Notification Stack (Top-Center below banner, max 2 simultaneous) ---
            for (int i = 0; i < 2; i++)
            {
                var nObj = new GameObject("Notification_" + i);
                var nRect = nObj.AddComponent<RectTransform>();
                nRect.SetParent(safeAreaRoot, false);
                nRect.anchorMin = new Vector2(0.5f, 1f);
                nRect.anchorMax = new Vector2(0.5f, 1f);
                nRect.pivot = new Vector2(0.5f, 1f);
                nRect.anchoredPosition = new Vector2(0f, -138f - i * 54f);
                nRect.sizeDelta = new Vector2(820f, 46f);

                var cg = nObj.AddComponent<CanvasGroup>();
                cg.blocksRaycasts = false;
                cg.interactable = false;
                cg.alpha = 0f;
                notifGroups[i] = cg;

                var bg = nObj.AddComponent<Image>();
                bg.color = HUDSettings.BackgroundTranslucent;
                bg.raycastTarget = false;

                var accObj = new GameObject("LeftAccentBar");
                var accRect = accObj.AddComponent<RectTransform>();
                accRect.SetParent(nRect, false);
                accRect.anchorMin = new Vector2(0f, 0f);
                accRect.anchorMax = new Vector2(0f, 1f);
                accRect.pivot = new Vector2(0f, 0.5f);
                accRect.sizeDelta = new Vector2(4f, 0f);
                var accImg = accObj.AddComponent<Image>();
                accImg.raycastTarget = false;
                notifAccents[i] = accImg;

                notifTexts[i] = CreateText("Text", nRect, font, 19, HUDSettings.TextPrimary, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(788f, 40f));
                notifTexts[i].resizeTextForBestFit = true;
                notifTexts[i].resizeTextMinSize = 15;
                notifTexts[i].resizeTextMaxSize = 19;
            }

            // --- Contextual Interaction Prompt (Bottom-Center, hidden by default) ---
            var pObj = new GameObject("ContextualPrompt");
            promptRect = pObj.AddComponent<RectTransform>();
            promptRect.SetParent(safeAreaRoot, false);
            promptRect.anchorMin = new Vector2(0.5f, 0f);
            promptRect.anchorMax = new Vector2(0.5f, 0f);
            promptRect.pivot = new Vector2(0.5f, 0f);
            promptRect.anchoredPosition = new Vector2(0f, 112f);
            promptRect.sizeDelta = new Vector2(380f, 52f);

            promptGroup = pObj.AddComponent<CanvasGroup>();
            promptGroup.blocksRaycasts = false;
            promptGroup.interactable = false;
            promptGroup.alpha = 0f;

            var pBg = pObj.AddComponent<Image>();
            pBg.color = HUDSettings.BackgroundTranslucent;
            pBg.raycastTarget = false;

            var pLineObj = new GameObject("TopAccentLine");
            var pLineRect = pLineObj.AddComponent<RectTransform>();
            pLineRect.SetParent(promptRect, false);
            pLineRect.anchorMin = new Vector2(0.12f, 1f);
            pLineRect.anchorMax = new Vector2(0.88f, 1f);
            pLineRect.pivot = new Vector2(0.5f, 1f);
            pLineRect.sizeDelta = new Vector2(0f, 2f);
            var pLineImg = pLineObj.AddComponent<Image>();
            pLineImg.color = HUDSettings.AccentDiscovery;
            pLineImg.raycastTarget = false;

            promptText = CreateText("PromptText", promptRect, font, 21, HUDSettings.TextPrimary, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(356f, 40f));
            cachedPromptDisplay = "[E] Periksa";
            cachedPromptVerb = "Periksa";
            cachedPromptLabel = string.Empty;
            promptText.text = cachedPromptDisplay;

            ApplySafeArea(Screen.width, Screen.height, Screen.safeArea, force: true);
        }

        public void SetContextualPrompt(bool visible, string verb, string label)
        {
            promptVisible = visible;
            if (!visible)
            {
                if (promptGroup != null && !Mathf.Approximately(promptGroup.alpha, 0f))
                    promptGroup.alpha = 0f;
                return;
            }

            string normalizedVerb = string.IsNullOrWhiteSpace(verb) ? "Periksa" : verb;
            string normalizedLabel = label ?? string.Empty;
            if (!string.Equals(cachedPromptVerb, normalizedVerb, System.StringComparison.Ordinal) ||
                !string.Equals(cachedPromptLabel, normalizedLabel, System.StringComparison.Ordinal))
            {
                cachedPromptVerb = normalizedVerb;
                cachedPromptLabel = normalizedLabel;
                cachedPromptDisplay = string.IsNullOrWhiteSpace(normalizedLabel)
                    ? "[E] " + normalizedVerb
                    : "[E] " + normalizedVerb + " " + normalizedLabel;
                if (promptText != null)
                    promptText.text = cachedPromptDisplay;
            }

            bool showPlayerUI = settings.Mode == HUDMode.Player || settings.Mode == HUDMode.Minimal;
            float targetAlpha = showPlayerUI ? 1f : 0f;
            if (promptGroup != null && !Mathf.Approximately(promptGroup.alpha, targetAlpha))
                promptGroup.alpha = targetAlpha;
        }

        public void Tick(float dt)
        {
            ApplySafeArea(Screen.width, Screen.height, Screen.safeArea, force: false);

            bool showPlayerUI = settings.Mode == HUDMode.Player || settings.Mode == HUDMode.Minimal;
            bool showBanner = settings.Mode == HUDMode.Player && banner != null && banner.IsShowing;

            if (bannerGroup != null)
            {
                bannerGroup.alpha = showBanner ? banner.Alpha : 0f;
                if (showBanner)
                {
                    if (cachedBannerRegion != banner.RegionTitle)
                    {
                        cachedBannerRegion = banner.RegionTitle;
                        bannerRegionText.text = cachedBannerRegion;
                    }
                    if (cachedBannerArea != banner.AreaSubtitle)
                    {
                        cachedBannerArea = banner.AreaSubtitle;
                        bannerAreaText.text = cachedBannerArea;
                    }
                }
            }

            var vis = notifications != null ? notifications.Visible : null;
            for (int i = 0; i < 2; i++)
            {
                if (!showPlayerUI || vis == null || i >= vis.Count)
                {
                    notifGroups[i].alpha = 0f;
                    continue;
                }

                var item = vis[i];
                Color accent = HUDSettings.GetAccentColor(item.Accent);
                string glyph = HUDSettings.GetAccentGlyph(item.Accent);
                float fadeOut = item.Remaining < 0.35f ? Mathf.Clamp01(item.Remaining / 0.35f) : 1f;
                bool appearanceChanged = !hasCachedNotifAppearance[i] || cachedNotifAccents[i] != item.Accent;

                notifGroups[i].alpha = fadeOut;
                if (appearanceChanged)
                {
                    notifAccents[i].color = accent;
                }

                if (appearanceChanged || cachedNotifMessages[i] != item.Message)
                {
                    notifTexts[i].text = $"{glyph}  {item.Message}";
                    cachedNotifMessages[i] = item.Message;
                    cachedNotifAccents[i] = item.Accent;
                    hasCachedNotifAppearance[i] = true;
                }
            }

            if (promptGroup != null)
            {
                float targetPromptAlpha = (showPlayerUI && promptVisible) ? 1f : 0f;
                if (!Mathf.Approximately(promptGroup.alpha, targetPromptAlpha))
                    promptGroup.alpha = targetPromptAlpha;
            }
        }

        public void ApplySafeArea(float screenW, float screenH, Rect safeArea, bool force = false)
        {
            if (screenW <= 1f || screenH <= 1f) return;
            if (!force && Mathf.Approximately(cachedW, screenW) && Mathf.Approximately(cachedH, screenH) && cachedSafe == safeArea)
                return;

            cachedW = screenW;
            cachedH = screenH;
            cachedSafe = safeArea.width > 1f && safeArea.height > 1f ? safeArea : new Rect(0f, 0f, screenW, screenH);
            safeAreaRoot.anchorMin = new Vector2(cachedSafe.xMin / screenW, cachedSafe.yMin / screenH);
            safeAreaRoot.anchorMax = new Vector2(cachedSafe.xMax / screenW, cachedSafe.yMax / screenH);
            safeAreaRoot.offsetMin = Vector2.zero;
            safeAreaRoot.offsetMax = Vector2.zero;
        }

        public void Dispose()
        {
            if (canvasObj != null) Object.DestroyImmediate(canvasObj);
        }

        private static Text CreateText(string name, RectTransform parent, Font font, int size, Color color, TextAnchor align, Vector2 pos, Vector2 box)
        {
            var go = new GameObject(name);
            var rt = go.AddComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchoredPosition = pos;
            rt.sizeDelta = box;
            var txt = go.AddComponent<Text>();
            txt.font = font;
            txt.fontSize = size;
            txt.color = color;
            txt.alignment = align;
            txt.raycastTarget = false;
            return txt;
        }
    }
}
