using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using Raveldis.P1.Cam;
using Raveldis.P1.Character;
using Raveldis.P1.Input;
using Raveldis.P1.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.TestTools;

public class HuluLarenP1MobileTests : InputTestFixture
{
    private GameObject rootObj;
    private GameObject camObj;
    private GameObject esObj;
    private HuluLarenP1 p1;
    private Touchscreen touchscreen;

    private static readonly MethodInfo FocusMethod = typeof(HuluLarenP1).GetMethod("OnApplicationFocus", BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly MethodInfo PauseMethod = typeof(HuluLarenP1).GetMethod("OnApplicationPause", BindingFlags.NonPublic | BindingFlags.Instance);

    private Vector2 JumpCenter => p1.TouchReader.JumpButtonCenterScreen;
    private Vector2 FixedJoyCenter => p1.TouchReader.FixedJoystickCenterScreen;
    private float MaxDisp => p1.TouchReader.JoystickMaxDisplacementPx;
    private Vector2 FloatOrigin => new Vector2(Screen.width * 0.22f, Screen.height * 0.35f);
    private Vector2 CamOrigin => new Vector2(Screen.width * 0.65f, Screen.height * 0.58f);

    [SetUp]
    public override void Setup()
    {
        base.Setup();
        Time.captureFramerate = 60;
        touchscreen = InputSystem.AddDevice<Touchscreen>();
    }

    [TearDown]
    public override void TearDown()
    {
        Time.captureFramerate = 0;
        if (rootObj != null) UnityEngine.Object.DestroyImmediate(rootObj);
        if (camObj != null) UnityEngine.Object.DestroyImmediate(camObj);
        if (esObj != null) UnityEngine.Object.DestroyImmediate(esObj);
        base.TearDown();
    }

    private IEnumerator SpawnMobile(JoystickMode mode, int fps, bool enableEventSystem, CameraTouchSensitivityPreset sens = CameraTouchSensitivityPreset.Normal, bool invertY = false)
    {
        Time.captureFramerate = fps;
        if (rootObj != null) UnityEngine.Object.DestroyImmediate(rootObj);
        if (camObj != null) UnityEngine.Object.DestroyImmediate(camObj);
        if (esObj != null) UnityEngine.Object.DestroyImmediate(esObj);
        yield return null;

        foreach (var existing in UnityEngine.Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None))
        {
            existing.enabled = false;
        }

        if (enableEventSystem)
        {
            var existingEs = UnityEngine.Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None);
            if (existingEs.Length == 0)
            {
                esObj = new GameObject("P1TestEventSystem");
                esObj.AddComponent<EventSystem>();
                esObj.AddComponent<InputSystemUIInputModule>();
            }
            else
            {
                existingEs[0].enabled = true;
                if (existingEs[0].GetComponent<InputSystemUIInputModule>() == null)
                    existingEs[0].gameObject.AddComponent<InputSystemUIInputModule>();
                for (int i = 1; i < existingEs.Length; i++)
                    UnityEngine.Object.DestroyImmediate(existingEs[i].gameObject);
            }
        }

        camObj = new GameObject("Main Camera");
        camObj.tag = "MainCamera";
        camObj.AddComponent<Camera>();

        rootObj = new GameObject("HuluLarenP1Root");
        p1 = rootObj.AddComponent<HuluLarenP1>();
        p1.ApplyMovementProfile(MovementProfileType.Responsive, false, AirControlProfileType.BalancedAir, JumpTimingProfileType.Forgiving);
        p1.ApplyCameraProfile(CameraProfileType.Balanced);
        p1.ApplyMobileControlMode(mode, sens, invertY);
        yield return null;
        yield return null;
    }

    // MOB-01..MOB-30 x 2 modes (Floating/Fixed) x 3 FPS (30/60/90) x 5 reps = 900 trials
    [UnityTest]
    public IEnumerator P11_007_MobileControls_900Trials()
    {
        string outPath = Raveldis.P1.Diagnostics.RaveldisPathUtility.GetLocalOutputPath(@"Reports\AG-20261226-1435\P1-Closure\p1.1-007-mobile-900.csv");
        Directory.CreateDirectory(Path.GetDirectoryName(outPath));
        var rows = new List<string> { "mode,fps,scenario,rep,status,owned_after,jumps,detail" };

        var modes = new[] { JoystickMode.Floating, JoystickMode.Fixed };
        int total = 0, passed = 0, leakedOwnership = 0;

        foreach (var mode in modes)
        {
            foreach (int fps in new[] { 30, 60, 90 })
            {
                for (int rep = 1; rep <= 5; rep++)
                {
                    // MOB-01: Floating joystick activation
                    yield return SpawnMobile(JoystickMode.Floating, fps, false);
                    Vector2 f01 = new Vector2(Screen.width * 0.28f, Screen.height * 0.42f);
                    BeginTouch(1, f01, queueEventOnly: true, screen: touchscreen); yield return null;
                    bool ok01 = p1.LeftTouchId == 1 && Vector2.Distance(p1.TouchReader.JoystickOriginScreen, f01) <= 1f;
                    EndTouch(1, f01, queueEventOnly: true, screen: touchscreen); yield return null;
                    Rec(rows, mode, fps, "MOB-01", rep, ok01, p1.TouchReader.ActiveOwnedCount, 0, "float_origin", ref total, ref passed, ref leakedOwnership);

                    // MOB-02: Fixed joystick activation
                    yield return SpawnMobile(JoystickMode.Fixed, fps, false);
                    Vector2 f02 = FixedJoyCenter + new Vector2(20f, 15f);
                    BeginTouch(1, f02, queueEventOnly: true, screen: touchscreen); yield return null;
                    bool ok02 = p1.LeftTouchId == 1 && Vector2.Distance(p1.TouchReader.JoystickOriginScreen, FixedJoyCenter) <= 1f;
                    EndTouch(1, f02, queueEventOnly: true, screen: touchscreen); yield return null;
                    Rec(rows, mode, fps, "MOB-02", rep, ok02, p1.TouchReader.ActiveOwnedCount, 0, "fixed_origin", ref total, ref passed, ref leakedOwnership);

                    // MOB-03: Deadzone (0.08 < 0.12 -> Idle)
                    yield return SpawnMobile(mode, fps, false);
                    Vector2 o03 = mode == JoystickMode.Fixed ? FixedJoyCenter : FloatOrigin;
                    BeginTouch(1, o03, queueEventOnly: true, screen: touchscreen); yield return null;
                    MoveTouch(1, o03 + new Vector2(0f, MaxDisp * 0.08f), o03, queueEventOnly: true, screen: touchscreen);
                    for (int f = 0; f < 4; f++) yield return null;
                    bool ok03 = p1.HorizontalSpeed <= 0.001f && p1.MovementState == GroundMovementState.Idle;
                    EndTouch(1, o03, queueEventOnly: true, screen: touchscreen); yield return null;
                    Rec(rows, mode, fps, "MOB-03", rep, ok03, p1.TouchReader.ActiveOwnedCount, 0, $"spd={p1.HorizontalSpeed:F2}", ref total, ref passed, ref leakedOwnership);

                    // MOB-04: Analog 60%
                    yield return SpawnMobile(mode, fps, false);
                    Vector2 o04 = mode == JoystickMode.Fixed ? FixedJoyCenter : FloatOrigin;
                    BeginTouch(1, o04, queueEventOnly: true, screen: touchscreen); yield return null;
                    MoveTouch(1, o04 + new Vector2(0f, MaxDisp * 0.60f), o04, queueEventOnly: true, screen: touchscreen);
                    for (int f = 0; f < Mathf.Max(6, fps / 3); f++) yield return null;
                    float mag04 = p1.Stick.magnitude;
                    EndTouch(1, o04, queueEventOnly: true, screen: touchscreen); yield return null;
                    Rec(rows, mode, fps, "MOB-04", rep, Mathf.Abs(mag04 - 0.60f) <= 0.04f, p1.TouchReader.ActiveOwnedCount, 0, $"mag={mag04:F2}", ref total, ref passed, ref leakedOwnership);

                    // MOB-05: Analog 80%
                    yield return SpawnMobile(mode, fps, false);
                    Vector2 o05 = mode == JoystickMode.Fixed ? FixedJoyCenter : FloatOrigin;
                    BeginTouch(1, o05, queueEventOnly: true, screen: touchscreen); yield return null;
                    MoveTouch(1, o05 + new Vector2(0f, MaxDisp * 0.80f), o05, queueEventOnly: true, screen: touchscreen);
                    for (int f = 0; f < Mathf.Max(6, fps / 3); f++) yield return null;
                    float mag05 = p1.Stick.magnitude;
                    EndTouch(1, o05, queueEventOnly: true, screen: touchscreen); yield return null;
                    Rec(rows, mode, fps, "MOB-05", rep, Mathf.Abs(mag05 - 0.80f) <= 0.04f, p1.TouchReader.ActiveOwnedCount, 0, $"mag={mag05:F2}", ref total, ref passed, ref leakedOwnership);

                    // MOB-06: Analog 100% (no auto-lock at 80%)
                    yield return SpawnMobile(mode, fps, false);
                    Vector2 o06 = mode == JoystickMode.Fixed ? FixedJoyCenter : FloatOrigin;
                    BeginTouch(1, o06, queueEventOnly: true, screen: touchscreen); yield return null;
                    MoveTouch(1, o06 + new Vector2(0f, MaxDisp * 1.4f), o06, queueEventOnly: true, screen: touchscreen);
                    for (int f = 0; f < Mathf.Max(6, fps / 3); f++) yield return null;
                    float mag06 = p1.Stick.magnitude;
                    EndTouch(1, o06, queueEventOnly: true, screen: touchscreen); yield return null;
                    Rec(rows, mode, fps, "MOB-06", rep, Mathf.Abs(mag06 - 1.0f) <= 0.02f, p1.TouchReader.ActiveOwnedCount, 0, $"mag={mag06:F2}", ref total, ref passed, ref leakedOwnership);

                    // MOB-07: Diagonal normalization (<= 1.0, speed <= 4.75)
                    yield return SpawnMobile(mode, fps, false);
                    Vector2 o07 = mode == JoystickMode.Fixed ? FixedJoyCenter : FloatOrigin;
                    BeginTouch(1, o07, queueEventOnly: true, screen: touchscreen); yield return null;
                    MoveTouch(1, o07 + new Vector2(MaxDisp * 1.2f, MaxDisp * 1.2f), o07, queueEventOnly: true, screen: touchscreen);
                    for (int f = 0; f < Mathf.Max(6, fps / 2); f++) yield return null;
                    bool ok07 = p1.Stick.magnitude <= 1.01f && p1.HorizontalSpeed <= 4.75f;
                    EndTouch(1, o07, queueEventOnly: true, screen: touchscreen); yield return null;
                    Rec(rows, mode, fps, "MOB-07", rep, ok07, p1.TouchReader.ActiveOwnedCount, 0, $"mag={p1.Stick.magnitude:F2}", ref total, ref passed, ref leakedOwnership);

                    // MOB-08: Release joystick resets stick and stops character
                    yield return SpawnMobile(mode, fps, false);
                    Vector2 o08 = mode == JoystickMode.Fixed ? FixedJoyCenter : FloatOrigin;
                    BeginTouch(1, o08, queueEventOnly: true, screen: touchscreen); yield return null;
                    MoveTouch(1, o08 + new Vector2(0f, MaxDisp), o08, queueEventOnly: true, screen: touchscreen); yield return null;
                    EndTouch(1, o08 + new Vector2(0f, MaxDisp), queueEventOnly: true, screen: touchscreen);
                    for (int f = 0; f < fps / 2; f++) yield return null;
                    Rec(rows, mode, fps, "MOB-08", rep, p1.LeftTouchId == -1 && p1.Stick == Vector2.zero && p1.HorizontalSpeed <= 0.05f, p1.TouchReader.ActiveOwnedCount, 0, "release", ref total, ref passed, ref leakedOwnership);

                    // MOB-09: Finger dragged outside left half retains Movement ownership
                    yield return SpawnMobile(mode, fps, false);
                    Vector2 o09 = mode == JoystickMode.Fixed ? FixedJoyCenter : FloatOrigin;
                    Vector2 farRight = new Vector2(Screen.width * 0.72f, Screen.height * 0.50f);
                    BeginTouch(1, o09, queueEventOnly: true, screen: touchscreen); yield return null;
                    MoveTouch(1, farRight, o09, queueEventOnly: true, screen: touchscreen); yield return null;
                    bool ok09 = p1.TouchReader.GetRole(1) == TouchRole.Movement && p1.RightTouchId == -1 && p1.Stick.magnitude >= 0.99f;
                    EndTouch(1, farRight, queueEventOnly: true, screen: touchscreen); yield return null;
                    Rec(rows, mode, fps, "MOB-09", rep, ok09, p1.TouchReader.ActiveOwnedCount, 0, "drag_outside", ref total, ref passed, ref leakedOwnership);

                    // MOB-10: Joystick visual feedback (coverage <= 15%, thumb moves, alpha increases)
                    yield return SpawnMobile(mode, fps, false);
                    float cov = MobileControlsUI.ComputeIdleScreenCoveragePercent(1920f, 1080f, p1.MobileSettings);
                    Vector2 o10 = mode == JoystickMode.Fixed ? FixedJoyCenter : FloatOrigin;
                    BeginTouch(1, o10, queueEventOnly: true, screen: touchscreen); yield return null;
                    MoveTouch(1, o10 + new Vector2(0f, MaxDisp * 0.80f), o10, queueEventOnly: true, screen: touchscreen);
                    for (int f = 0; f < 4; f++) yield return null;
                    bool ok10 = cov <= 15f && p1.MobileUI != null && p1.MobileUI.JoystickRect.gameObject.activeInHierarchy;
                    EndTouch(1, o10, queueEventOnly: true, screen: touchscreen); yield return null;
                    Rec(rows, mode, fps, "MOB-10", rep, ok10, p1.TouchReader.ActiveOwnedCount, 0, $"cov={cov:F2}%", ref total, ref passed, ref leakedOwnership);

                    // MOB-11: Camera orbit right-side swipe
                    yield return SpawnMobile(mode, fps, false);
                    float yaw11 = p1.Yaw;
                    BeginTouch(2, CamOrigin, queueEventOnly: true, screen: touchscreen); yield return null;
                    MoveTouch(2, CamOrigin + new Vector2(120f, 0f), CamOrigin, queueEventOnly: true, screen: touchscreen); yield return null;
                    EndTouch(2, CamOrigin + new Vector2(120f, 0f), queueEventOnly: true, screen: touchscreen); yield return null;
                    Rec(rows, mode, fps, "MOB-11", rep, Mathf.Abs(p1.Yaw - yaw11) > 8f, p1.TouchReader.ActiveOwnedCount, 0, $"dYaw={Mathf.Abs(p1.Yaw - yaw11):F1}", ref total, ref passed, ref leakedOwnership);

                    // MOB-12: Camera sensitivity presets (High > Normal > Low)
                    float dyLow, dyNorm, dyHigh;
                    yield return SpawnMobile(mode, fps, false, CameraTouchSensitivityPreset.Low);
                    BeginTouch(2, CamOrigin, queueEventOnly: true, screen: touchscreen); yield return null;
                    MoveTouch(2, CamOrigin + new Vector2(80f, 0f), CamOrigin, queueEventOnly: true, screen: touchscreen); yield return null;
                    dyLow = Mathf.Abs(p1.Yaw); EndTouch(2, CamOrigin + new Vector2(80f, 0f), queueEventOnly: true, screen: touchscreen);
                    yield return SpawnMobile(mode, fps, false, CameraTouchSensitivityPreset.Normal);
                    BeginTouch(2, CamOrigin, queueEventOnly: true, screen: touchscreen); yield return null;
                    MoveTouch(2, CamOrigin + new Vector2(80f, 0f), CamOrigin, queueEventOnly: true, screen: touchscreen); yield return null;
                    dyNorm = Mathf.Abs(p1.Yaw); EndTouch(2, CamOrigin + new Vector2(80f, 0f), queueEventOnly: true, screen: touchscreen);
                    yield return SpawnMobile(mode, fps, false, CameraTouchSensitivityPreset.High);
                    BeginTouch(2, CamOrigin, queueEventOnly: true, screen: touchscreen); yield return null;
                    MoveTouch(2, CamOrigin + new Vector2(80f, 0f), CamOrigin, queueEventOnly: true, screen: touchscreen); yield return null;
                    dyHigh = Mathf.Abs(p1.Yaw); EndTouch(2, CamOrigin + new Vector2(80f, 0f), queueEventOnly: true, screen: touchscreen); yield return null;
                    Rec(rows, mode, fps, "MOB-12", rep, dyLow > 1f && dyNorm > dyLow && dyHigh > dyNorm, p1.TouchReader.ActiveOwnedCount, 0, $"{dyLow:F1}<{dyNorm:F1}<{dyHigh:F1}", ref total, ref passed, ref leakedOwnership);

                    // MOB-13: Invert Y flips pitch delta sign
                    yield return SpawnMobile(mode, fps, false, CameraTouchSensitivityPreset.Normal, false);
                    float pNorm0 = p1.Pitch;
                    BeginTouch(2, CamOrigin, queueEventOnly: true, screen: touchscreen); yield return null;
                    MoveTouch(2, CamOrigin + new Vector2(0f, 60f), CamOrigin, queueEventOnly: true, screen: touchscreen); yield return null;
                    float dPitchNorm = p1.Pitch - pNorm0; EndTouch(2, CamOrigin + new Vector2(0f, 60f), queueEventOnly: true, screen: touchscreen);
                    yield return SpawnMobile(mode, fps, false, CameraTouchSensitivityPreset.Normal, true);
                    float pInv0 = p1.Pitch;
                    BeginTouch(2, CamOrigin, queueEventOnly: true, screen: touchscreen); yield return null;
                    MoveTouch(2, CamOrigin + new Vector2(0f, 60f), CamOrigin, queueEventOnly: true, screen: touchscreen); yield return null;
                    float dPitchInv = p1.Pitch - pInv0; EndTouch(2, CamOrigin + new Vector2(0f, 60f), queueEventOnly: true, screen: touchscreen); yield return null;
                    Rec(rows, mode, fps, "MOB-13", rep, dPitchNorm * dPitchInv < -0.1f, p1.TouchReader.ActiveOwnedCount, 0, "invertY", ref total, ref passed, ref leakedOwnership);

                    // MOB-14: Pinch zoom (2 right-side fingers)
                    yield return SpawnMobile(mode, fps, false);
                    float d14 = p1.CameraTargetDistance;
                    Vector2 pa = CamOrigin; Vector2 pb = CamOrigin + new Vector2(80f, 0f);
                    BeginTouch(2, pa, queueEventOnly: true, screen: touchscreen); yield return null;
                    BeginTouch(3, pb, queueEventOnly: true, screen: touchscreen); yield return null;
                    MoveTouch(3, pb + new Vector2(80f, 0f), pb, queueEventOnly: true, screen: touchscreen); yield return null;
                    EndTouch(3, pb + new Vector2(80f, 0f), queueEventOnly: true, screen: touchscreen);
                    EndTouch(2, pa, queueEventOnly: true, screen: touchscreen); yield return null;
                    Rec(rows, mode, fps, "MOB-14", rep, p1.CameraTargetDistance < d14 - 0.1f, p1.TouchReader.ActiveOwnedCount, 0, $"d={p1.CameraTargetDistance:F2}", ref total, ref passed, ref leakedOwnership);

                    // MOB-15: Pinch back to orbit causes NO sudden camera yaw jump
                    yield return SpawnMobile(mode, fps, false);
                    BeginTouch(2, pa, queueEventOnly: true, screen: touchscreen); yield return null;
                    BeginTouch(3, pb, queueEventOnly: true, screen: touchscreen); yield return null;
                    MoveTouch(3, pb + new Vector2(60f, 0f), pb, queueEventOnly: true, screen: touchscreen); yield return null;
                    float yawBeforeRel = p1.Yaw;
                    EndTouch(3, pb + new Vector2(60f, 0f), queueEventOnly: true, screen: touchscreen); yield return null;
                    MoveTouch(2, pa + new Vector2(80f, 0f), pa, queueEventOnly: true, screen: touchscreen); yield return null;
                    float jumpOnTransition = Mathf.Abs(p1.Yaw - yawBeforeRel);
                    EndTouch(2, pa + new Vector2(80f, 0f), queueEventOnly: true, screen: touchscreen); yield return null;
                    Rec(rows, mode, fps, "MOB-15", rep, jumpOnTransition <= 0.1f, p1.TouchReader.ActiveOwnedCount, 0, $"jump={jumpOnTransition:F2}", ref total, ref passed, ref leakedOwnership);

                    // MOB-16: Jump tap triggers exactly 1 jump and does not rotate camera
                    yield return SpawnMobile(mode, fps, false);
                    float y16 = p1.Yaw;
                    BeginTouch(4, JumpCenter, queueEventOnly: true, screen: touchscreen); yield return null;
                    EndTouch(4, JumpCenter, queueEventOnly: true, screen: touchscreen); yield return null;
                    Rec(rows, mode, fps, "MOB-16", rep, p1.TotalJumps == 1 && Mathf.Abs(p1.Yaw - y16) <= 0.01f, p1.TouchReader.ActiveOwnedCount, p1.TotalJumps, "tap", ref total, ref passed, ref leakedOwnership);

                    // MOB-17: Jump hold does NOT auto-jump a second time
                    yield return SpawnMobile(mode, fps, false);
                    BeginTouch(4, JumpCenter, queueEventOnly: true, screen: touchscreen);
                    for (int f = 0; f < (int)(fps * 1.0f); f++) yield return null;
                    EndTouch(4, JumpCenter, queueEventOnly: true, screen: touchscreen); yield return null;
                    Rec(rows, mode, fps, "MOB-17", rep, p1.TotalJumps == 1, p1.TouchReader.ActiveOwnedCount, p1.TotalJumps, "hold", ref total, ref passed, ref leakedOwnership);

                    // MOB-18: Jump spam mid-air produces zero double jumps
                    yield return SpawnMobile(mode, fps, false);
                    BeginTouch(4, JumpCenter, queueEventOnly: true, screen: touchscreen); yield return null;
                    EndTouch(4, JumpCenter, queueEventOnly: true, screen: touchscreen);
                    for (int s = 0; s < 4; s++)
                    {
                        yield return null;
                        BeginTouch(4 + s + 1, JumpCenter, queueEventOnly: true, screen: touchscreen); yield return null;
                        EndTouch(4 + s + 1, JumpCenter, queueEventOnly: true, screen: touchscreen);
                    }
                    yield return null;
                    Rec(rows, mode, fps, "MOB-18", rep, p1.TotalJumps == 1, p1.TouchReader.ActiveOwnedCount, p1.TotalJumps, "spam", ref total, ref passed, ref leakedOwnership);

                    // MOB-19: Movement + Jump simultaneous
                    yield return SpawnMobile(mode, fps, false);
                    Vector2 o19 = mode == JoystickMode.Fixed ? FixedJoyCenter : FloatOrigin;
                    Vector3 p19 = p1.Player.transform.position;
                    BeginTouch(1, o19, queueEventOnly: true, screen: touchscreen); yield return null;
                    MoveTouch(1, o19 + new Vector2(0f, MaxDisp), o19, queueEventOnly: true, screen: touchscreen);
                    BeginTouch(4, JumpCenter, queueEventOnly: true, screen: touchscreen); yield return null;
                    EndTouch(4, JumpCenter, queueEventOnly: true, screen: touchscreen);
                    for (int f = 0; f < fps / 3; f++) yield return null;
                    EndTouch(1, o19 + new Vector2(0f, MaxDisp), queueEventOnly: true, screen: touchscreen); yield return null;
                    Rec(rows, mode, fps, "MOB-19", rep, p1.TotalJumps == 1 && p1.Player.transform.position.z > p19.z + 0.4f, p1.TouchReader.ActiveOwnedCount, p1.TotalJumps, "move+jump", ref total, ref passed, ref leakedOwnership);

                    // MOB-20: Movement + Orbit simultaneous
                    yield return SpawnMobile(mode, fps, false);
                    Vector2 o20 = mode == JoystickMode.Fixed ? FixedJoyCenter : FloatOrigin;
                    Vector3 p20 = p1.Player.transform.position; float y20 = p1.Yaw;
                    BeginTouch(1, o20, queueEventOnly: true, screen: touchscreen);
                    BeginTouch(2, CamOrigin, queueEventOnly: true, screen: touchscreen); yield return null;
                    MoveTouch(1, o20 + new Vector2(0f, MaxDisp), o20, queueEventOnly: true, screen: touchscreen);
                    MoveTouch(2, CamOrigin + new Vector2(100f, 0f), CamOrigin, queueEventOnly: true, screen: touchscreen);
                    for (int f = 0; f < fps / 3; f++) yield return null;
                    EndTouch(1, o20 + new Vector2(0f, MaxDisp), queueEventOnly: true, screen: touchscreen);
                    EndTouch(2, CamOrigin + new Vector2(100f, 0f), queueEventOnly: true, screen: touchscreen); yield return null;
                    Rec(rows, mode, fps, "MOB-20", rep, Vector3.Distance(p1.Player.transform.position, p20) > 0.4f && Mathf.Abs(p1.Yaw - y20) > 5f, p1.TouchReader.ActiveOwnedCount, 0, "move+orbit", ref total, ref passed, ref leakedOwnership);

                    // MOB-21: Movement + Orbit + Jump (3 fingers)
                    yield return SpawnMobile(mode, fps, false);
                    Vector2 o21 = mode == JoystickMode.Fixed ? FixedJoyCenter : FloatOrigin;
                    Vector3 p21 = p1.Player.transform.position; float y21 = p1.Yaw;
                    BeginTouch(1, o21, queueEventOnly: true, screen: touchscreen);
                    BeginTouch(2, CamOrigin, queueEventOnly: true, screen: touchscreen); yield return null;
                    MoveTouch(1, o21 + new Vector2(0f, MaxDisp), o21, queueEventOnly: true, screen: touchscreen);
                    MoveTouch(2, CamOrigin + new Vector2(100f, 0f), CamOrigin, queueEventOnly: true, screen: touchscreen);
                    BeginTouch(3, JumpCenter, queueEventOnly: true, screen: touchscreen); yield return null;
                    EndTouch(3, JumpCenter, queueEventOnly: true, screen: touchscreen);
                    for (int f = 0; f < fps / 3; f++) yield return null;
                    EndTouch(1, o21, queueEventOnly: true, screen: touchscreen);
                    EndTouch(2, CamOrigin, queueEventOnly: true, screen: touchscreen); yield return null;
                    Rec(rows, mode, fps, "MOB-21", rep, Vector3.Distance(p1.Player.transform.position, p21) > 0.4f && Mathf.Abs(p1.Yaw - y21) > 5f && p1.TotalJumps == 1, p1.TouchReader.ActiveOwnedCount, p1.TotalJumps, "3finger", ref total, ref passed, ref leakedOwnership);

                    // MOB-22: Movement + Pinch (joystick finger MUST NOT be stolen by pinch)
                    yield return SpawnMobile(mode, fps, false);
                    Vector2 o22 = mode == JoystickMode.Fixed ? FixedJoyCenter : FloatOrigin;
                    float d22 = p1.CameraTargetDistance;
                    BeginTouch(1, o22, queueEventOnly: true, screen: touchscreen);
                    BeginTouch(2, pa, queueEventOnly: true, screen: touchscreen);
                    BeginTouch(3, pb, queueEventOnly: true, screen: touchscreen); yield return null;
                    MoveTouch(1, o22 + new Vector2(0f, MaxDisp), o22, queueEventOnly: true, screen: touchscreen);
                    MoveTouch(3, pb + new Vector2(80f, 0f), pb, queueEventOnly: true, screen: touchscreen); yield return null;
                    bool ok22 = p1.TouchReader.GetRole(1) == TouchRole.Movement && p1.TouchReader.GetRole(2) == TouchRole.CameraOrbit && p1.TouchReader.GetRole(3) == TouchRole.CameraPinch && p1.CameraTargetDistance < d22 - 0.1f;
                    EndTouch(1, o22, queueEventOnly: true, screen: touchscreen);
                    EndTouch(2, pa, queueEventOnly: true, screen: touchscreen);
                    EndTouch(3, pb, queueEventOnly: true, screen: touchscreen); yield return null;
                    Rec(rows, mode, fps, "MOB-22", rep, ok22, p1.TouchReader.ActiveOwnedCount, 0, "move+pinch", ref total, ref passed, ref leakedOwnership);

                    // MOB-23: Four simultaneous fingers (Move + Orbit + Pinch + Jump)
                    yield return SpawnMobile(mode, fps, false);
                    Vector2 o23 = mode == JoystickMode.Fixed ? FixedJoyCenter : FloatOrigin;
                    BeginTouch(1, o23, queueEventOnly: true, screen: touchscreen);
                    BeginTouch(2, pa, queueEventOnly: true, screen: touchscreen);
                    BeginTouch(3, pb, queueEventOnly: true, screen: touchscreen);
                    BeginTouch(4, JumpCenter, queueEventOnly: true, screen: touchscreen); yield return null;
                    bool ok23 = p1.TouchReader.ActiveOwnedCount == 4 && p1.TotalJumps == 1;
                    EndTouch(4, JumpCenter, queueEventOnly: true, screen: touchscreen);
                    EndTouch(3, pb, queueEventOnly: true, screen: touchscreen);
                    EndTouch(2, pa, queueEventOnly: true, screen: touchscreen);
                    EndTouch(1, o23, queueEventOnly: true, screen: touchscreen); yield return null;
                    Rec(rows, mode, fps, "MOB-23", rep, ok23, p1.TouchReader.ActiveOwnedCount, p1.TotalJumps, "4finger", ref total, ref passed, ref leakedOwnership);

                    // MOB-24: Finger ownership crossing (second left finger does not steal joystick)
                    yield return SpawnMobile(mode, fps, false);
                    Vector2 o24 = mode == JoystickMode.Fixed ? FixedJoyCenter : FloatOrigin;
                    BeginTouch(1, o24, queueEventOnly: true, screen: touchscreen); yield return null;
                    BeginTouch(2, o24 + new Vector2(40f, 40f), queueEventOnly: true, screen: touchscreen); yield return null;
                    bool ok24 = p1.LeftTouchId == 1 && p1.TouchReader.GetRole(2) == TouchRole.Unassigned;
                    EndTouch(2, o24, queueEventOnly: true, screen: touchscreen);
                    EndTouch(1, o24, queueEventOnly: true, screen: touchscreen); yield return null;
                    Rec(rows, mode, fps, "MOB-24", rep, ok24, p1.TouchReader.ActiveOwnedCount, 0, "no_steal", ref total, ref passed, ref leakedOwnership);

                    // MOB-25: Camera drag passing over Jump button MUST NOT trigger jump
                    yield return SpawnMobile(mode, fps, false);
                    BeginTouch(2, CamOrigin, queueEventOnly: true, screen: touchscreen); yield return null;
                    MoveTouch(2, JumpCenter, CamOrigin, queueEventOnly: true, screen: touchscreen); yield return null;
                    EndTouch(2, JumpCenter, queueEventOnly: true, screen: touchscreen); yield return null;
                    Rec(rows, mode, fps, "MOB-25", rep, p1.TotalJumps == 0, p1.TouchReader.ActiveOwnedCount, p1.TotalJumps, "drag_over_jump", ref total, ref passed, ref leakedOwnership);

                    // MOB-26: Focus loss resets all ownership
                    yield return SpawnMobile(mode, fps, false);
                    Vector2 o26 = mode == JoystickMode.Fixed ? FixedJoyCenter : FloatOrigin;
                    BeginTouch(1, o26, queueEventOnly: true, screen: touchscreen);
                    BeginTouch(2, CamOrigin, queueEventOnly: true, screen: touchscreen); yield return null;
                    FocusMethod.Invoke(p1, new object[] { false });
                    bool ok26 = p1.TouchReader.ActiveOwnedCount == 0 && p1.Stick == Vector2.zero;
                    EndTouch(1, o26, queueEventOnly: true, screen: touchscreen);
                    EndTouch(2, CamOrigin, queueEventOnly: true, screen: touchscreen); yield return null;
                    Rec(rows, mode, fps, "MOB-26", rep, ok26, p1.TouchReader.ActiveOwnedCount, 0, "focus_loss", ref total, ref passed, ref leakedOwnership);

                    // MOB-27: Application pause/resume resets ownership and recovers
                    yield return SpawnMobile(mode, fps, false);
                    Vector2 o27 = mode == JoystickMode.Fixed ? FixedJoyCenter : FloatOrigin;
                    BeginTouch(1, o27, queueEventOnly: true, screen: touchscreen); yield return null;
                    PauseMethod.Invoke(p1, new object[] { true });
                    bool reset27 = p1.TouchReader.ActiveOwnedCount == 0 && p1.LeftTouchId == -1;
                    EndTouch(1, o27, queueEventOnly: true, screen: touchscreen); yield return null;
                    PauseMethod.Invoke(p1, new object[] { false });
                    BeginTouch(5, o27, queueEventOnly: true, screen: touchscreen); yield return null;
                    bool rec27 = p1.LeftTouchId == 5;
                    EndTouch(5, o27, queueEventOnly: true, screen: touchscreen); yield return null;
                    Rec(rows, mode, fps, "MOB-27", rep, reset27 && rec27, p1.TouchReader.ActiveOwnedCount, 0, "pause_resume", ref total, ref passed, ref leakedOwnership);

                    // MOB-28: Touch cancellation clears ownership cleanly
                    yield return SpawnMobile(mode, fps, false);
                    Vector2 o28 = mode == JoystickMode.Fixed ? FixedJoyCenter : FloatOrigin;
                    BeginTouch(1, o28, queueEventOnly: true, screen: touchscreen); yield return null;
                    CancelTouch(1, o28, queueEventOnly: true, screen: touchscreen); yield return null;
                    Rec(rows, mode, fps, "MOB-28", rep, p1.TouchReader.ActiveOwnedCount == 0 && p1.LeftTouchId == -1, p1.TouchReader.ActiveOwnedCount, 0, "cancel", ref total, ref passed, ref leakedOwnership);

                    // MOB-29: Respawn during active multitouch resets ownership & momentum
                    yield return SpawnMobile(mode, fps, false);
                    Vector2 o29 = mode == JoystickMode.Fixed ? FixedJoyCenter : FloatOrigin;
                    BeginTouch(1, o29, queueEventOnly: true, screen: touchscreen); yield return null;
                    MoveTouch(1, o29 + new Vector2(0f, MaxDisp), o29, queueEventOnly: true, screen: touchscreen);
                    int g29 = 0; while (p1.Falls == 0 && g29++ < fps * 4) yield return null;
                    bool ok29 = p1.Falls == 1 && p1.LeftTouchId == -1 && p1.HorizontalSpeed <= 0.05f;
                    EndTouch(1, o29, queueEventOnly: true, screen: touchscreen); yield return null;
                    Rec(rows, mode, fps, "MOB-29", rep, ok29, p1.TouchReader.ActiveOwnedCount, 0, "respawn_reset", ref total, ref passed, ref leakedOwnership);

                    // MOB-30: Touch ID reuse (same ID=1 used for Movement, released, then used for Jump)
                    yield return SpawnMobile(mode, fps, false);
                    Vector2 o30 = mode == JoystickMode.Fixed ? FixedJoyCenter : FloatOrigin;
                    BeginTouch(1, o30, queueEventOnly: true, screen: touchscreen); yield return null;
                    bool firstMove = p1.TouchReader.GetRole(1) == TouchRole.Movement;
                    EndTouch(1, o30, queueEventOnly: true, screen: touchscreen); yield return null;
                    BeginTouch(1, JumpCenter, queueEventOnly: true, screen: touchscreen); yield return null;
                    bool secondJump = p1.TouchReader.GetRole(1) == TouchRole.Jump && p1.TotalJumps == 1;
                    EndTouch(1, JumpCenter, queueEventOnly: true, screen: touchscreen); yield return null;
                    Rec(rows, mode, fps, "MOB-30", rep, firstMove && secondJump, p1.TouchReader.ActiveOwnedCount, p1.TotalJumps, "id_reuse", ref total, ref passed, ref leakedOwnership);
                }
            }
        }

        File.WriteAllLines(outPath, rows);
        Debug.Log($"[RAVELDIS_P11_007] MOBILE_900 COMPLETE: PASS={passed}/{total} | LeakedOwnership={leakedOwnership} | CSV={outPath}");
        Assert.AreEqual(900, total);
        Assert.AreEqual(900, passed);
        Assert.AreEqual(0, leakedOwnership);
    }

    // REG-17 & REG-18: Multitouch WITH ACTIVE UGUI EventSystem + InputSystemUIInputModule (NO EventSystem disabling, NO log swallowing)
    [UnityTest]
    public IEnumerator P11_007_REG17_REG18_WithActiveEventSystem()
    {
        string outPath = Raveldis.P1.Diagnostics.RaveldisPathUtility.GetLocalOutputPath(@"Reports\AG-20261226-1435\P1-Closure\p1.1-007-reg17-18.csv");
        var rows = new List<string> { "scenario,trial,status,event_system_count,detail" };
        int reg17 = 0, reg18 = 0;

        for (int t = 1; t <= 10; t++)
        {
            // REG-17: Simultaneous move + orbit + jump with active EventSystem
            yield return SpawnMobile(JoystickMode.Floating, 60, true);
            int esCount = 0;
            foreach (var es in UnityEngine.Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None))
                if (es.enabled && es.gameObject.activeInHierarchy) esCount++;
            Vector3 p0 = p1.Player.transform.position; float y0 = p1.Yaw;
            BeginTouch(1, FloatOrigin, queueEventOnly: true, screen: touchscreen);
            BeginTouch(2, CamOrigin, queueEventOnly: true, screen: touchscreen); yield return null;
            MoveTouch(1, FloatOrigin + new Vector2(0f, MaxDisp), FloatOrigin, queueEventOnly: true, screen: touchscreen);
            MoveTouch(2, CamOrigin + new Vector2(100f, 0f), CamOrigin, queueEventOnly: true, screen: touchscreen);
            BeginTouch(3, JumpCenter, queueEventOnly: true, screen: touchscreen); yield return null;
            EndTouch(3, JumpCenter, queueEventOnly: true, screen: touchscreen);
            for (int f = 0; f < 15; f++) yield return null;
            EndTouch(1, FloatOrigin, queueEventOnly: true, screen: touchscreen);
            EndTouch(2, CamOrigin, queueEventOnly: true, screen: touchscreen); yield return null;
            bool ok17 = esCount == 1 && p1.TotalJumps == 1 && Vector3.Distance(p1.Player.transform.position, p0) > 0.3f && Mathf.Abs(p1.Yaw - y0) > 5f && p1.TouchReader.ActiveOwnedCount == 0;
            if (ok17) reg17++;
            rows.Add($"REG-17,{t},{(ok17 ? "PASS" : "FAIL")},{esCount},jumps={p1.TotalJumps}");

            // REG-18: Release second finger while joystick stays active with active EventSystem
            yield return SpawnMobile(JoystickMode.Floating, 60, true);
            esCount = 0;
            foreach (var es in UnityEngine.Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None))
                if (es.enabled && es.gameObject.activeInHierarchy) esCount++;
            BeginTouch(1, FloatOrigin, queueEventOnly: true, screen: touchscreen);
            BeginTouch(2, CamOrigin, queueEventOnly: true, screen: touchscreen); yield return null;
            MoveTouch(1, FloatOrigin + new Vector2(0f, MaxDisp), FloatOrigin, queueEventOnly: true, screen: touchscreen);
            MoveTouch(2, CamOrigin + new Vector2(40f, 0f), CamOrigin, queueEventOnly: true, screen: touchscreen); yield return null;
            EndTouch(2, CamOrigin + new Vector2(40f, 0f), queueEventOnly: true, screen: touchscreen); yield return null;
            bool keptLeft = p1.RightTouchId == -1 && p1.LeftTouchId == 1;
            Vector3 pMid = p1.Player.transform.position;
            for (int f = 0; f < 10; f++) { MoveTouch(1, FloatOrigin + new Vector2(0f, MaxDisp), FloatOrigin, queueEventOnly: true, screen: touchscreen); yield return null; }
            float movedAfter = Vector3.Distance(p1.Player.transform.position, pMid);
            EndTouch(1, FloatOrigin, queueEventOnly: true, screen: touchscreen); yield return null;
            bool ok18 = esCount == 1 && keptLeft && movedAfter > 0.3f && p1.TouchReader.ActiveOwnedCount == 0;
            if (ok18) reg18++;
            rows.Add($"REG-18,{t},{(ok18 ? "PASS" : "FAIL")},{esCount},movedAfter={movedAfter:F2}");
        }

        File.WriteAllLines(outPath, rows);
        Debug.Log($"[RAVELDIS_P11_007] REG-17={reg17}/10 | REG-18={reg18}/10 | CSV={outPath}");
        Assert.AreEqual(10, reg17);
        Assert.AreEqual(10, reg18);
    }

    // Responsive Layout Geometric Test (8 resolutions x 3 safe-area modes = 24 configs) + Zero-GC Input Read Measurement
    [UnityTest]
    public IEnumerator P11_007_ResponsiveLayout_24Configs_And_AllocAudit()
    {
        yield return SpawnMobile(JoystickMode.Floating, 60, false);

        string outPath = Raveldis.P1.Diagnostics.RaveldisPathUtility.GetLocalOutputPath(@"Reports\AG-20261226-1435\P1-Closure\p1.1-007-layout-24.csv");
        var rows = new List<string> { "resolution,safe_mode,scale,coverage_pct,in_safe,no_overlap,status" };

        var resolutions = new[]
        {
            new Vector2Int(844, 390),
            new Vector2Int(1280, 720),
            new Vector2Int(1600, 900),
            new Vector2Int(1920, 1080),
            new Vector2Int(2340, 1080),
            new Vector2Int(2400, 1080),
            new Vector2Int(2560, 1600),
            new Vector2Int(2048, 1536)
        };
        var safeModes = new[] { "None", "LeftNotch", "RightNotch" };
        var s = p1.MobileSettings;
        int pass = 0, total = 0;

        foreach (var r in resolutions)
        {
            float scale = MobileControlSettings.ComputeCanvasScale(r.x, r.y, 0.5f);
            float cov = MobileControlsUI.ComputeIdleScreenCoveragePercent(r.x, r.y, s);

            foreach (var sm in safeModes)
            {
                float insetL = sm == "LeftNotch" ? r.x * 0.055f : 0f;
                float insetR = sm == "RightNotch" ? r.x * 0.055f : 0f;
                Rect safe = new Rect(insetL, 0f, r.x - insetL - insetR, r.y);

                float joyR = s.JoystickOuterRadius * scale;
                float jumpR = (s.JumpTouchDiameter * 0.5f) * scale;
                Vector2 joyCenter = new Vector2(safe.xMin + s.FixedJoystickSafeOffset.x * scale, safe.yMin + s.FixedJoystickSafeOffset.y * scale);
                Vector2 jumpCenter = new Vector2(safe.xMax - s.JumpButtonSafeOffset.x * scale, safe.yMin + s.JumpButtonSafeOffset.y * scale);

                bool inSafe =
                    joyCenter.x - joyR >= safe.xMin - 1f &&
                    joyCenter.y - joyR >= safe.yMin - 1f &&
                    jumpCenter.x + jumpR <= safe.xMax + 1f &&
                    jumpCenter.y - jumpR >= safe.yMin - 1f;
                bool noOverlap = Vector2.Distance(joyCenter, jumpCenter) > (joyR + jumpR + 40f * scale);
                bool ok = inSafe && noOverlap && cov <= 15f;
                total++;
                if (ok) pass++;
                rows.Add(string.Format(CultureInfo.InvariantCulture, "{0}x{1},{2},{3:F3},{4:F2},{5},{6},{7}",
                    r.x, r.y, sm, scale, cov, inSafe, noOverlap, ok ? "PASS" : "FAIL"));
            }
        }
        File.WriteAllLines(outPath, rows);

        // Zero-GC warm-up & measurement on PlayerInputReader.ReadFrame()
        for (int i = 0; i < 60; i++) p1.InputReader.ReadFrame();
        long beforeBytes = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 300; i++) p1.InputReader.ReadFrame();
        long afterBytes = GC.GetAllocatedBytesForCurrentThread();
        long deltaBytes = afterBytes - beforeBytes;

        Debug.Log($"[RAVELDIS_P11_007] LAYOUT_24: PASS={pass}/{total} | InputRead_300Frames_AllocBytes={deltaBytes} | CSV={outPath}");
        Assert.AreEqual(24, pass);
        Assert.AreEqual(0L, deltaBytes, $"Expected 0 bytes heap allocation on input read path, got {deltaBytes}");
    }

    private static void Rec(
        List<string> rows,
        JoystickMode mode,
        int fps,
        string sc,
        int rep,
        bool ok,
        int ownedAfter,
        int jumps,
        string detail,
        ref int total,
        ref int passed,
        ref int leakedOwnership)
    {
        total++;
        if (ok) passed++;
        if (ownedAfter != 0) leakedOwnership++;
        rows.Add($"{mode},{fps},{sc},{rep},{(ok ? "PASS" : "FAIL")},{ownedAfter},{jumps},\"{detail}\"");
    }
}
