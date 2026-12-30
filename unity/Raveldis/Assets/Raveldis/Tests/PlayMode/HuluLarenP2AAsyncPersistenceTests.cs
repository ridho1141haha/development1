using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using NUnit.Framework;
using Raveldis.P2A;
using Raveldis.P2A.Discovery;
using UnityEngine;

namespace Raveldis.P1.Tests
{
    /// <summary>
    /// Suite uji P2A.4-C3-A (Async Persistence Foundation):
    /// FIFO, backpressure (kapasitas 16 &amp; maksimal 1 interactive pending), deduplikasi proof,
    /// isolasi DTO/thread, retry StoreBusy (25 ms + 50 ms), larangan retry CAS/commit,
    /// recovery kegagalan proof &amp; world-first, ApplyDiscoverySnapshots zero-read &amp; stale guard,
    /// FlushAndDrain timeout bukan sukses tanpa membatalkan commit kritis, lifecycle/thread leak,
    /// serta background JsonUtility round-trip penuh dengan metrik lengkap.
    /// </summary>
    public class HuluLarenP2AAsyncPersistenceTests
    {
        private string tempBaseDir;
        private readonly List<UnityEngine.Object> createdObjects = new List<UnityEngine.Object>();

        [SetUp]
        public void SetUp()
        {
            tempBaseDir = Path.Combine(
                Path.GetTempPath(),
                "raveldis_p2a4_c3a_tests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempBaseDir);
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = createdObjects.Count - 1; i >= 0; i--)
            {
                if (createdObjects[i] != null)
                    UnityEngine.Object.DestroyImmediate(createdObjects[i]);
            }
            createdObjects.Clear();

            try
            {
                if (!string.IsNullOrEmpty(tempBaseDir) && Directory.Exists(tempBaseDir))
                    Directory.Delete(tempBaseDir, recursive: true);
            }
            catch
            {
                // Best-effort cleanup untuk direktori temp uji.
            }
        }

        private LocalJsonWorldStore CreateStore(Func<DateTime> clock = null)
        {
            return new LocalJsonWorldStore(
                tempBaseDir,
                WorldStoreEnvironment.AutomatedTest,
                clock ?? (() => new DateTime(2026, 12, 30, 12, 0, 0, DateTimeKind.Utc)));
        }

        private HuluLarenP2ACoordinator CreateBareCoordinator()
        {
            var go = new GameObject("P2A_C3A_Coordinator_Test");
            createdObjects.Add(go);
            var coord = go.AddComponent<HuluLarenP2ACoordinator>();
            coord.SpawnDefaultInspectionTargets = false;
            coord.SpawnReportBoards = false;
            return coord;
        }

        [Test]
        public void P2A4C3A_01_FifoOrder_DedicatedSingleWorker_ProcessesSequentially()
        {
            LocalJsonWorldStore store = CreateStore();
            var service = new DiscoveryService(store);
            const string worldId = "c3a_fifo_world";

            using var gateEntered = new ManualResetEventSlim(false);
            using var gateRelease = new ManualResetEventSlim(false);
            int gatedOnce = 0;

            using var dispatcher = new AsyncDiscoveryDispatcher(
                service,
                workerBeforeExecuteHookForTest: _ =>
                {
                    if (Interlocked.Exchange(ref gatedOnce, 1) == 0)
                    {
                        gateEntered.Set();
                        gateRelease.Wait(5000);
                    }
                });

            int mainThreadId = Thread.CurrentThread.ManagedThreadId;

            AsyncDispatchEnqueueResult r1 = dispatcher.EnqueueRecordPersonalProof(worldId, "player_a", ProofDirection.North, "Kendi");
            Assert.IsTrue(r1.Accepted);
            Assert.IsTrue(gateEntered.Wait(3000), "Worker harus masuk ke item pertama.");

            AsyncDispatchEnqueueResult r2 = dispatcher.EnqueueRecordPersonalProof(worldId, "player_b", ProofDirection.South, "Ranting");
            AsyncDispatchEnqueueResult r3 = dispatcher.EnqueueSubmitNorthReport(worldId, "player_a", "Kendi", expectedRevision: 0);
            AsyncDispatchEnqueueResult r4 = dispatcher.EnqueueReconcilePlayerWithWorld(worldId, "player_a");

            Assert.IsTrue(r2.Accepted);
            Assert.IsTrue(r3.Accepted);
            Assert.IsTrue(r4.Accepted);

            gateRelease.Set();
            AsyncDrainResult drain = dispatcher.FlushAndDrain(2500);
            Assert.IsTrue(drain.Succeeded, "FlushAndDrain harus sukses.");

            var results = new List<AsyncDiscoveryCompletion>();
            int drained = dispatcher.DrainCompletedResults(results);
            Assert.AreEqual(4, drained);

            Assert.AreEqual(r1.RequestId, results[0].RequestId);
            Assert.AreEqual(r2.RequestId, results[1].RequestId);
            Assert.AreEqual(r3.RequestId, results[2].RequestId);
            Assert.AreEqual(r4.RequestId, results[3].RequestId);

            int workerTid = results[0].WorkerThreadId;
            Assert.AreNotEqual(mainThreadId, workerTid, "Worker harus berjalan di thread latar belakang terpisah.");
            for (int i = 0; i < results.Count; i++)
                Assert.AreEqual(workerTid, results[i].WorkerThreadId, "Semua item harus diproses oleh satu dedicated worker tunggal.");

            Assert.AreEqual(DiscoveryOutcome.Success, results[2].BoardSubmissionResult.Outcome);
            Assert.AreEqual(1, results[2].BoardSubmissionResult.Revision);
        }

        [Test]
        public void P2A4C3A_02_Backpressure_BoundedQueue16_And_MaxOneInteractivePending()
        {
            LocalJsonWorldStore store = CreateStore();
            var service = new DiscoveryService(store);
            const string worldId = "c3a_backpressure_world";

            using var gateEntered = new ManualResetEventSlim(false);
            using var gateRelease = new ManualResetEventSlim(false);
            int gatedOnce = 0;

            using var dispatcher = new AsyncDiscoveryDispatcher(
                service,
                queueCapacity: AsyncDiscoveryDispatcher.DefaultQueueCapacity,
                workerBeforeExecuteHookForTest: _ =>
                {
                    if (Interlocked.Exchange(ref gatedOnce, 1) == 0)
                    {
                        gateEntered.Set();
                        gateRelease.Wait(5000);
                    }
                });

            Assert.AreEqual(16, dispatcher.QueueCapacity);

            // Item 0: langsung diambil worker dan ditahan di gate -> queue kosong (0/16), 1 interactive sedang in-flight
            AsyncDispatchEnqueueResult interactive1 = dispatcher.EnqueueSubmitNorthReport(worldId, "player_a", "Kendi", expectedRevision: 0);
            Assert.IsTrue(interactive1.Accepted);
            Assert.IsTrue(gateEntered.Wait(3000));

            // Interactive ke-2 harus ditolak non-blocking karena maksimal 1 interactive pending/in-flight
            AsyncDispatchEnqueueResult interactive2 = dispatcher.EnqueuePickupRope(worldId, "player_a", "Kendi");
            Assert.AreEqual(AsyncEnqueueStatus.RejectedInteractiveInFlight, interactive2.Status);
            Assert.Less(interactive2.EnqueueDurationMs, 50.0);

            // Isi seluruh kapasitas bounded FIFO (16 item non-interactive unik)
            for (int i = 0; i < 16; i++)
            {
                AsyncDispatchEnqueueResult enq = dispatcher.EnqueueRecordPersonalProof(worldId, "p_" + i, ProofDirection.North, "P" + i);
                Assert.AreEqual(AsyncEnqueueStatus.Enqueued, enq.Status, "Item ke-" + i + " seharusnya masuk antrean.");
            }

            // Item ke-17 harus ditolak non-blocking (queue penuh)
            AsyncDispatchEnqueueResult overflow = dispatcher.EnqueueRecordPersonalProof(worldId, "p_overflow", ProofDirection.North, "Overflow");
            Assert.AreEqual(AsyncEnqueueStatus.RejectedQueueFull, overflow.Status);
            Assert.Less(overflow.EnqueueDurationMs, 50.0);

            AsyncDiscoveryMetricsSnapshot snap = dispatcher.GetMetricsSnapshot();
            Assert.AreEqual(1, snap.TotalRejectedInteractiveInFlight);
            Assert.AreEqual(1, snap.TotalRejectedQueueFull);
            Assert.AreEqual(16, snap.CurrentQueueDepth);

            gateRelease.Set();
            AsyncDrainResult drain = dispatcher.FlushAndDrain(2500);
            Assert.IsTrue(drain.Succeeded);

            // Setelah drain selesai, interactive baru kembali diterima
            AsyncDispatchEnqueueResult interactive3 = dispatcher.EnqueuePickupRope(worldId, "player_a", "Kendi");
            Assert.AreEqual(AsyncEnqueueStatus.Enqueued, interactive3.Status);
            Assert.IsTrue(dispatcher.FlushAndDrain(2500).Succeeded);
        }

        [Test]
        public void P2A4C3A_03_PersonalProofDeduplication_SameKeyDeduped_DifferentKeyAccepted()
        {
            LocalJsonWorldStore store = CreateStore();
            var service = new DiscoveryService(store);
            const string worldId = "c3a_dedup_world";

            using var gateEntered = new ManualResetEventSlim(false);
            using var gateRelease = new ManualResetEventSlim(false);
            int gatedOnce = 0;

            using var dispatcher = new AsyncDiscoveryDispatcher(
                service,
                workerBeforeExecuteHookForTest: _ =>
                {
                    if (Interlocked.Exchange(ref gatedOnce, 1) == 0)
                    {
                        gateEntered.Set();
                        gateRelease.Wait(5000);
                    }
                });

            AsyncDispatchEnqueueResult first = dispatcher.EnqueueRecordPersonalProof(worldId, "player_a", ProofDirection.North, "Kendi");
            Assert.AreEqual(AsyncEnqueueStatus.Enqueued, first.Status);
            Assert.IsTrue(gateEntered.Wait(3000));

            // Duplikat identik (epoch, world, player, direction) -> Deduplicated
            AsyncDispatchEnqueueResult dup = dispatcher.EnqueueRecordPersonalProof(worldId, "player_a", ProofDirection.North, "Kendi");
            Assert.AreEqual(AsyncEnqueueStatus.Deduplicated, dup.Status);

            // Arah berbeda -> diterima
            AsyncDispatchEnqueueResult diffDir = dispatcher.EnqueueRecordPersonalProof(worldId, "player_a", ProofDirection.South, "Kendi");
            Assert.AreEqual(AsyncEnqueueStatus.Enqueued, diffDir.Status);

            // Pemain berbeda -> diterima
            AsyncDispatchEnqueueResult diffPlayer = dispatcher.EnqueueRecordPersonalProof(worldId, "player_b", ProofDirection.North, "Ranting");
            Assert.AreEqual(AsyncEnqueueStatus.Enqueued, diffPlayer.Status);

            gateRelease.Set();
            Assert.IsTrue(dispatcher.FlushAndDrain(2500).Succeeded);

            var results = new List<AsyncDiscoveryCompletion>();
            dispatcher.DrainCompletedResults(results);
            Assert.AreEqual(3, results.Count);
            Assert.AreEqual(1, dispatcher.GetMetricsSnapshot().TotalDeduplicated);
        }

        [Test]
        public void P2A4C3A_04_Isolation_DeepCopySnapshots_And_DistinctWorkerThread()
        {
            LocalJsonWorldStore store = CreateStore();
            var service = new DiscoveryService(store);
            const string worldId = "c3a_isolation_world";

            using var dispatcher = new AsyncDiscoveryDispatcher(service);
            Assert.IsTrue(dispatcher.EnqueueRecordPersonalProof(worldId, "player_a", ProofDirection.North, "Kendi").Accepted);
            Assert.IsTrue(dispatcher.EnqueueSubmitNorthReport(worldId, "player_a", "Kendi", expectedRevision: 0).Accepted);
            Assert.IsTrue(dispatcher.FlushAndDrain(2500).Succeeded);

            var results = new List<AsyncDiscoveryCompletion>();
            dispatcher.DrainCompletedResults(results);
            Assert.AreEqual(2, results.Count);

            AsyncDiscoveryCompletion reportComp = results[1];
            Assert.AreNotEqual(Thread.CurrentThread.ManagedThreadId, reportComp.WorkerThreadId);
            Assert.IsTrue(reportComp.BoardSubmissionResult.Succeeded);

            // Mutasi snapshot hasil pada main thread tidak boleh memengaruhi data store persisten
            reportComp.BoardSubmissionResult.WorldSnapshot.Revision = 999;
            reportComp.BoardSubmissionResult.WorldSnapshot.RouteStage = RouteStage.RopeInstalled;
            reportComp.BoardSubmissionResult.PlayerSnapshot.CarryingRope = true;

            WorldState diskWorld = store.LoadWorld(worldId);
            PlayerState diskPlayer = store.LoadPlayer(worldId, "player_a");
            Assert.AreEqual(1, diskWorld.Revision);
            Assert.AreEqual(RouteStage.NorthReported, diskWorld.RouteStage);
            Assert.IsFalse(diskPlayer.CarryingRope);
        }

        [Test]
        public void P2A4C3A_05_StoreBusyRetry_WorkerBackoff25And50Ms_SucceedsAndExhaustsCleanly()
        {
            LocalJsonWorldStore inner = CreateStore();
            const string worldId = "c3a_retry_world";

            // Seed proof terlebih dahulu
            var seedService = new DiscoveryService(inner);
            Assert.AreEqual(DiscoveryOutcome.Success, seedService.RecordPersonalProof(worldId, "player_a", ProofDirection.North, "Kendi").Outcome);

            // Skenario A: 2x StoreBusy -> sukses pada percobaan ke-3 (retry 25 ms + 50 ms)
            var flakyStore = new FaultInjectingTransactionalStore(inner, busyTransactionCount: 2);
            var flakyService = new DiscoveryService(flakyStore);

            using (var dispatcher = new AsyncDiscoveryDispatcher(flakyService))
            {
                Assert.IsTrue(dispatcher.EnqueueSubmitNorthReport(worldId, "player_a", "Kendi", expectedRevision: 0).Accepted);
                Assert.IsTrue(dispatcher.FlushAndDrain(2500).Succeeded);

                Assert.IsTrue(dispatcher.TryDequeueCompletion(out AsyncDiscoveryCompletion comp));
                Assert.AreEqual(DiscoveryOutcome.Success, comp.BoardSubmissionResult.Outcome);
                Assert.AreEqual(2, comp.RetryCount);
                Assert.AreEqual(2, comp.Metrics.RetryCount);
                Assert.GreaterOrEqual(comp.Metrics.WorkerTransactionMs, 55.0, "Backoff 25 ms + 50 ms harus berjalan pada worker.");
                Assert.AreEqual(2, dispatcher.GetMetricsSnapshot().TotalStoreBusyRetries);
            }

            // Skenario B: 5x StoreBusy -> gagal setelah 2 retry (total 3 percobaan)
            var alwaysBusyStore = new FaultInjectingTransactionalStore(inner, busyTransactionCount: 5);
            var alwaysBusyService = new DiscoveryService(alwaysBusyStore);
            using (var dispatcher = new AsyncDiscoveryDispatcher(alwaysBusyService, storeBusyRetryDelaysMs: new[] { 5, 10 }))
            {
                Assert.IsTrue(dispatcher.EnqueuePickupRope(worldId, "player_a", "Kendi").Accepted);
                Assert.IsTrue(dispatcher.FlushAndDrain(2500).Succeeded);

                Assert.IsTrue(dispatcher.TryDequeueCompletion(out AsyncDiscoveryCompletion comp));
                Assert.AreEqual(DiscoveryOutcome.RejectedStoreBusy, comp.BoardSubmissionResult.Outcome);
                Assert.AreEqual(2, comp.RetryCount);
                Assert.AreEqual(3, alwaysBusyStore.TransactionAttemptCount);
            }
        }

        [Test]
        public void P2A4C3A_06_NoRetryOnCasRejection_OrAlreadyCommittedTransaction()
        {
            LocalJsonWorldStore store = CreateStore();
            const string worldId = "c3a_cas_noretry_world";

            // Seed proof
            var seedService = new DiscoveryService(store);
            Assert.AreEqual(DiscoveryOutcome.Success, seedService.RecordPersonalProof(worldId, "player_a", ProofDirection.North, "Kendi").Outcome);

            // A. CAS rejection (expectedRevision stale = 99) -> tidak boleh di-retry (RetryCount == 0)
            using (var dispatcher = new AsyncDiscoveryDispatcher(seedService))
            {
                Assert.IsTrue(dispatcher.EnqueueSubmitNorthReport(worldId, "player_a", "Kendi", expectedRevision: 99).Accepted);
                Assert.IsTrue(dispatcher.FlushAndDrain(2500).Succeeded);

                Assert.IsTrue(dispatcher.TryDequeueCompletion(out AsyncDiscoveryCompletion comp));
                Assert.AreEqual(DiscoveryOutcome.RejectedStaleRevision, comp.BoardSubmissionResult.Outcome);
                Assert.AreEqual(0, comp.RetryCount);
                Assert.AreEqual(0, dispatcher.GetMetricsSnapshot().TotalStoreBusyRetries);
            }

            // B. Player commit gagal non-exception (IoError) setelah World commit -> PlayerSyncPending == true, TIDAK di-retry!
            var pendingStore = new FaultInjectingTransactionalStore(inner: store, failPlayerSaveOnce: true);
            var pendingService = new DiscoveryService(pendingStore);
            using (var dispatcher = new AsyncDiscoveryDispatcher(pendingService))
            {
                Assert.IsTrue(dispatcher.EnqueueSubmitNorthReport(worldId, "player_a", "Kendi", expectedRevision: 0).Accepted);
                Assert.IsTrue(dispatcher.FlushAndDrain(2500).Succeeded);

                Assert.IsTrue(dispatcher.TryDequeueCompletion(out AsyncDiscoveryCompletion comp));
                Assert.IsTrue(comp.BoardSubmissionResult.Succeeded);
                Assert.IsTrue(comp.BoardSubmissionResult.MutatedWorld);
                Assert.IsTrue(comp.BoardSubmissionResult.PlayerSyncPending);
                Assert.AreEqual(1, comp.BoardSubmissionResult.Revision);
                Assert.AreEqual(0, comp.RetryCount);
            }

            // C. Fault hook melempar IOException setelah World commit pada world terpisah ->
            //    worker tetap hidup, tidak retry, OS lock dilepas, world rev 1 utuh, dan rekonsiliasi pulih!
            const string crashWorldId = "c3a_cas_crash_world";
            Assert.AreEqual(DiscoveryOutcome.Success, seedService.RecordPersonalProof(crashWorldId, "player_a", ProofDirection.North, "Kendi").Outcome);
            var faultService = new DiscoveryService(
                store,
                transactionFaultHook: (stage, _) =>
                {
                    if (stage == AtomicWriteStage.AfterWorldCommitBeforePlayerSave)
                        throw new IOException("Simulated crash after world commit.");
                });

            using (var dispatcher = new AsyncDiscoveryDispatcher(faultService))
            {
                Assert.IsTrue(dispatcher.EnqueueSubmitNorthReport(crashWorldId, "player_a", "Kendi", expectedRevision: 0).Accepted);
                Assert.IsTrue(dispatcher.FlushAndDrain(2500).Succeeded);

                Assert.IsTrue(dispatcher.TryDequeueCompletion(out AsyncDiscoveryCompletion crashComp));
                Assert.AreEqual(0, crashComp.RetryCount);
                Assert.IsTrue(crashComp.WorkerExceptionMessage.Contains("IOException"));
                Assert.IsTrue(dispatcher.IsWorkerAlive);
            }

            // Verifikasi OS lock dilepas & rekonsiliasi memulihkan PlayerState secara idempoten pada kedua world
            PlayerState reconciled = seedService.ReconcilePlayerWithWorld(worldId, "player_a", out StoreOperationStatus recStatus);
            Assert.AreEqual(StoreOperationStatus.Ok, recStatus);
            Assert.IsTrue(reconciled.HasSubmittedRole(DiscoveryActionIds.ReportNorth));
            Assert.AreEqual(1, reconciled.LastSyncedWorldRevision);

            PlayerState crashReconciled = seedService.ReconcilePlayerWithWorld(crashWorldId, "player_a", out StoreOperationStatus crashRecStatus);
            Assert.AreEqual(StoreOperationStatus.Ok, crashRecStatus);
            Assert.IsTrue(crashReconciled.HasSubmittedRole(DiscoveryActionIds.ReportNorth));
            Assert.AreEqual(1, store.LoadWorld(crashWorldId).Revision);
        }

        [Test]
        public void P2A4C3A_07_FailedProof_CannotBeUsedForSubmission_And_RecoversAfterStoreReady()
        {
            LocalJsonWorldStore inner = CreateStore();
            const string worldId = "c3a_failed_proof_world";

            var failingProofStore = new FaultInjectingTransactionalStore(inner, busyPlayerSaveCount: 5);
            var service = new DiscoveryService(failingProofStore);

            using var dispatcher = new AsyncDiscoveryDispatcher(service, storeBusyRetryDelaysMs: new[] { 5, 5 });

            // 1. RecordPersonalProof gagal karena StoreBusy -> tidak boleh memberi bukti
            Assert.IsTrue(dispatcher.EnqueueRecordPersonalProof(worldId, "player_a", ProofDirection.North, "Kendi").Accepted);
            Assert.IsTrue(dispatcher.FlushAndDrain(2500).Succeeded);
            Assert.IsTrue(dispatcher.TryDequeueCompletion(out AsyncDiscoveryCompletion failedProofComp));
            Assert.AreEqual(DiscoveryOutcome.RejectedStoreBusy, failedProofComp.PersonalProofResult.Outcome);
            Assert.IsFalse(failedProofComp.PersonalProofResult.HasNorthProof);
            Assert.IsNull(failedProofComp.PersonalProofResult.PlayerSnapshot);

            // 2. Submission berikutnya wajib ditolak (RejectedMissingProof)
            Assert.IsTrue(dispatcher.EnqueueSubmitNorthReport(worldId, "player_a", "Kendi", expectedRevision: 0).Accepted);
            Assert.IsTrue(dispatcher.FlushAndDrain(2500).Succeeded);
            Assert.IsTrue(dispatcher.TryDequeueCompletion(out AsyncDiscoveryCompletion rejectedSubComp));
            Assert.AreEqual(DiscoveryOutcome.RejectedMissingProof, rejectedSubComp.BoardSubmissionResult.Outcome);
            Assert.IsFalse(rejectedSubComp.BoardSubmissionResult.Succeeded);

            // 3. Setelah store pulih, proof yang sama dapat di-enqueue lagi (dedup key sudah dibersihkan) dan submission berhasil
            failingProofStore.ClearBusyCounts();
            Assert.AreEqual(AsyncEnqueueStatus.Enqueued, dispatcher.EnqueueRecordPersonalProof(worldId, "player_a", ProofDirection.North, "Kendi").Status);
            Assert.IsTrue(dispatcher.FlushAndDrain(2500).Succeeded);
            Assert.IsTrue(dispatcher.TryDequeueCompletion(out AsyncDiscoveryCompletion okProofComp));
            Assert.AreEqual(DiscoveryOutcome.Success, okProofComp.PersonalProofResult.Outcome);
            Assert.IsTrue(okProofComp.PersonalProofResult.HasNorthProof);

            Assert.IsTrue(dispatcher.EnqueueSubmitNorthReport(worldId, "player_a", "Kendi", expectedRevision: 0).Accepted);
            Assert.IsTrue(dispatcher.FlushAndDrain(2500).Succeeded);
            Assert.IsTrue(dispatcher.TryDequeueCompletion(out AsyncDiscoveryCompletion okSubComp));
            Assert.AreEqual(DiscoveryOutcome.Success, okSubComp.BoardSubmissionResult.Outcome);
            Assert.AreEqual(1, okSubComp.BoardSubmissionResult.Revision);
        }

        [Test]
        public void P2A4C3A_08_ApplyDiscoverySnapshots_ZeroDiskReads_And_RejectsStaleEpochOrRevision()
        {
            LocalJsonWorldStore store = CreateStore();
            HuluLarenP2ACoordinator coord = CreateBareCoordinator();
            const string worldId = "c3a_snapshot_world";

            // Default runtime harus tetap sinkron (HasAsyncDispatcher == false)
            Assert.IsFalse(coord.HasAsyncDispatcher, "Async runtime tidak boleh aktif secara default pada C3-A.");

            coord.ConfigureDiscoverySession(store, worldId, "player_a", "Kendi");
            long currentEpoch = coord.DiscoverySessionEpoch;

            // Reset counter diagnostik setelah boot sync
            store.ResetDiagnosticCountersForTest();

            var rev2World = WorldState.CreateDefault(worldId);
            rev2World.Revision = 2;
            rev2World.RouteStage = RouteStage.TwoWayVerified;

            var playerSnap = PlayerState.CreateDefault(worldId, "player_a", "Kendi");
            playerSnap.HasNorthProof = true;
            playerSnap.CarryingRope = true;

            // 1. Apply valid -> 0 disk reads, 0 lock acquires
            bool applied = coord.ApplyDiscoverySnapshots(rev2World, playerSnap, currentEpoch);
            Assert.IsTrue(applied);
            Assert.AreEqual(2, coord.CachedWorldRevision);
            Assert.AreEqual(RouteStage.TwoWayVerified, coord.CachedWorldStage);
            Assert.IsTrue(coord.CachedPlayerHasNorthProof);
            Assert.IsTrue(coord.CachedPlayerCarryingRope);
            Assert.AreEqual(0, store.LockAcquireCount, "ApplyDiscoverySnapshots tidak boleh mengakuisisi lock disk.");
            Assert.AreEqual(0, store.WorldDiskReadCount, "ApplyDiscoverySnapshots tidak boleh membaca disk world.");
            Assert.AreEqual(0, store.PlayerDiskReadCount, "ApplyDiscoverySnapshots tidak boleh membaca disk player.");

            // 2. Tolak stale callback epoch
            var rev3World = WorldState.CreateDefault(worldId);
            rev3World.Revision = 3;
            rev3World.RouteStage = RouteStage.RopeInstalled;
            Assert.IsFalse(coord.ApplyDiscoverySnapshots(rev3World, playerSnap, currentEpoch - 1));
            Assert.AreEqual(2, coord.CachedWorldRevision);

            // 3. Tolak stale revision (< cachedWorldRevision)
            var staleRev1World = WorldState.CreateDefault(worldId);
            staleRev1World.Revision = 1;
            staleRev1World.RouteStage = RouteStage.NorthReported;
            Assert.IsFalse(coord.ApplyDiscoverySnapshots(staleRev1World, playerSnap, currentEpoch));
            Assert.AreEqual(2, coord.CachedWorldRevision);
            Assert.AreEqual(RouteStage.TwoWayVerified, coord.CachedWorldStage);
        }

        [Test]
        public void P2A4C3A_09_FlushAndDrain_TimeoutIsNotSuccess_And_DoesNotCancelCriticalCommit()
        {
            LocalJsonWorldStore store = CreateStore();
            var service = new DiscoveryService(store);
            const string worldId = "c3a_drain_timeout_world";

            Assert.AreEqual(DiscoveryOutcome.Success, service.RecordPersonalProof(worldId, "player_a", ProofDirection.North, "Kendi").Outcome);

            using var entered = new ManualResetEventSlim(false);
            using var release = new ManualResetEventSlim(false);

            using var dispatcher = new AsyncDiscoveryDispatcher(
                service,
                workerBeforeExecuteHookForTest: _ =>
                {
                    entered.Set();
                    release.Wait(5000);
                });

            Assert.IsTrue(dispatcher.EnqueueSubmitNorthReport(worldId, "player_a", "Kendi", expectedRevision: 0).Accepted);
            Assert.IsTrue(entered.Wait(3000));

            // Drain dengan timeout singkat -> harus mengembalikan TimedOut = true, Succeeded = false
            AsyncDrainResult timedOutDrain = dispatcher.FlushAndDrain(timeoutMs: 60);
            Assert.IsFalse(timedOutDrain.Succeeded, "Timeout FlushAndDrain tidak boleh dianggap sukses.");
            Assert.IsTrue(timedOutDrain.TimedOut);
            Assert.IsTrue(timedOutDrain.WorkerStillBusy);
            Assert.GreaterOrEqual(dispatcher.GetMetricsSnapshot().TotalDrainTimeouts, 1);

            // Lepaskan worker -> commit kritis tetap selesai utuh tanpa pembatalan
            release.Set();
            AsyncDrainResult okDrain = dispatcher.FlushAndDrain(timeoutMs: 2500);
            Assert.IsTrue(okDrain.Succeeded);
            Assert.IsFalse(okDrain.TimedOut);

            WorldState persisted = store.LoadWorld(worldId);
            Assert.AreEqual(1, persisted.Revision);
            Assert.AreEqual(RouteStage.NorthReported, persisted.RouteStage);
        }

        [Test]
        public void P2A4C3A_10_Lifecycle_CoordinatorDrain_DisposeIdempotent_And_ZeroThreadLeak()
        {
            LocalJsonWorldStore store = CreateStore();
            var service = new DiscoveryService(store);
            const string worldId = "c3a_lifecycle_world";

            // 5 siklus create -> enqueue -> drain -> dispose untuk memastikan tidak ada thread leak
            for (int cycle = 0; cycle < 5; cycle++)
            {
                var dispatcher = new AsyncDiscoveryDispatcher(service);
                Assert.IsTrue(dispatcher.IsWorkerAlive);
                Assert.IsTrue(dispatcher.EnqueueRecordPersonalProof(worldId, "p_" + cycle, ProofDirection.North, "P" + cycle).Accepted);
                Assert.IsTrue(dispatcher.FlushAndDrain(2500).Succeeded);

                dispatcher.Dispose();
                Assert.IsTrue(dispatcher.IsDisposed);
                Assert.IsFalse(dispatcher.IsWorkerAlive, "Worker thread harus berhenti bersih saat Dispose (tanpa thread leak).");

                // Dispose kedua idempoten & enqueue pasca-dispose ditolak
                Assert.DoesNotThrow(() => dispatcher.Dispose());
                Assert.AreEqual(AsyncEnqueueStatus.RejectedDisposed, dispatcher.EnqueuePickupRope(worldId, "p_" + cycle).Status);
            }

            // Uji integrasi lifecycle pada coordinator (auto-async untuk persistent store + ganti dispatcher kustom + SwitchProfile, Reset, Destroy)
            HuluLarenP2ACoordinator coord = CreateBareCoordinator();
            Assert.IsTrue(coord.ConfigureDiscoverySession(store, worldId, "player_a", "Kendi"));
            Assert.IsTrue(coord.HasAsyncDispatcher, "Persistent store wajib mengaktifkan async runtime pada C3-B.");
            Assert.IsTrue(coord.DetachAndDisposeAsyncDispatcher(2500).Succeeded);

            var attached = new AsyncDiscoveryDispatcher(coord.DiscoveryService);
            Assert.IsTrue(coord.AttachAsyncDispatcher(attached, drainTimeoutMs: 2500));
            Assert.IsTrue(coord.HasAsyncDispatcher);

            long epochBeforeSwitch = coord.DiscoverySessionEpoch;
            Assert.IsTrue(coord.SwitchProfile("player_b", "Ranting"));
            Assert.Greater(coord.DiscoverySessionEpoch, epochBeforeSwitch);
            Assert.IsTrue(coord.LastAsyncDrainResult.Succeeded);

            long epochBeforeReset = coord.DiscoverySessionEpoch;
            Assert.IsTrue(coord.ResetActiveWorldForTest());
            Assert.Greater(coord.DiscoverySessionEpoch, epochBeforeReset);
            Assert.IsTrue(coord.LastAsyncDrainResult.Succeeded);

            UnityEngine.Object.DestroyImmediate(coord.gameObject);
            Assert.IsFalse(attached.IsWorkerAlive, "OnDestroy coordinator harus menutup dan men-dispose worker.");
            Assert.AreEqual(0, AsyncDiscoveryDispatcher.ActiveWorkerCount);
        }

        [Test]
        public void P2A4C3A_11_BackgroundJsonRoundTrip_FullLifecycle_And_MetricsPopulated()
        {
            LocalJsonWorldStore store = CreateStore();
            HuluLarenP2ACoordinator coord = CreateBareCoordinator();
            const string worldId = "c3a_json_roundtrip_world";

            coord.ConfigureDiscoverySession(store, worldId, "player_a", "Kendi");
            // Lepas worker default agar uji ini dapat memakai dispatcher terisolasi dengan ownership tunggal bersih
            Assert.IsTrue(coord.DetachAndDisposeAsyncDispatcher(2500).Succeeded);

            using var dispatcher = new AsyncDiscoveryDispatcher(coord.DiscoveryService);
            long epoch = coord.DiscoverySessionEpoch;

            // 1. North proof + SubmitNorthReport (JsonUtility serialize/deserialize di background worker)
            Assert.IsTrue(dispatcher.EnqueueRecordPersonalProof(worldId, "player_a", ProofDirection.North, "Kendi", epoch).Accepted);
            Assert.IsTrue(dispatcher.EnqueueSubmitNorthReport(worldId, "player_a", "Kendi", expectedRevision: 0, sessionEpochOverride: epoch).Accepted);
            Assert.IsTrue(dispatcher.FlushAndDrain(2500).Succeeded);

            var batch1 = new List<AsyncDiscoveryCompletion>();
            Assert.AreEqual(2, dispatcher.DrainCompletedResults(batch1));
            Assert.AreEqual(DiscoveryOutcome.Success, batch1[0].PersonalProofResult.Outcome);
            Assert.AreEqual(DiscoveryOutcome.Success, batch1[1].BoardSubmissionResult.Outcome);

            AsyncDiscoveryCompletion reportComp1 = batch1[1];
            bool applied1 = coord.ApplyAsyncCompletion(in reportComp1, out AsyncDiscoveryOperationMetrics m1, completionFrameMs: 4.2, triggerFrameMs: 3.8);
            Assert.IsTrue(applied1);
            Assert.AreEqual(1, coord.CachedWorldRevision);
            Assert.GreaterOrEqual(m1.EnqueueMs, 0.0);
            Assert.GreaterOrEqual(m1.QueueWaitMs, 0.0);
            Assert.Greater(m1.WorkerTransactionMs, 0.0);
            Assert.GreaterOrEqual(m1.CompletionApplyMs, 0.0);
            Assert.AreEqual(4.2, m1.CompletionFrameMs, 0.0001);
            Assert.AreEqual(3.8, m1.TriggerFrameMs, 0.0001);
            Assert.GreaterOrEqual(m1.EndToEndDurableCommitMs, m1.WorkerTransactionMs);

            // 2. South proof + SubmitSouthVerification (player_b)
            Assert.IsTrue(dispatcher.EnqueueRecordPersonalProof(worldId, "player_b", ProofDirection.South, "Ranting", epoch).Accepted);
            Assert.IsTrue(dispatcher.EnqueueSubmitSouthVerification(worldId, "player_b", "Ranting", expectedRevision: 1, sessionEpochOverride: epoch).Accepted);
            Assert.IsTrue(dispatcher.FlushAndDrain(2500).Succeeded);

            var batch2 = new List<AsyncDiscoveryCompletion>();
            Assert.AreEqual(2, dispatcher.DrainCompletedResults(batch2));
            Assert.AreEqual(DiscoveryOutcome.Success, batch2[1].BoardSubmissionResult.Outcome);
            Assert.AreEqual(2, batch2[1].BoardSubmissionResult.Revision);

            // 3. PickupRope -> InstallRope (player_a)
            Assert.IsTrue(dispatcher.EnqueuePickupRope(worldId, "player_a", "Kendi", sessionEpochOverride: epoch).Accepted);
            Assert.IsTrue(dispatcher.FlushAndDrain(2500).Succeeded);
            Assert.IsTrue(dispatcher.TryDequeueCompletion(out AsyncDiscoveryCompletion pickupComp));
            Assert.AreEqual(DiscoveryOutcome.Success, pickupComp.BoardSubmissionResult.Outcome);

            Assert.IsTrue(dispatcher.EnqueueInstallRope(worldId, "player_a", "Kendi", expectedRevision: 2, sessionEpochOverride: epoch).Accepted);
            Assert.IsTrue(dispatcher.FlushAndDrain(2500).Succeeded);
            Assert.IsTrue(dispatcher.TryDequeueCompletion(out AsyncDiscoveryCompletion installComp));
            Assert.AreEqual(DiscoveryOutcome.Success, installComp.BoardSubmissionResult.Outcome);
            Assert.AreEqual(3, installComp.BoardSubmissionResult.Revision);

            // Verifikasi round-trip JSON dari instance store baru di disk
            LocalJsonWorldStore reloadedStore = CreateStore();
            StoreLoadResult<WorldState> worldLoad = reloadedStore.LoadWorldWithStatus(worldId);
            Assert.AreEqual(StoreOperationStatus.Ok, worldLoad.Status);
            Assert.AreEqual(3, worldLoad.Value.Revision);
            Assert.AreEqual(RouteStage.RopeInstalled, worldLoad.Value.RouteStage);
            Assert.AreEqual(3, worldLoad.Value.History.Count);
            Assert.IsNotNull(worldLoad.Value.FirstFinder);
            Assert.IsNotNull(worldLoad.Value.VerifiedReturn);
            Assert.IsNotNull(worldLoad.Value.RopeInstalled);

            StoreLoadResult<PlayerState> playerALoad = reloadedStore.LoadPlayerWithStatus(worldId, "player_a");
            Assert.AreEqual(StoreOperationStatus.Ok, playerALoad.Status);
            Assert.IsFalse(playerALoad.Value.CarryingRope);
            Assert.IsTrue(playerALoad.Value.HasSubmittedRole(DiscoveryActionIds.InstallRope));
        }

        [Test]
        public void P2A4C3B_12_OwnershipGuard_RejectsSecondWorkerSameCanonicalDir_AllowsAfterStop()
        {
            LocalJsonWorldStore store1 = CreateStore();
            // Buat instance store kedua dengan variasi trailing slash pada direktori kanonik yang sama
            var store2 = new LocalJsonWorldStore(
                tempBaseDir + Path.DirectorySeparatorChar,
                WorldStoreEnvironment.AutomatedTest,
                () => new DateTime(2026, 12, 30, 12, 0, 0, DateTimeKind.Utc));

            var svc1 = new DiscoveryService(store1);
            var svc2 = new DiscoveryService(store2);

            using (var first = new AsyncDiscoveryDispatcher(svc1))
            {
                Assert.IsTrue(first.IsWorkerAlive);
                Assert.IsTrue(AsyncDiscoveryDispatcher.IsDirectoryOwned(store1.EnvironmentRootDirectory));

                Assert.Throws<InvalidOperationException>(() =>
                {
                    using (new AsyncDiscoveryDispatcher(svc2)) { }
                }, "Worker kedua untuk canonical EnvironmentRootDirectory yang sama wajib ditolak.");

                Assert.AreEqual(1, AsyncDiscoveryDispatcher.ActiveWorkerCount);
            }

            // Setelah worker pertama berhenti penuh, direktori dilepas dan worker baru diizinkan
            Assert.IsFalse(AsyncDiscoveryDispatcher.IsDirectoryOwned(store1.EnvironmentRootDirectory));
            Assert.AreEqual(0, AsyncDiscoveryDispatcher.ActiveWorkerCount);
            using (var second = new AsyncDiscoveryDispatcher(svc2))
            {
                Assert.IsTrue(second.IsWorkerAlive);
            }
            Assert.AreEqual(0, AsyncDiscoveryDispatcher.ActiveWorkerCount);
        }

        [Test]
        public void P2A4C3B_13_DrainTimeout_FailsSwitchProfile_Reset_And_Configure_WithoutSecondWorker()
        {
            LocalJsonWorldStore store = CreateStore();
            HuluLarenP2ACoordinator coord = CreateBareCoordinator();
            const string worldId = "c3b_timeout_guard";

            Assert.IsTrue(coord.ConfigureDiscoverySession(store, worldId, "player_a", "Kendi"));
            Assert.AreEqual(DiscoveryOutcome.Success, coord.DiscoveryService.RecordPersonalProof(worldId, "player_a", ProofDirection.North, "Kendi").Outcome);
            Assert.IsTrue(coord.DetachAndDisposeAsyncDispatcher(2500).Succeeded);

            using var entered = new ManualResetEventSlim(false);
            using var release = new ManualResetEventSlim(false);

            var delayed = new AsyncDiscoveryDispatcher(
                coord.DiscoveryService,
                disposeDrainTimeoutMs: 2500,
                workerBeforeExecuteHookForTest: _ =>
                {
                    entered.Set();
                    release.Wait(5000);
                });

            Assert.IsTrue(coord.AttachAsyncDispatcher(delayed, drainTimeoutMs: 60));
            Assert.IsTrue(delayed.EnqueueSubmitNorthReport(worldId, "player_a", "Kendi", expectedRevision: 0, sessionEpochOverride: coord.DiscoverySessionEpoch).Accepted);
            Assert.IsTrue(entered.Wait(3000));

            long epochBefore = coord.DiscoverySessionEpoch;
            Assert.IsFalse(coord.SwitchProfile("player_b", "Ranting"), "Timeout drain wajib menggagalkan SwitchProfile.");
            Assert.IsFalse(coord.LastLifecycleTransitionSucceeded);
            Assert.IsTrue(coord.LastAsyncDrainResult.TimedOut);
            Assert.AreEqual("player_a", coord.ActivePlayerId);
            Assert.AreEqual(epochBefore, coord.DiscoverySessionEpoch);

            Assert.IsFalse(coord.ResetActiveWorldForTest(), "Timeout drain wajib menggagalkan ResetActiveWorldForTest.");
            Assert.IsFalse(coord.ConfigureDiscoverySession(store, "other_w", "player_b", "Ranting"), "Timeout drain wajib menggagalkan ConfigureDiscoverySession.");
            Assert.AreEqual(worldId, coord.ActiveWorldId);
            Assert.AreEqual(1, AsyncDiscoveryDispatcher.ActiveWorkerCount, "Tidak boleh ada worker kedua saat worker lama masih berjalan.");

            release.Set();
            Assert.IsTrue(coord.FlushAndDrainAsyncDispatcher(advanceSessionEpoch: false, timeoutMsOverride: 2500).Succeeded);
            Assert.AreEqual(1, store.LoadWorld(worldId).Revision, "Commit kritis tidak boleh dibatalkan akibat timeout.");
            Assert.IsTrue(coord.DetachAndDisposeAsyncDispatcher(2500).Succeeded);
            Assert.AreEqual(0, AsyncDiscoveryDispatcher.ActiveWorkerCount);
        }

        [Test]
        public void P2A4C3B_14_Shutdown_CompletesInFlightCriticalCommit_CancelsQueuedExplicitly()
        {
            LocalJsonWorldStore store = CreateStore();
            var service = new DiscoveryService(store);
            const string worldId = "c3b_shutdown_cancel";

            Assert.AreEqual(DiscoveryOutcome.Success, service.RecordPersonalProof(worldId, "player_a", ProofDirection.North, "Kendi").Outcome);

            using var entered = new ManualResetEventSlim(false);
            using var release = new ManualResetEventSlim(false);
            int gateCount = 0;

            var dispatcher = new AsyncDiscoveryDispatcher(
                service,
                disposeDrainTimeoutMs: 2500,
                workerBeforeExecuteHookForTest: _ =>
                {
                    if (Interlocked.Exchange(ref gateCount, 1) == 0)
                    {
                        entered.Set();
                        release.Wait(5000);
                    }
                });

            // Item 1 masuk in-flight; item 2 & 3 menunggu di antrean
            AsyncDispatchEnqueueResult r1 = dispatcher.EnqueueSubmitNorthReport(worldId, "player_a", "Kendi", expectedRevision: 0);
            Assert.IsTrue(r1.Accepted);
            Assert.IsTrue(entered.Wait(3000));

            AsyncDispatchEnqueueResult r2 = dispatcher.EnqueueRecordPersonalProof(worldId, "player_b", ProofDirection.South, "Ranting");
            AsyncDispatchEnqueueResult r3 = dispatcher.EnqueueReconcilePlayerWithWorld(worldId, "player_a");
            Assert.IsTrue(r2.Accepted && r3.Accepted);

            // Lepaskan worker sedikit setelah Shutdown mulai agar transaksi kritis selesai, sementara item 2 & 3 dibatalkan eksplisit
            ThreadPool.QueueUserWorkItem(_ =>
            {
                Thread.Sleep(50);
                release.Set();
            });

            AsyncDrainResult shut = dispatcher.Shutdown(2500);
            Assert.IsTrue(shut.Succeeded);
            Assert.IsFalse(dispatcher.IsWorkerAlive);
            Assert.AreEqual(0, AsyncDiscoveryDispatcher.ActiveWorkerCount);

            AsyncDiscoveryMetricsSnapshot metrics = dispatcher.GetMetricsSnapshot();
            Assert.AreEqual(2, metrics.TotalCancelledQueuedOnShutdown, "2 item yang masih di antrean wajib dibatalkan eksplisit.");

            var results = new List<AsyncDiscoveryCompletion>();
            dispatcher.DrainCompletedResults(results);
            int cancelledCount = 0;
            bool criticalCommitted = false;
            for (int i = 0; i < results.Count; i++)
            {
                if (results[i].IsCancelled) cancelledCount++;
                if (results[i].RequestId == r1.RequestId && results[i].BoardSubmissionResult.Succeeded)
                    criticalCommitted = true;
            }
            Assert.AreEqual(2, cancelledCount);
            Assert.IsTrue(criticalCommitted, "Transaksi kritis yang sedang berjalan wajib selesai utuh saat shutdown.");
            Assert.AreEqual(1, store.LoadWorld(worldId).Revision);
            Assert.IsFalse(store.LoadPlayer(worldId, "player_b").HasSouthProof, "Request antrean yang dibatalkan tidak boleh ditulis ke disk.");
        }

        [Test]
        public void P2A4C3B_15_PendingProofInFlight_ImmediateBoardSubmit_FifoSuccess_And_FailedProofNoCredit()
        {
            // Skenario A: Crossing proof in-flight + SubmitNorthReport langsung masuk FIFO -> berurutan sukses
            LocalJsonWorldStore storeA = CreateStore();
            HuluLarenP2ACoordinator coordA = CreateBareCoordinator();
            const string widOk = "c3b_fifo_proof_ok";
            Assert.IsTrue(coordA.ConfigureDiscoverySession(storeA, widOk, "player_a", "Kendi"));

            long epA = coordA.DiscoverySessionEpoch;
            Assert.IsTrue(coordA.AsyncDispatcher.EnqueueRecordPersonalProof(widOk, "player_a", ProofDirection.North, "Kendi", epA).Accepted);
            Assert.IsTrue(coordA.AsyncDispatcher.EnqueueSubmitNorthReport(widOk, "player_a", "Kendi", expectedRevision: 0, sessionEpochOverride: epA).Accepted);
            Assert.IsTrue(coordA.FlushAndDrainAsyncDispatcher(advanceSessionEpoch: false).Succeeded);
            coordA.PumpAsyncCompletions(4);

            Assert.AreEqual(1, coordA.CachedWorldRevision);
            Assert.AreEqual(RouteStage.NorthReported, coordA.CachedWorldStage);
            Assert.AreEqual(1, storeA.LoadWorld(widOk).Revision);
            Assert.IsTrue(coordA.DetachAndDisposeAsyncDispatcher(2500).Succeeded);

            // Skenario B: Crossing proof GAGAL (StoreBusy) + SubmitNorthReport langsung masuk FIFO ->
            // proof gagal TIDAK menghasilkan kredit & world tetap Unreported rev 0
            string dirB = Path.Combine(tempBaseDir, "sub_fail");
            Directory.CreateDirectory(dirB);
            var innerB = new LocalJsonWorldStore(dirB, WorldStoreEnvironment.AutomatedTest);
            var flakyB = new FaultInjectingTransactionalStore(innerB, busyPlayerSaveCount: 10);
            HuluLarenP2ACoordinator coordB = CreateBareCoordinator();
            const string widFail = "c3b_fifo_proof_fail";
            Assert.IsTrue(coordB.ConfigureDiscoverySession(flakyB, widFail, "player_a", "Kendi"));
            Assert.IsTrue(coordB.DetachAndDisposeAsyncDispatcher(2500).Succeeded);
            Assert.IsTrue(coordB.AttachAsyncDispatcher(new AsyncDiscoveryDispatcher(coordB.DiscoveryService, storeBusyRetryDelaysMs: new[] { 2, 2 })));

            long epB = coordB.DiscoverySessionEpoch;
            Assert.IsTrue(coordB.AsyncDispatcher.EnqueueRecordPersonalProof(widFail, "player_a", ProofDirection.North, "Kendi", epB).Accepted);
            Assert.IsTrue(coordB.AsyncDispatcher.EnqueueSubmitNorthReport(widFail, "player_a", "Kendi", expectedRevision: 0, sessionEpochOverride: epB).Accepted);
            Assert.IsTrue(coordB.FlushAndDrainAsyncDispatcher(advanceSessionEpoch: false).Succeeded);
            coordB.PumpAsyncCompletions(4);

            Assert.AreEqual(0, coordB.CachedWorldRevision);
            Assert.AreEqual(RouteStage.Unreported, coordB.CachedWorldStage);
            Assert.IsFalse(coordB.CachedPlayerHasNorthProof);
            Assert.AreEqual(0, innerB.LoadWorld(widFail).Revision);
            Assert.IsNull(innerB.LoadWorld(widFail).FirstFinder);
            Assert.IsTrue(coordB.DetachAndDisposeAsyncDispatcher(2500).Succeeded);
        }

        [Test]
        public void P2A4C3B_16_MaxTwoCompletionsPerFrame_And_StaleIdentityRejected()
        {
            LocalJsonWorldStore store = CreateStore();
            HuluLarenP2ACoordinator coord = CreateBareCoordinator();
            const string worldId = "c3b_cap2_world";
            Assert.IsTrue(coord.ConfigureDiscoverySession(store, worldId, "player_a", "Kendi"));

            long ep = coord.DiscoverySessionEpoch;
            // Enqueue 4 operasi non-interactive berbeda (semuanya selesai sebelum kita pump)
            Assert.IsTrue(coord.AsyncDispatcher.EnqueueRecordPersonalProof(worldId, "player_a", ProofDirection.North, "Kendi", ep).Accepted);
            Assert.IsTrue(coord.AsyncDispatcher.EnqueueRecordPersonalProof(worldId, "player_a", ProofDirection.South, "Kendi", ep).Accepted);
            Assert.IsTrue(coord.AsyncDispatcher.EnqueueReconcilePlayerWithWorld(worldId, "player_a", ep).Accepted);
            Assert.IsTrue(coord.AsyncDispatcher.EnqueueRecordPersonalProof(worldId, "player_b", ProofDirection.North, "Ranting", ep).Accepted);

            Assert.IsTrue(coord.FlushAndDrainAsyncDispatcher(advanceSessionEpoch: false).Succeeded);
            Assert.AreEqual(4, coord.AsyncDispatcher.PendingResultCount);

            // Frame 1: maksimal 2 completion
            int frame1Pumped = coord.PumpAsyncCompletions(HuluLarenP2ACoordinator.MaxCompletionsPerFrame);
            Assert.AreEqual(2, frame1Pumped);
            Assert.AreEqual(2, coord.AsyncDispatcher.PendingResultCount);

            // Frame 2: 2 completion sisanya; item ke-4 (player_b) ditolak karena mismatch identitas profil aktif (player_a)
            int appliedCount = 0;
            int rejectedOtherPlayer = 0;
            coord.OnAsyncCompletionApplied += (c, m, applied) =>
            {
                if (applied) appliedCount++;
                else if (c.PlayerId == "player_b") rejectedOtherPlayer++;
            };
            int frame2Pumped = coord.PumpAsyncCompletions(HuluLarenP2ACoordinator.MaxCompletionsPerFrame);
            Assert.AreEqual(2, frame2Pumped);
            Assert.AreEqual(0, coord.AsyncDispatcher.PendingResultCount);
            Assert.AreEqual(1, rejectedOtherPlayer, "Callback milik player_b tidak boleh diterapkan ke profil aktif player_a.");
            Assert.IsTrue(coord.CachedPlayerHasNorthProof && coord.CachedPlayerHasSouthProof);
            Assert.IsTrue(coord.DetachAndDisposeAsyncDispatcher(2500).Succeeded);
        }

        [Test]
        public void P2A4C31_17_GracefulQuit_ProofInFlight_SubmitNorthQueued_BothCommitDurably_AndRejectNewEnqueues()
        {
            LocalJsonWorldStore store = CreateStore();
            HuluLarenP2ACoordinator coord = CreateBareCoordinator();
            const string worldId = "c31_quit_proof_north";
            Assert.IsTrue(coord.ConfigureDiscoverySession(store, worldId, "player_a", "Kendi"));
            Assert.IsTrue(coord.DetachAndDisposeAsyncDispatcher(2500).Succeeded);

            using var entered = new ManualResetEventSlim(false);
            using var release = new ManualResetEventSlim(false);
            int hookCalls = 0;

            var dispatcher = new AsyncDiscoveryDispatcher(
                coord.DiscoveryService,
                disposeDrainTimeoutMs: 2500,
                workerBeforeExecuteHookForTest: req =>
                {
                    if (Interlocked.Increment(ref hookCalls) == 1)
                    {
                        entered.Set();
                        release.Wait(4000);
                    }
                });
            Assert.IsTrue(coord.AttachAsyncDispatcher(dispatcher, 2500));

            long ep = coord.DiscoverySessionEpoch;
            // Item 1 masuk in-flight; item 2 (SubmitNorthReport) antre di belakangnya dalam FIFO
            Assert.IsTrue(dispatcher.EnqueueRecordPersonalProof(worldId, "player_a", ProofDirection.North, "Kendi", ep).Accepted);
            Assert.IsTrue(entered.Wait(3000), "RecordPersonalProof harus sudah in-flight di worker.");
            Assert.IsTrue(dispatcher.EnqueueSubmitNorthReport(worldId, "player_a", "Kendi", expectedRevision: 0, sessionEpochOverride: ep).Accepted);
            Assert.AreEqual(1, dispatcher.PendingQueueCount, "SubmitNorthReport wajib berada di antrean sebelum quit.");

            // Lepaskan worker setelah graceful quit dimulai, sekaligus verifikasi request baru ditolak saat drain berlangsung
            AsyncEnqueueStatus rejectedDuringDrain = AsyncEnqueueStatus.Enqueued;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                Thread.Sleep(25);
                rejectedDuringDrain = dispatcher.EnqueueRecordPersonalProof(worldId, "player_b", ProofDirection.South, "Ranting", ep).Status;
                Thread.Sleep(25);
                release.Set();
            });

            coord.SendMessage("OnApplicationQuit");

            Assert.IsTrue(coord.LastAsyncDrainResult.Succeeded, "Graceful quit wajib menyelesaikan item in-flight + antrean yang sudah diterima.");
            Assert.IsFalse(coord.LastAsyncDrainResult.TimedOut);
            Assert.AreEqual(AsyncEnqueueStatus.RejectedDisposed, rejectedDuringDrain, "Request baru wajib ditolak seketika sebelum drain selesai.");
            Assert.AreEqual(AsyncEnqueueStatus.RejectedDisposed, dispatcher.EnqueueSubmitSouthVerification(worldId, "player_b", "Ranting", 1, ep).Status);
            Assert.IsFalse(dispatcher.IsWorkerAlive);
            Assert.AreEqual(0, AsyncDiscoveryDispatcher.ActiveWorkerCount);
            Assert.IsFalse(AsyncDiscoveryDispatcher.IsDirectoryOwned(store.EnvironmentRootDirectory));

            WorldState persistedWorld = store.LoadWorld(worldId);
            PlayerState persistedPlayer = store.LoadPlayer(worldId, "player_a");
            Assert.AreEqual(RouteStage.NorthReported, persistedWorld.RouteStage);
            Assert.AreEqual(1, persistedWorld.Revision);
            Assert.AreEqual(1, persistedWorld.History.Count);
            Assert.AreEqual("Kendi", persistedWorld.FirstFinder?.PrimaryDisplayName);
            Assert.IsTrue(persistedPlayer.HasNorthProof);
            Assert.IsTrue(persistedPlayer.HasSubmittedRole(DiscoveryActionIds.ReportNorth));
            Assert.IsFalse(store.LoadPlayer(worldId, "player_b").HasSouthProof, "Request baru yang ditolak saat shutdown tidak boleh tersimpan.");
        }

        [Test]
        public void P2A4C31_18_GracefulShutdown_PickupAndInstallRopePending_BothCommitDurably_NoDuplicateHistory()
        {
            LocalJsonWorldStore store = CreateStore();
            var seedSvc = new DiscoveryService(store);
            const string worldId = "c31_quit_rope";
            seedSvc.RecordPersonalProof(worldId, "player_a", ProofDirection.North, "Kendi");
            Assert.IsTrue(seedSvc.SubmitNorthReport(worldId, "player_a", "Kendi", expectedRevision: 0).Succeeded);
            seedSvc.RecordPersonalProof(worldId, "player_b", ProofDirection.South, "Ranting");
            Assert.IsTrue(seedSvc.SubmitSouthVerification(worldId, "player_b", "Ranting", expectedRevision: 1).Succeeded);

            // Bagian A: PickupRope pending -> immediate graceful quit -> tersimpan atomik tanpa mengubah world revision
            HuluLarenP2ACoordinator coordA = CreateBareCoordinator();
            Assert.IsTrue(coordA.ConfigureDiscoverySession(store, worldId, "player_a", "Kendi"));
            Assert.IsTrue(coordA.DetachAndDisposeAsyncDispatcher(2500).Succeeded);
            using (var enteredPick = new ManualResetEventSlim(false))
            using (var releasePick = new ManualResetEventSlim(false))
            {
                var dispPick = new AsyncDiscoveryDispatcher(
                    coordA.DiscoveryService,
                    disposeDrainTimeoutMs: 2500,
                    workerBeforeExecuteHookForTest: _ => { enteredPick.Set(); releasePick.Wait(3000); });
                Assert.IsTrue(coordA.AttachAsyncDispatcher(dispPick, 2500));
                Assert.IsTrue(dispPick.EnqueuePickupRope(worldId, "player_a", "Kendi", coordA.DiscoverySessionEpoch).Accepted);
                Assert.IsTrue(enteredPick.Wait(3000));
                ThreadPool.QueueUserWorkItem(_ => { Thread.Sleep(35); releasePick.Set(); });

                coordA.SendMessage("OnApplicationQuit");
                Assert.IsTrue(coordA.LastAsyncDrainResult.Succeeded);
                Assert.AreEqual(0, AsyncDiscoveryDispatcher.ActiveWorkerCount);
            }

            WorldState afterPickW = store.LoadWorld(worldId);
            PlayerState afterPickP = store.LoadPlayer(worldId, "player_a");
            Assert.AreEqual(RouteStage.TwoWayVerified, afterPickW.RouteStage);
            Assert.AreEqual(2, afterPickW.Revision);
            Assert.AreEqual(2, afterPickW.History.Count);
            Assert.IsTrue(afterPickP.CarryingRope);

            // Bagian B: InstallRope pending -> immediate graceful quit -> tersimpan atomik rev=3, hist=3, CarryingRope=false
            HuluLarenP2ACoordinator coordB = CreateBareCoordinator();
            Assert.IsTrue(coordB.ConfigureDiscoverySession(store, worldId, "player_a", "Kendi"));
            Assert.IsTrue(coordB.DetachAndDisposeAsyncDispatcher(2500).Succeeded);
            using (var enteredInst = new ManualResetEventSlim(false))
            using (var releaseInst = new ManualResetEventSlim(false))
            {
                var dispInst = new AsyncDiscoveryDispatcher(
                    coordB.DiscoveryService,
                    disposeDrainTimeoutMs: 2500,
                    workerBeforeExecuteHookForTest: _ => { enteredInst.Set(); releaseInst.Wait(3000); });
                Assert.IsTrue(coordB.AttachAsyncDispatcher(dispInst, 2500));
                Assert.IsTrue(dispInst.EnqueueInstallRope(worldId, "player_a", "Kendi", expectedRevision: 2, sessionEpochOverride: coordB.DiscoverySessionEpoch).Accepted);
                Assert.IsTrue(enteredInst.Wait(3000));
                ThreadPool.QueueUserWorkItem(_ => { Thread.Sleep(35); releaseInst.Set(); });

                coordB.SendMessage("OnApplicationQuit");
                Assert.IsTrue(coordB.LastAsyncDrainResult.Succeeded);
                Assert.AreEqual(0, AsyncDiscoveryDispatcher.ActiveWorkerCount);
            }

            WorldState afterInstallW = store.LoadWorld(worldId);
            PlayerState afterInstallP = store.LoadPlayer(worldId, "player_a");
            Assert.AreEqual(RouteStage.RopeInstalled, afterInstallW.RouteStage);
            Assert.AreEqual(3, afterInstallW.Revision);
            Assert.AreEqual(3, afterInstallW.History.Count);
            Assert.AreEqual("Kendi", afterInstallW.RopeInstalled?.PrimaryDisplayName);
            Assert.IsFalse(afterInstallP.CarryingRope);
            Assert.IsTrue(afterInstallP.HasSubmittedRole(DiscoveryActionIds.InstallRope));
        }

        [Test]
        public void P2A4C31_19_OnDisableThenOnDestroy_PreservesAndDrainsQueue_ZeroWorkerLeak()
        {
            LocalJsonWorldStore store = CreateStore();
            HuluLarenP2ACoordinator coord = CreateBareCoordinator();
            const string worldId = "c31_disable_destroy";
            Assert.IsTrue(coord.ConfigureDiscoverySession(store, worldId, "player_a", "Kendi"));
            Assert.IsTrue(coord.DetachAndDisposeAsyncDispatcher(2500).Succeeded);

            using var entered = new ManualResetEventSlim(false);
            using var release = new ManualResetEventSlim(false);
            int calls = 0;

            var dispatcher = new AsyncDiscoveryDispatcher(
                coord.DiscoveryService,
                disposeDrainTimeoutMs: 2500,
                workerBeforeExecuteHookForTest: _ =>
                {
                    if (Interlocked.Increment(ref calls) == 1)
                    {
                        entered.Set();
                        release.Wait(4000);
                    }
                });
            Assert.IsTrue(coord.AttachAsyncDispatcher(dispatcher, 2500));

            long ep = coord.DiscoverySessionEpoch;
            Assert.IsTrue(dispatcher.EnqueueRecordPersonalProof(worldId, "player_a", ProofDirection.North, "Kendi", ep).Accepted);
            Assert.IsTrue(entered.Wait(3000));
            Assert.IsTrue(dispatcher.EnqueueSubmitNorthReport(worldId, "player_a", "Kendi", expectedRevision: 0, sessionEpochOverride: ep).Accepted);

            // OnDisable TIDAK boleh menghapus atau membatalkan antrean sebelum OnDestroy
            coord.gameObject.SetActive(false);
            Assert.IsTrue(coord.HasAsyncDispatcher, "OnDisable tidak boleh melepas dispatcher yang masih memiliki antrean.");
            Assert.AreEqual(1, dispatcher.PendingQueueCount, "Antrean SubmitNorthReport wajib tetap utuh pasca OnDisable.");
            Assert.IsTrue(dispatcher.IsWorkerAlive);

            ThreadPool.QueueUserWorkItem(_ =>
            {
                Thread.Sleep(35);
                release.Set();
            });

            // OnDestroy wajib menguras seluruh antrean secara graceful hingga committed dan worker berhenti
            UnityEngine.Object.DestroyImmediate(coord.gameObject);

            Assert.IsFalse(dispatcher.IsWorkerAlive);
            Assert.AreEqual(0, AsyncDiscoveryDispatcher.ActiveWorkerCount);
            Assert.IsFalse(AsyncDiscoveryDispatcher.IsDirectoryOwned(store.EnvironmentRootDirectory));

            WorldState persisted = store.LoadWorld(worldId);
            Assert.AreEqual(RouteStage.NorthReported, persisted.RouteStage);
            Assert.AreEqual(1, persisted.Revision);
            Assert.AreEqual(1, persisted.History.Count);
        }

        [Test]
        public void P2A4C31_20_OnApplicationQuitThenOnDestroy_SharedDeadline_NoDoubleWait_NoDoubleDispose()
        {
            // Skenario A: Normal OnApplicationQuit -> OnDestroy tanpa double disposal
            LocalJsonWorldStore storeA = CreateStore();
            HuluLarenP2ACoordinator coordA = CreateBareCoordinator();
            const string worldA = "c31_quit_destroy_ok";
            Assert.IsTrue(coordA.ConfigureDiscoverySession(storeA, worldA, "player_a", "Kendi"));
            Assert.IsTrue(coordA.AsyncDispatcher.EnqueueRecordPersonalProof(worldA, "player_a", ProofDirection.North, "Kendi", coordA.DiscoverySessionEpoch).Accepted);

            coordA.SendMessage("OnApplicationQuit");
            Assert.IsTrue(coordA.LastAsyncDrainResult.Succeeded);
            Assert.IsFalse(coordA.HasAsyncDispatcher);
            Assert.AreEqual(0, AsyncDiscoveryDispatcher.ActiveWorkerCount);

            // OnDestroy menyusul -> idempoten, 0 exception, tidak double dispose
            Assert.DoesNotThrow(() => UnityEngine.Object.DestroyImmediate(coordA.gameObject));
            Assert.AreEqual(0, AsyncDiscoveryDispatcher.ActiveWorkerCount);
            Assert.IsTrue(storeA.LoadPlayer(worldA, "player_a").HasNorthProof);

            // Skenario B: Forced slow worker -> OnApplicationQuit + OnDestroy memakai SATU deadline bersama (tidak 2x tunggu)
            string dirB = Path.Combine(tempBaseDir, "shared_deadline_b");
            Directory.CreateDirectory(dirB);
            var storeB = new LocalJsonWorldStore(dirB, WorldStoreEnvironment.AutomatedTest);
            HuluLarenP2ACoordinator coordB = CreateBareCoordinator();
            const string worldB = "c31_shared_deadline";
            Assert.IsTrue(coordB.ConfigureDiscoverySession(storeB, worldB, "player_a", "Kendi"));
            Assert.IsTrue(coordB.DetachAndDisposeAsyncDispatcher(2500).Succeeded);

            using var entered = new ManualResetEventSlim(false);
            using var release = new ManualResetEventSlim(false);
            var slowDispatcher = new AsyncDiscoveryDispatcher(
                coordB.DiscoveryService,
                disposeDrainTimeoutMs: 120,
                workerBeforeExecuteHookForTest: _ =>
                {
                    entered.Set();
                    release.Wait(4000);
                });
            Assert.IsTrue(coordB.AttachAsyncDispatcher(slowDispatcher, drainTimeoutMs: 120));
            Assert.IsTrue(slowDispatcher.EnqueueRecordPersonalProof(worldB, "player_a", ProofDirection.North, "Kendi", coordB.DiscoverySessionEpoch).Accepted);
            Assert.IsTrue(entered.Wait(3000));

            var swQuit = System.Diagnostics.Stopwatch.StartNew();
            coordB.SendMessage("OnApplicationQuit");
            swQuit.Stop();
            AsyncDrainResult quitRes = coordB.LastAsyncDrainResult;

            var swDestroy = System.Diagnostics.Stopwatch.StartNew();
            UnityEngine.Object.DestroyImmediate(coordB.gameObject);
            swDestroy.Stop();

            Assert.IsFalse(quitRes.Succeeded, "Timeout paksa wajib mengembalikan Succeeded=false.");
            Assert.IsTrue(quitRes.TimedOut);
            Assert.Less(swDestroy.Elapsed.TotalMilliseconds, 60.0,
                "OnDestroy pasca OnApplicationQuit timeout wajib memakai deadline bersama yang sudah habis (tidak menggandakan timeout!).");
            Assert.IsTrue(AsyncDiscoveryDispatcher.IsDirectoryOwned(storeB.EnvironmentRootDirectory),
                "Ownership wajib tetap dipertahankan selama worker masih hidup pasca timeout.");

            // Lepaskan worker -> worker berhenti bersih & melepaskan ownership
            release.Set();
            var swWaitExit = System.Diagnostics.Stopwatch.StartNew();
            while (slowDispatcher.IsWorkerAlive && swWaitExit.ElapsedMilliseconds < 2500)
                Thread.Sleep(5);

            Assert.IsFalse(slowDispatcher.IsWorkerAlive);
            Assert.AreEqual(0, AsyncDiscoveryDispatcher.ActiveWorkerCount);
            Assert.IsFalse(AsyncDiscoveryDispatcher.IsDirectoryOwned(storeB.EnvironmentRootDirectory));
            Assert.IsTrue(storeB.LoadPlayer(worldB, "player_a").HasNorthProof, "Transaksi in-flight tetap selesai tanpa dibatalkan paksa.");
        }

        [Test]
        public void P2A4C31_21_GracefulShutdown_ForcedTimeout_ExplicitFailure_PreservesOwnershipUntilWorkerStops()
        {
            LocalJsonWorldStore store = CreateStore();
            var svc = new DiscoveryService(store);
            const string worldId = "c31_timeout_ownership";
            svc.RecordPersonalProof(worldId, "player_a", ProofDirection.North, "Kendi");

            using var entered = new ManualResetEventSlim(false);
            using var release = new ManualResetEventSlim(false);

            var dispatcher = new AsyncDiscoveryDispatcher(
                svc,
                disposeDrainTimeoutMs: 2500,
                workerBeforeExecuteHookForTest: _ =>
                {
                    entered.Set();
                    release.Wait(4000);
                });

            // 1 item in-flight (kritis: SubmitNorthReport) + 1 item di antrean (player_b proof)
            Assert.IsTrue(dispatcher.EnqueueSubmitNorthReport(worldId, "player_a", "Kendi", expectedRevision: 0).Accepted);
            Assert.IsTrue(entered.Wait(3000));
            Assert.IsTrue(dispatcher.EnqueueRecordPersonalProof(worldId, "player_b", ProofDirection.South, "Ranting").Accepted);

            AsyncDrainResult res = dispatcher.GracefulShutdown(timeoutMsOverride: 80);
            Assert.IsFalse(res.Succeeded, "Timeout tidak boleh pernah mengklaim sukses palsu.");
            Assert.IsTrue(res.TimedOut);
            Assert.IsTrue(res.WorkerStillBusy);
            Assert.IsFalse(dispatcher.IsAcceptingNewRequests);
            Assert.AreEqual(1, AsyncDiscoveryDispatcher.ActiveWorkerCount);
            Assert.IsTrue(AsyncDiscoveryDispatcher.IsDirectoryOwned(store.EnvironmentRootDirectory));

            // Ownership guard wajib menolak worker kedua pada direktori yang sama selama worker lama belum berhenti
            Assert.Throws<InvalidOperationException>(() =>
            {
                using var duplicate = new AsyncDiscoveryDispatcher(svc);
            });

            // Item antrean yang belum mulai dieksekusi dibatalkan eksplisit pasca timeout
            Assert.AreEqual(1, dispatcher.GetMetricsSnapshot().TotalCancelledQueuedOnShutdown);

            // Lepaskan worker -> transaksi kritis in-flight selesai penuh, worker keluar, ownership dilepas
            release.Set();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            while (dispatcher.IsWorkerAlive && sw.ElapsedMilliseconds < 2500)
                Thread.Sleep(5);

            Assert.IsFalse(dispatcher.IsWorkerAlive);
            Assert.AreEqual(0, AsyncDiscoveryDispatcher.ActiveWorkerCount);
            Assert.IsFalse(AsyncDiscoveryDispatcher.IsDirectoryOwned(store.EnvironmentRootDirectory));

            WorldState persisted = store.LoadWorld(worldId);
            Assert.AreEqual(RouteStage.NorthReported, persisted.RouteStage, "Transaksi kritis in-flight tidak boleh dibatalkan paksa.");
            Assert.AreEqual(1, persisted.Revision);
            Assert.IsFalse(store.LoadPlayer(worldId, "player_b").HasSouthProof, "Item antrean yang dibatalkan pasca timeout tidak boleh tersimpan.");

            // Setelah worker lama benar-benar berhenti, worker baru boleh mengambil ownership direktori tersebut
            using (var fresh = new AsyncDiscoveryDispatcher(svc))
            {
                Assert.IsTrue(fresh.IsWorkerAlive);
                Assert.AreEqual(1, AsyncDiscoveryDispatcher.ActiveWorkerCount);
            }
            Assert.AreEqual(0, AsyncDiscoveryDispatcher.ActiveWorkerCount);
        }

        [Test]
        public void P2A4C31_22_RestartAfterGracefulShutdown_RecoversCommittedState_NoDuplicateRevisionOrHistory()
        {
            const string worldId = "c31_restart_recovery";

            // Sesi 1: Kendi submit NorthReport -> langsung graceful quit & destroy
            var store1 = new LocalJsonWorldStore(tempBaseDir, WorldStoreEnvironment.AutomatedTest);
            HuluLarenP2ACoordinator coord1 = CreateBareCoordinator();
            Assert.IsTrue(coord1.ConfigureDiscoverySession(store1, worldId, "player_a", "Kendi"));
            long ep1 = coord1.DiscoverySessionEpoch;
            Assert.IsTrue(coord1.AsyncDispatcher.EnqueueRecordPersonalProof(worldId, "player_a", ProofDirection.North, "Kendi", ep1).Accepted);
            Assert.IsTrue(coord1.AsyncDispatcher.EnqueueSubmitNorthReport(worldId, "player_a", "Kendi", expectedRevision: 0, sessionEpochOverride: ep1).Accepted);
            coord1.SendMessage("OnApplicationQuit");
            Assert.IsTrue(coord1.LastAsyncDrainResult.Succeeded);
            UnityEngine.Object.DestroyImmediate(coord1.gameObject);
            Assert.AreEqual(0, AsyncDiscoveryDispatcher.ActiveWorkerCount);

            // Sesi 2 (restart): Ranting pulihkan NorthReported, submit SouthVerification -> langsung graceful quit & destroy
            var store2 = new LocalJsonWorldStore(tempBaseDir, WorldStoreEnvironment.AutomatedTest);
            HuluLarenP2ACoordinator coord2 = CreateBareCoordinator();
            Assert.IsTrue(coord2.ConfigureDiscoverySession(store2, worldId, "player_b", "Ranting"));
            Assert.AreEqual(RouteStage.NorthReported, coord2.CachedWorldStage);
            Assert.AreEqual(1, coord2.CachedWorldRevision);
            long ep2 = coord2.DiscoverySessionEpoch;
            Assert.IsTrue(coord2.AsyncDispatcher.EnqueueRecordPersonalProof(worldId, "player_b", ProofDirection.South, "Ranting", ep2).Accepted);
            Assert.IsTrue(coord2.AsyncDispatcher.EnqueueSubmitSouthVerification(worldId, "player_b", "Ranting", expectedRevision: 1, sessionEpochOverride: ep2).Accepted);
            coord2.SendMessage("OnApplicationQuit");
            Assert.IsTrue(coord2.LastAsyncDrainResult.Succeeded);
            UnityEngine.Object.DestroyImmediate(coord2.gameObject);
            Assert.AreEqual(0, AsyncDiscoveryDispatcher.ActiveWorkerCount);

            // Sesi 3 (restart): Pulihkan TwoWayVerified & pastikan tidak ada duplicate revision/history
            var store3 = new LocalJsonWorldStore(tempBaseDir, WorldStoreEnvironment.AutomatedTest);
            HuluLarenP2ACoordinator coord3 = CreateBareCoordinator();
            Assert.IsTrue(coord3.ConfigureDiscoverySession(store3, worldId, "player_a", "Kendi"));
            Assert.AreEqual(RouteStage.TwoWayVerified, coord3.CachedWorldStage);
            Assert.AreEqual(2, coord3.CachedWorldRevision);

            // Upaya submit ulang yang sudah sah tidak boleh menggandakan revision atau history
            long ep3 = coord3.DiscoverySessionEpoch;
            Assert.IsTrue(coord3.AsyncDispatcher.EnqueueSubmitNorthReport(worldId, "player_a", "Kendi", expectedRevision: 2, sessionEpochOverride: ep3).Accepted);
            Assert.IsTrue(coord3.FlushAndDrainAsyncDispatcher(advanceSessionEpoch: false).Succeeded);
            coord3.PumpAsyncCompletions(4);

            WorldState finalWorld = store3.LoadWorld(worldId);
            Assert.AreEqual(RouteStage.TwoWayVerified, finalWorld.RouteStage);
            Assert.AreEqual(2, finalWorld.Revision, "Revision tidak boleh bertambah akibat duplikat pasca restart.");
            Assert.AreEqual(2, finalWorld.History.Count, "History tidak boleh bertambah akibat duplikat pasca restart.");
            Assert.AreEqual("Kendi", finalWorld.FirstFinder?.PrimaryDisplayName);
            Assert.AreEqual("Ranting", finalWorld.VerifiedReturn?.PrimaryDisplayName);

            coord3.SendMessage("OnApplicationQuit");
            Assert.IsTrue(coord3.LastAsyncDrainResult.Succeeded);
            UnityEngine.Object.DestroyImmediate(coord3.gameObject);
            Assert.AreEqual(0, AsyncDiscoveryDispatcher.ActiveWorkerCount);
        }

        private sealed class FaultInjectingTransactionalStore : ITransactionalWorldStateStore
        {
            private readonly LocalJsonWorldStore inner;
            private int remainingBusyTransactions;
            private int remainingBusyPlayerSaves;
            private int remainingFailPlayerSaves;
            private int txAttempts;

            public int TransactionAttemptCount => Volatile.Read(ref txAttempts);
            public WorldStoreEnvironment Environment => inner.Environment;
            public string EnvironmentRootDirectory => inner.EnvironmentRootDirectory;

            public FaultInjectingTransactionalStore(
                LocalJsonWorldStore inner,
                int busyTransactionCount = 0,
                int busyPlayerSaveCount = 0,
                bool failPlayerSaveOnce = false)
            {
                this.inner = inner;
                this.remainingBusyTransactions = busyTransactionCount;
                this.remainingBusyPlayerSaves = busyPlayerSaveCount;
                this.remainingFailPlayerSaves = failPlayerSaveOnce ? 1 : 0;
            }

            public void ClearBusyCounts()
            {
                Interlocked.Exchange(ref remainingBusyTransactions, 0);
                Interlocked.Exchange(ref remainingBusyPlayerSaves, 0);
                Interlocked.Exchange(ref remainingFailPlayerSaves, 0);
            }

            public WorldTransactionResult<TResult> ExecuteWorldTransaction<TResult>(
                string worldId,
                Func<IWorldTransactionScope, TResult> transactionBody)
            {
                Interlocked.Increment(ref txAttempts);
                if (Interlocked.Decrement(ref remainingBusyTransactions) >= 0)
                {
                    return new WorldTransactionResult<TResult>(
                        StoreOperationStatus.StoreBusy,
                        executed: false,
                        value: default,
                        diagnosticMessage: "Simulated StoreBusy on transaction.");
                }

                if (Volatile.Read(ref remainingFailPlayerSaves) > 0)
                {
                    return inner.ExecuteWorldTransaction(worldId, innerScope =>
                        transactionBody(new FailPlayerCommitScope(innerScope, this)));
                }

                return inner.ExecuteWorldTransaction(worldId, transactionBody);
            }

            private sealed class FailPlayerCommitScope : IWorldTransactionScope
            {
                private readonly IWorldTransactionScope innerScope;
                private readonly FaultInjectingTransactionalStore owner;

                public FailPlayerCommitScope(IWorldTransactionScope innerScope, FaultInjectingTransactionalStore owner)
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
                    if (Interlocked.Decrement(ref owner.remainingFailPlayerSaves) >= 0)
                    {
                        return new StoreSaveResult<PlayerState>(
                            StoreOperationStatus.IoError,
                            succeeded: false,
                            latestSnapshot: null,
                            diagnosticMessage: "Simulated non-exception player commit failure after world commit.");
                    }
                    return innerScope.TryCommitPlayerUnlocked(player, worldAlreadyValidatedWritable, playerAlreadyValidatedWritable);
                }
            }

            public WorldState LoadWorld(string worldId) => inner.LoadWorld(worldId);
            public bool TrySaveWorld(WorldState world, int expectedRevision, out WorldState committedWorld) => inner.TrySaveWorld(world, expectedRevision, out committedWorld);
            public PlayerState LoadPlayer(string worldId, string playerId) => inner.LoadPlayer(worldId, playerId);
            public void SavePlayer(PlayerState player) => inner.SavePlayer(player);
            public void ResetWorld(string worldId) => inner.ResetWorld(worldId);

            public StoreLoadResult<WorldState> LoadWorldWithStatus(string worldId) => inner.LoadWorldWithStatus(worldId);
            public StoreSaveResult<WorldState> TrySaveWorldWithStatus(WorldState world, int expectedRevision) => inner.TrySaveWorldWithStatus(world, expectedRevision);
            public StoreLoadResult<PlayerState> LoadPlayerWithStatus(string worldId, string playerId) => inner.LoadPlayerWithStatus(worldId, playerId);

            public StoreSaveResult<PlayerState> TrySavePlayerWithStatus(PlayerState player)
            {
                if (Interlocked.Decrement(ref remainingBusyPlayerSaves) >= 0)
                {
                    return new StoreSaveResult<PlayerState>(
                        StoreOperationStatus.StoreBusy,
                        succeeded: false,
                        latestSnapshot: null,
                        diagnosticMessage: "Simulated StoreBusy on player save.");
                }

                return inner.TrySavePlayerWithStatus(player);
            }

            public StoreOperationStatus ResetWorldWithStatus(string worldId) => inner.ResetWorldWithStatus(worldId);
        }
    }
}
