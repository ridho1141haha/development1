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

public class HuluLarenP1MovementBenchmarkTests : InputTestFixture
{
    private GameObject rootObj;
    private GameObject camObj;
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
        base.TearDown();
    }

    private IEnumerator SpawnProfile(MovementProfileType profile, int fps, bool enableSprint)
    {
        Time.captureFramerate = fps;
        if (rootObj != null) UnityEngine.Object.DestroyImmediate(rootObj);
        if (camObj != null) UnityEngine.Object.DestroyImmediate(camObj);
        yield return null;

        camObj = new GameObject("Main Camera");
        camObj.tag = "MainCamera";
        camObj.AddComponent<Camera>();

        rootObj = new GameObject("HuluLarenP1Root");
        p1 = rootObj.AddComponent<HuluLarenP1>();
        p1.ApplyMovementProfile(profile, enableSprint);
        yield return null;
        yield return null;
    }

    // 450 Movement Trials: MOV-01..MOV-15 x 30/60/90 FPS x Responsive & Weighted x 5 repetitions
    [UnityTest]
    public IEnumerator P11_003_MovementBenchmark_450Trials()
    {
        string outPath = Raveldis.P1.Diagnostics.RaveldisPathUtility.GetLocalOutputPath(@"Reports\AG-20261226-1435\P1-Closure\p1.1-003-movement-benchmark.csv");
        Directory.CreateDirectory(Path.GetDirectoryName(outPath));
        var rows = new List<string> { "profile,fps,scenario,rep,status,metric_a,metric_b,max_speed" };

        MovementProfileType[] profiles = { MovementProfileType.Responsive, MovementProfileType.Weighted };
        int[] fpsList = { 30, 60, 90 };

        int total = 0;
        int passed = 0;

        foreach (var prof in profiles)
        {
            foreach (int fps in fpsList)
            {
                float dt = 1f / fps;
                for (int rep = 1; rep <= 5; rep++)
                {
                    // MOV-01: Idle -> Jog
                    yield return SpawnProfile(prof, fps, false);
                    float t90 = -1f, t100 = -1f, maxSpd = 0f;
                    Press(keyboard.wKey);
                    for (int f = 1; f <= fps; f++)
                    {
                        yield return null;
                        float spd = p1.HorizontalSpeed;
                        maxSpd = Mathf.Max(maxSpd, spd);
                        if (t90 < 0f && spd >= 4.7f * 0.90f) t90 = f * dt * 1000f;
                        if (t100 < 0f && spd >= 4.7f * 0.995f) t100 = f * dt * 1000f;
                    }
                    Release(keyboard.wKey);
                    bool ok01 = t100 > 0f && maxSpd <= 4.7f * 1.01f;
                    Record(rows, prof, fps, "MOV-01", rep, ok01, t90, t100, maxSpd, ref total, ref passed);

                    // MOV-02: Jog -> Idle (stop time & braking distance)
                    yield return SpawnProfile(prof, fps, false);
                    Press(keyboard.wKey);
                    for (int f = 0; f < fps / 2; f++) yield return null;
                    Release(keyboard.wKey);
                    Vector3 brakeStart = p1.Player.transform.position;
                    float stopMs = -1f;
                    for (int f = 1; f <= fps; f++)
                    {
                        yield return null;
                        if (stopMs < 0f && p1.HorizontalSpeed <= 0.01f) stopMs = f * dt * 1000f;
                    }
                    float brakeDist = Vector3.Distance(p1.Player.transform.position, brakeStart);
                    bool ok02 = stopMs > 0f && p1.HorizontalSpeed <= 0.01f;
                    Record(rows, prof, fps, "MOV-02", rep, ok02, stopMs, brakeDist, p1.HorizontalSpeed, ref total, ref passed);

                    // MOV-03: Walk -> Jog
                    yield return SpawnProfile(prof, fps, false);
                    Press(keyboard.leftCtrlKey); Press(keyboard.wKey);
                    for (int f = 0; f < fps / 2; f++) yield return null;
                    float walkSpd = p1.HorizontalSpeed;
                    Release(keyboard.leftCtrlKey);
                    for (int f = 0; f < fps / 2; f++) yield return null;
                    float jogSpd = p1.HorizontalSpeed;
                    Release(keyboard.wKey);
                    bool ok03 = Mathf.Abs(walkSpd - 1.8f) <= 0.05f && Mathf.Abs(jogSpd - 4.7f) <= 0.05f;
                    Record(rows, prof, fps, "MOV-03", rep, ok03, walkSpd, jogSpd, jogSpd, ref total, ref passed);

                    // MOV-04: Jog -> Walk (also tests Walk priority over Sprint when both Ctrl+Shift pressed)
                    yield return SpawnProfile(prof, fps, true);
                    p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, 0.08f, -13f); p1.Player.enabled = true;
                    yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                    for (int f = 0; f < fps / 2; f++) yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.LeftCtrl, Key.LeftShift));
                    for (int f = 0; f < fps / 2; f++) yield return null;
                    float slowedSpd = p1.HorizontalSpeed;
                    bool walkStateOk = p1.MovementState == GroundMovementState.Walking;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    yield return null;
                    bool ok04 = Mathf.Abs(slowedSpd - 1.8f) <= 0.05f && walkStateOk;
                    Record(rows, prof, fps, "MOV-04", rep, ok04, slowedSpd, walkStateOk ? 1f : 0f, slowedSpd, ref total, ref passed);

                    // MOV-05: Jog -> Sprint
                    yield return SpawnProfile(prof, fps, true);
                    p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, 0.08f, -13f); p1.Player.enabled = true;
                    yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                    for (int f = 0; f < fps / 2; f++) yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.LeftShift));
                    for (int f = 0; f < fps / 2; f++) yield return null;
                    float sprintSpd = p1.HorizontalSpeed;
                    bool sprintStateOk = p1.MovementState == GroundMovementState.Sprinting;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    yield return null;
                    bool ok05 = Mathf.Abs(sprintSpd - 6.2f) <= 0.06f && sprintStateOk;
                    Record(rows, prof, fps, "MOV-05", rep, ok05, sprintSpd, sprintStateOk ? 1f : 0f, sprintSpd, ref total, ref passed);

                    // MOV-06: Sprint -> Jog (start at z=-14 so 1.0s sprint+jog stays cleanly on South bank [-15, -5])
                    yield return SpawnProfile(prof, fps, true);
                    p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, 0.08f, -14f); p1.Player.enabled = true;
                    yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.LeftShift));
                    for (int f = 0; f < fps / 2; f++) yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                    for (int f = 0; f < fps / 2; f++) yield return null;
                    float backJog = p1.HorizontalSpeed;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    yield return null;
                    bool ok06 = Mathf.Abs(backJog - 4.7f) <= 0.05f;
                    Record(rows, prof, fps, "MOV-06", rep, ok06, backJog, 0f, backJog, ref total, ref passed);

                    // MOV-07: Sprint -> Idle
                    yield return SpawnProfile(prof, fps, true);
                    p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, 0.08f, -14f); p1.Player.enabled = true;
                    yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.LeftShift));
                    for (int f = 0; f < fps / 2; f++) yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    float sprintStopMs = -1f;
                    for (int f = 1; f <= fps; f++)
                    {
                        yield return null;
                        if (sprintStopMs < 0f && p1.HorizontalSpeed <= 0.01f) sprintStopMs = f * dt * 1000f;
                    }
                    bool ok07 = sprintStopMs > 0f && p1.HorizontalSpeed <= 0.01f;
                    Record(rows, prof, fps, "MOV-07", rep, ok07, sprintStopMs, 0f, p1.HorizontalSpeed, ref total, ref passed);

                    // MOV-08: 180-degree direction reversal
                    yield return SpawnProfile(prof, fps, false);
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                    for (int f = 0; f < fps / 2; f++) yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.S));
                    float revMs = -1f;
                    float revVelZ = 0f;
                    for (int f = 1; f <= fps; f++)
                    {
                        yield return null;
                        if (revMs < 0f && p1.HorizontalVelocity.z <= -4.7f * 0.90f)
                        {
                            revMs = f * dt * 1000f;
                            revVelZ = p1.HorizontalVelocity.z;
                            break;
                        }
                    }
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    yield return null;
                    bool ok08 = revMs > 0f && revVelZ < -4.2f;
                    Record(rows, prof, fps, "MOV-08", rep, ok08, revMs, revVelZ, Mathf.Abs(revVelZ), ref total, ref passed);

                    // MOV-09: 90-degree direction change
                    yield return SpawnProfile(prof, fps, false);
                    Press(keyboard.wKey);
                    for (int f = 0; f < fps / 2; f++) yield return null;
                    Release(keyboard.wKey); Press(keyboard.dKey);
                    for (int f = 0; f < fps / 2; f++) yield return null;
                    Vector3 v90 = p1.HorizontalVelocity;
                    Release(keyboard.dKey);
                    bool ok09 = v90.x >= 4.5f && Mathf.Abs(v90.z) <= 0.1f;
                    Record(rows, prof, fps, "MOV-09", rep, ok09, v90.x, v90.z, v90.magnitude, ref total, ref passed);

                    // MOV-10: Diagonal speed consistency (no sqrt(2) boost)
                    yield return SpawnProfile(prof, fps, false);
                    Press(keyboard.wKey); Press(keyboard.dKey);
                    for (int f = 0; f < fps / 2; f++) yield return null;
                    float diagSpd = p1.HorizontalSpeed;
                    Release(keyboard.wKey); Release(keyboard.dKey);
                    bool ok10 = diagSpd <= 4.7f * 1.01f && diagSpd >= 4.7f * 0.99f;
                    Record(rows, prof, fps, "MOV-10", rep, ok10, diagSpd, 4.7f, diagSpd, ref total, ref passed);

                    // MOV-11: Joystick deadzone (0.08 < 0.12 -> Idle, 0 m/s)
                    yield return SpawnProfile(prof, fps, false);
                    Vector2 origin = new Vector2(Screen.width * 0.2f, Screen.height * 0.3f);
                    float radius = p1.TouchReader.JoystickMaxDisplacementPx;
                    BeginTouch(1, origin, queueEventOnly: true, screen: touchscreen);
                    yield return null;
                    for (int f = 0; f < 10; f++)
                    {
                        MoveTouch(1, origin + new Vector2(0f, radius * 0.08f), queueEventOnly: true, screen: touchscreen);
                        yield return null;
                    }
                    float deadSpd = p1.HorizontalSpeed;
                    EndTouch(1, origin, queueEventOnly: true, screen: touchscreen);
                    yield return null;
                    bool ok11 = deadSpd <= 0.01f && p1.MovementState == GroundMovementState.Idle;
                    Record(rows, prof, fps, "MOV-11", rep, ok11, deadSpd, 0f, deadSpd, ref total, ref passed);

                    // MOV-12: Sprint hysteresis (0.95 -> Sprint, drop to 0.82 -> STAY Sprint, drop to 0.70 -> Jog)
                    yield return SpawnProfile(prof, fps, true);
                    BeginTouch(1, origin, queueEventOnly: true, screen: touchscreen);
                    yield return null;
                    for (int f = 0; f < fps / 2; f++) { MoveTouch(1, origin + new Vector2(0f, radius * 0.95f), queueEventOnly: true, screen: touchscreen); yield return null; }
                    bool enteredSprint = p1.MovementState == GroundMovementState.Sprinting;
                    for (int f = 0; f < 5; f++) { MoveTouch(1, origin + new Vector2(0f, radius * 0.82f), queueEventOnly: true, screen: touchscreen); yield return null; }
                    bool stayedSprint = p1.MovementState == GroundMovementState.Sprinting;
                    for (int f = 0; f < 5; f++) { MoveTouch(1, origin + new Vector2(0f, radius * 0.70f), queueEventOnly: true, screen: touchscreen); yield return null; }
                    bool exitedSprint = p1.MovementState == GroundMovementState.Jogging;
                    EndTouch(1, origin, queueEventOnly: true, screen: touchscreen);
                    yield return null;
                    bool ok12 = enteredSprint && stayedSprint && exitedSprint;
                    Record(rows, prof, fps, "MOV-12", rep, ok12, enteredSprint ? 1 : 0, exitedSprint ? 1 : 0, p1.HorizontalSpeed, ref total, ref passed);

                    // MOV-13: Momentum reset on respawn
                    yield return SpawnProfile(prof, fps, false);
                    Press(keyboard.wKey);
                    int g = 0;
                    while (p1.Falls == 0 && g++ < fps * 4) yield return null;
                    Release(keyboard.wKey);
                    float afterFallSpd = p1.HorizontalSpeed;
                    bool ok13 = p1.Falls == 1 && afterFallSpd <= 0.01f;
                    Record(rows, prof, fps, "MOV-13", rep, ok13, afterFallSpd, p1.Falls, afterFallSpd, ref total, ref passed);

                    // MOV-14: Momentum reset on focus loss
                    yield return SpawnProfile(prof, fps, false);
                    Press(keyboard.wKey);
                    for (int f = 0; f < fps / 2; f++) yield return null;
                    FocusMethod.Invoke(p1, new object[] { false });
                    float afterFocusSpd = p1.HorizontalSpeed;
                    Release(keyboard.wKey);
                    bool ok14 = afterFocusSpd <= 0.01f && p1.MovementState == GroundMovementState.Idle;
                    Record(rows, prof, fps, "MOV-14", rep, ok14, afterFocusSpd, 0f, afterFocusSpd, ref total, ref passed);

                    // MOV-15: Rapid repeated tap inputs
                    yield return SpawnProfile(prof, fps, false);
                    float peakTap = 0f;
                    for (int tap = 0; tap < 6; tap++)
                    {
                        Press(keyboard.wKey); yield return null; yield return null;
                        peakTap = Mathf.Max(peakTap, p1.HorizontalSpeed);
                        Release(keyboard.wKey); yield return null; yield return null;
                    }
                    for (int f = 0; f < fps / 2; f++) yield return null;
                    bool ok15 = peakTap > 0.1f && peakTap <= 4.7f * 1.01f && p1.HorizontalSpeed <= 0.01f;
                    Record(rows, prof, fps, "MOV-15", rep, ok15, peakTap, p1.HorizontalSpeed, peakTap, ref total, ref passed);
                }
            }
        }

        File.WriteAllLines(outPath, rows);
        Debug.Log($"[RAVELDIS_P11_003] MovementBenchmark COMPLETE: PASS={passed}/{total} | CSV={outPath}");
        Assert.AreEqual(450, total);
        Assert.AreEqual(450, passed);
    }

    private static void Record(List<string> rows, MovementProfileType prof, int fps, string sc, int rep, bool ok, float a, float b, float maxSpd, ref int total, ref int passed)
    {
        total++;
        if (ok) passed++;
        rows.Add(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3},{4},{5:F2},{6:F2},{7:F2}",
            prof, fps, sc, rep, ok ? "PASS" : "FAIL", a, b, maxSpd));
    }

    // 234-run Jump Sensitivity comparison for Responsive & Weighted (sprint disabled)
    [UnityTest]
    public IEnumerator P11_003_JumpSensitivity_ResponsiveAndWeighted()
    {
        foreach (var prof in new[] { MovementProfileType.Responsive, MovementProfileType.Weighted })
        {
            string outPath = Raveldis.P1.Diagnostics.RaveldisPathUtility.GetLocalOutputPath($@"Reports\AG-20261226-1435\P1-Closure\p1.1-003-jump-{prof.ToString().ToLowerInvariant()}.csv");
            var rows = new List<string> { "profile,direction,fps,speed_pct,offset_m,actual_takeoff_z,takeoff_speed,landing_z,outcome" };

            int total = 0, hits = 0, shorts = 0, overs = 0;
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
                            float targetTakeoffZ = goingNorth ? (optZ + offset) : (optZ - offset);
                            yield return SpawnProfile(prof, fps, false);

                            if (!goingNorth)
                            {
                                p1.Player.enabled = false;
                                p1.Player.transform.position = new Vector3(0f, 0.08f, 9.0f);
                                p1.Player.enabled = true;
                                p1.SetStartingSideForTest(true);
                                yield return null;
                            }

                            var moveKey = goingNorth ? keyboard.wKey : keyboard.sKey;
                            float actualTakeoffZ = float.NaN, takeoffSpd = 0f, landingZ = float.NaN;
                            bool jumped = false, landedAfterJump = false;
                            int guard = 0, maxFrames = fps * 6, airFrames = 0;

                            while (guard < maxFrames)
                            {
                                bool hold = (speedPct == 100) || (speedPct == 80 && (guard % 5 != 4)) || (speedPct == 60 && (guard % 5 < 3));
                                if (hold) Press(moveKey); else Release(moveKey);

                                float z = p1.Player.transform.position.z;
                                if (!jumped)
                                {
                                    bool reached = goingNorth ? (z >= targetTakeoffZ) : (z <= targetTakeoffZ);
                                    if (reached && p1.Player.isGrounded)
                                    {
                                        actualTakeoffZ = z;
                                        takeoffSpd = p1.HorizontalSpeed;
                                        Press(keyboard.spaceKey);
                                        yield return null;
                                        Release(keyboard.spaceKey);
                                        jumped = true;
                                        guard++;
                                        continue;
                                    }
                                }
                                else
                                {
                                    airFrames++;
                                    if (airFrames > 3 && p1.Player.isGrounded) { landingZ = p1.Player.transform.position.z; landedAfterJump = true; break; }
                                    if (p1.Falls > 0) { landingZ = p1.Player.transform.position.z; break; }
                                    if (p1.Player.transform.position.y < -0.2f && float.IsNaN(landingZ)) landingZ = p1.Player.transform.position.z;
                                }
                                yield return null;
                                guard++;
                            }
                            Release(moveKey);
                            yield return null;

                            bool hitStone = p1.StoneFlag && p1.Falls == 0 && landedAfterJump;
                            string outcome;
                            if (hitStone) { outcome = "PASS_STONE"; hits++; }
                            else if (!jumped) { outcome = "FAIL_WALKED_OFF"; overs++; }
                            else
                            {
                                float absLand = Mathf.Abs(landingZ);
                                if (absLand > 3.8f) { outcome = "FAIL_TOO_SHORT"; shorts++; }
                                else if (absLand < 2.2f) { outcome = "FAIL_OVERSHOOT"; overs++; }
                                else { outcome = "FAIL_EDGE_SLIP"; shorts++; }
                            }
                            total++;
                            rows.Add(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3},{4:F1},{5:F2},{6:F2},{7:F2},{8}",
                                prof, dir, fps, speedPct, offset, actualTakeoffZ, takeoffSpd, landingZ, outcome));
                        }
                    }
                }
            }
            File.WriteAllLines(outPath, rows);
            Debug.Log($"[RAVELDIS_P11_003] JumpSweep {prof}: total={total} PASS_STONE={hits} TOO_SHORT={shorts} OVERSHOOT={overs}");
            Assert.AreEqual(234, total);
        }
    }
}
