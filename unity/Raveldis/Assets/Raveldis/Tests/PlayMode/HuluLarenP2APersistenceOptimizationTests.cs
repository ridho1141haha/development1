using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using NUnit.Framework;
using Raveldis.P2A.Discovery;

/// <summary>
/// Suite pengujian P2A.4-C1 — Konsolidasi Transaksi Single-Lock, Relokasi Orphan Cleanup,
/// Stale Revision CAS, Concurrent Contention, Fault Setelah World Commit, Lock Release Setelah Exception,
/// Duplicate Submission, dan Kompatibilitas Store Lama.
/// </summary>
public class HuluLarenP2APersistenceOptimizationTests
{
    private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

    private string tempRootDir;
    private DateTime clockUtc;

    /// <summary>
    /// Wrapper non-transaksional (hanya IPersistentWorldStateStore) untuk memastikan fallback kompatibilitas lama tetap utuh.
    /// </summary>
    private sealed class LegacyPersistentWrapper : IPersistentWorldStateStore
    {
        private readonly LocalJsonWorldStore inner;

        public LegacyPersistentWrapper(LocalJsonWorldStore inner)
        {
            this.inner = inner;
        }

        public WorldStoreEnvironment Environment => inner.Environment;
        public string EnvironmentRootDirectory => inner.EnvironmentRootDirectory;
        public WorldState LoadWorld(string worldId) => inner.LoadWorld(worldId);
        public bool TrySaveWorld(WorldState world, int expectedRevision, out WorldState latestSnapshot) => inner.TrySaveWorld(world, expectedRevision, out latestSnapshot);
        public PlayerState LoadPlayer(string worldId, string playerId) => inner.LoadPlayer(worldId, playerId);
        public void SavePlayer(PlayerState player) => inner.SavePlayer(player);
        public void ResetWorld(string worldId) => inner.ResetWorld(worldId);
        public StoreLoadResult<WorldState> LoadWorldWithStatus(string worldId) => inner.LoadWorldWithStatus(worldId);
        public StoreSaveResult<WorldState> TrySaveWorldWithStatus(WorldState world, int expectedRevision) => inner.TrySaveWorldWithStatus(world, expectedRevision);
        public StoreLoadResult<PlayerState> LoadPlayerWithStatus(string worldId, string playerId) => inner.LoadPlayerWithStatus(worldId, playerId);
        public StoreSaveResult<PlayerState> TrySavePlayerWithStatus(PlayerState player) => inner.TrySavePlayerWithStatus(player);
        public StoreOperationStatus ResetWorldWithStatus(string worldId) => inner.ResetWorldWithStatus(worldId);
    }

    /// <summary>
    /// Wrapper transaksional untuk mensimulasikan kegagalan commit player di dalam single-lock transaction
    /// setelah commit world sukses, sehingga PlayerSyncPending terverifikasi pada jalur transaksional.
    /// </summary>
    private sealed class PlayerCommitFailTransactionalWrapper : ITransactionalWorldStateStore
    {
        private readonly LocalJsonWorldStore inner;
        public bool FailPlayerCommit;

        public PlayerCommitFailTransactionalWrapper(LocalJsonWorldStore inner)
        {
            this.inner = inner;
        }

        public WorldStoreEnvironment Environment => inner.Environment;
        public string EnvironmentRootDirectory => inner.EnvironmentRootDirectory;
        public WorldState LoadWorld(string worldId) => inner.LoadWorld(worldId);
        public bool TrySaveWorld(WorldState world, int expectedRevision, out WorldState latestSnapshot) => inner.TrySaveWorld(world, expectedRevision, out latestSnapshot);
        public PlayerState LoadPlayer(string worldId, string playerId) => inner.LoadPlayer(worldId, playerId);
        public void SavePlayer(PlayerState player) => inner.SavePlayer(player);
        public void ResetWorld(string worldId) => inner.ResetWorld(worldId);
        public StoreLoadResult<WorldState> LoadWorldWithStatus(string worldId) => inner.LoadWorldWithStatus(worldId);
        public StoreSaveResult<WorldState> TrySaveWorldWithStatus(WorldState world, int expectedRevision) => inner.TrySaveWorldWithStatus(world, expectedRevision);
        public StoreLoadResult<PlayerState> LoadPlayerWithStatus(string worldId, string playerId) => inner.LoadPlayerWithStatus(worldId, playerId);
        public StoreSaveResult<PlayerState> TrySavePlayerWithStatus(PlayerState player) => inner.TrySavePlayerWithStatus(player);
        public StoreOperationStatus ResetWorldWithStatus(string worldId) => inner.ResetWorldWithStatus(worldId);

        public WorldTransactionResult<TResult> ExecuteWorldTransaction<TResult>(
            string worldId,
            Func<IWorldTransactionScope, TResult> transactionBody)
        {
            return inner.ExecuteWorldTransaction(worldId, scope => transactionBody(new InterceptingScope(scope, this)));
        }

        private sealed class InterceptingScope : IWorldTransactionScope
        {
            private readonly IWorldTransactionScope innerScope;
            private readonly PlayerCommitFailTransactionalWrapper owner;

            public InterceptingScope(IWorldTransactionScope innerScope, PlayerCommitFailTransactionalWrapper owner)
            {
                this.innerScope = innerScope;
                this.owner = owner;
            }

            public StoreLoadResult<WorldState> LoadWorldUnlocked(string worldId) => innerScope.LoadWorldUnlocked(worldId);
            public StoreLoadResult<PlayerState> LoadPlayerUnlocked(string worldId, string playerId) => innerScope.LoadPlayerUnlocked(worldId, playerId);
            public StoreSaveResult<WorldState> TryCommitWorldUnlocked(WorldState world, int expectedRevision, WorldState knownDiskWorld) =>
                innerScope.TryCommitWorldUnlocked(world, expectedRevision, knownDiskWorld);

            public StoreSaveResult<PlayerState> TryCommitPlayerUnlocked(PlayerState player, bool worldAlreadyValidatedWritable, bool playerAlreadyValidatedWritable)
            {
                if (owner.FailPlayerCommit)
                {
                    return new StoreSaveResult<PlayerState>(
                        StoreOperationStatus.IoError,
                        succeeded: false,
                        latestSnapshot: null,
                        diagnosticMessage: "Simulated player commit failure inside single-lock transaction.");
                }

                return innerScope.TryCommitPlayerUnlocked(player, worldAlreadyValidatedWritable, playerAlreadyValidatedWritable);
            }
        }
    }

    [SetUp]
    public void SetUp()
    {
        tempRootDir = Path.Combine(Path.GetTempPath(), "raveldis_p2a4_c1_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRootDir);
        clockUtc = new DateTime(2026, 12, 30, 17, 0, 0, DateTimeKind.Utc);
    }

    [TearDown]
    public void TearDown()
    {
        try
        {
            if (!string.IsNullOrEmpty(tempRootDir) && Directory.Exists(tempRootDir))
                Directory.Delete(tempRootDir, recursive: true);
        }
        catch (Exception)
        {
            // Best-effort cleanup.
        }
    }

    private LocalJsonWorldStore CreateStore(Action<AtomicWriteStage, string> faultHook = null)
    {
        return new LocalJsonWorldStore(tempRootDir, WorldStoreEnvironment.AutomatedTest, () => clockUtc, faultHook);
    }

    // -------------------------------------------------------------------------
    // 1. Single-lock transaction: tepat 1 lock & 0 disk read/scan redundan
    // -------------------------------------------------------------------------
    [Test]
    public void P2A4C1_01_SingleLockTransaction_ReportVerifyPickupInstall_UsesSingleLockAndZeroRedundantReads()
    {
        var store = CreateStore();
        var svc = new DiscoveryService(store, () => clockUtc);
        const string wid = "w_single_lock";

        // Simulasikan first-load boot
        Assert.AreEqual(StoreOperationStatus.Ok, store.LoadWorldWithStatus(wid).Status);
        Assert.AreEqual(DiscoveryOutcome.Success, svc.RecordPersonalProof(wid, "player_a", ProofDirection.North, "Kendi").Outcome);
        Assert.AreEqual(DiscoveryOutcome.Success, svc.RecordPersonalProof(wid, "player_b", ProofDirection.South, "Ranting").Outcome);

        // A. SubmitNorthReport -> tepat 1 lock, <=1 world read, <=1 player read, 0 orphan scan
        store.ResetDiagnosticCountersForTest();
        BoardSubmissionResult r1 = svc.SubmitNorthReport(wid, "player_a", "Kendi", expectedRevision: 0);
        Assert.IsTrue(r1.Succeeded);
        Assert.AreEqual(1, r1.Revision);
        Assert.AreEqual(1, store.LockAcquireCount, "SubmitNorthReport wajib menggunakan tepat 1 WorldLockScope.");
        Assert.LessOrEqual(store.WorldDiskReadCount, 1, "SubmitNorthReport tidak boleh membaca world disk redundan.");
        Assert.AreEqual(1, store.PlayerDiskReadCount, "SubmitNorthReport wajib tepat 1 player disk read.");
        Assert.AreEqual(0, store.OrphanCleanupScanCount, "Hot-path SubmitNorthReport tidak boleh melakukan directory scan.");

        // B. SubmitSouthVerification -> tepat 1 lock, 1 world read, 1 player read, 0 orphan scan
        store.ResetDiagnosticCountersForTest();
        BoardSubmissionResult r2 = svc.SubmitSouthVerification(wid, "player_b", "Ranting", expectedRevision: 1);
        Assert.IsTrue(r2.Succeeded);
        Assert.AreEqual(2, r2.Revision);
        Assert.AreEqual(1, store.LockAcquireCount, "SubmitSouthVerification wajib menggunakan tepat 1 WorldLockScope.");
        Assert.AreEqual(1, store.WorldDiskReadCount, "SubmitSouthVerification wajib tepat 1 world disk read.");
        Assert.AreEqual(1, store.PlayerDiskReadCount, "SubmitSouthVerification wajib tepat 1 player disk read.");
        Assert.AreEqual(0, store.OrphanCleanupScanCount, "Hot-path SubmitSouthVerification tidak boleh melakukan directory scan.");

        // C. PickupRope -> tepat 1 lock, 1 world read, 1 player read, 0 orphan scan
        store.ResetDiagnosticCountersForTest();
        BoardSubmissionResult r3 = svc.PickupRope(wid, "player_a", "Kendi");
        Assert.IsTrue(r3.Succeeded);
        Assert.IsFalse(r3.MutatedWorld);
        Assert.AreEqual(2, r3.Revision);
        Assert.AreEqual(1, store.LockAcquireCount, "PickupRope wajib menggunakan tepat 1 WorldLockScope.");
        Assert.AreEqual(1, store.WorldDiskReadCount, "PickupRope wajib tepat 1 world disk read.");
        Assert.AreEqual(1, store.PlayerDiskReadCount, "PickupRope wajib tepat 1 player disk read.");
        Assert.AreEqual(0, store.OrphanCleanupScanCount, "Hot-path PickupRope tidak boleh melakukan directory scan.");

        // D. InstallRope -> tepat 1 lock, 1 world read, 1 player read, 0 orphan scan
        store.ResetDiagnosticCountersForTest();
        BoardSubmissionResult r4 = svc.InstallRope(wid, "player_a", "Kendi", expectedRevision: 2);
        Assert.IsTrue(r4.Succeeded);
        Assert.IsTrue(r4.MutatedWorld);
        Assert.AreEqual(RouteStage.RopeInstalled, r4.RouteStage);
        Assert.AreEqual(3, r4.Revision);
        Assert.AreEqual(1, store.LockAcquireCount, "InstallRope wajib menggunakan tepat 1 WorldLockScope.");
        Assert.AreEqual(1, store.WorldDiskReadCount, "InstallRope wajib tepat 1 world disk read.");
        Assert.AreEqual(1, store.PlayerDiskReadCount, "InstallRope wajib tepat 1 player disk read.");
        Assert.AreEqual(0, store.OrphanCleanupScanCount, "Hot-path InstallRope tidak boleh melakukan directory scan.");

        WorldState finalWorld = store.LoadWorld(wid);
        Assert.AreEqual(RouteStage.RopeInstalled, finalWorld.RouteStage);
        Assert.AreEqual(3, finalWorld.Revision);
        Assert.AreEqual(3, finalWorld.History.Count);
        Assert.IsFalse(store.LoadPlayer(wid, "player_a").CarryingRope);
    }

    // -------------------------------------------------------------------------
    // 2. Stale revision CAS di dalam transaksi tunggal
    // -------------------------------------------------------------------------
    [Test]
    public void P2A4C1_02_StaleRevision_TransactionalCAS_RejectsAndReconcilesCleanly()
    {
        var storeA = CreateStore();
        var storeB = CreateStore();
        var svcA = new DiscoveryService(storeA, () => clockUtc);
        var svcB = new DiscoveryService(storeB, () => clockUtc);
        const string wid = "w_stale_tx";

        svcA.RecordPersonalProof(wid, "player_a", ProofDirection.North, "Kendi");
        svcB.RecordPersonalProof(wid, "player_b", ProofDirection.North, "Ranting");
        Assert.IsTrue(svcA.SubmitNorthReport(wid, "player_a", "Kendi", expectedRevision: 0).Succeeded);

        // Stale ReportNorth dari storeB dengan expectedRevision=0
        BoardSubmissionResult staleReport = svcB.SubmitNorthReport(wid, "player_b", "Ranting", expectedRevision: 0);
        Assert.IsFalse(staleReport.Succeeded);
        Assert.IsFalse(staleReport.MutatedWorld);
        Assert.AreEqual(DiscoveryOutcome.RejectedStaleRevision, staleReport.Outcome);
        Assert.AreEqual(1, staleReport.Revision);
        Assert.IsFalse(storeB.LoadPlayer(wid, "player_b").HasSubmittedRole(DiscoveryActionIds.ReportNorth));

        // Lanjut ke TwoWayVerified lalu uji stale InstallRope (player_a & player_b sama-sama pegang tali)
        svcB.RecordPersonalProof(wid, "player_b", ProofDirection.South, "Ranting");
        Assert.IsTrue(svcB.SubmitSouthVerification(wid, "player_b", "Ranting", expectedRevision: 1).Succeeded);
        Assert.IsTrue(svcA.PickupRope(wid, "player_a", "Kendi").Succeeded);
        Assert.IsTrue(svcB.PickupRope(wid, "player_b", "Ranting").Succeeded);

        Assert.IsTrue(svcA.InstallRope(wid, "player_a", "Kendi", expectedRevision: 2).Succeeded);

        BoardSubmissionResult staleInstall = svcB.InstallRope(wid, "player_b", "Ranting", expectedRevision: 2);
        Assert.IsFalse(staleInstall.Succeeded);
        Assert.IsFalse(staleInstall.MutatedWorld);
        Assert.AreEqual(DiscoveryOutcome.RejectedStaleRevision, staleInstall.Outcome);
        Assert.AreEqual(3, staleInstall.Revision);
        Assert.AreEqual(RouteStage.RopeInstalled, staleInstall.RouteStage);

        // Rekonsiliasi harus langsung membersihkan CarryingRope pada player_b saat stale install ditolak
        Assert.IsFalse(staleInstall.PlayerSnapshot.CarryingRope);
        Assert.IsFalse(storeB.LoadPlayer(wid, "player_b").CarryingRope);
        Assert.AreEqual(3, storeA.LoadWorld(wid).History.Count);
    }

    // -------------------------------------------------------------------------
    // 3. Concurrent contention -> StoreBusy non-fatal tanpa blocking
    // -------------------------------------------------------------------------
    [Test]
    public void P2A4C1_03_ConcurrentContention_SingleLockTransactions_ReturnStoreBusyImmediately()
    {
        var store = CreateStore();
        var svc = new DiscoveryService(store, () => clockUtc);
        const string wid = "w_contend_tx";

        svc.RecordPersonalProof(wid, "player_a", ProofDirection.North, "Kendi");
        string lockPath = store.GetWorldLockFilePath(wid);
        Directory.CreateDirectory(store.LocksDirectory);

        using (var externalOsLock = new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
        {
            var sw = Stopwatch.StartNew();
            BoardSubmissionResult r1 = svc.SubmitNorthReport(wid, "player_a", "Kendi", expectedRevision: 0);
            BoardSubmissionResult r2 = svc.SubmitSouthVerification(wid, "player_a", "Kendi", expectedRevision: 1);
            BoardSubmissionResult r3 = svc.PickupRope(wid, "player_a", "Kendi");
            BoardSubmissionResult r4 = svc.InstallRope(wid, "player_a", "Kendi", expectedRevision: 2);
            sw.Stop();

            Assert.AreEqual(DiscoveryOutcome.RejectedStoreBusy, r1.Outcome);
            Assert.AreEqual(DiscoveryOutcome.RejectedStoreBusy, r2.Outcome);
            Assert.AreEqual(DiscoveryOutcome.RejectedStoreBusy, r3.Outcome);
            Assert.AreEqual(DiscoveryOutcome.RejectedStoreBusy, r4.Outcome);
            Assert.Less(sw.ElapsedMilliseconds, 250L, "Contention pada transaksi single-lock tidak boleh melakukan blocking retry.");
        }

        // Setelah OS lock dilepas, transaksi berhasil normal
        BoardSubmissionResult after = svc.SubmitNorthReport(wid, "player_a", "Kendi", expectedRevision: 0);
        Assert.IsTrue(after.Succeeded);
        Assert.AreEqual(1, after.Revision);
    }

    // -------------------------------------------------------------------------
    // 4. Fault setelah world commit (exception & PlayerSyncPending) + rekonsiliasi idempoten
    // -------------------------------------------------------------------------
    [Test]
    public void P2A4C1_04_FaultAfterWorldCommit_PreservesWorld_ReleasesLock_AndSupportsPlayerSyncPending()
    {
        // A. Fault hook melempar exception tepat setelah world commit sebelum player save
        var store = CreateStore();
        bool faultTriggered = false;
        var faultSvc = new DiscoveryService(
            store,
            () => clockUtc,
            transactionFaultHook: (stage, _) =>
            {
                if (stage == AtomicWriteStage.AfterWorldCommitBeforePlayerSave)
                {
                    faultTriggered = true;
                    throw new IOException("Simulated crash after world commit.");
                }
            });

        const string wid = "w_fault_commit";
        faultSvc.RecordPersonalProof(wid, "player_a", ProofDirection.North, "Kendi");

        Assert.Throws<IOException>(() => faultSvc.SubmitNorthReport(wid, "player_a", "Kendi", expectedRevision: 0));
        Assert.IsTrue(faultTriggered);

        // Lock wajib langsung dilepas setelah exception & world rev 1 tetap tersimpan utuh di disk
        StoreLoadResult<WorldState> afterCrashWorld = store.LoadWorldWithStatus(wid);
        Assert.AreEqual(StoreOperationStatus.Ok, afterCrashWorld.Status);
        Assert.AreEqual(1, afterCrashWorld.Value.Revision);
        Assert.AreEqual(RouteStage.NorthReported, afterCrashWorld.Value.RouteStage);

        // Rekonsiliasi idempoten memulihkan player state tanpa menggandakan revisi world
        var cleanSvc = new DiscoveryService(store, () => clockUtc);
        PlayerState rec = cleanSvc.ReconcilePlayerWithWorld(wid, "player_a", out StoreOperationStatus recStatus);
        Assert.AreEqual(StoreOperationStatus.Ok, recStatus);
        Assert.IsTrue(rec.HasSubmittedRole(DiscoveryActionIds.ReportNorth));
        Assert.AreEqual(1, rec.LastSyncedWorldRevision);
        Assert.AreEqual(1, store.LoadWorld(wid).History.Count);

        // B. PlayerSyncPending ketika player commit gagal secara non-exception di dalam single-lock transaction
        var innerStore = CreateStore();
        var failingTxStore = new PlayerCommitFailTransactionalWrapper(innerStore);
        var txSvc = new DiscoveryService(failingTxStore, () => clockUtc);
        const string widPending = "w_tx_pending";

        txSvc.RecordPersonalProof(widPending, "player_a", ProofDirection.North, "Kendi");
        txSvc.SubmitNorthReport(widPending, "player_a", "Kendi", expectedRevision: 0);
        txSvc.RecordPersonalProof(widPending, "player_b", ProofDirection.South, "Ranting");
        txSvc.SubmitSouthVerification(widPending, "player_b", "Ranting", expectedRevision: 1);
        txSvc.PickupRope(widPending, "player_a", "Kendi");

        failingTxStore.FailPlayerCommit = true;
        BoardSubmissionResult installPending = txSvc.InstallRope(widPending, "player_a", "Kendi", expectedRevision: 2);
        Assert.IsTrue(installPending.Succeeded);
        Assert.IsTrue(installPending.MutatedWorld);
        Assert.IsTrue(installPending.PlayerSyncPending, "PlayerSyncPending wajib true saat player commit gagal pasca world commit.");
        Assert.AreEqual(3, installPending.Revision);
        Assert.AreEqual(RouteStage.RopeInstalled, installPending.RouteStage);

        // Pemulihan idempoten setelah storage pulih
        failingTxStore.FailPlayerCommit = false;
        PlayerState reconciledInstaller = txSvc.ReconcilePlayerWithWorld(widPending, "player_a", out StoreOperationStatus syncStatus);
        Assert.AreEqual(StoreOperationStatus.Ok, syncStatus);
        Assert.IsFalse(reconciledInstaller.CarryingRope);
        Assert.IsTrue(reconciledInstaller.HasSubmittedRole(DiscoveryActionIds.InstallRope));
        Assert.AreEqual(3, reconciledInstaller.LastSyncedWorldRevision);
    }

    // -------------------------------------------------------------------------
    // 5. Lock release setelah exception di dalam body transaksi
    // -------------------------------------------------------------------------
    [Test]
    public void P2A4C1_05_LockReleaseAfterException_AllowsImmediateSubsequentAccessAndOsLock()
    {
        var store = CreateStore();
        const string wid = "w_ex_lock";

        Assert.Throws<InvalidOperationException>(() =>
        {
            store.ExecuteWorldTransaction<int>(wid, tx =>
            {
                tx.LoadWorldUnlocked(wid);
                throw new InvalidOperationException("Simulated unhandled error inside transaction.");
            });
        });

        // In-process access langsung kembali Ok
        StoreLoadResult<WorldState> loadRes = store.LoadWorldWithStatus(wid);
        Assert.AreEqual(StoreOperationStatus.Ok, loadRes.Status);

        // OS-level lock file juga langsung dapat dibuka eksklusif oleh proses lain
        string lockPath = store.GetWorldLockFilePath(wid);
        using (var probeLock = new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.IsTrue(probeLock.CanWrite);
        }
    }

    // -------------------------------------------------------------------------
    // 6. Orphan cleanup: first-load per world, recovery, dan reset (bukan hot-path)
    // -------------------------------------------------------------------------
    [Test]
    public void P2A4C1_06_OrphanCleanup_FirstLoad_Recovery_And_Reset_ZeroHotPathScans()
    {
        // Seed world dengan rev 2 (ada primary rev2 & backup rev1)
        var seedStore = CreateStore();
        var seedSvc = new DiscoveryService(seedStore, () => clockUtc);
        const string wid = "w_orphan_c1";

        seedSvc.RecordPersonalProof(wid, "player_a", ProofDirection.North, "Kendi");
        Assert.IsTrue(seedSvc.SubmitNorthReport(wid, "player_a", "Kendi", 0).Succeeded);
        seedSvc.RecordPersonalProof(wid, "player_b", ProofDirection.South, "Ranting");
        Assert.IsTrue(seedSvc.SubmitSouthVerification(wid, "player_b", "Ranting", 1).Succeeded);

        string worldPath = seedStore.GetWorldFilePath(wid);
        string playerAPath = seedStore.GetPlayerFilePath(wid, "player_a");
        string orphanWorldBoot = worldPath + ".tmp.boot1111";
        string orphanPlayerBoot = playerAPath + ".tmp.boot2222";
        File.WriteAllText(orphanWorldBoot, "orphan-world-boot", Utf8NoBom);
        File.WriteAllText(orphanPlayerBoot, "orphan-player-boot", Utf8NoBom);

        // 1) Instance store baru -> first-load membersihkan orphan world & player di bawah lock
        var runtimeStore = CreateStore();
        runtimeStore.ResetDiagnosticCountersForTest();
        StoreLoadResult<WorldState> firstLoad = runtimeStore.LoadWorldWithStatus(wid);
        Assert.AreEqual(StoreOperationStatus.Ok, firstLoad.Status);
        Assert.IsFalse(File.Exists(orphanWorldBoot), "First-load wajib membersihkan orphan world .tmp.*");
        Assert.IsFalse(File.Exists(orphanPlayerBoot), "First-load wajib membersihkan orphan player .tmp.*");
        Assert.Greater(runtimeStore.OrphanCleanupScanCount, 0);

        // 2) Hot-path berikutnya TIDAK boleh melakukan directory scan
        string hotPathOrphan = worldPath + ".tmp.hotpath3333";
        File.WriteAllText(hotPathOrphan, "orphan-hotpath", Utf8NoBom);
        runtimeStore.ResetDiagnosticCountersForTest();
        var runtimeSvc = new DiscoveryService(runtimeStore, () => clockUtc);
        Assert.IsTrue(runtimeSvc.PickupRope(wid, "player_a", "Kendi").Succeeded);
        Assert.AreEqual(0, runtimeStore.OrphanCleanupScanCount, "Hot-path PickupRope tidak boleh melakukan directory scan orphan.");
        Assert.IsTrue(File.Exists(hotPathOrphan), "Hot-path tidak boleh memindai/menghapus orphan sebelum recovery/reset/restart.");

        // 3) Jalur recovery (korupsikan primary -> pulih dari .bak) wajib membersihkan orphan di bawah lock
        File.WriteAllText(worldPath, "{corrupt_json", Utf8NoBom);
        runtimeStore.ResetDiagnosticCountersForTest();
        StoreLoadResult<WorldState> recovered = runtimeStore.LoadWorldWithStatus(wid);
        Assert.AreEqual(StoreOperationStatus.RecoveredFromBackup, recovered.Status);
        Assert.IsFalse(File.Exists(hotPathOrphan), "Jalur recovery wajib membersihkan orphan .tmp.*");
        Assert.Greater(runtimeStore.OrphanCleanupScanCount, 0);

        // 4) Jalur reset wajib membersihkan orphan di bawah lock dan me-reset status first-load
        string resetOrphan = worldPath + ".tmp.reset4444";
        File.WriteAllText(resetOrphan, "orphan-reset", Utf8NoBom);
        Assert.AreEqual(StoreOperationStatus.Ok, runtimeStore.ResetWorldWithStatus(wid));
        Assert.IsFalse(File.Exists(resetOrphan), "Jalur reset wajib membersihkan orphan .tmp.*");
    }

    // -------------------------------------------------------------------------
    // 7. Duplicate submission untuk report, verification, pickup, dan installation
    // -------------------------------------------------------------------------
    [Test]
    public void P2A4C1_07_DuplicateSubmission_AllFourActions_RejectedIdempotently()
    {
        var store = CreateStore();
        var svc = new DiscoveryService(store, () => clockUtc);
        const string wid = "w_dup_tx";

        svc.RecordPersonalProof(wid, "player_a", ProofDirection.North, "Kendi");
        svc.RecordPersonalProof(wid, "player_b", ProofDirection.South, "Ranting");

        Assert.IsTrue(svc.SubmitNorthReport(wid, "player_a", "Kendi", 0).Succeeded);
        BoardSubmissionResult dupReport = svc.SubmitNorthReport(wid, "player_a", "Kendi");
        Assert.IsFalse(dupReport.Succeeded);
        Assert.AreEqual(DiscoveryOutcome.RejectedDuplicateSubmission, dupReport.Outcome);
        Assert.AreEqual(1, store.LoadWorld(wid).Revision);

        Assert.IsTrue(svc.SubmitSouthVerification(wid, "player_b", "Ranting", 1).Succeeded);
        BoardSubmissionResult dupVerify = svc.SubmitSouthVerification(wid, "player_b", "Ranting");
        Assert.IsFalse(dupVerify.Succeeded);
        Assert.AreEqual(DiscoveryOutcome.RejectedDuplicateSubmission, dupVerify.Outcome);
        Assert.AreEqual(2, store.LoadWorld(wid).Revision);

        Assert.IsTrue(svc.PickupRope(wid, "player_a", "Kendi").Succeeded);
        BoardSubmissionResult dupPickup = svc.PickupRope(wid, "player_a", "Kendi");
        Assert.IsFalse(dupPickup.Succeeded);
        Assert.AreEqual(DiscoveryOutcome.AlreadyRecorded, dupPickup.Outcome);
        Assert.AreEqual(2, store.LoadWorld(wid).Revision);

        Assert.IsTrue(svc.InstallRope(wid, "player_a", "Kendi", 2).Succeeded);
        BoardSubmissionResult dupInstall = svc.InstallRope(wid, "player_a", "Kendi");
        Assert.IsFalse(dupInstall.Succeeded);
        Assert.AreEqual(DiscoveryOutcome.RejectedDuplicateSubmission, dupInstall.Outcome);

        BoardSubmissionResult pickupAfterInstall = svc.PickupRope(wid, "player_b", "Ranting");
        Assert.IsFalse(pickupAfterInstall.Succeeded);
        Assert.AreEqual(DiscoveryOutcome.RejectedDuplicateSubmission, pickupAfterInstall.Outcome);

        WorldState finalWorld = store.LoadWorld(wid);
        Assert.AreEqual(3, finalWorld.Revision);
        Assert.AreEqual(3, finalWorld.History.Count);
    }

    // -------------------------------------------------------------------------
    // 8. Kompatibilitas implementasi lama (InMemory & IPersistentWorldStateStore non-transaksional)
    // -------------------------------------------------------------------------
    [Test]
    public void P2A4C1_08_LegacyStoreCompatibility_NonTransactionalFallbackWorksIdentically()
    {
        // A. InMemoryWorldSessionStore (IWorldStateStore murni)
        var memStore = new InMemoryWorldSessionStore();
        var memSvc = new DiscoveryService(memStore, () => clockUtc);
        memSvc.RecordPersonalProof("w_mem", "p1", ProofDirection.North, "Kendi");
        Assert.IsTrue(memSvc.SubmitNorthReport("w_mem", "p1", "Kendi", 0).Succeeded);
        memSvc.RecordPersonalProof("w_mem", "p2", ProofDirection.South, "Ranting");
        Assert.IsTrue(memSvc.SubmitSouthVerification("w_mem", "p2", "Ranting", 1).Succeeded);
        Assert.IsTrue(memSvc.PickupRope("w_mem", "p1", "Kendi").Succeeded);
        Assert.IsTrue(memSvc.InstallRope("w_mem", "p1", "Kendi", 2).Succeeded);
        Assert.AreEqual(RouteStage.RopeInstalled, memStore.LoadWorld("w_mem").RouteStage);

        // B. Wrapper IPersistentWorldStateStore tanpa ITransactionalWorldStateStore
        var legacyWrapper = new LegacyPersistentWrapper(CreateStore());
        var legacySvc = new DiscoveryService(legacyWrapper, () => clockUtc);
        legacySvc.RecordPersonalProof("w_leg", "p1", ProofDirection.North, "Kendi");
        Assert.IsTrue(legacySvc.SubmitNorthReport("w_leg", "p1", "Kendi", 0).Succeeded);
        legacySvc.RecordPersonalProof("w_leg", "p2", ProofDirection.South, "Ranting");
        Assert.IsTrue(legacySvc.SubmitSouthVerification("w_leg", "p2", "Ranting", 1).Succeeded);
        Assert.IsTrue(legacySvc.PickupRope("w_leg", "p1", "Kendi").Succeeded);
        Assert.IsTrue(legacySvc.InstallRope("w_leg", "p1", "Kendi", 2).Succeeded);
        Assert.AreEqual(RouteStage.RopeInstalled, legacyWrapper.LoadWorld("w_leg").RouteStage);
        Assert.AreEqual(3, legacyWrapper.LoadWorld("w_leg").Revision);
    }
}
