using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using Raveldis.P1.Cam;
using Raveldis.P1.Character;
using Raveldis.P1.Feedback;
using Raveldis.P1.Input;
using Raveldis.P1.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

public class HuluLarenP1HudFeedbackTests : InputTestFixture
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

    private IEnumerator SpawnHud(int fps, bool isMobileMode)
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
        p1.ApplyMovementProfile(MovementProfileType.Responsive, false, AirControlProfileType.BalancedAir, JumpTimingProfileType.Forgiving);
        p1.ApplyCameraProfile(CameraProfileType.Balanced);
        p1.ApplyMobileControlMode(isMobileMode ? JoystickMode.Floating : JoystickMode.Fixed);
        yield return null;
        yield return null;
    }

    // HUD-01..HUD-24 x 3 FPS (30/60/90) x 2 input configs (PC/Mobile) x 5 reps = 720 trials
    [UnityTest]
    public IEnumerator P11_008_HUD_720Trials()
    {
        string outPath = Raveldis.P1.Diagnostics.RaveldisPathUtility.GetLocalOutputPath(@"Reports\AG-20261226-1435\P1-Closure\p1.1-008-hud-720.csv");
        Directory.CreateDirectory(Path.GetDirectoryName(outPath));
        var rows = new List<string> { "input,fps,scenario,rep,status,detail" };

        int total = 0, passed = 0;
        var inputModes = new[] { "PC", "Mobile" };

        foreach (var im in inputModes)
        {
            bool isMobile = im == "Mobile";
            foreach (int fps in new[] { 30, 60, 90 })
            {
                for (int rep = 1; rep <= 5; rep++)
                {
                    // HUD-01: Player HUD default
                    yield return SpawnHud(fps, isMobile);
                    Rec(rows, im, fps, "HUD-01", rep, p1.HUDSettings.Mode == HUDMode.Player && p1.PlayerHUD != null, "default_player", ref total, ref passed);

                    // HUD-02: Minimal HUD hides decorative location banner
                    p1.SetHUDMode(HUDMode.Minimal);
                    yield return null;
                    var bCg = p1.PlayerHUD.Root.transform.Find("SafeArea/LocationBanner").GetComponent<CanvasGroup>();
                    Rec(rows, im, fps, "HUD-02", rep, p1.HUDSettings.Mode == HUDMode.Minimal && bCg.alpha <= 0.001f, $"alpha={bCg.alpha:F2}", ref total, ref passed);

                    // HUD-03: Debug HUD toggle via F3
                    p1.SetHUDMode(HUDMode.Player);
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.F3)); yield return null;
                    bool onDebug = p1.HUDSettings.Mode == HUDMode.Debug;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.F3)); yield return null;
                    bool backPlayer = p1.HUDSettings.Mode == HUDMode.Player;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    Rec(rows, im, fps, "HUD-03", rep, onDebug && backPlayer, "f3_toggle", ref total, ref passed);

                    // HUD-04: Location banner shows Hulu Laren / Gerbang Gandum
                    Rec(rows, im, fps, "HUD-04", rep, p1.LocationBanner.RegionTitle == "HULU LAREN" && p1.LocationBanner.AreaSubtitle == "Gerbang Gandum", p1.LocationBanner.AreaSubtitle, ref total, ref passed);

                    // HUD-05: Location cooldown suppresses repeat within 60s
                    bool repeated = p1.LocationBanner.TryShow("gerbang_gandum", "HULU LAREN", "Gerbang Gandum");
                    Rec(rows, im, fps, "HUD-05", rep, !repeated, "cooldown_60s", ref total, ref passed);

                    // HUD-06: Fade timing (FadeIn 0.35 -> Hold 2.20 -> FadeOut 0.60 -> Hidden)
                    var bt = new LocationBanner(new HUDSettings());
                    bt.TryShow("test_area", "HULU LAREN", "Test");
                    bt.Tick(0.20f); bool inFade = bt.Phase == BannerPhase.FadeIn && bt.Alpha > 0f && bt.Alpha < 1f;
                    bt.Tick(0.25f); bool inHold = bt.Phase == BannerPhase.Hold && Mathf.Approximately(bt.Alpha, 1f);
                    bt.Tick(2.25f); bt.Tick(0.15f); bool inOut = bt.Phase == BannerPhase.FadeOut && bt.Alpha < 1f;
                    bt.Tick(0.70f); bool hidden = bt.Phase == BannerPhase.Hidden && Mathf.Approximately(bt.Alpha, 0f);
                    Rec(rows, im, fps, "HUD-06", rep, inFade && inHold && inOut && hidden, "fade_seq", ref total, ref passed);

                    // HUD-07: Notification priority (Failure > Discovery > Environment > Location)
                    var nm = new NotificationManager(new HUDSettings());
                    nm.Enqueue("Loc", NotificationCategory.Location, FeedbackAccent.Neutral);
                    nm.Enqueue("Env", NotificationCategory.Environment, FeedbackAccent.Neutral);
                    nm.Enqueue("Disc", NotificationCategory.Discovery, FeedbackAccent.Discovery);
                    nm.Enqueue("Fail", NotificationCategory.Failure, FeedbackAccent.Warning);
                    bool prioOk = nm.VisibleCount == 2 && nm.Visible[0].Category == NotificationCategory.Failure && nm.Visible[1].Category == NotificationCategory.Discovery;
                    Rec(rows, im, fps, "HUD-07", rep, prioOk, $"vis0={nm.Visible[0].Category}", ref total, ref passed);

                    // HUD-08: Notification queue limit (max 2 visible, max 6 queued)
                    var nm8 = new NotificationManager(new HUDSettings());
                    for (int i = 0; i < 12; i++) nm8.Enqueue($"Msg {i}", NotificationCategory.Environment, FeedbackAccent.Neutral);
                    Rec(rows, im, fps, "HUD-08", rep, nm8.VisibleCount == 2 && nm8.QueuedCount == 6, $"v={nm8.VisibleCount} q={nm8.QueuedCount}", ref total, ref passed);

                    // HUD-09: Duplicate suppression within 3s
                    var nm9 = new NotificationManager(new HUDSettings());
                    bool first = nm9.Enqueue("Dup", NotificationCategory.Environment, FeedbackAccent.Neutral);
                    nm9.Tick(1.0f);
                    bool second = nm9.Enqueue("Dup", NotificationCategory.Environment, FeedbackAccent.Neutral);
                    nm9.Tick(2.5f);
                    bool third = nm9.Enqueue("Dup", NotificationCategory.Environment, FeedbackAccent.Neutral);
                    Rec(rows, im, fps, "HUD-09", rep, first && !second && third, "dedup_3s", ref total, ref passed);

                    // HUD-10: Expired notification clears cleanly
                    var nm10 = new NotificationManager(new HUDSettings());
                    nm10.Enqueue("Short", NotificationCategory.Environment, FeedbackAccent.Neutral, 1.0f);
                    nm10.Tick(1.2f);
                    Rec(rows, im, fps, "HUD-10", rep, nm10.VisibleCount == 0, "expired", ref total, ref passed);

                    // HUD-11: Valid stone landing triggers StoneContact feedback
                    yield return SpawnHud(fps, isMobile);
                    p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, 0.7f, -3.0f); p1.Player.enabled = true;
                    for (int f = 0; f < fps / 2; f++) yield return null;
                    Rec(rows, im, fps, "HUD-11", rep, p1.StoneFlag && p1.Notifications.ContainsVisible("Pijakan batu"), "stone_land", ref total, ref passed);

                    // HUD-12: Invalid stone contact (brushing vertical side) MUST NOT record stone landing
                    yield return SpawnHud(fps, isMobile);
                    p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, -0.35f, -4.15f); p1.Player.enabled = true;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                    bool sawInvalid = false;
                    for (int f = 0; f < fps; f++) { yield return null; if (p1.StoneFlag) sawInvalid = true; if (p1.Falls > 0) break; }
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    Rec(rows, im, fps, "HUD-12", rep, !sawInvalid && p1.Falls == 1, "side_brush", ref total, ref passed);

                    // HUD-13: Island landing updates CrossingTracker.Island
                    yield return SpawnHud(fps, isMobile);
                    p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, 0.6f, 0f); p1.Player.enabled = true;
                    for (int f = 0; f < fps / 2; f++) yield return null;
                    Rec(rows, im, fps, "HUD-13", rep, p1.IslandFlag && !p1.StoneFlag, "island", ref total, ref passed);

                    // HUD-14: Water fall triggers splash & notification
                    yield return SpawnHud(fps, isMobile);
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                    int g = 0; while (p1.Falls == 0 && g++ < fps * 4) yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    Rec(rows, im, fps, "HUD-14", rep, p1.Falls == 1 && p1.WaterFx.SplashCount == 1, "water_fall", ref total, ref passed);

                    // HUD-15: Respawn feedback clears stale env/location notifications & keeps failure
                    var nm15 = new NotificationManager(new HUDSettings());
                    nm15.Enqueue("Env", NotificationCategory.Environment, FeedbackAccent.Neutral);
                    nm15.Enqueue("Jejak lintasan terputus.", NotificationCategory.Failure, FeedbackAccent.Warning);
                    nm15.ClearExpiredForRespawn();
                    Rec(rows, im, fps, "HUD-15", rep, nm15.ContainsVisible("terputus") && !nm15.ContainsVisible("Env"), "respawn_clean", ref total, ref passed);

                    // HUD-16: Crossing proof reset message when falling after stepping on stone
                    yield return SpawnHud(fps, isMobile);
                    p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, 0.5f, -3.0f); p1.Player.enabled = true;
                    for (int f = 0; f < fps / 3; f++) yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                    g = 0; while (p1.Falls == 0 && g++ < fps * 3) yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    Rec(rows, im, fps, "HUD-16", rep, !p1.StoneFlag && p1.Notifications.ContainsVisible("terputus"), "proof_lost", ref total, ref passed);

                    // HUD-17: North crossing discovery via Stones
                    yield return SpawnHud(fps, isMobile);
                    float[] jSN = { -5.80f, -2.80f, 0.20f, 3.20f }; int nj = 0; g = 0;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                    while (g++ < fps * 10)
                    {
                        float z = p1.Player.transform.position.z;
                        if (nj < jSN.Length && z >= jSN[nj] && p1.IsGrounded) { InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.Space)); yield return null; InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W)); nj++; }
                        if (z > 5.8f && p1.IsGrounded) break;
                        if (p1.Falls > 0) break;
                        yield return null;
                    }
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null; yield return null;
                    Rec(rows, im, fps, "HUD-17", rep, p1.Crossing.VerifiedNorth && p1.TraversalFeedback.DiscoveryEvents >= 1, "north_disc", ref total, ref passed);

                    // HUD-18: South crossing discovery (returning from North -> both directions verified!)
                    float[] jNS = { 5.80f, 2.80f, -0.20f, -3.20f }; nj = 0; g = 0;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.S));
                    while (g++ < fps * 10)
                    {
                        float z = p1.Player.transform.position.z;
                        if (nj < jNS.Length && z <= jNS[nj] && p1.IsGrounded) { InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.S, Key.Space)); yield return null; InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.S)); nj++; }
                        if (z < -5.8f && p1.IsGrounded) break;
                        if (p1.Falls > 0) break;
                        yield return null;
                    }
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null; yield return null;
                    Rec(rows, im, fps, "HUD-18", rep, p1.Crossing.BothDirectionsVerified && p1.Notifications.ContainsVisible("dua arah"), "both_disc", ref total, ref passed);

                    // HUD-19: Bridge crossing
                    yield return SpawnHud(fps, isMobile);
                    p1.Player.enabled = false; p1.Player.transform.position = new Vector3(-7f, 0.2f, -5.5f); p1.Player.enabled = true;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                    g = 0; while (p1.Player.transform.position.z < 6.0f && g++ < fps * 6) yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null; yield return null;
                    Rec(rows, im, fps, "HUD-19", rep, p1.TraversalFeedback.BridgeEvents >= 1 && p1.Notifications.ContainsVisible("jembatan"), "bridge", ref total, ref passed);

                    // HUD-20: Incomplete proof (reach North directly with no Stone/Island/Bridge)
                    yield return SpawnHud(fps, isMobile);
                    p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, 0.4f, 6.2f); p1.Player.enabled = true;
                    for (int f = 0; f < fps / 2; f++) yield return null;
                    Rec(rows, im, fps, "HUD-20", rep, p1.TraversalFeedback.IncompleteEvents >= 1 && p1.Notifications.ContainsVisible("belum lengkap"), "incomplete", ref total, ref passed);

                    // HUD-21: Repeated fall spam suppressed by deduplication (max 2 visible)
                    var nm21 = new NotificationManager(new HUDSettings());
                    for (int s = 0; s < 5; s++) { nm21.Enqueue("Terjatuh ke sungai.", NotificationCategory.Failure, FeedbackAccent.Warning); nm21.Tick(0.2f); }
                    Rec(rows, im, fps, "HUD-21", rep, nm21.VisibleCount == 1, $"vis={nm21.VisibleCount}", ref total, ref passed);

                    // HUD-22: Focus loss resets input cleanly while keeping HUD intact
                    FocusMethod.Invoke(p1, new object[] { false });
                    FocusMethod.Invoke(p1, new object[] { true });
                    Rec(rows, im, fps, "HUD-22", rep, p1.PlayerHUD != null && p1.TouchReader.ActiveOwnedCount == 0, "focus", ref total, ref passed);

                    // HUD-23: PlayerHUD does not overlap mobile controls (top-center vs bottom corners)
                    var bannerRect = p1.PlayerHUD.Root.transform.Find("SafeArea/LocationBanner").GetComponent<RectTransform>();
                    Rec(rows, im, fps, "HUD-23", rep, bannerRect.anchorMin.y > 0.8f && p1.MobileUI.JoystickRect.anchorMin.y < 0.2f, "no_overlap", ref total, ref passed);

                    // HUD-24: No technical data leakage in Player HUD banner/notifications
                    string combined = p1.LocationBanner.RegionTitle + " " + p1.LocationBanner.AreaSubtitle;
                    bool noTech = !combined.Contains("FPS") && !combined.Contains("XYZ") && !combined.Contains("m/s") && !combined.Contains("Coyote");
                    Rec(rows, im, fps, "HUD-24", rep, noTech && !p1.MobileSettings.ShowDebugMagnitude, "clean_player_hud", ref total, ref passed);
                }
            }
        }

        File.WriteAllLines(outPath, rows);
        Debug.Log($"[RAVELDIS_P11_008] HUD_720 COMPLETE: PASS={passed}/{total} | CSV={outPath}");
        Assert.AreEqual(720, total);
        Assert.AreEqual(720, passed);
    }

    // FX-01..FX-12 x 3 FPS (30/60/90) x 5 reps = 180 trials
    [UnityTest]
    public IEnumerator P11_008_FX_180Trials()
    {
        string outPath = Raveldis.P1.Diagnostics.RaveldisPathUtility.GetLocalOutputPath(@"Reports\AG-20261226-1435\P1-Closure\p1.1-008-fx-180.csv");
        var rows = new List<string> { "fps,scenario,rep,status,detail" };
        int total = 0, passed = 0;

        foreach (int fps in new[] { 30, 60, 90 })
        {
            for (int rep = 1; rep <= 5; rep++)
            {
                yield return SpawnHud(fps, false);

                // FX-01: Ground landing dust
                p1.LandingFx.OnLand(Vector3.zero, -6.5f, false);
                RecFx(rows, fps, "FX-01", rep, p1.LandingFx.GroundLandCount == 1 && p1.FeedbackPool.CountActiveOfKind(FeedbackKind.GroundDust) == 1, "ground_dust", ref total, ref passed);

                // FX-02: Stone landing contact
                p1.LandingFx.OnLand(new Vector3(0f, 0f, -3f), -6.5f, true);
                RecFx(rows, fps, "FX-02", rep, p1.LandingFx.StoneLandCount == 1 && p1.FeedbackPool.CountActiveOfKind(FeedbackKind.StoneContact) == 1, "stone_fx", ref total, ref passed);

                // FX-03: Intensity scales with impact vertical speed
                p1.LandingFx.OnLand(Vector3.zero, -2.0f, false); float lowI = p1.LandingFx.LastIntensity;
                p1.LandingFx.OnLand(Vector3.zero, -9.0f, false); float highI = p1.LandingFx.LastIntensity;
                RecFx(rows, fps, "FX-03", rep, highI > lowI, $"{lowI:F2}<{highI:F2}", ref total, ref passed);

                // FX-04: No repeat FX when standing idle
                int cBefore = p1.LandingFx.GroundLandCount + p1.LandingFx.StoneLandCount;
                for (int f = 0; f < 10; f++) yield return null;
                int cAfter = p1.LandingFx.GroundLandCount + p1.LandingFx.StoneLandCount;
                RecFx(rows, fps, "FX-04", rep, cBefore == cAfter, "idle_silent", ref total, ref passed);

                // FX-05: Water splash
                p1.WaterFx.OnWaterFall(new Vector3(0f, -0.85f, -4.5f));
                RecFx(rows, fps, "FX-05", rep, p1.WaterFx.SplashCount == 1 && p1.FeedbackPool.CountActiveOfKind(FeedbackKind.WaterSplash) >= 1, "splash", ref total, ref passed);

                // FX-06: Water ripple
                RecFx(rows, fps, "FX-06", rep, p1.WaterFx.RippleCount == 1 && p1.FeedbackPool.CountActiveOfKind(FeedbackKind.WaterRipple) >= 1, "ripple", ref total, ref passed);

                // FX-07: Discovery feedback pulse
                p1.DiscoveryFx.OnDiscovery(new Vector3(0f, 0.1f, 6f));
                RecFx(rows, fps, "FX-07", rep, p1.DiscoveryFx.PulseCount == 1 && p1.DiscoveryFx.PulseAlpha > 0.9f, "disc_pulse", ref total, ref passed);

                // FX-08: Pool reuse after expiry
                p1.FeedbackPool.Tick(2.0f);
                int beforeReuse = p1.FeedbackPool.ActiveCount;
                p1.LandingFx.OnLand(Vector3.zero, -5f, false);
                RecFx(rows, fps, "FX-08", rep, beforeReuse == 0 && p1.FeedbackPool.ActiveCount == 1, "reuse", ref total, ref passed);

                // FX-09: Pool exhaustion recycles oldest cleanly without exception
                for (int k = 0; k < p1.FeedbackPool.Capacity + 5; k++) p1.LandingFx.OnLand(Vector3.zero, -5f, false);
                RecFx(rows, fps, "FX-09", rep, p1.FeedbackPool.ActiveCount == p1.FeedbackPool.Capacity && p1.FeedbackPool.RecycleCount > 0, $"rec={p1.FeedbackPool.RecycleCount}", ref total, ref passed);

                // FX-10: Respawn cleanup clears discovery pulse
                p1.DiscoveryFx.OnDiscovery(Vector3.zero);
                p1.DiscoveryFx.Clear();
                RecFx(rows, fps, "FX-10", rep, p1.DiscoveryFx.PulseAlpha <= 0.001f, "respawn_fx_clean", ref total, ref passed);

                // FX-11: Disable & Enable clears active FX cleanly
                p1.enabled = false;
                bool clearedOnDisable = p1.FeedbackPool.ActiveCount == 0 && p1.DiscoveryFx.PulseAlpha <= 0.001f;
                p1.enabled = true;
                RecFx(rows, fps, "FX-11", rep, clearedOnDisable, "disable_enable", ref total, ref passed);

                // FX-12: Zero heap allocation stability after warm-up on FeedbackPool.Tick
                for (int w = 0; w < 20; w++) p1.FeedbackPool.Tick(1f / fps);
                long b0 = GC.GetAllocatedBytesForCurrentThread();
                for (int m = 0; m < 100; m++) p1.FeedbackPool.Tick(1f / fps);
                long b1 = GC.GetAllocatedBytesForCurrentThread();
                RecFx(rows, fps, "FX-12", rep, (b1 - b0) == 0L, $"alloc={b1 - b0}B", ref total, ref passed);
            }
        }

        File.WriteAllLines(outPath, rows);
        Debug.Log($"[RAVELDIS_P11_008] FX_180 COMPLETE: PASS={passed}/{total} | CSV={outPath}");
        Assert.AreEqual(180, total);
        Assert.AreEqual(180, passed);
    }

    private static void Rec(List<string> rows, string im, int fps, string sc, int rep, bool ok, string detail, ref int total, ref int passed)
    {
        total++; if (ok) passed++;
        rows.Add($"{im},{fps},{sc},{rep},{(ok ? "PASS" : "FAIL")},\"{detail}\"");
    }

    private static void RecFx(List<string> rows, int fps, string sc, int rep, bool ok, string detail, ref int total, ref int passed)
    {
        total++; if (ok) passed++;
        rows.Add($"{fps},{sc},{rep},{(ok ? "PASS" : "FAIL")},\"{detail}\"");
    }
}
