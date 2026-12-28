using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using Raveldis.P1.Cam;
using Raveldis.P1.Character;
using Raveldis.P1.Tests;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

public class HuluLarenP1CameraTests : InputTestFixture
{
    private GameObject rootObj;
    private GameObject camObj;
    private CameraTestArena arena;
    private HuluLarenP1 p1;
    private Keyboard keyboard;
    private Mouse mouse;
    private Touchscreen touchscreen;

    private static readonly MethodInfo FocusMethod = typeof(HuluLarenP1).GetMethod("OnApplicationFocus", BindingFlags.NonPublic | BindingFlags.Instance);

    [SetUp]
    public override void Setup()
    {
        base.Setup();
        Time.captureFramerate = 60;
        keyboard = InputSystem.AddDevice<Keyboard>();
        mouse = InputSystem.AddDevice<Mouse>();
        touchscreen = InputSystem.AddDevice<Touchscreen>();
        foreach (var es in Object.FindObjectsByType<UnityEngine.EventSystems.EventSystem>(FindObjectsSortMode.None))
        {
            es.enabled = false;
        }
    }

    [TearDown]
    public override void TearDown()
    {
        Time.captureFramerate = 0;
        arena?.Dispose();
        arena = null;
        if (rootObj != null) Object.DestroyImmediate(rootObj);
        if (camObj != null) Object.DestroyImmediate(camObj);
        base.TearDown();
    }

    private IEnumerator SpawnCameraTest(CameraProfileType camProfile, int fps, bool withArena)
    {
        Time.captureFramerate = fps;
        arena?.Dispose();
        arena = null;
        if (rootObj != null) Object.DestroyImmediate(rootObj);
        if (camObj != null) Object.DestroyImmediate(camObj);
        yield return null;

        if (withArena)
            arena = new CameraTestArena();

        camObj = new GameObject("Main Camera");
        camObj.tag = "MainCamera";
        camObj.AddComponent<Camera>();

        rootObj = new GameObject("HuluLarenP1Root");
        p1 = rootObj.AddComponent<HuluLarenP1>();
        p1.ApplyMovementProfile(MovementProfileType.Responsive, false, AirControlProfileType.BalancedAir, JumpTimingProfileType.Forgiving);
        p1.ApplyCameraProfile(camProfile);
        yield return null;
        yield return null;
    }

    private void TeleportInArena(Vector3 pos, float yaw = 0f, float pitch = 15f, float dist = 4.5f)
    {
        p1.Player.enabled = false;
        p1.Player.transform.position = pos;
        p1.Player.enabled = true;
        p1.OrbitCamera.SetOrientationForTest(yaw, pitch, dist);
        p1.SnapCameraToPlayer();
    }

    private bool HasCameraClip()
    {
        Vector3 camPos = camObj.transform.position;
        var cols = Physics.OverlapSphere(camPos, p1.CameraSettings.NearClipPlane + 0.02f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        foreach (var c in cols)
        {
            if (c == null) continue;
            if (c.transform == p1.Player.transform || c.transform.IsChildOf(p1.Player.transform)) continue;
            return true;
        }
        return false;
    }

    private Vector3 PlayerViewportPos()
    {
        Camera c = p1.OrbitCamera.ViewCamera;
        return c.WorldToViewportPoint(p1.Player.transform.position + Vector3.up * 0.9f);
    }

    private static bool InComfortableViewport(Vector3 vp)
    {
        return vp.z > 0.1f && vp.x >= 0.15f && vp.x <= 0.85f && vp.y >= 0.10f && vp.y <= 0.90f;
    }

    // CAM-01..CAM-20 x 3 profiles x 3 FPS x 5 reps = 900 trials
    [UnityTest]
    public IEnumerator P11_006_CameraBenchmark_900Trials()
    {
        string outPath = Raveldis.P1.Diagnostics.RaveldisPathUtility.GetLocalOutputPath(@"Reports\AG-20261226-1435\P1-Closure\p1.1-006-camera-900.csv");
        Directory.CreateDirectory(Path.GetDirectoryName(outPath));
        var rows = new List<string>
        {
            "profile,fps,scenario,rep,status,clipped,dist_m,recovery_ms,vp_x,vp_y,jitter_m,metric_extra"
        };

        var profiles = new[] { CameraProfileType.Responsive, CameraProfileType.Balanced, CameraProfileType.Smooth };
        int total = 0, passed = 0, totalClips = 0;

        foreach (var prof in profiles)
        {
            var cam20LagByFps = new Dictionary<int, float>();

            foreach (int fps in new[] { 30, 60, 90 })
            {
                float dt = 1f / fps;
                float cam20Sum = 0f;

                for (int rep = 1; rep <= 5; rep++)
                {
                    // CAM-01: Idle stability
                    yield return SpawnCameraTest(prof, fps, true);
                    TeleportInArena(arena.OpenSpawn);
                    yield return null;
                    Vector3 pPrev = camObj.transform.position;
                    float maxJit01 = 0f;
                    for (int f = 0; f < fps / 2; f++)
                    {
                        yield return null;
                        maxJit01 = Mathf.Max(maxJit01, Vector3.Distance(camObj.transform.position, pPrev));
                        pPrev = camObj.transform.position;
                    }
                    bool ok01 = maxJit01 <= 0.001f && Mathf.Abs(p1.CameraCurrentDistance - 4.5f) <= 0.02f && Mathf.Abs(p1.OrbitCamera.ViewCamera.fieldOfView - 60f) <= 0.1f;
                    Rec(rows, prof, fps, "CAM-01", rep, ok01, false, p1.CameraCurrentDistance, 0f, PlayerViewportPos(), maxJit01, 0f, ref total, ref passed, ref totalClips);

                    // CAM-02: Forward movement
                    yield return SpawnCameraTest(prof, fps, true);
                    TeleportInArena(arena.OpenSpawn);
                    yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                    bool clip02 = false; bool vpOk02 = true;
                    for (int f = 0; f < (int)(fps * 0.6f); f++)
                    {
                        yield return null;
                        if (HasCameraClip()) clip02 = true;
                        if (!InComfortableViewport(PlayerViewportPos())) vpOk02 = false;
                    }
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
                    Rec(rows, prof, fps, "CAM-02", rep, !clip02 && vpOk02 && p1.Player.transform.position.z > 1.5f, clip02, p1.CameraCurrentDistance, 0f, PlayerViewportPos(), 0f, p1.Player.transform.position.z, ref total, ref passed, ref totalClips);

                    // CAM-03: Sudden stop (settle cleanly without oscillation/jitter)
                    yield return SpawnCameraTest(prof, fps, true);
                    TeleportInArena(arena.OpenSpawn);
                    yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                    for (int f = 0; f < (int)(fps * 0.35f); f++) yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    for (int f = 0; f < (int)(fps * 0.9f); f++) yield return null;
                    Vector3 settlePrev = camObj.transform.position;
                    float settleJit = 0f;
                    for (int f = 0; f < Mathf.Max(4, fps / 4); f++)
                    {
                        yield return null;
                        settleJit = Mathf.Max(settleJit, Vector3.Distance(camObj.transform.position, settlePrev));
                        settlePrev = camObj.transform.position;
                    }
                    float pivotErr = Vector3.Distance(p1.OrbitCamera.SmoothedPivot, p1.Player.transform.position + Vector3.up * 1.35f);
                    Rec(rows, prof, fps, "CAM-03", rep, settleJit <= 0.005f && pivotErr <= 0.03f, false, p1.CameraCurrentDistance, 0f, PlayerViewportPos(), settleJit, pivotErr, ref total, ref passed, ref totalClips);

                    // CAM-04: Reversal 180°
                    yield return SpawnCameraTest(prof, fps, true);
                    TeleportInArena(arena.OpenSpawn);
                    yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                    for (int f = 0; f < (int)(fps * 0.35f); f++) yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.S));
                    bool vpOk04 = true; float maxStep04 = 0f; Vector3 cPrev04 = camObj.transform.position;
                    for (int f = 0; f < (int)(fps * 0.5f); f++)
                    {
                        yield return null;
                        maxStep04 = Mathf.Max(maxStep04, Vector3.Distance(camObj.transform.position, cPrev04));
                        cPrev04 = camObj.transform.position;
                        if (!InComfortableViewport(PlayerViewportPos())) vpOk04 = false;
                    }
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
                    Rec(rows, prof, fps, "CAM-04", rep, vpOk04 && maxStep04 < 0.6f, false, p1.CameraCurrentDistance, 0f, PlayerViewportPos(), maxStep04, 0f, ref total, ref passed, ref totalClips);

                    // CAM-05: Orbit 360° while idle (MUST NOT rotate character body)
                    yield return SpawnCameraTest(prof, fps, true);
                    TeleportInArena(arena.OpenSpawn);
                    yield return null;
                    float bodyBefore05 = p1.BodyFacingYaw;
                    float yawBefore05 = p1.Yaw;
                    for (int s = 0; s < 24; s++)
                    {
                        InputSystem.QueueStateEvent(mouse, new MouseState { buttons = 2, delta = new Vector2(100f, 0f) });
                        yield return null;
                    }
                    InputSystem.QueueStateEvent(mouse, new MouseState { buttons = 0, delta = Vector2.zero }); yield return null;
                    float dYaw05 = Mathf.Abs(p1.Yaw - yawBefore05);
                    float bodyErr05 = Mathf.Abs(Mathf.DeltaAngle(p1.BodyFacingYaw, bodyBefore05));
                    Rec(rows, prof, fps, "CAM-05", rep, dYaw05 >= 360f && bodyErr05 <= 0.1f, false, p1.CameraCurrentDistance, 0f, PlayerViewportPos(), bodyErr05, dYaw05, ref total, ref passed, ref totalClips);

                    // CAM-06: Pitch limits (+65° down, -35° up)
                    yield return SpawnCameraTest(prof, fps, true);
                    TeleportInArena(arena.OpenSpawn);
                    yield return null;
                    for (int s = 0; s < 15; s++)
                    {
                        InputSystem.QueueStateEvent(mouse, new MouseState { buttons = 2, delta = new Vector2(0f, -80f) });
                        yield return null;
                    }
                    float maxDown = p1.Pitch;
                    for (int s = 0; s < 25; s++)
                    {
                        InputSystem.QueueStateEvent(mouse, new MouseState { buttons = 2, delta = new Vector2(0f, 80f) });
                        yield return null;
                    }
                    float maxUp = p1.Pitch;
                    InputSystem.QueueStateEvent(mouse, new MouseState { buttons = 0, delta = Vector2.zero }); yield return null;
                    bool ok06 = Mathf.Abs(maxDown - 65f) <= 0.1f && Mathf.Abs(maxUp - (-35f)) <= 0.1f;
                    Rec(rows, prof, fps, "CAM-06", rep, ok06, false, p1.CameraCurrentDistance, 0f, PlayerViewportPos(), 0f, maxDown - maxUp, ref total, ref passed, ref totalClips);

                    // CAM-07: Minimum zoom (clamps to 2.0 m)
                    yield return SpawnCameraTest(prof, fps, true);
                    TeleportInArena(arena.OpenSpawn);
                    yield return null;
                    for (int s = 0; s < 15; s++)
                    {
                        InputSystem.QueueStateEvent(mouse, new MouseState { scroll = new Vector2(0f, 120f) });
                        yield return null;
                    }
                    InputSystem.QueueStateEvent(mouse, new MouseState { scroll = Vector2.zero }); yield return null;
                    Rec(rows, prof, fps, "CAM-07", rep, Mathf.Abs(p1.CameraTargetDistance - 2.0f) <= 0.02f, false, p1.CameraTargetDistance, 0f, PlayerViewportPos(), 0f, 0f, ref total, ref passed, ref totalClips);

                    // CAM-08: Maximum zoom (clamps to 7.0 m)
                    yield return SpawnCameraTest(prof, fps, true);
                    TeleportInArena(arena.OpenSpawn);
                    yield return null;
                    for (int s = 0; s < 15; s++)
                    {
                        InputSystem.QueueStateEvent(mouse, new MouseState { scroll = new Vector2(0f, -120f) });
                        yield return null;
                    }
                    InputSystem.QueueStateEvent(mouse, new MouseState { scroll = Vector2.zero }); yield return null;
                    Rec(rows, prof, fps, "CAM-08", rep, Mathf.Abs(p1.CameraTargetDistance - 7.0f) <= 0.02f, false, p1.CameraTargetDistance, 0f, PlayerViewportPos(), 0f, 0f, ref total, ref passed, ref totalClips);

                    // CAM-09: Wall collision (no clipping, pulls closer than MinZoom)
                    yield return SpawnCameraTest(prof, fps, true);
                    TeleportInArena(arena.WallSpawn, 0f, 15f, 4.5f);
                    yield return null; yield return null;
                    bool clip09 = HasCameraClip();
                    bool ok09 = !clip09 && p1.CameraIsObstructed && p1.CameraCurrentDistance < 1.5f;
                    Rec(rows, prof, fps, "CAM-09", rep, ok09, clip09, p1.CameraCurrentDistance, 0f, PlayerViewportPos(), 0f, 0f, ref total, ref passed, ref totalClips);

                    // CAM-10: Corner collision (90° tight corner, Yaw = 45°)
                    yield return SpawnCameraTest(prof, fps, true);
                    TeleportInArena(arena.CornerSpawn, 45f, 15f, 4.5f);
                    yield return null; yield return null;
                    bool clip10 = HasCameraClip();
                    bool ok10 = !clip10 && p1.CameraIsObstructed && p1.CameraCurrentDistance < 2.2f;
                    Rec(rows, prof, fps, "CAM-10", rep, ok10, clip10, p1.CameraCurrentDistance, 0f, PlayerViewportPos(), 0f, 0f, ref total, ref passed, ref totalClips);

                    // CAM-11: Narrow corridor (Yaw = 70° looking across 1.8m corridor)
                    yield return SpawnCameraTest(prof, fps, true);
                    TeleportInArena(arena.CorridorSpawn, 70f, 10f, 4.5f);
                    yield return null; yield return null;
                    bool clip11 = HasCameraClip();
                    bool ok11 = !clip11 && p1.CameraIsObstructed && p1.CameraCurrentDistance < 1.5f;
                    Rec(rows, prof, fps, "CAM-11", rep, ok11, clip11, p1.CameraCurrentDistance, 0f, PlayerViewportPos(), 0f, 0f, ref total, ref passed, ref totalClips);

                    // CAM-12: Low ceiling (Pitch = 40° looking down so camera sits behind & above player under 2.2m ceiling)
                    yield return SpawnCameraTest(prof, fps, true);
                    TeleportInArena(arena.LowCeilingSpawn, 0f, 40f, 4.5f);
                    yield return null; yield return null;
                    bool clip12 = HasCameraClip();
                    bool ok12 = !clip12 && p1.CameraIsObstructed && camObj.transform.position.y < 2.2f && p1.CameraCurrentDistance < 2.0f;
                    Rec(rows, prof, fps, "CAM-12", rep, ok12, clip12, p1.CameraCurrentDistance, 0f, PlayerViewportPos(), 0f, camObj.transform.position.y, ref total, ref passed, ref totalClips);

                    // CAM-13: Collision recovery (start at wall, move clear, measure smooth recovery time)
                    yield return SpawnCameraTest(prof, fps, true);
                    TeleportInArena(arena.WallSpawn, 0f, 15f, 4.5f);
                    yield return null;
                    float distObs = p1.CameraCurrentDistance;
                    // Move player forward clear of wall (z = 26) without snapping camera
                    p1.Player.enabled = false; p1.Player.transform.position = new Vector3(400f, 0.08f, 26f); p1.Player.enabled = true;
                    yield return null;
                    float distFirstFrame = p1.CameraCurrentDistance;
                    float recMs = -1f;
                    for (int f = 1; f <= fps * 2; f++)
                    {
                        yield return null;
                        if (recMs < 0f && p1.CameraCurrentDistance >= 4.25f)
                            recMs = f * dt * 1000f;
                    }
                    // Smooth recovery: does NOT snap instantaneously on frame 1, and reaches >= 4.25m within 2s
                    bool ok13 = distObs < 1.5f && distFirstFrame < 4.2f && recMs > 0f && p1.CameraCurrentDistance >= 4.45f;
                    Rec(rows, prof, fps, "CAM-13", rep, ok13, false, p1.CameraCurrentDistance, recMs, PlayerViewportPos(), 0f, distObs, ref total, ref passed, ref totalClips);

                    // CAM-14: Jump ascent (damped vertical camera motion, player stays in frame)
                    yield return SpawnCameraTest(prof, fps, true);
                    TeleportInArena(arena.OpenSpawn);
                    yield return null;
                    float camY0 = camObj.transform.position.y;
                    float plY0 = p1.Player.transform.position.y;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space)); yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    float maxCamDy = 0f, maxPlDy = 0f; bool vpOk14 = true;
                    for (int f = 0; f < (int)(fps * 0.45f); f++)
                    {
                        yield return null;
                        maxCamDy = Mathf.Max(maxCamDy, camObj.transform.position.y - camY0);
                        maxPlDy = Mathf.Max(maxPlDy, p1.Player.transform.position.y - plY0);
                        if (!InComfortableViewport(PlayerViewportPos())) vpOk14 = false;
                    }
                    bool ok14 = maxPlDy > 0.9f && maxCamDy < maxPlDy * 0.75f && vpOk14;
                    Rec(rows, prof, fps, "CAM-14", rep, ok14, false, p1.CameraCurrentDistance, 0f, PlayerViewportPos(), maxCamDy, maxPlDy, ref total, ref passed, ref totalClips);

                    // CAM-15: Landing stability (no vertical camera jolt upon landing)
                    yield return SpawnCameraTest(prof, fps, true);
                    TeleportInArena(arena.OpenSpawn);
                    yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space)); yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    float prevCamY15 = camObj.transform.position.y;
                    float maxLandStepY = 0f; bool sawLand15 = false;
                    for (int f = 0; f < (int)(fps * 1.1f); f++)
                    {
                        yield return null;
                        float dy = Mathf.Abs(camObj.transform.position.y - prevCamY15);
                        prevCamY15 = camObj.transform.position.y;
                        if (p1.JustLanded) sawLand15 = true;
                        if (sawLand15) maxLandStepY = Mathf.Max(maxLandStepY, dy);
                    }
                    Rec(rows, prof, fps, "CAM-15", rep, sawLand15 && maxLandStepY <= 0.12f, false, p1.CameraCurrentDistance, 0f, PlayerViewportPos(), maxLandStepY, 0f, ref total, ref passed, ref totalClips);

                    // CAM-16: Respawn reset (Hulu Laren production world, walk into river -> immediate camera snap)
                    yield return SpawnCameraTest(prof, fps, false);
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                    int g16 = 0;
                    while (p1.Falls == 0 && g16++ < fps * 4) yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    float respawnPivotErr = Vector3.Distance(p1.OrbitCamera.SmoothedPivot, p1.Player.transform.position + Vector3.up * 1.35f);
                    Rec(rows, prof, fps, "CAM-16", rep, p1.Falls == 1 && respawnPivotErr <= 0.08f, false, p1.CameraCurrentDistance, 0f, PlayerViewportPos(), respawnPivotErr, 0f, ref total, ref passed, ref totalClips);

                    // CAM-17: Touch orbit + pinch-to-zoom (right area swipe + 2-finger pinch without rotating body)
                    yield return SpawnCameraTest(prof, fps, true);
                    TeleportInArena(arena.OpenSpawn);
                    yield return null;
                    float yaw17 = p1.Yaw; float body17 = p1.BodyFacingYaw; float dist17 = p1.CameraTargetDistance;
                    Vector2 r0 = new Vector2(Screen.width * 0.65f, Screen.height * 0.55f);
                    Vector2 r1 = r0 + new Vector2(120f, 0f);
                    BeginTouch(31, r0, queueEventOnly: true, screen: touchscreen); yield return null;
                    MoveTouch(31, r1, r0, queueEventOnly: true, screen: touchscreen); yield return null;
                    // Add second right finger for pinch-out (zoom in)
                    Vector2 p0 = new Vector2(Screen.width * 0.80f, Screen.height * 0.65f);
                    Vector2 p1Pos = p0 + new Vector2(60f, 40f);
                    BeginTouch(32, p0, queueEventOnly: true, screen: touchscreen); yield return null;
                    MoveTouch(32, p1Pos, p0, queueEventOnly: true, screen: touchscreen); yield return null;
                    EndTouch(32, p1Pos, queueEventOnly: true, screen: touchscreen);
                    EndTouch(31, r1, queueEventOnly: true, screen: touchscreen); yield return null;
                    bool ok17 = Mathf.Abs(p1.Yaw - yaw17) > 8f && p1.CameraTargetDistance < dist17 - 0.1f && Mathf.Abs(Mathf.DeltaAngle(p1.BodyFacingYaw, body17)) <= 0.1f && p1.RightTouchId == -1 && p1.PinchTouchId == -1;
                    Rec(rows, prof, fps, "CAM-17", rep, ok17, false, p1.CameraTargetDistance, 0f, PlayerViewportPos(), 0f, Mathf.Abs(p1.Yaw - yaw17), ref total, ref passed, ref totalClips);

                    // CAM-18: Move + orbit + jump simultaneous (3 fingers)
                    yield return SpawnCameraTest(prof, fps, true);
                    TeleportInArena(arena.OpenSpawn);
                    yield return null;
                    Vector3 pos18 = p1.Player.transform.position; float yaw18 = p1.Yaw;
                    Vector2 l0 = new Vector2(Screen.width * 0.2f, Screen.height * 0.4f);
                    Vector2 l1 = l0 + new Vector2(0f, Screen.height * 0.14f);
                    Vector2 cr0 = new Vector2(Screen.width * 0.62f, Screen.height * 0.55f);
                    Vector2 cr1 = cr0 + new Vector2(100f, 0f);
                    Vector2 jp = new Vector2(Screen.width * 0.88f, Screen.height * 0.12f);
                    BeginTouch(41, l0, queueEventOnly: true, screen: touchscreen);
                    BeginTouch(42, cr0, queueEventOnly: true, screen: touchscreen); yield return null;
                    MoveTouch(41, l1, l0, queueEventOnly: true, screen: touchscreen);
                    MoveTouch(42, cr1, cr0, queueEventOnly: true, screen: touchscreen);
                    BeginTouch(43, jp, queueEventOnly: true, screen: touchscreen); yield return null;
                    EndTouch(43, jp, queueEventOnly: true, screen: touchscreen);
                    for (int f = 0; f < fps / 3; f++) yield return null;
                    EndTouch(41, l1, queueEventOnly: true, screen: touchscreen);
                    EndTouch(42, cr1, cr0, queueEventOnly: true, screen: touchscreen); yield return null;
                    bool ok18 = Vector3.Distance(p1.Player.transform.position, pos18) > 0.4f && Mathf.Abs(p1.Yaw - yaw18) > 5f && p1.TotalJumps == 1 && p1.LeftTouchId == -1 && p1.RightTouchId == -1;
                    Rec(rows, prof, fps, "CAM-18", rep, ok18, false, p1.CameraCurrentDistance, 0f, PlayerViewportPos(), 0f, Mathf.Abs(p1.Yaw - yaw18), ref total, ref passed, ref totalClips);

                    // CAM-19: Focus loss recovery
                    yield return SpawnCameraTest(prof, fps, true);
                    TeleportInArena(arena.OpenSpawn);
                    yield return null;
                    BeginTouch(51, l0, queueEventOnly: true, screen: touchscreen);
                    BeginTouch(52, cr0, queueEventOnly: true, screen: touchscreen); yield return null;
                    FocusMethod.Invoke(p1, new object[] { false }); yield return null;
                    bool cleared19 = p1.LeftTouchId == -1 && p1.RightTouchId == -1 && p1.PinchTouchId == -1 && p1.Stick.sqrMagnitude < 0.0001f;
                    EndTouch(51, l0, queueEventOnly: true, screen: touchscreen);
                    EndTouch(52, cr0, queueEventOnly: true, screen: touchscreen); yield return null;
                    FocusMethod.Invoke(p1, new object[] { true }); yield return null;
                    float yawBeforeRec = p1.Yaw;
                    InputSystem.QueueStateEvent(mouse, new MouseState { buttons = 2, delta = new Vector2(50f, 0f) }); yield return null;
                    InputSystem.QueueStateEvent(mouse, new MouseState { buttons = 0, delta = Vector2.zero }); yield return null;
                    Rec(rows, prof, fps, "CAM-19", rep, cleared19 && Mathf.Abs(p1.Yaw - yawBeforeRec) > 2f, false, p1.CameraCurrentDistance, 0f, PlayerViewportPos(), 0f, Mathf.Abs(p1.Yaw - yawBeforeRec), ref total, ref passed, ref totalClips);

                    // CAM-20: Frame-rate consistency (measure exact follow lag at t=0.4s across 30/60/90 FPS)
                    yield return SpawnCameraTest(prof, fps, true);
                    TeleportInArena(arena.OpenSpawn);
                    yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                    int steps20 = Mathf.RoundToInt(0.40f * fps);
                    for (int f = 0; f < steps20; f++) yield return null;
                    float lagZ = p1.Player.transform.position.z - p1.OrbitCamera.SmoothedPivot.z;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
                    cam20Sum += lagZ;
                    // Individual trial passes if lag is physically bounded and non-negative
                    bool ok20 = lagZ >= 0f && lagZ <= 1.2f && InComfortableViewport(PlayerViewportPos());
                    Rec(rows, prof, fps, "CAM-20", rep, ok20, false, p1.CameraCurrentDistance, 0f, PlayerViewportPos(), 0f, lagZ, ref total, ref passed, ref totalClips);
                }

                cam20LagByFps[fps] = cam20Sum / 5f;
            }

            float minLag = Mathf.Min(cam20LagByFps[30], Mathf.Min(cam20LagByFps[60], cam20LagByFps[90]));
            float maxLag = Mathf.Max(cam20LagByFps[30], Mathf.Max(cam20LagByFps[60], cam20LagByFps[90]));
            float spread = maxLag - minLag;
            Debug.Log(string.Format(CultureInfo.InvariantCulture,
                "[RAVELDIS_P11_006] FPS_CONSISTENCY {0}: 30FPS_lag={1:F3}m | 60FPS_lag={2:F3}m | 90FPS_lag={3:F3}m | spread={4:F3}m",
                prof, cam20LagByFps[30], cam20LagByFps[60], cam20LagByFps[90], spread));
            Assert.LessOrEqual(spread, 0.08f, $"Cross-FPS camera follow spread too high for {prof}: {spread:F3}m");
        }

        File.WriteAllLines(outPath, rows);
        Debug.Log($"[RAVELDIS_P11_006] CAMERA_900 COMPLETE: PASS={passed}/{total} | Clips={totalClips} | CSV={outPath}");
        Assert.AreEqual(900, total);
        Assert.AreEqual(900, passed);
        Assert.AreEqual(0, totalClips);
    }

    private static void Rec(
        List<string> rows,
        CameraProfileType prof,
        int fps,
        string sc,
        int rep,
        bool ok,
        bool clipped,
        float dist,
        float recMs,
        Vector3 vp,
        float jitter,
        float extra,
        ref int total,
        ref int passed,
        ref int totalClips)
    {
        total++;
        if (ok) passed++;
        if (clipped) totalClips++;
        rows.Add(string.Format(CultureInfo.InvariantCulture,
            "{0},{1},{2},{3},{4},{5},{6:F3},{7:F1},{8:F3},{9:F3},{10:F4},{11:F3}",
            prof, fps, sc, rep, ok ? "PASS" : "FAIL", clipped ? 1 : 0, dist, recMs, vp.x, vp.y, jitter, extra));
    }
}
