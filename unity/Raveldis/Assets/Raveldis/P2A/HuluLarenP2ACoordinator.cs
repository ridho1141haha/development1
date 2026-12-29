using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Raveldis.P1.Core;
using Raveldis.P1.Feedback;
using Raveldis.P1.Input;
using Raveldis.P1.Traversal;
using Raveldis.P1.UI;
using Raveldis.P2A.Discovery;
using Raveldis.P2A.Interaction;
using Raveldis.P2A.River;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Raveldis.P2A
{
    /// <summary>
    /// Koordinator P2A (P2A.1 Siklus Sungai + P2A.2 Interaksi Kontekstual + P2A.3 Bukti &amp; Papan Laporan Bersama)
    /// yang menempel ke HuluLarenP1 melalui hook generik satu arah (P2A -> P1).
    /// Menjamin satu timer tunggal siklus sungai, resolusi interaksi zero-GC steady-state,
    /// serta sinkronisasi papan laporan bersama dengan optimistic concurrency.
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
        public const string DefaultWorldId = "hulu_laren_shared";
        public const string DefaultPlayerId = "player_a";
        public const string DefaultDisplayName = "Kendi";

        public static readonly Vector3 SouthRiverbankMarkerPosition = new Vector3(-2.85f, 0f, -6.55f);
        // Board_South berada pada posisi (1.8, -6.4) menghadap selatan-barat daya menuju SouthSpawn (0, -9).
        public static readonly Vector3 BoardSouthPosition = new Vector3(1.80f, 0f, -6.40f);
        // Board_North disesuaikan dari (1.8, 6.4) ke (-2.20, 6.50) karena area X=+1.3..+5.8 ditempati fondasi kincir
        // dan karung tepung (FlourSack_1..3); pada (-2.20, 6.50) papan berdiri bersih di tepi utara & terbaca >= 12 m dari seberang.
        public static readonly Vector3 BoardNorthPosition = new Vector3(-2.20f, 0f, 6.50f);
        // Gulungan Tali berada di sisi depan-kanan WoodenFarmCart (terverifikasi bebas tabrakan & > 2.0 m dari SouthSpawn).
        public static readonly Vector3 RopePickupPosition = new Vector3(-1.85f, 0f, -9.85f);

        private static bool pendingP2A3PostReloadCapture;
        private static string pendingP2A3PostReloadWorldId;
        private static string pendingP2A3PostReloadPlayerId;
        private static string pendingP2A3PostReloadDisplayName;
        private static bool pendingP2A4B2PostReloadCapture;
        private static string pendingP2A4B2PostReloadWorldId;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticCaptureFlags()
        {
            pendingP2A3PostReloadCapture = false;
            pendingP2A3PostReloadWorldId = null;
            pendingP2A3PostReloadPlayerId = null;
            pendingP2A3PostReloadDisplayName = null;
            pendingP2A4B2PostReloadCapture = false;
            pendingP2A4B2PostReloadWorldId = null;
        }

        [SerializeField] private HuluLarenP1 targetController;
        [SerializeField] private double initialCycleTimeSeconds = 0.0;
        [SerializeField] private bool autoAdvance = true;
        [SerializeField] private bool spawnDefaultInspectionTargets = true;
        [SerializeField] private bool spawnReportBoards = true;

        private RiverCycleModel model;
        private HuluLarenP1 boundController;
        private bool isControllerSubscribed;
        private bool paused;
        private bool focusLost;
        private bool captureModeActive;
        private bool captureP2A2ModeActive;
        private bool captureP2A3ModeActive;
        private bool captureP2A4B2ModeActive;
        private string captureOutputDir;
        private bool quitAfterCapture;
        private string customSaveRootDir;
        private WorldStoreEnvironment configuredSaveEnv = WorldStoreEnvironment.Production;
        private bool hasExplicitSaveEnv;
        private string verifyPersistenceStep;
        private string verifySignalFile;
        private string verifyReleaseFile;

        // P2A.2 Contextual Interaction subsystems (pra-alokasi, zero-GC steady-state)
        private InteractableRegistry interactionRegistry;
        private InteractionLineOfSight interactionLos;
        private InteractionResolver interactionResolver;
        private Camera cachedMainCamera;
        private double interactionClock;
        private string lastDisplayedTargetId;
        private InspectablePropTarget focusedPropTarget;
        private ReportBoardTarget focusedBoardTarget;
        private RopePickupTarget focusedRopeTarget;
        private InspectablePropTarget woodenCartTarget;
        private InspectablePropTarget southRiverbankTarget;
        private GameObject spawnedRiverbankMarkerRoot;
        private readonly List<Material> spawnedPropMaterials = new List<Material>(6);
        private bool cartTargetBound;
        private int cartSearchAttempts;
        private Action<InspectablePropTarget> cachedInspectCallback;

        // P2A.3 Discovery & Shared Report Boards subsystems (cached steady-state -> 0 B per frame)
        private DiscoveryService discoveryService;
        private string activeWorldId = DefaultWorldId;
        private string activePlayerId = DefaultPlayerId;
        private string activeDisplayName = DefaultDisplayName;
        private ReportBoardTarget boardNorthTarget;
        private ReportBoardTarget boardSouthTarget;
        private GameObject boardNorthRoot;
        private GameObject boardSouthRoot;
        private Action<ReportBoardTarget> cachedBoardCallback;
        // P2A.4-B2 Persistent Rope Pickup & Rope Bridge subsystems
        private RopePickupTarget ropePickupTarget;
        private GameObject ropePickupRoot;
        private Action<RopePickupTarget> cachedRopePickupCallback;
        private RopeBridgeController ropeBridgeController;
        private GameObject ropeBridgeRoot;
        private Action<Vector3> cachedDustPulseCallback;
        private RouteStage cachedWorldStage = RouteStage.Unreported;
        private int cachedWorldRevision = -1;
        private bool cachedPlayerHasNorthProof;
        private bool cachedPlayerHasSouthProof;
        private bool cachedPlayerCarryingRope;
        private int lastObservedCrossingSequence;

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
        public bool SpawnReportBoards
        {
            get => spawnReportBoards;
            set => spawnReportBoards = value;
        }

        public DiscoveryService DiscoveryService
        {
            get
            {
                EnsureInteractionSubsystems();
                return discoveryService;
            }
        }

        public string ActiveWorldId => activeWorldId;
        public string ActivePlayerId => activePlayerId;
        public string ActiveDisplayName => activeDisplayName;
        public ReportBoardTarget BoardNorthTarget => boardNorthTarget;
        public ReportBoardTarget BoardSouthTarget => boardSouthTarget;
        public RopePickupTarget RopePickupTarget => ropePickupTarget;
        public RopeBridgeController RopeBridge => ropeBridgeController;
        public RouteStage CachedWorldStage => cachedWorldStage;
        public int CachedWorldRevision => cachedWorldRevision;
        public bool CachedPlayerHasNorthProof => cachedPlayerHasNorthProof;
        public bool CachedPlayerHasSouthProof => cachedPlayerHasSouthProof;
        public bool CachedPlayerCarryingRope => cachedPlayerCarryingRope;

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
            ParseCaptureCommandLine();
            EnsureInteractionSubsystems();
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
            EnsureReportBoards();
            EnsureRopeSystems();
            SyncDiscoveryCacheAndBoards(restoreSilentProofToTracker: true);
            BroadcastSnapshot();

            if (!string.IsNullOrEmpty(verifyPersistenceStep))
                StartCoroutine(VerifyPersistenceCliRoutine());
            else if (captureP2A4B2ModeActive)
                StartCoroutine(CaptureP2A4B2EvidenceRoutine());
            else if (captureP2A3ModeActive)
                StartCoroutine(CaptureP2A3EvidenceRoutine());
            else if (captureP2A2ModeActive)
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
                    EnsureReportBoards();
                    EnsureRopeSystems();
                    SyncDiscoveryCacheAndBoards(restoreSilentProofToTracker: true);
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
            interactionLos?.ClearRootValidationCache();
            UnbindController();
            if (ActiveInstance == this)
                ActiveInstance = null;
        }

        void OnDestroy()
        {
            ClearInteractionState();
            interactionLos?.ClearRootValidationCache();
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
            EnsureReportBoards();
            EnsureRopeSystems();
            SyncDiscoveryCacheAndBoards(restoreSilentProofToTracker: true);
            BroadcastSnapshot();
        }

        /// <summary>
        /// Mengonfigurasi sesi Discovery (mendukung injeksi IWorldStateStore dan utcClock terisolasi untuk pengujian).
        /// Membatalkan animasi konstruksi tali yang sedang berjalan dari world sebelumnya sebelum menyinkronkan world baru.
        /// </summary>
        public void ConfigureDiscoverySession(
            IWorldStateStore store,
            string worldId,
            string playerId,
            string displayName,
            Func<DateTime> utcClock = null)
        {
            EnsureInteractionSubsystems();
            ropeBridgeController?.CancelConstructionAndHide();
            ClearInteractionState();
            discoveryService = new DiscoveryService(store ?? InMemoryWorldSessionStore.Shared, utcClock);
            activeWorldId = string.IsNullOrWhiteSpace(worldId) ? DefaultWorldId : DiscoveryService.SanitizeIdentifier(worldId);
            if (string.IsNullOrEmpty(activeWorldId)) activeWorldId = DefaultWorldId;
            activePlayerId = string.IsNullOrWhiteSpace(playerId) ? DefaultPlayerId : DiscoveryService.SanitizeIdentifier(playerId);
            if (string.IsNullOrEmpty(activePlayerId)) activePlayerId = DefaultPlayerId;
            activeDisplayName = DiscoveryService.SanitizeDisplayName(displayName);

            EnsureReportBoards();
            EnsureRopeSystems();
            SyncDiscoveryCacheAndBoards(restoreSilentProofToTracker: true);
        }

        /// <summary>
        /// Mereset world aktif secara aman untuk pengujian QA/otomatis:
        /// membatalkan animasi tali yang mungkin masih berjalan, membersihkan store, dan menyinkronkan visual/collider.
        /// </summary>
        public void ResetActiveWorldForTest()
        {
            EnsureInteractionSubsystems();
            ropeBridgeController?.CancelConstructionAndHide();
            ClearInteractionState();
            discoveryService.ResetWorld(activeWorldId);
            SyncDiscoveryCacheAndBoards(restoreSilentProofToTracker: true);
        }

        /// <summary>
        /// Fasilitas QA lokal untuk mensimulasikan pergantian profil dua pemain dalam world bersama yang sama.
        /// Tidak menambah menu produksi, tidak menggandakan event, dan memulihkan bukti profil baru secara senyap.
        /// </summary>
        public void SwitchProfile(string playerId, string displayName)
        {
            EnsureInteractionSubsystems();

            // 1. Pastikan progres bukti profil lama sudah tersimpan idempoten pada session store.
            if (boundController != null && boundController.Crossing != null)
            {
                if (boundController.Crossing.VerifiedNorth)
                    discoveryService.RecordPersonalProof(activeWorldId, activePlayerId, ProofDirection.North, activeDisplayName);
                if (boundController.Crossing.VerifiedSouth)
                    discoveryService.RecordPersonalProof(activeWorldId, activePlayerId, ProofDirection.South, activeDisplayName);
            }

            // 2. Bersihkan interaction resolver, input tertunda, HUD, notifikasi, dan event sementara.
            ClearInteractionState();
            interactionResolver?.ResetCooldown();
            if (boundController != null)
            {
                boundController.Notifications?.ClearAll();
                boundController.DiscoveryFx?.Clear();
                boundController.ResetInputForSession();

                // 3 & 4. Pindahkan karakter ke SouthSpawn, reset velocity, animasi idle, crossing trace, dan safe position.
                Vector3 southSpawn = boundController.Settings != null
                    ? boundController.Settings.SouthSpawn
                    : new Vector3(0f, 0.08f, -9f);
                boundController.TeleportPlayerForSession(southSpawn, isNorth: false);
            }

            // 5. Terapkan identitas profil baru dan muat bukti pribadi dari session store.
            string safePlayerId = DiscoveryService.SanitizeIdentifier(playerId);
            if (!string.IsNullOrEmpty(safePlayerId))
                activePlayerId = safePlayerId;
            activeDisplayName = DiscoveryService.SanitizeDisplayName(displayName);

            // 6 & 7 & 8. RestorePersonalProof secara senyap & sinkronkan visual kedua papan tanpa event/kredit baru.
            SyncDiscoveryCacheAndBoards(restoreSilentProofToTracker: true);
            if (boundController != null && boundController.Crossing != null)
                lastObservedCrossingSequence = boundController.Crossing.CrossingSequence;
        }

        public void SyncDiscoveryCacheAndBoards(
            bool restoreSilentProofToTracker = false,
            bool playRopeConstructionAnimation = false,
            string ropeCompletionToast = null,
            bool ropeCompletionPendingSync = false)
        {
            EnsureInteractionSubsystems();

            // Rekonsiliasi otomatis idempoten saat memuat store persisten (hanya saat sync/load, bukan per frame!)
            if (discoveryService.Store is IPersistentWorldStateStore)
                discoveryService.ReconcilePlayerWithWorld(activeWorldId, activePlayerId, out _);

            WorldState world = discoveryService.GetWorldSnapshot(activeWorldId);
            PlayerState player = discoveryService.GetPlayerSnapshot(activeWorldId, activePlayerId);

            cachedWorldStage = world.RouteStage;
            cachedWorldRevision = world.Revision;
            cachedPlayerHasNorthProof = player.HasNorthProof;
            cachedPlayerHasSouthProof = player.HasSouthProof;
            cachedPlayerCarryingRope = player.CarryingRope;

            if (restoreSilentProofToTracker && boundController != null && boundController.Crossing != null)
            {
                boundController.Crossing.RestorePersonalProof(cachedPlayerHasNorthProof, cachedPlayerHasSouthProof);
                lastObservedCrossingSequence = boundController.Crossing.CrossingSequence;
            }

            boardNorthTarget?.RefreshCachedState(cachedWorldStage, cachedWorldRevision, cachedPlayerHasNorthProof, cachedPlayerHasSouthProof, cachedPlayerCarryingRope);
            boardSouthTarget?.RefreshCachedState(cachedWorldStage, cachedWorldRevision, cachedPlayerHasNorthProof, cachedPlayerHasSouthProof, cachedPlayerCarryingRope);
            if (ropePickupTarget != null)
            {
                ropePickupTarget.RefreshAvailability(cachedWorldStage, cachedPlayerCarryingRope);
                if (ropePickupTarget.IsAvailable)
                    interactionRegistry.Register(ropePickupTarget);
                else
                    interactionRegistry.Unregister(ropePickupTarget);
            }
            SyncRopeRouteFromWorldState(world, playRopeConstructionAnimation, ropeCompletionToast, ropeCompletionPendingSync);
        }

        /// <summary>
        /// Sinkronisasi idempoten jembatan tali dari WorldState.
        /// Maksimal satu instance jembatan per world aktif; reload/restart/SwitchProfile selalu tanpa replay animasi.
        /// </summary>
        public void SyncRopeRouteFromWorldState(
            WorldState world,
            bool playConstructionAnimation = false,
            string completionToastMessage = null,
            bool completionIsPendingSync = false)
        {
            EnsureRopeSystems();
            if (ropeBridgeController == null)
                return;

            RouteStage stage = world != null ? world.RouteStage : RouteStage.Unreported;
            string worldId = world != null && !string.IsNullOrEmpty(world.WorldId) ? world.WorldId : activeWorldId;

            Action onCompleted = null;
            if (playConstructionAnimation && !string.IsNullOrEmpty(completionToastMessage))
            {
                string capturedMsg = completionToastMessage;
                bool capturedPending = completionIsPendingSync;
                onCompleted = () =>
                {
                    EmitBoardFeedback(
                        capturedMsg,
                        isSuccess: true,
                        accent: capturedPending ? FeedbackAccent.Warning : FeedbackAccent.Success,
                        fxPoint: new Vector3(RopeBridgeController.CenterX, 0.35f, RopeBridgeController.SouthZ));
                };
            }

            ropeBridgeController.SyncFromWorldState(
                stage,
                worldId,
                playConstructionAnimation,
                cachedDustPulseCallback,
                onCompleted);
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
            SetFocusedBoard(null);
            SetFocusedRope(null);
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

            if (cachedBoardCallback == null)
                cachedBoardCallback = HandleBoardInteracted;

            if (cachedRopePickupCallback == null)
                cachedRopePickupCallback = HandleRopePickupInteracted;

            if (cachedDustPulseCallback == null)
                cachedDustPulseCallback = EmitConstructionDustPulse;

            if (discoveryService == null)
                discoveryService = new DiscoveryService(CreateDefaultRuntimeStore());
        }

        private IWorldStateStore CreateDefaultRuntimeStore()
        {
            // 1. Jika jalur penyimpanan CLI diberikan (-raveldisSaveDir), selalu gunakan LocalJsonWorldStore terisolasi
            if (!string.IsNullOrWhiteSpace(customSaveRootDir))
            {
                WorldStoreEnvironment env = hasExplicitSaveEnv ? configuredSaveEnv : WorldStoreEnvironment.QA;
                return new LocalJsonWorldStore(customSaveRootDir, env);
            }

            // 2. Di dalam Unity automated test runner (-runTests) tanpa override eksplisit:
            //    pertahankan session fallback in-memory agar test lama tidak menulis ke direktori produksi.
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "-runTests", StringComparison.OrdinalIgnoreCase))
                    return InMemoryWorldSessionStore.Shared;
            }

            // 3. Unity Editor interaktif -> direktori QA terisolasi; Standalone Player -> Production (kecuali di-override CLI).
            WorldStoreEnvironment runtimeEnv = hasExplicitSaveEnv
                ? configuredSaveEnv
                : (Application.isEditor ? WorldStoreEnvironment.QA : WorldStoreEnvironment.Production);
            return new LocalJsonWorldStore(null, runtimeEnv);
        }

        private void EnsureReportBoards()
        {
            if (!spawnReportBoards)
                return;

            EnsureInteractionSubsystems();

            if (boardSouthTarget == null)
            {
                boardSouthRoot = new GameObject("Board_South");
                boardSouthRoot.transform.SetParent(transform, false);
                boardSouthRoot.transform.position = BoardSouthPosition;
                boardSouthRoot.transform.rotation = Quaternion.Euler(0f, 205f, 0f);
                boardSouthTarget = boardSouthRoot.AddComponent<ReportBoardTarget>();
                boardSouthTarget.Initialize(northBoard: false, interactedCallback: cachedBoardCallback);
                interactionRegistry.Register(boardSouthTarget);
            }

            if (boardNorthTarget == null)
            {
                boardNorthRoot = new GameObject("Board_North");
                boardNorthRoot.transform.SetParent(transform, false);
                boardNorthRoot.transform.position = BoardNorthPosition;
                boardNorthRoot.transform.rotation = Quaternion.Euler(0f, 165f, 0f);
                boardNorthTarget = boardNorthRoot.AddComponent<ReportBoardTarget>();
                boardNorthTarget.Initialize(northBoard: true, interactedCallback: cachedBoardCallback);
                interactionRegistry.Register(boardNorthTarget);
            }
        }

        private void EnsureRopeSystems()
        {
            if (!spawnReportBoards)
                return;

            EnsureInteractionSubsystems();

            if (ropePickupTarget == null)
            {
                ropePickupRoot = new GameObject("RopeBundle_Pickup");
                ropePickupRoot.transform.SetParent(transform, false);
                ropePickupRoot.transform.position = RopePickupPosition;
                ropePickupRoot.transform.rotation = Quaternion.Euler(0f, 22f, 0f);
                ropePickupTarget = ropePickupRoot.AddComponent<RopePickupTarget>();
                ropePickupTarget.Initialize(cachedRopePickupCallback);
                // Registrasi ke interactionRegistry dilakukan dinamis hanya saat tersedia (TwoWayVerified && !CarryingRope)
            }

            if (ropeBridgeController == null)
            {
                ropeBridgeRoot = new GameObject("RopeBridge_HuluLaren");
                ropeBridgeRoot.transform.SetParent(transform, false);
                ropeBridgeController = ropeBridgeRoot.AddComponent<RopeBridgeController>();
                ropeBridgeController.Initialize();
            }
        }

        private void HandleRopePickupInteracted(RopePickupTarget pickup)
        {
            if (pickup == null)
                return;

            EnsureInteractionSubsystems();
            BoardSubmissionResult res = discoveryService.PickupRope(
                activeWorldId,
                activePlayerId,
                activeDisplayName);

            SyncDiscoveryCacheAndBoards(restoreSilentProofToTracker: false);
            EmitBoardFeedback(
                res.Message,
                isSuccess: res.Succeeded,
                accent: res.Succeeded ? FeedbackAccent.Discovery : FeedbackAccent.Warning,
                fxPoint: pickup.InteractionPoint);
        }

        private void EmitConstructionDustPulse(Vector3 worldPos)
        {
            if (boundController == null || boundController.FeedbackPool == null)
                return;

            Quaternion flat = Quaternion.Euler(90f, 0f, 0f);
            Color dustCol = new Color(0.80f, 0.75f, 0.62f, 0.56f);
            boundController.FeedbackPool.Spawn(
                FeedbackKind.GroundDust,
                new Vector3(worldPos.x, worldPos.y + 0.05f, worldPos.z),
                Vector3.up * 0.14f,
                flat,
                0.55f,
                0.42f,
                1.45f,
                dustCol);
        }

        private void SetFocusedRope(RopePickupTarget nextRope)
        {
            if (ReferenceEquals(focusedRopeTarget, nextRope))
                return;

            if (focusedRopeTarget != null)
                focusedRopeTarget.SetFocused(false);

            focusedRopeTarget = nextRope;

            if (focusedRopeTarget != null)
                focusedRopeTarget.SetFocused(true);
        }

        private void HandleBoardInteracted(ReportBoardTarget board)
        {
            if (board == null)
                return;

            EnsureInteractionSubsystems();

            if (board.IsNorthBoard)
            {
                if (cachedWorldStage == RouteStage.Unreported && cachedPlayerHasNorthProof)
                {
                    BoardSubmissionResult res = discoveryService.SubmitNorthReport(
                        activeWorldId,
                        activePlayerId,
                        activeDisplayName,
                        expectedRevision: cachedWorldRevision);

                    SyncDiscoveryCacheAndBoards(restoreSilentProofToTracker: false);
                    EmitBoardFeedback(
                        res.Message,
                        isSuccess: res.Succeeded,
                        accent: res.Succeeded
                            ? (res.PlayerSyncPending ? FeedbackAccent.Warning : FeedbackAccent.Discovery)
                            : FeedbackAccent.Neutral,
                        fxPoint: board.InteractionPoint);
                    return;
                }

                WorldState northSnap = discoveryService.GetWorldSnapshot(activeWorldId);
                string northMsg = DiscoveryService.FormatBoardInspectionMessage(isNorthBoard: true, northSnap);
                SyncDiscoveryCacheAndBoards(restoreSilentProofToTracker: false);
                EmitBoardFeedback(northMsg, isSuccess: false, accent: FeedbackAccent.Neutral, fxPoint: board.InteractionPoint);
                return;
            }

            if (cachedWorldStage == RouteStage.NorthReported && cachedPlayerHasSouthProof)
            {
                BoardSubmissionResult res = discoveryService.SubmitSouthVerification(
                    activeWorldId,
                    activePlayerId,
                    activeDisplayName,
                    expectedRevision: cachedWorldRevision);

                SyncDiscoveryCacheAndBoards(restoreSilentProofToTracker: false);
                EmitBoardFeedback(
                    res.Message,
                    isSuccess: res.Succeeded,
                    accent: res.Succeeded
                        ? (res.PlayerSyncPending ? FeedbackAccent.Warning : FeedbackAccent.Success)
                        : FeedbackAccent.Neutral,
                    fxPoint: board.InteractionPoint);
                return;
            }

            if (cachedWorldStage == RouteStage.TwoWayVerified && cachedPlayerCarryingRope)
            {
                BoardSubmissionResult res = discoveryService.InstallRope(
                    activeWorldId,
                    activePlayerId,
                    activeDisplayName,
                    expectedRevision: cachedWorldRevision);

                if (res.Succeeded)
                {
                    SyncDiscoveryCacheAndBoards(
                        restoreSilentProofToTracker: false,
                        playRopeConstructionAnimation: true,
                        ropeCompletionToast: res.Message,
                        ropeCompletionPendingSync: res.PlayerSyncPending);
                }
                else
                {
                    // Jangan pernah mengaktifkan konstruksi secara optimistik saat gagal;
                    // jika profil lain sudah memasang, sinkronkan world terbaru & rekonsiliasi profil segera.
                    SyncDiscoveryCacheAndBoards(restoreSilentProofToTracker: false, playRopeConstructionAnimation: false);
                    EmitBoardFeedback(
                        res.Message,
                        isSuccess: false,
                        accent: FeedbackAccent.Neutral,
                        fxPoint: board.InteractionPoint);
                }
                return;
            }

            WorldState southSnap = discoveryService.GetWorldSnapshot(activeWorldId);
            string southMsg = DiscoveryService.FormatBoardInspectionMessage(isNorthBoard: false, southSnap);
            SyncDiscoveryCacheAndBoards(restoreSilentProofToTracker: false);
            EmitBoardFeedback(southMsg, isSuccess: false, accent: FeedbackAccent.Neutral, fxPoint: board.InteractionPoint);
        }

        private void EmitBoardFeedback(string message, bool isSuccess, FeedbackAccent accent, Vector3 fxPoint)
        {
            if (boundController == null)
                return;

            if (boundController.Notifications != null && !string.IsNullOrEmpty(message))
            {
                boundController.Notifications.Enqueue(
                    message,
                    isSuccess ? NotificationCategory.Discovery : NotificationCategory.Environment,
                    accent,
                    isSuccess ? 3.8f : 3.4f);
            }

            if (isSuccess)
                boundController.DiscoveryFx?.OnDiscovery(fxPoint);
        }

        private void SetFocusedBoard(ReportBoardTarget nextBoard)
        {
            if (ReferenceEquals(focusedBoardTarget, nextBoard))
                return;

            if (focusedBoardTarget != null)
                focusedBoardTarget.SetFocused(false);

            focusedBoardTarget = nextBoard;

            if (focusedBoardTarget != null)
                focusedBoardTarget.SetFocused(true);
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
            if (boardNorthTarget != null)
            {
                interactionRegistry?.Unregister(boardNorthTarget);
                boardNorthTarget = null;
            }
            if (boardSouthTarget != null)
            {
                interactionRegistry?.Unregister(boardSouthTarget);
                boardSouthTarget = null;
            }
            if (ropePickupTarget != null)
            {
                interactionRegistry?.Unregister(ropePickupTarget);
                ropePickupTarget = null;
            }
            if (ropeBridgeController != null)
            {
                ropeBridgeController.CancelConstructionAndHide();
                ropeBridgeController = null;
            }
            if (ropePickupRoot != null)
            {
                Destroy(ropePickupRoot);
                ropePickupRoot = null;
            }
            if (ropeBridgeRoot != null)
            {
                Destroy(ropeBridgeRoot);
                ropeBridgeRoot = null;
            }
            if (boardNorthRoot != null)
            {
                Destroy(boardNorthRoot);
                boardNorthRoot = null;
            }
            if (boardSouthRoot != null)
            {
                Destroy(boardSouthRoot);
                boardSouthRoot = null;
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

            // P2A.3: catat personal proof hanya pada transisi CrossingSequence baru yang sah (0 B pada frame steady-state)
            CrossingTracker tracker = boundController.Crossing;
            if (tracker != null &&
                tracker.JustCrossed &&
                tracker.CrossedWithProof &&
                tracker.CrossingSequence != lastObservedCrossingSequence)
            {
                lastObservedCrossingSequence = tracker.CrossingSequence;
                ProofDirection dir = tracker.CrossedToNorth ? ProofDirection.North : ProofDirection.South;
                PersonalProofResult proofRes = discoveryService.RecordPersonalProof(
                    activeWorldId,
                    activePlayerId,
                    dir,
                    activeDisplayName);
                if (proofRes.NewlyRecorded ||
                    cachedPlayerHasNorthProof != proofRes.HasNorthProof ||
                    cachedPlayerHasSouthProof != proofRes.HasSouthProof)
                {
                    cachedPlayerHasNorthProof = proofRes.HasNorthProof;
                    cachedPlayerHasSouthProof = proofRes.HasSouthProof;
                    boardNorthTarget?.RefreshCachedState(cachedWorldStage, cachedWorldRevision, cachedPlayerHasNorthProof, cachedPlayerHasSouthProof, cachedPlayerCarryingRope);
                    boardSouthTarget?.RefreshCachedState(cachedWorldStage, cachedWorldRevision, cachedPlayerHasNorthProof, cachedPlayerHasSouthProof, cachedPlayerCarryingRope);
                }
            }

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
                var boardTarget = resolution.Target as ReportBoardTarget;
                var ropeTarget = resolution.Target as RopePickupTarget;
                SetFocusedProp(propTarget);
                SetFocusedBoard(boardTarget);
                SetFocusedRope(ropeTarget);
                propTarget?.TickHighlightVisual(interactionClock);
                boardTarget?.TickHighlightVisual(interactionClock);
                ropeTarget?.TickHighlightVisual(interactionClock);
                string verb = boardTarget != null ? boardTarget.CachedVerbLabel
                    : ropeTarget != null ? ropeTarget.CachedVerbLabel
                    : resolution.VerbLabel;
                string label = boardTarget != null ? boardTarget.CachedTargetLabel
                    : ropeTarget != null ? ropeTarget.CachedTargetLabel
                    : resolution.TargetLabel;
                boundController.SetContextualPrompt(true, verb, label);
            }
            else
            {
                lastDisplayedTargetId = null;
                SetFocusedProp(null);
                SetFocusedBoard(null);
                SetFocusedRope(null);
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
                else if (string.Equals(args[i], "-raveldisCaptureP2A3Screenshots", StringComparison.OrdinalIgnoreCase))
                    captureP2A3ModeActive = true;
                else if (string.Equals(args[i], "-raveldisCaptureP2A4B2Screenshots", StringComparison.OrdinalIgnoreCase))
                    captureP2A4B2ModeActive = true;
                else if (string.Equals(args[i], "-raveldisReportDir", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                    captureOutputDir = args[++i];
                else if (string.Equals(args[i], "-raveldisQuitOnDone", StringComparison.OrdinalIgnoreCase))
                    quitAfterCapture = true;
                else if (string.Equals(args[i], "-raveldisSaveDir", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                    customSaveRootDir = args[++i];
                else if (string.Equals(args[i], "-raveldisSaveEnv", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    string rawEnv = args[++i];
                    hasExplicitSaveEnv = true;
                    if (string.Equals(rawEnv, "qa", StringComparison.OrdinalIgnoreCase))
                        configuredSaveEnv = WorldStoreEnvironment.QA;
                    else if (string.Equals(rawEnv, "test", StringComparison.OrdinalIgnoreCase))
                        configuredSaveEnv = WorldStoreEnvironment.AutomatedTest;
                    else
                        configuredSaveEnv = WorldStoreEnvironment.Production;
                }
                else if (string.Equals(args[i], "-raveldisWorldId", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    string sanitized = DiscoveryService.SanitizeIdentifier(args[++i]);
                    if (!string.IsNullOrEmpty(sanitized)) activeWorldId = sanitized;
                }
                else if (string.Equals(args[i], "-raveldisPlayerId", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    string sanitized = DiscoveryService.SanitizeIdentifier(args[++i]);
                    if (!string.IsNullOrEmpty(sanitized)) activePlayerId = sanitized;
                }
                else if (string.Equals(args[i], "-raveldisDisplayName", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    activeDisplayName = DiscoveryService.SanitizeDisplayName(args[++i]);
                }
                else if (string.Equals(args[i], "-raveldisVerifyPersistenceStep", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                    verifyPersistenceStep = args[++i];
                else if (string.Equals(args[i], "-raveldisSignalFile", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                    verifySignalFile = args[++i];
                else if (string.Equals(args[i], "-raveldisReleaseFile", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                    verifyReleaseFile = args[++i];
            }
            if ((captureModeActive || captureP2A2ModeActive || captureP2A3ModeActive || captureP2A4B2ModeActive) && string.IsNullOrWhiteSpace(captureOutputDir))
            {
                string folder = captureP2A4B2ModeActive ? "P2A4B2Evidence" : (captureP2A3ModeActive ? "P2A3Evidence" : (captureP2A2ModeActive ? "P2A2Evidence" : "P2A1Evidence"));
                captureOutputDir = Path.Combine(Application.persistentDataPath, folder);
            }
        }

        private IEnumerator VerifyPersistenceCliRoutine()
        {
            Application.runInBackground = true;
            Time.captureFramerate = 60;
            autoAdvance = false;
            SetCycleTime(2.0);
            yield return new WaitForSeconds(0.25f);
            TryBindController();
            EnsureReportBoards();

            var localStore = discoveryService?.Store as LocalJsonWorldStore;
            if (localStore == null)
            {
                Debug.LogError("[RAVELDIS_P2A4_EXE] ERROR: LocalJsonWorldStore not active.");
                Application.Quit(2);
                yield break;
            }

            if (string.Equals(verifyPersistenceStep, "lock_hold", StringComparison.OrdinalIgnoreCase))
            {
                using (localStore.AcquireWorldLockForTest(activeWorldId))
                {
                    if (!string.IsNullOrEmpty(verifySignalFile))
                        File.WriteAllText(verifySignalFile, "LOCKED:" + activeWorldId);
                    Debug.Log($"[RAVELDIS_P2A4_EXE] LOCK_HOLD_ACQUIRED world={activeWorldId} lockFile={localStore.GetWorldLockFilePath(activeWorldId)}");

                    float waited = 0f;
                    while (waited < 8.0f)
                    {
                        if (!string.IsNullOrEmpty(verifyReleaseFile) && File.Exists(verifyReleaseFile))
                            break;
                        yield return new WaitForSeconds(0.05f);
                        waited += 0.05f;
                    }
                }
                Debug.Log($"[RAVELDIS_P2A4_EXE] LOCK_HOLD_RELEASED world={activeWorldId} lockStillExists={File.Exists(localStore.GetWorldLockFilePath(activeWorldId))}");
                Application.Quit(0);
                yield break;
            }

            if (string.Equals(verifyPersistenceStep, "lock_probe", StringComparison.OrdinalIgnoreCase))
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                StoreLoadResult<WorldState> loadRes = localStore.LoadWorldWithStatus(activeWorldId);
                WorldState cand = WorldState.CreateDefault(activeWorldId);
                cand.Revision = 1;
                StoreSaveResult<WorldState> saveWorldRes = localStore.TrySaveWorldWithStatus(cand, 0);
                PlayerState p = PlayerState.CreateDefault(activeWorldId, activePlayerId, activeDisplayName);
                p.HasNorthProof = true;
                StoreSaveResult<PlayerState> savePlayerRes = localStore.TrySavePlayerWithStatus(p);
                StoreOperationStatus resetRes = localStore.ResetWorldWithStatus(activeWorldId);
                sw.Stop();

                bool allBusy = loadRes.Status == StoreOperationStatus.StoreBusy
                    && saveWorldRes.Status == StoreOperationStatus.StoreBusy
                    && savePlayerRes.Status == StoreOperationStatus.StoreBusy
                    && resetRes == StoreOperationStatus.StoreBusy;

                Debug.Log($"[RAVELDIS_P2A4_EXE] LOCK_PROBE allBusy={allBusy} load={loadRes.Status} saveWorld={saveWorldRes.Status} savePlayer={savePlayerRes.Status} reset={resetRes} elapsedMs={sw.Elapsed.TotalMilliseconds:F2}");
                Application.Quit(allBusy ? 0 : 1);
                yield break;
            }

            if (string.Equals(verifyPersistenceStep, "step1_north", StringComparison.OrdinalIgnoreCase))
            {
                localStore.ResetWorldWithStatus(activeWorldId);
                SyncDiscoveryCacheAndBoards(restoreSilentProofToTracker: true);
                PersonalProofResult pr = discoveryService.RecordPersonalProof(activeWorldId, "player_a", ProofDirection.North, "Kendi");
                BoardSubmissionResult sub = discoveryService.SubmitNorthReport(activeWorldId, "player_a", "Kendi", expectedRevision: 0);
                SyncDiscoveryCacheAndBoards(restoreSilentProofToTracker: true);
                bool ok = pr.HasNorthProof && sub.Succeeded && sub.RouteStage == RouteStage.NorthReported && sub.Revision == 1 && !sub.PlayerSyncPending;
                Debug.Log($"[RAVELDIS_P2A4_EXE] STEP1_NORTH ok={ok} stage={sub.RouteStage} rev={sub.Revision} firstFinder={sub.WorldSnapshot?.FirstFinder?.PrimaryDisplayName} saveDir={localStore.EnvironmentRootDirectory}");
                Application.Quit(ok ? 0 : 1);
                yield break;
            }

            if (string.Equals(verifyPersistenceStep, "step2_verify", StringComparison.OrdinalIgnoreCase))
            {
                SyncDiscoveryCacheAndBoards(restoreSilentProofToTracker: true);
                WorldState before = discoveryService.GetWorldSnapshot(activeWorldId);
                bool loadedOk = before.RouteStage == RouteStage.NorthReported && before.Revision == 1 && before.FirstFinder?.PrimaryDisplayName == "Kendi";
                PersonalProofResult pr = discoveryService.RecordPersonalProof(activeWorldId, "player_b", ProofDirection.South, "Ranting");
                BoardSubmissionResult sub = discoveryService.SubmitSouthVerification(activeWorldId, "player_b", "Ranting", expectedRevision: 1);
                SyncDiscoveryCacheAndBoards(restoreSilentProofToTracker: true);
                bool ok = loadedOk && pr.HasSouthProof && sub.Succeeded && sub.RouteStage == RouteStage.TwoWayVerified && sub.Revision == 2 && !sub.PlayerSyncPending;
                Debug.Log($"[RAVELDIS_P2A4_EXE] STEP2_VERIFY ok={ok} loadedBefore={before.RouteStage}/r{before.Revision} after={sub.RouteStage}/r{sub.Revision} firstFinder={sub.WorldSnapshot?.FirstFinder?.PrimaryDisplayName} verifier={sub.WorldSnapshot?.VerifiedReturn?.PrimaryDisplayName}");
                Application.Quit(ok ? 0 : 1);
                yield break;
            }

            if (string.Equals(verifyPersistenceStep, "step3_reload", StringComparison.OrdinalIgnoreCase))
            {
                SyncDiscoveryCacheAndBoards(restoreSilentProofToTracker: true);
                WorldState w = discoveryService.GetWorldSnapshot(activeWorldId);
                PlayerState pA = discoveryService.GetPlayerSnapshot(activeWorldId, "player_a");
                PlayerState pB = discoveryService.GetPlayerSnapshot(activeWorldId, "player_b");
                bool ok = w.RouteStage == RouteStage.TwoWayVerified
                    && w.Revision == 2
                    && w.FirstFinder?.PrimaryDisplayName == "Kendi"
                    && w.VerifiedReturn?.PrimaryDisplayName == "Ranting"
                    && pA.HasNorthProof && !pA.HasSouthProof
                    && !pB.HasNorthProof && pB.HasSouthProof
                    && boardNorthTarget != null && boardNorthTarget.VisibleParchmentCount == 2
                    && boardSouthTarget != null && boardSouthTarget.VisibleParchmentCount == 2;
                Debug.Log($"[RAVELDIS_P2A4_EXE] STEP3_RELOAD ok={ok} stage={w.RouteStage} rev={w.Revision} firstFinder={w.FirstFinder?.PrimaryDisplayName} verifier={w.VerifiedReturn?.PrimaryDisplayName} northP={boardNorthTarget?.VisibleParchmentCount} southP={boardSouthTarget?.VisibleParchmentCount}");
                Application.Quit(ok ? 0 : 1);
                yield break;
            }

            if (string.Equals(verifyPersistenceStep, "b2_setup_and_install", StringComparison.OrdinalIgnoreCase))
            {
                localStore.ResetWorldWithStatus(activeWorldId);
                SyncDiscoveryCacheAndBoards(restoreSilentProofToTracker: true);

                // 1-2. Kendi lapor utara, Ranting verifikasi selatan -> TwoWayVerified (rev 2)
                discoveryService.RecordPersonalProof(activeWorldId, "player_a", ProofDirection.North, "Kendi");
                BoardSubmissionResult rNorth = discoveryService.SubmitNorthReport(activeWorldId, "player_a", "Kendi", expectedRevision: 0);
                discoveryService.RecordPersonalProof(activeWorldId, "player_b", ProofDirection.South, "Ranting");
                BoardSubmissionResult rSouth = discoveryService.SubmitSouthVerification(activeWorldId, "player_b", "Ranting", expectedRevision: 1);

                // 3-4. Kedua profil mengambil gulungan tali sebelum pemasangan (rev tetap 2)
                BoardSubmissionResult pickA = discoveryService.PickupRope(activeWorldId, "player_a", "Kendi");
                BoardSubmissionResult pickB = discoveryService.PickupRope(activeWorldId, "player_b", "Ranting");
                int revAfterPickups = discoveryService.GetWorldSnapshot(activeWorldId).Revision;

                // 5-6. Kendi memasang jalur tali -> rev 3, history 3
                BoardSubmissionResult installA = discoveryService.InstallRope(activeWorldId, "player_a", "Kendi", expectedRevision: 2);

                // 7-8. Ranting tidak dapat menggandakan pemasangan & CarryingRope kedua profil direkonsiliasi
                BoardSubmissionResult dupB = discoveryService.InstallRope(activeWorldId, "player_b", "Ranting", expectedRevision: 2);
                PlayerState pA = discoveryService.ReconcilePlayerWithWorld(activeWorldId, "player_a");
                PlayerState pB = discoveryService.ReconcilePlayerWithWorld(activeWorldId, "player_b");
                WorldState w = discoveryService.GetWorldSnapshot(activeWorldId);

                SyncDiscoveryCacheAndBoards(restoreSilentProofToTracker: true);

                bool ok = rNorth.Succeeded
                    && rSouth.Succeeded
                    && pickA.Succeeded && pickB.Succeeded && revAfterPickups == 2
                    && installA.Succeeded && !installA.PlayerSyncPending
                    && !dupB.Succeeded && dupB.Outcome == DiscoveryOutcome.RejectedStaleRevision
                    && w.RouteStage == RouteStage.RopeInstalled && w.Revision == 3 && w.History.Count == 3
                    && w.FirstFinder?.PrimaryDisplayName == "Kendi"
                    && w.VerifiedReturn?.PrimaryDisplayName == "Ranting"
                    && w.RopeInstalled?.PrimaryDisplayName == "Kendi"
                    && !pA.CarryingRope && !pB.CarryingRope
                    && ropeBridgeController != null && ropeBridgeController.IsInstalled && ropeBridgeController.IsColliderActive;

                Debug.Log($"[RAVELDIS_P2A4B2_EXE] B2_SETUP_INSTALL ok={ok} stage={w.RouteStage} rev={w.Revision} hist={w.History.Count} pACarry={pA.CarryingRope} pBCarry={pB.CarryingRope} dupOutcome={dupB.Outcome} bridgeActive={ropeBridgeController?.IsColliderActive}");
                Application.Quit(ok ? 0 : 1);
                yield break;
            }

            if (string.Equals(verifyPersistenceStep, "b2_restart_p3", StringComparison.OrdinalIgnoreCase))
            {
                // 9-12. Setelah restart aplikasi nyata: profil baru (Sari) melihat jalur terpasang langsung tanpa replay animasi,
                // dapat melintas saat High tide tanpa jatuh, dan tetap bisa meraih bukti sah via batu!
                SyncDiscoveryCacheAndBoards(restoreSilentProofToTracker: true);
                WorldState w = discoveryService.GetWorldSnapshot(activeWorldId);
                bool immediateBridge = ropeBridgeController != null
                    && ropeBridgeController.IsInstalled
                    && !ropeBridgeController.IsConstructing
                    && ropeBridgeController.IsColliderActive;
                bool pickupHidden = ropePickupTarget != null && !ropePickupTarget.IsAvailable;

                // Uji melintas di atas RopeRoute saat High tide (t = 9.5 s; deck top = 0.14m + skinWidth 0.08m = 0.22m -> spawn 0.23m)
                SetCycleTime(9.5);
                int fallsBefore = boundController.RiverFalls;
                TeleportPlayer(new Vector3(RopeBridgeController.CenterX, 0.23f, 0f), 0f, 18f, 4.4f);
                yield return WaitUntilGroundedOrTimeout(1.0f, RopeBridgeController.RopeRouteColliderName);
                yield return WaitFixedFrames(4);
                string ropeSurfaceObserved = boundController.LastSupportSurface;
                bool safeOnRopeAtHigh = boundController.RiverFalls == fallsBefore
                    && string.Equals(ropeSurfaceObserved, RopeBridgeController.RopeRouteColliderName, StringComparison.Ordinal);

                // Uji Sari memperoleh bukti sah lewat Stone + Island saat Low tide
                SetCycleTime(2.0);
                boundController.TeleportPlayerForSession(new Vector3(0f, 0.09f, -6.5f), isNorth: false);
                yield return WaitUntilGroundedOrTimeout(0.6f);
                boundController.Crossing.EvaluateSurfaceSample(true, 0f, new Vector3(0f, 0.08f, -3.0f), "Stone", 1f, new Vector3(0f, 0.08f, -3.0f));
                boundController.Crossing.EvaluateSurfaceSample(true, 0f, new Vector3(0f, 0.08f, 0.0f), "Island", 1f, new Vector3(0f, 0.08f, 0.0f));
                boundController.Crossing.EvaluateSurfaceSample(true, 0f, new Vector3(0f, 0.08f, 3.0f), "Stone", 1f, new Vector3(0f, 0.08f, 3.0f));
                TeleportPlayerWithoutReset(new Vector3(0f, 0.09f, 6.2f), 0f, 18f, 4.4f);
                yield return WaitUntilGroundedOrTimeout(0.6f);
                yield return WaitFixedFrames(3);
                PlayerState pC = discoveryService.GetPlayerSnapshot(activeWorldId, activePlayerId);

                bool ok = w.RouteStage == RouteStage.RopeInstalled
                    && w.Revision == 3
                    && w.History.Count == 3
                    && immediateBridge
                    && pickupHidden
                    && safeOnRopeAtHigh
                    && boundController.Crossing.VerifiedNorth
                    && pC.HasNorthProof
                    && !pC.CarryingRope;

                Debug.Log($"[RAVELDIS_P2A4B2_EXE] B2_RESTART_P3 ok={ok} stage={w.RouteStage} rev={w.Revision} immediateBridge={immediateBridge} pickupHidden={pickupHidden} safeHigh={safeOnRopeAtHigh} ropeSurface={ropeSurfaceObserved} pCNorthProof={pC.HasNorthProof}");
                Application.Quit(ok ? 0 : 1);
                yield break;
            }

            Debug.LogError("[RAVELDIS_P2A4_EXE] Unknown verifyPersistenceStep: " + verifyPersistenceStep);
            Application.Quit(2);
        }

        private IEnumerator CaptureP2A4B2EvidenceRoutine()
        {
            Directory.CreateDirectory(captureOutputDir);
            Application.runInBackground = true;
            autoAdvance = false;
            SetCycleTime(2.0);

            yield return new WaitForSeconds(0.65f);
            TryBindController();
            EnsureDefaultInspectionTargets();
            EnsureReportBoards();
            EnsureRopeSystems();

            if (boundController == null || boundController.Player == null || boardSouthTarget == null || ropePickupTarget == null || ropeBridgeController == null)
            {
                Debug.LogError("[RAVELDIS_P2A4B2_SS] Subsystems not ready for P2A.4-B2 screenshot capture.");
                if (quitAfterCapture) Application.Quit(1);
                yield break;
            }

            boundController.LocationBanner?.HideImmediate();
            boundController.SetHUDMode(HUDMode.Player);
            if (boundController.MobileUI != null && boundController.MobileUI.Root != null)
                boundController.MobileUI.Root.SetActive(false);

            // Fase pasca SceneManager.LoadScene (SS-11, SS-12, SS-13, SS-14)
            if (pendingP2A4B2PostReloadCapture)
            {
                pendingP2A4B2PostReloadCapture = false;
                string reloadWorld = pendingP2A4B2PostReloadWorldId ?? "hulu_p2a4b2_evidence";
                IWorldStateStore reloadStore = !string.IsNullOrWhiteSpace(customSaveRootDir)
                    ? (IWorldStateStore)new LocalJsonWorldStore(customSaveRootDir, WorldStoreEnvironment.QA)
                    : InMemoryWorldSessionStore.Shared;

                ConfigureDiscoverySession(reloadStore, reloadWorld, "player_c", "Sari");
                boundController.Notifications?.ClearAll();

                // SS-11: Setelah reload/restart dengan profil baru Sari -> jembatan langsung terpasang tanpa replay animasi
                TeleportPlayer(new Vector3(-3.50f, 0.08f, -7.80f), 0f, 20f, 5.2f);
                yield return WaitFixedFrames(6);
                Debug.Log($"[RAVELDIS_P2A4B2_SS] SS-11 postReloadP3 stage={cachedWorldStage} rev={cachedWorldRevision} installed={ropeBridgeController.IsInstalled} constructing={ropeBridgeController.IsConstructing} collider={ropeBridgeController.IsColliderActive}");
                yield return CaptureSingle("SS-11-restart-profile-c-immediate.png");

                // SS-12: Installer attribution di Papan Selatan (Penemu Kendi, pemeriksa Ranting, pemasang Kendi + emblem tali)
                Vector3 southFrontP3 = BoardSouthPosition + boardSouthTarget.transform.forward * 1.48f + boardSouthTarget.transform.right * 0.58f;
                southFrontP3.y = 0.08f;
                float southYawP3 = ComputeYawToward(southFrontP3, boardSouthTarget.InteractionPoint);
                TeleportPlayer(southFrontP3, southYawP3, 13f, 3.2f);
                yield return WaitFixedFrames(8);
                interactionClock += 1.0;
                var ctx12 = BuildCurrentContextForCapture();
                interactionResolver.TryExecuteActive(in ctx12, interactPressed: true, expectedTargetId: lastDisplayedTargetId);
                yield return WaitFixedFrames(5);
                Debug.Log($"[RAVELDIS_P2A4B2_SS] SS-12 attribution emblem={boardSouthTarget.IsRopeInstalledEmblemVisible} notifs={boundController.Notifications.VisibleCount}");
                yield return CaptureSingle("SS-12-installer-attribution.png");

                // SS-13: Profil baru Sari tetap bisa memperoleh bukti sah lewat Stone + Island setelah tali terpasang
                boundController.Notifications?.ClearAll();
                SetCycleTime(2.0);
                boundController.TeleportPlayerForSession(new Vector3(0f, 0.09f, -6.5f), isNorth: false);
                yield return WaitUntilGroundedOrTimeout(0.6f);
                boundController.Crossing.EvaluateSurfaceSample(true, 0f, new Vector3(0f, 0.08f, -3.0f), "Stone", 1f, new Vector3(0f, 0.08f, -3.0f));
                boundController.Crossing.EvaluateSurfaceSample(true, 0f, new Vector3(0f, 0.08f, 0.0f), "Island", 1f, new Vector3(0f, 0.08f, 0.0f));
                boundController.Crossing.EvaluateSurfaceSample(true, 0f, new Vector3(0f, 0.08f, 3.0f), "Stone", 1f, new Vector3(0f, 0.08f, 3.0f));
                TeleportPlayerWithoutReset(new Vector3(0f, 0.09f, 6.2f), 205f, 20f, 4.6f);
                yield return WaitUntilGroundedOrTimeout(0.6f);
                yield return WaitFixedFrames(4);
                Debug.Log($"[RAVELDIS_P2A4B2_SS] SS-13 p3StoneProof verifiedNorth={boundController.Crossing.VerifiedNorth} cachedNorth={cachedPlayerHasNorthProof}");
                yield return CaptureSingle("SS-13-profile-c-valid-stone-proof.png");

                // SS-14: Simulasi UI Mobile untuk prompt "Pasang Jalur Tali" pada world QA terpisah (simulasi desktop, bukan Android fisik)
                string mobileWorld = reloadWorld + "_mob";
                ConfigureDiscoverySession(reloadStore, mobileWorld, "player_a", "Kendi");
                discoveryService.ResetWorld(mobileWorld);
                discoveryService.RecordPersonalProof(mobileWorld, "player_a", ProofDirection.North, "Kendi");
                discoveryService.SubmitNorthReport(mobileWorld, "player_a", "Kendi", expectedRevision: 0);
                discoveryService.RecordPersonalProof(mobileWorld, "player_b", ProofDirection.South, "Ranting");
                discoveryService.SubmitSouthVerification(mobileWorld, "player_b", "Ranting", expectedRevision: 1);
                discoveryService.PickupRope(mobileWorld, "player_a", "Kendi");
                SyncDiscoveryCacheAndBoards(restoreSilentProofToTracker: true);
                boundController.Notifications?.ClearAll();
                if (boundController.MobileUI != null && boundController.MobileUI.Root != null)
                    boundController.MobileUI.Root.SetActive(true);
                boundController.ApplyMobileControlMode(JoystickMode.Fixed);
                TeleportPlayer(southFrontP3, southYawP3, 14f, 3.5f);
                yield return WaitFixedFrames(8);
                Debug.Log($"[RAVELDIS_P2A4B2_SS] SS-14 mobileInstallPrompt verb='{boundController.MobileUI?.CurrentInteractVerb}' prompt='{boundController.PlayerHUD.CurrentContextualPromptText}'");
                yield return CaptureSingle("SS-14-mobile-ui-install-prompt.png");
                if (boundController.MobileUI != null && boundController.MobileUI.Root != null)
                    boundController.MobileUI.Root.SetActive(false);

                Debug.Log("[RAVELDIS_P2A4B2_SS] CAPTURE_COMPLETE -> " + captureOutputDir);
                if (quitAfterCapture) Application.Quit(0);
                yield break;
            }

            // Mulai sesi segar terisolasi (pakai LocalJsonWorldStore bila -raveldisSaveDir diset)
            string evidenceWorld = "hulu_p2a4b2_evidence";
            IWorldStateStore store = !string.IsNullOrWhiteSpace(customSaveRootDir)
                ? (IWorldStateStore)new LocalJsonWorldStore(customSaveRootDir, WorldStoreEnvironment.QA)
                : InMemoryWorldSessionStore.Shared;
            if (store is InMemoryWorldSessionStore)
                InMemoryWorldSessionStore.ResetAllForTest();
            else
                store.ResetWorld(evidenceWorld);

            ConfigureDiscoverySession(store, evidenceWorld, "player_a", "Kendi");
            discoveryService.RecordPersonalProof(evidenceWorld, "player_a", ProofDirection.North, "Kendi");
            discoveryService.SubmitNorthReport(evidenceWorld, "player_a", "Kendi", expectedRevision: 0);
            discoveryService.RecordPersonalProof(evidenceWorld, "player_b", ProofDirection.South, "Ranting");
            discoveryService.SubmitSouthVerification(evidenceWorld, "player_b", "Ranting", expectedRevision: 1);
            SyncDiscoveryCacheAndBoards(restoreSilentProofToTracker: true);
            boundController.Notifications?.ClearAll();

            // SS-01: BEFORE — Sungai & kanal X=-3.50 sebelum jalur tali dipasang (TwoWayVerified)
            Vector3 overviewPos = new Vector3(-3.50f, 0.08f, -8.20f);
            TeleportPlayer(overviewPos, 6f, 26f, 6.2f);
            yield return WaitFixedFrames(6);
            Debug.Log($"[RAVELDIS_P2A4B2_SS] SS-01 beforeRope stage={cachedWorldStage} ropeInstalled={ropeBridgeController.IsInstalled} pickupAvail={ropePickupTarget.IsAvailable}");
            yield return CaptureSingle("SS-01-before-rope-two-way-verified.png");

            // SS-02: Prop Gulungan Tali di dekat WoodenFarmCart + prompt [E] Ambil Gulungan Tali (sudut 3/4 agar gulungan tali 100% terlihat)
            Vector3 ropeApproachPos = new Vector3(-0.62f, 0.09f, -9.25f);
            float ropeYaw = ComputeYawToward(ropeApproachPos, ropePickupTarget.InteractionPoint);
            TeleportPlayer(ropeApproachPos, ropeYaw + 20f, 24f, 3.3f);
            yield return WaitUntilGroundedOrTimeout(0.5f);
            yield return WaitFixedFrames(6);
            Debug.Log($"[RAVELDIS_P2A4B2_SS] SS-02 ropePickup prompt='{boundController.PlayerHUD.CurrentContextualPromptText}' target={lastDisplayedTargetId ?? "none"}");
            yield return CaptureSingle("SS-02-rope-pickup-near-cart.png");

            // SS-03: Setelah mengambil Gulungan Tali -> toast exact feedback & prop hilang
            interactionClock += 1.0;
            var ctx03 = BuildCurrentContextForCapture();
            bool pickedUp = interactionResolver.TryExecuteActive(in ctx03, interactPressed: true, expectedTargetId: lastDisplayedTargetId);
            yield return WaitFixedFrames(5);
            Debug.Log($"[RAVELDIS_P2A4B2_SS] SS-03 ropePickedUp={pickedUp} carrying={cachedPlayerCarryingRope} pickupAvail={ropePickupTarget.IsAvailable} rev={cachedWorldRevision}");
            yield return CaptureSingle("SS-03-rope-pickup-toast.png");

            // SS-04: Board_South dengan prompt kontekstual [E] Pasang Jalur Tali
            boundController.Notifications?.ClearAll();
            Vector3 southFrontPos = BoardSouthPosition + boardSouthTarget.transform.forward * 1.48f + boardSouthTarget.transform.right * 0.58f;
            southFrontPos.y = 0.08f;
            float southYaw = ComputeYawToward(southFrontPos, boardSouthTarget.InteractionPoint);
            TeleportPlayer(southFrontPos, southYaw, 13f, 3.2f);
            yield return WaitFixedFrames(8);
            Debug.Log($"[RAVELDIS_P2A4B2_SS] SS-04 installPrompt prompt='{boundController.PlayerHUD.CurrentContextualPromptText}' verb='{boardSouthTarget.CachedVerbLabel}' label='{boardSouthTarget.CachedTargetLabel}'");
            yield return CaptureSingle("SS-04-south-board-install-prompt.png");

            // SS-05: Mid-construction animation (~0.52s) — tiang muncul, papan & tali membentang South -> North
            interactionClock += 1.0;
            var ctx05 = BuildCurrentContextForCapture();
            bool installedExec = interactionResolver.TryExecuteActive(in ctx05, interactPressed: true, expectedTargetId: lastDisplayedTargetId);
            TeleportPlayer(new Vector3(-1.40f, 0.08f, -7.20f), -26f, 22f, 5.4f);
            yield return new WaitForSeconds(0.50f);
            Debug.Log($"[RAVELDIS_P2A4B2_SS] SS-05 constructing exec={installedExec} isConstructing={ropeBridgeController.IsConstructing} progress={ropeBridgeController.ConstructionProgress:F2} collider={ropeBridgeController.IsColliderActive}");
            yield return CaptureSingle("SS-05-construction-in-progress.png");

            // Tunggu konstruksi selesai penuh (<= 1.25s)
            float waitDone = 0f;
            while (ropeBridgeController.IsConstructing && waitDone < 2.0f)
            {
                waitDone += Time.deltaTime;
                yield return null;
            }
            yield return WaitFixedFrames(4);

            // SS-06: AFTER — Overview selesai dengan sudut kamera identik SS-01 (untuk contact sheet Before/After!)
            TeleportPlayer(overviewPos, 6f, 26f, 6.2f);
            yield return WaitFixedFrames(6);
            Debug.Log($"[RAVELDIS_P2A4B2_SS] SS-06 afterRope stage={cachedWorldStage} rev={cachedWorldRevision} collider={ropeBridgeController.IsColliderActive} notifs={boundController.Notifications.VisibleCount}");
            yield return CaptureSingle("SS-06-rope-bridge-completed-overview.png");

            // SS-07: Close-up detail jembatan tali (tiang tambat, ikatan tali, papan kayu bervariasi, pegangan kiri/kanan, pintu masuk selatan)
            boundController.Notifications?.ClearAll();
            TeleportPlayer(new Vector3(-2.05f, 0.08f, -6.10f), -28f, 16f, 3.6f);
            yield return WaitFixedFrames(6);
            yield return CaptureSingle("SS-07-rope-bridge-closeup-detail.png");

            // SS-08: Melintasi jalur tali saat air tinggi (High tide t = 9.5s) — karakter aman di dek Y=+0.14m (rest Y=0.22m) di atas buih tinggi
            SetCycleTime(9.5);
            int fallsBeforeHigh = boundController.RiverFalls;
            TeleportPlayer(new Vector3(RopeBridgeController.CenterX, 0.23f, -0.40f), 28f, 22f, 4.4f);
            yield return WaitUntilGroundedOrTimeout(0.6f);
            yield return WaitFixedFrames(4);
            Debug.Log($"[RAVELDIS_P2A4B2_SS] SS-08 highTideCross surface={boundController.LastSupportSurface} falls={boundController.RiverFalls - fallsBeforeHigh} pos={boundController.Player.transform.position:F2}");
            yield return CaptureSingle("SS-08-crossing-during-high-tide.png");

            // SS-09: Jatuh dari sisi dek ke sungai -> memicu River respawn kembali ke lastSafePosition daratan (bukan dek tali)
            boundController.Notifications?.ClearAll();
            TeleportPlayer(new Vector3(-3.50f, 0.09f, -7.20f), 0f, 20f, 4.5f);
            yield return WaitUntilGroundedOrTimeout(0.6f);
            yield return WaitFixedFrames(4); // Rekam lastSafePosition valid di tepi selatan
            int fallsBeforeSide = boundController.RiverFalls;
            TeleportPlayer(new Vector3(-2.45f, -0.75f, 0f), 0f, 20f, 4.6f);
            for (int f = 0; f < 25 && boundController.RiverFalls == fallsBeforeSide; f++)
                yield return null;
            yield return WaitUntilGroundedOrTimeout(0.6f);
            yield return WaitFixedFrames(4);
            Debug.Log($"[RAVELDIS_P2A4B2_SS] SS-09 sideFallRespawn falls={boundController.RiverFalls} lastCause={boundController.LastFallCause} pos={boundController.Player.transform.position:F2} lastSafe={boundController.LastSafePosition:F2}");
            yield return CaptureSingle("SS-09-river-fall-off-side-respawn.png");

            // SS-10: Melintas lewat jalur tali ke Utara -> "Jalur tali aman. Tanpa bukti batu." (tidak memberi bukti batu!)
            boundController.Notifications?.ClearAll();
            SetCycleTime(2.0);
            SwitchProfile("player_c", "Sari");
            boundController.TeleportPlayerForSession(new Vector3(RopeBridgeController.CenterX, 0.09f, -6.4f), isNorth: false);
            yield return WaitUntilGroundedOrTimeout(0.6f);
            boundController.Crossing.EvaluateSurfaceSample(true, 0f, new Vector3(RopeBridgeController.CenterX, 0.14f, 0f), RopeBridgeController.RopeRouteColliderName, 1f, new Vector3(RopeBridgeController.CenterX, 0.14f, 0f));
            TeleportPlayerWithoutReset(new Vector3(RopeBridgeController.CenterX, 0.09f, 6.2f), 175f, 20f, 4.6f);
            yield return WaitUntilGroundedOrTimeout(0.6f);
            yield return WaitFixedFrames(4);
            Debug.Log($"[RAVELDIS_P2A4B2_SS] SS-10 ropeNoProof result='{boundController.ResultMessage}' verifiedNorth={boundController.Crossing.VerifiedNorth} cachedNorth={cachedPlayerHasNorthProof}");
            yield return CaptureSingle("SS-10-rope-crossing-no-stone-proof.png");

            // Picu scene reload nyata untuk SS-11..SS-14
            pendingP2A4B2PostReloadCapture = true;
            pendingP2A4B2PostReloadWorldId = evidenceWorld;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private IEnumerator CaptureP2A3EvidenceRoutine()
        {
            Directory.CreateDirectory(captureOutputDir);
            Application.runInBackground = true;
            autoAdvance = false;
            SetCycleTime(2.0); // Sungai surut selama evidensi papan laporan P2A.3

            yield return new WaitForSeconds(0.65f);
            TryBindController();
            EnsureDefaultInspectionTargets();
            EnsureReportBoards();

            if (boundController == null || boundController.Player == null || boardSouthTarget == null || boardNorthTarget == null)
            {
                Debug.LogError("[RAVELDIS_P2A3_SS] HuluLarenP1 or ReportBoards not ready for P2A.3 screenshot capture.");
                if (quitAfterCapture) Application.Quit(1);
                yield break;
            }

            boundController.LocationBanner?.HideImmediate();
            boundController.SetHUDMode(HUDMode.Player);
            if (boundController.MobileUI != null && boundController.MobileUI.Root != null)
                boundController.MobileUI.Root.SetActive(false);

            // Jika ini fase pasca SceneManager.LoadScene (SS-12 & SS-13)
            if (pendingP2A3PostReloadCapture)
            {
                pendingP2A3PostReloadCapture = false;
                ConfigureDiscoverySession(
                    InMemoryWorldSessionStore.Shared,
                    pendingP2A3PostReloadWorldId ?? DefaultWorldId,
                    pendingP2A3PostReloadPlayerId ?? "player_b",
                    pendingP2A3PostReloadDisplayName ?? "Ranting");

                // SS-12: Scene Reload Persistence — Papan Utara tetap TwoWayVerified pasca reload
                Vector3 northFrontPos = BoardNorthPosition + boardNorthTarget.transform.forward * 1.45f + boardNorthTarget.transform.right * 0.55f;
                northFrontPos.y = 0.08f;
                float northYaw = ComputeYawToward(northFrontPos, boardNorthTarget.InteractionPoint);
                TeleportPlayer(northFrontPos, northYaw, 13f, 3.2f);
                yield return WaitFixedFrames(8);
                Debug.Log($"[RAVELDIS_P2A3_SS] SS-12 postReload stage={cachedWorldStage} rev={cachedWorldRevision} northParchments={boardNorthTarget.VisibleParchmentCount} northSeals={boardNorthTarget.VisibleSealCount} northCrest={boardNorthTarget.IsVerifiedCrestVisible} southParchments={boardSouthTarget.VisibleParchmentCount}");
                yield return CaptureSingle("SS-12-scene-reload-persistence.png");

                // SS-13: Contributor Attribution (read-only re-inspection tanpa menggandakan kontribusi/revisi)
                int revBeforeInspect = discoveryService.GetWorldSnapshot(activeWorldId).Revision;
                int histBeforeInspect = discoveryService.GetWorldSnapshot(activeWorldId).History.Count;
                interactionClock += 1.0;
                var ctxReload = BuildCurrentContextForCapture();
                bool inspected = interactionResolver.TryExecuteActive(in ctxReload, interactPressed: true, expectedTargetId: lastDisplayedTargetId);
                yield return WaitFixedFrames(5);
                WorldState afterInspect = discoveryService.GetWorldSnapshot(activeWorldId);
                Debug.Log($"[RAVELDIS_P2A3_SS] SS-13 attribution inspected={inspected} revBefore={revBeforeInspect} revAfter={afterInspect.Revision} histBefore={histBeforeInspect} histAfter={afterInspect.History.Count} firstFinder={afterInspect.FirstFinder?.PrimaryDisplayName} verifier={afterInspect.VerifiedReturn?.PrimaryDisplayName}");
                yield return CaptureSingle("SS-13-contributor-attribution.png");

                Debug.Log("[RAVELDIS_P2A3_SS] CAPTURE_COMPLETE -> " + captureOutputDir);
                if (quitAfterCapture) Application.Quit(0);
                yield break;
            }

            // Mulai sesi segar untuk perjalanan dua pemain (Kendi -> Ranting)
            InMemoryWorldSessionStore.ResetAllForTest();
            ConfigureDiscoverySession(InMemoryWorldSessionStore.Shared, "hulu_p2a3_evidence", "player_a", "Kendi");
            boundController.Notifications?.ClearAll();

            // SS-01: South Board Unreported (Pemain A memeriksa papan selatan yang masih kosong — posisi 3/4 agar muka papan 100% bebas pandang)
            Vector3 southFrontPos = BoardSouthPosition + boardSouthTarget.transform.forward * 1.48f + boardSouthTarget.transform.right * 0.58f;
            southFrontPos.y = 0.08f;
            float southYaw = ComputeYawToward(southFrontPos, boardSouthTarget.InteractionPoint);
            TeleportPlayer(southFrontPos, southYaw, 13f, 3.2f);
            yield return WaitFixedFrames(8);
            interactionClock += 1.0;
            var ctx01 = BuildCurrentContextForCapture();
            interactionResolver.TryExecuteActive(in ctx01, interactPressed: true, expectedTargetId: lastDisplayedTargetId);
            yield return WaitFixedFrames(5);
            Debug.Log($"[RAVELDIS_P2A3_SS] SS-01 southUnreported stage={cachedWorldStage} parchments={boardSouthTarget.VisibleParchmentCount} prompt='{boundController.PlayerHUD.CurrentContextualPromptText}'");
            yield return CaptureSingle("SS-01-south-board-unreported.png");

            // SS-02: North Board Unreported (papan utara kosong, siluet terbaca jelas di tepi utara tanpa clipping)
            boundController.Notifications?.ClearAll();
            Vector3 northFrontPosPre = BoardNorthPosition + boardNorthTarget.transform.forward * 1.45f + boardNorthTarget.transform.right * 0.55f;
            northFrontPosPre.y = 0.08f;
            float northYawPre = ComputeYawToward(northFrontPosPre, boardNorthTarget.InteractionPoint);
            TeleportPlayer(northFrontPosPre, northYawPre, 13f, 3.2f);
            yield return WaitFixedFrames(8);
            Debug.Log($"[RAVELDIS_P2A3_SS] SS-02 northUnreported stage={cachedWorldStage} parchments={boardNorthTarget.VisibleParchmentCount} prompt='{boundController.PlayerHUD.CurrentContextualPromptText}'");
            yield return CaptureSingle("SS-02-north-board-unreported.png");

            // SS-03: Valid Stone Crossing (Pemain A menyeberangi South -> Stone -> Island -> Stone -> North)
            boundController.Notifications?.ClearAll();
            boundController.TeleportPlayerForSession(new Vector3(0f, 0.08f, -6.5f), isNorth: false);
            yield return WaitFixedFrames(4);
            boundController.Crossing.EvaluateSurfaceSample(true, 0f, new Vector3(0f, 0.08f, -3.0f), "Stone", 1f, new Vector3(0f, 0.08f, -3.0f));
            boundController.Crossing.EvaluateSurfaceSample(true, 0f, new Vector3(0f, 0.08f, 0.0f), "Island", 1f, new Vector3(0f, 0.08f, 0.0f));
            boundController.Crossing.EvaluateSurfaceSample(true, 0f, new Vector3(0f, 0.08f, 3.0f), "Stone", 1f, new Vector3(0f, 0.08f, 3.0f));
            TeleportPlayerWithoutReset(new Vector3(0f, 0.08f, 6.2f), 12f, 20f, 4.4f);
            yield return WaitFixedFrames(6);
            Debug.Log($"[RAVELDIS_P2A3_SS] SS-03 validStoneCrossing verifiedNorth={boundController.Crossing.VerifiedNorth} cachedNorth={cachedPlayerHasNorthProof}");
            yield return CaptureSingle("SS-03-valid-stone-crossing.png");

            // SS-04: North Report Prompt ([E] Laporkan Papan Utara + highlight ring)
            boundController.Notifications?.ClearAll();
            TeleportPlayer(northFrontPosPre, northYawPre, 13f, 3.2f);
            yield return WaitFixedFrames(8);
            Debug.Log($"[RAVELDIS_P2A3_SS] SS-04 northReportPrompt prompt='{boundController.PlayerHUD.CurrentContextualPromptText}' verb='{boardNorthTarget.CachedVerbLabel}'");
            yield return CaptureSingle("SS-04-north-report-prompt.png");

            // SS-05: NorthReported (Pemain A melaporkan -> 1 perkamen + 1 segel di Papan Utara + toast naratif)
            interactionClock += 1.0;
            var ctx05 = BuildCurrentContextForCapture();
            bool reported = interactionResolver.TryExecuteActive(in ctx05, interactPressed: true, expectedTargetId: lastDisplayedTargetId);
            yield return WaitFixedFrames(6);
            Debug.Log($"[RAVELDIS_P2A3_SS] SS-05 northReported executed={reported} stage={cachedWorldStage} rev={cachedWorldRevision} northParchments={boardNorthTarget.VisibleParchmentCount} northSeals={boardNorthTarget.VisibleSealCount}");
            yield return CaptureSingle("SS-05-north-reported.png");

            // SS-06: SwitchProfile ke Pemain B (Ranting) -> SouthSpawn bersih, tidak mewarisi bukti A
            SwitchProfile("player_b", "Ranting");
            boundController.OrbitCamera?.SetOrientationForTest(8f, 18f, 4.4f);
            boundController.SnapCameraToPlayer();
            yield return WaitFixedFrames(6);
            Debug.Log($"[RAVELDIS_P2A3_SS] SS-06 playerBSouthSpawn player={activePlayerId} northProof={cachedPlayerHasNorthProof} southProof={cachedPlayerHasSouthProof} pos={boundController.Player.transform.position:F2}");
            yield return CaptureSingle("SS-06-player-b-south-spawn.png");

            // SS-07: South Board Pending Verification (Pemain B melihat penanda visual laporan masuk & penjelasan Penemu A)
            TeleportPlayer(southFrontPos, southYaw, 13f, 3.2f);
            yield return WaitFixedFrames(8);
            interactionClock += 1.0;
            var ctx07 = BuildCurrentContextForCapture();
            interactionResolver.TryExecuteActive(in ctx07, interactPressed: true, expectedTargetId: lastDisplayedTargetId);
            yield return WaitFixedFrames(5);
            Debug.Log($"[RAVELDIS_P2A3_SS] SS-07 southPending pendingVisible={boardSouthTarget.IsPendingMarkerVisible} prompt='{boundController.PlayerHUD.CurrentContextualPromptText}'");
            yield return CaptureSingle("SS-07-south-board-pending.png");

            // SS-08: Bridge Crossing Without Proof (Pemain B lewat jembatan ke utara -> tanpa bukti utara)
            boundController.Notifications?.ClearAll();
            boundController.TeleportPlayerForSession(new Vector3(-7.0f, 0.08f, -5.8f), isNorth: false);
            yield return WaitFixedFrames(4);
            boundController.Crossing.EvaluateSurfaceSample(true, 0f, new Vector3(-7.0f, 0.08f, 0.0f), "Bridge", 1f, new Vector3(-7.0f, 0.08f, 0.0f));
            TeleportPlayerWithoutReset(new Vector3(-7.0f, 0.08f, 6.0f), 10f, 20f, 4.4f);
            yield return WaitFixedFrames(6);
            Debug.Log($"[RAVELDIS_P2A3_SS] SS-08 bridgeNoProof verifiedNorth={boundController.Crossing.VerifiedNorth} cachedNorth={cachedPlayerHasNorthProof} result='{boundController.ResultMessage}'");
            yield return CaptureSingle("SS-08-bridge-crossing-no-proof.png");

            // SS-09: Return Proof (Pemain B kembali dari Utara lewat Batu + Pulau -> memperoleh bukti selatan!)
            boundController.Notifications?.ClearAll();
            boundController.Crossing.EvaluateSurfaceSample(true, 0f, new Vector3(0f, 0.08f, 3.0f), "Stone", 1f, new Vector3(0f, 0.08f, 3.0f));
            boundController.Crossing.EvaluateSurfaceSample(true, 0f, new Vector3(0f, 0.08f, 0.0f), "Island", 1f, new Vector3(0f, 0.08f, 0.0f));
            boundController.Crossing.EvaluateSurfaceSample(true, 0f, new Vector3(0f, 0.08f, -3.0f), "Stone", 1f, new Vector3(0f, 0.08f, -3.0f));
            TeleportPlayerWithoutReset(new Vector3(0f, 0.08f, -6.2f), 165f, 20f, 4.4f);
            yield return WaitFixedFrames(6);
            Debug.Log($"[RAVELDIS_P2A3_SS] SS-09 returnProof verifiedSouth={boundController.Crossing.VerifiedSouth} cachedSouth={cachedPlayerHasSouthProof}");
            yield return CaptureSingle("SS-09-return-proof.png");

            // SS-10: Verification Prompt ([E] Verifikasi Papan Selatan)
            boundController.Notifications?.ClearAll();
            TeleportPlayer(southFrontPos, southYaw, 13f, 3.2f);
            yield return WaitFixedFrames(8);
            Debug.Log($"[RAVELDIS_P2A3_SS] SS-10 verificationPrompt prompt='{boundController.PlayerHUD.CurrentContextualPromptText}' verb='{boardSouthTarget.CachedVerbLabel}'");
            yield return CaptureSingle("SS-10-verification-prompt.png");

            // SS-11: TwoWayVerified (Pemain B mengesahkan -> 2 perkamen, 2 segel, tali, crest + toast Penemu Kendi, pemeriksa Ranting)
            interactionClock += 1.0;
            var ctx11 = BuildCurrentContextForCapture();
            bool verified = interactionResolver.TryExecuteActive(in ctx11, interactPressed: true, expectedTargetId: lastDisplayedTargetId);
            yield return WaitFixedFrames(6);
            Debug.Log($"[RAVELDIS_P2A3_SS] SS-11 twoWayVerified executed={verified} stage={cachedWorldStage} rev={cachedWorldRevision} southParchments={boardSouthTarget.VisibleParchmentCount} southSeals={boardSouthTarget.VisibleSealCount} crest={boardSouthTarget.IsVerifiedCrestVisible}");
            yield return CaptureSingle("SS-11-two-way-verified.png");

            // Picu scene reload nyata untuk SS-12 & SS-13!
            pendingP2A3PostReloadCapture = true;
            pendingP2A3PostReloadWorldId = activeWorldId;
            pendingP2A3PostReloadPlayerId = activePlayerId;
            pendingP2A3PostReloadDisplayName = activeDisplayName;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private static float ComputeYawToward(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        }

        private void TeleportPlayerWithoutReset(Vector3 pos, float yaw, float pitch, float dist)
        {
            var cc = boundController.Player;
            cc.enabled = false;
            cc.transform.position = pos;
            cc.enabled = true;
            Physics.SyncTransforms();
            boundController.OrbitCamera?.SetOrientationForTest(yaw, pitch, dist);
            boundController.SnapCameraToPlayer();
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
            var swShader = Shader.Find("Raveldis/P1/Lit");
            Material swMat = swShader != null ? new Material(swShader) : null;
            if (swMat != null)
            {
                if (swMat.HasProperty("_BaseColor")) swMat.SetColor("_BaseColor", new Color(0.62f, 0.42f, 0.26f, 1f));
                if (swMat.HasProperty("_Color")) swMat.SetColor("_Color", new Color(0.62f, 0.42f, 0.26f, 1f));
                if (swMat.HasProperty("_Smoothness")) swMat.SetFloat("_Smoothness", 0.08f);
                if (swMat.HasProperty("_Metallic")) swMat.SetFloat("_Metallic", 0f);
            }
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
            if (swMat != null) Destroy(swMat);
            interactionLos?.ClearRootValidationCache();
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
            boundController.Crossing?.NotifyTeleportOrRespawn(pos);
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

        private IEnumerator WaitUntilGroundedOrTimeout(float maxSeconds, string expectedSurface = null)
        {
            yield return null;
            yield return null;
            float elapsed = 0f;
            while (elapsed < maxSeconds)
            {
                if (boundController != null && boundController.IsGrounded &&
                    (string.IsNullOrEmpty(expectedSurface) ||
                     string.Equals(boundController.LastSupportSurface, expectedSurface, StringComparison.Ordinal)))
                {
                    yield break;
                }
                elapsed += Time.deltaTime;
                yield return null;
            }
        }

        private static IEnumerator WaitFixedFrames(int count)
        {
            for (int i = 0; i < count; i++)
                yield return null;
        }
    }
}
