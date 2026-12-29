using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using Raveldis.P1.Character;
using Raveldis.P1.Traversal;
using Raveldis.P1.UI;
using Raveldis.P2A;
using Raveldis.P2A.River;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

/// <summary>
/// Suite pengujian otomatis P2A.1 — River Cycle &amp; Environmental Telegraph:
/// - Batas waktu deterministik 12s &amp; offset batu utara +1.2s (G8 / world.js).
/// - Hazard tick ordering (standing sweep, landing during High, jump before High, recede safe).
/// - Imunitas Island &amp; Bridge, zero false proof, anti-loop, sinkronisasi visual-hazard,
///   audit zero per-frame managed allocation, dan kompatibilitas saat coordinator nonaktif.
/// </summary>
public class HuluLarenP2ARiverCycleTests : InputTestFixture
{
    private GameObject camObj;
    private GameObject p1Obj;
    private GameObject coordObj;
    private GameObject riverObj;
    private Keyboard keyboard;

    [SetUp]
    public override void Setup()
    {
        base.Setup();
        Time.captureFramerate = 60;
        keyboard = InputSystem.AddDevice<Keyboard>();
        InputSystem.AddDevice<Mouse>();
        foreach (var es in UnityEngine.Object.FindObjectsByType<UnityEngine.EventSystems.EventSystem>(FindObjectsSortMode.None))
            es.enabled = false;
    }

    [TearDown]
    public override void TearDown()
    {
        Time.captureFramerate = 0;
        if (riverObj != null) UnityEngine.Object.DestroyImmediate(riverObj);
        if (coordObj != null) UnityEngine.Object.DestroyImmediate(coordObj);
        if (p1Obj != null) UnityEngine.Object.DestroyImmediate(p1Obj);
        if (camObj != null) UnityEngine.Object.DestroyImmediate(camObj);
        base.TearDown();
    }

    private IEnumerator SpawnWorldWithCoordinator(double startCycleTime = 0.0, bool autoAdvance = false)
    {
        camObj = new GameObject("P2A1TestCamera");
        camObj.tag = "MainCamera";
        camObj.AddComponent<Camera>();

        p1Obj = new GameObject("HuluLarenP1_P2A1Test");
        var p1 = p1Obj.AddComponent<HuluLarenP1>();

        coordObj = new GameObject("P2ACoordinator_Test");
        var coord = coordObj.AddComponent<HuluLarenP2ACoordinator>();
        coord.AutoAdvance = autoAdvance;

        yield return null;
        yield return null;

        coord.BindTo(p1);
        coord.SetCycleTime(startCycleTime);
        yield return null;
    }

    private static void Teleport(HuluLarenP1 p1, Vector3 pos)
    {
        var cc = p1.Player;
        cc.enabled = false;
        cc.transform.position = pos;
        cc.enabled = true;
        Physics.SyncTransforms();
    }

    private static IEnumerator WaitFrames(int count)
    {
        for (int i = 0; i < count; i++)
            yield return null;
    }

    private static Type ResolveRiverDressingType()
    {
        Type t = Type.GetType("Raveldis.Experiments.P12River.HuluLarenRiverDressing, Assembly-CSharp");
        Assert.IsNotNull(t, "Could not resolve HuluLarenRiverDressing from Assembly-CSharp.");
        return t;
    }

    // =========================================================================
    // 1. PURE C# MODEL BOUNDARIES, OFFSET, MULTI-CYCLE, NEGATIVE MODULO, SLOW FRAMES
    // =========================================================================

    [Test]
    public void P2A1_01_ModelBoundaries_SouthStone_Exact12sPhases()
    {
        var cases = new (double t, RiverCyclePhase expectedPhase, bool expectedHazard)[]
        {
            (0.0,  RiverCyclePhase.Low,       false),
            (5.9,  RiverCyclePhase.Low,       false),
            (6.0,  RiverCyclePhase.Telegraph, false),
            (7.9,  RiverCyclePhase.Telegraph, false),
            (8.0,  RiverCyclePhase.High,      true),
            (9.0,  RiverCyclePhase.High,      true),
            (11.9, RiverCyclePhase.High,      true),
            (12.0, RiverCyclePhase.Low,       false),
        };

        var model = new RiverCycleModel();
        foreach (var (t, expectedPhase, expectedHazard) in cases)
        {
            RiverCycleSnapshot snap = model.SetTime(t);
            Assert.AreEqual(expectedPhase, snap.South.Phase, $"South phase mismatch at t={t}");
            Assert.AreEqual(expectedHazard, snap.South.IsHazardous, $"South hazard mismatch at t={t}");
        }

        // Foam scale & water rise progression checks
        var sLow = RiverCycleModel.Evaluate(2.0).South;
        var sTelStart = RiverCycleModel.Evaluate(6.0).South;
        var sTelPeak = RiverCycleModel.Evaluate(7.95).South;
        var sHigh = RiverCycleModel.Evaluate(9.5).South;

        Assert.AreEqual(1.0f, sLow.FoamScaleMultiplier, 0.001f);
        Assert.AreEqual(RiverCycleModel.BaselineWaterY, sLow.WaterSurfaceY, 0.001f);
        Assert.Greater(sTelPeak.FoamScaleMultiplier, sTelStart.FoamScaleMultiplier);
        Assert.AreEqual(RiverCycleModel.MaxFoamScale, sHigh.FoamScaleMultiplier, 0.001f);
        Assert.Greater(sHigh.WaterSurfaceY, 0.07f, "High water Y must visually cover stone top (+0.07m).");
    }

    [Test]
    public void P2A1_02_ModelBoundaries_NorthStoneOffset_Plus1_2s_MatchesG8()
    {
        // Di G8 / world.js (Utara = z < 0), northLocal = (t + 1.2) % 12:
        // North enters Telegraph at t=4.8s, High at t=6.8s, returns to Low at t=10.8s.
        var cases = new (double t, RiverCyclePhase northPhase, RiverCyclePhase southPhase)[]
        {
            (0.0,  RiverCyclePhase.Low,       RiverCyclePhase.Low),
            (4.79, RiverCyclePhase.Low,       RiverCyclePhase.Low),
            (4.80, RiverCyclePhase.Telegraph, RiverCyclePhase.Low),
            (6.79, RiverCyclePhase.Telegraph, RiverCyclePhase.Telegraph),
            (6.80, RiverCyclePhase.High,      RiverCyclePhase.Telegraph),
            (7.40, RiverCyclePhase.High,      RiverCyclePhase.Telegraph),
            (8.00, RiverCyclePhase.High,      RiverCyclePhase.High),
            (10.79, RiverCyclePhase.High,     RiverCyclePhase.High),
            (10.80, RiverCyclePhase.Low,      RiverCyclePhase.High),
            (12.00, RiverCyclePhase.Low,      RiverCyclePhase.Low),
        };

        foreach (var (t, northPhase, southPhase) in cases)
        {
            RiverCycleSnapshot snap = RiverCycleModel.Evaluate(t);
            Assert.AreEqual(northPhase, snap.North.Phase, $"North phase mismatch at t={t} (local={snap.North.LocalTime:F3})");
            Assert.AreEqual(southPhase, snap.South.Phase, $"South phase mismatch at t={t} (local={snap.South.LocalTime:F3})");
            Assert.AreEqual(northPhase, snap.GetStoneStateForZ(+3.0f).Phase);
            Assert.AreEqual(southPhase, snap.GetStoneStateForZ(-3.0f).Phase);
        }
    }

    [Test]
    public void P2A1_03_MultiCycle_NegativeModulo_Determinism_Pause_AndSlowFrames()
    {
        // Multi-cycle wrap consistency
        for (int cycle = 0; cycle < 10; cycle++)
        {
            double baseT = cycle * 12.0;
            Assert.AreEqual(cycle, RiverCycleModel.Evaluate(baseT + 0.5).CycleIndex);
            Assert.AreEqual(RiverCyclePhase.Low, RiverCycleModel.Evaluate(baseT + 3.0).South.Phase);
            Assert.AreEqual(RiverCyclePhase.Telegraph, RiverCycleModel.Evaluate(baseT + 7.0).South.Phase);
            Assert.AreEqual(RiverCyclePhase.High, RiverCycleModel.Evaluate(baseT + 9.5).South.Phase);
        }

        // Negative modulo handling
        Assert.AreEqual(RiverCyclePhase.High, RiverCycleModel.Evaluate(-0.1).South.Phase);
        Assert.AreEqual(RiverCyclePhase.High, RiverCycleModel.Evaluate(-4.0).South.Phase);
        Assert.AreEqual(RiverCyclePhase.Telegraph, RiverCycleModel.Evaluate(-6.0).South.Phase);
        Assert.AreEqual(RiverCyclePhase.Low, RiverCycleModel.Evaluate(-12.0).South.Phase);

        // Determinism & Pause (zero/negative/NaN dt ignored)
        var mA = new RiverCycleModel(0.0);
        var mB = new RiverCycleModel(0.0);
        mA.Advance(3.5);
        mA.Advance(0.0);
        mA.Advance(-2.0);
        mA.Advance(double.NaN);
        mA.Advance(double.PositiveInfinity);
        mA.Advance(5.0); // Total = 8.5s -> High

        mB.SetTime(8.5);
        Assert.AreEqual(mB.WorldTime, mA.WorldTime, 1e-9);
        Assert.AreEqual(mB.Current.South.Phase, mA.Current.South.Phase);
        Assert.AreEqual(mB.Current.North.Phase, mA.Current.North.Phase);

        // Slow frames crossing phase boundaries directly (0 -> 7.2 -> 10.4 -> 14.1)
        var slow = new RiverCycleModel(0.0);
        Assert.AreEqual(RiverCyclePhase.Telegraph, slow.Advance(7.2).South.Phase);
        Assert.AreEqual(RiverCyclePhase.High, slow.Advance(3.2).South.Phase);
        Assert.AreEqual(RiverCyclePhase.Low, slow.Advance(3.7).South.Phase);
        Assert.AreEqual(1, slow.Current.CycleIndex);
    }

    // =========================================================================
    // 2. PLAYMODE HAZARD & RESPAWN TICK ORDERING TESTS
    // =========================================================================

    [UnityTest]
    public IEnumerator P2A1_04_StandingDuringRise_SweptImmediately_CycleNotReset_ExactFeedback()
    {
        yield return SpawnWorldWithCoordinator(startCycleTime: 2.0, autoAdvance: false);
        var p1 = p1Obj.GetComponent<HuluLarenP1>();
        var coord = coordObj.GetComponent<HuluLarenP2ACoordinator>();

        // Rekam lastSafePosition dinamis di tepi selatan
        Vector3 safeBank = new Vector3(-2.0f, 0.08f, -7.8f);
        Teleport(p1, safeBank);
        yield return WaitFrames(4);
        Assert.IsTrue(p1.HasValidSafePosition);

        // Berdiri aman pada Batu Selatan saat Telegraph akhir (t=7.9s)
        coord.SetCycleTime(7.9);
        Teleport(p1, new Vector3(0f, 0.14f, -3.0f));
        yield return WaitFrames(4);
        Assert.AreEqual(0, p1.RiverFalls, "Player must remain safe on stone during Telegraph.");
        Assert.AreEqual("Stone", p1.LastSupportSurface);
        Assert.IsTrue(p1.StoneFlag);

        // Naik ke High (t=8.1s) saat pemain berdiri di batu -> langsung tersapu pada tick pertama!
        double timeAtHigh = 8.1;
        coord.SetCycleTime(timeAtHigh);
        yield return null;

        Assert.AreEqual(1, p1.RiverFalls, "Standing player must be swept immediately when High starts.");
        Assert.AreEqual(FallCause.River, p1.LastFallCause);
        Assert.IsFalse(p1.StoneFlag, "Active Stone trace must reset on sweep.");
        Assert.AreEqual(timeAtHigh, coord.Model.WorldTime, 1e-6, "River cycle must NOT reset on respawn.");
        Assert.Less(Vector3.Distance(p1.Player.transform.position, p1.LastSafePosition), 0.35f, "Must respawn to dynamic lastSafePosition.");
        Assert.Greater(p1.WaterFx.SplashCount, 0);
        Assert.AreEqual(-3.0f, p1.WaterFx.LastSplashPosition.z, 0.9f, "Splash must sync with actual stone water contact.");
        Assert.AreEqual(HuluLarenP2ACoordinator.FloodHazardFeedbackMessage, p1.Notifications.Visible[0].Message);
    }

    [UnityTest]
    public IEnumerator P2A1_05_LandingDuringHigh_SweptOnSameTick_ZeroFalseStoneProof_ZeroSafeLandingFx()
    {
        yield return SpawnWorldWithCoordinator(startCycleTime: 2.0, autoAdvance: false);
        var p1 = p1Obj.GetComponent<HuluLarenP1>();
        var coord = coordObj.GetComponent<HuluLarenP2ACoordinator>();

        // Rekam titik aman di tepi selatan
        Teleport(p1, new Vector3(2.0f, 0.08f, -7.8f));
        yield return WaitFrames(4);

        // Catat jumlah landing FX batu sebelum jatuh ke batu saat High
        int landBefore = p1.LandingFx.StoneLandCount;
        Assert.IsFalse(p1.StoneFlag);

        // Set High (t=9.2s) lalu jatuhkan pemain dari udara tepat ke atas Batu Selatan
        coord.SetCycleTime(9.2);
        Teleport(p1, new Vector3(0f, 0.65f, -3.0f));

        bool swept = false;
        bool everHadStoneProof = false;
        int maxLandObserved = landBefore;
        for (int i = 0; i < 35; i++)
        {
            yield return null;
            if (p1.StoneFlag) everHadStoneProof = true;
            if (p1.LandingFx.StoneLandCount > maxLandObserved) maxLandObserved = p1.LandingFx.StoneLandCount;
            if (p1.RiverFalls > 0)
            {
                swept = true;
                break;
            }
        }

        Assert.IsTrue(swept, "Player landing on Stone during High must be swept on the landing tick.");
        Assert.IsFalse(everHadStoneProof, "Landing on flooded stone must NEVER set Stone proof before respawn.");
        Assert.AreEqual(landBefore, maxLandObserved, "Safe stone landing FX must NOT trigger when swept on High.");
        Assert.AreEqual(FallCause.River, p1.LastFallCause);
        Assert.AreEqual(HuluLarenP2ACoordinator.FloodHazardFeedbackMessage, p1.Notifications.Visible[0].Message);
    }

    [UnityTest]
    public IEnumerator P2A1_06_JumpBeforeHigh_RemainsSafeWhileAirborneOverStone()
    {
        yield return SpawnWorldWithCoordinator(startCycleTime: 7.75, autoAdvance: false);
        var p1 = p1Obj.GetComponent<HuluLarenP1>();
        var coord = coordObj.GetComponent<HuluLarenP2ACoordinator>();

        // Berdiri pada batu saat Telegraph akhir
        Teleport(p1, new Vector3(0f, 0.14f, -3.0f));
        yield return WaitFrames(4);
        Assert.AreEqual(0, p1.RiverFalls);

        // Tekan lompat + maju ke Utara (menuju Island) SEBELUM High mulai
        Press(keyboard.wKey);
        Press(keyboard.spaceKey);
        yield return null;
        Release(keyboard.spaceKey);

        // Saat karakter sudah mengudara tepat di atas footprint batu, aktifkan High (t=8.3s)
        Assert.IsFalse(p1.IsGrounded, "Character should be airborne after jump.");
        coord.SetCycleTime(8.3);

        // Lanjutkan beberapa frame di udara di atas batu -> tidak boleh kena false positive horizontal!
        for (int i = 0; i < 6; i++)
        {
            yield return null;
            if (!p1.IsGrounded)
                Assert.AreEqual(0, p1.RiverFalls, "Airborne player above stone must NOT be swept by horizontal footprint.");
        }
        Release(keyboard.wKey);
    }

    [UnityTest]
    public IEnumerator P2A1_07_LandingAfterRecede_SafeAndRecordsStoneProof()
    {
        yield return SpawnWorldWithCoordinator(startCycleTime: 10.5, autoAdvance: false);
        var p1 = p1Obj.GetComponent<HuluLarenP1>();
        var coord = coordObj.GetComponent<HuluLarenP2ACoordinator>();

        // Tunggu air surut ke siklus berikutnya (t=12.5s -> Low)
        coord.SetCycleTime(12.5);
        Teleport(p1, new Vector3(0f, 0.55f, -3.0f));
        yield return WaitFrames(18);

        Assert.AreEqual(0, p1.RiverFalls, "Landing on stone after water recedes to Low must be safe.");
        Assert.AreEqual("Stone", p1.LastSupportSurface);
        Assert.IsTrue(p1.StoneFlag, "Safe stone landing after recede must record Stone proof.");
    }

    [UnityTest]
    public IEnumerator P2A1_08_NoFalsePositiveBesideStone_AndNorthOffsetGameplayDifferentiation()
    {
        yield return SpawnWorldWithCoordinator(startCycleTime: 7.4, autoAdvance: false);
        var p1 = p1Obj.GetComponent<HuluLarenP1>();
        var coord = coordObj.GetComponent<HuluLarenP2ACoordinator>();

        // 1. Berdiri di tepi daratan dekat batu saat High (t=9.5s) -> nol false positive
        coord.SetCycleTime(9.5);
        Teleport(p1, new Vector3(0f, 0.08f, -5.6f));
        yield return WaitFrames(6);
        Assert.AreEqual(0, p1.RiverFalls, "Standing beside stone on bank during High must not false-trigger.");

        // 2. Uji perbedaan offset +1.2s pada t=7.4s: South = Telegraph (aman), North = High (berbahaya!)
        coord.SetCycleTime(7.4);
        Teleport(p1, new Vector3(0f, 0.14f, -3.0f));
        yield return WaitFrames(5);
        Assert.AreEqual(0, p1.RiverFalls, "South stone at t=7.4s (Telegraph) must remain safe.");

        // Rekam safe bank lalu pindah ke North stone pada t=7.4s (North local = 8.6s = High!)
        Teleport(p1, new Vector3(-1.5f, 0.08f, -7.8f));
        yield return WaitFrames(4);
        Teleport(p1, new Vector3(0f, 0.14f, 3.0f));
        yield return WaitFrames(3);
        Assert.AreEqual(1, p1.RiverFalls, "North stone at t=7.4s (local 8.6s High) must sweep player due to +1.2s offset.");
    }

    [UnityTest]
    public IEnumerator P2A1_09_IslandImmunity_And_BridgeImmunity_DuringHigh()
    {
        yield return SpawnWorldWithCoordinator(startCycleTime: 8.5, autoAdvance: false);
        var p1 = p1Obj.GetComponent<HuluLarenP1>();
        var coord = coordObj.GetComponent<HuluLarenP2ACoordinator>();

        // Island immunity melintasi seluruh fase High (t=8.5, 9.5, 10.5, 11.5)
        Teleport(p1, new Vector3(0f, 0.16f, 0.0f));
        foreach (double t in new[] { 8.5, 9.5, 10.5, 11.5 })
        {
            coord.SetCycleTime(t);
            yield return WaitFrames(4);
            Assert.AreEqual(0, p1.RiverFalls, $"Island must be immune during High at t={t}");
            Assert.AreEqual("Island", p1.LastSupportSurface);
        }

        // Bridge immunity melintasi seluruh fase High
        Teleport(p1, new Vector3(-7.0f, 0.14f, 0.0f));
        foreach (double t in new[] { 8.5, 9.5, 10.5, 11.5 })
        {
            coord.SetCycleTime(t);
            yield return WaitFrames(4);
            Assert.AreEqual(0, p1.RiverFalls, $"Bridge must be immune during High at t={t}");
            Assert.AreEqual("Bridge", p1.LastSupportSurface);
        }
    }

    [UnityTest]
    public IEnumerator P2A1_10_ActiveTraceResetOnSweep_PreservesVerifiedProgress_NoRespawnLoop()
    {
        yield return SpawnWorldWithCoordinator(startCycleTime: 2.0, autoAdvance: false);
        var p1 = p1Obj.GetComponent<HuluLarenP1>();
        var coord = coordObj.GetComponent<HuluLarenP2ACoordinator>();

        // 1. Selesaikan penyeberangan sah ke Utara saat Surut (South -> Stone -> Island -> North)
        Teleport(p1, new Vector3(0f, 0.14f, -3.0f));
        yield return WaitFrames(4);
        Teleport(p1, new Vector3(0f, 0.16f, 0.0f));
        yield return WaitFrames(4);
        Teleport(p1, new Vector3(0f, 0.14f, 7.5f));
        yield return WaitFrames(4);
        Assert.IsTrue(p1.Crossing.VerifiedNorth, "VerifiedNorth should be earned on clean Low crossing.");

        // 2. Mulai lintasan balik (injak Island), lalu tersapu di Stone_South saat High
        Teleport(p1, new Vector3(0f, 0.16f, 0.0f));
        yield return WaitFrames(4);
        Assert.IsTrue(p1.IslandFlag);

        coord.SetCycleTime(9.3);
        Teleport(p1, new Vector3(0f, 0.14f, -3.0f));
        yield return WaitFrames(3);

        Assert.AreEqual(1, p1.RiverFalls);
        Assert.IsFalse(p1.IslandFlag, "Active partial trace must reset on sweep.");
        Assert.IsFalse(p1.StoneFlag, "Active stone flag must reset on sweep.");
        Assert.IsTrue(p1.Crossing.VerifiedNorth, "Persistent VerifiedNorth must NOT be erased by sweep.");

        // 3. Tunggu 15 frame setelah respawn -> tidak boleh ada respawn loop!
        int fallsAfter = p1.RiverFalls;
        yield return WaitFrames(15);
        Assert.AreEqual(fallsAfter, p1.RiverFalls, "Respawn must settle cleanly without loop.");
    }

    [UnityTest]
    public IEnumerator P2A1_11_VisualHazardSync_AndZeroPerFrameManagedAllocation()
    {
        yield return SpawnWorldWithCoordinator(startCycleTime: 2.0, autoAdvance: false);
        var coord = coordObj.GetComponent<HuluLarenP2ACoordinator>();

        Type riverType = ResolveRiverDressingType();
        riverObj = new GameObject("P12River_P2A1SyncTest");
        var river = riverObj.AddComponent(riverType);
        yield return WaitFrames(3);

        PropertyInfo isDrivenProp = riverType.GetProperty("IsCoordinatorDriven");
        PropertyInfo southFoamProp = riverType.GetProperty("SouthFoamScaleX");
        PropertyInfo southSwellProp = riverType.GetProperty("SouthSwellSurfaceY");
        PropertyInfo lastSnapProp = riverType.GetProperty("LastAppliedSnapshot");
        Assert.IsNotNull(isDrivenProp);
        Assert.IsTrue((bool)isDrivenProp.GetValue(river), "RiverDressing must bind to active P2A coordinator.");

        // Low (t=2.0s)
        coord.SetCycleTime(2.0);
        yield return null;
        float foamLow = (float)southFoamProp.GetValue(river);
        var snapLow = (RiverCycleSnapshot)lastSnapProp.GetValue(river);
        Assert.AreEqual(RiverCyclePhase.Low, snapLow.South.Phase);

        // Telegraph Peak (t=7.9s) -> foam membesar mendekati 1.42x
        coord.SetCycleTime(7.9);
        yield return null;
        float foamTel = (float)southFoamProp.GetValue(river);
        var snapTel = (RiverCycleSnapshot)lastSnapProp.GetValue(river);
        Assert.AreEqual(RiverCyclePhase.Telegraph, snapTel.South.Phase);
        Assert.Greater(foamTel, foamLow * 1.25f, "Foam ring must visibly expand during Telegraph.");

        // High (t=9.5s) -> swell menutupi batu (> +0.07m) dan snapshot identik dengan coordinator
        coord.SetCycleTime(9.5);
        yield return null;
        float swellHighY = (float)southSwellProp.GetValue(river);
        var snapHigh = (RiverCycleSnapshot)lastSnapProp.GetValue(river);
        Assert.AreEqual(coord.CurrentSnapshot.WorldTime, snapHigh.WorldTime, 1e-6);
        Assert.AreEqual(RiverCyclePhase.High, snapHigh.South.Phase);
        Assert.Greater(swellHighY, 0.07f, "High water swell visual must cover stone top (+0.07m).");

        // Recede -> kembali ke Low (t=12.5s)
        coord.SetCycleTime(12.5);
        yield return null;
        float foamReceded = (float)southFoamProp.GetValue(river);
        Assert.Less(foamReceded, foamTel * 0.85f, "Foam ring must return to calm baseline when receding to Low.");

        // Audit alokasi terkelola (managed allocation):
        // - Warmup: 60 frame/tick
        // - Steady-state: 600 frame/tick @ dt=0.0625s -> 37.5 detik (> 3 siklus penuh 12s mencakup Low, Telegraph, High & semua transisi)
        // - Pengukuran terpisah per komponen (GC.GetAllocatedBytesForCurrentThread) + keseluruhan frame Unity (ProfilerRecorder "GC Allocated In Frame").
        const int warmupSteps = 60;
        const int steadySteps = 750;
        const double stepDt = 0.05; // 750 * 0.05s = 37.5s = 3.125 full 12s cycles (matches MovementSettings.MaxDeltaTime)

        MethodInfo applyMethod = riverType.GetMethod("ApplyRiverCycleSnapshot");
        Assert.IsNotNull(applyMethod);
        Action<RiverCycleSnapshot> applyAction = (Action<RiverCycleSnapshot>)Delegate.CreateDelegate(typeof(Action<RiverCycleSnapshot>), river, applyMethod);

        bool threadAllocSupported = TryMeasureThreadAllocatedBytes(out _);
        long modelBytes = -1;
        long snapshotBytes = -1;
        long riverDressingBytes = -1;
        long coordinatorBytes = -1;

        var precomputed = new RiverCycleSnapshot[steadySteps];
        var prepModel = new RiverCycleModel(0.0);
        for (int i = 0; i < steadySteps; i++)
            precomputed[i] = prepModel.Advance(stepDt);

        if (threadAllocSupported)
        {
            // 1. RiverCycleModel isolated
            var benchModel = new RiverCycleModel(0.0);
            for (int i = 0; i < warmupSteps; i++)
                benchModel.Advance(stepDt);
            long b0 = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < steadySteps; i++)
                benchModel.Advance(stepDt);
            modelBytes = GC.GetAllocatedBytesForCurrentThread() - b0;

            // 2. RiverCycleSnapshot isolated
            float sinkVal = 0f;
            for (int i = 0; i < warmupSteps; i++)
            {
                RiverCycleSnapshot s = precomputed[i];
                sinkVal += s.GetStoneStateForZ(-3f).WaterSurfaceY + s.GetStoneStateForZ(3f).WaterSurfaceY;
            }
            long b1 = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < steadySteps; i++)
            {
                RiverCycleSnapshot s = precomputed[i];
                sinkVal += s.GetStoneStateForZ(-3f).WaterSurfaceY + s.GetStoneStateForZ(3f).WaterSurfaceY;
            }
            snapshotBytes = GC.GetAllocatedBytesForCurrentThread() - b1;
            Assert.IsFalse(float.IsNaN(sinkVal));

            // 3. HuluLarenRiverDressing isolated
            for (int i = 0; i < warmupSteps; i++)
                applyAction(precomputed[i]);
            long b2 = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < steadySteps; i++)
                applyAction(precomputed[i]);
            riverDressingBytes = GC.GetAllocatedBytesForCurrentThread() - b2;

            // 4. HuluLarenP2ACoordinator isolated (AdvanceCycle + OnSnapshotUpdated + EvaluateSupportHazard South & North)
            Vector3 southProbe = new Vector3(0f, 0.07f, -3.0f);
            Vector3 northProbe = new Vector3(0f, 0.07f, 3.0f);
            coord.ResetCycle(0.0);
            int hazardHits = 0;
            for (int i = 0; i < warmupSteps; i++)
            {
                coord.AdvanceCycle(stepDt);
                if (coord.EvaluateSupportHazard("Stone", southProbe, out _, out _)) hazardHits++;
                if (coord.EvaluateSupportHazard("Stone", northProbe, out _, out _)) hazardHits++;
            }
            long b3 = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < steadySteps; i++)
            {
                coord.AdvanceCycle(stepDt);
                if (coord.EvaluateSupportHazard("Stone", southProbe, out _, out _)) hazardHits++;
                if (coord.EvaluateSupportHazard("Stone", northProbe, out _, out _)) hazardHits++;
            }
            coordinatorBytes = GC.GetAllocatedBytesForCurrentThread() - b3;
            Assert.Greater(hazardHits, 0, "Steady-state 3+ cycles must exercise High hazard branch.");
        }

        // 5. Whole Unity frame via ProfilerRecorder("GC Allocated In Frame") across 60 warmup + 750 steady frames (>3 full cycles)
        int prevCaptureRate = Time.captureFramerate;
        Time.captureFramerate = 20; // 0.05s per frame -> 750 frames = 37.5s (3.125 full 12s cycles)
        coord.ResetCycle(0.0);
        coord.AutoAdvance = true;

        bool frameRecorderValid = false;
        long frameTotalBytes = -1;
        long frameMaxBytes = -1;
        int frameNonZeroCount = 0;
        double startWorldTime = 0.0;
        double endWorldTime = 0.0;

        using (var gcFrameRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame"))
        {
            frameRecorderValid = gcFrameRecorder.Valid;
            for (int i = 0; i < warmupSteps; i++)
                yield return null;

            startWorldTime = coord.Model.WorldTime;
            if (frameRecorderValid)
            {
                frameTotalBytes = 0;
                frameMaxBytes = 0;
            }
            for (int i = 0; i < steadySteps; i++)
            {
                yield return null;
                if (frameRecorderValid)
                {
                    long v = gcFrameRecorder.LastValue;
                    frameTotalBytes += v;
                    if (v > frameMaxBytes) frameMaxBytes = v;
                    if (v > 0) frameNonZeroCount++;
                }
            }
            endWorldTime = coord.Model.WorldTime;
        }

        coord.AutoAdvance = false;
        Time.captureFramerate = prevCaptureRate;

        double coveredCycles = (endWorldTime - startWorldTime) / RiverCycleModel.CycleDurationSeconds;
        Debug.Log(
            $"[RAVELDIS_P2A1_ALLOC_AUDIT] warmup={warmupSteps} steady={steadySteps} threadAllocSupported={threadAllocSupported} | " +
            $"model={modelBytes}B | snapshot={snapshotBytes}B | riverDressing={riverDressingBytes}B | coordinator={coordinatorBytes}B | " +
            $"unityFrameRecorderValid={frameRecorderValid} | unityFrame_total={frameTotalBytes}B | unityFrame_max={frameMaxBytes}B | unityFrame_nonZero={frameNonZeroCount}/{steadySteps} | cyclesCovered={coveredCycles:F2}");

        Assert.GreaterOrEqual(coveredCycles, 3.0, "Steady-state frame measurement must span at least 3 full 12s cycles.");
        if (threadAllocSupported)
        {
            Assert.AreEqual(0L, modelBytes, $"RiverCycleModel allocated {modelBytes}B over {steadySteps} steady ticks.");
            Assert.AreEqual(0L, snapshotBytes, $"RiverCycleSnapshot allocated {snapshotBytes}B over {steadySteps} steady ticks.");
            Assert.AreEqual(0L, riverDressingBytes, $"HuluLarenRiverDressing allocated {riverDressingBytes}B over {steadySteps} steady ticks.");
            Assert.AreEqual(0L, coordinatorBytes, $"HuluLarenP2ACoordinator allocated {coordinatorBytes}B over {steadySteps} steady ticks.");
        }
    }

    private static bool TryMeasureThreadAllocatedBytes(out long bytes)
    {
        try
        {
            bytes = GC.GetAllocatedBytesForCurrentThread();
            return bytes >= 0;
        }
        catch
        {
            bytes = -1;
            return false;
        }
    }

    [UnityTest]
    public IEnumerator P2A1_12_CoordinatorInactiveCompatibility_RC3BehaviorPreserved()
    {
        yield return SpawnWorldWithCoordinator(startCycleTime: 9.5, autoAdvance: false);
        var p1 = p1Obj.GetComponent<HuluLarenP1>();
        var coord = coordObj.GetComponent<HuluLarenP2ACoordinator>();

        // Nonaktifkan coordinator meskipun model berada di waktu High (t=9.5s)
        coord.enabled = false;
        yield return null;

        Teleport(p1, new Vector3(0f, 0.14f, -3.0f));
        yield return WaitFrames(6);

        Assert.AreEqual(0, p1.RiverFalls, "With P2A coordinator disabled, stone must behave safely as in RC3.");
        Assert.AreEqual("Stone", p1.LastSupportSurface);
        Assert.IsTrue(p1.StoneFlag);
    }
}
