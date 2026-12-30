using Raveldis.P1.Cam;
using Raveldis.P1.Character;
using Raveldis.P1.Core;
using Raveldis.P1.Diagnostics;
using Raveldis.P1.Feedback;
using Raveldis.P1.Input;
using Raveldis.P1.Traversal;
using Raveldis.P1.UI;
using Raveldis.P1.World;
using UnityEngine;
using UnityEngine.InputSystem;

// Koordinator siklus hidup dan urutan simulasi Hulu Laren P1.
// File dan GUID asli dipertahankan untuk kompatibilitas scene HuluLarenP1.unity.
[DefaultExecutionOrder(-100)]
public sealed class HuluLarenP1 : MonoBehaviour
{
    [SerializeField] private MovementSettings settings = new MovementSettings();
    [SerializeField] private CameraSettings cameraSettings = new CameraSettings();
    [SerializeField] private MobileControlSettings mobileSettings = new MobileControlSettings();
    [SerializeField] private HUDSettings hudSettings = new HUDSettings();

    private readonly TouchInputReader touchReader = new TouchInputReader();
    private PlayerInputReader inputReader;
    private GrayboxWorld world;
    private CharacterMotor motor;
    private CharacterRotation bodyRotation;
    private ThirdPersonCamera orbitCamera;
    private CrossingTracker crossing;
    private RespawnController respawn;
    private DebugHUD hud;
    private DebugHUDOverlay debugHudOverlay;
    private MobileControlsUI mobileUI;
    private NotificationManager notifications;
    private LocationBanner locationBanner;
    private PlayerHUD playerHUD;
    private FeedbackPool feedbackPool;
    private LandingFeedback landingFx;
    private WaterFeedback waterFx;
    private DiscoveryFeedback discoveryFx;
    private TraversalFeedbackUI traversalFeedback;
    private PerformanceRecorder perfRecorder;
    private SupportHazardEvaluator pendingSupportHazardEvaluator;
    private float lastStepDt;

    public delegate void PostGroundEvaluatedHandler(in PlayerInputFrame input, float dt);

    public event System.Action<float> OnPreSimulationTick;
    public event PostGroundEvaluatedHandler OnPostGroundEvaluated;
    public event System.Action OnRespawned;
    public event System.Action<bool> OnFocusChanged;
    public event System.Action<bool> OnPauseChanged;

    // Properti baca-saja untuk inspeksi pengujian otomatis
    public CharacterController Player => motor?.Controller;
    public Transform BodyVisual => world?.BodyVisual;
    public GrayboxWorld World => world;
    public RespawnController Respawn => respawn;
    public MovementSettings Settings => settings;
    public CameraSettings CameraSettings => cameraSettings;
    public MobileControlSettings MobileSettings => mobileSettings;
    public HUDSettings HUDSettings => hudSettings;
    public MobileControlsUI MobileUI => mobileUI;
    public PlayerHUD PlayerHUD => playerHUD;
    public NotificationManager Notifications => notifications;
    public LocationBanner LocationBanner => locationBanner;
    public TraversalFeedbackUI TraversalFeedback => traversalFeedback;
    public FeedbackPool FeedbackPool => feedbackPool;
    public LandingFeedback LandingFx => landingFx;
    public WaterFeedback WaterFx => waterFx;
    public DiscoveryFeedback DiscoveryFx => discoveryFx;
    public CrossingTracker Crossing => crossing;
    public TouchInputReader TouchReader => touchReader;
    public PlayerInputReader InputReader => inputReader;
    public ThirdPersonCamera OrbitCamera => orbitCamera;
    public Vector3 HorizontalVelocity => motor != null ? motor.HorizontalVelocity : Vector3.zero;
    public float HorizontalSpeed => motor != null ? motor.HorizontalSpeed : 0f;
    public float VerticalVelocity => motor != null ? motor.VerticalVelocity : 0f;
    public bool IsGrounded => motor != null && motor.IsGrounded;
    public bool JustLanded => motor != null && motor.JustLanded;
    public bool JumpedThisFrame => motor != null && motor.JumpedThisFrame;
    public int TotalJumps => motor != null ? motor.TotalJumps : 0;
    public string LastSupportSurface => crossing != null ? crossing.LastSupportSurface : string.Empty;
    public GroundMovementState MovementState => motor != null ? motor.MovementState : GroundMovementState.Idle;
    public float BodyFacingYaw => bodyRotation != null ? bodyRotation.FacingYaw : 0f;
    public float Yaw => orbitCamera != null ? orbitCamera.Yaw : 0f;
    public float Pitch => orbitCamera != null ? orbitCamera.Pitch : (cameraSettings != null ? cameraSettings.DefaultPitch : 15f);
    public float CameraTargetDistance => orbitCamera != null ? orbitCamera.TargetDistance : 4.5f;
    public float CameraCurrentDistance => orbitCamera != null ? orbitCamera.CurrentDistance : 4.5f;
    public bool CameraIsObstructed => orbitCamera != null && orbitCamera.IsObstructed;
    public int LeftTouchId => touchReader.LeftTouchId;
    public int RightTouchId => touchReader.RightTouchId;
    public int PinchTouchId => touchReader.PinchTouchId;
    public int JumpTouchId => touchReader.JumpTouchId;
    public int InteractTouchId => touchReader.InteractTouchId;
    public Vector2 Stick => touchReader.Stick;
    public string ResultMessage => crossing != null ? crossing.ResultMessage : string.Empty;
    public int Falls => respawn != null ? respawn.Falls : 0;
    public int RiverFalls => respawn != null ? respawn.RiverFalls : 0;
    public int OutOfBoundsFalls => respawn != null ? respawn.OutOfBoundsFalls : 0;
    public FallCause LastFallCause => respawn != null ? respawn.LastFallCause : FallCause.None;
    public Vector3 LastSafePosition => respawn != null ? respawn.LastSafePosition : (settings != null ? settings.SouthSpawn : Vector3.zero);
    public bool HasValidSafePosition => respawn != null && respawn.HasValidSafePosition;
    public bool StoneFlag => crossing != null && crossing.Stone;
    public bool IslandFlag => crossing != null && crossing.Island;
    public bool IsNorth => crossing != null && crossing.IsNorth;

    public void ApplyMovementProfile(
        MovementProfileType profile,
        bool enableSprint = false,
        AirControlProfileType airProfile = AirControlProfileType.LegacyAir,
        JumpTimingProfileType timingProfile = JumpTimingProfileType.Baseline)
    {
        if (settings == null) settings = new MovementSettings();
        settings.ApplyProfile(profile, enableSprint, airProfile, timingProfile);
        if (world?.OrientationIndicator != null)
            world.OrientationIndicator.SetActive(settings.ShowOrientationIndicator);
        motor?.ResetMomentum();
    }

    public void ApplyCameraProfile(CameraProfileType profile)
    {
        if (cameraSettings == null) cameraSettings = new CameraSettings();
        cameraSettings.ApplyProfile(profile);
        orbitCamera?.ApplyProfile(profile);
    }

    public void ApplyMobileControlMode(JoystickMode mode, CameraTouchSensitivityPreset sensitivity = CameraTouchSensitivityPreset.Normal, bool invertY = false)
    {
        if (mobileSettings == null) mobileSettings = new MobileControlSettings();
        mobileSettings.JoystickMode = mode;
        mobileSettings.SensitivityPreset = sensitivity;
        mobileSettings.InvertY = invertY;
        touchReader.SetSettings(mobileSettings);
    }

    public void SetHUDMode(HUDMode mode)
    {
        if (hudSettings == null) hudSettings = new HUDSettings();
        hudSettings.Mode = mode;
        if (debugHudOverlay != null)
            debugHudOverlay.enabled = mode == HUDMode.Debug;
    }

    public void ToggleDebugHUD()
    {
        if (hudSettings == null) hudSettings = new HUDSettings();
        SetHUDMode(hudSettings.Mode == HUDMode.Debug ? HUDMode.Player : HUDMode.Debug);
    }

    public void SetStartingSideForTest(bool north)
    {
        Vector3 targetPos = motor != null ? motor.Position : (north ? settings.NorthSpawn : settings.SouthSpawn);
        crossing?.NotifyTeleportOrRespawn(targetPos, clearActiveAttempt: true);
        crossing?.SetSide(north);
        bodyRotation?.ResetFacing(north);
        respawn?.ResetSafePosition(north ? settings.NorthSpawn : settings.SouthSpawn, north);
    }

    /// <summary>
    /// Memindahkan pemain secara diskontinu untuk perpindahan profil QA / inisialisasi sesi:
    /// mereset velocity, animasi idle, crossing trace aktif, input tertunda, dan posisi aman
    /// tanpa memicu false crossing, bridge taint, ataupun event OnRespawned.
    /// </summary>
    public void TeleportPlayerForSession(Vector3 position, bool isNorth)
    {
        motor?.TeleportAndResetVelocity(position);
        Physics.SyncTransforms();
        crossing?.NotifyTeleportOrRespawn(position, clearActiveAttempt: true);
        crossing?.ResetActiveAttemptSilent();
        crossing?.SetSide(isNorth);
        bodyRotation?.ResetFacing(isNorth);
        respawn?.ResetSafePosition(position, isNorth);
        orbitCamera?.SnapToTarget(position);
        discoveryFx?.Clear();
        SetContextualPrompt(false, string.Empty, string.Empty);
        ResetInput();

        if (world?.BodyVisual != null)
        {
            var anim = world.BodyVisual.GetComponentInChildren<Animator>();
            if (anim != null)
            {
                anim.SetFloat("Speed", 0f);
                anim.SetFloat("VerticalSpeed", 0f);
                anim.SetBool("Grounded", true);
                anim.Update(0f);
            }
        }
    }

    public void ResetInputForSession()
    {
        ResetInput();
    }

    public void SnapCameraToPlayer()
    {
        if (orbitCamera != null && motor != null)
            orbitCamera.SnapToTarget(motor.Position);
    }

    public void SetSupportHazardEvaluator(SupportHazardEvaluator evaluator)
    {
        pendingSupportHazardEvaluator = evaluator;
        respawn?.SetSupportHazardEvaluator(evaluator);
    }

    public void ClearSupportHazardEvaluator(SupportHazardEvaluator evaluator)
    {
        if (pendingSupportHazardEvaluator == evaluator)
            pendingSupportHazardEvaluator = null;
        respawn?.ClearSupportHazardEvaluator(evaluator);
    }

    public void SetContextualPrompt(bool visible, string verb, string label)
    {
        touchReader.SetInteractButtonVisible(visible);
        playerHUD?.SetContextualPrompt(visible, verb, label);
        mobileUI?.SetContextualPrompt(visible, verb, label);
    }

    void OnEnable() => touchReader.Enable();

    void OnDisable()
    {
        touchReader.Disable();
        SetContextualPrompt(false, string.Empty, string.Empty);
        feedbackPool?.ClearAll();
        discoveryFx?.Clear();
        ResetInput();
    }

    void Start()
    {
        if (settings == null) settings = new MovementSettings();
        if (cameraSettings == null) cameraSettings = new CameraSettings();
        if (mobileSettings == null) mobileSettings = new MobileControlSettings();
        if (hudSettings == null) hudSettings = new HUDSettings();
        touchReader.SetSettings(mobileSettings);
        inputReader = new PlayerInputReader(touchReader, cameraSettings);
        world = new GrayboxWorld();
        if (!world.Build(transform, settings))
        {
            enabled = false;
            return;
        }

        Camera view = Camera.main;
        if (!view) view = new GameObject("P1 Camera").AddComponent<Camera>();
        view.nearClipPlane = cameraSettings.NearClipPlane;
        view.fieldOfView = cameraSettings.FieldOfView;

        motor = new CharacterMotor(world.Player, settings);
        bodyRotation = new CharacterRotation(world.BodyVisual, settings);
        orbitCamera = new ThirdPersonCamera(view, cameraSettings, world.Player.transform);
        orbitCamera.SnapToTarget(motor.Position);
        crossing = new CrossingTracker();
        crossing.ConfigureBridgeCorridor(
            world.BridgeBounds,
            settings.CharacterRadius,
            CrossingTracker.DefaultBridgePhysicsTolerance,
            GrayboxWorld.RiverHalfLengthZ);
        crossing.NotifyTeleportOrRespawn(motor.Position, clearActiveAttempt: true);
        respawn = new RespawnController(settings, world.RiverZoneBounds, world.PlayableBounds);
        if (pendingSupportHazardEvaluator != null)
            respawn.SetSupportHazardEvaluator(pendingSupportHazardEvaluator);
        hud = new DebugHUD();
        debugHudOverlay = gameObject.AddComponent<DebugHUDOverlay>();
        debugHudOverlay.Initialize(this);
        debugHudOverlay.enabled = hudSettings.Mode == HUDMode.Debug;
        mobileUI = new MobileControlsUI(transform, mobileSettings);
        mobileUI.Root.SetActive(ShouldShowMobileControls());

        notifications = new NotificationManager(hudSettings);
        locationBanner = new LocationBanner(hudSettings);
        playerHUD = new PlayerHUD(transform, hudSettings, locationBanner, notifications);

        feedbackPool = new FeedbackPool(transform, 24);
        landingFx = new LandingFeedback(feedbackPool);
        waterFx = new WaterFeedback(feedbackPool, GrayboxWorld.RiverSurfaceY);
        discoveryFx = new DiscoveryFeedback(feedbackPool);
        traversalFeedback = new TraversalFeedbackUI(notifications, landingFx, discoveryFx);

        // Tampilkan nama wilayah sementara saat mulai di Gerbang Gandum
        locationBanner.TryShow("gerbang_gandum", "HULU LAREN", "Gerbang Gandum");

        // Aktifkan profiler/screenshot hanya jika dipanggil via flag CLI (-raveldisBenchmark / -raveldisCaptureScreenshots)
        perfRecorder = new PerformanceRecorder(this);
    }

    void OnDestroy()
    {
        perfRecorder?.Dispose();
        playerHUD?.Dispose();
        mobileUI?.Dispose();
        feedbackPool?.Dispose();
        world?.Dispose();
    }

    internal void DrawDebugHUD()
    {
        hud?.Draw(hudSettings != null ? hudSettings.Mode : HUDMode.Player, crossing, respawn, motor, settings, cameraSettings, touchReader);
    }

    private static bool ShouldShowMobileControls()
    {
        if (Application.isMobilePlatform || Application.isEditor || Touchscreen.current != null)
            return true;

        string[] args = System.Environment.GetCommandLineArgs();
        return System.Array.Exists(args, arg =>
            arg == "-raveldisShowMobileUI" || arg == "-raveldisCaptureScreenshots");
    }

    void ResetInput()
    {
        inputReader?.Reset();
        motor?.ResetMomentum();
    }

    void OnApplicationFocus(bool focused)
    {
        perfRecorder?.OnApplicationFocus(focused);
        if (!focused)
        {
            SetContextualPrompt(false, string.Empty, string.Empty);
            if (perfRecorder == null || !perfRecorder.IsBenchmarkActive) ResetInput();
        }
        OnFocusChanged?.Invoke(focused);
    }

    void OnApplicationPause(bool paused)
    {
        if (paused)
        {
            SetContextualPrompt(false, string.Empty, string.Empty);
            ResetInput();
        }
        OnPauseChanged?.Invoke(paused);
    }

    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, settings.MaxDeltaTime);
        lastStepDt = dt;
        OnPreSimulationTick?.Invoke(dt);
        world.Windmill.Tick(dt);

        // Toggle Debug HUD dengan tombol F3 pada Windows
        var kb = Keyboard.current;
        if (kb != null && kb.f3Key.wasPressedThisFrame)
            ToggleDebugHUD();

        PlayerInputFrame input;
        if (perfRecorder == null || !perfRecorder.TryGetSimulatedInput(out input))
            input = inputReader.ReadFrame();
        orbitCamera.ApplyLook(input.Look);
        orbitCamera.ApplyZoom(input.ZoomDelta);

        float preStepVelY = motor.VerticalVelocity;
        Vector3 preStepPos = motor.Position;
        motor.Step(in input, orbitCamera.Yaw, dt);

        bool hadProofBeforeFall = crossing.Stone || crossing.Island;
        if (respawn.CheckAndHandleFall(motor, crossing, ResetInput, out FallCause fallCause))
        {
            if (fallCause == FallCause.River)
            {
                if (respawn.HasCustomWaterContactPoint)
                    waterFx?.OnWaterFallAt(respawn.LastWaterContactPoint);
                else
                    waterFx?.OnWaterFall(preStepPos);
                traversalFeedback?.OnWaterFallAndRespawn(hadProofBeforeFall, respawn.LastHazardFeedbackMessage);
            }
            else
            {
                traversalFeedback?.OnOutOfBoundsRespawn(hadProofBeforeFall);
            }
            bodyRotation.ResetFacing(crossing.IsNorth);
            orbitCamera.SnapToTarget(motor.Position);
            discoveryFx?.Clear();
            SetContextualPrompt(false, string.Empty, string.Empty);
            OnRespawned?.Invoke();
        }
        else
        {
            float actualDt = Mathf.Max(Time.deltaTime, dt);
            float maxMoveSpeed = Mathf.Max(settings.SprintSpeed, settings.MoveSpeed);
            crossing.EvaluateGround(motor.IsGrounded, motor.VerticalVelocity, motor.Position, settings.MinSupportNormalY, actualDt, maxMoveSpeed);
            respawn.TryUpdateSafePosition(motor, crossing);
            traversalFeedback?.EvaluateCrossing(crossing, motor.Position, motor.JustLanded, preStepVelY);
            bodyRotation.Tick(motor.HorizontalVelocity, motor.MovementState, motor.IsGrounded, dt);
            OnPostGroundEvaluated?.Invoke(in input, dt);
        }

        locationBanner?.Tick(dt);
        notifications?.Tick(dt);
        feedbackPool?.Tick(dt);
        discoveryFx?.Tick(dt);
        perfRecorder?.Tick(Time.unscaledDeltaTime);
    }

    void LateUpdate()
    {
        if (orbitCamera == null || motor == null) return;
        orbitCamera.StepTransform(motor.Position, motor.IsGrounded, motor.JustLanded, lastStepDt);
        mobileUI?.Tick(touchReader, lastStepDt);
        playerHUD?.Tick(lastStepDt);
    }

}
