using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;
using Raveldis.P2A.Discovery;

/// <summary>
/// Suite pengujian P2A.4-A — Persistent World Foundation (LocalJsonWorldStore,
/// WorldStateJsonSerializer, transaksi world-first, rekonsiliasi idempoten,
/// proteksi concurrency/CAS/future-schema, backup/karantina korupsi, dan kontrak data RopeInstalled).
/// </summary>
public class HuluLarenP2APersistenceTests
{
    private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

    private string tempRootDir;
    private DateTime clockUtc;

    [SetUp]
    public void SetUp()
    {
        tempRootDir = Path.Combine(Path.GetTempPath(), "raveldis_p2a4_tests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRootDir);
        clockUtc = new DateTime(2026, 12, 30, 14, 0, 0, DateTimeKind.Utc);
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
            // Best-effort cleanup direktori sementara pengujian.
        }
    }

    private LocalJsonWorldStore CreateStore(
        WorldStoreEnvironment env = WorldStoreEnvironment.AutomatedTest,
        Action<AtomicWriteStage, string> faultHook = null)
    {
        return new LocalJsonWorldStore(tempRootDir, env, () => clockUtc, faultHook);
    }

    private void AdvanceClock(int seconds)
    {
        clockUtc = clockUtc.AddSeconds(seconds);
    }

    // -------------------------------------------------------------------------
    // 1. First-save crash (crash setelah flush .tmp sebelum File.Move)
    // -------------------------------------------------------------------------
    [Test]
    public void P2A4_01_FirstSaveCrash_LeavesNoCorruptPrimary_AndCleansOrphanTemp()
    {
        string observedTmpPath = null;
        var crashingStore = CreateStore(faultHook: (stage, tmpPath) =>
        {
            if (stage == AtomicWriteStage.AfterTempFlushBeforeReplace)
            {
                observedTmpPath = tmpPath;
                // Simulasi crash mendadak setelah temp flush sebelum atomic move
                throw new IOException("Simulated power loss before atomic move.");
            }
        });

        var service = new DiscoveryService(crashingStore, () => clockUtc);
        service.RecordPersonalProof("w_crash", "player_a", ProofDirection.North, "Kendi");
        // Buat store khusus untuk world crash setelah player proof tersimpan dengan store normal
        var cleanStore = CreateStore();
        var prepService = new DiscoveryService(cleanStore, () => clockUtc);
        prepService.RecordPersonalProof("w_crash", "player_a", ProofDirection.North, "Kendi");

        BoardSubmissionResult res = service.SubmitNorthReport("w_crash", "player_a", "Kendi", expectedRevision: 0);
        Assert.IsFalse(res.Succeeded);
        Assert.AreEqual(DiscoveryOutcome.RejectedStoreFailure, res.Outcome);
        Assert.IsFalse(string.IsNullOrEmpty(observedTmpPath));

        string worldPath = cleanStore.GetWorldFilePath("w_crash");
        Assert.IsFalse(File.Exists(worldPath), "Primary world file must not exist after first-save crash.");

        // Simulasikan orphan temp yang tertinggal di disk (seperti crash OS sebelum finally cleanup)
        Directory.CreateDirectory(cleanStore.WorldsDirectory);
        string orphanTmp = worldPath + ".tmp.deadbeef01";
        File.WriteAllText(orphanTmp, "{\"truncated", Utf8NoBom);
        Assert.IsTrue(File.Exists(orphanTmp));

        StoreLoadResult<WorldState> reload = cleanStore.LoadWorldWithStatus("w_crash");
        Assert.AreEqual(StoreOperationStatus.Ok, reload.Status);
        Assert.AreEqual(0, reload.Value.Revision);
        Assert.AreEqual(RouteStage.Unreported, reload.Value.RouteStage);
        Assert.IsFalse(File.Exists(orphanTmp), "Orphan temp file must be cleaned on next load.");
    }

    // -------------------------------------------------------------------------
    // 2. Round-trip JSON + normalisasi nullable contribution
    // -------------------------------------------------------------------------
    [Test]
    public void P2A4_02_RoundTripJson_WorldAndPlayer_WithNullableNormalization()
    {
        var store = CreateStore();
        var service = new DiscoveryService(store, () => clockUtc);

        service.RecordPersonalProof("w_rt", "player_a", ProofDirection.North, "Kendi");
        AdvanceClock(5);
        BoardSubmissionResult north = service.SubmitNorthReport("w_rt", "player_a", "Kendi", expectedRevision: 0);
        Assert.IsTrue(north.Succeeded);
        Assert.AreEqual(1, north.Revision);

        // Buka store baru ke direktori yang sama (simulasi restart penuh aplikasi)
        var freshStore = CreateStore();
        StoreLoadResult<WorldState> loadedWorld = freshStore.LoadWorldWithStatus("w_rt");
        Assert.AreEqual(StoreOperationStatus.Ok, loadedWorld.Status);
        Assert.AreEqual("w_rt", loadedWorld.Value.WorldId);
        Assert.AreEqual(1, loadedWorld.Value.SchemaVersion);
        Assert.AreEqual(1, loadedWorld.Value.Revision);
        Assert.AreEqual(RouteStage.NorthReported, loadedWorld.Value.RouteStage);
        Assert.IsNotNull(loadedWorld.Value.FirstFinder);
        Assert.AreEqual("player_a", loadedWorld.Value.FirstFinder.PrimaryPlayerId);
        Assert.AreEqual("Kendi", loadedWorld.Value.FirstFinder.PrimaryDisplayName);
        Assert.IsNull(loadedWorld.Value.VerifiedReturn, "Nullable VerifiedReturn must normalize to null after JsonUtility round-trip.");
        Assert.IsNull(loadedWorld.Value.RopeInstalled, "Nullable RopeInstalled must normalize to null after JsonUtility round-trip.");
        Assert.AreEqual(1, loadedWorld.Value.History.Count);

        StoreLoadResult<PlayerState> loadedPlayer = freshStore.LoadPlayerWithStatus("w_rt", "player_a");
        Assert.AreEqual(StoreOperationStatus.Ok, loadedPlayer.Status);
        Assert.IsTrue(loadedPlayer.Value.HasNorthProof);
        Assert.IsFalse(loadedPlayer.Value.HasSouthProof);
        Assert.IsFalse(loadedPlayer.Value.CarryingRope);
        Assert.AreEqual(1, loadedPlayer.Value.LastSyncedWorldRevision);
        Assert.IsTrue(loadedPlayer.Value.HasSubmittedRole(DiscoveryActionIds.ReportNorth));
    }

    // -------------------------------------------------------------------------
    // 3. Backup recovery (primary korup -> karantina + restore dari .bak)
    // -------------------------------------------------------------------------
    [Test]
    public void P2A4_03_BackupRecovery_CorruptPrimary_QuarantinedAndRestoredFromBak()
    {
        var store = CreateStore();
        var service = new DiscoveryService(store, () => clockUtc);

        // Revision 1 (first save -> primary ada)
        service.RecordPersonalProof("w_bak", "player_a", ProofDirection.North, "Kendi");
        Assert.IsTrue(service.SubmitNorthReport("w_bak", "player_a", "Kendi", 0).Succeeded);

        // Revision 2 (replace -> primary=rev2, backup=rev1)
        AdvanceClock(5);
        service.RecordPersonalProof("w_bak", "player_b", ProofDirection.South, "Ranting");
        Assert.IsTrue(service.SubmitSouthVerification("w_bak", "player_b", "Ranting", 1).Succeeded);

        string primaryPath = store.GetWorldFilePath("w_bak");
        string backupPath = store.GetWorldBackupPath("w_bak");
        Assert.IsTrue(File.Exists(primaryPath));
        Assert.IsTrue(File.Exists(backupPath));

        // Rusak file primary secara sengaja (simulasi bit-rot / truncated write)
        File.WriteAllText(primaryPath, "{\"SchemaVersion\":1,\"WorldId\":\"w_bak\",\"Revision\":", Utf8NoBom);

        StoreLoadResult<WorldState> recovered = store.LoadWorldWithStatus("w_bak");
        Assert.AreEqual(StoreOperationStatus.RecoveredFromBackup, recovered.Status);
        Assert.AreEqual(1, recovered.Value.Revision);
        Assert.AreEqual(RouteStage.NorthReported, recovered.Value.RouteStage);
        Assert.AreEqual("Kendi", recovered.Value.FirstFinder.PrimaryDisplayName);

        // File korup wajib dikarantina (tidak dihapus diam-diam)
        string[] quarantined = Directory.GetFiles(store.WorldsDirectory, "world_w_bak.json.corrupt.*");
        Assert.AreEqual(1, quarantined.Length, "Corrupt primary must be quarantined.");

        // Primary harus sudah dipulihkan sehingga load berikutnya berstatus Ok
        StoreLoadResult<WorldState> nextLoad = store.LoadWorldWithStatus("w_bak");
        Assert.AreEqual(StoreOperationStatus.Ok, nextLoad.Status);
        Assert.AreEqual(1, nextLoad.Value.Revision);
    }

    // -------------------------------------------------------------------------
    // 4. Orphan temporary files
    // -------------------------------------------------------------------------
    [Test]
    public void P2A4_04_OrphanTemporaryFiles_IgnoredAndCleanedOnLoad()
    {
        var store = CreateStore();
        var service = new DiscoveryService(store, () => clockUtc);

        service.RecordPersonalProof("w_orphan", "player_a", ProofDirection.North, "Kendi");
        Assert.IsTrue(service.SubmitNorthReport("w_orphan", "player_a", "Kendi", 0).Succeeded);

        string worldPath = store.GetWorldFilePath("w_orphan");
        string orphan1 = worldPath + ".tmp.11111111";
        string orphan2 = worldPath + ".tmp.22222222";
        File.WriteAllText(orphan1, "garbage-1", Utf8NoBom);
        File.WriteAllText(orphan2, "garbage-2", Utf8NoBom);

        StoreLoadResult<WorldState> loaded = store.LoadWorldWithStatus("w_orphan");
        Assert.AreEqual(StoreOperationStatus.Ok, loaded.Status);
        Assert.AreEqual(1, loaded.Value.Revision);
        Assert.IsFalse(File.Exists(orphan1));
        Assert.IsFalse(File.Exists(orphan2));
    }

    // -------------------------------------------------------------------------
    // 5. Concurrent lock -> StoreBusy non-fatal untuk world & player
    // -------------------------------------------------------------------------
    [Test]
    public void P2A4_05_ConcurrentLock_ReturnsStoreBusy_NonFatalForWorldAndPlayer()
    {
        var store = CreateStore();
        var service = new DiscoveryService(store, () => clockUtc);

        service.RecordPersonalProof("w_lock", "player_a", ProofDirection.North, "Kendi");

        using (store.AcquireWorldLockForTest("w_lock"))
        {
            // World save harus langsung mengembalikan StoreBusy tanpa blocking
            WorldState candidate = WorldState.CreateDefault("w_lock");
            candidate.Revision = 1;
            StoreSaveResult<WorldState> worldSave = store.TrySaveWorldWithStatus(candidate, 0);
            Assert.IsFalse(worldSave.Succeeded);
            Assert.AreEqual(StoreOperationStatus.StoreBusy, worldSave.Status);

            // Player save pada world yang sama juga harus terlindungi (StoreBusy non-fatal)
            PlayerState p = PlayerState.CreateDefault("w_lock", "player_b", "Ranting");
            p.HasSouthProof = true;
            StoreSaveResult<PlayerState> playerSave = store.TrySavePlayerWithStatus(p);
            Assert.IsFalse(playerSave.Succeeded);
            Assert.AreEqual(StoreOperationStatus.StoreBusy, playerSave.Status);

            // DiscoveryService harus memetakan StoreBusy ke RejectedStoreBusy secara non-fatal
            BoardSubmissionResult submitRes = service.SubmitNorthReport("w_lock", "player_a", "Kendi", 0);
            Assert.IsFalse(submitRes.Succeeded);
            Assert.AreEqual(DiscoveryOutcome.RejectedStoreBusy, submitRes.Outcome);

            PersonalProofResult proofRes = service.RecordPersonalProof("w_lock", "player_b", ProofDirection.South, "Ranting");
            Assert.IsFalse(proofRes.NewlyRecorded);
            Assert.AreEqual(DiscoveryOutcome.RejectedStoreBusy, proofRes.Outcome);
        }

        // Setelah lock dilepas, operasi kembali berjalan normal
        BoardSubmissionResult afterRelease = service.SubmitNorthReport("w_lock", "player_a", "Kendi", 0);
        Assert.IsTrue(afterRelease.Succeeded);
        Assert.AreEqual(1, afterRelease.Revision);
    }

    // -------------------------------------------------------------------------
    // 6. Stale CAS berbasis revision disk terbaru
    // -------------------------------------------------------------------------
    [Test]
    public void P2A4_06_StaleCAS_DiskRevisionMismatch_RejectsWithoutMutatingPlayer()
    {
        var storeA = CreateStore();
        var storeB = CreateStore();
        var serviceA = new DiscoveryService(storeA, () => clockUtc);
        var serviceB = new DiscoveryService(storeB, () => clockUtc);

        serviceA.RecordPersonalProof("w_cas", "player_a", ProofDirection.North, "Kendi");
        serviceB.RecordPersonalProof("w_cas", "player_b", ProofDirection.North, "Ranting");

        // Writer A commit rev 0 -> 1 ke disk
        BoardSubmissionResult resA = serviceA.SubmitNorthReport("w_cas", "player_a", "Kendi", expectedRevision: 0);
        Assert.IsTrue(resA.Succeeded);
        Assert.AreEqual(1, resA.Revision);

        // Writer B mencoba commit dengan expectedRevision = 0 (stale terhadap disk rev 1)
        BoardSubmissionResult resB = serviceB.SubmitNorthReport("w_cas", "player_b", "Ranting", expectedRevision: 0);
        Assert.IsFalse(resB.Succeeded);
        Assert.IsFalse(resB.MutatedWorld);
        Assert.AreEqual(DiscoveryOutcome.RejectedStaleRevision, resB.Outcome);
        Assert.AreEqual(1, resB.Revision);

        // Player B tidak boleh memiliki SubmittedRole report_north
        PlayerState playerBAfter = storeB.LoadPlayer("w_cas", "player_b");
        Assert.IsFalse(playerBAfter.HasSubmittedRole(DiscoveryActionIds.ReportNorth));
        Assert.AreEqual(1, storeB.LoadWorld("w_cas").Revision);
    }

    // -------------------------------------------------------------------------
    // 7. Interrupted transaction (world-first commit sukses, crash sebelum PlayerState save)
    // -------------------------------------------------------------------------
    [Test]
    public void P2A4_07_InterruptedTransaction_WorldFirstCommit_IdempotentReconciliation()
    {
        var store = CreateStore();
        var prepService = new DiscoveryService(store, () => clockUtc);
        prepService.RecordPersonalProof("w_tx", "player_a", ProofDirection.North, "Kendi");

        var interruptedService = new DiscoveryService(
            store,
            () => clockUtc,
            transactionFaultHook: (stage, _) =>
            {
                if (stage == AtomicWriteStage.AfterWorldCommitBeforePlayerSave)
                    throw new InvalidOperationException("Simulated crash after world commit before player save.");
            });

        Assert.Throws<InvalidOperationException>(() =>
            interruptedService.SubmitNorthReport("w_tx", "player_a", "Kendi", expectedRevision: 0));

        // World sudah committed ke disk di rev 1, sedangkan PlayerState di disk masih tertinggal (LastSynced=0, SubmittedRoles kosong)
        WorldState diskWorld = store.LoadWorld("w_tx");
        PlayerState stalePlayer = store.LoadPlayer("w_tx", "player_a");
        Assert.AreEqual(1, diskWorld.Revision);
        Assert.AreEqual(RouteStage.NorthReported, diskWorld.RouteStage);
        Assert.AreEqual(0, stalePlayer.LastSyncedWorldRevision);
        Assert.IsFalse(stalePlayer.HasSubmittedRole(DiscoveryActionIds.ReportNorth));

        // Rekonsiliasi idempoten memulihkan PlayerState tanpa memodifikasi WorldState
        var recoveryService = new DiscoveryService(store, () => clockUtc);
        PlayerState reconciled1 = recoveryService.ReconcilePlayerWithWorld("w_tx", "player_a");
        PlayerState reconciled2 = recoveryService.ReconcilePlayerWithWorld("w_tx", "player_a");

        Assert.AreEqual(1, reconciled1.LastSyncedWorldRevision);
        Assert.IsTrue(reconciled1.HasSubmittedRole(DiscoveryActionIds.ReportNorth));
        Assert.AreEqual(1, reconciled1.SubmittedRoles.Count);
        Assert.AreEqual(1, reconciled2.SubmittedRoles.Count, "Reconciliation must be strictly idempotent.");

        // Pengajuan ulang report_north setelah rekonsiliasi ditolak bersih tanpa menggandakan kredit
        BoardSubmissionResult retry = recoveryService.SubmitNorthReport("w_tx", "player_a", "Kendi");
        Assert.IsFalse(retry.Succeeded);
        Assert.AreEqual(DiscoveryOutcome.RejectedDuplicateSubmission, retry.Outcome);
        Assert.AreEqual(1, store.LoadWorld("w_tx").Revision);
        Assert.AreEqual(1, store.LoadWorld("w_tx").History.Count);
    }

    // -------------------------------------------------------------------------
    // 8. Malformed JSON & structurally invalid schema
    // -------------------------------------------------------------------------
    [Test]
    public void P2A4_08_MalformedAndTruncatedJson_QuarantinedAndRecoveredCleanly()
    {
        var store = CreateStore();
        Directory.CreateDirectory(store.WorldsDirectory);
        string worldPath = store.GetWorldFilePath("w_mal");

        // Kasus A: JSON rusak total tanpa backup -> karantina + RecoveredFresh
        File.WriteAllText(worldPath, "{ not valid json !!!", Utf8NoBom);
        StoreLoadResult<WorldState> resA = store.LoadWorldWithStatus("w_mal");
        Assert.AreEqual(StoreOperationStatus.RecoveredFresh, resA.Status);
        Assert.AreEqual(0, resA.Value.Revision);
        Assert.AreEqual(RouteStage.Unreported, resA.Value.RouteStage);

        // Kasus B: JSON valid sintaks tetapi skema inkonsisten (TwoWayVerified tanpa FirstFinder) -> karantina + RecoveredFresh
        File.WriteAllText(
            worldPath,
            "{\"WorldId\":\"w_mal\",\"SchemaVersion\":1,\"Revision\":2,\"RouteStage\":2,\"History\":[]}",
            Utf8NoBom);
        StoreLoadResult<WorldState> resB = store.LoadWorldWithStatus("w_mal");
        Assert.AreEqual(StoreOperationStatus.RecoveredFresh, resB.Status);
        Assert.AreEqual(0, resB.Value.Revision);

        string[] quarantined = Directory.GetFiles(store.WorldsDirectory, "world_w_mal.json.corrupt.*");
        Assert.AreEqual(2, quarantined.Length);
    }

    // -------------------------------------------------------------------------
    // 9. Future schema -> proteksi read-only (tidak menimpa, tidak karantina, tidak reset)
    // -------------------------------------------------------------------------
    [Test]
    public void P2A4_09_FutureSchema_ReadOnlyProtection_RefusesOverwriteAndQuarantine()
    {
        var store = CreateStore();
        Directory.CreateDirectory(store.WorldsDirectory);
        string worldPath = store.GetWorldFilePath("w_future");
        string futureJson = "{\"WorldId\":\"w_future\",\"SchemaVersion\":99,\"Revision\":12,\"RouteStage\":3}";
        File.WriteAllText(worldPath, futureJson, Utf8NoBom);

        StoreLoadResult<WorldState> loaded = store.LoadWorldWithStatus("w_future");
        Assert.AreEqual(StoreOperationStatus.ReadOnlyFutureSchema, loaded.Status);
        Assert.IsTrue(loaded.IsReadOnly);

        // File future schema TIDAK boleh dikarantina maupun diubah isinya
        string[] quarantined = Directory.GetFiles(store.WorldsDirectory, "world_w_future.json.corrupt.*");
        Assert.AreEqual(0, quarantined.Length, "Future schema file must never be quarantined.");
        Assert.AreEqual(futureJson, File.ReadAllText(worldPath, Utf8NoBom));

        // Upaya save world, save player, dan reset world wajib ditolak dengan ReadOnlyFutureSchema
        WorldState candidate = WorldState.CreateDefault("w_future");
        candidate.Revision = 1;
        StoreSaveResult<WorldState> saveWorld = store.TrySaveWorldWithStatus(candidate, 0);
        Assert.IsFalse(saveWorld.Succeeded);
        Assert.AreEqual(StoreOperationStatus.ReadOnlyFutureSchema, saveWorld.Status);

        PlayerState player = PlayerState.CreateDefault("w_future", "player_a", "Kendi");
        player.HasNorthProof = true;
        StoreSaveResult<PlayerState> savePlayer = store.TrySavePlayerWithStatus(player);
        Assert.IsFalse(savePlayer.Succeeded);
        Assert.AreEqual(StoreOperationStatus.ReadOnlyFutureSchema, savePlayer.Status);

        StoreOperationStatus resetStatus = store.ResetWorldWithStatus("w_future");
        Assert.AreEqual(StoreOperationStatus.ReadOnlyFutureSchema, resetStatus);
        Assert.IsTrue(File.Exists(worldPath), "ResetWorld must not delete future schema world file.");
        Assert.AreEqual(futureJson, File.ReadAllText(worldPath, Utf8NoBom));

        // DiscoveryService mengembalikan RejectedReadOnlyFutureSchema secara non-fatal
        var service = new DiscoveryService(store, () => clockUtc);
        BoardSubmissionResult submit = service.SubmitNorthReport("w_future", "player_a", "Kendi");
        Assert.IsFalse(submit.Succeeded);
        Assert.AreEqual(DiscoveryOutcome.RejectedReadOnlyFutureSchema, submit.Outcome);
    }

    // -------------------------------------------------------------------------
    // 10. Duplicate contribution (service & schema validator)
    // -------------------------------------------------------------------------
    [Test]
    public void P2A4_10_DuplicateContribution_RejectedByServiceAndValidator()
    {
        var store = CreateStore();
        var service = new DiscoveryService(store, () => clockUtc);

        service.RecordPersonalProof("w_dup", "player_a", ProofDirection.North, "Kendi");
        service.RecordPersonalProof("w_dup", "player_b", ProofDirection.North, "Ranting");

        Assert.IsTrue(service.SubmitNorthReport("w_dup", "player_a", "Kendi", 0).Succeeded);
        BoardSubmissionResult dup = service.SubmitNorthReport("w_dup", "player_b", "Ranting", 1);
        Assert.IsFalse(dup.Succeeded);
        Assert.AreEqual(DiscoveryOutcome.RejectedDuplicateSubmission, dup.Outcome);
        Assert.AreEqual(1, store.LoadWorld("w_dup").Revision);
        Assert.AreEqual(1, store.LoadWorld("w_dup").History.Count);

        // Validator juga menolak WorldState dengan duplikat milestone singleton di History
        WorldState malformedHistory = store.LoadWorld("w_dup");
        malformedHistory.History.Add(new ContributionHistoryEntry
        {
            Seq = 2,
            EventType = DiscoveryActionIds.ReportNorth,
            ActorIds = new List<string> { "player_b" },
            ActorNames = new List<string> { "Ranting" },
            AtUtc = "2026-12-30T14:01:00Z"
        });
        SchemaValidationStatus valStatus = WorldStateJsonSerializer.ValidateWorldState(malformedHistory, "w_dup", out _);
        Assert.AreEqual(SchemaValidationStatus.InvalidSchema, valStatus);
    }

    // -------------------------------------------------------------------------
    // 11. World/player/environment isolation + path traversal rejection
    // -------------------------------------------------------------------------
    [Test]
    public void P2A4_11_WorldPlayerAndEnvironmentIsolation_AndPathTraversalRejected()
    {
        var prodStore = CreateStore(WorldStoreEnvironment.Production);
        var qaStore = CreateStore(WorldStoreEnvironment.QA);
        var testStore = CreateStore(WorldStoreEnvironment.AutomatedTest);

        Assert.AreNotEqual(prodStore.EnvironmentRootDirectory, qaStore.EnvironmentRootDirectory);
        Assert.AreNotEqual(qaStore.EnvironmentRootDirectory, testStore.EnvironmentRootDirectory);
        Assert.AreNotEqual(prodStore.EnvironmentRootDirectory, testStore.EnvironmentRootDirectory);

        // Path traversal wajib ditolak
        string[] badIds = { "", "   ", "..", "../escape", "a/b", "a\\b", "a:b", "world.json", "very_long_identifier_exceeding_32_characters_limit" };
        for (int i = 0; i < badIds.Length; i++)
        {
            Assert.IsFalse(LocalJsonWorldStore.IsValidIdentifier(badIds[i]), $"Expected invalid identifier: '{badIds[i]}'");
            Assert.AreEqual(string.Empty, testStore.GetWorldFilePath(badIds[i]));
            Assert.AreEqual(StoreOperationStatus.InvalidIdentifier, testStore.LoadWorldWithStatus(badIds[i]).Status);
        }

        // Isolasi antar world dan antar player
        var svc = new DiscoveryService(testStore, () => clockUtc);
        svc.RecordPersonalProof("world_1", "player_a", ProofDirection.North, "Kendi");
        Assert.IsTrue(svc.SubmitNorthReport("world_1", "player_a", "Kendi", 0).Succeeded);

        Assert.AreEqual(RouteStage.NorthReported, testStore.LoadWorld("world_1").RouteStage);
        Assert.AreEqual(RouteStage.Unreported, testStore.LoadWorld("world_2").RouteStage);
        Assert.AreEqual(RouteStage.Unreported, qaStore.LoadWorld("world_1").RouteStage);
        Assert.IsTrue(testStore.LoadPlayer("world_1", "player_a").HasNorthProof);
        Assert.IsFalse(testStore.LoadPlayer("world_1", "player_b").HasNorthProof);
        Assert.IsFalse(testStore.LoadPlayer("world_2", "player_a").HasNorthProof);
    }

    // -------------------------------------------------------------------------
    // 12. Rollback revision ditolak oleh CAS disk
    // -------------------------------------------------------------------------
    [Test]
    public void P2A4_12_RollbackRevision_RejectedByDiskCAS()
    {
        var store = CreateStore();
        var service = new DiscoveryService(store, () => clockUtc);

        service.RecordPersonalProof("w_rb", "player_a", ProofDirection.North, "Kendi");
        Assert.IsTrue(service.SubmitNorthReport("w_rb", "player_a", "Kendi", 0).Succeeded);
        service.RecordPersonalProof("w_rb", "player_a", ProofDirection.South, "Kendi");
        Assert.IsTrue(service.SubmitSouthVerification("w_rb", "player_a", "Kendi", 1).Succeeded);

        Assert.AreEqual(2, store.LoadWorld("w_rb").Revision);

        // Coba tulis ulang snapshot revisi 1 (rollback dari rev 2 -> rev 1)
        WorldState rollback = store.LoadWorld("w_rb");
        rollback.Revision = 1;
        StoreSaveResult<WorldState> res1 = store.TrySaveWorldWithStatus(rollback, expectedRevision: 2);
        Assert.IsFalse(res1.Succeeded);
        Assert.AreEqual(StoreOperationStatus.StaleRevision, res1.Status);
        Assert.AreEqual(2, store.LoadWorld("w_rb").Revision);

        // Coba tulis ulang revisi sama (rev 2 -> rev 2)
        WorldState sameRev = store.LoadWorld("w_rb");
        StoreSaveResult<WorldState> res2 = store.TrySaveWorldWithStatus(sameRev, expectedRevision: 2);
        Assert.IsFalse(res2.Succeeded);
        Assert.AreEqual(StoreOperationStatus.StaleRevision, res2.Status);
        Assert.AreEqual(2, store.LoadWorld("w_rb").Revision);
    }

    // -------------------------------------------------------------------------
    // 13. Reset isolation (hanya menghapus world target & playernya)
    // -------------------------------------------------------------------------
    [Test]
    public void P2A4_13_ResetIsolation_WipesTargetWorldAndPlayersOnly()
    {
        var store = CreateStore();
        var service = new DiscoveryService(store, () => clockUtc);

        service.RecordPersonalProof("w_alpha", "player_a", ProofDirection.North, "Kendi");
        Assert.IsTrue(service.SubmitNorthReport("w_alpha", "player_a", "Kendi", 0).Succeeded);

        service.RecordPersonalProof("w_beta", "player_a", ProofDirection.North, "Kendi");
        Assert.IsTrue(service.SubmitNorthReport("w_beta", "player_a", "Kendi", 0).Succeeded);

        Assert.AreEqual(StoreOperationStatus.Ok, store.ResetWorldWithStatus("w_alpha"));

        Assert.AreEqual(0, store.LoadWorld("w_alpha").Revision);
        Assert.AreEqual(RouteStage.Unreported, store.LoadWorld("w_alpha").RouteStage);
        Assert.IsFalse(store.LoadPlayer("w_alpha", "player_a").HasNorthProof);
        Assert.IsFalse(File.Exists(store.GetWorldFilePath("w_alpha")));

        // w_beta dan playernya wajib tetap utuh 100%
        Assert.AreEqual(1, store.LoadWorld("w_beta").Revision);
        Assert.AreEqual(RouteStage.NorthReported, store.LoadWorld("w_beta").RouteStage);
        Assert.IsTrue(store.LoadPlayer("w_beta", "player_a").HasNorthProof);
    }

    // -------------------------------------------------------------------------
    // 14. Kontrak data RopeInstalled & CarryingRope kompatibel schema v1
    // -------------------------------------------------------------------------
    [Test]
    public void P2A4_14_RopeInstalledAndCarryingRope_SchemaV1ContractCompatibility()
    {
        var store = CreateStore();
        var service = new DiscoveryService(store, () => clockUtc);

        service.RecordPersonalProof("w_rope", "player_a", ProofDirection.North, "Kendi");
        Assert.IsTrue(service.SubmitNorthReport("w_rope", "player_a", "Kendi", 0).Succeeded);
        service.RecordPersonalProof("w_rope", "player_a", ProofDirection.South, "Kendi");
        Assert.IsTrue(service.SubmitSouthVerification("w_rope", "player_a", "Kendi", 1).Succeeded);

        // Simpan kontrak PlayerState.CarryingRope = true
        PlayerState p = store.LoadPlayer("w_rope", "player_a");
        p.CarryingRope = true;
        Assert.IsTrue(store.TrySavePlayerWithStatus(p).Succeeded);
        Assert.IsTrue(store.LoadPlayer("w_rope", "player_a").CarryingRope);

        // Simpan kontrak WorldState.RopeInstalled pada schemaVersion = 1 (rev 2 -> 3)
        WorldState w = store.LoadWorld("w_rope");
        w.RouteStage = RouteStage.RopeInstalled;
        w.Revision = 3;
        w.RopeInstalled = new ContributionCredit
        {
            Role = DiscoveryActionIds.InstallRope,
            Members = new List<CreditMember> { new CreditMember("player_a", "Kendi") },
            RecordedAtUtc = "2026-12-30T14:05:00Z",
            SubmissionKey = DiscoveryActionIds.InstallRope + ":w_rope"
        };
        w.History.Add(new ContributionHistoryEntry
        {
            Seq = 3,
            EventType = DiscoveryActionIds.InstallRope,
            ActorIds = new List<string> { "player_a" },
            ActorNames = new List<string> { "Kendi" },
            AtUtc = "2026-12-30T14:05:00Z"
        });

        StoreSaveResult<WorldState> saved = store.TrySaveWorldWithStatus(w, expectedRevision: 2);
        Assert.IsTrue(saved.Succeeded);

        WorldState reloaded = store.LoadWorld("w_rope");
        Assert.AreEqual(1, reloaded.SchemaVersion);
        Assert.AreEqual(3, reloaded.Revision);
        Assert.AreEqual(RouteStage.RopeInstalled, reloaded.RouteStage);
        Assert.IsNotNull(reloaded.RopeInstalled);
        Assert.AreEqual("player_a", reloaded.RopeInstalled.PrimaryPlayerId);

        // Rekonsiliasi harus mereset CarryingRope menjadi false dan menambahkan install_rope
        PlayerState reconciled = service.ReconcilePlayerWithWorld("w_rope", "player_a");
        Assert.IsFalse(reconciled.CarryingRope);
        Assert.IsTrue(reconciled.HasSubmittedRole(DiscoveryActionIds.InstallRope));
        Assert.AreEqual(3, reconciled.LastSyncedWorldRevision);
    }

    // -------------------------------------------------------------------------
    // 15. Torn-write safety: primary tidak dihapus ketika write gagal sebelum replace
    // -------------------------------------------------------------------------
    [Test]
    public void P2A4_15_TornWriteFailure_PreservesExistingPrimaryIntact()
    {
        var normalStore = CreateStore();
        var normalSvc = new DiscoveryService(normalStore, () => clockUtc);
        normalSvc.RecordPersonalProof("w_torn", "player_a", ProofDirection.North, "Kendi");
        Assert.IsTrue(normalSvc.SubmitNorthReport("w_torn", "player_a", "Kendi", 0).Succeeded);
        normalSvc.RecordPersonalProof("w_torn", "player_a", ProofDirection.South, "Kendi");

        // Store kedua gagal tepat sebelum File.Replace pada transisi rev 1 -> 2
        var failingStore = CreateStore(faultHook: (stage, _) =>
        {
            if (stage == AtomicWriteStage.AfterTempFlushBeforeReplace)
                throw new IOException("Simulated torn write before atomic replace.");
        });
        var failingSvc = new DiscoveryService(failingStore, () => clockUtc);
        BoardSubmissionResult res = failingSvc.SubmitSouthVerification("w_torn", "player_a", "Kendi", expectedRevision: 1);

        Assert.IsFalse(res.Succeeded);
        Assert.AreEqual(DiscoveryOutcome.RejectedStoreFailure, res.Outcome);

        // Primary rev 1 harus tetap utuh 100% dan terbaca Ok
        StoreLoadResult<WorldState> afterFailure = normalStore.LoadWorldWithStatus("w_torn");
        Assert.AreEqual(StoreOperationStatus.Ok, afterFailure.Status);
        Assert.AreEqual(1, afterFailure.Value.Revision);
        Assert.AreEqual(RouteStage.NorthReported, afterFailure.Value.RouteStage);
        Assert.AreEqual("Kendi", afterFailure.Value.FirstFinder.PrimaryDisplayName);
    }
}
