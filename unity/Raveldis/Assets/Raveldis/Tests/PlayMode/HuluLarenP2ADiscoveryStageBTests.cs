using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using Raveldis.P1.Core;
using Raveldis.P1.Traversal;
using Raveldis.P2A;
using Raveldis.P2A.Discovery;
using Raveldis.P2A.Interaction;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

/// <summary>
/// Suite pengujian Tahap B P2A.3 — Optimistic Concurrency (CAS), Proteksi Teleport,
/// Papan Laporan Fisik (Board_North/Board_South), Isolasi Profil &amp; Safe Position,
/// Scene Reload Persistence, Skenario E2E 1 &amp; 2 Pemain (14 langkah wajib),
/// serta Audit Zero-Allocation 600 frame idle &amp; 600 frame board target aktif.
/// </summary>
public class HuluLarenP2ADiscoveryStageBTests : InputTestFixture
{
    /// <summary>
    /// Store pembungkus untuk mensimulasikan kegagalan CAS tepat di tengah transaksi
    /// agar kita dapat memverifikasi 0 side-effect pada PlayerState, kredit, history, dan feedback.
    /// </summary>
    private sealed class FailingCasStoreWrapper : IWorldStateStore
    {
        private readonly InMemoryWorldSessionStore inner;
        public bool ForceCasFailure;
        public int SavePlayerCalls { get; private set; }

        public FailingCasStoreWrapper(InMemoryWorldSessionStore inner)
        {
            this.inner = inner;
        }

        public WorldState LoadWorld(string worldId) => inner.LoadWorld(worldId);

        public bool TrySaveWorld(WorldState world, int expectedRevision, out WorldState latestSnapshot)
        {
            if (ForceCasFailure)
            {
                latestSnapshot = inner.LoadWorld(world != null ? world.WorldId : string.Empty);
                return false;
            }
            return inner.TrySaveWorld(world, expectedRevision, out latestSnapshot);
        }

        public PlayerState LoadPlayer(string worldId, string playerId) => inner.LoadPlayer(worldId, playerId);

        public void SavePlayer(PlayerState player)
        {
            SavePlayerCalls++;
            inner.SavePlayer(player);
        }

        public void ResetWorld(string worldId) => inner.ResetWorld(worldId);
    }

    private GameObject camObj;
    private GameObject p1Obj;
    private GameObject coordObj;
    private Keyboard keyboard;

    [SetUp]
    public override void Setup()
    {
        base.Setup();
        Time.captureFramerate = 60;
        keyboard = InputSystem.AddDevice<Keyboard>();
        InputSystem.AddDevice<Mouse>();
        InputSystem.AddDevice<Touchscreen>();
        InMemoryWorldSessionStore.ResetAllForTest();
        foreach (var es in UnityEngine.Object.FindObjectsByType<UnityEngine.EventSystems.EventSystem>(FindObjectsSortMode.None))
            es.enabled = false;
    }

    [TearDown]
    public override void TearDown()
    {
        Time.captureFramerate = 0;
        DestroyWorld();
        InMemoryWorldSessionStore.ResetAllForTest();
        base.TearDown();
    }

    private void DestroyWorld()
    {
        if (coordObj != null) { UnityEngine.Object.DestroyImmediate(coordObj); coordObj = null; }
        if (p1Obj != null) { UnityEngine.Object.DestroyImmediate(p1Obj); p1Obj = null; }
        if (camObj != null) { UnityEngine.Object.DestroyImmediate(camObj); camObj = null; }
    }

    private IEnumerator SpawnP1WithBoards(
        IWorldStateStore store,
        string worldId,
        string playerId,
        string displayName)
    {
        camObj = new GameObject("P2A3B_MainCamera");
        camObj.tag = "MainCamera";
        camObj.AddComponent<Camera>();

        p1Obj = new GameObject("HuluLarenP1_P2A3BTest");
        p1Obj.AddComponent<HuluLarenP1>();
        yield return null;

        coordObj = new GameObject("P2ACoordinator_P2A3BTest");
        var coord = coordObj.AddComponent<HuluLarenP2ACoordinator>();
        coord.AutoAdvance = false;
        coord.SpawnDefaultInspectionTargets = false;
        coord.SpawnReportBoards = true;
        coord.BindTo(p1Obj.GetComponent<HuluLarenP1>());
        coord.ConfigureDiscoverySession(store, worldId, playerId, displayName);
        coord.SetCycleTime(2.0);
        yield return null;
        yield return null;
    }

    private static void StandInFrontOfBoard(HuluLarenP1 p1, ReportBoardTarget board, float dist = 1.40f)
    {
        Vector3 standPos = board.transform.position + board.transform.forward * dist;
        standPos.y = 0.08f;
        Vector3 toBoard = board.InteractionPoint - standPos;
        float yaw = Mathf.Atan2(toBoard.x, toBoard.z) * Mathf.Rad2Deg;

        var cc = p1.Player;
        cc.enabled = false;
        cc.transform.position = standPos;
        cc.enabled = true;
        Physics.SyncTransforms();
        p1.Crossing.NotifyTeleportOrRespawn(standPos, clearActiveAttempt: true);
        p1.OrbitCamera?.SetOrientationForTest(yaw, 14f, 3.3f);
        p1.SnapCameraToPlayer();
    }

    private IEnumerator PerformValidStoneCrossing(HuluLarenP1 p1, bool toNorth)
    {
        if (toNorth)
        {
            p1.TeleportPlayerForSession(new Vector3(0f, 0.08f, -6.5f), isNorth: false);
            yield return null;
            p1.Crossing.EvaluateSurfaceSample(true, 0f, new Vector3(0f, 0.08f, -3.0f), "Stone", 1f, new Vector3(0f, 0.08f, -3.0f));
            p1.Crossing.EvaluateSurfaceSample(true, 0f, new Vector3(0f, 0.08f, 0.0f), "Island", 1f, new Vector3(0f, 0.08f, 0.0f));
            p1.Crossing.EvaluateSurfaceSample(true, 0f, new Vector3(0f, 0.08f, 3.0f), "Stone", 1f, new Vector3(0f, 0.08f, 3.0f));
            var cc = p1.Player;
            cc.enabled = false; cc.transform.position = new Vector3(0f, 0.08f, 6.2f); cc.enabled = true;
            Physics.SyncTransforms();
            yield return null;
            yield return null;
        }
        else
        {
            p1.TeleportPlayerForSession(new Vector3(0f, 0.08f, 6.5f), isNorth: true);
            yield return null;
            p1.Crossing.EvaluateSurfaceSample(true, 0f, new Vector3(0f, 0.08f, 3.0f), "Stone", 1f, new Vector3(0f, 0.08f, 3.0f));
            p1.Crossing.EvaluateSurfaceSample(true, 0f, new Vector3(0f, 0.08f, 0.0f), "Island", 1f, new Vector3(0f, 0.08f, 0.0f));
            p1.Crossing.EvaluateSurfaceSample(true, 0f, new Vector3(0f, 0.08f, -3.0f), "Stone", 1f, new Vector3(0f, 0.08f, -3.0f));
            var cc = p1.Player;
            cc.enabled = false; cc.transform.position = new Vector3(0f, 0.08f, -6.2f); cc.enabled = true;
            Physics.SyncTransforms();
            yield return null;
            yield return null;
        }
    }

    private IEnumerator PressInteractKey()
    {
        Press(keyboard.eKey);
        yield return null;
        Release(keyboard.eKey);
        yield return null;
    }

    // =========================================================================
    // 1. OPTIMISTIC CONCURRENCY (CAS) & TRANSACTION SAFETY
    // =========================================================================

    [Test]
    public void P2A3B_01_StaleRevisionRejection_And_ExactRevisionIncrement()
    {
        var store = new InMemoryWorldSessionStore();
        var service = new DiscoveryService(store);

        // 1. TrySaveWorld harus menolak bila Revision baru bukan tepat storedRevision + 1
        WorldState badSkip = WorldState.CreateDefault("w-cas");
        badSkip.Revision = 2; // storedRevision = 0 -> harus tepat 1!
        Assert.IsFalse(store.TrySaveWorld(badSkip, expectedRevision: 0, out WorldState latest0));
        Assert.AreEqual(0, latest0.Revision);

        WorldState badSame = WorldState.CreateDefault("w-cas");
        badSame.Revision = 0;
        Assert.IsFalse(store.TrySaveWorld(badSame, expectedRevision: 0, out _));

        // 2. TrySaveWorld menerima expectedRevision == 0 && Revision == 1
        WorldState good1 = WorldState.CreateDefault("w-cas");
        good1.Revision = 1;
        good1.RouteStage = RouteStage.NorthReported;
        Assert.IsTrue(store.TrySaveWorld(good1, expectedRevision: 0, out WorldState committed1));
        Assert.AreEqual(1, committed1.Revision);

        // 3. Stale expectedRevision (0 saat stored == 1) ditolak dan mengembalikan snapshot terbaru (rev 1)
        WorldState staleWrite = WorldState.CreateDefault("w-cas");
        staleWrite.Revision = 1;
        Assert.IsFalse(store.TrySaveWorld(staleWrite, expectedRevision: 0, out WorldState latestAfterFail));
        Assert.AreEqual(1, latestAfterFail.Revision);
        Assert.AreEqual(RouteStage.NorthReported, latestAfterFail.RouteStage);

        // 4. DiscoveryService dengan expectedRevision basi -> RejectedStaleRevision + latest snapshot
        service.RecordPersonalProof("w-cas", "p-late", ProofDirection.North, "Ranting");
        BoardSubmissionResult res = service.SubmitNorthReport("w-cas", "p-late", "Ranting", expectedRevision: 0);
        Assert.IsFalse(res.Succeeded);
        Assert.IsFalse(res.MutatedWorld);
        Assert.AreEqual(DiscoveryOutcome.RejectedStaleRevision, res.Outcome);
        Assert.AreEqual(1, res.Revision);
        Assert.AreEqual(RouteStage.NorthReported, res.WorldSnapshot.RouteStage);
    }

    [Test]
    public void P2A3B_02_ConcurrentSnapshotSimulation_TwoProfiles_DeterministicCAS()
    {
        var store = new InMemoryWorldSessionStore();
        var serviceA = new DiscoveryService(store);
        var serviceB = new DiscoveryService(store);

        // Kedua profil membaca snapshot revisi 0 dan masing-masing meraih bukti utara
        int snapRevA = serviceA.GetWorldSnapshot("w-race").Revision;
        int snapRevB = serviceB.GetWorldSnapshot("w-race").Revision;
        Assert.AreEqual(0, snapRevA);
        Assert.AreEqual(0, snapRevB);

        serviceA.RecordPersonalProof("w-race", "p-a", ProofDirection.North, "Kendi");
        serviceB.RecordPersonalProof("w-race", "p-b", ProofDirection.North, "Ranting");

        // Profil A commit lebih dulu dengan expectedRevision=0 -> SUKSES (rev 1, FirstFinder = Kendi)
        BoardSubmissionResult resA = serviceA.SubmitNorthReport("w-race", "p-a", "Kendi", expectedRevision: snapRevA);
        Assert.IsTrue(resA.Succeeded);
        Assert.AreEqual(1, resA.Revision);
        Assert.AreEqual("p-a", resA.WorldSnapshot.FirstFinder.PrimaryPlayerId);

        // Profil B mengirim dengan snapshot basi (expectedRevision=0) -> ditolak RejectedStaleRevision!
        BoardSubmissionResult resB = serviceB.SubmitNorthReport("w-race", "p-b", "Ranting", expectedRevision: snapRevB);
        Assert.IsFalse(resB.Succeeded);
        Assert.IsFalse(resB.MutatedWorld);
        Assert.AreEqual(DiscoveryOutcome.RejectedStaleRevision, resB.Outcome);
        Assert.AreEqual(1, resB.Revision);
        Assert.AreEqual("p-a", resB.WorldSnapshot.FirstFinder.PrimaryPlayerId, "FirstFinder must remain immutable.");
        Assert.AreEqual("Kendi", resB.WorldSnapshot.FirstFinder.PrimaryDisplayName);
        Assert.IsFalse(serviceB.GetPlayerSnapshot("w-race", "p-b").HasSubmittedRole(DiscoveryActionIds.ReportNorth));
    }

    [Test]
    public void P2A3B_03_FailedCAS_ZeroSideEffects_OnPlayerCreditsHistoryAndFeedback()
    {
        var inner = new InMemoryWorldSessionStore();
        var wrapper = new FailingCasStoreWrapper(inner);
        var service = new DiscoveryService(wrapper);

        service.RecordPersonalProof("w-fail", "p-a", ProofDirection.North, "Kendi");
        int savePlayerCallsBefore = wrapper.SavePlayerCalls;

        // Paksa TrySaveWorld gagal (simulasi race tepat saat commit)
        wrapper.ForceCasFailure = true;
        BoardSubmissionResult res = service.SubmitNorthReport("w-fail", "p-a", "Kendi", expectedRevision: 0);

        Assert.IsFalse(res.Succeeded);
        Assert.IsFalse(res.MutatedWorld);
        Assert.AreEqual(DiscoveryOutcome.RejectedStaleRevision, res.Outcome);
        Assert.AreEqual(savePlayerCallsBefore, wrapper.SavePlayerCalls, "Failed CAS must NEVER save PlayerState.");
        Assert.IsFalse(inner.LoadPlayer("w-fail", "p-a").HasSubmittedRole(DiscoveryActionIds.ReportNorth),
            "Failed CAS must NOT grant SubmittedRoles.");
        Assert.IsNull(inner.LoadWorld("w-fail").FirstFinder, "Failed CAS must NOT record FirstFinder.");
        Assert.AreEqual(0, inner.LoadWorld("w-fail").History.Count, "Failed CAS must NOT append History.");
        Assert.AreEqual(0, inner.LoadWorld("w-fail").Revision, "Failed CAS must NOT bump Revision.");
    }

    // =========================================================================
    // 2. TELEPORT PROTECTION & DISPLACEMENT CHECK
    // =========================================================================

    [Test]
    public void P2A3B_04_TeleportProtection_NoFalseProof_NoFalseBridgeTaint_AndSlowFrameSwept()
    {
        var tracker = new CrossingTracker();
        tracker.SetSide(false);

        // 1. Pemain menginjak Stone + Island lalu diteleportasikan secara eksplisit ke tepi Utara -> ZERO proof, ZERO active attempt
        tracker.EvaluateSurfaceSample(true, 0f, new Vector3(0f, 0.08f, -6.5f), "South", 1f, new Vector3(0f, 0.08f, -6.5f), deltaTime: 0.0167f, maxMoveSpeed: 6.2f);
        tracker.EvaluateSurfaceSample(true, 0f, new Vector3(0f, 0.08f, -3.0f), "Stone", 1f, new Vector3(0f, 0.08f, -3.0f), deltaTime: 0.0167f, maxMoveSpeed: 6.2f);
        tracker.EvaluateSurfaceSample(true, 0f, new Vector3(0f, 0.08f, 0.0f), "Island", 1f, new Vector3(0f, 0.08f, 0.0f), deltaTime: 0.0167f, maxMoveSpeed: 6.2f);
        Assert.IsTrue(tracker.Stone && tracker.Island);

        tracker.NotifyTeleportOrRespawn(new Vector3(0f, 0.08f, 6.5f), clearActiveAttempt: true);
        Assert.IsFalse(tracker.HasActiveAttempt, "NotifyTeleportOrRespawn must clear active attempt.");

        tracker.EvaluateSurfaceSample(true, 0f, new Vector3(0f, 0.08f, 6.5f), "North", 1f, new Vector3(0f, 0.08f, 6.5f), deltaTime: 0.0167f, maxMoveSpeed: 6.2f);
        Assert.IsFalse(tracker.CrossedWithProof, "Teleport to opposite bank must NEVER grant crossing proof.");
        Assert.IsFalse(tracker.VerifiedNorth);

        // 2. Teleport diagonal melintasi koridor jembatan pada dt normal 60 FPS -> pemeriksaan displacement mencegah bridge taint palsu!
        tracker.SetSide(false);
        tracker.NotifyTeleportOrRespawn(new Vector3(-10f, 0.08f, -7f), clearActiveAttempt: true);
        tracker.EvaluateSurfaceSample(true, 0f, new Vector3(-10f, 0.08f, -7f), "South", 1f, new Vector3(-10f, 0.08f, -7f), deltaTime: 0.0167f, maxMoveSpeed: 6.2f);
        // Loncatan diskontinu 16m dalam 1 frame 0.0167s melintasi koridor jembatan
        tracker.EvaluateSurfaceSample(true, 0f, new Vector3(-4f, 0.08f, 7f), "North", 1f, new Vector3(-4f, 0.08f, 7f), deltaTime: 0.0167f, maxMoveSpeed: 6.2f);
        Assert.IsFalse(tracker.CrossedViaBridge, "Discontinuous teleport jump must NOT cause false bridge taint.");
        Assert.IsFalse(tracker.CrossedWithProof);

        // 3. Gerakan normal pada slow-frame (dt = 2.0s, jarak 12m <= maxMoveSpeed * dt * 2.5 + 1) tetap ditangkap swept-segment!
        tracker.SetSide(false);
        tracker.NotifyTeleportOrRespawn(new Vector3(-7f, 0.08f, -6f), clearActiveAttempt: true);
        tracker.EvaluateSurfaceSample(true, 0f, new Vector3(-7f, 0.08f, -6f), "South", 1f, new Vector3(-7f, 0.08f, -6f), deltaTime: 0.0167f, maxMoveSpeed: 6.2f);
        tracker.EvaluateSurfaceSample(true, 0f, new Vector3(-7f, 0.08f, 6f), "North", 1f, new Vector3(-7f, 0.08f, 6f), deltaTime: 2.0f, maxMoveSpeed: 6.2f);
        Assert.IsTrue(tracker.CrossedViaBridge, "Genuine slow-frame swept crossing over bridge must still be caught.");
        Assert.IsFalse(tracker.CrossedWithProof);
    }

    // =========================================================================
    // 3. BOARD SYNC, PROFILE ISOLATION, SCENE RELOAD & FULL JOURNEYS
    // =========================================================================

    [UnityTest]
    public IEnumerator P2A3B_05_BoardStateSyncAcrossSides_And_ReadOnlyReInspection()
    {
        var store = new InMemoryWorldSessionStore();
        yield return SpawnP1WithBoards(store, "w-sync", "p-a", "Kendi");
        var p1 = p1Obj.GetComponent<HuluLarenP1>();
        var coord = coordObj.GetComponent<HuluLarenP2ACoordinator>();

        Assert.IsNotNull(coord.BoardNorthTarget);
        Assert.IsNotNull(coord.BoardSouthTarget);
        Assert.AreEqual(ReportBoardTarget.BoardNorthTargetId, coord.BoardNorthTarget.TargetId);
        Assert.AreEqual(ReportBoardTarget.BoardSouthTargetId, coord.BoardSouthTarget.TargetId);

        // Unreported: kedua papan kosong (0 perkamen, 0 segel, 0 pending, 0 crest)
        Assert.AreEqual(0, coord.BoardNorthTarget.VisibleParchmentCount);
        Assert.AreEqual(0, coord.BoardSouthTarget.VisibleParchmentCount);
        Assert.IsFalse(coord.BoardSouthTarget.IsPendingMarkerVisible);
        Assert.IsFalse(coord.BoardNorthTarget.IsVerifiedCrestVisible);

        // Raih bukti utara & laporkan -> North = 1 perkamen + 1 segel; South = pending marker aktif!
        yield return PerformValidStoneCrossing(p1, toNorth: true);
        Assert.AreEqual("Laporkan", coord.BoardNorthTarget.CachedVerbLabel);
        StandInFrontOfBoard(p1, coord.BoardNorthTarget);
        yield return null;
        yield return null;
        yield return PressInteractKey();

        Assert.AreEqual(RouteStage.NorthReported, coord.CachedWorldStage);
        Assert.AreEqual(1, coord.BoardNorthTarget.VisibleParchmentCount);
        Assert.AreEqual(1, coord.BoardNorthTarget.VisibleSealCount);
        Assert.IsTrue(coord.BoardSouthTarget.IsPendingMarkerVisible, "Board_South must show pending verification marker on NorthReported.");
        Assert.AreEqual(0, coord.BoardSouthTarget.VisibleParchmentCount);

        // Raih bukti selatan & verifikasi -> KEDUA papan sinkron ke TwoWayVerified (2 perkamen, 2 segel, crest)!
        yield return PerformValidStoneCrossing(p1, toNorth: false);
        Assert.AreEqual("Verifikasi", coord.BoardSouthTarget.CachedVerbLabel);
        coord.SetInteractionTimeForTest(coord.InteractionClock + 1.0);
        StandInFrontOfBoard(p1, coord.BoardSouthTarget);
        yield return null;
        yield return null;
        yield return PressInteractKey();

        Assert.AreEqual(RouteStage.TwoWayVerified, coord.CachedWorldStage);
        Assert.AreEqual(2, coord.BoardNorthTarget.VisibleParchmentCount);
        Assert.AreEqual(2, coord.BoardNorthTarget.VisibleSealCount);
        Assert.IsTrue(coord.BoardNorthTarget.IsVerifiedCrestVisible);
        Assert.AreEqual(2, coord.BoardSouthTarget.VisibleParchmentCount);
        Assert.AreEqual(2, coord.BoardSouthTarget.VisibleSealCount);
        Assert.IsTrue(coord.BoardSouthTarget.IsVerifiedCrestVisible);
        Assert.IsFalse(coord.BoardSouthTarget.IsPendingMarkerVisible);

        // Pemeriksaan ulang bersifat read-only (0 mutasi revisi/history)
        coord.SetInteractionTimeForTest(coord.InteractionClock + 1.0);
        yield return PressInteractKey();
        WorldState finalWorld = coord.DiscoveryService.GetWorldSnapshot("w-sync");
        Assert.AreEqual(2, finalWorld.Revision);
        Assert.AreEqual(2, finalWorld.History.Count);
    }

    [UnityTest]
    public IEnumerator P2A3B_06_ProfileIsolation_SafePositionIsolation_And_SilentRestore()
    {
        var store = new InMemoryWorldSessionStore();
        yield return SpawnP1WithBoards(store, "w-prof", "player_a", "Kendi");
        var p1 = p1Obj.GetComponent<HuluLarenP1>();
        var coord = coordObj.GetComponent<HuluLarenP2ACoordinator>();

        // Pemain A meraih bukti utara dan berdiri pada posisi aman di Utara (Z >= SafeRiverEdgeZ 7.05m)
        yield return PerformValidStoneCrossing(p1, toNorth: true);
        p1.Player.enabled = false;
        p1.Player.transform.position = new Vector3(0f, 0.08f, 7.6f);
        p1.Player.enabled = true;
        Physics.SyncTransforms();
        yield return null;
        yield return null;
        Assert.IsTrue(p1.Crossing.VerifiedNorth);
        Assert.IsTrue(coord.CachedPlayerHasNorthProof);
        Assert.Greater(p1.LastSafePosition.z, 0f, "Player A safe position should be on North bank.");

        // SwitchProfile ke Pemain B
        int discoveryEventsBefore = p1.TraversalFeedback.DiscoveryEvents;
        coord.SwitchProfile("player_b", "Ranting");
        yield return null;

        Assert.AreEqual("player_b", coord.ActivePlayerId);
        Assert.AreEqual("Ranting", coord.ActiveDisplayName);
        Assert.IsFalse(p1.Crossing.VerifiedNorth, "Player B must NOT inherit Player A's north proof.");
        Assert.IsFalse(p1.Crossing.VerifiedSouth, "Player B must NOT inherit Player A's south proof.");
        Assert.IsFalse(coord.CachedPlayerHasNorthProof);
        Assert.Less(p1.LastSafePosition.z, -5f, "Player B safe position must be isolated & reset to SouthSpawn.");
        Assert.Less(Vector3.Distance(p1.Player.transform.position, p1.Settings.SouthSpawn), 0.25f, "SwitchProfile must move player to SouthSpawn.");
        Assert.AreEqual(0, p1.Notifications.VisibleCount, "SwitchProfile must clear notifications & restore silently.");
        Assert.AreEqual(discoveryEventsBefore, p1.TraversalFeedback.DiscoveryEvents, "SwitchProfile must NOT emit discovery events.");

        // SwitchProfile kembali ke Pemain A -> bukti utara dipulihkan secara senyap tanpa event baru
        int seqBefore = p1.Crossing.CrossingSequence;
        coord.SwitchProfile("player_a", "Kendi");
        yield return null;

        Assert.IsTrue(p1.Crossing.VerifiedNorth, "Switching back to Player A must silently restore North proof.");
        Assert.AreEqual(seqBefore, p1.Crossing.CrossingSequence, "Silent restore must NOT increment CrossingSequence.");
        Assert.AreEqual(0, p1.Notifications.VisibleCount, "Silent restore must NOT emit new notifications.");
    }

    [UnityTest]
    public IEnumerator P2A3B_07_SceneReload_NoDuplicateRegistration_PreservesWorldAndProof()
    {
        yield return SpawnP1WithBoards(InMemoryWorldSessionStore.Shared, "w-reload", "player_a", "Kendi");
        var p1 = p1Obj.GetComponent<HuluLarenP1>();
        var coord = coordObj.GetComponent<HuluLarenP2ACoordinator>();

        yield return PerformValidStoneCrossing(p1, toNorth: true);
        StandInFrontOfBoard(p1, coord.BoardNorthTarget);
        yield return null;
        yield return null;
        yield return PressInteractKey();
        Assert.AreEqual(RouteStage.NorthReported, coord.CachedWorldStage);

        // Reload scene (hancurkan seluruh objek lama dan buat baru menggunakan Shared session store)
        DestroyWorld();
        yield return null;

        yield return SpawnP1WithBoards(InMemoryWorldSessionStore.Shared, "w-reload", "player_a", "Kendi");
        var p1Reloaded = p1Obj.GetComponent<HuluLarenP1>();
        var coordReloaded = coordObj.GetComponent<HuluLarenP2ACoordinator>();

        Assert.AreEqual(RouteStage.NorthReported, coordReloaded.CachedWorldStage);
        Assert.AreEqual(1, coordReloaded.CachedWorldRevision);
        Assert.IsTrue(p1Reloaded.Crossing.VerifiedNorth, "Personal proof must be restored silently across scene reload.");
        Assert.AreEqual(0, p1Reloaded.TraversalFeedback.DiscoveryEvents, "Scene reload restore must NOT emit discovery events.");
        Assert.AreEqual(1, coordReloaded.BoardNorthTarget.VisibleParchmentCount);
        Assert.IsTrue(coordReloaded.BoardSouthTarget.IsPendingMarkerVisible);

        // Pastikan tidak ada duplikasi registrasi papan maupun prop papan
        Assert.AreEqual(2, coordReloaded.InteractionRegistry.Count, "Reloaded registry must contain exactly 2 boards (no duplicates).");
        Assert.AreEqual(2, UnityEngine.Object.FindObjectsByType<ReportBoardTarget>(FindObjectsSortMode.None).Length);
    }

    [UnityTest]
    public IEnumerator P2A3B_08_FullJourney_SinglePlayer_EndToEnd()
    {
        var store = new InMemoryWorldSessionStore();
        yield return SpawnP1WithBoards(store, "w-solo", "solo_player", "Kendi");
        var p1 = p1Obj.GetComponent<HuluLarenP1>();
        var coord = coordObj.GetComponent<HuluLarenP2ACoordinator>();

        yield return PerformValidStoneCrossing(p1, toNorth: true);
        StandInFrontOfBoard(p1, coord.BoardNorthTarget);
        yield return null;
        yield return null;
        yield return PressInteractKey();
        Assert.AreEqual(RouteStage.NorthReported, coord.CachedWorldStage);

        yield return PerformValidStoneCrossing(p1, toNorth: false);
        coord.SetInteractionTimeForTest(coord.InteractionClock + 1.0);
        StandInFrontOfBoard(p1, coord.BoardSouthTarget);
        yield return null;
        yield return null;
        yield return PressInteractKey();

        WorldState world = coord.DiscoveryService.GetWorldSnapshot("w-solo");
        Assert.AreEqual(RouteStage.TwoWayVerified, world.RouteStage);
        Assert.AreEqual(2, world.Revision);
        Assert.AreEqual("solo_player", world.FirstFinder.PrimaryPlayerId);
        Assert.AreEqual("solo_player", world.VerifiedReturn.PrimaryPlayerId);
        Assert.AreEqual(2, world.History.Count);
    }

    [UnityTest]
    public IEnumerator P2A3B_09_MandatoryE2E_TwoPlayers_14StepJourney_WithSceneReload()
    {
        const string worldId = "w-e2e-2p";

        // 1. Pemain A spawn di selatan
        yield return SpawnP1WithBoards(InMemoryWorldSessionStore.Shared, worldId, "player_a", "Kendi");
        var p1 = p1Obj.GetComponent<HuluLarenP1>();
        var coord = coordObj.GetComponent<HuluLarenP2ACoordinator>();
        Assert.Less(p1.Player.transform.position.z, -5f);

        // 2. Periksa Papan Selatan yang masih kosong
        StandInFrontOfBoard(p1, coord.BoardSouthTarget);
        yield return null;
        yield return null;
        Assert.AreEqual("Periksa", coord.BoardSouthTarget.CachedVerbLabel);
        yield return PressInteractKey();
        Assert.AreEqual(RouteStage.Unreported, coord.CachedWorldStage);
        Assert.AreEqual(0, coord.BoardSouthTarget.VisibleParchmentCount);

        // 3. Seberangi sungai melalui batu dan pulau -> bukti utara
        yield return PerformValidStoneCrossing(p1, toNorth: true);
        Assert.IsTrue(p1.Crossing.VerifiedNorth);
        Assert.IsTrue(coord.CachedPlayerHasNorthProof);

        // 4. Laporkan bukti di Papan Utara
        coord.SetInteractionTimeForTest(coord.InteractionClock + 1.0);
        StandInFrontOfBoard(p1, coord.BoardNorthTarget);
        yield return null;
        yield return null;
        Assert.AreEqual("[E] Laporkan Papan Utara", p1.PlayerHUD.CurrentContextualPromptText);
        yield return PressInteractKey();
        Assert.AreEqual(RouteStage.NorthReported, coord.CachedWorldStage);
        Assert.AreEqual(1, coord.BoardNorthTarget.VisibleParchmentCount);
        Assert.AreEqual(1, coord.BoardNorthTarget.VisibleSealCount);
        Assert.IsTrue(p1.Notifications.ContainsVisible("Kendi"));

        // 5. Beralih ke Pemain B dalam world yang sama
        coord.SwitchProfile("player_b", "Ranting");
        yield return null;

        // 6. Pastikan B tidak mewarisi bukti pribadi A
        Assert.IsFalse(p1.Crossing.VerifiedNorth);
        Assert.IsFalse(p1.Crossing.VerifiedSouth);
        Assert.IsFalse(coord.CachedPlayerHasNorthProof);
        Assert.IsFalse(coord.CachedPlayerHasSouthProof);

        // 7. B melihat perubahan Papan Selatan (pending verification) & memeriksa kontribusi A
        Assert.IsTrue(coord.BoardSouthTarget.IsPendingMarkerVisible);
        StandInFrontOfBoard(p1, coord.BoardSouthTarget);
        yield return null;
        yield return null;
        Assert.AreEqual("Periksa", coord.BoardSouthTarget.CachedVerbLabel);
        yield return PressInteractKey();
        Assert.IsTrue(p1.Notifications.ContainsVisible("Kendi"));

        // 8. B menuju utara melalui jembatan tanpa memperoleh bukti utara
        p1.TeleportPlayerForSession(new Vector3(-7f, 0.08f, -5.8f), isNorth: false);
        yield return null;
        p1.Crossing.EvaluateSurfaceSample(true, 0f, new Vector3(-7f, 0.08f, 0f), "Bridge", 1f, new Vector3(-7f, 0.08f, 0f));
        var cc = p1.Player;
        cc.enabled = false; cc.transform.position = new Vector3(-7f, 0.08f, 6.0f); cc.enabled = true;
        Physics.SyncTransforms();
        yield return null;
        yield return null;
        Assert.IsFalse(p1.Crossing.VerifiedNorth, "Bridge crossing must NOT grant North proof.");
        Assert.IsFalse(coord.CachedPlayerHasNorthProof);

        // 9. B kembali melalui batu dan pulau -> memperoleh bukti selatan
        yield return PerformValidStoneCrossing(p1, toNorth: false);
        Assert.IsTrue(p1.Crossing.VerifiedSouth);
        Assert.IsTrue(coord.CachedPlayerHasSouthProof);

        // 10. B melakukan verifikasi di Papan Selatan
        coord.SetInteractionTimeForTest(coord.InteractionClock + 1.0);
        StandInFrontOfBoard(p1, coord.BoardSouthTarget);
        yield return null;
        yield return null;
        Assert.AreEqual("[E] Verifikasi Papan Selatan", p1.PlayerHUD.CurrentContextualPromptText);
        yield return PressInteractKey();

        // 11. Pastikan TwoWayVerified aktif pada kedua papan
        Assert.AreEqual(RouteStage.TwoWayVerified, coord.CachedWorldStage);
        Assert.AreEqual(2, coord.BoardSouthTarget.VisibleParchmentCount);
        Assert.AreEqual(2, coord.BoardSouthTarget.VisibleSealCount);
        Assert.IsTrue(coord.BoardSouthTarget.IsVerifiedCrestVisible);
        Assert.AreEqual(2, coord.BoardNorthTarget.VisibleParchmentCount);
        Assert.AreEqual(2, coord.BoardNorthTarget.VisibleSealCount);
        Assert.IsTrue(coord.BoardNorthTarget.IsVerifiedCrestVisible);

        // 12. Reload scene
        DestroyWorld();
        yield return null;
        yield return SpawnP1WithBoards(InMemoryWorldSessionStore.Shared, worldId, "player_b", "Ranting");
        var p1After = p1Obj.GetComponent<HuluLarenP1>();
        var coordAfter = coordObj.GetComponent<HuluLarenP2ACoordinator>();

        // 13. Pastikan kedua papan tetap terverifikasi
        Assert.AreEqual(RouteStage.TwoWayVerified, coordAfter.CachedWorldStage);
        Assert.AreEqual(2, coordAfter.BoardNorthTarget.VisibleParchmentCount);
        Assert.AreEqual(2, coordAfter.BoardSouthTarget.VisibleParchmentCount);
        Assert.IsTrue(coordAfter.BoardNorthTarget.IsVerifiedCrestVisible);
        Assert.IsTrue(coordAfter.BoardSouthTarget.IsVerifiedCrestVisible);

        // 14. Periksa kembali tanpa menggandakan kontribusi & verifikasi FirstFinder=A, VerifiedReturn=B
        StandInFrontOfBoard(p1After, coordAfter.BoardNorthTarget);
        yield return null;
        yield return null;
        Assert.AreEqual("Periksa", coordAfter.BoardNorthTarget.CachedVerbLabel);
        yield return PressInteractKey();

        WorldState persisted = coordAfter.DiscoveryService.GetWorldSnapshot(worldId);
        Assert.AreEqual(RouteStage.TwoWayVerified, persisted.RouteStage);
        Assert.AreEqual(2, persisted.Revision, "Re-inspection after reload must NOT inflate Revision.");
        Assert.AreEqual(2, persisted.History.Count, "Re-inspection after reload must NOT duplicate History.");
        Assert.AreEqual("player_a", persisted.FirstFinder.PrimaryPlayerId);
        Assert.AreEqual("Kendi", persisted.FirstFinder.PrimaryDisplayName);
        Assert.AreEqual("player_b", persisted.VerifiedReturn.PrimaryPlayerId);
        Assert.AreEqual("Ranting", persisted.VerifiedReturn.PrimaryDisplayName);
        Assert.IsTrue(p1After.Notifications.ContainsVisible("Kendi"));
        Assert.IsTrue(p1After.Notifications.ContainsVisible("Ranting"));
    }

    // =========================================================================
    // 4. ZERO-ALLOCATION PROFILING (60 WARMUP, 600 IDLE, 600 ACTIVE BOARD)
    // =========================================================================

    [UnityTest]
    public IEnumerator P2A3B_10_ZeroAllocation_BoardInteraction_Profiling()
    {
        var store = new InMemoryWorldSessionStore();
        yield return SpawnP1WithBoards(store, "w-prof-alloc", "player_a", "Kendi");
        var p1 = p1Obj.GetComponent<HuluLarenP1>();
        var coord = coordObj.GetComponent<HuluLarenP2ACoordinator>();

        const int warmupFrames = 60;
        const int steadyFrames = 600;

        MethodInfo postGroundMethod = typeof(HuluLarenP2ACoordinator).GetMethod(
            "HandlePostGroundEvaluated",
            BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.IsNotNull(postGroundMethod);

        var invokePostGround = (HuluLarenP1.PostGroundEvaluatedHandler)Delegate.CreateDelegate(
            typeof(HuluLarenP1.PostGroundEvaluatedHandler),
            coord,
            postGroundMethod);

        PlayerInputFrame idleInput = new PlayerInputFrame(Vector2.zero, Vector2.zero, false);

        // Pilih counter alokasi per-thread paling presisi (GC.GetAllocatedBytesForCurrentThread bila tersedia),
        // dengan fallback aman ke Profiler.GetMonoUsedSizeLong jika profil runtime tidak menyediakan API tersebut.
        MethodInfo gcAllocMethod = typeof(GC).GetMethod(
            "GetAllocatedBytesForCurrentThread",
            BindingFlags.Public | BindingFlags.Static,
            null,
            Type.EmptyTypes,
            null);
        Func<long> readAllocatedBytes = null;
        string counterName = "Profiler.GetMonoUsedSizeLong";
        if (gcAllocMethod != null)
        {
            try
            {
                var candidate = (Func<long>)Delegate.CreateDelegate(typeof(Func<long>), gcAllocMethod);
                long probe0 = candidate();
                byte[] probeArr = new byte[4096];
                probeArr[0] = 1;
                long probeDelta = candidate() - probe0;
                GC.KeepAlive(probeArr);
                if (probeDelta >= 4096L)
                {
                    readAllocatedBytes = candidate;
                    counterName = "GC.GetAllocatedBytesForCurrentThread";
                }
            }
            catch (Exception)
            {
                readAllocatedBytes = null;
            }
        }

        if (readAllocatedBytes == null)
            readAllocatedBytes = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong;

        // Kalibrasi positif counter alokasi
        long calib0 = readAllocatedBytes();
        byte[] calib = new byte[4096];
        calib[0] = 1;
        long calibDelta = readAllocatedBytes() - calib0;
        GC.KeepAlive(calib);
        Assert.GreaterOrEqual(calibDelta, 4096L, "Allocation counter must be calibrated and sensitive.");

        // 1. 600 frame IDLE stabil (jauh dari papan)
        p1.TeleportPlayerForSession(new Vector3(-6f, 0.08f, -12f), isNorth: false);
        yield return null;

        for (int i = 0; i < warmupFrames; i++)
            invokePostGround(in idleInput, 1f / 60f);

        long idleStart = readAllocatedBytes();
        for (int i = 0; i < steadyFrames; i++)
            invokePostGround(in idleInput, 1f / 60f);
        long idleBytes = readAllocatedBytes() - idleStart;

        // 2. 600 frame BOARD TARGET AKTIF stabil (fokus ke Board_South)
        StandInFrontOfBoard(p1, coord.BoardSouthTarget);
        yield return null;

        for (int i = 0; i < warmupFrames; i++)
            invokePostGround(in idleInput, 1f / 60f);
        Assert.AreEqual(ReportBoardTarget.BoardSouthTargetId, coord.LastDisplayedTargetId);

        long activeBoardStart = readAllocatedBytes();
        for (int i = 0; i < steadyFrames; i++)
            invokePostGround(in idleInput, 1f / 60f);
        long activeBoardBytes = readAllocatedBytes() - activeBoardStart;

        // 3. Pengukuran terpisah: transisi state papan & submission
        long transitionStart = readAllocatedBytes();
        for (int i = 0; i < 100; i++)
        {
            coord.BoardSouthTarget.RefreshCachedState(RouteStage.NorthReported, i * 2 + 1, false, true);
            coord.BoardSouthTarget.RefreshCachedState(RouteStage.TwoWayVerified, i * 2 + 2, false, true);
        }
        long transitionBytes = readAllocatedBytes() - transitionStart;

        coord.DiscoveryService.RecordPersonalProof("w-prof-alloc", "player_a", ProofDirection.North, "Kendi");
        long subStart = readAllocatedBytes();
        BoardSubmissionResult subRes = coord.DiscoveryService.SubmitNorthReport("w-prof-alloc", "player_a", "Kendi", expectedRevision: 0);
        long submissionBytes = readAllocatedBytes() - subStart;
        Assert.IsTrue(subRes.Succeeded);

        // 4. Keseluruhan frame Unity (ProfilerRecorder "GC Allocated In Frame", 60 frame nyata)
        long wholeSum = 0;
        long wholeMax = 0;
        int wholeSamples = 0;
        using (var gcRec = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame"))
        {
            for (int i = 0; i < 60; i++)
            {
                yield return null;
                if (gcRec.Valid)
                {
                    long v = gcRec.LastValue;
                    wholeSum += v;
                    if (v > wholeMax) wholeMax = v;
                    wholeSamples++;
                }
            }
        }
        double wholeAvg = wholeSamples > 0 ? (double)wholeSum / wholeSamples : -1.0;

        Debug.Log(
            $"[RAVELDIS_P2A3_STAGEB_PROFILING] counter={counterName} calib={calibDelta}B | " +
            $"warmup={warmupFrames} steady={steadyFrames} | steadyIdle={idleBytes}B | steadyActiveBoard={activeBoardBytes}B | " +
            $"boardTransitions(200x)={transitionBytes}B | submission={submissionBytes}B | " +
            $"unityWholeFrameSamples={wholeSamples} avg={wholeAvg:F1}B max={wholeMax}B");

        Assert.AreEqual(0L, idleBytes, $"Steady idle path allocated {idleBytes}B over {steadyFrames} frames.");
        Assert.AreEqual(0L, activeBoardBytes, $"Steady active board path allocated {activeBoardBytes}B over {steadyFrames} frames.");
    }
}
