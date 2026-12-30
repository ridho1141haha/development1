using System;
using System.Collections.Concurrent;
using System.IO;
using System.Text;
using System.Threading;
using UnityEngine;

namespace Raveldis.P2A.Discovery
{
    /// <summary>
    /// Penyimpanan persisten lokal berbasis JSON yang kompatibel penuh dengan IWorldStateStore &amp; IPersistentWorldStateStore.
    /// Hardening P2A.4-B1:
    /// - Cross-process exclusive lock per world: Interlocked (in-process) + OS-level FileStream(FileShare.None)
    ///   di locks/world_&lt;worldId&gt;.lock (file lock tidak pernah dihapus saat release; contention -> StoreBusy tanpa blocking retry).
    /// - Atomic write via sibling temp unik (.tmp.&lt;guid&gt;), WriteThrough + fallback aman, Flush(true),
    ///   dan File.Replace / File.Move tanpa pernah delete-before-move.
    /// - Backup promotion verification: kegagalan promosi menjaga .bak tetap utuh dan melaporkan IoError.
    /// - Pemisahan tegas antara fresh, recovered, corrupt, future schema (read-only), dan storage I/O failure.
    /// - Reset marker persisten (.resetting) + pemulihan reset terputus, menghapus .bak/.tmp sebelum primary,
    ///   serta verifikasi setiap penghapusan tanpa menyentuh world lain maupun file lock aktif.
    /// </summary>
    public sealed class LocalJsonWorldStore : IPersistentWorldStateStore, ITransactionalWorldStateStore
    {
        public const int MaxIdentifierLength = DiscoveryService.MaxIdentifierLength;
        public const string DefaultStorageFolderName = "RaveldisP2A";

        private sealed class WorldLockEntry
        {
            public int BusyFlag;
        }

        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);
        private static readonly ConcurrentDictionary<string, WorldLockEntry> WorldLocks =
            new ConcurrentDictionary<string, WorldLockEntry>(StringComparer.OrdinalIgnoreCase);

        private readonly WorldStoreEnvironment environment;
        private readonly string environmentRootDirectory;
        private readonly string worldsDirectory;
        private readonly string playersDirectory;
        private readonly string locksDirectory;
        private readonly Func<DateTime> utcClock;
        private readonly Action<AtomicWriteStage, string> faultHook;
        private readonly ConcurrentDictionary<string, byte> orphanCleanedWorlds =
            new ConcurrentDictionary<string, byte>(StringComparer.OrdinalIgnoreCase);

        public WorldStoreEnvironment Environment => environment;
        public string EnvironmentRootDirectory => environmentRootDirectory;
        public string WorldsDirectory => worldsDirectory;
        public string PlayersDirectory => playersDirectory;
        public string LocksDirectory => locksDirectory;

        public StoreOperationStatus LastWorldOperationStatus { get; private set; } = StoreOperationStatus.Ok;
        public StoreOperationStatus LastPlayerOperationStatus { get; private set; } = StoreOperationStatus.Ok;
        public string LastDiagnosticMessage { get; private set; } = string.Empty;
        public bool LastWriteUsedWriteThroughFallback { get; private set; }

        // Counter diagnostik zero-alloc untuk audit pengujian & benchmark P2A.4-C
        public long LockAcquireCount { get; private set; }
        public long WorldDiskReadCount { get; private set; }
        public long PlayerDiskReadCount { get; private set; }
        public long OrphanCleanupScanCount { get; private set; }

        public void ResetDiagnosticCountersForTest()
        {
            LockAcquireCount = 0;
            WorldDiskReadCount = 0;
            PlayerDiskReadCount = 0;
            OrphanCleanupScanCount = 0;
        }

        public LocalJsonWorldStore(
            string baseRootDirectory = null,
            WorldStoreEnvironment environment = WorldStoreEnvironment.Production,
            Func<DateTime> utcClock = null,
            Action<AtomicWriteStage, string> faultHook = null)
        {
            this.environment = environment;
            this.utcClock = utcClock ?? (() => DateTime.UtcNow);
            this.faultHook = faultHook;

            string resolvedBase = string.IsNullOrWhiteSpace(baseRootDirectory)
                ? Path.Combine(Application.persistentDataPath, DefaultStorageFolderName)
                : baseRootDirectory.Trim();

            string envSubfolder = GetEnvironmentSubfolder(environment);
            environmentRootDirectory = Path.GetFullPath(Path.Combine(resolvedBase, envSubfolder));
            worldsDirectory = Path.GetFullPath(Path.Combine(environmentRootDirectory, "worlds"));
            playersDirectory = Path.GetFullPath(Path.Combine(environmentRootDirectory, "players"));
            locksDirectory = Path.GetFullPath(Path.Combine(environmentRootDirectory, "locks"));
        }

        public static string GetEnvironmentSubfolder(WorldStoreEnvironment env)
        {
            switch (env)
            {
                case WorldStoreEnvironment.QA:
                    return "qa";
                case WorldStoreEnvironment.AutomatedTest:
                    return "test";
                default:
                    return "prod";
            }
        }

        /// <summary>
        /// Validasi ketat identifier: hanya [a-zA-Z0-9_-] panjang 1..32, menolak path traversal.
        /// </summary>
        public static bool IsValidIdentifier(string raw)
        {
            if (string.IsNullOrEmpty(raw) || raw.Length > MaxIdentifierLength)
                return false;

            for (int i = 0; i < raw.Length; i++)
            {
                char c = raw[i];
                bool ok = (c >= 'a' && c <= 'z')
                    || (c >= 'A' && c <= 'Z')
                    || (c >= '0' && c <= '9')
                    || c == '_'
                    || c == '-';
                if (!ok)
                    return false;
            }

            return true;
        }

        public string GetWorldFilePath(string worldId)
        {
            if (!IsValidIdentifier(worldId))
                return string.Empty;

            string path = Path.GetFullPath(Path.Combine(worldsDirectory, "world_" + worldId + ".json"));
            return IsPathWithinDirectory(worldsDirectory, path) ? path : string.Empty;
        }

        public string GetWorldBackupPath(string worldId)
        {
            string primary = GetWorldFilePath(worldId);
            return string.IsNullOrEmpty(primary) ? string.Empty : primary + ".bak";
        }

        public string GetWorldResetMarkerPath(string worldId)
        {
            if (!IsValidIdentifier(worldId))
                return string.Empty;

            string path = Path.GetFullPath(Path.Combine(worldsDirectory, "world_" + worldId + ".resetting"));
            return IsPathWithinDirectory(worldsDirectory, path) ? path : string.Empty;
        }

        public string GetWorldLockFilePath(string worldId)
        {
            if (!IsValidIdentifier(worldId))
                return string.Empty;

            string path = Path.GetFullPath(Path.Combine(locksDirectory, "world_" + worldId + ".lock"));
            return IsPathWithinDirectory(locksDirectory, path) ? path : string.Empty;
        }

        public string GetPlayerWorldDirectory(string worldId)
        {
            if (!IsValidIdentifier(worldId))
                return string.Empty;

            string dir = Path.GetFullPath(Path.Combine(playersDirectory, worldId));
            return IsPathWithinDirectory(playersDirectory, dir) ? dir : string.Empty;
        }

        public string GetPlayerFilePath(string worldId, string playerId)
        {
            if (!IsValidIdentifier(worldId) || !IsValidIdentifier(playerId))
                return string.Empty;

            string worldPlayerDir = GetPlayerWorldDirectory(worldId);
            if (string.IsNullOrEmpty(worldPlayerDir))
                return string.Empty;

            string path = Path.GetFullPath(Path.Combine(worldPlayerDir, "player_" + playerId + ".json"));
            return IsPathWithinDirectory(worldPlayerDir, path) ? path : string.Empty;
        }

        public string GetPlayerBackupPath(string worldId, string playerId)
        {
            string primary = GetPlayerFilePath(worldId, playerId);
            return string.IsNullOrEmpty(primary) ? string.Empty : primary + ".bak";
        }

        /// <summary>
        /// Khusus pengujian otomatis: memegang lock in-process + OS-level exclusive lock per world
        /// untuk mensimulasikan concurrent writer. Wajib di-Dispose dalam blok using.
        /// </summary>
        public IDisposable AcquireWorldLockForTest(string worldId)
        {
            if (!IsValidIdentifier(worldId))
                throw new ArgumentException("Invalid worldId.", nameof(worldId));

            StoreOperationStatus lockStatus = TryAcquireWorldLocks(worldId, out WorldLockScope scope, out string diag);
            if (lockStatus != StoreOperationStatus.Ok)
                throw new InvalidOperationException($"Failed to acquire world lock ({lockStatus}): {diag}");

            return scope;
        }

        // =====================================================================
        // IWorldStateStore (kompatibel 100% dengan kontrak P2A.3)
        // =====================================================================

        public WorldState LoadWorld(string worldId)
        {
            StoreLoadResult<WorldState> res = LoadWorldWithStatus(worldId);
            return res.Value ?? WorldState.CreateDefault(IsValidIdentifier(worldId) ? worldId : string.Empty);
        }

        public bool TrySaveWorld(WorldState world, int expectedRevision, out WorldState latestSnapshot)
        {
            StoreSaveResult<WorldState> res = TrySaveWorldWithStatus(world, expectedRevision);
            latestSnapshot = res.LatestSnapshot;
            return res.Succeeded;
        }

        public PlayerState LoadPlayer(string worldId, string playerId)
        {
            StoreLoadResult<PlayerState> res = LoadPlayerWithStatus(worldId, playerId);
            return res.Value ?? PlayerState.CreateDefault(
                IsValidIdentifier(worldId) ? worldId : string.Empty,
                IsValidIdentifier(playerId) ? playerId : string.Empty);
        }

        public void SavePlayer(PlayerState player)
        {
            TrySavePlayerWithStatus(player);
        }

        public void ResetWorld(string worldId)
        {
            ResetWorldWithStatus(worldId);
        }

        // =====================================================================
        // IPersistentWorldStateStore (OS lock + Interlocked, CAS disk, recovery, reset marker)
        // =====================================================================

        public StoreLoadResult<WorldState> LoadWorldWithStatus(string worldId)
        {
            if (!IsValidIdentifier(worldId))
            {
                return RecordWorldLoad(new StoreLoadResult<WorldState>(
                    StoreOperationStatus.InvalidIdentifier,
                    WorldState.CreateDefault(string.Empty),
                    isReadOnly: false,
                    diagnosticMessage: "Invalid worldId rejected."));
            }

            StoreOperationStatus lockStatus = TryAcquireWorldLocks(worldId, out WorldLockScope lockScope, out string lockDiag);
            if (lockStatus != StoreOperationStatus.Ok)
            {
                return RecordWorldLoad(new StoreLoadResult<WorldState>(
                    lockStatus,
                    WorldState.CreateDefault(worldId),
                    isReadOnly: false,
                    diagnosticMessage: lockDiag));
            }

            using (lockScope)
            {
                LockAcquireCount++;
                EnsureWorldOrphanCleanupUnlocked(worldId, isExplicitLoad: true);
                return RecordWorldLoad(LoadWorldInternalUnlocked(worldId));
            }
        }

        public StoreSaveResult<WorldState> TrySaveWorldWithStatus(WorldState world, int expectedRevision)
        {
            if (world == null || !IsValidIdentifier(world.WorldId))
            {
                return RecordWorldSave(new StoreSaveResult<WorldState>(
                    StoreOperationStatus.InvalidIdentifier,
                    succeeded: false,
                    latestSnapshot: WorldState.CreateDefault(string.Empty),
                    diagnosticMessage: "Null world or invalid worldId."));
            }

            string worldId = world.WorldId;
            StoreOperationStatus lockStatus = TryAcquireWorldLocks(worldId, out WorldLockScope lockScope, out string lockDiag);
            if (lockStatus != StoreOperationStatus.Ok)
            {
                return RecordWorldSave(new StoreSaveResult<WorldState>(
                    lockStatus,
                    succeeded: false,
                    latestSnapshot: null,
                    diagnosticMessage: lockDiag));
            }

            using (lockScope)
            {
                LockAcquireCount++;
                StoreLoadResult<WorldState> diskLoad = LoadWorldInternalUnlocked(worldId);
                if (diskLoad.Status == StoreOperationStatus.ReadOnlyFutureSchema || diskLoad.IsReadOnly)
                {
                    return RecordWorldSave(new StoreSaveResult<WorldState>(
                        StoreOperationStatus.ReadOnlyFutureSchema,
                        succeeded: false,
                        latestSnapshot: diskLoad.Value,
                        diagnosticMessage: diskLoad.DiagnosticMessage));
                }

                if (diskLoad.Status == StoreOperationStatus.IoError)
                {
                    return RecordWorldSave(new StoreSaveResult<WorldState>(
                        StoreOperationStatus.IoError,
                        succeeded: false,
                        latestSnapshot: diskLoad.Value,
                        diagnosticMessage: diskLoad.DiagnosticMessage));
                }

                WorldState diskWorld = diskLoad.Value ?? WorldState.CreateDefault(worldId);

                // CAS berbasis revision disk terbaru + larangan rollback revision
                if (diskWorld.Revision != expectedRevision || world.Revision != diskWorld.Revision + 1)
                {
                    return RecordWorldSave(new StoreSaveResult<WorldState>(
                        StoreOperationStatus.StaleRevision,
                        succeeded: false,
                        latestSnapshot: diskWorld.Clone(),
                        diagnosticMessage: $"CAS mismatch: disk={diskWorld.Revision}, expected={expectedRevision}, candidate={world.Revision}."));
                }

                WorldState candidate = world.Clone();
                candidate.NormalizeNullableContributions();

                SchemaValidationStatus validation = WorldStateJsonSerializer.ValidateWorldState(candidate, worldId, out string valError);
                if (validation != SchemaValidationStatus.Valid)
                {
                    return RecordWorldSave(new StoreSaveResult<WorldState>(
                        StoreOperationStatus.ValidationFailed,
                        succeeded: false,
                        latestSnapshot: diskWorld.Clone(),
                        diagnosticMessage: valError));
                }

                string targetPath = GetWorldFilePath(worldId);
                string backupPath = GetWorldBackupPath(worldId);
                string json = WorldStateJsonSerializer.SerializeWorld(candidate);

                if (!TryWriteAtomicFile(targetPath, backupPath, json, out string ioError))
                {
                    return RecordWorldSave(new StoreSaveResult<WorldState>(
                        StoreOperationStatus.IoError,
                        succeeded: false,
                        latestSnapshot: diskWorld.Clone(),
                        diagnosticMessage: ioError));
                }

                return RecordWorldSave(new StoreSaveResult<WorldState>(
                    StoreOperationStatus.Ok,
                    succeeded: true,
                    latestSnapshot: candidate.Clone()));
            }
        }

        public StoreLoadResult<PlayerState> LoadPlayerWithStatus(string worldId, string playerId)
        {
            if (!IsValidIdentifier(worldId) || !IsValidIdentifier(playerId))
            {
                return RecordPlayerLoad(new StoreLoadResult<PlayerState>(
                    StoreOperationStatus.InvalidIdentifier,
                    PlayerState.CreateDefault(string.Empty, string.Empty),
                    isReadOnly: false,
                    diagnosticMessage: "Invalid worldId or playerId rejected."));
            }

            StoreOperationStatus lockStatus = TryAcquireWorldLocks(worldId, out WorldLockScope lockScope, out string lockDiag);
            if (lockStatus != StoreOperationStatus.Ok)
            {
                return RecordPlayerLoad(new StoreLoadResult<PlayerState>(
                    lockStatus,
                    PlayerState.CreateDefault(worldId, playerId),
                    isReadOnly: false,
                    diagnosticMessage: lockDiag));
            }

            using (lockScope)
            {
                LockAcquireCount++;
                return RecordPlayerLoad(LoadPlayerInternalUnlocked(worldId, playerId));
            }
        }

        public StoreSaveResult<PlayerState> TrySavePlayerWithStatus(PlayerState player)
        {
            if (player == null || !IsValidIdentifier(player.WorldId) || !IsValidIdentifier(player.PlayerId))
            {
                return RecordPlayerSave(new StoreSaveResult<PlayerState>(
                    StoreOperationStatus.InvalidIdentifier,
                    succeeded: false,
                    latestSnapshot: null,
                    diagnosticMessage: "Null player or invalid worldId/playerId."));
            }

            string worldId = player.WorldId;
            string playerId = player.PlayerId;
            StoreOperationStatus lockStatus = TryAcquireWorldLocks(worldId, out WorldLockScope lockScope, out string lockDiag);
            if (lockStatus != StoreOperationStatus.Ok)
            {
                return RecordPlayerSave(new StoreSaveResult<PlayerState>(
                    lockStatus,
                    succeeded: false,
                    latestSnapshot: null,
                    diagnosticMessage: lockDiag));
            }

            using (lockScope)
            {
                LockAcquireCount++;
                StoreLoadResult<WorldState> worldProbe = LoadWorldInternalUnlocked(worldId);
                if (worldProbe.Status == StoreOperationStatus.ReadOnlyFutureSchema || worldProbe.IsReadOnly)
                {
                    return RecordPlayerSave(new StoreSaveResult<PlayerState>(
                        StoreOperationStatus.ReadOnlyFutureSchema,
                        succeeded: false,
                        latestSnapshot: null,
                        diagnosticMessage: worldProbe.DiagnosticMessage));
                }

                if (worldProbe.Status == StoreOperationStatus.IoError)
                {
                    return RecordPlayerSave(new StoreSaveResult<PlayerState>(
                        StoreOperationStatus.IoError,
                        succeeded: false,
                        latestSnapshot: null,
                        diagnosticMessage: worldProbe.DiagnosticMessage));
                }

                StoreLoadResult<PlayerState> playerProbe = LoadPlayerInternalUnlocked(worldId, playerId);
                if (playerProbe.Status == StoreOperationStatus.ReadOnlyFutureSchema || playerProbe.IsReadOnly)
                {
                    return RecordPlayerSave(new StoreSaveResult<PlayerState>(
                        StoreOperationStatus.ReadOnlyFutureSchema,
                        succeeded: false,
                        latestSnapshot: playerProbe.Value,
                        diagnosticMessage: playerProbe.DiagnosticMessage));
                }

                if (playerProbe.Status == StoreOperationStatus.IoError)
                {
                    return RecordPlayerSave(new StoreSaveResult<PlayerState>(
                        StoreOperationStatus.IoError,
                        succeeded: false,
                        latestSnapshot: playerProbe.Value,
                        diagnosticMessage: playerProbe.DiagnosticMessage));
                }

                PlayerState candidate = player.Clone();
                SchemaValidationStatus validation = WorldStateJsonSerializer.ValidatePlayerState(candidate, worldId, playerId, out string valError);
                if (validation != SchemaValidationStatus.Valid)
                {
                    return RecordPlayerSave(new StoreSaveResult<PlayerState>(
                        StoreOperationStatus.ValidationFailed,
                        succeeded: false,
                        latestSnapshot: playerProbe.Value,
                        diagnosticMessage: valError));
                }

                string targetPath = GetPlayerFilePath(worldId, playerId);
                string backupPath = GetPlayerBackupPath(worldId, playerId);
                string json = WorldStateJsonSerializer.SerializePlayer(candidate);

                if (!TryWriteAtomicFile(targetPath, backupPath, json, out string ioError))
                {
                    return RecordPlayerSave(new StoreSaveResult<PlayerState>(
                        StoreOperationStatus.IoError,
                        succeeded: false,
                        latestSnapshot: playerProbe.Value,
                        diagnosticMessage: ioError));
                }

                return RecordPlayerSave(new StoreSaveResult<PlayerState>(
                    StoreOperationStatus.Ok,
                    succeeded: true,
                    latestSnapshot: candidate.Clone()));
            }
        }

        public StoreOperationStatus ResetWorldWithStatus(string worldId)
        {
            if (!IsValidIdentifier(worldId))
            {
                LastWorldOperationStatus = StoreOperationStatus.InvalidIdentifier;
                LastDiagnosticMessage = "Invalid worldId rejected for reset.";
                return StoreOperationStatus.InvalidIdentifier;
            }

            StoreOperationStatus lockStatus = TryAcquireWorldLocks(worldId, out WorldLockScope lockScope, out string lockDiag);
            if (lockStatus != StoreOperationStatus.Ok)
            {
                LastWorldOperationStatus = lockStatus;
                LastDiagnosticMessage = lockDiag;
                return lockStatus;
            }

            using (lockScope)
            {
                LockAcquireCount++;
                // Lindungi seluruh file world & player dengan schemaVersion lebih baru sebelum menyentuh reset marker
                if (HasAnyFutureSchemaInWorldUnlocked(worldId, out string futureDiag))
                {
                    LastWorldOperationStatus = StoreOperationStatus.ReadOnlyFutureSchema;
                    LastDiagnosticMessage = futureDiag;
                    return StoreOperationStatus.ReadOnlyFutureSchema;
                }

                string markerPath = GetWorldResetMarkerPath(worldId);
                if (!TryWriteResetMarker(markerPath, worldId, out string markerErr))
                {
                    LastWorldOperationStatus = StoreOperationStatus.IoError;
                    LastDiagnosticMessage = "Failed to persist reset marker: " + markerErr;
                    return StoreOperationStatus.IoError;
                }

                try
                {
                    // Fault-injection hook opsional untuk pengujian interrupted reset
                    faultHook?.Invoke(AtomicWriteStage.DuringResetAfterMarker, markerPath);
                }
                catch (Exception ex)
                {
                    LastWorldOperationStatus = StoreOperationStatus.IoError;
                    LastDiagnosticMessage = "Interrupted during reset after marker: " + ex.Message;
                    return StoreOperationStatus.IoError;
                }

                if (!CompleteInterruptedResetUnlocked(worldId, out string resetErr))
                {
                    LastWorldOperationStatus = StoreOperationStatus.IoError;
                    LastDiagnosticMessage = resetErr;
                    return StoreOperationStatus.IoError;
                }

                orphanCleanedWorlds.TryRemove(worldId, out _);
                LastWorldOperationStatus = StoreOperationStatus.Ok;
                LastDiagnosticMessage = string.Empty;
                return StoreOperationStatus.Ok;
            }
        }

        // =====================================================================
        // ITransactionalWorldStateStore (Single-Lock Transaction Consolidation)
        // =====================================================================

        public WorldTransactionResult<TResult> ExecuteWorldTransaction<TResult>(
            string worldId,
            Func<IWorldTransactionScope, TResult> transactionBody)
        {
            if (!IsValidIdentifier(worldId) || transactionBody == null)
            {
                LastWorldOperationStatus = StoreOperationStatus.InvalidIdentifier;
                LastDiagnosticMessage = "Invalid worldId or null transaction body.";
                return new WorldTransactionResult<TResult>(
                    StoreOperationStatus.InvalidIdentifier,
                    executed: false,
                    value: default,
                    diagnosticMessage: LastDiagnosticMessage);
            }

            StoreOperationStatus lockStatus = TryAcquireWorldLocks(worldId, out WorldLockScope lockScope, out string lockDiag);
            if (lockStatus != StoreOperationStatus.Ok)
            {
                LastWorldOperationStatus = lockStatus;
                LastDiagnosticMessage = lockDiag;
                return new WorldTransactionResult<TResult>(
                    lockStatus,
                    executed: false,
                    value: default,
                    diagnosticMessage: lockDiag);
            }

            using (lockScope)
            {
                LockAcquireCount++;
                var txScope = new WorldTransactionScopeImpl(this, worldId);
                TResult result = transactionBody(txScope);
                return new WorldTransactionResult<TResult>(
                    StoreOperationStatus.Ok,
                    executed: true,
                    value: result);
            }
        }

        private StoreSaveResult<WorldState> TryCommitWorldUnlockedInternal(
            string expectedWorldId,
            WorldState world,
            int expectedRevision,
            WorldState knownDiskWorld)
        {
            if (world == null
                || !IsValidIdentifier(world.WorldId)
                || !string.Equals(world.WorldId, expectedWorldId, StringComparison.Ordinal))
            {
                return RecordWorldSave(new StoreSaveResult<WorldState>(
                    StoreOperationStatus.InvalidIdentifier,
                    succeeded: false,
                    latestSnapshot: WorldState.CreateDefault(string.Empty),
                    diagnosticMessage: "Null world or mismatched worldId in transaction."));
            }

            WorldState diskWorld = knownDiskWorld ?? WorldState.CreateDefault(expectedWorldId);

            // CAS berbasis revision disk terbaru yang sudah dibaca dalam lock yang sama + larangan rollback revision
            if (diskWorld.Revision != expectedRevision || world.Revision != diskWorld.Revision + 1)
            {
                return RecordWorldSave(new StoreSaveResult<WorldState>(
                    StoreOperationStatus.StaleRevision,
                    succeeded: false,
                    latestSnapshot: diskWorld.Clone(),
                    diagnosticMessage: $"CAS mismatch: disk={diskWorld.Revision}, expected={expectedRevision}, candidate={world.Revision}."));
            }

            WorldState candidate = world.Clone();
            candidate.NormalizeNullableContributions();

            SchemaValidationStatus validation = WorldStateJsonSerializer.ValidateWorldState(candidate, expectedWorldId, out string valError);
            if (validation != SchemaValidationStatus.Valid)
            {
                return RecordWorldSave(new StoreSaveResult<WorldState>(
                    StoreOperationStatus.ValidationFailed,
                    succeeded: false,
                    latestSnapshot: diskWorld.Clone(),
                    diagnosticMessage: valError));
            }

            string targetPath = GetWorldFilePath(expectedWorldId);
            string backupPath = GetWorldBackupPath(expectedWorldId);
            string json = WorldStateJsonSerializer.SerializeWorld(candidate);

            if (!TryWriteAtomicFile(targetPath, backupPath, json, out string ioError))
            {
                return RecordWorldSave(new StoreSaveResult<WorldState>(
                    StoreOperationStatus.IoError,
                    succeeded: false,
                    latestSnapshot: diskWorld.Clone(),
                    diagnosticMessage: ioError));
            }

            return RecordWorldSave(new StoreSaveResult<WorldState>(
                StoreOperationStatus.Ok,
                succeeded: true,
                latestSnapshot: candidate.Clone()));
        }

        private StoreSaveResult<PlayerState> TryCommitPlayerUnlockedInternal(
            string expectedWorldId,
            PlayerState player,
            bool worldAlreadyValidatedWritable,
            bool playerAlreadyValidatedWritable)
        {
            if (player == null
                || !IsValidIdentifier(player.WorldId)
                || !IsValidIdentifier(player.PlayerId)
                || !string.Equals(player.WorldId, expectedWorldId, StringComparison.Ordinal))
            {
                return RecordPlayerSave(new StoreSaveResult<PlayerState>(
                    StoreOperationStatus.InvalidIdentifier,
                    succeeded: false,
                    latestSnapshot: null,
                    diagnosticMessage: "Null player or invalid/mismatched worldId/playerId in transaction."));
            }

            string playerId = player.PlayerId;
            PlayerState fallbackSnapshot = null;

            if (!worldAlreadyValidatedWritable)
            {
                StoreLoadResult<WorldState> worldProbe = LoadWorldInternalUnlocked(expectedWorldId);
                if (worldProbe.Status == StoreOperationStatus.ReadOnlyFutureSchema || worldProbe.IsReadOnly)
                {
                    return RecordPlayerSave(new StoreSaveResult<PlayerState>(
                        StoreOperationStatus.ReadOnlyFutureSchema,
                        succeeded: false,
                        latestSnapshot: null,
                        diagnosticMessage: worldProbe.DiagnosticMessage));
                }

                if (worldProbe.Status == StoreOperationStatus.IoError)
                {
                    return RecordPlayerSave(new StoreSaveResult<PlayerState>(
                        StoreOperationStatus.IoError,
                        succeeded: false,
                        latestSnapshot: null,
                        diagnosticMessage: worldProbe.DiagnosticMessage));
                }
            }

            if (!playerAlreadyValidatedWritable)
            {
                StoreLoadResult<PlayerState> playerProbe = LoadPlayerInternalUnlocked(expectedWorldId, playerId);
                fallbackSnapshot = playerProbe.Value;
                if (playerProbe.Status == StoreOperationStatus.ReadOnlyFutureSchema || playerProbe.IsReadOnly)
                {
                    return RecordPlayerSave(new StoreSaveResult<PlayerState>(
                        StoreOperationStatus.ReadOnlyFutureSchema,
                        succeeded: false,
                        latestSnapshot: fallbackSnapshot,
                        diagnosticMessage: playerProbe.DiagnosticMessage));
                }

                if (playerProbe.Status == StoreOperationStatus.IoError)
                {
                    return RecordPlayerSave(new StoreSaveResult<PlayerState>(
                        StoreOperationStatus.IoError,
                        succeeded: false,
                        latestSnapshot: fallbackSnapshot,
                        diagnosticMessage: playerProbe.DiagnosticMessage));
                }
            }

            PlayerState candidate = player.Clone();
            SchemaValidationStatus validation = WorldStateJsonSerializer.ValidatePlayerState(candidate, expectedWorldId, playerId, out string valError);
            if (validation != SchemaValidationStatus.Valid)
            {
                return RecordPlayerSave(new StoreSaveResult<PlayerState>(
                    StoreOperationStatus.ValidationFailed,
                    succeeded: false,
                    latestSnapshot: fallbackSnapshot,
                    diagnosticMessage: valError));
            }

            string targetPath = GetPlayerFilePath(expectedWorldId, playerId);
            string backupPath = GetPlayerBackupPath(expectedWorldId, playerId);
            string json = WorldStateJsonSerializer.SerializePlayer(candidate);

            if (!TryWriteAtomicFile(targetPath, backupPath, json, out string ioError))
            {
                return RecordPlayerSave(new StoreSaveResult<PlayerState>(
                    StoreOperationStatus.IoError,
                    succeeded: false,
                    latestSnapshot: fallbackSnapshot,
                    diagnosticMessage: ioError));
            }

            return RecordPlayerSave(new StoreSaveResult<PlayerState>(
                StoreOperationStatus.Ok,
                succeeded: true,
                latestSnapshot: candidate.Clone()));
        }

        private sealed class WorldTransactionScopeImpl : IWorldTransactionScope
        {
            private readonly LocalJsonWorldStore owner;
            private readonly string lockedWorldId;

            public WorldTransactionScopeImpl(LocalJsonWorldStore owner, string lockedWorldId)
            {
                this.owner = owner;
                this.lockedWorldId = lockedWorldId;
            }

            public StoreLoadResult<WorldState> LoadWorldUnlocked(string worldId)
            {
                if (!string.Equals(worldId, lockedWorldId, StringComparison.Ordinal))
                {
                    return owner.RecordWorldLoad(new StoreLoadResult<WorldState>(
                        StoreOperationStatus.InvalidIdentifier,
                        WorldState.CreateDefault(string.Empty),
                        isReadOnly: false,
                        diagnosticMessage: "Cross-world load rejected inside single-world transaction."));
                }

                return owner.RecordWorldLoad(owner.LoadWorldInternalUnlocked(worldId));
            }

            public StoreLoadResult<PlayerState> LoadPlayerUnlocked(string worldId, string playerId)
            {
                if (!string.Equals(worldId, lockedWorldId, StringComparison.Ordinal) || !IsValidIdentifier(playerId))
                {
                    return owner.RecordPlayerLoad(new StoreLoadResult<PlayerState>(
                        StoreOperationStatus.InvalidIdentifier,
                        PlayerState.CreateDefault(string.Empty, string.Empty),
                        isReadOnly: false,
                        diagnosticMessage: "Invalid playerId or cross-world load rejected inside single-world transaction."));
                }

                return owner.RecordPlayerLoad(owner.LoadPlayerInternalUnlocked(worldId, playerId));
            }

            public StoreSaveResult<WorldState> TryCommitWorldUnlocked(WorldState world, int expectedRevision, WorldState knownDiskWorld)
            {
                return owner.TryCommitWorldUnlockedInternal(lockedWorldId, world, expectedRevision, knownDiskWorld);
            }

            public StoreSaveResult<PlayerState> TryCommitPlayerUnlocked(PlayerState player, bool worldAlreadyValidatedWritable, bool playerAlreadyValidatedWritable)
            {
                return owner.TryCommitPlayerUnlockedInternal(lockedWorldId, player, worldAlreadyValidatedWritable, playerAlreadyValidatedWritable);
            }
        }

        // =====================================================================
        // Cross-Process Exclusive Lock Helpers (Interlocked + OS FileStream)
        // =====================================================================

        private StoreOperationStatus TryAcquireWorldLocks(string worldId, out WorldLockScope scope, out string diagnostic)
        {
            scope = null;
            diagnostic = string.Empty;

            WorldLockEntry entry = GetWorldLockEntry(worldId);
            if (Interlocked.CompareExchange(ref entry.BusyFlag, 1, 0) != 0)
            {
                diagnostic = "In-process world lock is busy.";
                return StoreOperationStatus.StoreBusy;
            }

            string lockPath = GetWorldLockFilePath(worldId);
            if (string.IsNullOrEmpty(lockPath))
            {
                Interlocked.Exchange(ref entry.BusyFlag, 0);
                diagnostic = "Invalid world lock file path.";
                return StoreOperationStatus.InvalidIdentifier;
            }

            FileStream osLockStream = null;
            try
            {
                Directory.CreateDirectory(locksDirectory);
                // Exclusive OS-level file lock (non-blocking: immediate sharing violation on cross-process contention)
                osLockStream = new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                scope = new WorldLockScope(entry, osLockStream);
                return StoreOperationStatus.Ok;
            }
            catch (IOException ioEx) when (IsLockContentionException(ioEx))
            {
                osLockStream?.Dispose();
                Interlocked.Exchange(ref entry.BusyFlag, 0);
                diagnostic = "Cross-process OS lock contention: " + ioEx.Message;
                return StoreOperationStatus.StoreBusy;
            }
            catch (Exception ex)
            {
                osLockStream?.Dispose();
                Interlocked.Exchange(ref entry.BusyFlag, 0);
                diagnostic = "Failed to open world lock file: " + ex.Message;
                return StoreOperationStatus.IoError;
            }
        }

        private static bool IsLockContentionException(IOException ex)
        {
            if (ex == null)
                return false;

            int code = ex.HResult & 0xFFFF;
            // Windows: ERROR_SHARING_VIOLATION (32), ERROR_LOCK_VIOLATION (33)
            // POSIX: EAGAIN/EWOULDBLOCK (11), EACCES (13), EBUSY (16)
            return code == 32 || code == 33 || code == 11 || code == 16;
        }

        // =====================================================================
        // Internal Load, Recovery, Quarantine, Reset & Atomic Write Helpers
        // =====================================================================

        private StoreLoadResult<WorldState> LoadWorldInternalUnlocked(string worldId)
        {
            string resetMarkerPath = GetWorldResetMarkerPath(worldId);
            if (File.Exists(resetMarkerPath))
            {
                if (!CompleteInterruptedResetUnlocked(worldId, out string resetErr))
                {
                    return new StoreLoadResult<WorldState>(
                        StoreOperationStatus.IoError,
                        WorldState.CreateDefault(worldId),
                        isReadOnly: false,
                        diagnosticMessage: "Failed to complete interrupted reset: " + resetErr);
                }

                orphanCleanedWorlds.TryRemove(worldId, out _);
                return new StoreLoadResult<WorldState>(
                    StoreOperationStatus.RecoveredFresh,
                    WorldState.CreateDefault(worldId),
                    isReadOnly: false,
                    diagnosticMessage: "Completed interrupted world reset.",
                    isFreshDefault: true);
            }

            string primaryPath = GetWorldFilePath(worldId);
            string backupPath = GetWorldBackupPath(worldId);

            if (File.Exists(primaryPath))
            {
                EnsureWorldOrphanCleanupUnlocked(worldId, isExplicitLoad: false);
                WorldDiskReadCount++;
                DeserializationResult<WorldState> primaryRes = TryReadAndDeserializeWorld(primaryPath, worldId);
                if (primaryRes.Status == SchemaValidationStatus.Valid)
                    return new StoreLoadResult<WorldState>(StoreOperationStatus.Ok, primaryRes.Value.Clone(), isFreshDefault: false);

                if (primaryRes.Status == SchemaValidationStatus.FutureSchema)
                {
                    // Read-only protection: JANGAN karantina dan JANGAN timpa file schema lebih baru.
                    return new StoreLoadResult<WorldState>(
                        StoreOperationStatus.ReadOnlyFutureSchema,
                        WorldState.CreateDefault(worldId),
                        isReadOnly: true,
                        diagnosticMessage: primaryRes.Error);
                }

                if (primaryRes.Status == SchemaValidationStatus.IoError)
                {
                    // Kegagalan penyimpanan / izin baca: JANGAN karantina file sebagai korup!
                    return new StoreLoadResult<WorldState>(
                        StoreOperationStatus.IoError,
                        WorldState.CreateDefault(worldId),
                        isReadOnly: false,
                        diagnosticMessage: "Storage read failure on primary world: " + primaryRes.Error);
                }

                QuarantineCorruptFile(primaryPath);
                return RecoverWorldFromBackupOrFresh(worldId, primaryPath, backupPath, primaryRes.Error);
            }

            if (File.Exists(backupPath))
                return RecoverWorldFromBackupOrFresh(worldId, primaryPath, backupPath, "Primary world file missing.");

            return new StoreLoadResult<WorldState>(
                StoreOperationStatus.Ok,
                WorldState.CreateDefault(worldId),
                isReadOnly: false,
                diagnosticMessage: string.Empty,
                isFreshDefault: true);
        }

        private StoreLoadResult<WorldState> RecoverWorldFromBackupOrFresh(
            string worldId,
            string primaryPath,
            string backupPath,
            string reason)
        {
            CleanupOrphanTempFiles(primaryPath);

            if (File.Exists(backupPath))
            {
                DeserializationResult<WorldState> bakRes = TryReadAndDeserializeWorld(backupPath, worldId);
                if (bakRes.Status == SchemaValidationStatus.Valid)
                {
                    try
                    {
                        faultHook?.Invoke(AtomicWriteStage.BeforeBackupPromotion, primaryPath);
                    }
                    catch (Exception ex)
                    {
                        // Promosi gagal: pertahankan .bak valid utuh dan laporkan IoError!
                        return new StoreLoadResult<WorldState>(
                            StoreOperationStatus.IoError,
                            bakRes.Value.Clone(),
                            isReadOnly: false,
                            diagnosticMessage: "Backup promotion failed (backup preserved): " + ex.Message);
                    }

                    string json = WorldStateJsonSerializer.SerializeWorld(bakRes.Value);
                    if (!TryWriteAtomicFile(primaryPath, backupPath, json, out string promoError))
                    {
                        return new StoreLoadResult<WorldState>(
                            StoreOperationStatus.IoError,
                            bakRes.Value.Clone(),
                            isReadOnly: false,
                            diagnosticMessage: "Backup promotion failed (backup preserved): " + promoError);
                    }

                    return new StoreLoadResult<WorldState>(
                        StoreOperationStatus.RecoveredFromBackup,
                        bakRes.Value.Clone(),
                        isReadOnly: false,
                        diagnosticMessage: "Recovered world from backup: " + reason);
                }

                if (bakRes.Status == SchemaValidationStatus.FutureSchema)
                {
                    return new StoreLoadResult<WorldState>(
                        StoreOperationStatus.ReadOnlyFutureSchema,
                        WorldState.CreateDefault(worldId),
                        isReadOnly: true,
                        diagnosticMessage: bakRes.Error);
                }

                if (bakRes.Status == SchemaValidationStatus.IoError)
                {
                    return new StoreLoadResult<WorldState>(
                        StoreOperationStatus.IoError,
                        WorldState.CreateDefault(worldId),
                        isReadOnly: false,
                        diagnosticMessage: "Storage read failure on world backup: " + bakRes.Error);
                }

                QuarantineCorruptFile(backupPath);
            }

            return new StoreLoadResult<WorldState>(
                StoreOperationStatus.RecoveredFresh,
                WorldState.CreateDefault(worldId),
                isReadOnly: false,
                diagnosticMessage: "Recovered fresh world state: " + reason,
                isFreshDefault: true);
        }

        private StoreLoadResult<PlayerState> LoadPlayerInternalUnlocked(string worldId, string playerId)
        {
            string resetMarkerPath = GetWorldResetMarkerPath(worldId);
            if (File.Exists(resetMarkerPath))
            {
                if (!CompleteInterruptedResetUnlocked(worldId, out string resetErr))
                {
                    return new StoreLoadResult<PlayerState>(
                        StoreOperationStatus.IoError,
                        PlayerState.CreateDefault(worldId, playerId),
                        isReadOnly: false,
                        diagnosticMessage: "Failed to complete interrupted reset: " + resetErr);
                }

                orphanCleanedWorlds.TryRemove(worldId, out _);
                return new StoreLoadResult<PlayerState>(
                    StoreOperationStatus.RecoveredFresh,
                    PlayerState.CreateDefault(worldId, playerId),
                    isReadOnly: false,
                    diagnosticMessage: "Completed interrupted world reset.",
                    isFreshDefault: true);
            }

            string primaryPath = GetPlayerFilePath(worldId, playerId);
            string backupPath = GetPlayerBackupPath(worldId, playerId);

            if (File.Exists(primaryPath))
            {
                PlayerDiskReadCount++;
                DeserializationResult<PlayerState> primaryRes = TryReadAndDeserializePlayer(primaryPath, worldId, playerId);
                if (primaryRes.Status == SchemaValidationStatus.Valid)
                    return new StoreLoadResult<PlayerState>(StoreOperationStatus.Ok, primaryRes.Value.Clone(), isFreshDefault: false);

                if (primaryRes.Status == SchemaValidationStatus.FutureSchema)
                {
                    return new StoreLoadResult<PlayerState>(
                        StoreOperationStatus.ReadOnlyFutureSchema,
                        PlayerState.CreateDefault(worldId, playerId),
                        isReadOnly: true,
                        diagnosticMessage: primaryRes.Error);
                }

                if (primaryRes.Status == SchemaValidationStatus.IoError)
                {
                    return new StoreLoadResult<PlayerState>(
                        StoreOperationStatus.IoError,
                        PlayerState.CreateDefault(worldId, playerId),
                        isReadOnly: false,
                        diagnosticMessage: "Storage read failure on primary player: " + primaryRes.Error);
                }

                QuarantineCorruptFile(primaryPath);
                return RecoverPlayerFromBackupOrFresh(worldId, playerId, primaryPath, backupPath, primaryRes.Error);
            }

            if (File.Exists(backupPath))
                return RecoverPlayerFromBackupOrFresh(worldId, playerId, primaryPath, backupPath, "Primary player file missing.");

            return new StoreLoadResult<PlayerState>(
                StoreOperationStatus.Ok,
                PlayerState.CreateDefault(worldId, playerId),
                isReadOnly: false,
                diagnosticMessage: string.Empty,
                isFreshDefault: true);
        }

        private StoreLoadResult<PlayerState> RecoverPlayerFromBackupOrFresh(
            string worldId,
            string playerId,
            string primaryPath,
            string backupPath,
            string reason)
        {
            CleanupOrphanTempFiles(primaryPath);

            if (File.Exists(backupPath))
            {
                DeserializationResult<PlayerState> bakRes = TryReadAndDeserializePlayer(backupPath, worldId, playerId);
                if (bakRes.Status == SchemaValidationStatus.Valid)
                {
                    try
                    {
                        faultHook?.Invoke(AtomicWriteStage.BeforeBackupPromotion, primaryPath);
                    }
                    catch (Exception ex)
                    {
                        return new StoreLoadResult<PlayerState>(
                            StoreOperationStatus.IoError,
                            bakRes.Value.Clone(),
                            isReadOnly: false,
                            diagnosticMessage: "Player backup promotion failed (backup preserved): " + ex.Message);
                    }

                    string json = WorldStateJsonSerializer.SerializePlayer(bakRes.Value);
                    if (!TryWriteAtomicFile(primaryPath, backupPath, json, out string promoError))
                    {
                        return new StoreLoadResult<PlayerState>(
                            StoreOperationStatus.IoError,
                            bakRes.Value.Clone(),
                            isReadOnly: false,
                            diagnosticMessage: "Player backup promotion failed (backup preserved): " + promoError);
                    }

                    return new StoreLoadResult<PlayerState>(
                        StoreOperationStatus.RecoveredFromBackup,
                        bakRes.Value.Clone(),
                        isReadOnly: false,
                        diagnosticMessage: "Recovered player from backup: " + reason);
                }

                if (bakRes.Status == SchemaValidationStatus.FutureSchema)
                {
                    return new StoreLoadResult<PlayerState>(
                        StoreOperationStatus.ReadOnlyFutureSchema,
                        PlayerState.CreateDefault(worldId, playerId),
                        isReadOnly: true,
                        diagnosticMessage: bakRes.Error);
                }

                if (bakRes.Status == SchemaValidationStatus.IoError)
                {
                    return new StoreLoadResult<PlayerState>(
                        StoreOperationStatus.IoError,
                        PlayerState.CreateDefault(worldId, playerId),
                        isReadOnly: false,
                        diagnosticMessage: "Storage read failure on player backup: " + bakRes.Error);
                }

                QuarantineCorruptFile(backupPath);
            }

            return new StoreLoadResult<PlayerState>(
                StoreOperationStatus.RecoveredFresh,
                PlayerState.CreateDefault(worldId, playerId),
                isReadOnly: false,
                diagnosticMessage: "Recovered fresh player state: " + reason,
                isFreshDefault: true);
        }

        private bool HasAnyFutureSchemaInWorldUnlocked(string worldId, out string diagnostic)
        {
            diagnostic = string.Empty;

            string worldPrimary = GetWorldFilePath(worldId);
            string worldBackup = GetWorldBackupPath(worldId);

            if (File.Exists(worldPrimary))
            {
                DeserializationResult<WorldState> r = TryReadAndDeserializeWorld(worldPrimary, worldId);
                if (r.Status == SchemaValidationStatus.FutureSchema)
                {
                    diagnostic = r.Error;
                    return true;
                }
            }

            if (File.Exists(worldBackup))
            {
                DeserializationResult<WorldState> r = TryReadAndDeserializeWorld(worldBackup, worldId);
                if (r.Status == SchemaValidationStatus.FutureSchema)
                {
                    diagnostic = r.Error;
                    return true;
                }
            }

            string playerDir = GetPlayerWorldDirectory(worldId);
            if (!string.IsNullOrEmpty(playerDir) && Directory.Exists(playerDir))
            {
                string[] files = Directory.GetFiles(playerDir, "player_*.json*");
                for (int i = 0; i < files.Length; i++)
                {
                    string f = files[i];
                    if (f.Contains(".tmp.") || f.Contains(".corrupt."))
                        continue;

                    DeserializationResult<PlayerState> pr = TryReadAndDeserializePlayer(f, worldId, string.Empty);
                    if (pr.Status == SchemaValidationStatus.FutureSchema)
                    {
                        diagnostic = pr.Error;
                        return true;
                    }
                }
            }

            return false;
        }

        private bool TryWriteResetMarker(string markerPath, string worldId, out string error)
        {
            error = string.Empty;
            try
            {
                Directory.CreateDirectory(worldsDirectory);
                byte[] payload = Utf8NoBom.GetBytes("reset:" + worldId + ":" + utcClock().ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ"));
                WriteBytesDurable(markerPath, FileMode.Create, payload);
                return File.Exists(markerPath);
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        /// <summary>
        /// Menyelesaikan reset dunia secara terverifikasi:
        /// 1. Hapus backup (.bak), temp (.tmp.*), dan karantina (.corrupt.*) SEBELUM primary.
        /// 2. Hapus primary player &amp; direktori players/&lt;worldId&gt;, lalu primary world.
        /// 3. Verifikasi seluruh operasi penghapusan berhasil; jangan pernah hapus world lain atau file lock aktif.
        /// 4. Hapus reset marker hanya setelah semua target terkonfirmasi hilang.
        /// </summary>
        private bool CompleteInterruptedResetUnlocked(string worldId, out string error)
        {
            error = string.Empty;
            string worldPrimary = GetWorldFilePath(worldId);
            string worldBackup = GetWorldBackupPath(worldId);
            string markerPath = GetWorldResetMarkerPath(worldId);
            string playerDir = GetPlayerWorldDirectory(worldId);

            // 1. Bersihkan seluruh player files milik worldId (backup & temp dulu, baru primary)
            if (!string.IsNullOrEmpty(playerDir) && Directory.Exists(playerDir))
            {
                if (!DeleteFilesByPatternVerified(playerDir, "player_*.tmp.*", out error))
                    return false;
                if (!DeleteFilesByPatternVerified(playerDir, "player_*.bak", out error))
                    return false;
                if (!DeleteFilesByPatternVerified(playerDir, "player_*.corrupt.*", out error))
                    return false;
                if (!DeleteFilesByPatternVerified(playerDir, "player_*.json", out error))
                    return false;

                try
                {
                    Directory.Delete(playerDir, recursive: true);
                    if (Directory.Exists(playerDir))
                    {
                        error = "Player directory still exists after deletion: " + playerDir;
                        return false;
                    }
                }
                catch (Exception ex)
                {
                    error = "Failed to delete player directory: " + ex.Message;
                    return false;
                }
            }

            // 2. Bersihkan backup, temp, dan quarantine world SEBELUM menghapus primary world
            string worldFileName = Path.GetFileName(worldPrimary);
            if (!string.IsNullOrEmpty(worldsDirectory) && Directory.Exists(worldsDirectory) && !string.IsNullOrEmpty(worldFileName))
            {
                if (!DeleteFilesByPatternVerified(worldsDirectory, worldFileName + ".tmp.*", out error))
                    return false;
                if (!DeleteSingleFileVerified(worldBackup, out error))
                    return false;
                if (!DeleteFilesByPatternVerified(worldsDirectory, worldFileName + ".corrupt.*", out error))
                    return false;
                if (!DeleteSingleFileVerified(worldPrimary, out error))
                    return false;
            }

            // 3. Verifikasi akhir: primary & backup harus benar-benar hilang sebelum menghapus reset marker
            if (File.Exists(worldPrimary) || File.Exists(worldBackup) || (!string.IsNullOrEmpty(playerDir) && Directory.Exists(playerDir)))
            {
                error = "Reset verification failed: target world artifacts remain on disk.";
                return false;
            }

            // 4. Hapus reset marker (file lock locks/world_<id>.lock TIDAK pernah disentuh!)
            if (!DeleteSingleFileVerified(markerPath, out error))
                return false;

            return true;
        }

        private static bool DeleteFilesByPatternVerified(string directory, string pattern, out string error)
        {
            error = string.Empty;
            if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
                return true;

            try
            {
                string[] files = Directory.GetFiles(directory, pattern);
                for (int i = 0; i < files.Length; i++)
                {
                    if (!DeleteSingleFileVerified(files[i], out error))
                        return false;
                }
                return true;
            }
            catch (Exception ex)
            {
                error = $"Failed enumerating '{pattern}' in '{directory}': {ex.Message}";
                return false;
            }
        }

        private static bool DeleteSingleFileVerified(string path, out string error)
        {
            error = string.Empty;
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                return true;

            try
            {
                File.Delete(path);
                if (File.Exists(path))
                {
                    error = "File still exists after File.Delete: " + path;
                    return false;
                }
                return true;
            }
            catch (Exception ex)
            {
                error = $"Failed to delete '{path}': {ex.Message}";
                return false;
            }
        }

        private static DeserializationResult<WorldState> TryReadAndDeserializeWorld(string filePath, string expectedWorldId)
        {
            string json;
            try
            {
                json = File.ReadAllText(filePath, Utf8NoBom);
            }
            catch (Exception ex)
            {
                return new DeserializationResult<WorldState>(SchemaValidationStatus.IoError, null, -1, ex.Message);
            }

            return WorldStateJsonSerializer.DeserializeAndValidateWorld(json, expectedWorldId);
        }

        private static DeserializationResult<PlayerState> TryReadAndDeserializePlayer(string filePath, string expectedWorldId, string expectedPlayerId)
        {
            string json;
            try
            {
                json = File.ReadAllText(filePath, Utf8NoBom);
            }
            catch (Exception ex)
            {
                return new DeserializationResult<PlayerState>(SchemaValidationStatus.IoError, null, -1, ex.Message);
            }

            return WorldStateJsonSerializer.DeserializeAndValidatePlayer(json, expectedWorldId, expectedPlayerId);
        }

        private void WriteBytesDurable(string path, FileMode mode, byte[] bytes)
        {
            LastWriteUsedWriteThroughFallback = false;
            FileStream fs = null;
            try
            {
                try
                {
                    fs = new FileStream(path, mode, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough);
                }
                catch (Exception ex) when (ex is PlatformNotSupportedException || ex is NotSupportedException || ex is ArgumentException)
                {
                    LastWriteUsedWriteThroughFallback = true;
                    fs = new FileStream(path, mode, FileAccess.Write, FileShare.None, 4096, FileOptions.None);
                }

                fs.Write(bytes, 0, bytes.Length);
                try
                {
                    fs.Flush(true);
                }
                catch (Exception ex) when (ex is PlatformNotSupportedException || ex is NotSupportedException)
                {
                    fs.Flush();
                }
            }
            finally
            {
                fs?.Dispose();
            }
        }

        private bool TryWriteAtomicFile(string targetPath, string backupPath, string jsonPayload, out string error)
        {
            error = string.Empty;
            if (string.IsNullOrEmpty(targetPath) || string.IsNullOrWhiteSpace(jsonPayload))
            {
                error = "Target path or JSON payload is empty.";
                return false;
            }

            string dir = Path.GetDirectoryName(targetPath);
            if (string.IsNullOrEmpty(dir))
            {
                error = "Target directory could not be resolved.";
                return false;
            }

            string tmpPath = targetPath + ".tmp." + Guid.NewGuid().ToString("N");
            try
            {
                Directory.CreateDirectory(dir);
                byte[] bytes = Utf8NoBom.GetBytes(jsonPayload);
                if (bytes.Length == 0)
                {
                    error = "Serialized payload is 0 bytes.";
                    return false;
                }

                WriteBytesDurable(tmpPath, FileMode.CreateNew, bytes);

                // Fault-injection hook (mensimulasikan crash sesudah flush temp sebelum replace/move)
                faultHook?.Invoke(AtomicWriteStage.AfterTempFlushBeforeReplace, tmpPath);

                // Penggantian atomik: JANGAN PERNAH melakukan delete-before-move.
                if (File.Exists(targetPath))
                {
                    File.Replace(tmpPath, targetPath, backupPath, ignoreMetadataErrors: true);
                }
                else
                {
                    File.Move(tmpPath, targetPath);
                }

                return true;
            }
            catch (Exception ex)
            {
                // Jika penggantian atomik tidak tersedia atau gagal, save lama tetap utuh & laporkan IoError.
                error = ex.Message;
                TryDeleteFileQuietly(tmpPath);
                return false;
            }
        }

        private void QuarantineCorruptFile(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
                return;

            string stamp = utcClock().ToUniversalTime().ToString("yyyyMMddHHmmssfff");
            string shortId = Guid.NewGuid().ToString("N").Substring(0, 6);
            string quarantinePath = filePath + ".corrupt." + stamp + "." + shortId;

            try
            {
                File.Move(filePath, quarantinePath);
            }
            catch (Exception)
            {
                // Best-effort quarantine; hindari crash saat recovery.
            }
        }

        /// <summary>
        /// Menjalankan pembersihan orphan .tmp.* sekali pada first-load per world per instance store
        /// di bawah WorldLockScope. Untuk isExplicitLoad=false (transaksi pada world baru yang belum ada di disk),
        /// tidak menandai world telah dibersihkan agar explicit first-load (termasuk P2A4_04) tetap membersihkan orphan.
        /// </summary>
        private void EnsureWorldOrphanCleanupUnlocked(string worldId, bool isExplicitLoad)
        {
            if (string.IsNullOrEmpty(worldId) || orphanCleanedWorlds.ContainsKey(worldId))
                return;

            string worldPrimary = GetWorldFilePath(worldId);
            if (!isExplicitLoad && !File.Exists(worldPrimary))
                return;

            orphanCleanedWorlds[worldId] = 1;
            CleanupOrphanTempFiles(worldPrimary);

            string playerDir = GetPlayerWorldDirectory(worldId);
            if (!string.IsNullOrEmpty(playerDir) && Directory.Exists(playerDir))
            {
                try
                {
                    OrphanCleanupScanCount++;
                    string[] playerOrphans = Directory.GetFiles(playerDir, "player_*.tmp.*");
                    for (int i = 0; i < playerOrphans.Length; i++)
                        TryDeleteFileQuietly(playerOrphans[i]);
                }
                catch (Exception)
                {
                    // Non-fatal cleanup.
                }
            }
        }

        private void CleanupOrphanTempFiles(string primaryPath)
        {
            if (string.IsNullOrEmpty(primaryPath))
                return;

            string dir = Path.GetDirectoryName(primaryPath);
            string fileName = Path.GetFileName(primaryPath);
            if (string.IsNullOrEmpty(dir) || string.IsNullOrEmpty(fileName) || !Directory.Exists(dir))
                return;

            try
            {
                OrphanCleanupScanCount++;
                string[] orphans = Directory.GetFiles(dir, fileName + ".tmp.*");
                for (int i = 0; i < orphans.Length; i++)
                    TryDeleteFileQuietly(orphans[i]);
            }
            catch (Exception)
            {
                // Non-fatal cleanup.
            }
        }

        private static void TryDeleteFileQuietly(string path)
        {
            if (string.IsNullOrEmpty(path))
                return;

            try
            {
                if (File.Exists(path))
                    File.Delete(path);
            }
            catch (Exception)
            {
                // Non-fatal cleanup.
            }
        }

        private WorldLockEntry GetWorldLockEntry(string worldId)
        {
            string key = environmentRootDirectory + "|" + worldId;
            return WorldLocks.GetOrAdd(key, _ => new WorldLockEntry());
        }

        private static bool IsPathWithinDirectory(string rootDir, string candidatePath)
        {
            string fullRoot = Path.GetFullPath(rootDir);
            if (!fullRoot.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal))
                fullRoot += Path.DirectorySeparatorChar;

            string fullCandidate = Path.GetFullPath(candidatePath);
            return fullCandidate.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase);
        }

        private StoreLoadResult<WorldState> RecordWorldLoad(StoreLoadResult<WorldState> res)
        {
            LastWorldOperationStatus = res.Status;
            LastDiagnosticMessage = res.DiagnosticMessage;
            return res;
        }

        private StoreSaveResult<WorldState> RecordWorldSave(StoreSaveResult<WorldState> res)
        {
            LastWorldOperationStatus = res.Status;
            LastDiagnosticMessage = res.DiagnosticMessage;
            return res;
        }

        private StoreLoadResult<PlayerState> RecordPlayerLoad(StoreLoadResult<PlayerState> res)
        {
            LastPlayerOperationStatus = res.Status;
            LastDiagnosticMessage = res.DiagnosticMessage;
            return res;
        }

        private StoreSaveResult<PlayerState> RecordPlayerSave(StoreSaveResult<PlayerState> res)
        {
            LastPlayerOperationStatus = res.Status;
            LastDiagnosticMessage = res.DiagnosticMessage;
            return res;
        }

        private sealed class WorldLockScope : IDisposable
        {
            private WorldLockEntry entry;
            private FileStream osLockStream;

            public WorldLockScope(WorldLockEntry entry, FileStream osLockStream)
            {
                this.entry = entry;
                this.osLockStream = osLockStream;
            }

            public void Dispose()
            {
                // Jangan pernah menghapus file lock saat release; cukup tutup FileStream OS dan lepas BusyFlag.
                FileStream stream = Interlocked.Exchange(ref osLockStream, null);
                stream?.Dispose();

                WorldLockEntry target = Interlocked.Exchange(ref entry, null);
                if (target != null)
                    Interlocked.Exchange(ref target.BusyFlag, 0);
            }
        }
    }
}
