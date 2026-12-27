using Raveldis.P1.Cam;
using Raveldis.P1.Character;
using Raveldis.P1.Core;
using Raveldis.P1.Input;
using Raveldis.P1.Traversal;
using Raveldis.P1.UI;
using Raveldis.P1.World;
using UnityEngine;

// Koordinator siklus hidup dan urutan simulasi Hulu Laren P1.
// File dan GUID asli dipertahankan untuk kompatibilitas scene HuluLarenP1.unity.
public sealed class HuluLarenP1 : MonoBehaviour
{
    [SerializeField] private MovementSettings settings = new MovementSettings();

    private readonly TouchInputReader touchReader = new TouchInputReader();
    private PlayerInputReader inputReader;
    private GrayboxWorld world;
    private CharacterMotor motor;
    private CharacterRotation bodyRotation;
    private ThirdPersonCamera orbitCamera;
    private CrossingTracker crossing;
    private RespawnController respawn;
    private DebugHUD hud;

    // Properti baca-saja untuk inspeksi pengujian otomatis
    public CharacterController Player => motor?.Controller;
    public Transform BodyVisual => world?.BodyVisual;
    public MovementSettings Settings => settings;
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
    public float Pitch => orbitCamera != null ? orbitCamera.Pitch : 22f;
    public int LeftTouchId => touchReader.LeftTouchId;
    public int RightTouchId => touchReader.RightTouchId;
    public Vector2 Stick => touchReader.Stick;
    public string ResultMessage => crossing != null ? crossing.ResultMessage : string.Empty;
    public int Falls => respawn != null ? respawn.Falls : 0;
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

    public void SetStartingSideForTest(bool north)
    {
        crossing?.SetSide(north);
        bodyRotation?.ResetFacing(north);
    }

    void OnEnable() => touchReader.Enable();

    void OnDisable()
    {
        touchReader.Disable();
        ResetInput();
    }

    void Start()
    {
        if (settings == null) settings = new MovementSettings();
        inputReader = new PlayerInputReader(touchReader);
        world = new GrayboxWorld();
        if (!world.Build(transform, settings))
        {
            enabled = false;
            return;
        }

        Camera view = Camera.main;
        if (!view) view = new GameObject("P1 Camera").AddComponent<Camera>();
        view.nearClipPlane = 0.05f;

        motor = new CharacterMotor(world.Player, settings);
        bodyRotation = new CharacterRotation(world.BodyVisual, settings);
        orbitCamera = new ThirdPersonCamera(view);
        crossing = new CrossingTracker();
        respawn = new RespawnController(settings);
        hud = new DebugHUD();
    }

    void OnDestroy() => world?.Dispose();

    void ResetInput()
    {
        inputReader?.Reset();
        motor?.ResetMomentum();
    }

    void OnApplicationFocus(bool focused)
    {
        if (!focused) ResetInput();
    }

    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, settings.MaxDeltaTime);
        world.Windmill.Tick(dt);

        PlayerInputFrame input = inputReader.ReadFrame();
        orbitCamera.ApplyLook(input.Look);
        motor.Step(in input, orbitCamera.Yaw, dt);

        if (respawn.CheckAndHandleFall(motor, crossing, ResetInput))
        {
            bodyRotation.ResetFacing(crossing.IsNorth);
        }
        else
        {
            crossing.EvaluateGround(motor.IsGrounded, motor.VerticalVelocity, motor.Position, settings.MinSupportNormalY);
            bodyRotation.Tick(motor.HorizontalVelocity, motor.MovementState, motor.IsGrounded, dt);
        }

        orbitCamera.UpdateTransform(motor.Position);
    }

    void OnGUI() => hud?.Draw(crossing, respawn);
}
