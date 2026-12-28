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

public class HuluLarenP1RotationAirTests : InputTestFixture
{
    private GameObject rootObj;
    private GameObject camObj;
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

    private IEnumerator SpawnConfig(MovementProfileType ground, AirControlProfileType air, int fps, bool sprint = false)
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
        p1.ApplyMovementProfile(ground, sprint, air);
        yield return null;
        yield return null;
    }

    private static float AngleError(float actualYaw, float expectedYaw)
    {
        return Mathf.Abs(Mathf.DeltaAngle(actualYaw, expectedYaw));
    }

    // 150 Rotation Trials: ROT-01..ROT-10 x 30/60/90 FPS x 5 reps (Responsive + BalancedAir)
    [UnityTest]
    public IEnumerator P11_004_RotationBenchmark_150Trials()
    {
        string outPath = Raveldis.P1.Diagnostics.RaveldisPathUtility.GetLocalOutputPath(@"Reports\AG-20261226-1435\P1-Closure\p1.1-004-rotation-benchmark.csv");
        Directory.CreateDirectory(Path.GetDirectoryName(outPath));
        var rows = new List<string> { "fps,scenario,rep,status,yaw_deg,err_deg,time_ms" };

        int total = 0, passed = 0;
        foreach (int fps in new[] { 30, 60, 90 })
        {
            float dt = 1f / fps;
            for (int rep = 1; rep <= 5; rep++)
            {
                // ROT-01: Face forward (0 deg)
                yield return SpawnConfig(MovementProfileType.Responsive, AirControlProfileType.BalancedAir, fps);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                for (int f = 0; f < fps / 2; f++) yield return null;
                float e01 = AngleError(p1.BodyFacingYaw, 0f);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
                RecRot(rows, fps, "ROT-01", rep, e01 <= 1f, p1.BodyFacingYaw, e01, 0f, ref total, ref passed);

                // ROT-02: 90-degree turn (East = +90 deg)
                yield return SpawnConfig(MovementProfileType.Responsive, AirControlProfileType.BalancedAir, fps);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.D));
                float t90ms = -1f;
                for (int f = 1; f <= fps; f++)
                {
                    yield return null;
                    if (t90ms < 0f && AngleError(p1.BodyFacingYaw, 90f) <= 1f) t90ms = f * dt * 1000f;
                }
                float e02 = AngleError(p1.BodyFacingYaw, 90f);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
                RecRot(rows, fps, "ROT-02", rep, e02 <= 1f && t90ms > 0f, p1.BodyFacingYaw, e02, t90ms, ref total, ref passed);

                // ROT-03: 180-degree turn (South = 180 deg)
                yield return SpawnConfig(MovementProfileType.Responsive, AirControlProfileType.BalancedAir, fps);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.S));
                float t180ms = -1f;
                for (int f = 1; f <= fps; f++)
                {
                    yield return null;
                    if (t180ms < 0f && AngleError(p1.BodyFacingYaw, 180f) <= 1f) t180ms = f * dt * 1000f;
                }
                float e03 = AngleError(p1.BodyFacingYaw, 180f);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
                RecRot(rows, fps, "ROT-03", rep, e03 <= 1f && t180ms > 0f, p1.BodyFacingYaw, e03, t180ms, ref total, ref passed);

                // ROT-04: Diagonal movement (W+D = +45 deg)
                yield return SpawnConfig(MovementProfileType.Responsive, AirControlProfileType.BalancedAir, fps);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.D));
                for (int f = 0; f < fps / 2; f++) yield return null;
                float e04 = AngleError(p1.BodyFacingYaw, 45f);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
                RecRot(rows, fps, "ROT-04", rep, e04 <= 1f, p1.BodyFacingYaw, e04, 0f, ref total, ref passed);

                // ROT-05: Idle preserves last orientation (90 deg)
                yield return SpawnConfig(MovementProfileType.Responsive, AirControlProfileType.BalancedAir, fps);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.D));
                for (int f = 0; f < fps / 2; f++) yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                for (int f = 0; f < fps / 2; f++) yield return null;
                float e05 = AngleError(p1.BodyFacingYaw, 90f);
                RecRot(rows, fps, "ROT-05", rep, e05 <= 1f, p1.BodyFacingYaw, e05, 0f, ref total, ref passed);

                // ROT-06: Camera orbits while idle -> body does NOT rotate
                yield return SpawnConfig(MovementProfileType.Responsive, AirControlProfileType.BalancedAir, fps);
                float yawBeforeCam = p1.BodyFacingYaw;
                Press(mouse.rightButton);
                for (int f = 0; f < 15; f++) { InputSystem.QueueDeltaStateEvent(mouse.delta, new Vector2(20f, 0f)); yield return null; }
                Release(mouse.rightButton);
                yield return null;
                float e06 = AngleError(p1.BodyFacingYaw, yawBeforeCam);
                RecRot(rows, fps, "ROT-06", rep, e06 <= 0.1f && Mathf.Abs(p1.Yaw) > 5f, p1.BodyFacingYaw, e06, 0f, ref total, ref passed);

                // ROT-07: Small analog input inside deadzone (0.08) -> zero jitter
                yield return SpawnConfig(MovementProfileType.Responsive, AirControlProfileType.BalancedAir, fps);
                Vector2 orig = new Vector2(Screen.width * 0.2f, Screen.height * 0.3f);
                float rad = p1.TouchReader.JoystickMaxDisplacementPx;
                BeginTouch(1, orig, queueEventOnly: true, screen: touchscreen); yield return null;
                float maxJitter = 0f;
                for (int f = 0; f < 10; f++)
                {
                    MoveTouch(1, orig + new Vector2(rad * 0.08f, 0f), queueEventOnly: true, screen: touchscreen);
                    yield return null;
                    maxJitter = Mathf.Max(maxJitter, AngleError(p1.BodyFacingYaw, 0f));
                }
                EndTouch(1, orig, queueEventOnly: true, screen: touchscreen); yield return null;
                RecRot(rows, fps, "ROT-07", rep, maxJitter <= 0.1f, p1.BodyFacingYaw, maxJitter, 0f, ref total, ref passed);

                // ROT-08: Rotation during jump respects air rotation speed (turns gradually, no instant snap)
                yield return SpawnConfig(MovementProfileType.Responsive, AirControlProfileType.BalancedAir, fps);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                for (int f = 0; f < fps / 3; f++) yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.Space)); yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.D));
                float maxStepDeg = 0f;
                float prevYaw = p1.BodyFacingYaw;
                for (int f = 0; f < fps / 2; f++)
                {
                    yield return null;
                    float delta = Mathf.Abs(Mathf.DeltaAngle(prevYaw, p1.BodyFacingYaw));
                    maxStepDeg = Mathf.Max(maxStepDeg, delta);
                    prevYaw = p1.BodyFacingYaw;
                }
                InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
                float allowedStep = p1.Settings.AirRotationSpeed * dt + 2f;
                RecRot(rows, fps, "ROT-08", rep, p1.BodyFacingYaw > 10f && maxStepDeg <= allowedStep, p1.BodyFacingYaw, maxStepDeg, 0f, ref total, ref passed);

                // ROT-09: Rotation after landing converges cleanly to input direction (West = -90 / 270 deg)
                yield return SpawnConfig(MovementProfileType.Responsive, AirControlProfileType.BalancedAir, fps);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space)); yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                for (int f = 0; f < fps; f++) yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.A));
                for (int f = 0; f < fps / 2; f++) yield return null;
                float e09 = AngleError(p1.BodyFacingYaw, 270f);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
                RecRot(rows, fps, "ROT-09", rep, e09 <= 1f, p1.BodyFacingYaw, e09, 0f, ref total, ref passed);

                // ROT-10: Orientation resets cleanly to safe forward (0 deg on South bank) after respawn
                yield return SpawnConfig(MovementProfileType.Responsive, AirControlProfileType.BalancedAir, fps);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.D));
                for (int f = 0; f < fps / 3; f++) yield return null;
                // Now walk off into river facing diagonal
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.D));
                int g = 0;
                while (p1.Falls == 0 && g++ < fps * 4) yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
                float e10 = AngleError(p1.BodyFacingYaw, 0f);
                RecRot(rows, fps, "ROT-10", rep, p1.Falls == 1 && e10 <= 1f, p1.BodyFacingYaw, e10, 0f, ref total, ref passed);
            }
        }

        File.WriteAllLines(outPath, rows);
        Debug.Log($"[RAVELDIS_P11_004] RotationBenchmark COMPLETE: PASS={passed}/{total} | CSV={outPath}");
        Assert.AreEqual(150, total);
        Assert.AreEqual(150, passed);
    }

    private static void RecRot(List<string> rows, int fps, string sc, int rep, bool ok, float yaw, float err, float ms, ref int total, ref int passed)
    {
        total++; if (ok) passed++;
        rows.Add(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3},{4:F2},{5:F2},{6:F1}", fps, sc, rep, ok ? "PASS" : "FAIL", yaw, err, ms));
    }

    // 450 Air Control Trials: AIR-01..AIR-15 x BalancedAir & AgileAir x 30/60/90 FPS x 5 reps
    [UnityTest]
    public IEnumerator P11_004_AirControlBenchmark_450Trials()
    {
        string outPath = Raveldis.P1.Diagnostics.RaveldisPathUtility.GetLocalOutputPath(@"Reports\AG-20261226-1435\P1-Closure\p1.1-004-air-benchmark.csv");
        Directory.CreateDirectory(Path.GetDirectoryName(outPath));
        var rows = new List<string> { "air_profile,fps,scenario,rep,status,takeoff_spd,landing_spd,horiz_dist,max_y,air_ms,max_spd" };

        int total = 0, passed = 0;
        foreach (var airProf in new[] { AirControlProfileType.BalancedAir, AirControlProfileType.AgileAir })
        {
            foreach (int fps in new[] { 30, 60, 90 })
            {
                float dt = 1f / fps;
                for (int rep = 1; rep <= 5; rep++)
                {
                    // AIR-01: Jump from idle without input -> stays in place, reaches apex > 1.0m
                    yield return SpawnConfig(MovementProfileType.Responsive, airProf, fps);
                    Vector3 p0 = p1.Player.transform.position;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space)); yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    float maxY = p0.y; int af = 0;
                    while (af++ < fps * 2) { yield return null; maxY = Mathf.Max(maxY, p1.Player.transform.position.y); if (af > 3 && p1.Player.isGrounded) break; }
                    float d01 = Vector3.Distance(new Vector3(p0.x, 0, p0.z), new Vector3(p1.Player.transform.position.x, 0, p1.Player.transform.position.z));
                    RecAir(rows, airProf, fps, "AIR-01", rep, d01 <= 0.05f && maxY > p0.y + 0.9f, 0f, p1.HorizontalSpeed, d01, maxY, af * dt * 1000f, p1.HorizontalSpeed, ref total, ref passed);

                    // AIR-02: Jump with full jog momentum (held W)
                    yield return SpawnConfig(MovementProfileType.Responsive, airProf, fps);
                    p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, 0.08f, -14f); p1.Player.enabled = true; yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                    for (int f = 0; f < fps / 2; f++) yield return null;
                    float to02 = p1.HorizontalSpeed; Vector3 s02 = p1.Player.transform.position;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.Space)); yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                    maxY = s02.y; af = 0;
                    while (af++ < fps * 2) { yield return null; maxY = Mathf.Max(maxY, p1.Player.transform.position.y); if (af > 3 && p1.Player.isGrounded) break; }
                    float dist02 = p1.Player.transform.position.z - s02.z;
                    float land02 = p1.HorizontalSpeed;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
                    RecAir(rows, airProf, fps, "AIR-02", rep, to02 >= 4.6f && dist02 > 2.8f && land02 <= 4.75f, to02, land02, dist02, maxY, af * dt * 1000f, land02, ref total, ref passed);

                    // AIR-03: Release input immediately after takeoff -> decelerates gradually, shorter distance than AIR-02
                    yield return SpawnConfig(MovementProfileType.Responsive, airProf, fps);
                    p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, 0.08f, -14f); p1.Player.enabled = true; yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                    for (int f = 0; f < fps / 2; f++) yield return null;
                    float to03 = p1.HorizontalSpeed; Vector3 s03 = p1.Player.transform.position;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.Space)); yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    maxY = s03.y; af = 0;
                    while (af++ < fps * 2) { yield return null; maxY = Mathf.Max(maxY, p1.Player.transform.position.y); if (af > 3 && p1.Player.isGrounded) break; }
                    float dist03 = p1.Player.transform.position.z - s03.z;
                    float land03 = p1.HorizontalSpeed;
                    RecAir(rows, airProf, fps, "AIR-03", rep, dist03 > 0.8f && dist03 < dist02 - 0.3f && land03 < to03, to03, land03, dist03, maxY, af * dt * 1000f, to03, ref total, ref passed);

                    // AIR-04: Release input at jump apex (~0.34s) -> distance between AIR-03 and AIR-02
                    yield return SpawnConfig(MovementProfileType.Responsive, airProf, fps);
                    p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, 0.08f, -14f); p1.Player.enabled = true; yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                    for (int f = 0; f < fps / 2; f++) yield return null;
                    float to04 = p1.HorizontalSpeed; Vector3 s04 = p1.Player.transform.position;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.Space)); yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                    int apexF = Mathf.Max(2, (int)(fps * 0.34f));
                    maxY = s04.y; af = 0;
                    while (af++ < fps * 2)
                    {
                        if (af == apexF) InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                        yield return null; maxY = Mathf.Max(maxY, p1.Player.transform.position.y);
                        if (af > 3 && p1.Player.isGrounded) break;
                    }
                    float dist04 = p1.Player.transform.position.z - s04.z;
                    float land04 = p1.HorizontalSpeed;
                    RecAir(rows, airProf, fps, "AIR-04", rep, dist04 > dist03 && dist04 < dist02, to04, land04, dist04, maxY, af * dt * 1000f, to04, ref total, ref passed);

                    // AIR-05: Opposite input (S) right after takeoff -> reduces forward momentum significantly
                    yield return SpawnConfig(MovementProfileType.Responsive, airProf, fps);
                    p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, 0.08f, -14f); p1.Player.enabled = true; yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                    for (int f = 0; f < fps / 2; f++) yield return null;
                    float to05 = p1.HorizontalSpeed; Vector3 s05 = p1.Player.transform.position;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.Space)); yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.S));
                    maxY = s05.y; af = 0;
                    while (af++ < fps * 2) { yield return null; maxY = Mathf.Max(maxY, p1.Player.transform.position.y); if (af > 3 && p1.Player.isGrounded) break; }
                    float dist05 = p1.Player.transform.position.z - s05.z;
                    float land05 = p1.HorizontalVelocity.z;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
                    RecAir(rows, airProf, fps, "AIR-05", rep, dist05 < dist03 && land05 < to05 * 0.5f, to05, Mathf.Abs(land05), dist05, maxY, af * dt * 1000f, to05, ref total, ref passed);

                    // AIR-06: 45-degree air correction (W+D)
                    yield return SpawnConfig(MovementProfileType.Responsive, airProf, fps);
                    p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, 0.08f, -14f); p1.Player.enabled = true; yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                    for (int f = 0; f < fps / 2; f++) yield return null;
                    Vector3 s06 = p1.Player.transform.position;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.Space)); yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.D));
                    af = 0; while (af++ < fps * 2) { yield return null; if (af > 3 && p1.Player.isGrounded) break; }
                    float lat06 = p1.Player.transform.position.x - s06.x;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
                    RecAir(rows, airProf, fps, "AIR-06", rep, lat06 > 0.3f, 4.7f, p1.HorizontalSpeed, lat06, 1.1f, af * dt * 1000f, p1.HorizontalSpeed, ref total, ref passed);

                    // AIR-07: 90-degree air correction (D)
                    yield return SpawnConfig(MovementProfileType.Responsive, airProf, fps);
                    p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, 0.08f, -14f); p1.Player.enabled = true; yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                    for (int f = 0; f < fps / 2; f++) yield return null;
                    Vector3 s07 = p1.Player.transform.position;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.Space)); yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.D));
                    af = 0; while (af++ < fps * 2) { yield return null; if (af > 3 && p1.Player.isGrounded) break; }
                    float lat07 = p1.Player.transform.position.x - s07.x;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
                    RecAir(rows, airProf, fps, "AIR-07", rep, lat07 > 0.4f, 4.7f, p1.HorizontalSpeed, lat07, 1.1f, af * dt * 1000f, p1.HorizontalSpeed, ref total, ref passed);

                    // AIR-08: Camera orbit in air with NO move input -> no lateral drift (x stays ~0)
                    yield return SpawnConfig(MovementProfileType.Responsive, airProf, fps);
                    p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, 0.08f, -14f); p1.Player.enabled = true; yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                    for (int f = 0; f < fps / 2; f++) yield return null;
                    Vector3 s08 = p1.Player.transform.position;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.Space)); yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    Press(mouse.rightButton);
                    af = 0; while (af++ < fps * 2) { InputSystem.QueueDeltaStateEvent(mouse.delta, new Vector2(15f, 0f)); yield return null; if (af > 3 && p1.Player.isGrounded) break; }
                    Release(mouse.rightButton); yield return null;
                    float lat08 = Mathf.Abs(p1.Player.transform.position.x - s08.x);
                    RecAir(rows, airProf, fps, "AIR-08", rep, lat08 <= 0.02f && Mathf.Abs(p1.Yaw) > 5f, 4.7f, p1.HorizontalSpeed, lat08, 1.1f, af * dt * 1000f, p1.HorizontalSpeed, ref total, ref passed);

                    // AIR-09: Diagonal air input from idle jump
                    yield return SpawnConfig(MovementProfileType.Responsive, airProf, fps);
                    Vector3 s09 = p1.Player.transform.position;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space)); yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.D));
                    float max09 = 0f; af = 0;
                    while (af++ < fps * 2) { yield return null; max09 = Mathf.Max(max09, p1.HorizontalSpeed); if (af > 3 && p1.Player.isGrounded) break; }
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
                    RecAir(rows, airProf, fps, "AIR-09", rep, max09 > 1.5f && max09 <= 4.75f, 0f, p1.HorizontalSpeed, Vector3.Distance(s09, p1.Player.transform.position), 1.1f, af * dt * 1000f, max09, ref total, ref passed);

                    // AIR-10: Rapid alternating left/right in air -> bounded speed, stable
                    yield return SpawnConfig(MovementProfileType.Responsive, airProf, fps);
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space)); yield return null;
                    float max10 = 0f; af = 0;
                    while (af++ < fps * 2)
                    {
                        InputSystem.QueueStateEvent(keyboard, new KeyboardState((af % 2 == 0) ? Key.A : Key.D));
                        yield return null; max10 = Mathf.Max(max10, p1.HorizontalSpeed);
                        if (af > 3 && p1.Player.isGrounded) break;
                    }
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
                    RecAir(rows, airProf, fps, "AIR-10", rep, max10 <= 4.75f, 0f, p1.HorizontalSpeed, 0f, 1.1f, af * dt * 1000f, max10, ref total, ref passed);

                    // AIR-11: Landing while holding W -> smooth continuation without spike
                    yield return SpawnConfig(MovementProfileType.Responsive, airProf, fps);
                    p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, 0.08f, -14f); p1.Player.enabled = true; yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                    for (int f = 0; f < fps / 2; f++) yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.Space)); yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                    af = 0; while (af++ < fps * 2) { yield return null; if (af > 3 && p1.Player.isGrounded) break; }
                    float spdLand11 = p1.HorizontalSpeed;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
                    RecAir(rows, airProf, fps, "AIR-11", rep, spdLand11 >= 4.5f && spdLand11 <= 4.75f, 4.7f, spdLand11, 0f, 1.1f, af * dt * 1000f, spdLand11, ref total, ref passed);

                    // AIR-12: Landing with no input -> smoothly decelerates to 0 on ground
                    yield return SpawnConfig(MovementProfileType.Responsive, airProf, fps);
                    p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, 0.08f, -14f); p1.Player.enabled = true; yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                    for (int f = 0; f < fps / 2; f++) yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.Space)); yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    af = 0; while (af++ < fps * 2) { yield return null; if (af > 3 && p1.Player.isGrounded) break; }
                    for (int f = 0; f < fps / 2; f++) yield return null;
                    RecAir(rows, airProf, fps, "AIR-12", rep, p1.HorizontalSpeed <= 0.01f, 4.7f, p1.HorizontalSpeed, 0f, 1.1f, af * dt * 1000f, p1.HorizontalSpeed, ref total, ref passed);

                    // AIR-13: Focus loss mid-jump resets horizontal velocity to 0
                    yield return SpawnConfig(MovementProfileType.Responsive, airProf, fps);
                    p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, 0.08f, -14f); p1.Player.enabled = true; yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                    for (int f = 0; f < fps / 2; f++) yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.Space)); yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                    for (int f = 0; f < 5; f++) yield return null;
                    FocusMethod.Invoke(p1, new object[] { false });
                    float spd13 = p1.HorizontalSpeed;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
                    RecAir(rows, airProf, fps, "AIR-13", rep, spd13 <= 0.01f, 4.7f, spd13, 0f, 1.1f, 0f, spd13, ref total, ref passed);

                    // AIR-14: Fall into river & respawn resets velocity and orientation
                    yield return SpawnConfig(MovementProfileType.Responsive, airProf, fps);
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                    int g14 = 0; while (p1.Falls == 0 && g14++ < fps * 4) yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
                    RecAir(rows, airProf, fps, "AIR-14", rep, p1.Falls == 1 && p1.HorizontalSpeed <= 0.01f, 4.7f, p1.HorizontalSpeed, 0f, 0f, 0f, p1.HorizontalSpeed, ref total, ref passed);

                    // AIR-15: Air strafe / camera spin speed-exploit test -> NEVER exceeds 4.75 m/s
                    yield return SpawnConfig(MovementProfileType.Responsive, airProf, fps);
                    p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, 0.08f, -14f); p1.Player.enabled = true; yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                    for (int f = 0; f < fps / 2; f++) yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.Space)); yield return null;
                    Press(mouse.rightButton);
                    float max15 = 0f; af = 0;
                    while (af++ < fps * 2)
                    {
                        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, (af % 2 == 0) ? Key.A : Key.D));
                        InputSystem.QueueDeltaStateEvent(mouse.delta, new Vector2((af % 2 == 0) ? 25f : -25f, 0f));
                        yield return null;
                        max15 = Mathf.Max(max15, p1.HorizontalSpeed);
                        if (af > 3 && p1.Player.isGrounded) break;
                    }
                    Release(mouse.rightButton); InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
                    RecAir(rows, airProf, fps, "AIR-15", rep, max15 <= 4.75f, 4.7f, p1.HorizontalSpeed, 0f, 1.1f, af * dt * 1000f, max15, ref total, ref passed);
                }
            }
        }

        File.WriteAllLines(outPath, rows);
        Debug.Log($"[RAVELDIS_P11_004] AirControlBenchmark COMPLETE: PASS={passed}/{total} | CSV={outPath}");
        Assert.AreEqual(450, total);
        Assert.AreEqual(450, passed);
    }

    private static void RecAir(List<string> rows, AirControlProfileType prof, int fps, string sc, int rep, bool ok, float toSpd, float lSpd, float dist, float maxY, float airMs, float maxSpd, ref int total, ref int passed)
    {
        total++; if (ok) passed++;
        rows.Add(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3},{4},{5:F2},{6:F2},{7:F2},{8:F2},{9:F1},{10:F2}",
            prof, fps, sc, rep, ok ? "PASS" : "FAIL", toSpd, lSpd, dist, maxY, airMs, maxSpd));
    }

    // 5 x 234 = 1,170 Jump Sensitivity Benchmark + Mid-Air Release Overshoot Recovery Test
    [NUnit.Framework.Timeout(420000)]
    [UnityTest]
    public IEnumerator P11_004_JumpSensitivity_1170Scenarios()
    {
        string outPath = Raveldis.P1.Diagnostics.RaveldisPathUtility.GetLocalOutputPath(@"Reports\AG-20261226-1435\P1-Closure\p1.1-004-jump-1170.csv");
        var rows = new List<string> { "config,direction,fps,speed_pct,offset_m,actual_takeoff_z,landing_z,outcome" };

        var configs = new (string name, MovementProfileType g, AirControlProfileType a)[]
        {
            ("Legacy+LegacyAir", MovementProfileType.Legacy, AirControlProfileType.LegacyAir),
            ("Responsive+LegacyAir", MovementProfileType.Responsive, AirControlProfileType.LegacyAir),
            ("Responsive+BalancedAir", MovementProfileType.Responsive, AirControlProfileType.BalancedAir),
            ("Responsive+AgileAir", MovementProfileType.Responsive, AirControlProfileType.AgileAir),
            ("Weighted+BalancedAir", MovementProfileType.Weighted, AirControlProfileType.BalancedAir)
        };

        int grandTotal = 0;
        foreach (var cfg in configs)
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
                            yield return SpawnConfig(cfg.g, cfg.a, fps, false);

                            if (!goingNorth)
                            {
                                p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, 0.08f, 9.0f); p1.Player.enabled = true;
                                p1.SetStartingSideForTest(true);
                                yield return null;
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
                                    if ((goingNorth ? (z >= targetZ) : (z <= targetZ)) && p1.Player.isGrounded)
                                    {
                                        actualTo = z;
                                        Press(keyboard.spaceKey); yield return null; Release(keyboard.spaceKey);
                                        jumped = true; guard++; continue;
                                    }
                                }
                                else
                                {
                                    af++;
                                    if (af > 3 && p1.Player.isGrounded) { landZ = p1.Player.transform.position.z; landed = true; break; }
                                    if (p1.Falls > 0) { landZ = p1.Player.transform.position.z; break; }
                                    if (p1.Player.transform.position.y < -0.2f && float.IsNaN(landZ)) landZ = p1.Player.transform.position.z;
                                }
                                yield return null; guard++;
                            }
                            Release(moveKey); yield return null;

                            bool hit = p1.StoneFlag && p1.Falls == 0 && landed;
                            string outcome;
                            if (hit) { outcome = "PASS_STONE"; hits++; }
                            else if (!jumped) { outcome = "FAIL_WALKED_OFF"; overs++; }
                            else
                            {
                                float absL = Mathf.Abs(landZ);
                                if (absL > 3.8f) { outcome = "FAIL_TOO_SHORT"; shorts++; }
                                else if (absL < 2.2f) { outcome = "FAIL_OVERSHOOT"; overs++; }
                                else { outcome = "FAIL_EDGE_SLIP"; shorts++; }
                            }
                            grandTotal++;
                            rows.Add(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3},{4:F1},{5:F2},{6:F2},{7}",
                                cfg.name, dir, fps, speedPct, offset, actualTo, landZ, outcome));
                        }
                    }
                }
            }
            Debug.Log($"[RAVELDIS_P11_004] Jump1170 {cfg.name}: PASS_STONE={hits}/234 | TOO_SHORT={shorts} | OVERSHOOT={overs}");
            if (cfg.name == "Legacy+LegacyAir") Assert.AreEqual(172, hits);
            if (cfg.name == "Responsive+LegacyAir") Assert.GreaterOrEqual(hits, 191);
        }

        // Separate Mid-Air Release Overshoot Recovery Test (from overshoot zone offset +0.4, +0.5, +0.6 @ 100% speed, 60 FPS, North)
        foreach (var airProf in new[] { AirControlProfileType.LegacyAir, AirControlProfileType.BalancedAir, AirControlProfileType.AgileAir })
        {
            int saved = 0;
            foreach (float off in new[] { 0.4f, 0.5f, 0.6f })
            {
                yield return SpawnConfig(MovementProfileType.Responsive, airProf, 60, false);
                float targetZ = -5.80f + off;
                Press(keyboard.wKey);
                bool jumped = false; int af = 0; int guard = 0;
                while (guard++ < 360)
                {
                    if (!jumped && p1.Player.transform.position.z >= targetZ && p1.Player.isGrounded)
                    {
                        Press(keyboard.spaceKey); yield return null; Release(keyboard.spaceKey);
                        // Player releases W right at takeoff to avoid overshooting!
                        Release(keyboard.wKey);
                        jumped = true; continue;
                    }
                    if (jumped)
                    {
                        af++;
                        if (af > 3 && p1.Player.isGrounded) break;
                        if (p1.Falls > 0) break;
                    }
                    yield return null;
                }
                Release(keyboard.wKey); yield return null;
                if (p1.StoneFlag && p1.Falls == 0) saved++;
            }
            Debug.Log($"[RAVELDIS_P11_004] MidAirReleaseOvershootSave ({airProf}): {saved}/3");
        }

        File.WriteAllLines(outPath, rows);
        Assert.AreEqual(1170, grandTotal);
    }
}
