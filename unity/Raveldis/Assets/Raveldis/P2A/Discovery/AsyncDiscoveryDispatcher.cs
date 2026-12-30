using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace Raveldis.P2A.Discovery
{
    public enum AsyncDiscoveryOperation
    {
        RecordPersonalProof = 0,
        SubmitNorthReport = 1,
        SubmitSouthVerification = 2,
        PickupRope = 3,
        InstallRope = 4,
        ReconcilePlayerWithWorld = 5,
        InspectPaperBoats = 6,
        LaunchPaperBoat = 7
    }

    public enum AsyncEnqueueStatus
    {
        Enqueued = 0,
        Deduplicated = 1,
        RejectedQueueFull = 2,
        RejectedInteractiveInFlight = 3,
        RejectedDisposed = 4,
        RejectedInvalidArgument = 5
    }

    /// <summary>
    /// Hasil non-blocking saat permintaan dimasukkan ke AsyncDiscoveryDispatcher dari main thread.
    /// </summary>
    public readonly struct AsyncDispatchEnqueueResult
    {
        public readonly AsyncEnqueueStatus Status;
        public readonly long RequestId;
        public readonly long SessionEpoch;
        public readonly double EnqueueDurationMs;
        public readonly int QueueDepthAfterEnqueue;

        public bool Accepted => Status == AsyncEnqueueStatus.Enqueued;

        public AsyncDispatchEnqueueResult(
            AsyncEnqueueStatus status,
            long requestId,
            long sessionEpoch,
            double enqueueDurationMs,
            int queueDepthAfterEnqueue)
        {
            Status = status;
            RequestId = requestId;
            SessionEpoch = sessionEpoch;
            EnqueueDurationMs = enqueueDurationMs;
            QueueDepthAfterEnqueue = queueDepthAfterEnqueue;
        }
    }

    /// <summary>
    /// Metrik latensi lengkap per operasi async persistence (main-thread enqueue, queue wait,
    /// worker transaction, completion apply/frame, trigger frame, dan end-to-end durable commit).
    /// </summary>
    public readonly struct AsyncDiscoveryOperationMetrics
    {
        public readonly double EnqueueMs;
        public readonly double QueueWaitMs;
        public readonly double WorkerTransactionMs;
        public readonly double CompletionApplyMs;
        public readonly double CompletionFrameMs;
        public readonly double TriggerFrameMs;
        public readonly double EndToEndDurableCommitMs;
        public readonly int RetryCount;

        public AsyncDiscoveryOperationMetrics(
            double enqueueMs,
            double queueWaitMs,
            double workerTransactionMs,
            double completionApplyMs,
            double completionFrameMs,
            double triggerFrameMs,
            double endToEndDurableCommitMs,
            int retryCount)
        {
            EnqueueMs = enqueueMs;
            QueueWaitMs = queueWaitMs;
            WorkerTransactionMs = workerTransactionMs;
            CompletionApplyMs = completionApplyMs;
            CompletionFrameMs = completionFrameMs;
            TriggerFrameMs = triggerFrameMs;
            EndToEndDurableCommitMs = endToEndDurableCommitMs;
            RetryCount = retryCount;
        }

        public AsyncDiscoveryOperationMetrics WithMainThreadTiming(
            double completionApplyMs,
            double completionFrameMs,
            double triggerFrameMs)
        {
            return new AsyncDiscoveryOperationMetrics(
                EnqueueMs,
                QueueWaitMs,
                WorkerTransactionMs,
                completionApplyMs,
                completionFrameMs,
                triggerFrameMs,
                EndToEndDurableCommitMs,
                RetryCount);
        }
    }

    /// <summary>
    /// Snapshot agregat status dan counter diagnostik AsyncDiscoveryDispatcher (thread-safe).
    /// </summary>
    public readonly struct AsyncDiscoveryMetricsSnapshot
    {
        public readonly long TotalEnqueued;
        public readonly long TotalCompleted;
        public readonly long TotalRejectedQueueFull;
        public readonly long TotalRejectedInteractiveInFlight;
        public readonly long TotalDeduplicated;
        public readonly long TotalStoreBusyRetries;
        public readonly long TotalDrainTimeouts;
        public readonly long TotalCancelledQueuedOnShutdown;
        public readonly int CurrentQueueDepth;
        public readonly int PendingInteractiveCount;
        public readonly bool IsWorkerAlive;
        public readonly bool IsWorkerBusy;

        public AsyncDiscoveryMetricsSnapshot(
            long totalEnqueued,
            long totalCompleted,
            long totalRejectedQueueFull,
            long totalRejectedInteractiveInFlight,
            long totalDeduplicated,
            long totalStoreBusyRetries,
            long totalDrainTimeouts,
            int currentQueueDepth,
            int pendingInteractiveCount,
            bool isWorkerAlive,
            bool isWorkerBusy,
            long totalCancelledQueuedOnShutdown = 0)
        {
            TotalEnqueued = totalEnqueued;
            TotalCompleted = totalCompleted;
            TotalRejectedQueueFull = totalRejectedQueueFull;
            TotalRejectedInteractiveInFlight = totalRejectedInteractiveInFlight;
            TotalDeduplicated = totalDeduplicated;
            TotalStoreBusyRetries = totalStoreBusyRetries;
            TotalDrainTimeouts = totalDrainTimeouts;
            TotalCancelledQueuedOnShutdown = totalCancelledQueuedOnShutdown;
            CurrentQueueDepth = currentQueueDepth;
            PendingInteractiveCount = pendingInteractiveCount;
            IsWorkerAlive = isWorkerAlive;
            IsWorkerBusy = isWorkerBusy;
        }
    }

    /// <summary>
    /// Hasil eksplisit FlushAndDrain. Timeout tidak pernah dianggap sukses.
    /// </summary>
    public readonly struct AsyncDrainResult
    {
        public readonly bool Succeeded;
        public readonly bool TimedOut;
        public readonly int RemainingQueueCount;
        public readonly bool WorkerStillBusy;
        public readonly double ElapsedMs;

        public AsyncDrainResult(
            bool succeeded,
            bool timedOut,
            int remainingQueueCount,
            bool workerStillBusy,
            double elapsedMs)
        {
            Succeeded = succeeded;
            TimedOut = timedOut;
            RemainingQueueCount = remainingQueueCount;
            WorkerStillBusy = workerStillBusy;
            ElapsedMs = elapsedMs;
        }
    }

    /// <summary>
    /// DTO permintaan immutable yang dikirim dari main thread ke background worker.
    /// Seluruh field berupa nilai primitif / string immutable.
    /// </summary>
    public sealed class AsyncDiscoveryRequest
    {
        public long RequestId { get; }
        public long SessionEpoch { get; }
        public AsyncDiscoveryOperation Operation { get; }
        public string WorldId { get; }
        public string PlayerId { get; }
        public string DisplayName { get; }
        public int? ExpectedRevision { get; }
        public ProofDirection ProofDirection { get; }
        public long EnqueueTimestampTicks { get; }
        public double EnqueueDurationMs { get; }
        public PaperBoatSeal PaperBoatSeal { get; }
        public double SouthPhaseSeconds { get; }

        public bool IsInteractiveSubmission =>
            Operation == AsyncDiscoveryOperation.SubmitNorthReport
            || Operation == AsyncDiscoveryOperation.SubmitSouthVerification
            || Operation == AsyncDiscoveryOperation.PickupRope
            || Operation == AsyncDiscoveryOperation.InstallRope
            || Operation == AsyncDiscoveryOperation.InspectPaperBoats
            || Operation == AsyncDiscoveryOperation.LaunchPaperBoat;

        public AsyncDiscoveryRequest(
            long requestId,
            long sessionEpoch,
            AsyncDiscoveryOperation operation,
            string worldId,
            string playerId,
            string displayName,
            int? expectedRevision,
            ProofDirection proofDirection,
            long enqueueTimestampTicks,
            double enqueueDurationMs,
            PaperBoatSeal paperBoatSeal = PaperBoatSeal.None,
            double southPhaseSeconds = 0.0)
        {
            RequestId = requestId;
            SessionEpoch = sessionEpoch;
            Operation = operation;
            WorldId = worldId ?? string.Empty;
            PlayerId = playerId ?? string.Empty;
            DisplayName = displayName ?? string.Empty;
            ExpectedRevision = expectedRevision;
            ProofDirection = proofDirection;
            EnqueueTimestampTicks = enqueueTimestampTicks;
            EnqueueDurationMs = enqueueDurationMs;
            PaperBoatSeal = paperBoatSeal;
            SouthPhaseSeconds = southPhaseSeconds;
        }
    }

    /// <summary>
    /// DTO hasil completion thread-safe berisi deep-copy snapshot WorldState dan PlayerState.
    /// Tidak menyimpan referensi mutable ke objek internal store atau UnityEngine.Object.
    /// </summary>
    public readonly struct AsyncDiscoveryCompletion
    {
        public readonly long RequestId;
        public readonly long SessionEpoch;
        public readonly AsyncDiscoveryOperation Operation;
        public readonly string WorldId;
        public readonly string PlayerId;
        public readonly ProofDirection ProofDirection;
        public readonly int? ExpectedRevision;
        public readonly bool HasPersonalProofResult;
        public readonly PersonalProofResult PersonalProofResult;
        public readonly bool HasBoardSubmissionResult;
        public readonly BoardSubmissionResult BoardSubmissionResult;
        public readonly bool HasReconcileResult;
        public readonly PlayerState ReconciledPlayerSnapshot;
        public readonly StoreOperationStatus ReconcileStatus;
        public readonly int RetryCount;
        public readonly int WorkerThreadId;
        public readonly string WorkerExceptionMessage;
        public readonly bool IsCancelled;
        public readonly AsyncDiscoveryOperationMetrics Metrics;

        public AsyncDiscoveryCompletion(
            long requestId,
            long sessionEpoch,
            AsyncDiscoveryOperation operation,
            string worldId,
            string playerId,
            ProofDirection proofDirection,
            int? expectedRevision,
            bool hasPersonalProofResult,
            PersonalProofResult personalProofResult,
            bool hasBoardSubmissionResult,
            BoardSubmissionResult boardSubmissionResult,
            bool hasReconcileResult,
            PlayerState reconciledPlayerSnapshot,
            StoreOperationStatus reconcileStatus,
            int retryCount,
            int workerThreadId,
            string workerExceptionMessage,
            AsyncDiscoveryOperationMetrics metrics,
            bool isCancelled = false)
        {
            RequestId = requestId;
            SessionEpoch = sessionEpoch;
            Operation = operation;
            WorldId = worldId ?? string.Empty;
            PlayerId = playerId ?? string.Empty;
            ProofDirection = proofDirection;
            ExpectedRevision = expectedRevision;
            HasPersonalProofResult = hasPersonalProofResult;
            PersonalProofResult = personalProofResult;
            HasBoardSubmissionResult = hasBoardSubmissionResult;
            BoardSubmissionResult = boardSubmissionResult;
            HasReconcileResult = hasReconcileResult;
            ReconciledPlayerSnapshot = reconciledPlayerSnapshot;
            ReconcileStatus = reconcileStatus;
            RetryCount = retryCount;
            WorkerThreadId = workerThreadId;
            WorkerExceptionMessage = workerExceptionMessage ?? string.Empty;
            IsCancelled = isCancelled;
            Metrics = metrics;
        }
    }

    /// <summary>
    /// Dedicated single-worker async persistence dispatcher (P2A.4-C3-A).
    /// - Satu background worker thread tunggal (mencegah double worker &amp; thread leak).
    /// - Bounded FIFO queue (default kapasitas 16) dengan non-blocking enqueue.
    /// - Maksimal 1 interactive submission pending (queued atau in-flight).
    /// - Deduplikasi personal proof per (SessionEpoch, WorldId, PlayerId, Direction).
    /// - Retry StoreBusy khusus di worker thread (default 25 ms + 50 ms); tidak pernah retry CAS rejection atau commit yang sudah berhasil.
    /// - Tidak mengakses GameObject, Transform, HUD, Debug.Log, atau API main-thread Unity apa pun.
    /// - Mempertahankan penuh jalur transaksi C1 (ExecuteWorldTransaction, OS lock, CAS, world-first, durability, fault hooks).
    /// </summary>
    public sealed class AsyncDiscoveryDispatcher : IDisposable
    {
        public const int DefaultQueueCapacity = 16;
        public const int DefaultDrainTimeoutMs = 2500;
        public const int MaxPendingInteractiveSubmissions = 1;
        public static readonly int[] DefaultStoreBusyRetryDelaysMs = { 25, 50 };

        private static readonly double TicksToMs = 1000.0 / Stopwatch.Frequency;

        // Process-level ownership guard berbasis canonical EnvironmentRootDirectory:
        // menjamin tidak pernah ada dua worker aktif bersamaan untuk direktori penyimpanan yang sama.
        private static readonly object OwnershipLock = new object();
        private static readonly Dictionary<string, AsyncDiscoveryDispatcher> ActiveDirectoryOwners =
            new Dictionary<string, AsyncDiscoveryDispatcher>(StringComparer.OrdinalIgnoreCase);
        private static int activeWorkerCount;

        public static int ActiveWorkerCount => Volatile.Read(ref activeWorkerCount);

        public static string ResolveCanonicalDirectory(IWorldStateStore store)
        {
            if (store is IPersistentWorldStateStore persistentStore &&
                !string.IsNullOrWhiteSpace(persistentStore.EnvironmentRootDirectory))
            {
                return NormalizeCanonicalDirectory(persistentStore.EnvironmentRootDirectory);
            }
            return string.Empty;
        }

        public static string NormalizeCanonicalDirectory(string rawPath)
        {
            if (string.IsNullOrWhiteSpace(rawPath))
                return string.Empty;

            string full = Path.GetFullPath(rawPath.Trim());
            return full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }

        public static bool IsDirectoryOwned(string directoryPath)
        {
            string key = NormalizeCanonicalDirectory(directoryPath);
            if (string.IsNullOrEmpty(key))
                return false;

            lock (OwnershipLock)
            {
                return ActiveDirectoryOwners.TryGetValue(key, out AsyncDiscoveryDispatcher owner)
                    && owner != null
                    && owner.IsWorkerAlive;
            }
        }

        private readonly struct ProofDedupKey : IEquatable<ProofDedupKey>
        {
            public readonly long SessionEpoch;
            public readonly string WorldId;
            public readonly string PlayerId;
            public readonly ProofDirection Direction;

            public ProofDedupKey(long sessionEpoch, string worldId, string playerId, ProofDirection direction)
            {
                SessionEpoch = sessionEpoch;
                WorldId = worldId ?? string.Empty;
                PlayerId = playerId ?? string.Empty;
                Direction = direction;
            }

            public bool Equals(ProofDedupKey other)
            {
                return SessionEpoch == other.SessionEpoch
                    && Direction == other.Direction
                    && string.Equals(WorldId, other.WorldId, StringComparison.Ordinal)
                    && string.Equals(PlayerId, other.PlayerId, StringComparison.Ordinal);
            }

            public override bool Equals(object obj) => obj is ProofDedupKey other && Equals(other);

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = 17;
                    hash = (hash * 31) + SessionEpoch.GetHashCode();
                    hash = (hash * 31) + (int)Direction;
                    hash = (hash * 31) + StringComparer.Ordinal.GetHashCode(WorldId);
                    hash = (hash * 31) + StringComparer.Ordinal.GetHashCode(PlayerId);
                    return hash;
                }
            }
        }

        private readonly DiscoveryService discoveryService;
        private readonly string canonicalOwnedDirectory;
        private readonly int queueCapacity;
        private readonly int disposeDrainTimeoutMs;
        private readonly int[] storeBusyRetryDelaysMs;
        private readonly Action<AsyncDiscoveryRequest> workerBeforeExecuteHookForTest;

        private readonly object queueLock = new object();
        private readonly Queue<AsyncDiscoveryRequest> requestQueue;
        private readonly HashSet<ProofDedupKey> pendingProofKeys = new HashSet<ProofDedupKey>();
        private readonly object resultLock = new object();
        private readonly Queue<AsyncDiscoveryCompletion> resultQueue = new Queue<AsyncDiscoveryCompletion>(DefaultQueueCapacity);

        private readonly Thread workerThread;
        private int workerStartedFlag;
        private int disposedFlag;
        private int ownershipReleasedFlag;
        private bool rejectingNewRequests;
        private bool stopRequested;
        private bool workerBusy;
        private bool workerInCriticalCommit;
        private bool shutdownFinalized;
        private long gracefulShutdownDeadlineTicks;
        private AsyncDrainResult lastShutdownResult;
        private int pendingInteractiveCount;

        private long nextRequestId;
        private long sessionEpoch = 1;

        private long totalEnqueued;
        private long totalCompleted;
        private long totalRejectedQueueFull;
        private long totalRejectedInteractiveInFlight;
        private long totalDeduplicated;
        private long totalStoreBusyRetries;
        private long totalDrainTimeouts;
        private long totalCancelledQueuedOnShutdown;

        public string CanonicalOwnedDirectory => canonicalOwnedDirectory;
        public int QueueCapacity => queueCapacity;
        public long CurrentSessionEpoch => Interlocked.Read(ref sessionEpoch);
        public bool IsDisposed => Volatile.Read(ref disposedFlag) != 0;
        public bool IsAcceptingNewRequests
        {
            get
            {
                lock (queueLock)
                    return !rejectingNewRequests && !stopRequested && Volatile.Read(ref disposedFlag) == 0;
            }
        }
        public bool IsWorkerAlive => workerThread != null && workerThread.IsAlive;
        public int WorkerManagedThreadId => workerThread != null ? workerThread.ManagedThreadId : -1;

        public bool IsWorkerBusy
        {
            get
            {
                lock (queueLock)
                    return workerBusy;
            }
        }

        public bool IsWorkerInCriticalCommit
        {
            get
            {
                lock (queueLock)
                    return workerInCriticalCommit;
            }
        }

        public int PendingQueueCount
        {
            get
            {
                lock (queueLock)
                    return requestQueue.Count;
            }
        }

        public int PendingResultCount
        {
            get
            {
                lock (resultLock)
                    return resultQueue.Count;
            }
        }

        public AsyncDiscoveryDispatcher(
            DiscoveryService discoveryService,
            int queueCapacity = DefaultQueueCapacity,
            int disposeDrainTimeoutMs = DefaultDrainTimeoutMs,
            int[] storeBusyRetryDelaysMs = null,
            Action<AsyncDiscoveryRequest> workerBeforeExecuteHookForTest = null)
        {
            this.discoveryService = discoveryService ?? throw new ArgumentNullException(nameof(discoveryService));
            if (queueCapacity < 1)
                throw new ArgumentOutOfRangeException(nameof(queueCapacity), "Queue capacity must be >= 1.");
            if (disposeDrainTimeoutMs < 1)
                throw new ArgumentOutOfRangeException(nameof(disposeDrainTimeoutMs), "Drain timeout must be >= 1 ms.");

            this.queueCapacity = queueCapacity;
            this.disposeDrainTimeoutMs = disposeDrainTimeoutMs;
            this.workerBeforeExecuteHookForTest = workerBeforeExecuteHookForTest;

            if (storeBusyRetryDelaysMs == null)
            {
                this.storeBusyRetryDelaysMs = (int[])DefaultStoreBusyRetryDelaysMs.Clone();
            }
            else
            {
                this.storeBusyRetryDelaysMs = new int[storeBusyRetryDelaysMs.Length];
                for (int i = 0; i < storeBusyRetryDelaysMs.Length; i++)
                    this.storeBusyRetryDelaysMs[i] = storeBusyRetryDelaysMs[i] < 0 ? 0 : storeBusyRetryDelaysMs[i];
            }

            requestQueue = new Queue<AsyncDiscoveryRequest>(queueCapacity);
            canonicalOwnedDirectory = ResolveCanonicalDirectory(this.discoveryService.Store);

            // Process-level ownership guard: cegah worker kedua untuk canonical EnvironmentRootDirectory yang sama
            // selama worker lama masih hidup.
            if (!string.IsNullOrEmpty(canonicalOwnedDirectory))
            {
                lock (OwnershipLock)
                {
                    if (ActiveDirectoryOwners.TryGetValue(canonicalOwnedDirectory, out AsyncDiscoveryDispatcher existing) &&
                        existing != null &&
                        existing.IsWorkerAlive)
                    {
                        throw new InvalidOperationException(
                            "AsyncDiscoveryDispatcher ownership conflict: an active worker already owns canonical directory '" +
                            canonicalOwnedDirectory + "'.");
                    }

                    ActiveDirectoryOwners[canonicalOwnedDirectory] = this;
                }
            }

            // Cegah double worker secara deterministik
            if (Interlocked.Exchange(ref workerStartedFlag, 1) == 0)
            {
                Interlocked.Increment(ref activeWorkerCount);
                workerThread = new Thread(WorkerLoop)
                {
                    IsBackground = true,
                    Name = "Raveldis.AsyncDiscoveryWorker"
                };
                try
                {
                    workerThread.Start();
                }
                catch
                {
                    Interlocked.Decrement(ref activeWorkerCount);
                    ReleaseDirectoryOwnership();
                    throw;
                }
            }
        }

        public long AdvanceSessionEpoch()
        {
            return Interlocked.Increment(ref sessionEpoch);
        }

        public AsyncDispatchEnqueueResult EnqueueRecordPersonalProof(
            string worldId,
            string playerId,
            ProofDirection direction,
            string displayName = null,
            long? sessionEpochOverride = null)
        {
            return EnqueueInternal(
                AsyncDiscoveryOperation.RecordPersonalProof,
                worldId,
                playerId,
                displayName,
                expectedRevision: null,
                proofDirection: direction,
                sessionEpochOverride: sessionEpochOverride);
        }

        public AsyncDispatchEnqueueResult EnqueueSubmitNorthReport(
            string worldId,
            string playerId,
            string displayName = null,
            int? expectedRevision = null,
            long? sessionEpochOverride = null)
        {
            return EnqueueInternal(
                AsyncDiscoveryOperation.SubmitNorthReport,
                worldId,
                playerId,
                displayName,
                expectedRevision: expectedRevision,
                proofDirection: ProofDirection.North,
                sessionEpochOverride: sessionEpochOverride);
        }

        public AsyncDispatchEnqueueResult EnqueueSubmitSouthVerification(
            string worldId,
            string playerId,
            string displayName = null,
            int? expectedRevision = null,
            long? sessionEpochOverride = null)
        {
            return EnqueueInternal(
                AsyncDiscoveryOperation.SubmitSouthVerification,
                worldId,
                playerId,
                displayName,
                expectedRevision: expectedRevision,
                proofDirection: ProofDirection.South,
                sessionEpochOverride: sessionEpochOverride);
        }

        public AsyncDispatchEnqueueResult EnqueuePickupRope(
            string worldId,
            string playerId,
            string displayName = null,
            long? sessionEpochOverride = null)
        {
            return EnqueueInternal(
                AsyncDiscoveryOperation.PickupRope,
                worldId,
                playerId,
                displayName,
                expectedRevision: null,
                proofDirection: ProofDirection.North,
                sessionEpochOverride: sessionEpochOverride);
        }

        public AsyncDispatchEnqueueResult EnqueueInstallRope(
            string worldId,
            string playerId,
            string displayName = null,
            int? expectedRevision = null,
            long? sessionEpochOverride = null)
        {
            return EnqueueInternal(
                AsyncDiscoveryOperation.InstallRope,
                worldId,
                playerId,
                displayName,
                expectedRevision: expectedRevision,
                proofDirection: ProofDirection.South,
                sessionEpochOverride: sessionEpochOverride);
        }

        public AsyncDispatchEnqueueResult EnqueueReconcilePlayerWithWorld(
            string worldId,
            string playerId,
            long? sessionEpochOverride = null)
        {
            return EnqueueInternal(
                AsyncDiscoveryOperation.ReconcilePlayerWithWorld,
                worldId,
                playerId,
                displayName: null,
                expectedRevision: null,
                proofDirection: ProofDirection.North,
                sessionEpochOverride: sessionEpochOverride);
        }

        public AsyncDispatchEnqueueResult EnqueueInspectPaperBoats(
            string worldId,
            string playerId,
            string displayName = null,
            long? sessionEpochOverride = null)
        {
            return EnqueueInternal(
                AsyncDiscoveryOperation.InspectPaperBoats,
                worldId,
                playerId,
                displayName: displayName,
                expectedRevision: null,
                proofDirection: ProofDirection.North,
                sessionEpochOverride: sessionEpochOverride);
        }

        public AsyncDispatchEnqueueResult EnqueueLaunchPaperBoat(
            string worldId,
            string playerId,
            PaperBoatSeal seal,
            double southPhaseSeconds,
            string displayName = null,
            int? expectedRevision = null,
            long? sessionEpochOverride = null)
        {
            return EnqueueInternal(
                AsyncDiscoveryOperation.LaunchPaperBoat,
                worldId,
                playerId,
                displayName: displayName,
                expectedRevision: expectedRevision,
                proofDirection: ProofDirection.South,
                sessionEpochOverride: sessionEpochOverride,
                paperBoatSeal: seal,
                southPhaseSeconds: southPhaseSeconds);
        }

        private AsyncDispatchEnqueueResult EnqueueInternal(
            AsyncDiscoveryOperation operation,
            string worldId,
            string playerId,
            string displayName,
            int? expectedRevision,
            ProofDirection proofDirection,
            long? sessionEpochOverride,
            PaperBoatSeal paperBoatSeal = PaperBoatSeal.None,
            double southPhaseSeconds = 0.0)
        {
            long startTicks = Stopwatch.GetTimestamp();
            long epoch = sessionEpochOverride ?? Interlocked.Read(ref sessionEpoch);

            string safeWorldId = DiscoveryService.SanitizeIdentifier(worldId);
            string safePlayerId = DiscoveryService.SanitizeIdentifier(playerId);
            if (string.IsNullOrEmpty(safeWorldId) || string.IsNullOrEmpty(safePlayerId))
            {
                double invalidMs = ElapsedMsSince(startTicks);
                return new AsyncDispatchEnqueueResult(AsyncEnqueueStatus.RejectedInvalidArgument, 0, epoch, invalidMs, PendingQueueCount);
            }

            if (operation == AsyncDiscoveryOperation.LaunchPaperBoat)
            {
                if (!PaperBoatSeals.IsValid(paperBoatSeal) ||
                    double.IsNaN(southPhaseSeconds) ||
                    double.IsInfinity(southPhaseSeconds) ||
                    southPhaseSeconds < 0.0)
                {
                    double invalidMs = ElapsedMsSince(startTicks);
                    return new AsyncDispatchEnqueueResult(AsyncEnqueueStatus.RejectedInvalidArgument, 0, epoch, invalidMs, PendingQueueCount);
                }
            }

            string immutableDisplayName = string.IsNullOrWhiteSpace(displayName)
                ? string.Empty
                : DiscoveryService.SanitizeDisplayName(displayName);

            bool isInteractive = operation == AsyncDiscoveryOperation.SubmitNorthReport
                || operation == AsyncDiscoveryOperation.SubmitSouthVerification
                || operation == AsyncDiscoveryOperation.PickupRope
                || operation == AsyncDiscoveryOperation.InstallRope
                || operation == AsyncDiscoveryOperation.InspectPaperBoats
                || operation == AsyncDiscoveryOperation.LaunchPaperBoat;

            lock (queueLock)
            {
                if (rejectingNewRequests || stopRequested || Volatile.Read(ref disposedFlag) != 0)
                {
                    double disposedMs = ElapsedMsSince(startTicks);
                    return new AsyncDispatchEnqueueResult(AsyncEnqueueStatus.RejectedDisposed, 0, epoch, disposedMs, requestQueue.Count);
                }

                if (operation == AsyncDiscoveryOperation.RecordPersonalProof)
                {
                    var dedupKey = new ProofDedupKey(epoch, safeWorldId, safePlayerId, proofDirection);
                    if (pendingProofKeys.Contains(dedupKey))
                    {
                        Interlocked.Increment(ref totalDeduplicated);
                        double dedupMs = ElapsedMsSince(startTicks);
                        return new AsyncDispatchEnqueueResult(AsyncEnqueueStatus.Deduplicated, 0, epoch, dedupMs, requestQueue.Count);
                    }

                    if (requestQueue.Count >= queueCapacity)
                    {
                        Interlocked.Increment(ref totalRejectedQueueFull);
                        double fullMs = ElapsedMsSince(startTicks);
                        return new AsyncDispatchEnqueueResult(AsyncEnqueueStatus.RejectedQueueFull, 0, epoch, fullMs, requestQueue.Count);
                    }

                    pendingProofKeys.Add(dedupKey);
                }
                else
                {
                    if (isInteractive && pendingInteractiveCount >= MaxPendingInteractiveSubmissions)
                    {
                        Interlocked.Increment(ref totalRejectedInteractiveInFlight);
                        double inflightMs = ElapsedMsSince(startTicks);
                        return new AsyncDispatchEnqueueResult(AsyncEnqueueStatus.RejectedInteractiveInFlight, 0, epoch, inflightMs, requestQueue.Count);
                    }

                    if (requestQueue.Count >= queueCapacity)
                    {
                        Interlocked.Increment(ref totalRejectedQueueFull);
                        double fullMs = ElapsedMsSince(startTicks);
                        return new AsyncDispatchEnqueueResult(AsyncEnqueueStatus.RejectedQueueFull, 0, epoch, fullMs, requestQueue.Count);
                    }

                    if (isInteractive)
                        pendingInteractiveCount++;
                }

                long reqId = Interlocked.Increment(ref nextRequestId);
                double enqueueMs = ElapsedMsSince(startTicks);
                var req = new AsyncDiscoveryRequest(
                    requestId: reqId,
                    sessionEpoch: epoch,
                    operation: operation,
                    worldId: safeWorldId,
                    playerId: safePlayerId,
                    displayName: immutableDisplayName,
                    expectedRevision: expectedRevision,
                    proofDirection: proofDirection,
                    enqueueTimestampTicks: startTicks,
                    enqueueDurationMs: enqueueMs,
                    paperBoatSeal: paperBoatSeal,
                    southPhaseSeconds: southPhaseSeconds);

                requestQueue.Enqueue(req);
                Interlocked.Increment(ref totalEnqueued);
                Monitor.Pulse(queueLock);
                return new AsyncDispatchEnqueueResult(AsyncEnqueueStatus.Enqueued, reqId, epoch, enqueueMs, requestQueue.Count);
            }
        }

        /// <summary>
        /// Mengambil satu hasil completion dari thread-safe result queue tanpa memblokir main thread.
        /// </summary>
        public bool TryDequeueCompletion(out AsyncDiscoveryCompletion completion)
        {
            lock (resultLock)
            {
                if (resultQueue.Count > 0)
                {
                    completion = resultQueue.Dequeue();
                    return true;
                }
            }

            completion = default;
            return false;
        }

        /// <summary>
        /// Menguras hasil completion yang sudah tersedia ke list tujuan tanpa memblokir main thread.
        /// </summary>
        public int DrainCompletedResults(List<AsyncDiscoveryCompletion> destination, int maxItems = int.MaxValue)
        {
            if (destination == null)
                throw new ArgumentNullException(nameof(destination));

            int count = 0;
            lock (resultLock)
            {
                while (resultQueue.Count > 0 && count < maxItems)
                {
                    destination.Add(resultQueue.Dequeue());
                    count++;
                }
            }

            return count;
        }

        /// <summary>
        /// Menunggu hingga seluruh antrean dan transaksi aktif pada worker selesai hingga batas timeoutMs (default 2500 ms).
        /// Tidak pernah membatalkan commit kritis yang sedang berjalan. Timeout mengembalikan Succeeded = false, TimedOut = true.
        /// </summary>
        public AsyncDrainResult FlushAndDrain(int timeoutMs = DefaultDrainTimeoutMs, bool advanceSessionEpoch = false)
        {
            if (timeoutMs < 0)
                timeoutMs = 0;

            if (advanceSessionEpoch)
                AdvanceSessionEpoch();

            long startTicks = Stopwatch.GetTimestamp();
            lock (queueLock)
            {
                while (requestQueue.Count > 0 || workerBusy)
                {
                    double elapsedMs = ElapsedMsSince(startTicks);
                    int remainingMs = timeoutMs - (int)elapsedMs;
                    if (remainingMs <= 0)
                    {
                        Interlocked.Increment(ref totalDrainTimeouts);
                        return new AsyncDrainResult(
                            succeeded: false,
                            timedOut: true,
                            remainingQueueCount: requestQueue.Count,
                            workerStillBusy: workerBusy,
                            elapsedMs: ElapsedMsSince(startTicks));
                    }

                    Monitor.Wait(queueLock, remainingMs);
                }

                return new AsyncDrainResult(
                    succeeded: true,
                    timedOut: false,
                    remainingQueueCount: 0,
                    workerStillBusy: false,
                    elapsedMs: ElapsedMsSince(startTicks));
            }
        }

        public AsyncDiscoveryMetricsSnapshot GetMetricsSnapshot()
        {
            int depth;
            int interactive;
            bool busy;
            lock (queueLock)
            {
                depth = requestQueue.Count;
                interactive = pendingInteractiveCount;
                busy = workerBusy;
            }

            return new AsyncDiscoveryMetricsSnapshot(
                totalEnqueued: Interlocked.Read(ref totalEnqueued),
                totalCompleted: Interlocked.Read(ref totalCompleted),
                totalRejectedQueueFull: Interlocked.Read(ref totalRejectedQueueFull),
                totalRejectedInteractiveInFlight: Interlocked.Read(ref totalRejectedInteractiveInFlight),
                totalDeduplicated: Interlocked.Read(ref totalDeduplicated),
                totalStoreBusyRetries: Interlocked.Read(ref totalStoreBusyRetries),
                totalDrainTimeouts: Interlocked.Read(ref totalDrainTimeouts),
                currentQueueDepth: depth,
                pendingInteractiveCount: interactive,
                isWorkerAlive: IsWorkerAlive,
                isWorkerBusy: busy,
                totalCancelledQueuedOnShutdown: Interlocked.Read(ref totalCancelledQueuedOnShutdown));
        }

        /// <summary>
        /// Penutupan graceful (P2A.4-C3.1):
        /// 1. Menghentikan penerimaan request baru secara atomik sebelum drain dimulai.
        /// 2. Menyelesaikan seluruh antrean FIFO yang sudah diterima beserta transaksi in-flight dalam satu deadline bersama (maks 2500 ms).
        /// 3. Tidak pernah membatalkan atau menginterupsi transaksi kritis yang sedang berjalan.
        /// 4. Jika deadline bersama terlewati, membatalkan secara eksplisit hanya item antrean yang belum dieksekusi,
        ///    mengembalikan status timeout eksplisit (Succeeded = false, TimedOut = true), dan mempertahankan ownership
        ///    sampai worker benar-benar berhenti.
        /// 5. Idempoten dan bebas deadlock saat dipanggil berulang (mis. OnApplicationQuit -&gt; OnDestroy).
        /// </summary>
        public AsyncDrainResult GracefulShutdown(int? timeoutMsOverride = null, long? sharedDeadlineTicks = null)
        {
            int timeoutMs = timeoutMsOverride ?? disposeDrainTimeoutMs;
            if (timeoutMs < 0)
                timeoutMs = 0;

            long startTicks = Stopwatch.GetTimestamp();
            long deadlineTicks;
            bool drainedCleanly;
            List<AsyncDiscoveryRequest> cancelledAfterTimeout = null;

            lock (queueLock)
            {
                rejectingNewRequests = true;

                if (shutdownFinalized && !IsWorkerAlive && !workerBusy && requestQueue.Count == 0)
                {
                    ReleaseDirectoryOwnership();
                    return new AsyncDrainResult(
                        succeeded: true,
                        timedOut: false,
                        remainingQueueCount: 0,
                        workerStillBusy: false,
                        elapsedMs: ElapsedMsSince(startTicks));
                }

                if (sharedDeadlineTicks.HasValue && sharedDeadlineTicks.Value > 0)
                {
                    if (gracefulShutdownDeadlineTicks == 0 || sharedDeadlineTicks.Value < gracefulShutdownDeadlineTicks)
                        gracefulShutdownDeadlineTicks = sharedDeadlineTicks.Value;
                }
                else if (gracefulShutdownDeadlineTicks == 0)
                {
                    gracefulShutdownDeadlineTicks = startTicks + (long)(timeoutMs / TicksToMs);
                }

                deadlineTicks = gracefulShutdownDeadlineTicks;

                while (requestQueue.Count > 0 || workerBusy)
                {
                    long remTicks = deadlineTicks - Stopwatch.GetTimestamp();
                    if (remTicks <= 0)
                        break;

                    int remMs = (int)Math.Ceiling(remTicks * TicksToMs);
                    if (remMs <= 0)
                        break;

                    Monitor.Wait(queueLock, remMs);
                }

                drainedCleanly = requestQueue.Count == 0 && !workerBusy;
                stopRequested = true;
                Volatile.Write(ref disposedFlag, 1);

                if (!drainedCleanly && requestQueue.Count > 0)
                    cancelledAfterTimeout = DequeueAndCancelPendingLocked();

                Monitor.PulseAll(queueLock);
            }

            PublishCancelledCompletions(cancelledAfterTimeout);

            bool joined = true;
            if (workerThread != null && workerThread.IsAlive && Thread.CurrentThread != workerThread)
            {
                long remTicks = deadlineTicks - Stopwatch.GetTimestamp();
                int joinMs = remTicks > 0 ? (int)Math.Ceiling(remTicks * TicksToMs) : 0;
                if (drainedCleanly && joinMs <= 0)
                    joinMs = 5;

                joined = workerThread.Join(joinMs);
            }

            if (!IsWorkerAlive)
                ReleaseDirectoryOwnership();

            bool stillBusy;
            int remQueue;
            lock (queueLock)
            {
                stillBusy = workerBusy;
                remQueue = requestQueue.Count;
            }

            bool ok = drainedCleanly && joined && !IsWorkerAlive && !stillBusy && remQueue == 0;
            if (!ok)
                Interlocked.Increment(ref totalDrainTimeouts);

            int reportedRemaining = remQueue + (cancelledAfterTimeout != null ? cancelledAfterTimeout.Count : 0);
            var result = new AsyncDrainResult(
                succeeded: ok,
                timedOut: !ok,
                remainingQueueCount: reportedRemaining,
                workerStillBusy: stillBusy || IsWorkerAlive,
                elapsedMs: ElapsedMsSince(startTicks));

            lock (queueLock)
            {
                lastShutdownResult = result;
                if (ok)
                    shutdownFinalized = true;
            }

            return result;
        }

        /// <summary>
        /// Penutupan terstruktur segera: membatalkan secara eksplisit seluruh request yang belum dieksekusi di antrean,
        /// membiarkan transaksi kritis yang sedang in-flight pada worker selesai penuh tanpa pembatalan paksa,
        /// lalu menunggu worker berhenti hingga timeoutMs.
        /// </summary>
        public AsyncDrainResult Shutdown(int? timeoutMsOverride = null)
        {
            int timeoutMs = timeoutMsOverride ?? disposeDrainTimeoutMs;
            if (timeoutMs < 0)
                timeoutMs = 0;

            long startTicks = Stopwatch.GetTimestamp();
            Volatile.Write(ref disposedFlag, 1);

            List<AsyncDiscoveryRequest> cancelledRequests;
            lock (queueLock)
            {
                rejectingNewRequests = true;
                stopRequested = true;
                cancelledRequests = DequeueAndCancelPendingLocked();
                Monitor.PulseAll(queueLock);
            }

            PublishCancelledCompletions(cancelledRequests);

            bool joined = true;
            if (workerThread != null && workerThread.IsAlive && Thread.CurrentThread != workerThread)
            {
                joined = workerThread.Join(timeoutMs);
                if (!joined)
                    Interlocked.Increment(ref totalDrainTimeouts);
            }

            if (!IsWorkerAlive)
                ReleaseDirectoryOwnership();

            bool stillBusy;
            int remQueue;
            lock (queueLock)
            {
                stillBusy = workerBusy;
                remQueue = requestQueue.Count;
            }

            bool ok = joined && !IsWorkerAlive && !stillBusy && remQueue == 0;
            var result = new AsyncDrainResult(
                succeeded: ok,
                timedOut: !ok,
                remainingQueueCount: remQueue,
                workerStillBusy: stillBusy || IsWorkerAlive,
                elapsedMs: ElapsedMsSince(startTicks));

            lock (queueLock)
            {
                lastShutdownResult = result;
                if (ok)
                    shutdownFinalized = true;
            }

            return result;
        }

        public void Dispose()
        {
            GracefulShutdown(disposeDrainTimeoutMs);
        }

        private List<AsyncDiscoveryRequest> DequeueAndCancelPendingLocked()
        {
            if (requestQueue.Count == 0)
                return null;

            var cancelled = new List<AsyncDiscoveryRequest>(requestQueue.Count);
            while (requestQueue.Count > 0)
            {
                AsyncDiscoveryRequest qReq = requestQueue.Dequeue();
                cancelled.Add(qReq);
                if (qReq.Operation == AsyncDiscoveryOperation.RecordPersonalProof)
                {
                    pendingProofKeys.Remove(new ProofDedupKey(qReq.SessionEpoch, qReq.WorldId, qReq.PlayerId, qReq.ProofDirection));
                }
                else if (qReq.IsInteractiveSubmission && pendingInteractiveCount > 0)
                {
                    pendingInteractiveCount--;
                }
            }

            return cancelled;
        }

        private void PublishCancelledCompletions(List<AsyncDiscoveryRequest> cancelledRequests)
        {
            if (cancelledRequests == null || cancelledRequests.Count == 0)
                return;

            int callerTid = Thread.CurrentThread.ManagedThreadId;
            lock (resultLock)
            {
                for (int i = 0; i < cancelledRequests.Count; i++)
                {
                    resultQueue.Enqueue(BuildCancelledCompletion(cancelledRequests[i], callerTid));
                    Interlocked.Increment(ref totalCancelledQueuedOnShutdown);
                }
            }
        }

        private void ReleaseDirectoryOwnership()
        {
            if (Interlocked.Exchange(ref ownershipReleasedFlag, 1) != 0)
                return;

            if (string.IsNullOrEmpty(canonicalOwnedDirectory))
                return;

            lock (OwnershipLock)
            {
                if (ActiveDirectoryOwners.TryGetValue(canonicalOwnedDirectory, out AsyncDiscoveryDispatcher current) &&
                    ReferenceEquals(current, this))
                {
                    ActiveDirectoryOwners.Remove(canonicalOwnedDirectory);
                }
            }
        }

        private static AsyncDiscoveryCompletion BuildCancelledCompletion(AsyncDiscoveryRequest req, int threadId)
        {
            double waitMs = ElapsedMsSince(req.EnqueueTimestampTicks);
            var metrics = new AsyncDiscoveryOperationMetrics(
                enqueueMs: req.EnqueueDurationMs,
                queueWaitMs: waitMs,
                workerTransactionMs: 0.0,
                completionApplyMs: 0.0,
                completionFrameMs: 0.0,
                triggerFrameMs: 0.0,
                endToEndDurableCommitMs: waitMs,
                retryCount: 0);

            bool hasProof = req.Operation == AsyncDiscoveryOperation.RecordPersonalProof;
            PersonalProofResult proofRes = hasProof
                ? new PersonalProofResult(DiscoveryOutcome.RejectedStoreFailure, req.ProofDirection, false, false, false, null)
                : default;

            bool hasBoard = req.IsInteractiveSubmission;
            BoardSubmissionResult boardRes = hasBoard
                ? new BoardSubmissionResult(
                    DiscoveryOutcome.RejectedStoreFailure,
                    succeeded: false,
                    mutatedWorld: false,
                    actionId: ResolveActionId(req.Operation),
                    routeStage: RouteStage.Unreported,
                    revision: req.ExpectedRevision ?? 0,
                    message: "Permintaan dibatalkan saat penutupan aplikasi.",
                    worldSnapshot: null,
                    playerSnapshot: null)
                : default;

            bool hasReconcile = req.Operation == AsyncDiscoveryOperation.ReconcilePlayerWithWorld;

            return new AsyncDiscoveryCompletion(
                requestId: req.RequestId,
                sessionEpoch: req.SessionEpoch,
                operation: req.Operation,
                worldId: req.WorldId,
                playerId: req.PlayerId,
                proofDirection: req.ProofDirection,
                expectedRevision: req.ExpectedRevision,
                hasPersonalProofResult: hasProof,
                personalProofResult: proofRes,
                hasBoardSubmissionResult: hasBoard,
                boardSubmissionResult: boardRes,
                hasReconcileResult: hasReconcile,
                reconciledPlayerSnapshot: null,
                reconcileStatus: StoreOperationStatus.IoError,
                retryCount: 0,
                workerThreadId: threadId,
                workerExceptionMessage: "CancelledOnShutdown",
                metrics: metrics,
                isCancelled: true);
        }

        private void WorkerLoop()
        {
            try
            {
                while (true)
                {
                    AsyncDiscoveryRequest req;
                    lock (queueLock)
                    {
                        while (requestQueue.Count == 0 && !stopRequested)
                            Monitor.Wait(queueLock);

                        if (stopRequested)
                        {
                            Monitor.PulseAll(queueLock);
                            return;
                        }

                        req = requestQueue.Dequeue();
                        workerBusy = true;
                    }

                    try
                    {
                        AsyncDiscoveryCompletion completion = ExecuteRequestOnWorker(req);
                        lock (resultLock)
                        {
                            resultQueue.Enqueue(completion);
                        }
                        Interlocked.Increment(ref totalCompleted);
                    }
                    finally
                    {
                        lock (queueLock)
                        {
                            workerInCriticalCommit = false;
                            workerBusy = false;

                            if (req.Operation == AsyncDiscoveryOperation.RecordPersonalProof)
                            {
                                var dedupKey = new ProofDedupKey(req.SessionEpoch, req.WorldId, req.PlayerId, req.ProofDirection);
                                pendingProofKeys.Remove(dedupKey);
                            }
                            else if (req.IsInteractiveSubmission)
                            {
                                if (pendingInteractiveCount > 0)
                                    pendingInteractiveCount--;
                            }

                            Monitor.PulseAll(queueLock);
                        }
                    }
                }
            }
            finally
            {
                ReleaseDirectoryOwnership();
                Interlocked.Decrement(ref activeWorkerCount);
            }
        }

        private AsyncDiscoveryCompletion ExecuteRequestOnWorker(AsyncDiscoveryRequest req)
        {
            long dequeueTicks = Stopwatch.GetTimestamp();
            double queueWaitMs = (dequeueTicks - req.EnqueueTimestampTicks) * TicksToMs;
            int currentWorkerThreadId = Thread.CurrentThread.ManagedThreadId;

            if (workerBeforeExecuteHookForTest != null)
            {
                try
                {
                    workerBeforeExecuteHookForTest(req);
                }
                catch
                {
                    // Hook uji tidak boleh menjatuhkan worker thread secara diam-diam.
                }
            }

            long txStartTicks = Stopwatch.GetTimestamp();
            int retryCount = 0;
            string workerExceptionMessage = string.Empty;

            bool hasProof = false;
            PersonalProofResult proofResult = default;
            bool hasBoard = false;
            BoardSubmissionResult boardResult = default;
            bool hasReconcile = false;
            PlayerState reconcilePlayer = null;
            StoreOperationStatus reconcileStatus = StoreOperationStatus.Ok;

            lock (queueLock)
                workerInCriticalCommit = true;

            try
            {
                int maxAttempts = 1 + storeBusyRetryDelaysMs.Length;
                for (int attempt = 0; attempt < maxAttempts; attempt++)
                {
                    bool shouldRetryStoreBusy = false;

                    switch (req.Operation)
                    {
                        case AsyncDiscoveryOperation.RecordPersonalProof:
                        {
                            hasProof = true;
                            PersonalProofResult raw = discoveryService.RecordPersonalProof(
                                req.WorldId,
                                req.PlayerId,
                                req.ProofDirection,
                                string.IsNullOrEmpty(req.DisplayName) ? null : req.DisplayName);

                            // Proof gagal tidak boleh pernah membawa flag/snapshot proof yang valid
                            if (raw.Outcome == DiscoveryOutcome.Success || raw.Outcome == DiscoveryOutcome.AlreadyRecorded)
                            {
                                proofResult = new PersonalProofResult(
                                    raw.Outcome,
                                    raw.Direction,
                                    raw.NewlyRecorded,
                                    raw.HasNorthProof,
                                    raw.HasSouthProof,
                                    raw.PlayerSnapshot != null ? raw.PlayerSnapshot.Clone() : null);
                            }
                            else
                            {
                                proofResult = new PersonalProofResult(
                                    raw.Outcome,
                                    raw.Direction,
                                    newlyRecorded: false,
                                    hasNorthProof: false,
                                    hasSouthProof: false,
                                    playerSnapshot: null);
                            }

                            shouldRetryStoreBusy = raw.Outcome == DiscoveryOutcome.RejectedStoreBusy;
                            break;
                        }

                        case AsyncDiscoveryOperation.SubmitNorthReport:
                        {
                            hasBoard = true;
                            BoardSubmissionResult raw = discoveryService.SubmitNorthReport(
                                req.WorldId,
                                req.PlayerId,
                                string.IsNullOrEmpty(req.DisplayName) ? null : req.DisplayName,
                                req.ExpectedRevision);
                            boardResult = CloneBoardResult(raw);
                            shouldRetryStoreBusy = IsRetryableStoreBusy(raw);
                            break;
                        }

                        case AsyncDiscoveryOperation.SubmitSouthVerification:
                        {
                            hasBoard = true;
                            BoardSubmissionResult raw = discoveryService.SubmitSouthVerification(
                                req.WorldId,
                                req.PlayerId,
                                string.IsNullOrEmpty(req.DisplayName) ? null : req.DisplayName,
                                req.ExpectedRevision);
                            boardResult = CloneBoardResult(raw);
                            shouldRetryStoreBusy = IsRetryableStoreBusy(raw);
                            break;
                        }

                        case AsyncDiscoveryOperation.PickupRope:
                        {
                            hasBoard = true;
                            BoardSubmissionResult raw = discoveryService.PickupRope(
                                req.WorldId,
                                req.PlayerId,
                                string.IsNullOrEmpty(req.DisplayName) ? null : req.DisplayName);
                            boardResult = CloneBoardResult(raw);
                            shouldRetryStoreBusy = IsRetryableStoreBusy(raw);
                            break;
                        }

                        case AsyncDiscoveryOperation.InstallRope:
                        {
                            hasBoard = true;
                            BoardSubmissionResult raw = discoveryService.InstallRope(
                                req.WorldId,
                                req.PlayerId,
                                string.IsNullOrEmpty(req.DisplayName) ? null : req.DisplayName,
                                req.ExpectedRevision);
                            boardResult = CloneBoardResult(raw);
                            shouldRetryStoreBusy = IsRetryableStoreBusy(raw);
                            break;
                        }

                        case AsyncDiscoveryOperation.ReconcilePlayerWithWorld:
                        {
                            hasReconcile = true;
                            PlayerState raw = discoveryService.ReconcilePlayerWithWorld(req.WorldId, req.PlayerId, out StoreOperationStatus st);
                            reconcileStatus = st;
                            reconcilePlayer = raw != null ? raw.Clone() : null;
                            shouldRetryStoreBusy = st == StoreOperationStatus.StoreBusy;
                            break;
                        }

                        case AsyncDiscoveryOperation.InspectPaperBoats:
                        {
                            hasBoard = true;
                            BoardSubmissionResult raw = discoveryService.InspectPaperBoats(
                                req.WorldId,
                                req.PlayerId,
                                string.IsNullOrEmpty(req.DisplayName) ? null : req.DisplayName);
                            boardResult = CloneBoardResult(raw);
                            shouldRetryStoreBusy = IsRetryableStoreBusy(raw);
                            break;
                        }

                        case AsyncDiscoveryOperation.LaunchPaperBoat:
                        {
                            hasBoard = true;
                            BoardSubmissionResult raw = discoveryService.LaunchPaperBoat(
                                req.WorldId,
                                req.PlayerId,
                                req.PaperBoatSeal,
                                req.SouthPhaseSeconds,
                                string.IsNullOrEmpty(req.DisplayName) ? null : req.DisplayName,
                                req.ExpectedRevision);
                            boardResult = CloneBoardResult(raw);
                            shouldRetryStoreBusy = IsRetryableStoreBusy(raw);
                            break;
                        }
                    }

                    if (!shouldRetryStoreBusy || attempt >= storeBusyRetryDelaysMs.Length)
                        break;

                    int delayMs = storeBusyRetryDelaysMs[attempt];
                    retryCount++;
                    Interlocked.Increment(ref totalStoreBusyRetries);
                    if (delayMs > 0)
                        Thread.Sleep(delayMs);
                }
            }
            catch (Exception ex)
            {
                workerExceptionMessage = ex.GetType().Name + ": " + ex.Message;
                if (req.Operation == AsyncDiscoveryOperation.RecordPersonalProof)
                {
                    hasProof = true;
                    proofResult = new PersonalProofResult(
                        DiscoveryOutcome.RejectedStoreFailure,
                        req.ProofDirection,
                        newlyRecorded: false,
                        hasNorthProof: false,
                        hasSouthProof: false,
                        playerSnapshot: null);
                }
                else if (req.IsInteractiveSubmission)
                {
                    hasBoard = true;
                    boardResult = new BoardSubmissionResult(
                        DiscoveryOutcome.RejectedStoreFailure,
                        succeeded: false,
                        mutatedWorld: false,
                        actionId: ResolveActionId(req.Operation),
                        routeStage: RouteStage.Unreported,
                        revision: req.ExpectedRevision ?? 0,
                        message: "Gagal menjalankan transaksi penyimpanan latar belakang.",
                        worldSnapshot: null,
                        playerSnapshot: null);
                }
                else
                {
                    hasReconcile = true;
                    reconcileStatus = StoreOperationStatus.IoError;
                    reconcilePlayer = null;
                }
            }

            long commitDoneTicks = Stopwatch.GetTimestamp();
            double workerTxMs = (commitDoneTicks - txStartTicks) * TicksToMs;
            double endToEndDurableMs = (commitDoneTicks - req.EnqueueTimestampTicks) * TicksToMs;

            var metrics = new AsyncDiscoveryOperationMetrics(
                enqueueMs: req.EnqueueDurationMs,
                queueWaitMs: queueWaitMs,
                workerTransactionMs: workerTxMs,
                completionApplyMs: 0.0,
                completionFrameMs: 0.0,
                triggerFrameMs: 0.0,
                endToEndDurableCommitMs: endToEndDurableMs,
                retryCount: retryCount);

            return new AsyncDiscoveryCompletion(
                requestId: req.RequestId,
                sessionEpoch: req.SessionEpoch,
                operation: req.Operation,
                worldId: req.WorldId,
                playerId: req.PlayerId,
                proofDirection: req.ProofDirection,
                expectedRevision: req.ExpectedRevision,
                hasPersonalProofResult: hasProof,
                personalProofResult: proofResult,
                hasBoardSubmissionResult: hasBoard,
                boardSubmissionResult: boardResult,
                hasReconcileResult: hasReconcile,
                reconciledPlayerSnapshot: reconcilePlayer,
                reconcileStatus: reconcileStatus,
                retryCount: retryCount,
                workerThreadId: currentWorkerThreadId,
                workerExceptionMessage: workerExceptionMessage,
                metrics: metrics);
        }

        private static bool IsRetryableStoreBusy(in BoardSubmissionResult res)
        {
            // Hanya retry StoreBusy; jangan pernah retry CAS rejection atau transaksi yang sudah commit!
            if (res.Succeeded || res.MutatedWorld)
                return false;
            return res.Outcome == DiscoveryOutcome.RejectedStoreBusy;
        }

        private static BoardSubmissionResult CloneBoardResult(in BoardSubmissionResult raw)
        {
            return new BoardSubmissionResult(
                outcome: raw.Outcome,
                succeeded: raw.Succeeded,
                mutatedWorld: raw.MutatedWorld,
                actionId: raw.ActionId,
                routeStage: raw.RouteStage,
                revision: raw.Revision,
                message: raw.Message,
                worldSnapshot: raw.WorldSnapshot != null ? raw.WorldSnapshot.Clone() : null,
                playerSnapshot: raw.PlayerSnapshot != null ? raw.PlayerSnapshot.Clone() : null,
                playerSyncPending: raw.PlayerSyncPending);
        }

        private static string ResolveActionId(AsyncDiscoveryOperation op)
        {
            switch (op)
            {
                case AsyncDiscoveryOperation.SubmitNorthReport: return DiscoveryActionIds.ReportNorth;
                case AsyncDiscoveryOperation.SubmitSouthVerification: return DiscoveryActionIds.VerifySouth;
                case AsyncDiscoveryOperation.PickupRope: return DiscoveryActionIds.PickupRope;
                case AsyncDiscoveryOperation.InstallRope: return DiscoveryActionIds.InstallRope;
                case AsyncDiscoveryOperation.InspectPaperBoats: return DiscoveryActionIds.InspectBoats;
                case AsyncDiscoveryOperation.LaunchPaperBoat: return DiscoveryActionIds.LaunchBoat;
                default: return string.Empty;
            }
        }

        private static double ElapsedMsSince(long startTicks)
        {
            return (Stopwatch.GetTimestamp() - startTicks) * TicksToMs;
        }
    }
}
