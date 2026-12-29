using Raveldis.P1.Input;
using UnityEngine;
using UnityEngine.UI;

namespace Raveldis.P1.UI
{
    /// <summary>
    /// Antarmuka kontrol mobile minimalis & transparan P1.1-007 (UGUI Canvas + Safe Area):
    /// - Floating / Fixed circular analog joystick (radial 80% sweet-spot marker, tanpa angka % pada UI normal).
    /// - Circular jump button dengan ikon panah naik orisinal (visual 140, touch 164).
    /// - Target cakupan visual idle <= 15% luas layar (terpisah dari debug HUD).
    /// - RaycastTarget = false pada elemen visual agar tidak memicu event ganda atau konflik EventSystem.
    /// </summary>
    public sealed class MobileControlsUI
    {
        private readonly MobileControlSettings settings;
        private readonly GameObject canvasObj;
        private readonly CanvasScaler scaler;
        private readonly RectTransform safeAreaRoot;

        private readonly RectTransform joystickRoot;
        private readonly CanvasGroup joystickGroup;
        private readonly Image joystickRing80;
        private readonly RectTransform joystickThumb;

        private readonly RectTransform jumpRoot;
        private readonly CanvasGroup jumpGroup;
        private readonly RectTransform jumpVisual;
        private readonly RectTransform interactRoot;
        private readonly CanvasGroup interactGroup;
        private readonly RectTransform interactVisual;
        private readonly Text interactLabelText;
        private readonly Text debugMagnitudeText;

        private float joyAlpha;
        private float jumpAlpha;
        private float jumpScale = 1f;
        private float interactAlpha;
        private float interactScale = 1f;
        private bool interactVisible;
        private string cachedInteractVerb;
        private string cachedInteractLabel;
        private float cachedW = -1f;
        private float cachedH = -1f;
        private Rect cachedSafe;
        private string cachedDebugMagnitude;

        private static Sprite circleSprite;
        private static Sprite ringSprite;
        private static Sprite upArrowSprite;

        public GameObject Root => canvasObj;
        public RectTransform JoystickRect => joystickRoot;
        public RectTransform JumpRect => jumpRoot;
        public RectTransform InteractRect => interactRoot;
        public RectTransform SafeAreaRect => safeAreaRoot;
        public bool IsInteractPromptVisible => interactVisible;
        public float InteractButtonAlpha => interactGroup != null ? interactGroup.alpha : 0f;
        public string CurrentInteractVerb => cachedInteractVerb ?? string.Empty;
        public string CurrentInteractLabel => cachedInteractLabel ?? string.Empty;

        public MobileControlsUI(Transform parent, MobileControlSettings settings)
        {
            this.settings = settings ?? new MobileControlSettings();
            EnsureSprites();

            canvasObj = new GameObject("P1MobileControlsCanvas");
            canvasObj.transform.SetParent(parent, false);
            var canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(MobileControlSettings.ReferenceWidth, MobileControlSettings.ReferenceHeight);
            scaler.matchWidthOrHeight = 0.5f;

            // Safe area container
            var safeObj = new GameObject("SafeArea");
            safeAreaRoot = safeObj.AddComponent<RectTransform>();
            safeAreaRoot.SetParent(canvasObj.transform, false);
            safeAreaRoot.anchorMin = Vector2.zero;
            safeAreaRoot.anchorMax = Vector2.one;
            safeAreaRoot.offsetMin = Vector2.zero;
            safeAreaRoot.offsetMax = Vector2.zero;

            // --- Joystick (Bottom-Left) ---
            float outerSize = this.settings.JoystickOuterRadius * 2f;
            float thumbSize = this.settings.JoystickThumbRadius * 2f;
            float ring80Size = this.settings.JoystickMaxDisplacement * this.settings.SweetSpotMarkerNormalized * 2f;

            var joyObj = new GameObject("FloatingJoystick");
            joystickRoot = joyObj.AddComponent<RectTransform>();
            joystickRoot.SetParent(safeAreaRoot, false);
            joystickRoot.anchorMin = Vector2.zero;
            joystickRoot.anchorMax = Vector2.zero;
            joystickRoot.pivot = new Vector2(0.5f, 0.5f);
            joystickRoot.sizeDelta = new Vector2(outerSize, outerSize);
            joystickRoot.anchoredPosition = this.settings.FixedJoystickSafeOffset;

            joystickGroup = joyObj.AddComponent<CanvasGroup>();
            joystickGroup.alpha = this.settings.JoystickIdleOpacity;
            joystickGroup.blocksRaycasts = false;
            joystickGroup.interactable = false;
            joyAlpha = this.settings.JoystickIdleOpacity;

            var outerImg = joyObj.AddComponent<Image>();
            outerImg.sprite = ringSprite;
            outerImg.color = new Color(1f, 1f, 1f, 0.72f);
            outerImg.raycastTarget = false;

            // Radial 80% sweet-spot marker (subtle ring, intensifies as stick grows)
            var r80Obj = new GameObject("SweetSpotRing80");
            var r80Rect = r80Obj.AddComponent<RectTransform>();
            r80Rect.SetParent(joystickRoot, false);
            r80Rect.sizeDelta = new Vector2(ring80Size, ring80Size);
            joystickRing80 = r80Obj.AddComponent<Image>();
            joystickRing80.sprite = ringSprite;
            joystickRing80.color = new Color(0.85f, 0.96f, 1f, 0.18f);
            joystickRing80.raycastTarget = false;

            var thumbObj = new GameObject("Thumb");
            joystickThumb = thumbObj.AddComponent<RectTransform>();
            joystickThumb.SetParent(joystickRoot, false);
            joystickThumb.sizeDelta = new Vector2(thumbSize, thumbSize);
            var thumbImg = thumbObj.AddComponent<Image>();
            thumbImg.sprite = circleSprite;
            thumbImg.color = new Color(1f, 1f, 1f, 0.92f);
            thumbImg.raycastTarget = false;

            // Debug-only magnitude label (hidden on normal player UI)
            var dbgObj = new GameObject("DebugMagnitude");
            var dbgRect = dbgObj.AddComponent<RectTransform>();
            dbgRect.SetParent(joystickRoot, false);
            dbgRect.anchoredPosition = new Vector2(0f, this.settings.JoystickOuterRadius + 24f);
            dbgRect.sizeDelta = new Vector2(120f, 32f);
            debugMagnitudeText = dbgObj.AddComponent<Text>();
            debugMagnitudeText.alignment = TextAnchor.MiddleCenter;
            debugMagnitudeText.fontSize = 20;
            debugMagnitudeText.color = Color.white;
            debugMagnitudeText.raycastTarget = false;
            debugMagnitudeText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            dbgObj.SetActive(this.settings.ShowDebugMagnitude);

            // --- Jump Button (Bottom-Right) ---
            var jumpObj = new GameObject("JumpButton");
            jumpRoot = jumpObj.AddComponent<RectTransform>();
            jumpRoot.SetParent(safeAreaRoot, false);
            jumpRoot.anchorMin = new Vector2(1f, 0f);
            jumpRoot.anchorMax = new Vector2(1f, 0f);
            jumpRoot.pivot = new Vector2(0.5f, 0.5f);
            jumpRoot.sizeDelta = new Vector2(this.settings.JumpVisualDiameter, this.settings.JumpVisualDiameter);
            jumpRoot.anchoredPosition = new Vector2(-this.settings.JumpButtonSafeOffset.x, this.settings.JumpButtonSafeOffset.y);

            jumpGroup = jumpObj.AddComponent<CanvasGroup>();
            jumpGroup.alpha = this.settings.JumpIdleOpacity;
            jumpGroup.blocksRaycasts = false;
            jumpGroup.interactable = false;
            jumpAlpha = this.settings.JumpIdleOpacity;

            var jumpVisObj = new GameObject("Visual");
            jumpVisual = jumpVisObj.AddComponent<RectTransform>();
            jumpVisual.SetParent(jumpRoot, false);
            jumpVisual.sizeDelta = new Vector2(this.settings.JumpVisualDiameter, this.settings.JumpVisualDiameter);
            var jumpCircle = jumpVisObj.AddComponent<Image>();
            jumpCircle.sprite = circleSprite;
            jumpCircle.color = new Color(0.92f, 0.96f, 1f, 0.85f);
            jumpCircle.raycastTarget = false;

            var arrowObj = new GameObject("UpArrowIcon");
            var arrowRect = arrowObj.AddComponent<RectTransform>();
            arrowRect.SetParent(jumpVisual, false);
            arrowRect.sizeDelta = new Vector2(this.settings.JumpVisualDiameter * 0.46f, this.settings.JumpVisualDiameter * 0.46f);
            var arrowImg = arrowObj.AddComponent<Image>();
            arrowImg.sprite = upArrowSprite;
            arrowImg.color = new Color(0.10f, 0.16f, 0.22f, 0.95f);
            arrowImg.raycastTarget = false;

            // --- Contextual Interact Button (Above-Left of Jump, hidden when idle) ---
            Vector2 interactSafeOffset = this.settings.GetInteractSafeOffsetFromBottomRight();
            var interactObj = new GameObject("InteractButton");
            interactRoot = interactObj.AddComponent<RectTransform>();
            interactRoot.SetParent(safeAreaRoot, false);
            interactRoot.anchorMin = new Vector2(1f, 0f);
            interactRoot.anchorMax = new Vector2(1f, 0f);
            interactRoot.pivot = new Vector2(0.5f, 0.5f);
            interactRoot.sizeDelta = new Vector2(this.settings.InteractVisualDiameter, this.settings.InteractVisualDiameter);
            interactRoot.anchoredPosition = new Vector2(-interactSafeOffset.x, interactSafeOffset.y);

            interactGroup = interactObj.AddComponent<CanvasGroup>();
            interactGroup.alpha = 0f;
            interactGroup.blocksRaycasts = false;
            interactGroup.interactable = false;
            interactAlpha = 0f;
            interactVisible = false;

            var interactVisObj = new GameObject("Visual");
            interactVisual = interactVisObj.AddComponent<RectTransform>();
            interactVisual.SetParent(interactRoot, false);
            interactVisual.sizeDelta = new Vector2(this.settings.InteractVisualDiameter, this.settings.InteractVisualDiameter);
            var interactCircle = interactVisObj.AddComponent<Image>();
            interactCircle.sprite = circleSprite;
            interactCircle.color = new Color(0.090f, 0.145f, 0.169f, 0.86f);
            interactCircle.raycastTarget = false;

            var interactRingObj = new GameObject("AccentRing");
            var interactRingRect = interactRingObj.AddComponent<RectTransform>();
            interactRingRect.SetParent(interactVisual, false);
            interactRingRect.sizeDelta = new Vector2(this.settings.InteractVisualDiameter, this.settings.InteractVisualDiameter);
            var interactRingImg = interactRingObj.AddComponent<Image>();
            interactRingImg.sprite = ringSprite;
            interactRingImg.color = new Color(0.894f, 0.765f, 0.451f, 0.95f);
            interactRingImg.raycastTarget = false;

            var interactTextObj = new GameObject("VerbLabel");
            var interactTextRect = interactTextObj.AddComponent<RectTransform>();
            interactTextRect.SetParent(interactVisual, false);
            interactTextRect.sizeDelta = new Vector2(this.settings.InteractVisualDiameter * 0.86f, 40f);
            interactLabelText = interactTextObj.AddComponent<Text>();
            interactLabelText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            interactLabelText.fontSize = 20;
            interactLabelText.alignment = TextAnchor.MiddleCenter;
            interactLabelText.color = new Color(0.945f, 0.918f, 0.843f, 1f);
            interactLabelText.raycastTarget = false;
            cachedInteractVerb = "Periksa";
            cachedInteractLabel = string.Empty;
            interactLabelText.text = cachedInteractVerb;

            ApplySafeArea(Screen.width, Screen.height, Screen.safeArea, force: true);
        }

        public void SetContextualPrompt(bool visible, string verb, string label)
        {
            interactVisible = visible;
            if (!visible)
            {
                interactAlpha = 0f;
                interactScale = 1f;
                if (interactGroup != null && !Mathf.Approximately(interactGroup.alpha, 0f))
                    interactGroup.alpha = 0f;
                if (interactVisual != null && interactVisual.localScale != Vector3.one)
                    interactVisual.localScale = Vector3.one;
                return;
            }

            string normalizedVerb = string.IsNullOrWhiteSpace(verb) ? "Periksa" : verb;
            string normalizedLabel = label ?? string.Empty;
            if (!string.Equals(cachedInteractVerb, normalizedVerb, System.StringComparison.Ordinal))
            {
                cachedInteractVerb = normalizedVerb;
                if (interactLabelText != null)
                    interactLabelText.text = cachedInteractVerb;
            }
            if (!string.Equals(cachedInteractLabel, normalizedLabel, System.StringComparison.Ordinal))
                cachedInteractLabel = normalizedLabel;

            if (interactGroup != null && interactGroup.alpha <= 0.001f)
            {
                interactAlpha = settings.InteractIdleOpacity;
                interactGroup.alpha = interactAlpha;
            }
        }

        public void Tick(TouchInputReader touchReader, float dt)
        {
            if (touchReader == null || canvasObj == null || !canvasObj.activeSelf) return;

            bool anyActive = touchReader.LeftTouchId >= 0 || touchReader.RightTouchId >= 0 ||
                             touchReader.PinchTouchId >= 0 || touchReader.JumpTouchId >= 0 ||
                             touchReader.InteractTouchId >= 0;
            if (!anyActive)
                ApplySafeArea(Screen.width, Screen.height, Screen.safeArea, force: false);

            // Joystick fade & position
            bool joyActive = touchReader.LeftTouchId >= 0;
            float targetJoyAlpha = joyActive ? settings.JoystickActiveOpacity : settings.JoystickIdleOpacity;
            float joySpeed = settings.JoystickFadeDuration > 0.001f ? (1f / settings.JoystickFadeDuration) : 100f;
            joyAlpha = Mathf.MoveTowards(joyAlpha, targetJoyAlpha, joySpeed * dt);
            if (!Mathf.Approximately(joystickGroup.alpha, joyAlpha))
                joystickGroup.alpha = joyAlpha;

            Vector2 originScreen = joyActive ? touchReader.JoystickOriginScreen : touchReader.FixedJoystickCenterScreen;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(safeAreaRoot, originScreen, null, out Vector2 localOrigin);
            if ((Vector2)joystickRoot.localPosition != localOrigin)
                joystickRoot.localPosition = localOrigin;

            Vector2 stick = touchReader.Stick;
            Vector2 thumbPosition = stick * settings.JoystickMaxDisplacement;
            if (joystickThumb.anchoredPosition != thumbPosition)
                joystickThumb.anchoredPosition = thumbPosition;

            // Umpan balik radial intensitas (halus di 80%, penuh di 100%)
            float mag = stick.magnitude;
            if (mag < settings.JoystickDeadzone)
            {
                SetRingColor(new Color(0.85f, 0.96f, 1f, 0.16f));
            }
            else if (mag < settings.SweetSpotMarkerNormalized)
            {
                float t = Mathf.InverseLerp(settings.JoystickDeadzone, settings.SweetSpotMarkerNormalized, mag);
                SetRingColor(new Color(0.75f, 0.95f, 1f, Mathf.Lerp(0.22f, 0.58f, t)));
            }
            else if (mag < 0.97f)
            {
                // Sweet-spot highlight around 80%
                SetRingColor(new Color(0.55f, 1f, 0.85f, 0.88f));
            }
            else
            {
                SetRingColor(new Color(1f, 0.92f, 0.55f, 1f));
            }

            if (debugMagnitudeText.gameObject.activeSelf != settings.ShowDebugMagnitude)
                debugMagnitudeText.gameObject.SetActive(settings.ShowDebugMagnitude);
            if (settings.ShowDebugMagnitude)
            {
                string magnitudeText = $"{Mathf.RoundToInt(mag * 100f)}%";
                if (cachedDebugMagnitude != magnitudeText)
                {
                    debugMagnitudeText.text = magnitudeText;
                    cachedDebugMagnitude = magnitudeText;
                }
            }

            // Jump button feedback (visual animation never delays input)
            bool jPressed = touchReader.IsJumpVisualPressed;
            float targetJumpAlpha = jPressed ? settings.JumpPressedOpacity : settings.JumpIdleOpacity;
            float targetJumpScale = jPressed ? settings.JumpPressedScale : 1f;
            float jumpSpeed = settings.JumpFeedbackDuration > 0.001f ? (1f / settings.JumpFeedbackDuration) : 100f;
            jumpAlpha = Mathf.MoveTowards(jumpAlpha, targetJumpAlpha, jumpSpeed * dt);
            jumpScale = Mathf.MoveTowards(jumpScale, targetJumpScale, jumpSpeed * dt);
            if (!Mathf.Approximately(jumpGroup.alpha, jumpAlpha))
                jumpGroup.alpha = jumpAlpha;
            Vector3 visualScale = new Vector3(jumpScale, jumpScale, 1f);
            if (jumpVisual.localScale != visualScale)
                jumpVisual.localScale = visualScale;

            // Contextual interact button feedback & position sync (hidden when no target)
            if (interactRoot != null && interactGroup != null && interactVisual != null)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(safeAreaRoot, touchReader.InteractButtonCenterScreen, null, out Vector2 localInteractPos);
                if ((Vector2)interactRoot.localPosition != localInteractPos)
                    interactRoot.localPosition = localInteractPos;

                bool showInteract = interactVisible;
                bool iPressed = showInteract && touchReader.IsInteractVisualPressed;
                float targetInteractAlpha = showInteract
                    ? (iPressed ? settings.InteractPressedOpacity : settings.InteractIdleOpacity)
                    : 0f;
                float targetInteractScale = iPressed ? settings.InteractPressedScale : 1f;
                float interactSpeed = settings.InteractFeedbackDuration > 0.001f ? (1f / settings.InteractFeedbackDuration) : 100f;
                interactAlpha = showInteract
                    ? Mathf.MoveTowards(interactAlpha, targetInteractAlpha, interactSpeed * dt)
                    : 0f;
                interactScale = Mathf.MoveTowards(interactScale, targetInteractScale, interactSpeed * dt);

                if (!Mathf.Approximately(interactGroup.alpha, interactAlpha))
                    interactGroup.alpha = interactAlpha;
                Vector3 iVisualScale = new Vector3(interactScale, interactScale, 1f);
                if (interactVisual.localScale != iVisualScale)
                    interactVisual.localScale = iVisualScale;
            }
        }

        private void SetRingColor(Color color)
        {
            if (joystickRing80.color != color)
                joystickRing80.color = color;
        }

        public void ApplySafeArea(float screenW, float screenH, Rect safeArea, bool force = false)
        {
            if (screenW <= 1f || screenH <= 1f) return;
            if (!force && Mathf.Approximately(cachedW, screenW) && Mathf.Approximately(cachedH, screenH) && cachedSafe == safeArea)
                return;

            cachedW = screenW;
            cachedH = screenH;
            cachedSafe = safeArea.width > 1f && safeArea.height > 1f ? safeArea : new Rect(0f, 0f, screenW, screenH);

            Vector2 min = new Vector2(cachedSafe.xMin / screenW, cachedSafe.yMin / screenH);
            Vector2 max = new Vector2(cachedSafe.xMax / screenW, cachedSafe.yMax / screenH);
            safeAreaRoot.anchorMin = min;
            safeAreaRoot.anchorMax = max;
            safeAreaRoot.offsetMin = Vector2.zero;
            safeAreaRoot.offsetMax = Vector2.zero;
        }

        public static float ComputeIdleScreenCoveragePercent(float screenW, float screenH, MobileControlSettings s)
        {
            if (screenW <= 1f || screenH <= 1f) return 0f;
            float scale = MobileControlSettings.ComputeCanvasScale(screenW, screenH, 0.5f);
            float joyR = s.JoystickOuterRadius * scale;
            float jumpR = (s.JumpVisualDiameter * 0.5f) * scale;
            float controlArea = Mathf.PI * (joyR * joyR + jumpR * jumpR);
            return (controlArea / (screenW * screenH)) * 100f;
        }

        public void Dispose()
        {
            if (canvasObj != null) Object.DestroyImmediate(canvasObj);
        }

        private static void EnsureSprites()
        {
            if (circleSprite == null) circleSprite = CreateCircleSprite(128, filled: true, thickness: 1f);
            if (ringSprite == null) ringSprite = CreateCircleSprite(128, filled: false, thickness: 0.08f);
            if (upArrowSprite == null) upArrowSprite = CreateUpArrowSprite(96);
        }

        private static Sprite CreateCircleSprite(int size, bool filled, float thickness)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            float half = (size - 1) * 0.5f;
            float outer = half - 1f;
            float inner = filled ? 0f : outer * (1f - thickness);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(half, half));
                    float a = 0f;
                    if (d <= outer)
                    {
                        float outerEdge = Mathf.Clamp01(outer - d + 0.5f);
                        float innerEdge = filled ? 1f : Mathf.Clamp01(d - inner + 0.5f);
                        a = Mathf.Min(outerEdge, innerEdge);
                    }
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        private static Sprite CreateUpArrowSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            for (int y = 0; y < size; y++)
            {
                float ny = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float nx = Mathf.Abs(x / (float)(size - 1) - 0.5f) * 2f;
                    bool inHead = ny >= 0.44f && ny <= 0.84f && nx <= (0.84f - ny) * 1.45f;
                    bool inShaft = ny >= 0.16f && ny <= 0.52f && nx <= 0.22f;
                    tex.SetPixel(x, y, (inHead || inShaft) ? Color.white : Color.clear);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }
    }
}
