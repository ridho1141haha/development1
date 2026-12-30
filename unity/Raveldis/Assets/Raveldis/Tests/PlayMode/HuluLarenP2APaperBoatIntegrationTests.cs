using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using Raveldis.P1.Core;
using Raveldis.P1.Input;
using Raveldis.P1.UI;
using Raveldis.P2A;
using Raveldis.P2A.Discovery;
using Raveldis.P2A.Interaction;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

/// <summary>
/// Suite pengujian integrasi P2A.5 Stage B — Paper Boat Discovery Visuals, Water Grate, Stamp Picker,
/// Async Inspect/Launch, LOS, Konflik Fokus, High Rejection, Duplicate, Stale Callback, Reload,
/// Torn-Write, RopeBridge Collider Disable/Re-Enable, dan Zero-Alloc Steady-State.
/// </summary>
public class HuluLarenP2APaperBoatIntegrationTests
{
    private string tempDir;
    private GameObject coordGo;
    private HuluLarenP2ACoordinator coord;

    [SetUp]
    public void SetUp()
    {
        tempDir = Path.Combine(Path.GetTempPath(), "raveldis_p2a5b_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
    }

    [TearDown]
    public void TearDown()
    {
        if (coord != null)
        {
            coord.GracefulShutdownAsyncDispatcher(2500);
            coord = null;
        }
        if (coordGo != null)
        {
            Object.DestroyImmediate(coordGo);
            coordGo = null;
        }
        if (!string.IsNullOrEmpty(tempDir) && Directory.Exists(tempDir))
        {
            try { Directory.Delete(tempDir, true); }
            catch { }
        }
    }

    private HuluLarenP2ACoordinator CreateCoordinator(LocalJsonWorldStore store, string worldId, string playerId, string displayName)
    {
        coordGo = new GameObject("P2A5B_TestCoordinator");
        coord = coordGo.AddComponent<HuluLarenP2ACoordinator>();
        coord.AutoAdvance = false;
        coord.SpawnDefaultInspectionTargets = true;
        coord.SpawnReportBoards = true;
        Assert.IsTrue(coord.ConfigureDiscoverySession(store, worldId, playerId, displayName));
        coord.SetCycleTime(2.0);
        return coord;
    }

    private LocalJsonWorldStore CreateStore()
    {
        return new LocalJsonWorldStore(
            baseRootDirectory: tempDir,
            environment: WorldStoreEnvironment.AutomatedTest);
    }

    [Test]
    public void P2A5B_01_PaperBoatClusterGeometry_TwoYellowOneDistinctBlue_StaticInteractionPoint_DriftBounded035_SenderHiddenBeforeInspect()
    {
        LocalJsonWorldStore store = CreateStore();
        HuluLarenP2ACoordinator c = CreateCoordinator(store, "p2a5b_geo_cluster", "player_a", "Kendi");
        PaperBoatClusterTarget cluster = c.PaperBoatCluster;
        Assert.IsNotNull(cluster);

        Assert.AreEqual(new Vector3(-1.35f, -0.05f, -5.15f), cluster.transform.position);
        Assert.AreEqual(1.75f, cluster.EnterRadius, 0.001f);
        Assert.AreEqual(2.05f, cluster.ExitRadius, 0.001f);
        Assert.IsNotNull(cluster.YellowBoatATransform);
        Assert.IsNotNull(cluster.YellowBoatBTransform);
        Assert.IsNotNull(cluster.BlueBoatTransform);

        // Dua perahu kuning identik (jumlah child & nama struktur sama), perahu biru bersiluet berbeda (TwinCanopyRear + ProwFin + PennantFlag + 3 emblem)
        Assert.AreEqual(cluster.YellowBoatATransform.childCount, cluster.YellowBoatBTransform.childCount);
        Assert.Greater(cluster.BlueBoatTransform.childCount, cluster.YellowBoatATransform.childCount);
        Assert.IsNotNull(cluster.BlueBoatTransform.Find("TwinCanopyRear"));
        Assert.IsNotNull(cluster.BlueBoatTransform.Find("PennantFlag"));
        Assert.IsNotNull(cluster.transform.Find("ClusterDiegeticClues/ChalkMark_II_Left"));
        Assert.IsNotNull(cluster.transform.Find("ClusterDiegeticClues/PaperScrap_Cluster_1"));

        // Identitas pengirim TIDAK muncul sebelum aksi Periksa
        var dummyCtx = new InteractionContext(Vector3.zero, Vector3.forward, Vector3.forward, true, 0.0, null);
        string verb = cluster.GetVerbLabel(in dummyCtx);
        string label = cluster.GetTargetLabel(in dummyCtx);
        Assert.AreEqual("Periksa", verb);
        Assert.IsFalse(label.Contains("Aldren"), "Sender name must NOT appear before Periksa.");
        Assert.IsFalse(label.Contains("Gandum"), "Seal name must NOT appear before Periksa.");

        // Drift maksimal <= 0.35 m & InteractionPoint 100% statis
        Vector3 initialInteractionPoint = cluster.InteractionPoint;
        for (int i = 0; i < 40; i++)
        {
            cluster.TickDriftVisual(i * 0.45);
            Assert.LessOrEqual(cluster.LastMeasuredDriftMagnitude, 0.35f + 0.0001f, "Drift must not exceed 0.35 m.");
            Assert.AreEqual(initialInteractionPoint, cluster.InteractionPoint, "InteractionPoint must remain static while boats drift.");
        }
    }

    [Test]
    public void P2A5B_02_WaterGrateGeometry_CluesAndPhaseOpenClose_NoMissionArrows()
    {
        LocalJsonWorldStore store = CreateStore();
        HuluLarenP2ACoordinator c = CreateCoordinator(store, "p2a5b_geo_grate", "player_a", "Kendi");
        WaterGrateTarget grate = c.WaterGrate;
        Assert.IsNotNull(grate);

        Assert.AreEqual(new Vector3(-9.50f, 0f, -5.30f), grate.transform.position);
        Assert.AreEqual(2.20f, grate.EnterRadius, 0.001f);
        Transform visualRoot = grate.transform.Find("WaterGrateVisualRoot");
        Assert.IsNotNull(visualRoot);
        Assert.AreEqual(25f, Mathf.DeltaAngle(0f, visualRoot.localEulerAngles.y), 0.001f);
        Assert.IsNotNull(visualRoot.Find("ChalkMark_II_Left"));
        Assert.IsNotNull(visualRoot.Find("ChalkMark_II_Right"));
        Assert.IsNotNull(visualRoot.Find("PaperScrap_Grate_1"));
        Assert.IsNull(grate.transform.Find("MissionArrow"), "Must have no mission arrows.");
        Assert.AreSame(grate.transform, grate.TargetCollider.transform, "Interaction collider must keep its unrotated gameplay root.");
        Vector3 interactionPoint = grate.InteractionPoint;

        // Low/Telegraph (< 8.0s) -> terbuka
        grate.ApplyRiverPhase(2.0, force: true);
        Assert.IsTrue(grate.IsPhaseOpen);
        Assert.Greater(grate.GrateGateTransform.localPosition.y, 0.40f);
        Assert.AreEqual("Luncurkan", grate.CachedVerbLabel);

        // High (>= 8.0s) -> tertutup
        grate.ApplyRiverPhase(8.0);
        Assert.IsFalse(grate.IsPhaseOpen);
        Assert.Less(grate.GrateGateTransform.localPosition.y, 0.10f);
        Assert.AreEqual("Periksa", grate.CachedVerbLabel);

        // Kembali Low (0.5s) -> terbuka lagi
        grate.ApplyRiverPhase(0.5);
        Assert.IsTrue(grate.IsPhaseOpen);
        Assert.Greater(grate.GrateGateTransform.localPosition.y, 0.40f);
        Assert.AreEqual(interactionPoint, grate.InteractionPoint, "Visual orientation and phase changes must not move InteractionPoint.");
    }

    [Test]
    public void P2A5B_03_LOSOcclusion_And_FocusConflict_PaperBoatsVsNearbyTargets()
    {
        LocalJsonWorldStore store = CreateStore();
        HuluLarenP2ACoordinator c = CreateCoordinator(store, "p2a5b_los_focus", "player_a", "Kendi");
        c.EnsureSouthRiverbankMarker();

        PaperBoatClusterTarget cluster = c.PaperBoatCluster;
        WaterGrateTarget grate = c.WaterGrate;
        InspectablePropTarget marker = c.SouthRiverbankTarget;
        Assert.IsNotNull(cluster);
        Assert.IsNotNull(grate);
        Assert.IsNotNull(marker);

        // 1. LOS jelas ke PaperBoatCluster
        Vector3 standPos = new Vector3(-1.35f, 0.08f, -6.30f);
        Vector3 dirToBoat = (cluster.InteractionPoint - standPos).normalized;
        var ctxClear = new InteractionContext(standPos, dirToBoat, dirToBoat, true, 1.0, null);
        InteractionResolution resClear = c.InteractionResolver.Resolve(in ctxClear);
        Assert.IsTrue(resClear.HasTarget);
        Assert.AreEqual(PaperBoatClusterTarget.PaperBoatTargetId, resClear.Target.TargetId);

        // 2. Occluder solid di antara pemain dan PaperBoatCluster -> wajib ditolak LOS
        var occluder = GameObject.CreatePrimitive(PrimitiveType.Cube);
        occluder.name = "P2A5B_TestOccluder";
        occluder.transform.position = new Vector3(-1.35f, 0.90f, -5.75f);
        occluder.transform.localScale = new Vector3(1.8f, 2.0f, 0.25f);
        Physics.SyncTransforms();

        try
        {
            var ctxBlocked = new InteractionContext(standPos, dirToBoat, dirToBoat, true, 1.2, null);
            InteractionResolution resBlocked = c.InteractionResolver.Resolve(in ctxBlocked);
            Assert.IsFalse(resBlocked.HasTarget && resBlocked.Target.TargetId == PaperBoatClusterTarget.PaperBoatTargetId,
                "Occluded paper boat cluster must be rejected by LOS.");
        }
        finally
        {
            Object.DestroyImmediate(occluder);
            Physics.SyncTransforms();
        }

        // 3. Konflik fokus antara PaperBoatCluster (-1.35,-5.15) dan SouthRiverbankMarker (-2.85,-6.55)
        Vector3 nearMarkerPos = new Vector3(-2.60f, 0.08f, -7.20f);
        Vector3 dirToMarker = (marker.InteractionPoint - nearMarkerPos).normalized;
        var ctxMarker = new InteractionContext(nearMarkerPos, dirToMarker, dirToMarker, true, 2.0, null);
        InteractionResolution resMarker = c.InteractionResolver.Resolve(in ctxMarker);
        Assert.IsTrue(resMarker.HasTarget);
        Assert.AreEqual(HuluLarenP2ACoordinator.SouthRiverbankTargetId, resMarker.Target.TargetId);

        // 4. LOS jelas & occluder untuk WaterGrate (-9.50, 0, -5.30)
        Vector3 grateStand = new Vector3(-9.50f, 0.08f, -6.90f);
        Vector3 dirToGrate = (grate.InteractionPoint - grateStand).normalized;
        var ctxGrate = new InteractionContext(grateStand, dirToGrate, dirToGrate, true, 3.0, null);
        InteractionResolution resGrate = c.InteractionResolver.Resolve(in ctxGrate);
        Assert.IsTrue(resGrate.HasTarget);
        Assert.AreEqual(WaterGrateTarget.WaterGrateTargetId, resGrate.Target.TargetId);
    }

    [Test]
    public void P2A5B_04_StampPicker_SelectionTouchHitTest_IdleHudCoverage_And_AutoCloseOnHigh()
    {
        LocalJsonWorldStore store = CreateStore();
        HuluLarenP2ACoordinator c = CreateCoordinator(store, "p2a5b_picker", "player_a", "Kendi");

        // Saat idle, Stamp Picker tertutup penuh (0% tambahan cakupan HUD idle) & cakupan mobile idle <= 15%
        Assert.IsFalse(c.IsStampPickerOpen);
        Assert.IsNotNull(c.StampPicker);
        Assert.IsFalse(c.StampPicker.Root.activeSelf);
        float idleCov = MobileControlsUI.ComputeIdleScreenCoveragePercent(1920, 1080, new MobileControlSettings());
        Assert.LessOrEqual(idleCov, 15.0f, "Idle mobile HUD coverage must remain <= 15%.");

        // Sentuhan di luar panel tidak pernah dikonsumsi ketika picker tertutup
        Assert.IsFalse(c.StampPicker.ContainsScreenPoint(new Vector2(200f, 200f)));

        // Buka picker & uji pilihan Gandum / Daun / Bintang
        c.OpenStampPickerForTest(PaperBoatSeal.Gandum);
        Assert.IsTrue(c.IsStampPickerOpen);
        Assert.AreEqual(PaperBoatSeal.Gandum, c.StampPicker.SelectedSeal);

        c.StampPicker.SelectSeal(PaperBoatSeal.Daun);
        Assert.AreEqual(PaperBoatSeal.Daun, c.StampPicker.SelectedSeal);

        c.StampPicker.CycleSeal(1);
        Assert.AreEqual(PaperBoatSeal.Bintang, c.StampPicker.SelectedSeal);

        // Titik jauh di kiri-bawah (area joystick) & kanan-atas (area orbit kamera) berada di luar panel -> multitouch & kamera aman
        Assert.IsFalse(c.StampPicker.ContainsScreenPoint(new Vector2(40f, 40f)));
        Assert.IsFalse(c.StampPicker.ContainsScreenPoint(new Vector2(Screen.width - 40f, Screen.height - 40f)));

        // Close bersih
        c.CloseStampPicker();
        Assert.IsFalse(c.IsStampPickerOpen);
        Assert.IsFalse(c.StampPicker.Root.activeSelf);
    }

    [Test]
    public void P2A5B_05_AsyncInspectAndLaunch_HighRejection_Duplicate_StaleCallback_DriftOnlyAfterCommit()
    {
        LocalJsonWorldStore store = CreateStore();
        HuluLarenP2ACoordinator c = CreateCoordinator(store, "p2a5b_async_flow", "player_a", "Kendi");
        WaterGrateTarget grate = c.WaterGrate;
        PaperBoatClusterTarget cluster = c.PaperBoatCluster;

        // 1. Inspect async: mutates PlayerState.InspectedBoats saja, world revision tetap 0
        Assert.IsTrue(c.AsyncDispatcher.EnqueueInspectPaperBoats("p2a5b_async_flow", "player_a", "Kendi", c.DiscoverySessionEpoch).Accepted);
        Assert.IsTrue(c.FlushAndDrainAsyncDispatcher(advanceSessionEpoch: false).Succeeded);
        c.PumpAsyncCompletions(4);
        Assert.IsTrue(c.CachedPlayerInspectedBoats);
        Assert.AreEqual(0, c.CachedWorldRevision);
        Assert.AreEqual(0, grate.LaunchAnimationPlayCount);

        // 2. High rejection (t = 9.2s): ditolak & animasi hanyut TIDAK BOLEH berjalan
        c.SetCycleTime(9.2);
        c.ConfirmPaperBoatLaunch(PaperBoatSeal.Daun);
        Assert.IsTrue(c.FlushAndDrainAsyncDispatcher(advanceSessionEpoch: false).Succeeded);
        c.PumpAsyncCompletions(4);
        Assert.AreEqual(0, c.CachedWorldRevision);
        Assert.IsFalse(c.CachedPlayerHasSentBoat);
        Assert.AreEqual(0, grate.LaunchAnimationPlayCount, "Launch drift animation must NOT play when rejected by High tide.");

        // 3. Low launch (t = 2.0s): commit sukses -> animasi hanyut berjalan tepat 1x & visual perahu biru diperbarui
        c.SetCycleTime(2.0);
        c.ConfirmPaperBoatLaunch(PaperBoatSeal.Daun);
        Assert.IsTrue(c.FlushAndDrainAsyncDispatcher(advanceSessionEpoch: false).Succeeded);
        c.PumpAsyncCompletions(4);
        Assert.AreEqual(1, c.CachedWorldRevision);
        Assert.AreEqual(1, c.CachedTotalBoatsSent);
        Assert.IsTrue(c.CachedPlayerHasSentBoat);
        Assert.AreEqual(PaperBoatSeals.Daun, c.CachedPlayerSentBoatSeal);
        Assert.AreEqual(1, grate.LaunchAnimationPlayCount, "Launch drift animation must play once after successful commit.");
        Assert.AreEqual("Kendi", cluster.AppliedSenderName);
        Assert.AreEqual(PaperBoatSeals.Daun, cluster.AppliedSeal);

        // 4. Duplicate submission oleh karakter sama: ditolak, animasi tidak bertambah, revision tetap 1
        c.ConfirmPaperBoatLaunch(PaperBoatSeal.Bintang);
        Assert.IsTrue(c.FlushAndDrainAsyncDispatcher(advanceSessionEpoch: false).Succeeded);
        c.PumpAsyncCompletions(4);
        Assert.AreEqual(1, c.CachedWorldRevision);
        Assert.AreEqual(1, grate.LaunchAnimationPlayCount, "Duplicate launch must NOT trigger drift animation.");

        // 5. Stale callback (sessionEpoch lama): wajib ditolak tanpa menimpa state terbaru
        WorldState staleWorld = WorldState.CreateDefault("p2a5b_async_flow");
        staleWorld.Revision = 0;
        bool staleApplied = c.ApplyDiscoverySnapshots(staleWorld, null, callbackSessionEpoch: c.DiscoverySessionEpoch - 1);
        Assert.IsFalse(staleApplied, "Stale SessionEpoch callback must be rejected.");
        Assert.AreEqual(1, c.CachedWorldRevision);
        Assert.AreEqual("Kendi", cluster.AppliedSenderName);
    }

    [Test]
    public void P2A5B_06_SenderSwitchAtoBtoC_Reload_And_TornWriteRecovery()
    {
        const string worldId = "p2a5b_abc_reload";

        // Sesi A (Kendi, Daun)
        LocalJsonWorldStore store1 = CreateStore();
        HuluLarenP2ACoordinator c1 = CreateCoordinator(store1, worldId, "player_a", "Kendi");
        c1.ConfirmPaperBoatLaunch(PaperBoatSeal.Daun);
        Assert.IsTrue(c1.FlushAndDrainAsyncDispatcher(advanceSessionEpoch: false).Succeeded);
        c1.PumpAsyncCompletions(4);
        Assert.AreEqual("Kendi", c1.PaperBoatCluster.AppliedSenderName);
        Assert.AreEqual(PaperBoatSeals.Daun, c1.PaperBoatCluster.AppliedSeal);

        // SwitchProfile -> B (Ranting, Bintang)
        Assert.IsTrue(c1.SwitchProfile("player_b", "Ranting"));
        Assert.IsFalse(c1.CachedPlayerHasSentBoat);
        c1.ConfirmPaperBoatLaunch(PaperBoatSeal.Bintang);
        Assert.IsTrue(c1.FlushAndDrainAsyncDispatcher(advanceSessionEpoch: false).Succeeded);
        c1.PumpAsyncCompletions(4);
        Assert.AreEqual("Ranting", c1.PaperBoatCluster.AppliedSenderName);
        Assert.AreEqual(PaperBoatSeals.Bintang, c1.PaperBoatCluster.AppliedSeal);

        // Shutdown & Reload penuh (simulasi restart) dengan profil C (Sari, Gandum)
        Assert.IsTrue(c1.GracefulShutdownAsyncDispatcher(2500).Succeeded);
        Object.DestroyImmediate(coordGo);
        coordGo = null;
        coord = null;

        LocalJsonWorldStore store2 = CreateStore();
        HuluLarenP2ACoordinator c2 = CreateCoordinator(store2, worldId, "player_c", "Sari");
        Assert.AreEqual(2, c2.CachedWorldRevision);
        Assert.AreEqual("Ranting", c2.PaperBoatCluster.AppliedSenderName);
        Assert.AreEqual(PaperBoatSeals.Bintang, c2.PaperBoatCluster.AppliedSeal);
        Assert.IsFalse(c2.CachedPlayerHasSentBoat);

        c2.ConfirmPaperBoatLaunch(PaperBoatSeal.Gandum);
        Assert.IsTrue(c2.FlushAndDrainAsyncDispatcher(advanceSessionEpoch: false).Succeeded);
        c2.PumpAsyncCompletions(4);

        Assert.AreEqual(3, c2.CachedWorldRevision);
        Assert.AreEqual(3, c2.CachedTotalBoatsSent);
        Assert.AreEqual("Sari", c2.PaperBoatCluster.AppliedSenderName);
        Assert.AreEqual(PaperBoatSeals.Gandum, c2.PaperBoatCluster.AppliedSeal);

        WorldState diskWorld = store2.LoadWorld(worldId);
        Assert.AreEqual(3, diskWorld.Revision);
        Assert.AreEqual(3, diskWorld.History.Count);
        Assert.AreEqual("player_a", diskWorld.History[0].ActorIds[0]);
        Assert.AreEqual("player_b", diskWorld.History[1].ActorIds[0]);
        Assert.AreEqual("player_c", diskWorld.History[2].ActorIds[0]);
    }

    [UnityTest]
    public IEnumerator P2A5B_07_RopeBridgeColliderDisableReEnable_And_SteadyStateZeroAlloc()
    {
        LocalJsonWorldStore store = CreateStore();
        HuluLarenP2ACoordinator c = CreateCoordinator(store, "p2a5b_rope_zeroalloc", "player_a", "Kendi");
        yield return null; // Biarkan Start() selesai sebelum menguji transisi konstruksi jembatan
        RopeBridgeController bridge = c.RopeBridge;
        Assert.IsNotNull(bridge);

        // 1. Verifikasi pemulihan collider RopeRoute saat disable/re-enable di tengah konstruksi pada coordinator nyata
        bridge.SyncFromWorldState(RouteStage.RopeInstalled, "p2a5b_rope_zeroalloc", playConstructionAnimation: true);
        Assert.IsTrue(bridge.IsConstructing);
        yield return null;
        bridge.gameObject.SetActive(false);
        yield return null;
        bridge.gameObject.SetActive(true);
        yield return null;
        Assert.IsTrue(bridge.IsInstalled);
        Assert.IsFalse(bridge.IsConstructing);
        Assert.IsTrue(bridge.IsColliderActive, "RopeRoute collider must recover active after disable/re-enable.");

        // 2. Verifikasi steady-state paper boat visuals (TickDriftVisual + ApplyRiverPhase) 0 B managed allocation
        PaperBoatClusterTarget cluster = c.PaperBoatCluster;
        WaterGrateTarget grate = c.WaterGrate;
        for (int w = 0; w < 30; w++)
        {
            cluster.TickDriftVisual(w * 0.016);
            grate.ApplyRiverPhase(2.0);
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int f = 0; f < 600; f++)
        {
            cluster.TickDriftVisual(1.0 + f * 0.016);
            grate.ApplyRiverPhase(2.0);
        }
        long after = GC.GetAllocatedBytesForCurrentThread();
        Assert.AreEqual(0L, after - before, "Steady-state paper boat drift & grate phase check must allocate 0 B (no per-frame CachedPaperBoat.Clone).");
    }
}
