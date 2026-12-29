using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using Raveldis.P1.Core;
using Raveldis.P2A;
using Raveldis.P2A.Discovery;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using Debug = UnityEngine.Debug;

/// <summary>
/// Suite pengujian P2A.4-B1 — Hardening OS Cross-Process Lock, Torn Transaction (PlayerSyncPending),
/// Failed Backup Promotion, Corrupt/Storage Failure Distinction, Interrupted Reset Marker,
/// Integrasi Runtime LocalJsonWorldStore pada HuluLarenP2ACoordinator, Durasi Disk I/O, dan Zero-Alloc Audit.
/// </summary>
public class HuluLarenP2APersistenceStageB1Tests : InputTestFixture
{
    private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

    /// <summary>
    /// Wrapper store untuk memaksa TrySavePlayerWithStatus gagal sementara TrySaveWorldWithStatus berhasil ke disk.
    /// </summary>
    private sealed class PlayerFailPersistentStoreWrapper : IPersistentWorldStateStore
    {
        private readonly LocalJsonWorldStore inner;
        public bool FailPlayerSave;

        public PlayerFailPersistentStoreWrapper(LocalJsonWorldStore inner)
        {
            this.inner = inner;
        }

        public WorldStoreEnvironment Environment => inner.Environment;
        public string EnvironmentRootDirectory => inner.EnvironmentRootDirectory;
        public WorldState LoadWorld(string worldId) => inner.LoadWorld(worldId);
        public bool TrySaveWorld(WorldState world, int expectedRevision, out WorldState latestSnapshot) => inner.TrySaveWorld(world, expectedRevision, out latestSnapshot);
        public PlayerState LoadPlayer(string worldId, string playerId) => inner.LoadPlayer(worldId, playerId);
        public void SavePlayer(PlayerState player) => TrySavePlayerWithStatus(player);
        public void ResetWorld(string worldId) => inner.ResetWorld(worldId);
        public StoreLoadResult<WorldState> LoadWorldWithStatus(string worldId) => inner.LoadWorldWithStatus(worldId);
        public StoreSaveResult<WorldState> TrySaveWorldWithStatus(WorldState world, int expectedRevision) => inner.TrySaveWorldWithStatus(world, expectedRevision);
        public StoreLoadResult<PlayerState> LoadPlayerWithStatus(string worldId, string playerId) => inner.LoadPlayerWithStatus(worldId, playerId);
        public StoreOperationStatus ResetWorldWithStatus(string worldId) => inner.ResetWorldWithStatus(worldId);

        public StoreSaveResult<PlayerState> TrySavePlayerWithStatus(PlayerState player)
        {
            if (FailPlayerSave)
                return new StoreSaveResult<PlayerState>(StoreOperationStatus.IoError, succeeded: false, latestSnapshot: null, diagnosticMessage: "Simulated player save failure.");
            return inner.TrySavePlayerWithStatus(player);
        }
    }

    private string tempRootDir;
    private DateTime clockUtc;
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
        tempRootDir = Path.Combine(Path.GetTempPath(), "raveldis_p2a4_b1_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRootDir);
        clockUtc = new DateTime(2026, 12, 30, 15, 0, 0, DateTimeKind.Utc);
        foreach (var es in UnityEngine.Object.FindObjectsByType<UnityEngine.EventSystems.EventSystem>(FindObjectsSortMode.None))
            es.enabled = false;
    }

    [TearDown]
    public override void TearDown()
    {
        Time.captureFramerate = 0;
        DestroyWorld();
        try
        {
            if (!string.IsNullOrEmpty(tempRootDir) && Directory.Exists(tempRootDir))
                Directory.Delete(tempRootDir, recursive: true);
        }
        catch (Exception)
        {
            // Best-effort cleanup.
        }
        base.TearDown();
    }

    private void DestroyWorld()
    {
        if (coordObj != null) { UnityEngine.Object.DestroyImmediate(coordObj); coordObj = null; }
        if (p1Obj != null) { UnityEngine.Object.DestroyImmediate(p1Obj); p1Obj = null; }
        if (camObj != null) { UnityEngine.Object.DestroyImmediate(camObj); camObj = null; }
    }

    private LocalJsonWorldStore CreateStore(
        WorldStoreEnvironment env = WorldStoreEnvironment.AutomatedTest,
        Action<AtomicWriteStage, string> faultHook = null,
        string overrideBaseDir = null)
    {
        return new LocalJsonWorldStore(overrideBaseDir ?? tempRootDir, env, () => clockUtc, faultHook);
    }

    private IEnumerator SpawnP1WithPersistentStore(
        IWorldStateStore store,
        string worldId,
        string playerId,
        string displayName)
    {
        camObj = new GameObject("P2A4B1_Camera");
        camObj.tag = "MainCamera";
        camObj.AddComponent<Camera>();

        p1Obj = new GameObject("HuluLarenP1_P2A4B1Test");
        p1Obj.AddComponent<HuluLarenP1>();
        yield return null;

        coordObj = new GameObject("P2ACoordinator_P2A4B1Test");
        var coord = coordObj.AddComponent<HuluLarenP2ACoordinator>();
        coord.AutoAdvance = false;
        coord.SpawnDefaultInspectionTargets = false;
        coord.SpawnReportBoards = true;
        coord.BindTo(p1Obj.GetComponent<HuluLarenP1>());
        coord.ConfigureDiscoverySession(store, worldId, playerId, displayName, () => clockUtc);
        coord.SetCycleTime(2.0);
        yield return null;
        yield return null;
    }

    // -------------------------------------------------------------------------
    // 1. OS-level Exclusive Lock Contention -> StoreBusy vs IoError, lock tidak dihapus
    // -------------------------------------------------------------------------
    [Test]
    public void P2A4B1_01_OsLockContention_StoreBusy_NeverDeletesLock_AndDistinguishesIoError()
    {
        var store = CreateStore();
        string lockPath = store.GetWorldLockFilePath("w_oslock");
        Directory.CreateDirectory(store.LocksDirectory);

        // Pegang file lock OS langsung tanpa menyentuh Interlocked in-process (simulasi proses kedua!)
        using (var externalLock = new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
        {
            var sw = Stopwatch.StartNew();
            StoreLoadResult<WorldState> loadW = store.LoadWorldWithStatus("w_oslock");
            WorldState cand = WorldState.CreateDefault("w_oslock");
            cand.Revision = 1;
            StoreSaveResult<WorldState> saveW = store.TrySaveWorldWithStatus(cand, 0);
            StoreLoadResult<PlayerState> loadP = store.LoadPlayerWithStatus("w_oslock", "player_a");
            PlayerState p = PlayerState.CreateDefault("w_oslock", "player_a", "Kendi");
            p.HasNorthProof = true;
            StoreSaveResult<PlayerState> saveP = store.TrySavePlayerWithStatus(p);
            StoreOperationStatus resetW = store.ResetWorldWithStatus("w_oslock");
            sw.Stop();

            Assert.AreEqual(StoreOperationStatus.StoreBusy, loadW.Status);
            Assert.AreEqual(StoreOperationStatus.StoreBusy, saveW.Status);
            Assert.AreEqual(StoreOperationStatus.StoreBusy, loadP.Status);
            Assert.AreEqual(StoreOperationStatus.StoreBusy, saveP.Status);
            Assert.AreEqual(StoreOperationStatus.StoreBusy, resetW);
            Assert.Less(sw.ElapsedMilliseconds, 250L, "StoreBusy must return immediately without blocking retries.");
        }

        // Setelah lock dilepas, file lock TIDAK dihapus dan operasi kembali Ok
        Assert.IsTrue(File.Exists(lockPath), "Lock file must NOT be deleted on release.");
        Assert.AreEqual(StoreOperationStatus.Ok, store.LoadWorldWithStatus("w_oslock").Status);
        Assert.IsTrue(File.Exists(lockPath), "Lock file must persist after store releases lock.");

        // Bedakan contention (StoreBusy) dari kegagalan I/O lain (IoError):
        // Buat direktori dengan nama sama seperti file lock sehingga membuka FileStream gagal bukan karena sharing violation
        string badBase = Path.Combine(tempRootDir, "bad_lock_root");
        var badStore = CreateStore(overrideBaseDir: badBase);
        string collidingDirAsLockFile = badStore.GetWorldLockFilePath("w_iofail");
        Directory.CreateDirectory(collidingDirAsLockFile);

        StoreLoadResult<WorldState> ioFailRes = badStore.LoadWorldWithStatus("w_iofail");
        Assert.AreEqual(StoreOperationStatus.IoError, ioFailRes.Status, "Non-contention lock I/O error must report IoError, NOT StoreBusy.");
    }

    // -------------------------------------------------------------------------
    // 2. Torn Transaction: World sukses, Player gagal -> PlayerSyncPending + Rekonsiliasi Idempoten
    // -------------------------------------------------------------------------
    [Test]
    public void P2A4B1_02_TornTransaction_WorldSuccess_PlayerFailure_SetsPlayerSyncPending_AndReconciles()
    {
        var inner = CreateStore();
        var wrapper = new PlayerFailPersistentStoreWrapper(inner);
        var service = new DiscoveryService(wrapper, () => clockUtc);

        // Siapkan bukti utara terlebih dahulu
        Assert.AreEqual(DiscoveryOutcome.Success, service.RecordPersonalProof("w_torn_tx", "player_a", ProofDirection.North, "Kendi").Outcome);

        // Paksa SavePlayer gagal setelah WorldState commit sukses
        wrapper.FailPlayerSave = true;
        BoardSubmissionResult res = service.SubmitNorthReport("w_torn_tx", "player_a", "Kendi", expectedRevision: 0);

        Assert.IsTrue(res.Succeeded, "Public world contribution must succeed even when player save fails.");
        Assert.IsTrue(res.MutatedWorld);
        Assert.IsTrue(res.PlayerSyncPending, "BoardSubmissionResult.PlayerSyncPending must be true when player save fails.");
        StringAssert.Contains("Sinkronisasi profil tertunda", res.Message);
        Assert.AreEqual(1, res.Revision);
        Assert.AreEqual(RouteStage.NorthReported, res.RouteStage);

        // Disk world sudah rev 1, sedangkan disk player belum punya SubmittedRole report_north
        Assert.AreEqual(1, inner.LoadWorld("w_torn_tx").Revision);
        Assert.AreEqual(1, inner.LoadWorld("w_torn_tx").History.Count);
        Assert.IsFalse(inner.LoadPlayer("w_torn_tx", "player_a").HasSubmittedRole(DiscoveryActionIds.ReportNorth));

        // Pulihkan I/O dan jalankan rekonsiliasi berulang secara idempoten (3x)
        wrapper.FailPlayerSave = false;
        for (int i = 0; i < 3; i++)
        {
            PlayerState rec = service.ReconcilePlayerWithWorld("w_torn_tx", "player_a", out StoreOperationStatus syncStatus);
            Assert.AreEqual(StoreOperationStatus.Ok, syncStatus);
            Assert.IsTrue(rec.HasSubmittedRole(DiscoveryActionIds.ReportNorth));
            Assert.AreEqual(1, rec.SubmittedRoles.Count);
            Assert.AreEqual(1, rec.LastSyncedWorldRevision);
        }

        // World revision dan history tidak pernah digandakan
        WorldState finalWorld = inner.LoadWorld("w_torn_tx");
        Assert.AreEqual(1, finalWorld.Revision);
        Assert.AreEqual(1, finalWorld.History.Count);
    }

    // -------------------------------------------------------------------------
    // 3. Failed Backup Promotion -> Backup valid tetap utuh, status IoError (bukan RecoveredFromBackup)
    // -------------------------------------------------------------------------
    [Test]
    public void P2A4B1_03_FailedBackupPromotion_PreservesValidBackup_AndReportsIoError()
    {
        var store = CreateStore();
        var svc = new DiscoveryService(store, () => clockUtc);

        svc.RecordPersonalProof("w_promo", "player_a", ProofDirection.North, "Kendi");
        Assert.IsTrue(svc.SubmitNorthReport("w_promo", "player_a", "Kendi", 0).Succeeded);
        svc.RecordPersonalProof("w_promo", "player_b", ProofDirection.South, "Ranting");
        Assert.IsTrue(svc.SubmitSouthVerification("w_promo", "player_b", "Ranting", 1).Succeeded);

        // Korupsikan primary (rev 2), pertahankan backup (rev 1)
        string primaryPath = store.GetWorldFilePath("w_promo");
        string backupPath = store.GetWorldBackupPath("w_promo");
        string bakBytesBefore = File.ReadAllText(backupPath, Utf8NoBom);
        File.WriteAllText(primaryPath, "{corrupt_primary", Utf8NoBom);

        // Inject kegagalan saat promosi backup ke primary
        var failingPromoStore = CreateStore(faultHook: (stage, _) =>
        {
            if (stage == AtomicWriteStage.BeforeBackupPromotion)
                throw new IOException("Simulated disk full during backup promotion.");
        });

        StoreLoadResult<WorldState> failedPromo = failingPromoStore.LoadWorldWithStatus("w_promo");
        Assert.AreEqual(StoreOperationStatus.IoError, failedPromo.Status, "Failed backup promotion must return IoError, NOT RecoveredFromBackup.");
        Assert.IsTrue(File.Exists(backupPath), "Valid backup must be preserved when promotion fails.");
        Assert.AreEqual(bakBytesBefore, File.ReadAllText(backupPath, Utf8NoBom));

        // Setelah kondisi I/O pulih, load berikutnya berhasil mempromosikan backup -> primary!
        StoreLoadResult<WorldState> recovered = store.LoadWorldWithStatus("w_promo");
        Assert.AreEqual(StoreOperationStatus.RecoveredFromBackup, recovered.Status);
        Assert.AreEqual(1, recovered.Value.Revision);
        Assert.AreEqual(RouteStage.NorthReported, recovered.Value.RouteStage);
        Assert.IsTrue(File.Exists(primaryPath));
    }

    // -------------------------------------------------------------------------
    // 4. Corrupt Primary & Backup vs Fresh vs Storage I/O Failure
    // -------------------------------------------------------------------------
    [Test]
    public void P2A4B1_04_DistinguishesFresh_CorruptBoth_AndStorageIoFailure()
    {
        var store = CreateStore();

        // A. Fresh non-existent save -> Ok + IsFreshDefault=true
        StoreLoadResult<WorldState> fresh = store.LoadWorldWithStatus("w_fresh_new");
        Assert.AreEqual(StoreOperationStatus.Ok, fresh.Status);
        Assert.IsTrue(fresh.IsFreshDefault);

        // B. Primary & Backup keduanya korup -> karantina keduanya + RecoveredFresh
        Directory.CreateDirectory(store.WorldsDirectory);
        string pPath = store.GetWorldFilePath("w_both_bad");
        string bPath = store.GetWorldBackupPath("w_both_bad");
        File.WriteAllText(pPath, "{broken_primary", Utf8NoBom);
        File.WriteAllText(bPath, "{broken_backup", Utf8NoBom);

        StoreLoadResult<WorldState> bothBad = store.LoadWorldWithStatus("w_both_bad");
        Assert.AreEqual(StoreOperationStatus.RecoveredFresh, bothBad.Status);
        Assert.AreEqual(0, bothBad.Value.Revision);
        Assert.IsFalse(File.Exists(pPath));
        Assert.IsFalse(File.Exists(bPath));
        string[] quarantined = Directory.GetFiles(store.WorldsDirectory, "world_w_both_bad.json*.corrupt.*");
        Assert.AreEqual(2, quarantined.Length, "Both corrupt primary and corrupt backup must be quarantined.");

        // C. Storage read failure (file terkunci / tidak dapat dibaca) -> IoError, TIDAK dikarantina!
        var svc = new DiscoveryService(store, () => clockUtc);
        svc.RecordPersonalProof("w_io_read", "player_a", ProofDirection.North, "Kendi");
        Assert.IsTrue(svc.SubmitNorthReport("w_io_read", "player_a", "Kendi", 0).Succeeded);

        string readPath = store.GetWorldFilePath("w_io_read");
        using (var exclusiveReadBlock = new FileStream(readPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            StoreLoadResult<WorldState> ioReadFail = store.LoadWorldWithStatus("w_io_read");
            Assert.AreEqual(StoreOperationStatus.IoError, ioReadFail.Status, "Storage read failure must return IoError.");
        }

        Assert.IsTrue(File.Exists(readPath), "Storage read failure must NOT quarantine or delete primary file.");
        Assert.AreEqual(0, Directory.GetFiles(store.WorldsDirectory, "world_w_io_read.json.corrupt.*").Length);
        Assert.AreEqual(1, store.LoadWorldWithStatus("w_io_read").Value.Revision);
    }

    // -------------------------------------------------------------------------
    // 5. Future Schema Protection pada Player & Backup menolak ResetWorld
    // -------------------------------------------------------------------------
    [Test]
    public void P2A4B1_05_FutureSchema_OnPlayerOrBackup_RefusesResetAndPreservesFiles()
    {
        var store = CreateStore();
        var svc = new DiscoveryService(store, () => clockUtc);

        svc.RecordPersonalProof("w_fut_p", "player_a", ProofDirection.North, "Kendi");
        Assert.IsTrue(svc.SubmitNorthReport("w_fut_p", "player_a", "Kendi", 0).Succeeded);

        // Sisipkan file player future schema (SchemaVersion=99) pada world v1
        string futurePlayerPath = store.GetPlayerFilePath("w_fut_p", "player_future");
        string futurePlayerJson = "{\"WorldId\":\"w_fut_p\",\"PlayerId\":\"player_future\",\"SchemaVersion\":99}";
        File.WriteAllText(futurePlayerPath, futurePlayerJson, Utf8NoBom);

        Assert.AreEqual(StoreOperationStatus.ReadOnlyFutureSchema, store.ResetWorldWithStatus("w_fut_p"));
        Assert.IsTrue(File.Exists(store.GetWorldFilePath("w_fut_p")), "Reset must NOT delete world when any player has future schema.");
        Assert.AreEqual(futurePlayerJson, File.ReadAllText(futurePlayerPath, Utf8NoBom));
    }

    // -------------------------------------------------------------------------
    // 6. Interrupted Reset Marker -> Pemulihan Reset Terputus, Lock & World Lain Aman
    // -------------------------------------------------------------------------
    [Test]
    public void P2A4B1_06_InterruptedReset_MarkerCompletesOnNextLoad_PreservingLockAndOtherWorld()
    {
        var store = CreateStore();
        var svc = new DiscoveryService(store, () => clockUtc);

        // Siapkan w_target (rev 2 -> punya primary + .bak + player) dan w_keep (rev 1 -> harus utuh)
        svc.RecordPersonalProof("w_target", "player_a", ProofDirection.North, "Kendi");
        Assert.IsTrue(svc.SubmitNorthReport("w_target", "player_a", "Kendi", 0).Succeeded);
        svc.RecordPersonalProof("w_target", "player_b", ProofDirection.South, "Ranting");
        Assert.IsTrue(svc.SubmitSouthVerification("w_target", "player_b", "Ranting", 1).Succeeded);

        svc.RecordPersonalProof("w_keep", "player_a", ProofDirection.North, "Kendi");
        Assert.IsTrue(svc.SubmitNorthReport("w_keep", "player_a", "Kendi", 0).Succeeded);

        string markerPath = store.GetWorldResetMarkerPath("w_target");
        string lockPath = store.GetWorldLockFilePath("w_target");

        // Simulasikan crash tepat setelah reset marker ditulis (sebelum file dihapus)
        var interruptedResetStore = CreateStore(faultHook: (stage, _) =>
        {
            if (stage == AtomicWriteStage.DuringResetAfterMarker)
                throw new IOException("Simulated power loss mid-reset.");
        });

        StoreOperationStatus interruptedStatus = interruptedResetStore.ResetWorldWithStatus("w_target");
        Assert.AreEqual(StoreOperationStatus.IoError, interruptedStatus, "Interrupted reset must NOT return Ok.");
        Assert.IsTrue(File.Exists(markerPath), "Persistent reset marker must exist after interrupted reset.");
        Assert.IsTrue(File.Exists(lockPath), "Active lock file must never be deleted by reset.");

        // Load berikutnya secara otomatis menuntaskan reset terputus & membersihkan marker!
        StoreLoadResult<WorldState> afterRecovery = store.LoadWorldWithStatus("w_target");
        Assert.AreEqual(StoreOperationStatus.RecoveredFresh, afterRecovery.Status);
        Assert.AreEqual(0, afterRecovery.Value.Revision);
        Assert.AreEqual(RouteStage.Unreported, afterRecovery.Value.RouteStage);
        Assert.IsFalse(File.Exists(markerPath), "Reset marker must be removed once reset completes.");
        Assert.IsFalse(File.Exists(store.GetWorldFilePath("w_target")));
        Assert.IsFalse(File.Exists(store.GetWorldBackupPath("w_target")));
        Assert.IsFalse(Directory.Exists(store.GetPlayerWorldDirectory("w_target")));
        Assert.IsTrue(File.Exists(lockPath), "Lock file must remain intact after reset completes.");

        // w_keep tidak tersentuh sedikit pun
        Assert.AreEqual(1, store.LoadWorld("w_keep").Revision);
        Assert.IsTrue(store.LoadPlayer("w_keep", "player_a").HasNorthProof);
    }

    // -------------------------------------------------------------------------
    // 7. Runtime Coordinator Integration + Simulated Full App Restart + Profile Isolation
    // -------------------------------------------------------------------------
    [UnityTest]
    public IEnumerator P2A4B1_07_RuntimeCoordinator_LocalJsonStore_RestartAndProfileIsolation()
    {
        const string worldId = "w_coord_disk";

        // Sesi 1: Pemain A melapor ke Papan Utara -> ditulis ke disk JSON
        var store1 = CreateStore();
        yield return SpawnP1WithPersistentStore(store1, worldId, "player_a", "Kendi");
        var coord1 = coordObj.GetComponent<HuluLarenP2ACoordinator>();

        Assert.AreEqual(RouteStage.Unreported, coord1.CachedWorldStage);
        Assert.AreEqual(DiscoveryOutcome.Success, coord1.DiscoveryService.RecordPersonalProof(worldId, "player_a", ProofDirection.North, "Kendi").Outcome);
        BoardSubmissionResult r1 = coord1.DiscoveryService.SubmitNorthReport(worldId, "player_a", "Kendi", 0);
        Assert.IsTrue(r1.Succeeded);
        Assert.IsFalse(r1.PlayerSyncPending);
        coord1.SyncDiscoveryCacheAndBoards(restoreSilentProofToTracker: true);
        Assert.AreEqual(1, coord1.BoardNorthTarget.VisibleParchmentCount);
        Assert.IsTrue(coord1.BoardSouthTarget.IsPendingMarkerVisible);

        // Tutup seluruh scene & store (simulasi restart aplikasi penuh)
        DestroyWorld();
        yield return null;

        // Sesi 2: Store BARU + Coordinator BARU membaca dari disk, switch ke Pemain B (terisolasi!) & verifikasi
        var store2 = CreateStore();
        yield return SpawnP1WithPersistentStore(store2, worldId, "player_a", "Kendi");
        var p1_2 = p1Obj.GetComponent<HuluLarenP1>();
        var coord2 = coordObj.GetComponent<HuluLarenP2ACoordinator>();

        Assert.AreEqual(RouteStage.NorthReported, coord2.CachedWorldStage);
        Assert.AreEqual(1, coord2.CachedWorldRevision);
        Assert.IsTrue(p1_2.Crossing.VerifiedNorth, "Player A proof must be restored silently from disk.");
        Assert.AreEqual(1, coord2.BoardNorthTarget.VisibleParchmentCount);
        Assert.IsTrue(coord2.BoardSouthTarget.IsPendingMarkerVisible);

        // Beralih ke Pemain B -> tidak mewarisi bukti A
        coord2.SwitchProfile("player_b", "Ranting");
        yield return null;
        Assert.IsFalse(p1_2.Crossing.VerifiedNorth);
        Assert.IsFalse(coord2.CachedPlayerHasNorthProof);

        Assert.AreEqual(DiscoveryOutcome.Success, coord2.DiscoveryService.RecordPersonalProof(worldId, "player_b", ProofDirection.South, "Ranting").Outcome);
        BoardSubmissionResult r2 = coord2.DiscoveryService.SubmitSouthVerification(worldId, "player_b", "Ranting", 1);
        Assert.IsTrue(r2.Succeeded);
        Assert.IsFalse(r2.PlayerSyncPending);
        coord2.SyncDiscoveryCacheAndBoards(restoreSilentProofToTracker: true);

        // Tutup lagi -> Sesi 3 memastikan TwoWayVerified + atribusi Kendi/Ranting bertahan lintas restart!
        DestroyWorld();
        yield return null;

        var store3 = CreateStore();
        yield return SpawnP1WithPersistentStore(store3, worldId, "player_b", "Ranting");
        var coord3 = coordObj.GetComponent<HuluLarenP2ACoordinator>();

        WorldState persisted = coord3.DiscoveryService.GetWorldSnapshot(worldId);
        Assert.AreEqual(RouteStage.TwoWayVerified, persisted.RouteStage);
        Assert.AreEqual(2, persisted.Revision);
        Assert.AreEqual("Kendi", persisted.FirstFinder.PrimaryDisplayName);
        Assert.AreEqual("Ranting", persisted.VerifiedReturn.PrimaryDisplayName);
        Assert.AreEqual(2, coord3.BoardNorthTarget.VisibleParchmentCount);
        Assert.AreEqual(2, coord3.BoardSouthTarget.VisibleParchmentCount);
        Assert.IsTrue(coord3.BoardNorthTarget.IsVerifiedCrestVisible);
        Assert.IsTrue(coord3.BoardSouthTarget.IsVerifiedCrestVisible);
    }

    // -------------------------------------------------------------------------
    // 8. Pengukuran Durasi Disk I/O & Audit Zero-Allocation Steady-State dengan LocalJsonWorldStore
    // -------------------------------------------------------------------------
    [UnityTest]
    public IEnumerator P2A4B1_08_DiskIoLatency_And_ZeroAllocSteadyState_WithLocalJsonStore()
    {
        var store = CreateStore();
        const string worldId = "w_perf_disk";

        // 1. Ukur durasi aktual Disk I/O (ms)
        var svc = new DiscoveryService(store, () => clockUtc);
        var sw = Stopwatch.StartNew();
        svc.RecordPersonalProof(worldId, "player_a", ProofDirection.North, "Kendi");
        double savePlayerMs = sw.Elapsed.TotalMilliseconds;

        sw.Restart();
        BoardSubmissionResult sub = svc.SubmitNorthReport(worldId, "player_a", "Kendi", 0);
        double saveWorldAndPlayerMs = sw.Elapsed.TotalMilliseconds;
        Assert.IsTrue(sub.Succeeded);

        sw.Restart();
        StoreLoadResult<WorldState> lw = store.LoadWorldWithStatus(worldId);
        double loadWorldMs = sw.Elapsed.TotalMilliseconds;
        Assert.AreEqual(StoreOperationStatus.Ok, lw.Status);

        sw.Restart();
        StoreLoadResult<PlayerState> lp = store.LoadPlayerWithStatus(worldId, "player_a");
        double loadPlayerMs = sw.Elapsed.TotalMilliseconds;
        Assert.AreEqual(StoreOperationStatus.Ok, lp.Status);

        sw.Restart();
        StoreOperationStatus rst = store.ResetWorldWithStatus(worldId);
        double resetMs = sw.Elapsed.TotalMilliseconds;
        Assert.AreEqual(StoreOperationStatus.Ok, rst);

        Debug.Log(
            $"[RAVELDIS_P2A4_DISK_IO] savePlayer={savePlayerMs:F2}ms | submitWorld+Player={saveWorldAndPlayerMs:F2}ms | " +
            $"loadWorld={loadWorldMs:F2}ms | loadPlayer={loadPlayerMs:F2}ms | resetWorld={resetMs:F2}ms | " +
            $"writeThroughFallback={store.LastWriteUsedWriteThroughFallback}");

        // 2. Audit Zero-Alloc Steady-State (60 warmup + 600 idle + 600 active board) dengan LocalJsonWorldStore aktif di Coordinator
        yield return SpawnP1WithPersistentStore(store, worldId, "player_a", "Kendi");
        var p1 = p1Obj.GetComponent<HuluLarenP1>();
        var coord = coordObj.GetComponent<HuluLarenP2ACoordinator>();

        MethodInfo postGroundMethod = typeof(HuluLarenP2ACoordinator).GetMethod(
            "HandlePostGroundEvaluated",
            BindingFlags.NonPublic | BindingFlags.Instance);
        var invokePostGround = (HuluLarenP1.PostGroundEvaluatedHandler)Delegate.CreateDelegate(
            typeof(HuluLarenP1.PostGroundEvaluatedHandler),
            coord,
            postGroundMethod);
        PlayerInputFrame idleInput = new PlayerInputFrame(Vector2.zero, Vector2.zero, false);

        const int warmupFrames = 60;
        const int steadyFrames = 600;

        long calib0 = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
        byte[] calibBuf = new byte[4096];
        calibBuf[0] = 1;
        long calibDelta = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() - calib0;
        GC.KeepAlive(calibBuf);
        Assert.GreaterOrEqual(calibDelta, 4096L);

        // 600 frame idle
        p1.TeleportPlayerForSession(new Vector3(-6f, 0.08f, -12f), isNorth: false);
        yield return null;
        for (int i = 0; i < warmupFrames; i++) invokePostGround(in idleInput, 1f / 60f);
        long i0 = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
        for (int i = 0; i < steadyFrames; i++) invokePostGround(in idleInput, 1f / 60f);
        long idleBytes = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() - i0;

        // 600 frame active board
        Vector3 standPos = coord.BoardSouthTarget.transform.position + coord.BoardSouthTarget.transform.forward * 1.40f;
        standPos.y = 0.08f;
        Vector3 toBoard = coord.BoardSouthTarget.InteractionPoint - standPos;
        float yaw = Mathf.Atan2(toBoard.x, toBoard.z) * Mathf.Rad2Deg;
        p1.TeleportPlayerForSession(standPos, isNorth: false);
        p1.OrbitCamera?.SetOrientationForTest(yaw, 14f, 3.3f);
        p1.SnapCameraToPlayer();
        yield return null;
        for (int i = 0; i < warmupFrames; i++) invokePostGround(in idleInput, 1f / 60f);
        Assert.AreEqual(ReportBoardTarget.BoardSouthTargetId, coord.LastDisplayedTargetId);

        long a0 = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
        for (int i = 0; i < steadyFrames; i++) invokePostGround(in idleInput, 1f / 60f);
        long activeBoardBytes = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() - a0;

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
            $"[RAVELDIS_P2A4_B1_PROFILING] counter=Profiler.GetMonoUsedSizeLong monoCalib={calibDelta}B | " +
            $"warmup={warmupFrames} steady={steadyFrames} | steadyIdle={idleBytes}B | steadyActiveBoard={activeBoardBytes}B | " +
            $"unityWholeFrameSamples={wholeSamples} avg={wholeAvg:F1}B max={wholeMax}B");

        Assert.AreEqual(0L, idleBytes, $"Steady idle path with LocalJsonWorldStore allocated {idleBytes}B.");
        Assert.AreEqual(0L, activeBoardBytes, $"Steady active board path with LocalJsonWorldStore allocated {activeBoardBytes}B.");
    }
}
