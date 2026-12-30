using System;
using Raveldis.P1.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.UI;
using FingerTouch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace Raveldis.P2A.Discovery
{
    /// <summary>
    /// Pemilih Cap Perahu Kertas (Gandum / Daun / Bintang) P2A.5 berbasis UGUI kontekstual:
    /// - Sepenuhnya tersembunyi saat idle (0.0% kontribusi cakupan HUD idle; tetap menjaga idle HUD &lt;= 15%).
    /// - Mendukung input keyboard (1/2/3, Panah Kiri/Kanan, E/Enter konfirmasi, Esc batal) dan sentuhan/klik langsung.
    /// - Tidak mengunci movement maupun kamera; sentuhan di luar panel tetap diteruskan ke TouchInputReader (multitouch aman).
    /// - Setiap cap memiliki siluet ikon geometris berbeda (Gandum / Daun / Bintang) sehingga tetap terbaca pada grayscale.
    /// - Zero-GC saat tertutup maupun saat idle terbuka.
    /// </summary>
    public sealed class PaperBoatStampPickerUI : IDisposable
    {
        private readonly GameObject canvasObj;
        private readonly RectTransform safeAreaRoot;
        private readonly RectTransform panelRect;
        private readonly CanvasGroup panelGroup;

        private readonly RectTransform[] sealCardRects = new RectTransform[3];
        private readonly Image[] sealCardBackgrounds = new Image[3];
        private readonly Image[] sealCardBorders = new Image[3];
        private readonly RectTransform confirmButtonRect;
        private readonly RectTransform cancelButtonRect;

        private readonly Action<PaperBoatSeal> onConfirmed;
        private readonly Action onCancelled;

        private bool isOpen;
        private PaperBoatSeal selectedSeal = PaperBoatSeal.Gandum;
        private int openedFrameCount = -1;
        private float cachedW = -1f;
        private float cachedH = -1f;
        private Rect cachedSafe;

        private static Sprite wheatSprite;
        private static Sprite leafSprite;
        private static Sprite starSprite;

        private static readonly Color CardIdleBg = new Color(0.11f, 0.17f, 0.21f, 0.88f);
        private static readonly Color CardSelectedBg = new Color(0.19f, 0.29f, 0.34f, 0.96f);
        private static readonly Color BorderIdle = new Color(0.55f, 0.58f, 0.56f, 0.45f);
        private static readonly Color BorderSelected = new Color(0.95f, 0.84f, 0.52f, 1.0f);

        public bool IsOpen => isOpen;
        public PaperBoatSeal SelectedSeal => selectedSeal;
        public GameObject Root => canvasObj;
        public RectTransform PanelRect => panelRect;

        public PaperBoatStampPickerUI(Transform parent, Action<PaperBoatSeal> onConfirmed, Action onCancelled = null)
        {
            this.onConfirmed = onConfirmed;
            this.onCancelled = onCancelled;
            EnsureSprites();

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            canvasObj = new GameObject("P2A5StampPickerCanvas");
            if (parent != null)
                canvasObj.transform.SetParent(parent, false);
            var canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 18;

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

            // Panel ringkas di bawah-tengah (bebas dari Joystick kiri-bawah & Jump/Interact kanan-bawah)
            var panelObj = new GameObject("StampPickerPanel");
            panelRect = panelObj.AddComponent<RectTransform>();
            panelRect.SetParent(safeAreaRoot, false);
            panelRect.anchorMin = new Vector2(0.5f, 0f);
            panelRect.anchorMax = new Vector2(0.5f, 0f);
            panelRect.pivot = new Vector2(0.5f, 0f);
            panelRect.anchoredPosition = new Vector2(0f, 114f);
            panelRect.sizeDelta = new Vector2(560f, 178f);

            panelGroup = panelObj.AddComponent<CanvasGroup>();
            panelGroup.alpha = 0f;
            panelGroup.blocksRaycasts = false;
            panelGroup.interactable = false;

            var panelBg = panelObj.AddComponent<Image>();
            panelBg.color = HUDSettings.BackgroundTranslucent;
            panelBg.raycastTarget = false;

            // Garis aksen emas tipis di atas panel
            var topLine = new GameObject("TopAccentLine").AddComponent<RectTransform>();
            topLine.SetParent(panelRect, false);
            topLine.anchorMin = new Vector2(0.08f, 1f);
            topLine.anchorMax = new Vector2(0.92f, 1f);
            topLine.pivot = new Vector2(0.5f, 1f);
            topLine.sizeDelta = new Vector2(0f, 2f);
            var topLineImg = topLine.gameObject.AddComponent<Image>();
            topLineImg.color = HUDSettings.AccentDiscovery;
            topLineImg.raycastTarget = false;

            CreateText("Title", panelRect, font, 19, HUDSettings.AccentDiscovery, TextAnchor.MiddleCenter,
                new Vector2(0f, 64f), new Vector2(520f, 26f), "Pilih Cap Perahu Kertas");

            // 3 kartu segel dengan siluet berbeda: [1] Gandum, [2] Daun, [3] Bintang
            string[] names = { PaperBoatSeals.Gandum, PaperBoatSeals.Daun, PaperBoatSeals.Bintang };
            Sprite[] icons = { wheatSprite, leafSprite, starSprite };
            float[] cardXs = { -168f, 0f, 168f };

            for (int i = 0; i < 3; i++)
            {
                var cardObj = new GameObject("SealCard_" + names[i]);
                var cRect = cardObj.AddComponent<RectTransform>();
                cRect.SetParent(panelRect, false);
                cRect.anchoredPosition = new Vector2(cardXs[i], 10f);
                cRect.sizeDelta = new Vector2(150f, 78f);
                sealCardRects[i] = cRect;

                var borderImg = cardObj.AddComponent<Image>();
                borderImg.color = BorderIdle;
                borderImg.raycastTarget = false;
                sealCardBorders[i] = borderImg;

                var innerObj = new GameObject("InnerBg");
                var innerRect = innerObj.AddComponent<RectTransform>();
                innerRect.SetParent(cRect, false);
                innerRect.anchorMin = Vector2.zero;
                innerRect.anchorMax = Vector2.one;
                innerRect.offsetMin = new Vector2(3f, 3f);
                innerRect.offsetMax = new Vector2(-3f, -3f);
                var bgImg = innerObj.AddComponent<Image>();
                bgImg.color = CardIdleBg;
                bgImg.raycastTarget = false;
                sealCardBackgrounds[i] = bgImg;

                var iconObj = new GameObject("EmblemIcon");
                var iconRect = iconObj.AddComponent<RectTransform>();
                iconRect.SetParent(innerRect, false);
                iconRect.anchoredPosition = new Vector2(0f, 11f);
                iconRect.sizeDelta = new Vector2(38f, 38f);
                var iconImg = iconObj.AddComponent<Image>();
                iconImg.sprite = icons[i];
                iconImg.color = HUDSettings.TextPrimary;
                iconImg.raycastTarget = false;

                CreateText("Label", innerRect, font, 16, HUDSettings.TextPrimary, TextAnchor.MiddleCenter,
                    new Vector2(0f, -21f), new Vector2(138f, 24f), "[" + (i + 1) + "] " + names[i]);
            }

            // Tombol Luncurkan & Batal (dapat diketuk sentuhan maupun keyboard E/Enter & Esc)
            confirmButtonRect = CreateActionChip(panelRect, font, "ConfirmLaunchButton",
                new Vector2(-78f, -56f), new Vector2(214f, 40f),
                new Color(0.20f, 0.42f, 0.36f, 0.96f), "[E / Enter] Luncurkan");

            cancelButtonRect = CreateActionChip(panelRect, font, "CancelButton",
                new Vector2(142f, -56f), new Vector2(166f, 40f),
                new Color(0.24f, 0.25f, 0.28f, 0.92f), "[Esc] Batal");

            ApplySafeArea(Screen.width, Screen.height, Screen.safeArea, force: true);
            RefreshSelectionVisuals();
            canvasObj.SetActive(false);
        }

        public void Open(PaperBoatSeal initialSeal = PaperBoatSeal.Gandum)
        {
            selectedSeal = PaperBoatSeals.IsValid(initialSeal) ? initialSeal : PaperBoatSeal.Gandum;
            isOpen = true;
            openedFrameCount = Time.frameCount;
            if (canvasObj != null && !canvasObj.activeSelf)
                canvasObj.SetActive(true);
            ApplySafeArea(Screen.width, Screen.height, Screen.safeArea, force: true);
            if (panelGroup != null)
                panelGroup.alpha = 1f;
            RefreshSelectionVisuals();
        }

        public void Close(bool notifyCancel = false)
        {
            if (!isOpen && (canvasObj == null || !canvasObj.activeSelf))
                return;

            isOpen = false;
            if (panelGroup != null)
                panelGroup.alpha = 0f;
            if (canvasObj != null && canvasObj.activeSelf)
                canvasObj.SetActive(false);

            if (notifyCancel)
                onCancelled?.Invoke();
        }

        public void SelectSeal(PaperBoatSeal seal)
        {
            if (!PaperBoatSeals.IsValid(seal) || selectedSeal == seal)
                return;
            selectedSeal = seal;
            RefreshSelectionVisuals();
        }

        public void CycleSeal(int delta)
        {
            int idx = SealToIndex(selectedSeal);
            idx = ((idx + delta) % 3 + 3) % 3;
            SelectSeal(IndexToSeal(idx));
        }

        public void ConfirmLaunch()
        {
            if (!isOpen)
                return;
            PaperBoatSeal chosen = selectedSeal;
            Close(notifyCancel: false);
            onConfirmed?.Invoke(chosen);
        }

        /// <summary>
        /// Mengembalikan true hanya ketika panel terbuka dan titik layar jatuh di dalam panel Pemilih Cap.
        /// </summary>
        public bool ContainsScreenPoint(Vector2 screenPos)
        {
            if (!isOpen || panelRect == null || canvasObj == null || !canvasObj.activeSelf)
                return false;
            return RectTransformUtility.RectangleContainsScreenPoint(panelRect, screenPos, null);
        }

        public Vector2 GetSealButtonScreenCenter(PaperBoatSeal seal)
        {
            int idx = SealToIndex(seal);
            return GetRectScreenCenter(sealCardRects[idx]);
        }

        public Vector2 GetLaunchButtonScreenCenter() => GetRectScreenCenter(confirmButtonRect);
        public Vector2 GetCancelButtonScreenCenter() => GetRectScreenCenter(cancelButtonRect);

        /// <summary>
        /// Memproses input keyboard dan sentuhan/klik saat pemilih cap terbuka.
        /// Zero-GC ketika tertutup (langsung return).
        /// </summary>
        public void TickInput()
        {
            if (!isOpen)
                return;

            ApplySafeArea(Screen.width, Screen.height, Screen.safeArea, force: false);

            // Hindari tombol E yang baru membuka pemilih langsung mengonfirmasi di frame yang sama
            bool canConfirmKeyboardThisFrame = Time.frameCount > openedFrameCount;

            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame)
                    SelectSeal(PaperBoatSeal.Gandum);
                else if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame)
                    SelectSeal(PaperBoatSeal.Daun);
                else if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame)
                    SelectSeal(PaperBoatSeal.Bintang);
                else if (kb.leftArrowKey.wasPressedThisFrame)
                    CycleSeal(-1);
                else if (kb.rightArrowKey.wasPressedThisFrame)
                    CycleSeal(1);
                else if (kb.escapeKey.wasPressedThisFrame)
                {
                    Close(notifyCancel: true);
                    return;
                }
                else if (canConfirmKeyboardThisFrame &&
                         (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame))
                {
                    ConfirmLaunch();
                    return;
                }
            }

            if (EnhancedTouchSupport.enabled)
            {
                var touches = FingerTouch.activeTouches;
                for (int i = 0; i < touches.Count; i++)
                {
                    var t = touches[i];
                    if (t.phase == UnityEngine.InputSystem.TouchPhase.Began && HandleScreenTap(t.screenPosition))
                        return;
                }
            }

            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                HandleScreenTap(mouse.position.ReadValue());
            }
        }

        public bool HandleScreenTap(Vector2 screenPos)
        {
            if (!isOpen || !ContainsScreenPoint(screenPos))
                return false;

            for (int i = 0; i < 3; i++)
            {
                if (sealCardRects[i] != null && RectTransformUtility.RectangleContainsScreenPoint(sealCardRects[i], screenPos, null))
                {
                    SelectSeal(IndexToSeal(i));
                    return true;
                }
            }

            if (confirmButtonRect != null && RectTransformUtility.RectangleContainsScreenPoint(confirmButtonRect, screenPos, null))
            {
                ConfirmLaunch();
                return true;
            }

            if (cancelButtonRect != null && RectTransformUtility.RectangleContainsScreenPoint(cancelButtonRect, screenPos, null))
            {
                Close(notifyCancel: true);
                return true;
            }

            return true;
        }

        private void RefreshSelectionVisuals()
        {
            int activeIdx = SealToIndex(selectedSeal);
            for (int i = 0; i < 3; i++)
            {
                bool selected = i == activeIdx;
                if (sealCardBackgrounds[i] != null)
                    sealCardBackgrounds[i].color = selected ? CardSelectedBg : CardIdleBg;
                if (sealCardBorders[i] != null)
                    sealCardBorders[i].color = selected ? BorderSelected : BorderIdle;
            }
        }

        private void ApplySafeArea(float screenW, float screenH, Rect safeArea, bool force)
        {
            if (screenW <= 1f || screenH <= 1f || safeAreaRoot == null)
                return;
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

        private static Vector2 GetRectScreenCenter(RectTransform rt)
        {
            if (rt == null)
                return Vector2.zero;
            Vector3[] corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            Vector3 center = (corners[0] + corners[2]) * 0.5f;
            return new Vector2(center.x, center.y);
        }

        private static int SealToIndex(PaperBoatSeal seal)
        {
            switch (seal)
            {
                case PaperBoatSeal.Daun: return 1;
                case PaperBoatSeal.Bintang: return 2;
                default: return 0;
            }
        }

        private static PaperBoatSeal IndexToSeal(int idx)
        {
            switch (idx)
            {
                case 1: return PaperBoatSeal.Daun;
                case 2: return PaperBoatSeal.Bintang;
                default: return PaperBoatSeal.Gandum;
            }
        }

        private static RectTransform CreateActionChip(
            Transform parent,
            Font font,
            string name,
            Vector2 anchoredPos,
            Vector2 size,
            Color bgColor,
            string label)
        {
            var go = new GameObject(name);
            var rt = go.AddComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            var img = go.AddComponent<Image>();
            img.color = bgColor;
            img.raycastTarget = false;
            CreateText("Label", rt, font, 16, HUDSettings.TextPrimary, TextAnchor.MiddleCenter, Vector2.zero, size - new Vector2(12f, 4f), label);
            return rt;
        }

        private static Text CreateText(
            string name,
            Transform parent,
            Font font,
            int fontSize,
            Color color,
            TextAnchor align,
            Vector2 anchoredPos,
            Vector2 size,
            string text)
        {
            var go = new GameObject(name);
            var rt = go.AddComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            var txt = go.AddComponent<Text>();
            txt.font = font;
            txt.fontSize = fontSize;
            txt.color = color;
            txt.alignment = align;
            txt.raycastTarget = false;
            txt.text = text;
            return txt;
        }

        private static void EnsureSprites()
        {
            if (wheatSprite == null) wheatSprite = BuildWheatSprite();
            if (leafSprite == null) leafSprite = BuildLeafSprite();
            if (starSprite == null) starSprite = BuildStarSprite();
        }

        private static Sprite BuildWheatSprite()
        {
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            var pixels = new Color32[s * s];
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float nx = (x - 31.5f) / 30f;
                    float ny = (y - 31.5f) / 30f;
                    bool stem = Mathf.Abs(nx) < 0.08f && ny > -0.82f && ny < 0.78f;
                    bool grain = false;
                    for (int g = 0; g < 3; g++)
                    {
                        float cy = -0.25f + g * 0.34f;
                        float dxL = nx + 0.24f;
                        float dyL = ny - cy - (nx + 0.24f) * 0.45f;
                        float dxR = nx - 0.24f;
                        float dyR = ny - cy + (nx - 0.24f) * 0.45f;
                        if ((dxL * dxL) / 0.045f + (dyL * dyL) / 0.014f <= 1f ||
                            (dxR * dxR) / 0.045f + (dyR * dyR) / 0.014f <= 1f)
                            grain = true;
                    }
                    bool tip = (nx * nx) / 0.018f + ((ny - 0.72f) * (ny - 0.72f)) / 0.036f <= 1f;
                    pixels[y * s + x] = (stem || grain || tip) ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite BuildLeafSprite()
        {
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            var pixels = new Color32[s * s];
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float nx = (x - 31.5f) / 30f;
                    float ny = (y - 31.5f) / 30f;
                    // Diagonal pointed leaf silhouette + central vein cutout
                    float u = (nx + ny) * 0.707f;
                    float v = (-nx + ny) * 0.707f;
                    bool blade = u > -0.65f && u < 0.78f && Mathf.Abs(v) < (0.46f * (1f - Mathf.Abs(u - 0.06f) / 0.76f));
                    bool vein = Mathf.Abs(v) < 0.045f && u > -0.45f && u < 0.45f;
                    bool stem = u <= -0.58f && u > -0.92f && Mathf.Abs(v) < 0.07f;
                    bool on = (blade && !vein) || stem;
                    pixels[y * s + x] = on ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite BuildStarSprite()
        {
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            var pixels = new Color32[s * s];
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float ax = Mathf.Abs((x - 31.5f) / 30f);
                    float ay = Mathf.Abs((y - 31.5f) / 30f);
                    // Crisp 4-point compass star silhouette (astroid curve + diamond core)
                    bool star = Mathf.Pow(ax, 0.62f) + Mathf.Pow(ay, 0.62f) <= 0.88f;
                    pixels[y * s + x] = star ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        public void Dispose()
        {
            isOpen = false;
            if (canvasObj != null)
                UnityEngine.Object.Destroy(canvasObj);
        }
    }
}
