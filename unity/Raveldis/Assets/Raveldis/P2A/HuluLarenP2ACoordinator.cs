using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Raveldis.P1.Core;
using Raveldis.P1.Input;
using Raveldis.P1.Traversal;
using Raveldis.P1.UI;
using Raveldis.P2A.Interaction;
using Raveldis.P2A.River;
using UnityEngine;
using UnityEngine.Rendering;

namespace Raveldis.P2A
{
    /// <summary>
    /// Koordinator P2A (P2A.1 Siklus Sungai + P2A.2 Interaksi Kontekstual) yang menempel ke HuluLarenP1
    /// melalui hook generik satu arah (P2A -> P1).
    /// Menjamin satu timer tunggal siklus sungai dan jalur resolusi/eksekusi interaksi deterministik (zero-GC steady-state).
    /// Jika komponen ini nonaktif atau tidak ada di scene, HuluLarenP1 berjalan 100% identik dengan perilaku RC3.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HuluLarenP2ACoordinator : MonoBehaviour
    {
        public const string FloodHazardFeedbackMessage = "Buih tadi menutup pijakan. Tunggu air surut.";
        public const string WoodenCartTargetId = "inspect_wooden_farm_cart";
        public const string SouthRiverbankTargetId = "inspect_south_riverbank_marker";
        public const string WoodenCartNarrative = "Gerobak kayu penuh jejak tanah basah.";
        public const string SouthRiverbankNarrative = "Takik patok menandai naik-turun arus.";

        public static readonly Vector3 SouthRiverbankMarkerPosition = new Vector3(-2.85f, 0f, -6.55f);

        [SerializeField] private HuluLarenP1 targetController;
        [SerializeField] private double initialCycleTimeSeconds = 0.0;
        [SerializeField] private bool autoAdvance = true;
        [SerializeField] private bool spawnDefaultInspectionTargets = true;

        private RiverCycleModel model;
        private HuluLarenP1 boundController;
        private bool isControllerSubscribed;
        private bool paused;
        private bool focusLost;
        private bool captureModeActive;
        private bool captureP2A2ModeActive;
        private string captureOutputDir;
        private bool quitAfterCapture;

        // P2A.2 Contextual Interaction subsystems (pra-alokasi, zero-GC steady-state)
        private InteractableRegistry interactionRegistry;
        private InteractionLineOfSight interactionLos;
        private InteractionResolver interactionResolver;
        private Camera cachedMainCamera;
        private double interactionClock;
        private string lastDisplayedTargetId;
        private InspectablePropTarget focusedPropTarget;
        private InspectablePropTarget woodenCartTarget;
        private InspectablePropTarget southRiverbankTarget;
        private GameObject spawnedRiverbankMarkerRoot;
        private readonly List<Material> spawnedPropMaterials = new List<Material>(6);
        private bool cartTargetBound;
        private int cartSearchAttempts;
        private Action<InspectablePropTarget> cachedInspectCallback;

        public static HuluLarenP2ACoordinator ActiveInstance { get; private set; }

        public event Action<RiverCycleSnapshot> OnSnapshotUpdated;

        public RiverCycleModel Model
        {
            get
            {
                if (model == null)
                    model = new RiverCycleModel(initialCycleTimeSeconds);
                return model;
            }
        }

        public RiverCycleSnapshot CurrentSnapshot => Model.Current;
        public bool IsBoundToController => boundController != null && isControllerSubscribed;
        public bool AutoAdvance
        {
            get => autoAdvance;
            set => autoAdvance = value;
        }
        public bool SpawnDefaultInspectionTargets
        {
            get => spawnDefaultInspectionTargets;
            set => spawnDefaultInspectionTargets = value;
        }

        public InteractableRegistry InteractionRegistry
        {
            get
            {
                EnsureInteractionSubsystems();
                return interactionRegistry;
            }
        }

        public InteractionLineOfSight InteractionLos
        {
            get
            {
                EnsureInteractionSubsystems();
                return interactionLos;
            }
        }

        public InteractionResolver InteractionResolver
        {
            get
            {
                EnsureInteractionSubsystems();
                return interactionResolver;
            }
        }

        public string LastDisplayedTargetId => lastDisplayedTargetId;
        public double InteractionClock => interactionClock;
        public InspectablePropTarget WoodenCartTarget => woodenCartTarget;
        public InspectablePropTarget SouthRiverbankTarget => southRiverbankTarget;

        void Awake()
        {
            if (model == null)
                model = new RiverCycleModel(initialCycleTimeSeconds);
            EnsureInteractionSubsystems();
            ParseCaptureCommandLine();
        }

        void OnEnable()
        {
            ActiveInstance = this;
            EnsureInteractionSubsystems();
            TryBindController();
            BroadcastSnapshot();
        }

        void Start()
        {
            EnsureInteractionSubsystems();
            TryBindController();
            EnsureDefaultInspectionTargets();
            BroadcastSnapshot();

            if (captureP2A2ModeActive)
                StartCoroutine(CaptureP2A2EvidenceRoutine());
            else if (captureModeActive)
                StartCoroutine(CaptureP2A1EvidenceRoutine());
        }

        void Update()
        {
            // Lazy re-bind jika HuluLarenP1 dibuat setelah coordinator pada scene/test bootstrap
            if (boundController == null)
            {
                TryBindController();
                if (boundController != null)
                {
                    EnsureDefaultInspectionTargets();
                    BroadcastSnapshot();
                }
            }
        }

        void OnApplicationPause(bool pauseStatus)
        {
            paused = pauseStatus;
            if (pauseStatus)
                ClearInteractionState();
        }

        void OnDisable()
        {
            ClearInteractionState();
            UnbindController();
            if (ActiveInstance == this)
                ActiveInstance = null;
        }

        void OnDestroy()
        {
            ClearInteractionState();
            UnbindController();
            CleanupSpawnedProps();
            if (ActiveInstance == this)
                ActiveInstance = null;
        }

        public void BindTo(HuluLarenP1 controller)
        {
            if (boundController == controller && isControllerSubscribed) return;
            UnbindController();
            targetController = controller;
            TryBindController();
            EnsureDefaultInspectionTargets();
            BroadcastSnapshot();
        }

        public void SetInteractionTimeForTest(double timeSeconds)
        {
            interactionClock = timeSeconds >= 0.0 ? timeSeconds : 0.0;
        }

        public void ClearInteractionState()
        {
            lastDisplayedTargetId = null;
            interactionResolver?.ClearActiveTarget();
            SetFocusedProp(null);
            if (boundController != null)
                boundController.SetContextualPrompt(false, string.Empty, string.Empty);
        }

        /// <summary>
        /// Mengatur waktu siklus secara deterministik (untuk pengujian &amp; capture screenshot).
        /// </summary>
        public RiverCycleSnapshot SetCycleTime(double absoluteTimeSeconds)
        {
            RiverCycleSnapshot snap = Model.SetTime(absoluteTimeSeconds);
            BroadcastSnapshot();
            return snap;
        }

        /// <summary>
        /// Memajukan siklus secara eksplisit tanpa bergantung pada Time.deltaTime.
        /// </summary>
        public RiverCycleSnapshot AdvanceCycle(double deltaSeconds)
        {
            RiverCycleSnapshot snap = Model.Advance(deltaSeconds);
            BroadcastSnapshot();
            return snap;
        }

        /// <summary>
        /// Reset siklus eksplisit untuk restart scene (tidak pernah dipanggil oleh respawn pemain).
        /// </summary>
        public RiverCycleSnapshot ResetCycle(double startTimeSeconds = 0.0)
        {
            RiverCycleSnapshot snap = Model.Reset(startTimeSeconds);
            BroadcastSnapshot();
            return snap;
        }

        /// <summary>
        /// Evaluasi hazard batu pada tick aktual setelah CharacterMotor.Step dan sebelum CrossingTracker.EvaluateGround.
        /// Island, Bridge, South, dan North selalu dikembalikan aman (false).
        /// </summary>
        public bool EvaluateSupportHazard(
            string surfaceName,
            Vector3 supportPoint,
            out Vector3 waterContactPoint,
            out string feedbackMessage)
        {
            waterContactPoint = supportPoint;
            feedbackMessage = string.Empty;

            if (!isActiveAndEnabled)
                return false;

            if (!string.Equals(surfaceName, "Stone", StringComparison.Ordinal))
                return false;

            StoneCycleState stoneState = Model.Current.GetStoneStateForZ(supportPoint.z);
            if (!stoneState.IsHazardous)
                return false;

            waterContactPoint = new Vector3(supportPoint.x, stoneState.WaterSurfaceY, supportPoint.z);
            feedbackMessage = FloodHazardFeedbackMessage;
            return true;
        }

        public bool TryBindWoodenFarmCart()
        {
            if (cartTargetBound && woodenCartTarget != null)
                return true;

            GameObject cartObj = GameObject.Find("WoodenFarmCart");
            if (cartObj == null)
                return false;

            EnsureInteractionSubsystems();
            Collider cartCollider = cartObj.GetComponent<BoxCollider>();
            if (cartCollider == null)
                cartCollider = cartObj.GetComponentInChildren<Collider>();

            var target = cartObj.GetComponent<InspectablePropTarget>();
            if (target == null)
                target = cartObj.AddComponent<InspectablePropTarget>();

            // WoodenFarmCart berdiri pada world Y = 0.48m -> offset lokal Y = 0.44m menempatkan InteractionPoint di Y = 0.92m (rentang 0.85–1.0m)
            // TargetRoot memakai cartObj.transform (khusus prop, BUKAN ENV_Laren_RuralProps)
            target.Configure(
                id: WoodenCartTargetId,
                verb: "Periksa",
                label: "Gerobak Kayu",
                narrativeMessage: WoodenCartNarrative,
                localOffset: new Vector3(0f, 0.44f, 0f),
                colliderRef: cartCollider,
                propRoot: cartObj.transform,
                inspectedCallback: cachedInspectCallback,
                enterRadiusValue: InteractionResolver.DefaultEnterRadius,
                exitRadiusValue: InteractionResolver.DefaultExitRadius,
                bias: 0f,
                highlightRadius: 1.48f,
                highlightLocalY: -0.45f);

            woodenCartTarget = target;
            interactionRegistry.Register(target);
            cartTargetBound = true;
            return true;
        }

        public InspectablePropTarget EnsureSouthRiverbankMarker()
        {
            if (southRiverbankTarget != null)
                return southRiverbankTarget;

            EnsureInteractionSubsystems();

            var markerRoot = new GameObject("SouthRiverbankMarker");
            markerRoot.transform.SetParent(transform, false);
            markerRoot.transform.position = SouthRiverbankMarkerPosition;
            markerRoot.transform.rotation = Quaternion.Euler(0f, 18f, 0f);
            spawnedRiverbankMarkerRoot = markerRoot;

            var col = markerRoot.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.52f, 0f);
            col.size = new Vector3(0.56f, 1.04f, 0.56f);

            Shader litShader = Shader.Find("Raveldis/P1/Lit");
            if (litShader == null) litShader = Shader.Find("Universal Render Pipeline/Lit");
            Material woodMat = CreatePropMaterial(litShader, new Color(0.45f, 0.31f, 0.20f, 1f));
            Material stoneMat = CreatePropMaterial(litShader, new Color(0.66f, 0.63f, 0.55f, 1f));
            Material markMat = CreatePropMaterial(litShader, new Color(0.84f, 0.75f, 0.53f, 1f));
            Material ropeMat = CreatePropMaterial(litShader, new Color(0.70f, 0.59f, 0.38f, 1f));

            // Alas batu kapur di tepi selatan (visual saja, tanpa collider duplikat)
            CreateVisualPart(markerRoot.transform, "StoneBase", PrimitiveType.Cylinder,
                new Vector3(0f, 0.11f, 0f), new Vector3(0.54f, 0.11f, 0.54f), Vector3.zero, stoneMat);
            // Tiang kayu pengukur arus sungai
            CreateVisualPart(markerRoot.transform, "GaugePost", PrimitiveType.Cube,
                new Vector3(0f, 0.56f, 0f), new Vector3(0.16f, 1.04f, 0.16f), Vector3.zero, woodMat);
            // Papan kecil penanda tinggi air (3 garis takik)
            CreateVisualPart(markerRoot.transform, "GaugeNotchLow", PrimitiveType.Cube,
                new Vector3(0f, 0.38f, 0.09f), new Vector3(0.20f, 0.04f, 0.04f), Vector3.zero, markMat);
            CreateVisualPart(markerRoot.transform, "GaugeNotchMid", PrimitiveType.Cube,
                new Vector3(0f, 0.58f, 0.09f), new Vector3(0.22f, 0.04f, 0.04f), Vector3.zero, markMat);
            CreateVisualPart(markerRoot.transform, "GaugeNotchHigh", PrimitiveType.Cube,
                new Vector3(0f, 0.78f, 0.09f), new Vector3(0.24f, 0.05f, 0.04f), Vector3.zero, markMat);
            // Lilitan tali tipis di kepala patok
            CreateVisualPart(markerRoot.transform, "RopeWrap", PrimitiveType.Cylinder,
                new Vector3(0f, 0.94f, 0f), new Vector3(0.21f, 0.06f, 0.21f), Vector3.zero, ropeMat);

            Physics.SyncTransforms();

            var target = markerRoot.AddComponent<InspectablePropTarget>();
            target.Configure(
                id: SouthRiverbankTargetId,
                verb: "Periksa",
                label: "Patok Sungai",
                narrativeMessage: SouthRiverbankNarrative,
                localOffset: new Vector3(0f, 0.90f, 0f),
                colliderRef: col,
                propRoot: markerRoot.transform,
                inspectedCallback: cachedInspectCallback,
                enterRadiusValue: InteractionResolver.DefaultEnterRadius,
                exitRadiusValue: InteractionResolver.DefaultExitRadius,
                bias: 0f,
                highlightRadius: 0.70f,
                highlightLocalY: 0.03f);

            southRiverbankTarget = target;
            interactionRegistry.Register(target);
            return target;
        }

        private void EnsureInteractionSubsystems()
        {
            if (interactionRegistry == null)
                interactionRegistry = new InteractableRegistry();

            if (interactionLos == null)
            {
                // Named arguments wajib sesuai signature aktual InteractionLineOfSight
                interactionLos = new InteractionLineOfSight(
                    primaryCapacity: InteractionLineOfSight.InitialBufferCapacity,
                    fallbackCapacity: InteractionLineOfSight.FallbackBufferCapacity,
                    layerMask: Physics.DefaultRaycastLayers,
                    eyeHeight: InteractionLineOfSight.DefaultEyeHeight);
            }

            if (interactionResolver == null)
                interactionResolver = new InteractionResolver(interactionRegistry, interactionLos.HasLineOfSight);

            if (cachedInspectCallback == null)
                cachedInspectCallback = HandlePropInspected;
        }

        private void EnsureDefaultInspectionTargets()
        {
            if (!spawnDefaultInspectionTargets)
                return;

            EnsureSouthRiverbankMarker();
            if (!cartTargetBound && cartSearchAttempts < 3)
            {
                cartSearchAttempts++;
                TryBindWoodenFarmCart();
            }
        }

        private void HandlePropInspected(InspectablePropTarget prop)
        {
            if (prop == null || boundController == null || boundController.Notifications == null)
                return;

            boundController.Notifications.Enqueue(
                prop.InspectionMessage,
                NotificationCategory.Environment,
                FeedbackAccent.Discovery,
                2.8f);
        }

        private void SetFocusedProp(InspectablePropTarget nextProp)
        {
            if (ReferenceEquals(focusedPropTarget, nextProp))
                return;

            if (focusedPropTarget != null)
                focusedPropTarget.SetFocused(false);

            focusedPropTarget = nextProp;

            if (focusedPropTarget != null)
                focusedPropTarget.SetFocused(true);
        }

        private Material CreatePropMaterial(Shader shader, Color color)
        {
            if (shader == null)
                return null;
            var mat = new Material(shader);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.08f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
            spawnedPropMaterials.Add(mat);
            return mat;
        }

        private static void CreateVisualPart(
            Transform parent,
            string partName,
            PrimitiveType primitive,
            Vector3 localPos,
            Vector3 localScale,
            Vector3 localEuler,
            Material mat)
        {
            var go = GameObject.CreatePrimitive(primitive);
            go.name = partName;
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            go.transform.localEulerAngles = localEuler;
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                if (mat != null) mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.On;
            }
        }

        private void CleanupSpawnedProps()
        {
            if (woodenCartTarget != null)
            {
                interactionRegistry?.Unregister(woodenCartTarget);
                woodenCartTarget = null;
            }
            if (southRiverbankTarget != null)
            {
                interactionRegistry?.Unregister(southRiverbankTarget);
                southRiverbankTarget = null;
            }
            if (spawnedRiverbankMarkerRoot != null)
            {
                Destroy(spawnedRiverbankMarkerRoot);
                spawnedRiverbankMarkerRoot = null;
            }
            for (int i = 0; i < spawnedPropMaterials.Count; i++)
            {
                if (spawnedPropMaterials[i] != null)
                    Destroy(spawnedPropMaterials[i]);
            }
            spawnedPropMaterials.Clear();
            cartTargetBound = false;
            cartSearchAttempts = 0;
        }

        private void TryBindController()
        {
            if (boundController != null && isControllerSubscribed) return;
            HuluLarenP1 candidate = targetController != null
                ? targetController
                : FindFirstObjectByType<HuluLarenP1>();
            if (candidate == null) return;

            boundController = candidate;
            boundController.OnPreSimulationTick += HandlePreSimulationTick;
            boundController.OnPostGroundEvaluated += HandlePostGroundEvaluated;
            boundController.OnRespawned += HandleRespawned;
            boundController.OnFocusChanged += HandleFocusChanged;
            boundController.OnPauseChanged += HandlePauseChanged;
            boundController.SetSupportHazardEvaluator(EvaluateSupportHazard);
            isControllerSubscribed = true;
        }

        private void UnbindController()
        {
            if (boundController == null) return;
            if (isControllerSubscribed)
            {
                boundController.OnPreSimulationTick -= HandlePreSimulationTick;
                boundController.OnPostGroundEvaluated -= HandlePostGroundEvaluated;
                boundController.OnRespawned -= HandleRespawned;
                boundController.OnFocusChanged -= HandleFocusChanged;
                boundController.OnPauseChanged -= HandlePauseChanged;
                boundController.ClearSupportHazardEvaluator(EvaluateSupportHazard);
                isControllerSubscribed = false;
            }
            boundController = null;
        }

        private void HandlePreSimulationTick(float dt)
        {
            if (!isActiveAndEnabled || paused)
                return;

            if (autoAdvance && dt > 0f)
                Model.Advance(dt);

            if (spawnDefaultInspectionTargets && !cartTargetBound && cartSearchAttempts < 3)
            {
                cartSearchAttempts++;
                TryBindWoodenFarmCart();
            }

            BroadcastSnapshot();
        }

        private void HandlePostGroundEvaluated(in PlayerInputFrame input, float dt)
        {
            if (!isActiveAndEnabled || paused || focusLost || boundController == null || boundController.Player == null)
            {
                ClearInteractionState();
                return;
            }

            if (dt > 0f)
                interactionClock += dt;

            EnsureInteractionSubsystems();

            // Simpan target yang ditampilkan pada frame sebelumnya sebelum Resolve frame terbaru
            string displayedBeforeResolve = lastDisplayedTargetId;

            if (cachedMainCamera == null)
                cachedMainCamera = Camera.main;

            Vector3 playerPos = boundController.Player.transform.position;
            Vector3 bodyFwd = boundController.BodyVisual != null
                ? boundController.BodyVisual.forward
                : boundController.Player.transform.forward;
            Vector3 camFwd = cachedMainCamera != null ? cachedMainCamera.transform.forward : bodyFwd;
            bool isFalling = !boundController.IsGrounded && boundController.VerticalVelocity < -0.01f;

            var context = new InteractionContext(
                playerPosition: playerPos,
                playerForward: bodyFwd,
                cameraForward: camFwd,
                isGrounded: boundController.IsGrounded,
                timeSeconds: interactionClock,
                playerRoot: boundController.Player.transform,
                isFalling: isFalling,
                isRespawning: false);

            // Resolve selalu memakai kondisi frame terbaru
            InteractionResolution resolution = interactionResolver.Resolve(in context);

            // Jump memiliki prioritas penuh atas Interact; eksekusi hanya diizinkan bila target identik dengan frame sebelumnya
            bool allowInteract = input.InteractPressed && !input.JumpPressed && !boundController.JumpedThisFrame;
            if (allowInteract && resolution.HasTarget)
            {
                interactionResolver.TryExecuteActive(
                    in context,
                    interactPressed: true,
                    expectedTargetId: displayedBeforeResolve);
            }

            // Sinkronisasi state tampilan frame ini untuk prompt HUD, tombol mobile, dan highlight visual
            if (resolution.HasTarget)
            {
                lastDisplayedTargetId = resolution.Target.TargetId;
                var propTarget = resolution.Target as InspectablePropTarget;
                SetFocusedProp(propTarget);
                propTarget?.TickHighlightVisual(interactionClock);
                boundController.SetContextualPrompt(true, resolution.VerbLabel, resolution.TargetLabel);
            }
            else
            {
                lastDisplayedTargetId = null;
                SetFocusedProp(null);
                boundController.SetContextualPrompt(false, string.Empty, string.Empty);
            }
        }

        private void HandleRespawned()
        {
            ClearInteractionState();
        }

        private void HandleFocusChanged(bool focused)
        {
            focusLost = !focused;
            if (!focused)
                ClearInteractionState();
        }

        private void HandlePauseChanged(bool isPaused)
        {
            paused = isPaused;
            if (isPaused)
                ClearInteractionState();
        }

        private void BroadcastSnapshot()
        {
            OnSnapshotUpdated?.Invoke(Model.Current);
        }

        private void ParseCaptureCommandLine()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "-raveldisCaptureP2A1Screenshots", StringComparison.OrdinalIgnoreCase))
                    captureModeActive = true;
                else if (string.Equals(args[i], "-raveldisCaptureP2A2Screenshots", StringComparison.OrdinalIgnoreCase))
                    captureP2A2ModeActive = true;
                else if (string.Equals(args[i], "-raveldisReportDir", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                    captureOutputDir = args[++i];
                else if (string.Equals(args[i], "-raveldisQuitOnDone", StringComparison.OrdinalIgnoreCase))
                    quitAfterCapture = true;
            }
            if ((captureModeActive || captureP2A2ModeActive) && string.IsNullOrWhiteSpace(captureOutputDir))
                captureOutputDir = Path.Combine(Application.persistentDataPath, captureP2A2ModeActive ? "P2A2Evidence" : "P2A1Evidence");
        }

        private IEnumerator CaptureP2A2EvidenceRoutine()
        {
            Directory.CreateDirectory(captureOutputDir);
            Application.runInBackground = true;
            autoAdvance = false;
            SetCycleTime(2.0); // Fase Low agar sungai tenang selama evidensi P2A.2

            yield return new WaitForSeconds(0.65f);
            TryBindController();
            EnsureDefaultInspectionTargets();
            TryBindWoodenFarmCart();

            if (boundController == null || boundController.Player == null)
            {
                Debug.LogError("[RAVELDIS_P2A2_SS] HuluLarenP1 not ready for P2A.2 screenshot capture.");
                if (quitAfterCapture) Application.Quit(1);
                yield break;
            }

            boundController.LocationBanner?.HideImmediate();
            boundController.SetHUDMode(HUDMode.Player);
            if (boundController.MobileUI != null && boundController.MobileUI.Root != null)
                boundController.MobileUI.Root.SetActive(false);

            // SS-01: Idle (spawn area, jauh dari target -> tidak ada prompt, HUD bersih)
            boundController.Notifications?.ClearAll();
            TeleportPlayer(new Vector3(0f, 0.08f, -9.2f), 0f, 18f, 4.6f);
            yield return WaitFixedFrames(6);
            Debug.Log($"[RAVELDIS_P2A2_SS] SS-01 idle promptVisible={boundController.PlayerHUD.IsContextualPromptVisible} lastTarget={lastDisplayedTargetId ?? "none"}");
            yield return CaptureSingle("SS-01-idle.png");

            // SS-02: Desktop Prompt pada WoodenFarmCart (pendekatan sisi timur gerobak)
            Vector3 cartPos = woodenCartTarget != null ? woodenCartTarget.InteractionPoint : new Vector3(-2.9f, 0.92f, -10.8f);
            Vector3 cartEastApproach = new Vector3(cartPos.x + 1.55f, 0.08f, cartPos.z - 0.10f);
            TeleportPlayer(cartEastApproach, -90f, 20f, 3.8f);
            yield return WaitFixedFrames(8);
            Debug.Log($"[RAVELDIS_P2A2_SS] SS-02 desktopPromptCart promptVisible={boundController.PlayerHUD.IsContextualPromptVisible} text='{boundController.PlayerHUD.CurrentContextualPromptText}' target={lastDisplayedTargetId ?? "none"} cartPointY={cartPos.y:F2}");
            yield return CaptureSingle("SS-02-desktop-prompt-cart.png");

            // SS-03: Eksekusi inspeksi WoodenFarmCart -> toast naratif muncul
            if (woodenCartTarget != null)
            {
                var execCtx = BuildCurrentContextForCapture();
                bool ok = interactionResolver.TryExecuteActive(in execCtx, interactPressed: true, expectedTargetId: lastDisplayedTargetId);
                yield return WaitFixedFrames(5);
                Debug.Log($"[RAVELDIS_P2A2_SS] SS-03 inspectCart executed={ok} count={woodenCartTarget.InspectionCount} notifs={boundController.Notifications.VisibleCount}");
            }
            yield return CaptureSingle("SS-03-inspect-cart.png");

            // SS-04: Inspeksi objek tepi sungai selatan (SouthRiverbankMarker) dari sudut 3/4 agar patok & highlight terlihat jelas
            boundController.Notifications?.ClearAll();
            Vector3 markerPos = southRiverbankTarget != null ? southRiverbankTarget.InteractionPoint : SouthRiverbankMarkerPosition + Vector3.up * 0.9f;
            TeleportPlayer(new Vector3(markerPos.x + 1.05f, 0.08f, markerPos.z - 0.95f), -42f, 22f, 3.6f);
            yield return WaitFixedFrames(8);
            if (southRiverbankTarget != null)
            {
                interactionClock += 1.0;
                var execCtx = BuildCurrentContextForCapture();
                bool ok = interactionResolver.TryExecuteActive(in execCtx, interactPressed: true, expectedTargetId: lastDisplayedTargetId);
                yield return WaitFixedFrames(5);
                Debug.Log($"[RAVELDIS_P2A2_SS] SS-04 inspectRiverbankMarker executed={ok} text='{boundController.PlayerHUD.CurrentContextualPromptText}' count={southRiverbankTarget.InspectionCount} pos={SouthRiverbankMarkerPosition:F2}");
            }
            yield return CaptureSingle("SS-04-inspect-riverbank.png");

            // SS-05: Occlusion — dinding penghalang di antara pemain dan Patok Sungai -> prompt tersembunyi
            boundController.Notifications?.ClearAll();
            TeleportPlayer(new Vector3(markerPos.x + 0.15f, 0.08f, markerPos.z - 1.45f), 0f, 22f, 3.9f);
            var occluder = GameObject.CreatePrimitive(PrimitiveType.Cube);
            occluder.name = "P2A2_CaptureOccluder";
            occluder.transform.position = new Vector3(markerPos.x + 0.05f, 1.0f, markerPos.z - 0.72f);
            occluder.transform.localScale = new Vector3(1.8f, 2.0f, 0.22f);
            var occShader = Shader.Find("Raveldis/P1/Lit");
            Material occMat = occShader != null ? new Material(occShader) : null;
            if (occMat != null)
            {
                if (occMat.HasProperty("_BaseColor")) occMat.SetColor("_BaseColor", new Color(0.55f, 0.50f, 0.44f, 1f));
                occluder.GetComponent<Renderer>().sharedMaterial = occMat;
            }
            Physics.SyncTransforms();
            yield return WaitFixedFrames(6);
            Debug.Log($"[RAVELDIS_P2A2_SS] SS-05 occlusion promptVisible={boundController.PlayerHUD.IsContextualPromptVisible} lastTarget={lastDisplayedTargetId ?? "none"}");
            yield return CaptureSingle("SS-05-occlusion.png");
            Destroy(occluder);
            if (occMat != null) Destroy(occMat);
            Physics.SyncTransforms();

            // SS-06: Target Switching — awalnya fokus Patok Sungai, lalu menoleh ke Peti Kayu setelah dwell >= 0.15s
            var switchPropObj = new GameObject("P2A2_SwitchProp");
            switchPropObj.transform.position = new Vector3(markerPos.x + 1.65f, 0f, markerPos.z - 0.05f);
            var swCol = switchPropObj.AddComponent<BoxCollider>();
            swCol.center = new Vector3(0f, 0.45f, 0f);
            swCol.size = new Vector3(0.55f, 0.90f, 0.55f);
            Material swMat = CreatePropMaterial(Shader.Find("Raveldis/P1/Lit"), new Color(0.62f, 0.42f, 0.26f, 1f));
            CreateVisualPart(switchPropObj.transform, "CrateVisual", PrimitiveType.Cube,
                new Vector3(0f, 0.45f, 0f), new Vector3(0.55f, 0.90f, 0.55f), Vector3.zero, swMat);
            Physics.SyncTransforms();
            var switchTarget = switchPropObj.AddComponent<InspectablePropTarget>();
            switchTarget.Configure(
                id: "inspect_switch_crate",
                verb: "Periksa",
                label: "Peti Kayu",
                narrativeMessage: "Peti kayu berisi tali cadangan.",
                localOffset: new Vector3(0f, 0.85f, 0f),
                colliderRef: swCol,
                propRoot: switchPropObj.transform,
                inspectedCallback: cachedInspectCallback,
                highlightRadius: 0.68f,
                highlightLocalY: 0.03f);
            interactionRegistry.Register(switchTarget);

            // Berdiri di antara keduanya: posisi pertama lebih dekat & menghadap Patok Sungai, lalu geser & hadap ke Peti Kayu (> 0.15s dwell)
            TeleportPlayer(new Vector3(markerPos.x + 0.35f, 0.08f, markerPos.z - 1.35f), -18f, 22f, 4.0f);
            yield return new WaitForSeconds(0.22f);
            string beforeSwitch = lastDisplayedTargetId;
            TeleportPlayer(new Vector3(markerPos.x + 1.15f, 0.08f, markerPos.z - 1.35f), 28f, 22f, 4.0f);
            yield return new WaitForSeconds(0.25f);
            Debug.Log($"[RAVELDIS_P2A2_SS] SS-06 targetSwitch before={beforeSwitch ?? "none"} after={lastDisplayedTargetId ?? "none"} text='{boundController.PlayerHUD.CurrentContextualPromptText}'");
            yield return CaptureSingle("SS-06-target-switching.png");
            interactionRegistry.Unregister(switchTarget);
            Destroy(switchPropObj);
            Physics.SyncTransforms();

            // SS-07: Mobile Button (Simulasi Desktop -raveldisShowMobileUI, bukan perangkat Android fisik)
            if (boundController.MobileUI != null && boundController.MobileUI.Root != null)
                boundController.MobileUI.Root.SetActive(true);
            boundController.ApplyMobileControlMode(JoystickMode.Fixed);
            TeleportPlayer(new Vector3(markerPos.x + 1.05f, 0.08f, markerPos.z - 0.95f), -42f, 22f, 3.8f);
            yield return WaitFixedFrames(8);
            Debug.Log($"[RAVELDIS_P2A2_SS] SS-07 mobileButtonSim visible={boundController.MobileUI.IsInteractPromptVisible} verb='{boundController.MobileUI.CurrentInteractVerb}' alpha={boundController.MobileUI.InteractButtonAlpha:F2}");
            yield return CaptureSingle("SS-07-mobile-button-sim.png");

            // SS-08: Multitouch State (Simulasi UI Mobile — tombol Interact + Joystick + Jump terlihat jelas tanpa tumpang tindih)
            TeleportPlayer(cartEastApproach, -90f, 20f, 4.0f);
            yield return WaitFixedFrames(8);
            Debug.Log($"[RAVELDIS_P2A2_SS] SS-08 multitouchSim visible={boundController.MobileUI.IsInteractPromptVisible} idleCoveragePct={MobileControlsUI.ComputeIdleScreenCoveragePercent(Screen.width, Screen.height, boundController.MobileSettings):F2}");
            yield return CaptureSingle("SS-08-multitouch-sim.png");
            if (boundController.MobileUI != null && boundController.MobileUI.Root != null)
                boundController.MobileUI.Root.SetActive(false);

            // SS-09: Airborne — pemain melompat di dekat target -> prompt langsung hilang
            TeleportPlayer(new Vector3(markerPos.x + 0.15f, 1.35f, markerPos.z - 1.35f), 0f, 22f, 4.2f);
            yield return WaitFixedFrames(2);
            Debug.Log($"[RAVELDIS_P2A2_SS] SS-09 airborne grounded={boundController.IsGrounded} promptVisible={boundController.PlayerHUD.IsContextualPromptVisible} lastTarget={lastDisplayedTargetId ?? "none"}");
            yield return CaptureSingle("SS-09-airborne.png");

            // SS-10: Respawn Cleanup — aktifkan target, jatuh ke sungai, pastikan prompt bersih pasca-respawn
            boundController.Notifications?.ClearAll();
            TeleportPlayer(new Vector3(markerPos.x + 0.15f, 0.08f, markerPos.z - 1.45f), 0f, 22f, 4.2f);
            yield return WaitFixedFrames(6); // Rekam lastSafePosition & tampilkan prompt
            int fallsBefore = boundController.RiverFalls;
            TeleportPlayer(new Vector3(0f, -0.8f, -1.5f), 0f, 22f, 4.2f);
            for (int f = 0; f < 20 && boundController.RiverFalls == fallsBefore; f++)
                yield return null;
            Debug.Log($"[RAVELDIS_P2A2_SS] SS-10 respawnCleanup falls={boundController.RiverFalls} promptVisible={boundController.PlayerHUD.IsContextualPromptVisible} lastTarget={lastDisplayedTargetId ?? "none"} pos={boundController.Player.transform.position:F2}");
            yield return CaptureSingle("SS-10-respawn-cleanup.png");

            Debug.Log("[RAVELDIS_P2A2_SS] CAPTURE_COMPLETE -> " + captureOutputDir);
            if (quitAfterCapture) Application.Quit(0);
        }

        private InteractionContext BuildCurrentContextForCapture()
        {
            if (cachedMainCamera == null)
                cachedMainCamera = Camera.main;
            Vector3 playerPos = boundController.Player.transform.position;
            Vector3 bodyFwd = boundController.BodyVisual != null
                ? boundController.BodyVisual.forward
                : boundController.Player.transform.forward;
            Vector3 camFwd = cachedMainCamera != null ? cachedMainCamera.transform.forward : bodyFwd;
            return new InteractionContext(
                playerPosition: playerPos,
                playerForward: bodyFwd,
                cameraForward: camFwd,
                isGrounded: boundController.IsGrounded,
                timeSeconds: interactionClock,
                playerRoot: boundController.Player.transform,
                isFalling: !boundController.IsGrounded && boundController.VerticalVelocity < -0.01f,
                isRespawning: false);
        }

        private IEnumerator CaptureP2A1EvidenceRoutine()
        {
            Directory.CreateDirectory(captureOutputDir);
            Application.runInBackground = true;
            autoAdvance = false;

            // Tunggu HuluLarenP1, Traveler preview, dan HuluLarenRiverDressing siap
            yield return new WaitForSeconds(0.55f);
            TryBindController();
            if (boundController == null || boundController.Player == null)
            {
                Debug.LogError("[RAVELDIS_P2A1_SS] HuluLarenP1 not ready for screenshot capture.");
                if (quitAfterCapture) Application.Quit(1);
                yield break;
            }

            boundController.LocationBanner?.HideImmediate();
            boundController.SetHUDMode(HUDMode.Player);

            // Sudut kamera konsisten untuk perbandingan Low / Telegraph / High pada Batu Selatan (0, 0, -3)
            Vector3 bankObservePos = new Vector3(-2.6f, 0.08f, -7.2f);
            const float compareYaw = 30f;
            const float comparePitch = 28f;
            const float compareDist = 4.6f;

            // SS-01: Low (t = 2.0s)
            yield return CaptureStaticPhaseShot("SS-01-low.png", 2.0, bankObservePos, compareYaw, comparePitch, compareDist);

            // SS-02: Telegraph Start (t = 6.2s)
            yield return CaptureStaticPhaseShot("SS-02-telegraph-start.png", 6.2, bankObservePos, compareYaw, comparePitch, compareDist);

            // SS-03: Telegraph Peak (t = 7.85s)
            yield return CaptureStaticPhaseShot("SS-03-telegraph-peak.png", 7.85, bankObservePos, compareYaw, comparePitch, compareDist);

            // SS-04: High (t = 9.5s — batu selatan tertutup buih/air tinggi)
            yield return CaptureStaticPhaseShot("SS-04-high.png", 9.5, bankObservePos, compareYaw, comparePitch, compareDist);

            // SS-05: North/South Offset (t = 7.4s -> South=Telegraph 7.4s, North=High 8.6s!)
            yield return CaptureStaticPhaseShot("SS-05-north-south-offset.png", 7.4, new Vector3(-3.8f, 0.08f, -7.6f), 26f, 34f, 6.8f);

            // SS-06: Standing Sweep — berdiri di Batu Selatan saat t=7.95s, lalu naik ke High (t=8.15s)
            boundController.Notifications?.ClearExpiredForRespawn();
            SetCycleTime(2.0);
            TeleportPlayer(new Vector3(-1.8f, 0.08f, -7.8f), 14f, 22f, 4.8f);
            yield return WaitFixedFrames(4); // Rekam lastSafePosition valid di tepi selatan
            SetCycleTime(7.90);
            TeleportPlayer(new Vector3(0f, 0.14f, -3.0f), 16f, 24f, 4.8f);
            yield return WaitFixedFrames(4); // Mendarat aman saat Telegraph akhir
            int fallsBeforeStanding = boundController.RiverFalls;
            SetCycleTime(8.25); // Transisi langsung ke High saat berdiri di batu
            yield return WaitFixedFrames(2);
            Debug.Log($"[RAVELDIS_P2A1_SS] SS-06 standingSweep fallsBefore={fallsBeforeStanding} fallsAfter={boundController.RiverFalls} pos={boundController.Player.transform.position:F2} stoneFlag={boundController.StoneFlag}");
            yield return CaptureSingle("SS-06-standing-sweep.png");

            // SS-07: Landing During High — jatuh turun ke Batu Selatan saat t=9.2s -> langsung tersapu pada tick mendarat
            boundController.Notifications?.ClearExpiredForRespawn();
            SetCycleTime(2.0);
            TeleportPlayer(new Vector3(2.2f, 0.08f, -7.8f), -16f, 22f, 4.8f);
            yield return WaitFixedFrames(4); // Rekam lastSafePosition di (+2.2, -7.8)
            SetCycleTime(9.2);
            TeleportPlayer(new Vector3(0f, 0.55f, -3.0f), -16f, 24f, 4.8f);
            int fallsBeforeLanding = boundController.RiverFalls;
            for (int f = 0; f < 30 && boundController.RiverFalls == fallsBeforeLanding; f++)
                yield return null;
            yield return WaitFixedFrames(2);
            Debug.Log($"[RAVELDIS_P2A1_SS] SS-07 landingDuringHigh fallsBefore={fallsBeforeLanding} fallsAfter={boundController.RiverFalls} pos={boundController.Player.transform.position:F2} stoneFlag={boundController.StoneFlag}");
            yield return CaptureSingle("SS-07-landing-during-high.png");

            // SS-08: Safe Island during High (t = 9.2s — tunggu toast 2.6s dari SS-07 selesai alami agar bukti tidak ambigu)
            SetCycleTime(9.2);
            TeleportPlayer(new Vector3(0f, 0.14f, 0.0f), 20f, 22f, 4.6f);
            yield return new WaitForSeconds(2.9f);
            yield return WaitFixedFrames(6);
            Debug.Log($"[RAVELDIS_P2A1_SS] SS-08 safeIsland pos={boundController.Player.transform.position:F2} surface={boundController.LastSupportSurface} falls={boundController.RiverFalls} activeNotifs={boundController.Notifications.Visible.Count}");
            yield return CaptureSingle("SS-08-safe-island.png");

            // SS-09: Safe Bridge during High (t = 9.2s — Jembatan Barat tetap aman tanpa toast tersisa)
            SetCycleTime(9.2);
            TeleportPlayer(new Vector3(-7.0f, 0.14f, 0.0f), 14f, 20f, 4.6f);
            yield return WaitFixedFrames(8);
            Debug.Log($"[RAVELDIS_P2A1_SS] SS-09 safeBridge pos={boundController.Player.transform.position:F2} surface={boundController.LastSupportSurface} falls={boundController.RiverFalls} activeNotifs={boundController.Notifications.Visible.Count}");
            yield return CaptureSingle("SS-09-safe-bridge.png");

            // SS-10: Respawn Recovery — karakter pulih Idle di lastSafePosition dinamis & siklus tidak direset (t tetap 9.2s+)
            double timeBeforeRespawnCheck = Model.WorldTime;
            SetCycleTime(9.4);
            TeleportPlayer(new Vector3(-2.4f, 0.08f, -7.6f), 150f, 12f, 3.0f);
            yield return WaitFixedFrames(4);
            TeleportPlayer(new Vector3(0f, 0.14f, -3.0f), 150f, 12f, 3.0f);
            yield return WaitFixedFrames(4);
            boundController.OrbitCamera?.SetOrientationForTest(155f, 12f, 3.1f);
            boundController.SnapCameraToPlayer();
            yield return WaitFixedFrames(6);
            Debug.Log($"[RAVELDIS_P2A1_SS] SS-10 respawnRecovery pos={boundController.Player.transform.position:F2} lastSafe={boundController.LastSafePosition:F2} timeBefore={timeBeforeRespawnCheck:F2} timeAfter={Model.WorldTime:F2}");
            yield return CaptureSingle("SS-10-respawn-recovery.png");

            Debug.Log("[RAVELDIS_P2A1_SS] CAPTURE_COMPLETE -> " + captureOutputDir);
            if (quitAfterCapture) Application.Quit(0);
        }

        private IEnumerator CaptureStaticPhaseShot(string fileName, double cycleTime, Vector3 playerPos, float yaw, float pitch, float dist)
        {
            SetCycleTime(cycleTime);
            TeleportPlayer(playerPos, yaw, pitch, dist);
            yield return WaitFixedFrames(6);
            StoneCycleState s = Model.Current.South;
            StoneCycleState n = Model.Current.North;
            Debug.Log($"[RAVELDIS_P2A1_SS] {fileName} | t={cycleTime:F2} | South={s.Phase}({s.LocalTime:F2}s,foam={s.FoamScaleMultiplier:F2}x,y={s.WaterSurfaceY:F3}) | North={n.Phase}({n.LocalTime:F2}s,foam={n.FoamScaleMultiplier:F2}x,y={n.WaterSurfaceY:F3})");
            yield return CaptureSingle(fileName);
        }

        private void TeleportPlayer(Vector3 pos, float yaw, float pitch, float dist)
        {
            var cc = boundController.Player;
            cc.enabled = false;
            cc.transform.position = pos;
            cc.enabled = true;
            Physics.SyncTransforms();
            boundController.OrbitCamera?.SetOrientationForTest(yaw, pitch, dist);
            boundController.SnapCameraToPlayer();
        }

        private IEnumerator CaptureSingle(string fileName)
        {
            yield return new WaitForEndOfFrame();
            string path = Path.Combine(captureOutputDir, fileName);
            ScreenCapture.CaptureScreenshot(path);
            yield return WaitFixedFrames(3);
            Debug.Log("[RAVELDIS_P2A1_SS] Captured: " + path);
        }

        private static IEnumerator WaitFixedFrames(int count)
        {
            for (int i = 0; i < count; i++)
                yield return null;
        }
    }
}
