using System;

namespace Raveldis.P2A.Discovery
{
    /// <summary>
    /// Isolasi direktori penyimpanan lokal antara produksi, QA, dan automated tests.
    /// </summary>
    public enum WorldStoreEnvironment
    {
        Production = 0,
        QA = 1,
        AutomatedTest = 2
    }

    /// <summary>
    /// Status deterministik dan non-fatal untuk operasi baca/tulis store persisten.
    /// </summary>
    public enum StoreOperationStatus
    {
        Ok = 0,
        RecoveredFromBackup = 1,
        RecoveredFresh = 2,
        StaleRevision = 3,
        StoreBusy = 4,
        ReadOnlyFutureSchema = 5,
        InvalidIdentifier = 6,
        ValidationFailed = 7,
        IoError = 8
    }

    /// <summary>
    /// Tahap penulisan atomik untuk fault-injection deterministik pada automated tests.
    /// </summary>
    public enum AtomicWriteStage
    {
        AfterTempFlushBeforeReplace = 0,
        AfterWorldCommitBeforePlayerSave = 1,
        BeforeBackupPromotion = 2,
        DuringResetAfterMarker = 3
    }

    public readonly struct StoreLoadResult<T>
    {
        public readonly StoreOperationStatus Status;
        public readonly T Value;
        public readonly bool IsReadOnly;
        public readonly bool IsFreshDefault;
        public readonly string DiagnosticMessage;

        public bool Succeeded =>
            Status == StoreOperationStatus.Ok
            || Status == StoreOperationStatus.RecoveredFromBackup
            || Status == StoreOperationStatus.RecoveredFresh;

        public StoreLoadResult(
            StoreOperationStatus status,
            T value,
            bool isReadOnly = false,
            string diagnosticMessage = null,
            bool isFreshDefault = false)
        {
            Status = status;
            Value = value;
            IsReadOnly = isReadOnly;
            IsFreshDefault = isFreshDefault;
            DiagnosticMessage = diagnosticMessage ?? string.Empty;
        }
    }

    public readonly struct StoreSaveResult<T>
    {
        public readonly StoreOperationStatus Status;
        public readonly bool Succeeded;
        public readonly T LatestSnapshot;
        public readonly string DiagnosticMessage;

        public StoreSaveResult(
            StoreOperationStatus status,
            bool succeeded,
            T latestSnapshot,
            string diagnosticMessage = null)
        {
            Status = status;
            Succeeded = succeeded;
            LatestSnapshot = latestSnapshot;
            DiagnosticMessage = diagnosticMessage ?? string.Empty;
        }
    }

    /// <summary>
    /// Kontrak ekstensi opsional untuk store persisten yang mendukung status non-fatal,
    /// proteksi read-only future schema, lock per world (StoreBusy), dan CAS berbasis disk.
    /// Tetap 100% kompatibel dengan IWorldStateStore.
    /// </summary>
    public interface IPersistentWorldStateStore : IWorldStateStore
    {
        WorldStoreEnvironment Environment { get; }
        string EnvironmentRootDirectory { get; }

        StoreLoadResult<WorldState> LoadWorldWithStatus(string worldId);
        StoreSaveResult<WorldState> TrySaveWorldWithStatus(WorldState world, int expectedRevision);
        StoreLoadResult<PlayerState> LoadPlayerWithStatus(string worldId, string playerId);
        StoreSaveResult<PlayerState> TrySavePlayerWithStatus(PlayerState player);
        StoreOperationStatus ResetWorldWithStatus(string worldId);
    }

    /// <summary>
    /// Konteks operasi di dalam satu WorldLockScope eksklusif pada store transaksional.
    /// Seluruh pembacaan dan penulisan dilakukan tanpa mengakuisisi ulang lock atau melakukan probe disk redundan.
    /// </summary>
    public interface IWorldTransactionScope
    {
        StoreLoadResult<WorldState> LoadWorldUnlocked(string worldId);
        StoreLoadResult<PlayerState> LoadPlayerUnlocked(string worldId, string playerId);
        StoreSaveResult<WorldState> TryCommitWorldUnlocked(WorldState world, int expectedRevision, WorldState knownDiskWorld);
        StoreSaveResult<PlayerState> TryCommitPlayerUnlocked(PlayerState player, bool worldAlreadyValidatedWritable, bool playerAlreadyValidatedWritable);
    }

    /// <summary>
    /// Hasil pembungkus eksekusi transaksi tunggal per world.
    /// </summary>
    public readonly struct WorldTransactionResult<TResult>
    {
        public readonly StoreOperationStatus LockStatus;
        public readonly bool Executed;
        public readonly TResult Value;
        public readonly string DiagnosticMessage;

        public WorldTransactionResult(
            StoreOperationStatus lockStatus,
            bool executed,
            TResult value,
            string diagnosticMessage = null)
        {
            LockStatus = lockStatus;
            Executed = executed;
            Value = value;
            DiagnosticMessage = diagnosticMessage ?? string.Empty;
        }
    }

    /// <summary>
    /// Kontrak ekstensi opsional untuk konsolidasi transaksi di bawah satu WorldLockScope.
    /// Kompatibel penuh dengan IPersistentWorldStateStore dan IWorldStateStore.
    /// </summary>
    public interface ITransactionalWorldStateStore : IPersistentWorldStateStore
    {
        WorldTransactionResult<TResult> ExecuteWorldTransaction<TResult>(
            string worldId,
            Func<IWorldTransactionScope, TResult> transactionBody);
    }
}
