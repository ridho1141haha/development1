using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using Raveldis.P1.Character;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

public class HuluLarenP1JumpLandingTests : InputTestFixture
{
    private GameObject rootObj;
    private GameObject camObj;
    private GameObject isolatedLedgeObj;
    private HuluLarenP1 p1;
    private Keyboard keyboard;
    private Touchscreen touchscreen;

    private static readonly MethodInfo FocusMethod = typeof(HuluLarenP1).GetMethod("OnApplicationFocus", BindingFlags.NonPublic | BindingFlags.Instance);

    [SetUp]
    public override void Setup()
    {
        base.Setup();
        Time.captureFramerate = 60;
        keyboard = InputSystem.AddDevice<Keyboard>();
        touchscreen = InputSystem.AddDevice<Touchscreen>();
        foreach (var es in UnityEngine.Object.FindObjectsByType<UnityEngine.EventSystems.EventSystem>(FindObjectsSortMode.None))
        {
            es.enabled = false;
        }
    }

    [TearDown]
    public override void TearDown()
    {
        Time.captureFramerate = 0;
        if (rootObj != null) UnityEngine.Object.DestroyImmediate(rootObj);
        if (camObj != null) UnityEngine.Object.DestroyImmediate(camObj);
        if (isolatedLedgeObj != null) UnityEngine.Object.DestroyImmediate(isolatedLedgeObj);
        base.TearDown();
    }

    private void EnsureIsolatedCoyoteLedge()
    {
        if (isolatedLedgeObj != null) UnityEngine.Object.DestroyImmediate(isolatedLedgeObj);
        isolatedLedgeObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        isolatedLedgeObj.name = "IsolatedCoyoteTestLedge";
        isolatedLedgeObj.transform.position = new Vector3(200f, 10f, 0f);
        isolatedLedgeObj.transform.localScale = new Vector3(10f, 1f, 10f);
    }

    private IEnumerator SpawnCfg(MovementProfileType g, AirControlProfileType a, JumpTimingProfileType t, int fps)
    {
        Time.captureFramerate = fps;
        if (rootObj != null) UnityEngine.Object.DestroyImmediate(rootObj);
        if (camObj != null) UnityEngine.Object.DestroyImmediate(camObj);
        if (isolatedLedgeObj != null) UnityEngine.Object.DestroyImmediate(isolatedLedgeObj);
        yield return null;

        camObj = new GameObject("Main Camera");
        camObj.tag = "MainCamera";
        camObj.AddComponent<Camera>();

        rootObj = new GameObject("HuluLarenP1Root");
        p1 = rootObj.AddComponent<HuluLarenP1>();
        p1.ApplyMovementProfile(g, false, a, t);
        yield return null;
        yield return null;
    }

    private Vector2 JumpTouchPos => new Vector2(Screen.width * 0.88f, Screen.height * 0.12f);

    // E1: JMP-01..JMP-15 x 4 timing profiles x 30/60/90 FPS x 5 reps = 900 trials
    [UnityTest]
    public IEnumerator E1_JumpTimingRegression_900Trials()
    {
        string outPath = Raveldis.P1.Diagnostics.RaveldisPathUtility.GetLocalOutputPath(@"Reports\AG-20261226-1435\P1-Closure\p1.1-005a-jmp-900.csv");
        Directory.CreateDirectory(Path.GetDirectoryName(outPath));
        var rows = new List<string> { "timing,fps,scenario,rep,status,jumps,max_y,elapsed_ms,falls" };

        var timings = new[] { JumpTimingProfileType.Baseline, JumpTimingProfileType.TimingA, JumpTimingProfileType.TimingB, JumpTimingProfileType.Forgiving };
        int total = 0, passed = 0, illegalDoubleJumps = 0;

        foreach (var tim in timings)
        {
            foreach (int fps in new[] { 30, 60, 90 })
            {
                float dt = 1f / fps;
                for (int rep = 1; rep <= 5; rep++)
                {
                    // JMP-01: Jump from idle
                    yield return SpawnCfg(MovementProfileType.Responsive, AirControlProfileType.BalancedAir, tim, fps);
                    float y0 = p1.Player.transform.position.y;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space)); yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    float my = y0; for (int f = 0; f < fps; f++) { yield return null; my = Mathf.Max(my, p1.Player.transform.position.y); }
                    RecJmp(rows, tim, fps, "JMP-01", rep, p1.TotalJumps == 1 && my > y0 + 0.9f, p1.TotalJumps, my, ref total, ref passed);

                    // JMP-02: Jump while walking
                    yield return SpawnCfg(MovementProfileType.Responsive, AirControlProfileType.BalancedAir, tim, fps);
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.LeftCtrl));
                    for (int f = 0; f < fps / 3; f++) yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.LeftCtrl, Key.Space)); yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.LeftCtrl));
                    my = 0f; for (int f = 0; f < fps / 2; f++) { yield return null; my = Mathf.Max(my, p1.Player.transform.position.y); }
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
                    RecJmp(rows, tim, fps, "JMP-02", rep, p1.TotalJumps == 1 && my > 0.9f, p1.TotalJumps, my, ref total, ref passed);

                    // JMP-03: Jump while jogging
                    yield return SpawnCfg(MovementProfileType.Responsive, AirControlProfileType.BalancedAir, tim, fps);
                    p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, 0.08f, -14f); p1.Player.enabled = true; yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                    for (int f = 0; f < fps / 2; f++) yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.Space)); yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                    my = 0f; for (int f = 0; f < fps / 2; f++) { yield return null; my = Mathf.Max(my, p1.Player.transform.position.y); }
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
                    RecJmp(rows, tim, fps, "JMP-03", rep, p1.TotalJumps == 1 && my > 0.9f, p1.TotalJumps, my, ref total, ref passed);

                    // JMP-04: Coyote time WITHIN window (isolated elevated ledge, right before CoyoteTime boundary, Falls == 0)
                    yield return SpawnCfg(MovementProfileType.Responsive, AirControlProfileType.BalancedAir, tim, fps);
                    EnsureIsolatedCoyoteLedge();
                    p1.Player.enabled = false; p1.Player.transform.position = new Vector3(200f, 10.58f, 4.35f); p1.Player.enabled = true;
                    yield return null; yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                    int g = 0; while (p1.IsGrounded && g++ < fps * 2) yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    int kBefore = Mathf.Max(0, Mathf.FloorToInt((p1.Settings.CoyoteTime - 0.0005f) / dt) - 1);
                    for (int f = 0; f < kBefore; f++) yield return null;
                    float elapsedBeforeMs = (kBefore + 1) * dt * 1000f;
                    bool notRespawnedBefore = p1.Falls == 0 && p1.Player.transform.position.y > 5f;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space)); yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
                    RecJmp(rows, tim, fps, "JMP-04", rep, notRespawnedBefore && p1.TotalJumps == 1, p1.TotalJumps, p1.Player.transform.position.y, elapsedBeforeMs, p1.Falls, ref total, ref passed);

                    // JMP-05: Coyote time EXPIRED (isolated elevated ledge, right after CoyoteTime boundary, Falls == 0 -> MUST NOT jump)
                    yield return SpawnCfg(MovementProfileType.Responsive, AirControlProfileType.BalancedAir, tim, fps);
                    EnsureIsolatedCoyoteLedge();
                    p1.Player.enabled = false; p1.Player.transform.position = new Vector3(200f, 10.58f, 4.35f); p1.Player.enabled = true;
                    yield return null; yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                    g = 0; while (p1.IsGrounded && g++ < fps * 2) yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    int kAfter = Mathf.CeilToInt((p1.Settings.CoyoteTime + 0.0005f) / dt) - 1;
                    for (int f = 0; f < kAfter; f++) yield return null;
                    float elapsedAfterMs = (kAfter + 1) * dt * 1000f;
                    bool notRespawnedAfter = p1.Falls == 0 && p1.Player.transform.position.y > 5f;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space)); yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
                    RecJmp(rows, tim, fps, "JMP-05", rep, notRespawnedAfter && p1.TotalJumps == 0, p1.TotalJumps, p1.Player.transform.position.y, elapsedAfterMs, p1.Falls, ref total, ref passed);

                    // JMP-06: Jump buffer BEFORE landing (within buffer window -> triggers 2nd jump right on landing)
                    yield return SpawnCfg(MovementProfileType.Responsive, AirControlProfileType.BalancedAir, tim, fps);
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space)); yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    int fAir = 0; bool pressedBuf = false;
                    while (fAir++ < fps * 2)
                    {
                        if (!pressedBuf && p1.VerticalVelocity < -4.5f && p1.Player.transform.position.y < 0.45f)
                        {
                            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space)); yield return null;
                            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                            pressedBuf = true;
                        }
                        yield return null;
                        if (p1.TotalJumps >= 2) break;
                    }
                    RecJmp(rows, tim, fps, "JMP-06", rep, p1.TotalJumps == 2, p1.TotalJumps, p1.Player.transform.position.y, ref total, ref passed);

                    // JMP-07: Jump buffer EXPIRED (pressed near apex, > 200ms before landing -> MUST NOT trigger 2nd jump)
                    yield return SpawnCfg(MovementProfileType.Responsive, AirControlProfileType.BalancedAir, tim, fps);
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space)); yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    int apexWait = Mathf.Max(2, (int)(fps * 0.25f));
                    for (int f = 0; f < apexWait; f++) yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space)); yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    for (int f = 0; f < fps; f++) yield return null;
                    RecJmp(rows, tim, fps, "JMP-07", rep, p1.TotalJumps == 1, p1.TotalJumps, p1.Player.transform.position.y, ref total, ref passed);

                    // JMP-08: Holding Space continuously MUST NOT auto-jump a second time upon landing
                    yield return SpawnCfg(MovementProfileType.Responsive, AirControlProfileType.BalancedAir, tim, fps);
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
                    for (int f = 0; f < (int)(fps * 1.1f); f++) yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
                    RecJmp(rows, tim, fps, "JMP-08", rep, p1.TotalJumps == 1, p1.TotalJumps, p1.Player.transform.position.y, ref total, ref passed);

                    // JMP-09: Spamming Space while airborne MUST NOT trigger double jump
                    yield return SpawnCfg(MovementProfileType.Responsive, AirControlProfileType.BalancedAir, tim, fps);
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space)); yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    for (int s = 0; s < 4; s++)
                    {
                        yield return null;
                        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space)); yield return null;
                        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    }
                    if (p1.TotalJumps > 1) illegalDoubleJumps++;
                    RecJmp(rows, tim, fps, "JMP-09", rep, p1.TotalJumps == 1, p1.TotalJumps, p1.Player.transform.position.y, ref total, ref passed);

                    // JMP-10: Explicit double-jump prevention mid-air
                    yield return SpawnCfg(MovementProfileType.Responsive, AirControlProfileType.BalancedAir, tim, fps);
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space)); yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    for (int f = 0; f < Mathf.Max(2, fps / 6); f++) yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space)); yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
                    if (p1.TotalJumps > 1) illegalDoubleJumps++;
                    RecJmp(rows, tim, fps, "JMP-10", rep, p1.TotalJumps == 1 && !p1.IsGrounded, p1.TotalJumps, p1.Player.transform.position.y, ref total, ref passed);

                    // JMP-11: Diagonal jump (W+D+Space)
                    yield return SpawnCfg(MovementProfileType.Responsive, AirControlProfileType.BalancedAir, tim, fps);
                    p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, 0.08f, -14f); p1.Player.enabled = true; yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.D));
                    for (int f = 0; f < fps / 3; f++) yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.D, Key.Space)); yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.D));
                    my = 0f; for (int f = 0; f < fps / 2; f++) { yield return null; my = Mathf.Max(my, p1.Player.transform.position.y); }
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
                    RecJmp(rows, tim, fps, "JMP-11", rep, p1.TotalJumps == 1 && my > 0.9f && p1.HorizontalSpeed <= 4.75f, p1.TotalJumps, my, ref total, ref passed);

                    // JMP-12: Jump via Touchscreen button
                    yield return SpawnCfg(MovementProfileType.Responsive, AirControlProfileType.BalancedAir, tim, fps);
                    BeginTouch(1, JumpTouchPos, queueEventOnly: true, screen: touchscreen); yield return null;
                    EndTouch(1, JumpTouchPos, queueEventOnly: true, screen: touchscreen);
                    my = 0f; for (int f = 0; f < fps / 2; f++) { yield return null; my = Mathf.Max(my, p1.Player.transform.position.y); }
                    RecJmp(rows, tim, fps, "JMP-12", rep, p1.TotalJumps == 1 && my > 0.9f, p1.TotalJumps, my, ref total, ref passed);

                    // JMP-13: Jump state reset after respawn
                    yield return SpawnCfg(MovementProfileType.Responsive, AirControlProfileType.BalancedAir, tim, fps);
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                    g = 0; while (p1.Falls == 0 && g++ < fps * 4) yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
                    RecJmp(rows, tim, fps, "JMP-13", rep, p1.Falls == 1 && p1.HorizontalSpeed <= 0.01f && p1.TotalJumps == 0, p1.TotalJumps, p1.Player.transform.position.y, ref total, ref passed);

                    // JMP-14: Jump buffer reset on focus loss
                    yield return SpawnCfg(MovementProfileType.Responsive, AirControlProfileType.BalancedAir, tim, fps);
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space)); yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    for (int f = 0; f < 3; f++) yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space)); yield return null;
                    FocusMethod.Invoke(p1, new object[] { false });
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    for (int f = 0; f < fps; f++) yield return null;
                    RecJmp(rows, tim, fps, "JMP-14", rep, p1.TotalJumps == 1, p1.TotalJumps, p1.Player.transform.position.y, ref total, ref passed);

                    // JMP-15: Keyboard vs Touchscreen jump height equivalence
                    yield return SpawnCfg(MovementProfileType.Responsive, AirControlProfileType.BalancedAir, tim, fps);
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space)); yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    float kbY = 0f; for (int f = 0; f < fps; f++) { yield return null; kbY = Mathf.Max(kbY, p1.Player.transform.position.y); }
                    yield return SpawnCfg(MovementProfileType.Responsive, AirControlProfileType.BalancedAir, tim, fps);
                    BeginTouch(2, JumpTouchPos, queueEventOnly: true, screen: touchscreen); yield return null;
                    EndTouch(2, JumpTouchPos, queueEventOnly: true, screen: touchscreen);
                    float tcY = 0f; for (int f = 0; f < fps; f++) { yield return null; tcY = Mathf.Max(tcY, p1.Player.transform.position.y); }
                    RecJmp(rows, tim, fps, "JMP-15", rep, Mathf.Abs(kbY - tcY) <= 0.02f, 1, kbY, ref total, ref passed);
                }
            }
        }

        File.WriteAllLines(outPath, rows);
        Debug.Log($"[RAVELDIS_P11_005] E1_JMP COMPLETE: PASS={passed}/{total} | IllegalDoubleJumps={illegalDoubleJumps}");
        Assert.AreEqual(900, total);
        Assert.AreEqual(900, passed);
        Assert.AreEqual(0, illegalDoubleJumps);
    }

    private static void RecJmp(List<string> rows, JumpTimingProfileType t, int fps, string sc, int rep, bool ok, int j, float my, ref int total, ref int passed)
    {
        RecJmp(rows, t, fps, sc, rep, ok, j, my, 0f, 0, ref total, ref passed);
    }

    private static void RecJmp(List<string> rows, JumpTimingProfileType t, int fps, string sc, int rep, bool ok, int j, float my, float elapsedMs, int falls, ref int total, ref int passed)
    {
        total++; if (ok) passed++;
        rows.Add(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3},{4},{5},{6:F2},{7:F1},{8}", t, fps, sc, rep, ok ? "PASS" : "FAIL", j, my, elapsedMs, falls));
    }

    // E2: LAND-01..LAND-12 x 30/60/90 FPS x 5 reps = 180 trials
    [UnityTest]
    public IEnumerator E2_LandingRegression_180Trials()
    {
        string outPath = Raveldis.P1.Diagnostics.RaveldisPathUtility.GetLocalOutputPath(@"Reports\AG-20261226-1435\P1-Closure\p1.1-005-land-180.csv");
        var rows = new List<string> { "fps,scenario,rep,status,stone_flag,surface,falls" };

        int total = 0, passed = 0, falseProofs = 0;
        foreach (int fps in new[] { 30, 60, 90 })
        {
            for (int rep = 1; rep <= 5; rep++)
            {
                // LAND-01: Land dead center on South Stone (0, 0, -3)
                yield return SpawnCfg(MovementProfileType.Responsive, AirControlProfileType.BalancedAir, JumpTimingProfileType.Baseline, fps);
                p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, 0.8f, -3.0f); p1.Player.enabled = true;
                for (int f = 0; f < fps; f++) yield return null;
                RecLand(rows, fps, "LAND-01", rep, p1.StoneFlag && p1.LastSupportSurface == "Stone" && p1.Falls == 0, p1.StoneFlag, p1.LastSupportSurface, p1.Falls, ref total, ref passed);

                // LAND-02: Land near front edge of Stone (-3.65)
                yield return SpawnCfg(MovementProfileType.Responsive, AirControlProfileType.BalancedAir, JumpTimingProfileType.Baseline, fps);
                p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, 0.6f, -3.65f); p1.Player.enabled = true;
                for (int f = 0; f < fps; f++) yield return null;
                RecLand(rows, fps, "LAND-02", rep, p1.StoneFlag && p1.Falls == 0, p1.StoneFlag, p1.LastSupportSurface, p1.Falls, ref total, ref passed);

                // LAND-03: Land near back edge of Stone (-2.35)
                yield return SpawnCfg(MovementProfileType.Responsive, AirControlProfileType.BalancedAir, JumpTimingProfileType.Baseline, fps);
                p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, 0.6f, -2.35f); p1.Player.enabled = true;
                for (int f = 0; f < fps; f++) yield return null;
                RecLand(rows, fps, "LAND-03", rep, p1.StoneFlag && p1.Falls == 0, p1.StoneFlag, p1.LastSupportSurface, p1.Falls, ref total, ref passed);

                // LAND-04: Land near corner of Stone (0.65, -2.45)
                yield return SpawnCfg(MovementProfileType.Responsive, AirControlProfileType.BalancedAir, JumpTimingProfileType.Baseline, fps);
                p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0.65f, 0.6f, -2.45f); p1.Player.enabled = true;
                for (int f = 0; f < fps; f++) yield return null;
                RecLand(rows, fps, "LAND-04", rep, p1.StoneFlag && p1.Falls == 0, p1.StoneFlag, p1.LastSupportSurface, p1.Falls, ref total, ref passed);

                // LAND-05: Brush vertical side of Stone while falling below top surface -> MUST NOT give StoneFlag
                yield return SpawnCfg(MovementProfileType.Responsive, AirControlProfileType.BalancedAir, JumpTimingProfileType.Baseline, fps);
                p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, -0.35f, -4.15f); p1.Player.enabled = true;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                bool sawFalse = false;
                for (int f = 0; f < fps; f++) { yield return null; if (p1.StoneFlag) sawFalse = true; if (p1.Falls > 0) break; }
                InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
                if (sawFalse) falseProofs++;
                RecLand(rows, fps, "LAND-05", rep, !sawFalse && p1.Falls == 1, sawFalse, p1.LastSupportSurface, p1.Falls, ref total, ref passed);

                // LAND-06: Jump OVER stone at full jog speed from z=-5.15 without landing on it -> MUST NOT give StoneFlag
                yield return SpawnCfg(MovementProfileType.Responsive, AirControlProfileType.BalancedAir, JumpTimingProfileType.Baseline, fps);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                int g06 = 0;
                while (p1.Player.transform.position.z < -5.15f && g06++ < fps * 3) yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.Space)); yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                bool sawOver = false;
                for (int f = 0; f < fps * 2; f++) { yield return null; if (p1.StoneFlag) sawOver = true; if (p1.Falls > 0) break; }
                InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
                if (sawOver) falseProofs++;
                RecLand(rows, fps, "LAND-06", rep, !sawOver && p1.Falls == 1, sawOver, p1.LastSupportSurface, p1.Falls, ref total, ref passed);

                // LAND-07: Rising past stone edge -> MUST NOT give StoneFlag while VerticalVelocity > 0
                yield return SpawnCfg(MovementProfileType.Responsive, AirControlProfileType.BalancedAir, JumpTimingProfileType.Baseline, fps);
                p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, 0.08f, -5.0f); p1.Player.enabled = true; yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space)); yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                bool proofWhileRising = p1.VerticalVelocity > 0.1f && p1.StoneFlag;
                if (proofWhileRising) falseProofs++;
                RecLand(rows, fps, "LAND-07", rep, !proofWhileRising, proofWhileRising, p1.LastSupportSurface, p1.Falls, ref total, ref passed);

                // LAND-08: Land on Stone then walk off into river -> StoneFlag MUST reset to false
                yield return SpawnCfg(MovementProfileType.Responsive, AirControlProfileType.BalancedAir, JumpTimingProfileType.Baseline, fps);
                p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, 0.5f, -3.0f); p1.Player.enabled = true;
                for (int f = 0; f < fps / 2; f++) yield return null;
                bool hadStone = p1.StoneFlag;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                int g = 0; while (p1.Falls == 0 && g++ < fps * 3) yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
                RecLand(rows, fps, "LAND-08", rep, hadStone && p1.Falls == 1 && !p1.StoneFlag, p1.StoneFlag, p1.LastSupportSurface, p1.Falls, ref total, ref passed);

                // LAND-09: Land on Stone while holding opposite input (S) -> decelerates safely on stone
                yield return SpawnCfg(MovementProfileType.Responsive, AirControlProfileType.BalancedAir, JumpTimingProfileType.Baseline, fps);
                p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, 0.6f, -2.8f); p1.Player.enabled = true;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.S));
                for (int f = 0; f < fps / 4; f++) yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                for (int f = 0; f < fps / 2; f++) yield return null;
                RecLand(rows, fps, "LAND-09", rep, p1.StoneFlag && p1.Falls == 0, p1.StoneFlag, p1.LastSupportSurface, p1.Falls, ref total, ref passed);

                // LAND-10: Land on Island -> IslandFlag true, StoneFlag remains false
                yield return SpawnCfg(MovementProfileType.Responsive, AirControlProfileType.BalancedAir, JumpTimingProfileType.Baseline, fps);
                p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, 0.6f, 0f); p1.Player.enabled = true;
                for (int f = 0; f < fps; f++) yield return null;
                RecLand(rows, fps, "LAND-10", rep, p1.IslandFlag && !p1.StoneFlag && p1.LastSupportSurface == "Island", p1.StoneFlag, p1.LastSupportSurface, p1.Falls, ref total, ref passed);

                // LAND-11: Land on Bridge -> Bridge surface detected, StoneFlag false
                yield return SpawnCfg(MovementProfileType.Responsive, AirControlProfileType.BalancedAir, JumpTimingProfileType.Baseline, fps);
                p1.Player.enabled = false; p1.Player.transform.position = new Vector3(-7f, 0.6f, 0f); p1.Player.enabled = true;
                for (int f = 0; f < fps; f++) yield return null;
                RecLand(rows, fps, "LAND-11", rep, !p1.StoneFlag && p1.LastSupportSurface == "Bridge", p1.StoneFlag, p1.LastSupportSurface, p1.Falls, ref total, ref passed);

                // LAND-12: JustLanded transition fires cleanly upon airborne -> grounded
                yield return SpawnCfg(MovementProfileType.Responsive, AirControlProfileType.BalancedAir, JumpTimingProfileType.Baseline, fps);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space)); yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                bool sawJustLanded = false;
                for (int f = 0; f < fps * 2; f++) { yield return null; if (p1.JustLanded) { sawJustLanded = true; break; } }
                RecLand(rows, fps, "LAND-12", rep, sawJustLanded, p1.StoneFlag, p1.LastSupportSurface, p1.Falls, ref total, ref passed);
            }
        }

        File.WriteAllLines(outPath, rows);
        Debug.Log($"[RAVELDIS_P11_005] E2_LAND COMPLETE: PASS={passed}/{total} | FalseProofs={falseProofs}");
        Assert.AreEqual(180, total);
        Assert.AreEqual(180, passed);
        Assert.AreEqual(0, falseProofs);
    }

    private static void RecLand(List<string> rows, int fps, string sc, int rep, bool ok, bool st, string surf, int falls, ref int total, ref int passed)
    {
        total++; if (ok) passed++;
        rows.Add($"{fps},{sc},{rep},{(ok ? "PASS" : "FAIL")},{st},{surf},{falls}");
    }

    // E3 (936 Jump Sensitivity) + E4 (360 Mid-Air Correction Sweep) + E5 (Full Traversal 40 trials)
    [NUnit.Framework.Timeout(420000)]
    [UnityTest]
    public IEnumerator E3_E4_E5_AirSweepsAndFullTraversal()
    {
        var airProfiles = new[] { AirControlProfileType.SoftAir, AirControlProfileType.BalancedAir, AirControlProfileType.BalancedPlus, AirControlProfileType.AgileAir };

        // --- E3: 936 Jump Sensitivity (4 air profiles x 234) ---
        string e3Path = Raveldis.P1.Diagnostics.RaveldisPathUtility.GetLocalOutputPath(@"Reports\AG-20261226-1435\P1-Closure\p1.1-005-jump-936.csv");
        var e3Rows = new List<string> { "air_profile,direction,fps,speed_pct,offset_m,actual_takeoff_z,landing_z,outcome" };
        int e3Total = 0;

        foreach (var air in airProfiles)
        {
            int hits = 0, shorts = 0, overs = 0;
            foreach (string dir in new[] { "North", "South" })
            {
                bool goingNorth = dir == "North";
                float optZ = goingNorth ? -5.80f : 5.80f;
                foreach (int fps in new[] { 30, 60, 90 })
                {
                    foreach (int speedPct in new[] { 60, 80, 100 })
                    {
                        for (int oi = -6; oi <= 6; oi++)
                        {
                            float offset = oi * 0.1f;
                            float targetZ = goingNorth ? (optZ + offset) : (optZ - offset);
                            yield return SpawnCfg(MovementProfileType.Responsive, air, JumpTimingProfileType.Baseline, fps);
                            if (!goingNorth)
                            {
                                p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, 0.08f, 9.0f); p1.Player.enabled = true;
                                p1.SetStartingSideForTest(true); yield return null;
                            }
                            var moveKey = goingNorth ? keyboard.wKey : keyboard.sKey;
                            float actualTo = float.NaN, landZ = float.NaN;
                            bool jumped = false, landed = false;
                            int guard = 0, maxF = fps * 6, af = 0;
                            while (guard < maxF)
                            {
                                bool hold = (speedPct == 100) || (speedPct == 80 && (guard % 5 != 4)) || (speedPct == 60 && (guard % 5 < 3));
                                if (hold) Press(moveKey); else Release(moveKey);
                                float z = p1.Player.transform.position.z;
                                if (!jumped)
                                {
                                    if ((goingNorth ? (z >= targetZ) : (z <= targetZ)) && p1.IsGrounded)
                                    {
                                        actualTo = z;
                                        Press(keyboard.spaceKey); yield return null; Release(keyboard.spaceKey);
                                        jumped = true; guard++; continue;
                                    }
                                }
                                else
                                {
                                    af++;
                                    if (af > 3 && p1.IsGrounded) { landZ = p1.Player.transform.position.z; landed = true; break; }
                                    if (p1.Falls > 0) { landZ = p1.Player.transform.position.z; break; }
                                    if (p1.Player.transform.position.y < -0.2f && float.IsNaN(landZ)) landZ = p1.Player.transform.position.z;
                                }
                                yield return null; guard++;
                            }
                            Release(moveKey); yield return null;
                            bool hit = p1.StoneFlag && p1.Falls == 0 && landed;
                            string outcome;
                            if (hit) { outcome = "PASS_STONE"; hits++; }
                            else if (!jumped) { outcome = "FAIL_OVERSHOOT"; overs++; }
                            else
                            {
                                float absL = Mathf.Abs(landZ);
                                if (absL > 3.8f) { outcome = "FAIL_TOO_SHORT"; shorts++; }
                                else if (absL < 2.2f) { outcome = "FAIL_OVERSHOOT"; overs++; }
                                else { outcome = "FAIL_EDGE"; shorts++; }
                            }
                            e3Total++;
                            e3Rows.Add(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3},{4:F1},{5:F2},{6:F2},{7}",
                                air, dir, fps, speedPct, offset, actualTo, landZ, outcome));
                        }
                    }
                }
            }
            Debug.Log($"[RAVELDIS_P11_005] E3_Jump936 {air}: PASS_STONE={hits}/234 ({hits * 100f / 234f:F1}%) | TOO_SHORT={shorts} | OVERSHOOT={overs}");
        }
        File.WriteAllLines(e3Path, e3Rows);
        Assert.AreEqual(936, e3Total);

        // --- E4: 360 Mid-Air Correction Sweep (3 offsets x 5 delays x 3 FPS x 2 dirs x 4 air profiles) ---
        string e4Path = Raveldis.P1.Diagnostics.RaveldisPathUtility.GetLocalOutputPath(@"Reports\AG-20261226-1435\P1-Closure\p1.1-005-midair-360.csv");
        var e4Rows = new List<string> { "air_profile,direction,fps,offset_m,target_delay_ms,actual_delay_ms,landing_z,outcome" };
        int e4Total = 0;

        foreach (var air in airProfiles)
        {
            int saved = 0, shorts = 0, overs = 0;
            foreach (string dir in new[] { "North", "South" })
            {
                bool goingNorth = dir == "North";
                float optZ = goingNorth ? -5.80f : 5.80f;
                var moveKey = goingNorth ? keyboard.wKey : keyboard.sKey;
                foreach (int fps in new[] { 30, 60, 90 })
                {
                    foreach (float off in new[] { 0.4f, 0.5f, 0.6f })
                    {
                        float targetZ = goingNorth ? (optZ + off) : (optZ - off);
                        foreach (int delayMs in new[] { 0, 50, 100, 150, 200 })
                        {
                            int delayFrames = Mathf.RoundToInt((delayMs / 1000f) * fps);
                            float actualDelayMs = (delayFrames / (float)fps) * 1000f;
                            yield return SpawnCfg(MovementProfileType.Responsive, air, JumpTimingProfileType.Baseline, fps);
                            if (!goingNorth)
                            {
                                p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, 0.08f, 9.0f); p1.Player.enabled = true;
                                p1.SetStartingSideForTest(true); yield return null;
                            }
                            Press(moveKey);
                            bool jumped = false, released = false, landed = false;
                            int af = 0, guard = 0; float landZ = float.NaN;
                            while (guard++ < fps * 5)
                            {
                                float z = p1.Player.transform.position.z;
                                if (!jumped && (goingNorth ? (z >= targetZ) : (z <= targetZ)) && p1.IsGrounded)
                                {
                                    Press(keyboard.spaceKey); yield return null; Release(keyboard.spaceKey);
                                    jumped = true;
                                    if (delayFrames == 0) { Release(moveKey); released = true; }
                                    continue;
                                }
                                if (jumped)
                                {
                                    af++;
                                    if (!released && af >= delayFrames) { Release(moveKey); released = true; }
                                    if (af > 3 && p1.IsGrounded) { landZ = p1.Player.transform.position.z; landed = true; break; }
                                    if (p1.Falls > 0) { landZ = p1.Player.transform.position.z; break; }
                                    if (p1.Player.transform.position.y < -0.2f && float.IsNaN(landZ)) landZ = p1.Player.transform.position.z;
                                }
                                yield return null;
                            }
                            Release(moveKey); yield return null;
                            bool hit = p1.StoneFlag && p1.Falls == 0 && landed;
                            string outcome;
                            if (hit) { outcome = "PASS_STONE"; saved++; }
                            else if (!jumped) { outcome = "FAIL_OVERSHOOT"; overs++; }
                            else
                            {
                                float absL = Mathf.Abs(landZ);
                                if (absL > 3.8f) { outcome = "FAIL_TOO_SHORT"; shorts++; }
                                else if (absL < 2.2f) { outcome = "FAIL_OVERSHOOT"; overs++; }
                                else { outcome = "FAIL_EDGE"; shorts++; }
                            }
                            e4Total++;
                            e4Rows.Add(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3:F1},{4},{5:F1},{6:F2},{7}",
                                air, dir, fps, off, delayMs, actualDelayMs, landZ, outcome));
                        }
                    }
                }
            }
            Debug.Log($"[RAVELDIS_P11_005] E4_MidAir360 {air}: SAVED={saved}/90 ({saved * 100f / 90f:F1}%) | TOO_SHORT={shorts} | OVERSHOOT={overs}");
        }
        File.WriteAllLines(e4Path, e4Rows);
        Assert.AreEqual(360, e4Total);

        // --- E5: Full Traversal (10x Stones S->N, 10x Stones N->S, 10x Bridge S->N, 10x Bridge N->S) with Responsive + BalancedAir + Forgiving ---
        int stSN = 0, stNS = 0, brSN = 0, brNS = 0;
        for (int t = 1; t <= 10; t++)
        {
            // Bridge S->N & N->S
            yield return SpawnCfg(MovementProfileType.Responsive, AirControlProfileType.BalancedAir, JumpTimingProfileType.Forgiving, 60);
            Press(keyboard.aKey); int g = 0; while (p1.Player.transform.position.x > -7f && g++ < 400) yield return null; Release(keyboard.aKey); yield return null;
            Press(keyboard.wKey); g = 0; while (p1.Player.transform.position.z < 6f && g++ < 600) yield return null; Release(keyboard.wKey);
            for (int i = 0; i < 6; i++) yield return null;
            if (p1.ResultMessage.Contains("Jembatan aman") && !p1.StoneFlag && p1.Falls == 0) brSN++;

            Press(keyboard.sKey); g = 0; while (p1.Player.transform.position.z > -6f && g++ < 600) yield return null; Release(keyboard.sKey);
            for (int i = 0; i < 6; i++) yield return null;
            if (p1.ResultMessage.Contains("Jembatan aman") && !p1.StoneFlag && p1.Falls == 0) brNS++;

            // Stones S->N (no teleport)
            yield return SpawnCfg(MovementProfileType.Responsive, AirControlProfileType.BalancedAir, JumpTimingProfileType.Forgiving, 60);
            float[] jSN = { -5.80f, -2.80f, 0.20f, 3.20f }; int nj = 0; g = 0;
            Press(keyboard.wKey);
            while (g++ < 700)
            {
                float z = p1.Player.transform.position.z;
                if (nj < jSN.Length && z >= jSN[nj] && p1.IsGrounded) { Press(keyboard.spaceKey); yield return null; Release(keyboard.spaceKey); nj++; }
                if (z > 5.8f && p1.IsGrounded) break;
                if (p1.Falls > 0) break;
                yield return null;
            }
            Release(keyboard.wKey); for (int i = 0; i < 6; i++) yield return null;
            if (p1.ResultMessage.Contains("Lintasan terbukti ke utara") && p1.Falls == 0) stSN++;

            // Stones N->S (continuing from North bank without teleport!)
            float[] jNS = { 5.80f, 2.80f, -0.20f, -3.20f }; nj = 0; g = 0;
            Press(keyboard.sKey);
            while (g++ < 700)
            {
                float z = p1.Player.transform.position.z;
                if (nj < jNS.Length && z <= jNS[nj] && p1.IsGrounded) { Press(keyboard.spaceKey); yield return null; Release(keyboard.spaceKey); nj++; }
                if (z < -5.8f && p1.IsGrounded) break;
                if (p1.Falls > 0) break;
                yield return null;
            }
            Release(keyboard.sKey); for (int i = 0; i < 6; i++) yield return null;
            if (p1.ResultMessage.Contains("Lintasan terbukti ke selatan") && p1.Falls == 0) stNS++;
        }
        Debug.Log($"[RAVELDIS_P11_005] E5_FullTraversal: Stones S->N={stSN}/10 | Stones N->S={stNS}/10 | Bridge S->N={brSN}/10 | Bridge N->S={brNS}/10");
        Assert.AreEqual(10, brSN);
        Assert.AreEqual(10, brNS);
        Assert.AreEqual(10, stSN);
        Assert.AreEqual(10, stNS);
    }

    // E3B (P1.1-005A): Comparative Jump Sensitivity using continuous analog stick input (60%, 80%, 100%)
    [UnityTest]
    public IEnumerator E3B_AnalogContinuousJumpSensitivity_234Trials()
    {
        string outPath = Raveldis.P1.Diagnostics.RaveldisPathUtility.GetLocalOutputPath(@"Reports\AG-20261226-1435\P1-Closure\p1.1-005a-jump-analog-234.csv");
        Directory.CreateDirectory(Path.GetDirectoryName(outPath));
        var rows = new List<string> { "method,air_profile,direction,fps,analog_pct,offset_m,actual_takeoff_z,landing_z,outcome" };

        int total = 0, hits = 0, shorts = 0, overs = 0;
        Vector2 origin = new Vector2(Screen.width * 0.22f, Screen.height * 0.45f);
        float maxRadius = Screen.height * 0.14f;
        int touchSeq = 10;

        foreach (string dir in new[] { "North", "South" })
        {
            bool goingNorth = dir == "North";
            float optZ = goingNorth ? -5.80f : 5.80f;
            foreach (int fps in new[] { 30, 60, 90 })
            {
                foreach (int pct in new[] { 60, 80, 100 })
                {
                    float mag = pct / 100f;
                    Vector2 targetPos = origin + new Vector2(0f, (goingNorth ? 1f : -1f) * mag * maxRadius);
                    for (int oi = -6; oi <= 6; oi++)
                    {
                        float offset = oi * 0.1f;
                        float targetZ = goingNorth ? (optZ + offset) : (optZ - offset);
                        yield return SpawnCfg(MovementProfileType.Responsive, AirControlProfileType.BalancedAir, JumpTimingProfileType.Forgiving, fps);
                        if (!goingNorth)
                        {
                            p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, 0.08f, 9.0f); p1.Player.enabled = true;
                            p1.SetStartingSideForTest(true); yield return null;
                        }

                        int tid = touchSeq++;
                        BeginTouch(tid, origin, queueEventOnly: true, screen: touchscreen); yield return null;
                        MoveTouch(tid, targetPos, origin, queueEventOnly: true, screen: touchscreen);

                        float actualTo = float.NaN, landZ = float.NaN;
                        bool jumped = false, landed = false;
                        int guard = 0, maxF = fps * 6, af = 0;
                        while (guard < maxF)
                        {
                            float z = p1.Player.transform.position.z;
                            if (!jumped)
                            {
                                if ((goingNorth ? (z >= targetZ) : (z <= targetZ)) && p1.IsGrounded)
                                {
                                    actualTo = z;
                                    Press(keyboard.spaceKey); yield return null; Release(keyboard.spaceKey);
                                    jumped = true; guard++; continue;
                                }
                            }
                            else
                            {
                                af++;
                                if (af > 3 && p1.IsGrounded) { landZ = p1.Player.transform.position.z; landed = true; break; }
                                if (p1.Falls > 0) { landZ = p1.Player.transform.position.z; break; }
                                if (p1.Player.transform.position.y < -0.2f && float.IsNaN(landZ)) landZ = p1.Player.transform.position.z;
                            }
                            yield return null; guard++;
                        }
                        EndTouch(tid, targetPos, queueEventOnly: true, screen: touchscreen); yield return null;

                        bool hit = p1.StoneFlag && p1.Falls == 0 && landed;
                        string outcome;
                        if (hit) { outcome = "PASS_STONE"; hits++; }
                        else if (!jumped) { outcome = "FAIL_OVERSHOOT"; overs++; }
                        else
                        {
                            float absL = Mathf.Abs(landZ);
                            if (absL > 3.8f) { outcome = "FAIL_TOO_SHORT"; shorts++; }
                            else if (absL < 2.2f) { outcome = "FAIL_OVERSHOOT"; overs++; }
                            else { outcome = "FAIL_EDGE"; shorts++; }
                        }
                        total++;
                        rows.Add(string.Format(CultureInfo.InvariantCulture, "AnalogContinuous,BalancedAir,{0},{1},{2},{3:F1},{4:F2},{5:F2},{6}",
                            dir, fps, pct, offset, actualTo, landZ, outcome));
                    }
                }
            }
        }

        File.WriteAllLines(outPath, rows);
        Debug.Log($"[RAVELDIS_P11_005A] E3B_Analog234 BalancedAir: PASS_STONE={hits}/234 ({hits * 100f / 234f:F1}%) | TOO_SHORT={shorts} | OVERSHOOT={overs}");
        Assert.AreEqual(234, total);
    }
}
