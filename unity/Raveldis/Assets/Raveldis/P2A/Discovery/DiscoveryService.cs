using System;
using System.Collections.Generic;

namespace Raveldis.P2A.Discovery
{
    /// <summary>
    /// Layanan domain pure-C# untuk bukti pribadi (Personal Proof), state machine papan publik
    /// (Unreported -> NorthReported -> TwoWayVerified -> RopeInstalled), transaksi world-first,
    /// dan rekonsiliasi idempoten PlayerState terhadap WorldState.
    /// </summary>
    public sealed class DiscoveryService
    {
        public const int MaxIdentifierLength = 32;
        public const int MaxDisplayNameLength = 18;

        private readonly IWorldStateStore store;
        private readonly IPersistentWorldStateStore persistentStore;
        private readonly ITransactionalWorldStateStore transactionalStore;
        private readonly Func<DateTime> utcClock;
        private readonly Action<AtomicWriteStage, string> transactionFaultHook;

        public IWorldStateStore Store => store;

        public DiscoveryService(
            IWorldStateStore store = null,
            Func<DateTime> utcClock = null,
            Action<AtomicWriteStage, string> transactionFaultHook = null)
        {
            this.store = store ?? InMemoryWorldSessionStore.Shared;
            this.persistentStore = this.store as IPersistentWorldStateStore;
            this.transactionalStore = this.store as ITransactionalWorldStateStore;
            this.utcClock = utcClock ?? (() => DateTime.UtcNow);
            this.transactionFaultHook = transactionFaultHook;
        }

        /// <summary>
        /// Rekonsiliasi idempoten antara PlayerState dan WorldState (pemulihan pasca transaksi terputus).
        /// Jika WorldState sudah mencatat kredit pemain pada revisi lebih baru dari LastSyncedWorldRevision,
        /// SubmittedRoles, bukti terkait, dan LastSyncedWorldRevision disinkronkan secara idempoten.
        /// </summary>
        public PlayerState ReconcilePlayerWithWorld(string worldId, string playerId)
        {
            return ReconcilePlayerWithWorld(worldId, playerId, out _);
        }

        public PlayerState ReconcilePlayerWithWorld(string worldId, string playerId, out StoreOperationStatus saveStatus)
        {
            saveStatus = StoreOperationStatus.Ok;
            string safeWorldId = SanitizeIdentifier(worldId);
            string safePlayerId = SanitizeIdentifier(playerId);
            if (string.IsNullOrEmpty(safeWorldId) || string.IsNullOrEmpty(safePlayerId))
            {
                saveStatus = StoreOperationStatus.InvalidIdentifier;
                return PlayerState.CreateDefault(string.Empty, string.Empty);
            }

            WorldState world = LoadWorldInternal(safeWorldId, out StoreOperationStatus worldStatus, out bool worldReadOnly);
            if (worldStatus == StoreOperationStatus.StoreBusy || worldStatus == StoreOperationStatus.IoError)
            {
                saveStatus = worldStatus;
                return PlayerState.CreateDefault(safeWorldId, safePlayerId);
            }

            PlayerState player = LoadPlayerInternal(safeWorldId, safePlayerId, out StoreOperationStatus playerStatus, out bool playerReadOnly);
            if (playerStatus == StoreOperationStatus.StoreBusy || playerStatus == StoreOperationStatus.IoError)
            {
                saveStatus = playerStatus;
                return player;
            }

            bool mutated = ApplyIdempotentReconciliation(world, player);
            if (mutated && !worldReadOnly && !playerReadOnly)
            {
                player.UpdatedAtUtc = FormatUtcNow();
                saveStatus = SavePlayerInternal(player);
            }

            return player.Clone();
        }

        public PersonalProofResult RecordPersonalProof(
            string worldId,
            string playerId,
            ProofDirection direction,
            string displayName = null)
        {
            string safeWorldId = SanitizeIdentifier(worldId);
            string safePlayerId = SanitizeIdentifier(playerId);
            if (string.IsNullOrEmpty(safeWorldId) || string.IsNullOrEmpty(safePlayerId))
            {
                return new PersonalProofResult(
                    DiscoveryOutcome.RejectedInvalidArgument,
                    direction,
                    newlyRecorded: false,
                    hasNorthProof: false,
                    hasSouthProof: false,
                    playerSnapshot: null);
            }

            PlayerState player = LoadPlayerInternal(safeWorldId, safePlayerId, out StoreOperationStatus loadStatus, out bool playerReadOnly);
            if (loadStatus == StoreOperationStatus.StoreBusy)
            {
                return new PersonalProofResult(
                    DiscoveryOutcome.RejectedStoreBusy,
                    direction,
                    newlyRecorded: false,
                    hasNorthProof: false,
                    hasSouthProof: false,
                    playerSnapshot: null);
            }

            if (loadStatus == StoreOperationStatus.ReadOnlyFutureSchema || playerReadOnly)
            {
                return new PersonalProofResult(
                    DiscoveryOutcome.RejectedReadOnlyFutureSchema,
                    direction,
                    newlyRecorded: false,
                    hasNorthProof: player.HasNorthProof,
                    hasSouthProof: player.HasSouthProof,
                    playerSnapshot: player.Clone());
            }

            if (!string.IsNullOrWhiteSpace(displayName))
                player.DisplayName = SanitizeDisplayName(displayName);

            bool alreadyHad = direction == ProofDirection.North ? player.HasNorthProof : player.HasSouthProof;
            if (alreadyHad)
            {
                return new PersonalProofResult(
                    DiscoveryOutcome.AlreadyRecorded,
                    direction,
                    newlyRecorded: false,
                    hasNorthProof: player.HasNorthProof,
                    hasSouthProof: player.HasSouthProof,
                    playerSnapshot: player.Clone());
            }

            if (direction == ProofDirection.North)
                player.HasNorthProof = true;
            else
                player.HasSouthProof = true;

            player.UpdatedAtUtc = FormatUtcNow();
            StoreOperationStatus saveStatus = SavePlayerInternal(player);
            if (saveStatus == StoreOperationStatus.StoreBusy)
            {
                return new PersonalProofResult(
                    DiscoveryOutcome.RejectedStoreBusy,
                    direction,
                    newlyRecorded: false,
                    hasNorthProof: false,
                    hasSouthProof: false,
                    playerSnapshot: null);
            }

            if (saveStatus == StoreOperationStatus.ReadOnlyFutureSchema)
            {
                return new PersonalProofResult(
                    DiscoveryOutcome.RejectedReadOnlyFutureSchema,
                    direction,
                    newlyRecorded: false,
                    hasNorthProof: false,
                    hasSouthProof: false,
                    playerSnapshot: null);
            }

            if (saveStatus != StoreOperationStatus.Ok)
            {
                return new PersonalProofResult(
                    DiscoveryOutcome.RejectedStoreFailure,
                    direction,
                    newlyRecorded: false,
                    hasNorthProof: false,
                    hasSouthProof: false,
                    playerSnapshot: null);
            }

            return new PersonalProofResult(
                DiscoveryOutcome.Success,
                direction,
                newlyRecorded: true,
                hasNorthProof: player.HasNorthProof,
                hasSouthProof: player.HasSouthProof,
                playerSnapshot: player.Clone());
        }

        public BoardSubmissionResult SubmitNorthReport(
            string worldId,
            string playerId,
            string displayName = null,
            int? expectedRevision = null)
        {
            string safeWorldId = SanitizeIdentifier(worldId);
            string safePlayerId = SanitizeIdentifier(playerId);
            if (string.IsNullOrEmpty(safeWorldId) || string.IsNullOrEmpty(safePlayerId))
            {
                return new BoardSubmissionResult(
                    DiscoveryOutcome.RejectedInvalidArgument,
                    succeeded: false,
                    mutatedWorld: false,
                    actionId: DiscoveryActionIds.ReportNorth,
                    routeStage: RouteStage.Unreported,
                    revision: 0,
                    message: "Identitas dunia atau pemain tidak valid.",
                    worldSnapshot: null,
                    playerSnapshot: null);
            }

            if (transactionalStore != null)
                return SubmitNorthReportTransactional(safeWorldId, safePlayerId, displayName, expectedRevision);

            WorldState world = LoadWorldInternal(safeWorldId, out StoreOperationStatus worldLoadStatus, out bool worldReadOnly);
            if (worldLoadStatus == StoreOperationStatus.StoreBusy)
                return BuildStoreRejection(DiscoveryOutcome.RejectedStoreBusy, DiscoveryActionIds.ReportNorth, world, null, "Penyimpanan dunia sedang sibuk. Coba lagi sesaat.");
            if (worldLoadStatus == StoreOperationStatus.ReadOnlyFutureSchema || worldReadOnly)
                return BuildStoreRejection(DiscoveryOutcome.RejectedReadOnlyFutureSchema, DiscoveryActionIds.ReportNorth, world, null, "Data dunia berasal dari versi lebih baru dan dibuka hanya-baca.");
            if (worldLoadStatus == StoreOperationStatus.IoError)
                return BuildStoreRejection(DiscoveryOutcome.RejectedStoreFailure, DiscoveryActionIds.ReportNorth, world, null, "Gagal membaca penyimpanan dunia.");

            PlayerState player = LoadPlayerInternal(safeWorldId, safePlayerId, out StoreOperationStatus playerLoadStatus, out bool playerReadOnly);
            if (playerLoadStatus == StoreOperationStatus.StoreBusy)
                return BuildStoreRejection(DiscoveryOutcome.RejectedStoreBusy, DiscoveryActionIds.ReportNorth, world, null, "Penyimpanan pemain sedang sibuk. Coba lagi sesaat.");
            if (playerLoadStatus == StoreOperationStatus.ReadOnlyFutureSchema || playerReadOnly)
                return BuildStoreRejection(DiscoveryOutcome.RejectedReadOnlyFutureSchema, DiscoveryActionIds.ReportNorth, world, player, "Data pemain berasal dari versi lebih baru dan dibuka hanya-baca.");
            if (playerLoadStatus == StoreOperationStatus.IoError)
                return BuildStoreRejection(DiscoveryOutcome.RejectedStoreFailure, DiscoveryActionIds.ReportNorth, world, player, "Gagal membaca penyimpanan profil.");

            if (ApplyIdempotentReconciliation(world, player))
            {
                player.UpdatedAtUtc = FormatUtcNow();
                StoreOperationStatus preReconcileStatus = SavePlayerInternal(player);
                if (preReconcileStatus == StoreOperationStatus.StoreBusy)
                    return BuildStoreRejection(DiscoveryOutcome.RejectedStoreBusy, DiscoveryActionIds.ReportNorth, world, player, "Penyimpanan pemain sedang sibuk saat menyelaraskan profil.");
                if (preReconcileStatus == StoreOperationStatus.ReadOnlyFutureSchema)
                    return BuildStoreRejection(DiscoveryOutcome.RejectedReadOnlyFutureSchema, DiscoveryActionIds.ReportNorth, world, player, "Data pemain berasal dari versi lebih baru dan dibuka hanya-baca.");
            }

            string resolvedName = ResolveDisplayName(displayName, player.DisplayName);

            int baseRevision = expectedRevision ?? world.Revision;
            if (world.Revision != baseRevision)
            {
                return new BoardSubmissionResult(
                    DiscoveryOutcome.RejectedStaleRevision,
                    succeeded: false,
                    mutatedWorld: false,
                    actionId: DiscoveryActionIds.ReportNorth,
                    routeStage: world.RouteStage,
                    revision: world.Revision,
                    message: "Status papan telah berubah. Periksa kembali catatan terbaru.",
                    worldSnapshot: world.Clone(),
                    playerSnapshot: player.Clone());
            }

            if (world.RouteStage != RouteStage.Unreported || world.FirstFinder != null)
            {
                string finderName = world.FirstFinder != null && !string.IsNullOrEmpty(world.FirstFinder.PrimaryDisplayName)
                    ? world.FirstFinder.PrimaryDisplayName
                    : PlayerState.DefaultDisplayName;
                string duplicateMsg = "Jalur utara sudah dicatat " + finderName + ".";
                return new BoardSubmissionResult(
                    DiscoveryOutcome.RejectedDuplicateSubmission,
                    succeeded: false,
                    mutatedWorld: false,
                    actionId: DiscoveryActionIds.ReportNorth,
                    routeStage: world.RouteStage,
                    revision: world.Revision,
                    message: duplicateMsg,
                    worldSnapshot: world.Clone(),
                    playerSnapshot: player.Clone());
            }

            if (player.HasSubmittedRole(DiscoveryActionIds.ReportNorth))
            {
                return new BoardSubmissionResult(
                    DiscoveryOutcome.RejectedDuplicateSubmission,
                    succeeded: false,
                    mutatedWorld: false,
                    actionId: DiscoveryActionIds.ReportNorth,
                    routeStage: world.RouteStage,
                    revision: world.Revision,
                    message: "Laporan utara sudah pernah diajukan.",
                    worldSnapshot: world.Clone(),
                    playerSnapshot: player.Clone());
            }

            if (!player.HasNorthProof)
            {
                return new BoardSubmissionResult(
                    DiscoveryOutcome.RejectedMissingProof,
                    succeeded: false,
                    mutatedWorld: false,
                    actionId: DiscoveryActionIds.ReportNorth,
                    routeStage: world.RouteStage,
                    revision: world.Revision,
                    message: "Belum ada bukti jalur utara lewat batu dan pulau.",
                    worldSnapshot: world.Clone(),
                    playerSnapshot: player.Clone());
            }

            string nowUtc = FormatUtcNow();
            WorldState candidateWorld = world.Clone();
            if (string.IsNullOrEmpty(candidateWorld.CreatedAtUtc))
                candidateWorld.CreatedAtUtc = nowUtc;

            candidateWorld.RouteStage = RouteStage.NorthReported;
            candidateWorld.Revision = baseRevision + 1;
            candidateWorld.UpdatedAtUtc = nowUtc;
            candidateWorld.FirstFinder = new ContributionCredit
            {
                Role = DiscoveryActionIds.ReportNorth,
                Members = new List<CreditMember> { new CreditMember(safePlayerId, resolvedName) },
                RecordedAtUtc = nowUtc,
                SubmissionKey = DiscoveryActionIds.ReportNorth + ":" + safeWorldId
            };
            candidateWorld.History.Add(new ContributionHistoryEntry
            {
                Seq = candidateWorld.Revision,
                EventType = DiscoveryActionIds.ReportNorth,
                ActorIds = new List<string> { safePlayerId },
                ActorNames = new List<string> { resolvedName },
                AtUtc = nowUtc,
                Detail = string.Empty
            });

            // Transaction safety (world-first): mutasi dunia via CAS wajib diterima sebelum mengubah PlayerState / kredit / feedback sukses.
            if (!TrySaveWorldInternal(candidateWorld, baseRevision, out WorldState committedWorld, out StoreOperationStatus saveStatus))
            {
                if (saveStatus == StoreOperationStatus.StoreBusy)
                    return BuildStoreRejection(DiscoveryOutcome.RejectedStoreBusy, DiscoveryActionIds.ReportNorth, world, player, "Penyimpanan dunia sedang sibuk. Coba lagi sesaat.");
                if (saveStatus == StoreOperationStatus.ReadOnlyFutureSchema)
                    return BuildStoreRejection(DiscoveryOutcome.RejectedReadOnlyFutureSchema, DiscoveryActionIds.ReportNorth, committedWorld ?? world, player, "Data dunia berasal dari versi lebih baru dan dibuka hanya-baca.");
                if (saveStatus != StoreOperationStatus.StaleRevision)
                    return BuildStoreRejection(DiscoveryOutcome.RejectedStoreFailure, DiscoveryActionIds.ReportNorth, committedWorld ?? world, player, "Gagal menyimpan perubahan papan dunia.");

                WorldState latest = committedWorld ?? store.LoadWorld(safeWorldId);
                return new BoardSubmissionResult(
                    DiscoveryOutcome.RejectedStaleRevision,
                    succeeded: false,
                    mutatedWorld: false,
                    actionId: DiscoveryActionIds.ReportNorth,
                    routeStage: latest.RouteStage,
                    revision: latest.Revision,
                    message: "Status papan telah berubah. Periksa kembali catatan terbaru.",
                    worldSnapshot: latest.Clone(),
                    playerSnapshot: player.Clone());
            }

            // Fault-injection hook opsional untuk pengujian interrupted transaction pasca commit world
            transactionFaultHook?.Invoke(AtomicWriteStage.AfterWorldCommitBeforePlayerSave, safeWorldId);

            player.DisplayName = resolvedName;
            if (!player.HasSubmittedRole(DiscoveryActionIds.ReportNorth))
                player.SubmittedRoles.Add(DiscoveryActionIds.ReportNorth);
            player.LastSyncedWorldRevision = Math.Max(player.LastSyncedWorldRevision, committedWorld.Revision);
            player.UpdatedAtUtc = nowUtc;
            StoreOperationStatus playerSaveStatus = SavePlayerInternal(player);
            bool playerSyncPending = playerSaveStatus != StoreOperationStatus.Ok;

            string successMsg = "Jalur utara dicatat " + resolvedName + ". Buktikan perjalanan pulang lewat batu dan pulau.";
            if (playerSyncPending)
                successMsg += " Sinkronisasi profil tertunda dan akan dipulihkan otomatis.";

            return new BoardSubmissionResult(
                DiscoveryOutcome.Success,
                succeeded: true,
                mutatedWorld: true,
                actionId: DiscoveryActionIds.ReportNorth,
                routeStage: committedWorld.RouteStage,
                revision: committedWorld.Revision,
                message: successMsg,
                worldSnapshot: committedWorld.Clone(),
                playerSnapshot: player.Clone(),
                playerSyncPending: playerSyncPending);
        }

        public BoardSubmissionResult SubmitSouthVerification(
            string worldId,
            string playerId,
            string displayName = null,
            int? expectedRevision = null)
        {
            string safeWorldId = SanitizeIdentifier(worldId);
            string safePlayerId = SanitizeIdentifier(playerId);
            if (string.IsNullOrEmpty(safeWorldId) || string.IsNullOrEmpty(safePlayerId))
            {
                return new BoardSubmissionResult(
                    DiscoveryOutcome.RejectedInvalidArgument,
                    succeeded: false,
                    mutatedWorld: false,
                    actionId: DiscoveryActionIds.VerifySouth,
                    routeStage: RouteStage.Unreported,
                    revision: 0,
                    message: "Identitas dunia atau pemain tidak valid.",
                    worldSnapshot: null,
                    playerSnapshot: null);
            }

            if (transactionalStore != null)
                return SubmitSouthVerificationTransactional(safeWorldId, safePlayerId, displayName, expectedRevision);

            WorldState world = LoadWorldInternal(safeWorldId, out StoreOperationStatus worldLoadStatus, out bool worldReadOnly);
            if (worldLoadStatus == StoreOperationStatus.StoreBusy)
                return BuildStoreRejection(DiscoveryOutcome.RejectedStoreBusy, DiscoveryActionIds.VerifySouth, world, null, "Penyimpanan dunia sedang sibuk. Coba lagi sesaat.");
            if (worldLoadStatus == StoreOperationStatus.ReadOnlyFutureSchema || worldReadOnly)
                return BuildStoreRejection(DiscoveryOutcome.RejectedReadOnlyFutureSchema, DiscoveryActionIds.VerifySouth, world, null, "Data dunia berasal dari versi lebih baru dan dibuka hanya-baca.");
            if (worldLoadStatus == StoreOperationStatus.IoError)
                return BuildStoreRejection(DiscoveryOutcome.RejectedStoreFailure, DiscoveryActionIds.VerifySouth, world, null, "Gagal membaca penyimpanan dunia.");

            PlayerState player = LoadPlayerInternal(safeWorldId, safePlayerId, out StoreOperationStatus playerLoadStatus, out bool playerReadOnly);
            if (playerLoadStatus == StoreOperationStatus.StoreBusy)
                return BuildStoreRejection(DiscoveryOutcome.RejectedStoreBusy, DiscoveryActionIds.VerifySouth, world, null, "Penyimpanan pemain sedang sibuk. Coba lagi sesaat.");
            if (playerLoadStatus == StoreOperationStatus.ReadOnlyFutureSchema || playerReadOnly)
                return BuildStoreRejection(DiscoveryOutcome.RejectedReadOnlyFutureSchema, DiscoveryActionIds.VerifySouth, world, player, "Data pemain berasal dari versi lebih baru dan dibuka hanya-baca.");
            if (playerLoadStatus == StoreOperationStatus.IoError)
                return BuildStoreRejection(DiscoveryOutcome.RejectedStoreFailure, DiscoveryActionIds.VerifySouth, world, player, "Gagal membaca penyimpanan profil.");

            if (ApplyIdempotentReconciliation(world, player))
            {
                player.UpdatedAtUtc = FormatUtcNow();
                StoreOperationStatus preReconcileStatus = SavePlayerInternal(player);
                if (preReconcileStatus == StoreOperationStatus.StoreBusy)
                    return BuildStoreRejection(DiscoveryOutcome.RejectedStoreBusy, DiscoveryActionIds.VerifySouth, world, player, "Penyimpanan pemain sedang sibuk saat menyelaraskan profil.");
                if (preReconcileStatus == StoreOperationStatus.ReadOnlyFutureSchema)
                    return BuildStoreRejection(DiscoveryOutcome.RejectedReadOnlyFutureSchema, DiscoveryActionIds.VerifySouth, world, player, "Data pemain berasal dari versi lebih baru dan dibuka hanya-baca.");
            }

            string resolvedName = ResolveDisplayName(displayName, player.DisplayName);

            int baseRevision = expectedRevision ?? world.Revision;
            if (world.Revision != baseRevision)
            {
                return new BoardSubmissionResult(
                    DiscoveryOutcome.RejectedStaleRevision,
                    succeeded: false,
                    mutatedWorld: false,
                    actionId: DiscoveryActionIds.VerifySouth,
                    routeStage: world.RouteStage,
                    revision: world.Revision,
                    message: "Status papan telah berubah. Periksa kembali catatan terbaru.",
                    worldSnapshot: world.Clone(),
                    playerSnapshot: player.Clone());
            }

            if (world.RouteStage == RouteStage.Unreported || world.FirstFinder == null)
            {
                return new BoardSubmissionResult(
                    DiscoveryOutcome.RejectedWrongStage,
                    succeeded: false,
                    mutatedWorld: false,
                    actionId: DiscoveryActionIds.VerifySouth,
                    routeStage: world.RouteStage,
                    revision: world.Revision,
                    message: "Papan masih kosong. Laporkan lintasan di Papan Utara dulu.",
                    worldSnapshot: world.Clone(),
                    playerSnapshot: player.Clone());
            }

            if (world.RouteStage >= RouteStage.TwoWayVerified || world.VerifiedReturn != null)
            {
                string finderName = world.FirstFinder != null && !string.IsNullOrEmpty(world.FirstFinder.PrimaryDisplayName)
                    ? world.FirstFinder.PrimaryDisplayName
                    : PlayerState.DefaultDisplayName;
                string verifierName = world.VerifiedReturn != null && !string.IsNullOrEmpty(world.VerifiedReturn.PrimaryDisplayName)
                    ? world.VerifiedReturn.PrimaryDisplayName
                    : PlayerState.DefaultDisplayName;
                string duplicateMsg = "Jalur dua arah sah. Penemu " + finderName + ", pemeriksa " + verifierName + ".";
                return new BoardSubmissionResult(
                    DiscoveryOutcome.RejectedDuplicateSubmission,
                    succeeded: false,
                    mutatedWorld: false,
                    actionId: DiscoveryActionIds.VerifySouth,
                    routeStage: world.RouteStage,
                    revision: world.Revision,
                    message: duplicateMsg,
                    worldSnapshot: world.Clone(),
                    playerSnapshot: player.Clone());
            }

            if (player.HasSubmittedRole(DiscoveryActionIds.VerifySouth))
            {
                return new BoardSubmissionResult(
                    DiscoveryOutcome.RejectedDuplicateSubmission,
                    succeeded: false,
                    mutatedWorld: false,
                    actionId: DiscoveryActionIds.VerifySouth,
                    routeStage: world.RouteStage,
                    revision: world.Revision,
                    message: "Verifikasi selatan sudah pernah diajukan.",
                    worldSnapshot: world.Clone(),
                    playerSnapshot: player.Clone());
            }

            if (!player.HasSouthProof)
            {
                return new BoardSubmissionResult(
                    DiscoveryOutcome.RejectedMissingProof,
                    succeeded: false,
                    mutatedWorld: false,
                    actionId: DiscoveryActionIds.VerifySouth,
                    routeStage: world.RouteStage,
                    revision: world.Revision,
                    message: "Belum ada bukti pulang ke selatan lewat batu dan pulau.",
                    worldSnapshot: world.Clone(),
                    playerSnapshot: player.Clone());
            }

            string nowUtc = FormatUtcNow();
            WorldState candidateWorld = world.Clone();
            if (string.IsNullOrEmpty(candidateWorld.CreatedAtUtc))
                candidateWorld.CreatedAtUtc = nowUtc;

            candidateWorld.RouteStage = RouteStage.TwoWayVerified;
            candidateWorld.Revision = baseRevision + 1;
            candidateWorld.UpdatedAtUtc = nowUtc;
            candidateWorld.VerifiedReturn = new ContributionCredit
            {
                Role = DiscoveryActionIds.VerifySouth,
                Members = new List<CreditMember> { new CreditMember(safePlayerId, resolvedName) },
                RecordedAtUtc = nowUtc,
                SubmissionKey = DiscoveryActionIds.VerifySouth + ":" + safeWorldId
            };
            candidateWorld.History.Add(new ContributionHistoryEntry
            {
                Seq = candidateWorld.Revision,
                EventType = DiscoveryActionIds.VerifySouth,
                ActorIds = new List<string> { safePlayerId },
                ActorNames = new List<string> { resolvedName },
                AtUtc = nowUtc,
                Detail = string.Empty
            });

            // Transaction safety (world-first): mutasi dunia via CAS wajib diterima sebelum mengubah PlayerState / kredit / feedback sukses.
            if (!TrySaveWorldInternal(candidateWorld, baseRevision, out WorldState committedWorld, out StoreOperationStatus saveStatus))
            {
                if (saveStatus == StoreOperationStatus.StoreBusy)
                    return BuildStoreRejection(DiscoveryOutcome.RejectedStoreBusy, DiscoveryActionIds.VerifySouth, world, player, "Penyimpanan dunia sedang sibuk. Coba lagi sesaat.");
                if (saveStatus == StoreOperationStatus.ReadOnlyFutureSchema)
                    return BuildStoreRejection(DiscoveryOutcome.RejectedReadOnlyFutureSchema, DiscoveryActionIds.VerifySouth, committedWorld ?? world, player, "Data dunia berasal dari versi lebih baru dan dibuka hanya-baca.");
                if (saveStatus != StoreOperationStatus.StaleRevision)
                    return BuildStoreRejection(DiscoveryOutcome.RejectedStoreFailure, DiscoveryActionIds.VerifySouth, committedWorld ?? world, player, "Gagal menyimpan perubahan papan dunia.");

                WorldState latest = committedWorld ?? store.LoadWorld(safeWorldId);
                return new BoardSubmissionResult(
                    DiscoveryOutcome.RejectedStaleRevision,
                    succeeded: false,
                    mutatedWorld: false,
                    actionId: DiscoveryActionIds.VerifySouth,
                    routeStage: latest.RouteStage,
                    revision: latest.Revision,
                    message: "Status papan telah berubah. Periksa kembali catatan terbaru.",
                    worldSnapshot: latest.Clone(),
                    playerSnapshot: player.Clone());
            }

            // Fault-injection hook opsional untuk pengujian interrupted transaction pasca commit world
            transactionFaultHook?.Invoke(AtomicWriteStage.AfterWorldCommitBeforePlayerSave, safeWorldId);

            player.DisplayName = resolvedName;
            if (!player.HasSubmittedRole(DiscoveryActionIds.VerifySouth))
                player.SubmittedRoles.Add(DiscoveryActionIds.VerifySouth);
            player.LastSyncedWorldRevision = Math.Max(player.LastSyncedWorldRevision, committedWorld.Revision);
            player.UpdatedAtUtc = nowUtc;
            StoreOperationStatus playerSaveStatus = SavePlayerInternal(player);
            bool playerSyncPending = playerSaveStatus != StoreOperationStatus.Ok;

            string firstFinderName = committedWorld.FirstFinder != null && !string.IsNullOrEmpty(committedWorld.FirstFinder.PrimaryDisplayName)
                ? committedWorld.FirstFinder.PrimaryDisplayName
                : PlayerState.DefaultDisplayName;

            string verifyMsg = "Jalur dua arah sah. Penemu " + firstFinderName + ", pemeriksa " + resolvedName + ".";
            if (playerSyncPending)
                verifyMsg += " Sinkronisasi profil tertunda dan akan dipulihkan otomatis.";

            return new BoardSubmissionResult(
                DiscoveryOutcome.Success,
                succeeded: true,
                mutatedWorld: true,
                actionId: DiscoveryActionIds.VerifySouth,
                routeStage: committedWorld.RouteStage,
                revision: committedWorld.Revision,
                message: verifyMsg,
                worldSnapshot: committedWorld.Clone(),
                playerSnapshot: player.Clone(),
                playerSyncPending: playerSyncPending);
        }

        public BoardSubmissionResult PickupRope(
            string worldId,
            string playerId,
            string displayName = null)
        {
            string safeWorldId = SanitizeIdentifier(worldId);
            string safePlayerId = SanitizeIdentifier(playerId);
            if (string.IsNullOrEmpty(safeWorldId) || string.IsNullOrEmpty(safePlayerId))
            {
                return new BoardSubmissionResult(
                    DiscoveryOutcome.RejectedInvalidArgument,
                    succeeded: false,
                    mutatedWorld: false,
                    actionId: DiscoveryActionIds.PickupRope,
                    routeStage: RouteStage.Unreported,
                    revision: 0,
                    message: "Identitas dunia atau pemain tidak valid.",
                    worldSnapshot: null,
                    playerSnapshot: null);
            }

            if (transactionalStore != null)
                return PickupRopeTransactional(safeWorldId, safePlayerId, displayName);

            WorldState world = LoadWorldInternal(safeWorldId, out StoreOperationStatus worldLoadStatus, out bool worldReadOnly);
            if (worldLoadStatus == StoreOperationStatus.StoreBusy)
                return BuildStoreRejection(DiscoveryOutcome.RejectedStoreBusy, DiscoveryActionIds.PickupRope, world, null, "Penyimpanan dunia sedang sibuk. Gulungan tali belum diambil.");
            if (worldLoadStatus == StoreOperationStatus.ReadOnlyFutureSchema || worldReadOnly)
                return BuildStoreRejection(DiscoveryOutcome.RejectedReadOnlyFutureSchema, DiscoveryActionIds.PickupRope, world, null, "Data dunia berasal dari versi lebih baru dan dibuka hanya-baca.");
            if (worldLoadStatus == StoreOperationStatus.IoError)
                return BuildStoreRejection(DiscoveryOutcome.RejectedStoreFailure, DiscoveryActionIds.PickupRope, world, null, "Gagal membaca penyimpanan dunia. Gulungan tali belum diambil.");

            PlayerState player = LoadPlayerInternal(safeWorldId, safePlayerId, out StoreOperationStatus playerLoadStatus, out bool playerReadOnly);
            if (playerLoadStatus == StoreOperationStatus.StoreBusy)
                return BuildStoreRejection(DiscoveryOutcome.RejectedStoreBusy, DiscoveryActionIds.PickupRope, world, null, "Penyimpanan profil sedang sibuk. Gulungan tali belum diambil.");
            if (playerLoadStatus == StoreOperationStatus.ReadOnlyFutureSchema || playerReadOnly)
                return BuildStoreRejection(DiscoveryOutcome.RejectedReadOnlyFutureSchema, DiscoveryActionIds.PickupRope, world, player, "Data profil berasal dari versi lebih baru dan dibuka hanya-baca.");
            if (playerLoadStatus == StoreOperationStatus.IoError)
                return BuildStoreRejection(DiscoveryOutcome.RejectedStoreFailure, DiscoveryActionIds.PickupRope, world, player, "Gagal membaca penyimpanan profil. Gulungan tali belum diambil.");

            if (ApplyIdempotentReconciliation(world, player))
            {
                player.UpdatedAtUtc = FormatUtcNow();
                StoreOperationStatus preReconcileStatus = SavePlayerInternal(player);
                if (preReconcileStatus == StoreOperationStatus.StoreBusy)
                    return BuildStoreRejection(DiscoveryOutcome.RejectedStoreBusy, DiscoveryActionIds.PickupRope, world, player, "Penyimpanan profil sedang sibuk saat menyelaraskan data.");
                if (preReconcileStatus == StoreOperationStatus.ReadOnlyFutureSchema)
                    return BuildStoreRejection(DiscoveryOutcome.RejectedReadOnlyFutureSchema, DiscoveryActionIds.PickupRope, world, player, "Data profil berasal dari versi lebih baru dan dibuka hanya-baca.");
                if (preReconcileStatus != StoreOperationStatus.Ok)
                    return BuildStoreRejection(DiscoveryOutcome.RejectedStoreFailure, DiscoveryActionIds.PickupRope, world, player, "Gagal menyelaraskan profil sebelum mengambil tali.");
            }

            if (world.RouteStage >= RouteStage.RopeInstalled || world.RopeInstalled != null)
            {
                return new BoardSubmissionResult(
                    DiscoveryOutcome.RejectedDuplicateSubmission,
                    succeeded: false,
                    mutatedWorld: false,
                    actionId: DiscoveryActionIds.PickupRope,
                    routeStage: world.RouteStage,
                    revision: world.Revision,
                    message: "Jalur tali sudah terpasang di seberang sungai.",
                    worldSnapshot: world.Clone(),
                    playerSnapshot: player.Clone());
            }

            if (world.RouteStage != RouteStage.TwoWayVerified)
            {
                return new BoardSubmissionResult(
                    DiscoveryOutcome.RejectedWrongStage,
                    succeeded: false,
                    mutatedWorld: false,
                    actionId: DiscoveryActionIds.PickupRope,
                    routeStage: world.RouteStage,
                    revision: world.Revision,
                    message: "Jalur dua arah belum disahkan. Sahkan laporan di Papan Selatan dahulu.",
                    worldSnapshot: world.Clone(),
                    playerSnapshot: player.Clone());
            }

            if (player.CarryingRope)
            {
                return new BoardSubmissionResult(
                    DiscoveryOutcome.AlreadyRecorded,
                    succeeded: false,
                    mutatedWorld: false,
                    actionId: DiscoveryActionIds.PickupRope,
                    routeStage: world.RouteStage,
                    revision: world.Revision,
                    message: "Kamu sudah membawa gulungan tali. Pasang jalur penyeberangan di Papan Selatan.",
                    worldSnapshot: world.Clone(),
                    playerSnapshot: player.Clone());
            }

            string resolvedName = ResolveDisplayName(displayName, player.DisplayName);
            PlayerState candidatePlayer = player.Clone();
            candidatePlayer.DisplayName = resolvedName;
            candidatePlayer.CarryingRope = true;
            candidatePlayer.UpdatedAtUtc = FormatUtcNow();

            // Pengambilan tali HANYA menyimpan PlayerState secara atomik dan TIDAK mengubah WorldState.Revision.
            StoreOperationStatus saveStatus = SavePlayerInternal(candidatePlayer);
            if (saveStatus == StoreOperationStatus.StoreBusy)
                return BuildStoreRejection(DiscoveryOutcome.RejectedStoreBusy, DiscoveryActionIds.PickupRope, world, player, "Penyimpanan profil sedang sibuk. Gulungan tali belum diambil.");
            if (saveStatus == StoreOperationStatus.ReadOnlyFutureSchema)
                return BuildStoreRejection(DiscoveryOutcome.RejectedReadOnlyFutureSchema, DiscoveryActionIds.PickupRope, world, player, "Data profil berasal dari versi lebih baru dan dibuka hanya-baca.");
            if (saveStatus != StoreOperationStatus.Ok)
                return BuildStoreRejection(DiscoveryOutcome.RejectedStoreFailure, DiscoveryActionIds.PickupRope, world, player, "Gagal menyimpan pengambilan tali. Coba lagi.");

            return new BoardSubmissionResult(
                DiscoveryOutcome.Success,
                succeeded: true,
                mutatedWorld: false,
                actionId: DiscoveryActionIds.PickupRope,
                routeStage: world.RouteStage,
                revision: world.Revision,
                message: "Gulungan tali siap digunakan. Pasang jalur penyeberangan di Papan Selatan.",
                worldSnapshot: world.Clone(),
                playerSnapshot: candidatePlayer.Clone());
        }

        public BoardSubmissionResult InstallRope(
            string worldId,
            string playerId,
            string displayName = null,
            int? expectedRevision = null)
        {
            string safeWorldId = SanitizeIdentifier(worldId);
            string safePlayerId = SanitizeIdentifier(playerId);
            if (string.IsNullOrEmpty(safeWorldId) || string.IsNullOrEmpty(safePlayerId))
            {
                return new BoardSubmissionResult(
                    DiscoveryOutcome.RejectedInvalidArgument,
                    succeeded: false,
                    mutatedWorld: false,
                    actionId: DiscoveryActionIds.InstallRope,
                    routeStage: RouteStage.Unreported,
                    revision: 0,
                    message: "Identitas dunia atau pemain tidak valid.",
                    worldSnapshot: null,
                    playerSnapshot: null);
            }

            if (transactionalStore != null)
                return InstallRopeTransactional(safeWorldId, safePlayerId, displayName, expectedRevision);

            WorldState world = LoadWorldInternal(safeWorldId, out StoreOperationStatus worldLoadStatus, out bool worldReadOnly);
            if (worldLoadStatus == StoreOperationStatus.StoreBusy)
                return BuildStoreRejection(DiscoveryOutcome.RejectedStoreBusy, DiscoveryActionIds.InstallRope, world, null, "Penyimpanan dunia sedang sibuk. Pemasangan jalur tali dibatalkan.");
            if (worldLoadStatus == StoreOperationStatus.ReadOnlyFutureSchema || worldReadOnly)
                return BuildStoreRejection(DiscoveryOutcome.RejectedReadOnlyFutureSchema, DiscoveryActionIds.InstallRope, world, null, "Data dunia berasal dari versi lebih baru dan dibuka hanya-baca.");
            if (worldLoadStatus == StoreOperationStatus.IoError)
                return BuildStoreRejection(DiscoveryOutcome.RejectedStoreFailure, DiscoveryActionIds.InstallRope, world, null, "Gagal membaca penyimpanan dunia. Jalur tali belum dipasang.");

            PlayerState player = LoadPlayerInternal(safeWorldId, safePlayerId, out StoreOperationStatus playerLoadStatus, out bool playerReadOnly);
            if (playerLoadStatus == StoreOperationStatus.StoreBusy)
                return BuildStoreRejection(DiscoveryOutcome.RejectedStoreBusy, DiscoveryActionIds.InstallRope, world, null, "Penyimpanan profil sedang sibuk. Jalur tali belum dipasang.");
            if (playerLoadStatus == StoreOperationStatus.ReadOnlyFutureSchema || playerReadOnly)
                return BuildStoreRejection(DiscoveryOutcome.RejectedReadOnlyFutureSchema, DiscoveryActionIds.InstallRope, world, player, "Data profil berasal dari versi lebih baru dan dibuka hanya-baca.");
            if (playerLoadStatus == StoreOperationStatus.IoError)
                return BuildStoreRejection(DiscoveryOutcome.RejectedStoreFailure, DiscoveryActionIds.InstallRope, world, player, "Gagal membaca penyimpanan profil. Jalur tali belum dipasang.");

            // Jika profil lain sudah memasang tali di world terbaru, rekonsiliasi akan membersihkan CarryingRope secara otomatis
            if (ApplyIdempotentReconciliation(world, player))
            {
                player.UpdatedAtUtc = FormatUtcNow();
                StoreOperationStatus preReconcileStatus = SavePlayerInternal(player);
                if (preReconcileStatus == StoreOperationStatus.StoreBusy)
                    return BuildStoreRejection(DiscoveryOutcome.RejectedStoreBusy, DiscoveryActionIds.InstallRope, world, player, "Penyimpanan profil sedang sibuk saat menyelaraskan data.");
                if (preReconcileStatus == StoreOperationStatus.ReadOnlyFutureSchema)
                    return BuildStoreRejection(DiscoveryOutcome.RejectedReadOnlyFutureSchema, DiscoveryActionIds.InstallRope, world, player, "Data profil berasal dari versi lebih baru dan dibuka hanya-baca.");
            }

            string resolvedName = ResolveDisplayName(displayName, player.DisplayName);

            int baseRevision = expectedRevision ?? world.Revision;
            if (world.Revision != baseRevision)
            {
                string staleMsg = world.RouteStage >= RouteStage.RopeInstalled && world.RopeInstalled != null
                    ? "Jalur tali sudah dipasang " + (string.IsNullOrEmpty(world.RopeInstalled.PrimaryDisplayName) ? PlayerState.DefaultDisplayName : world.RopeInstalled.PrimaryDisplayName) + "."
                    : "Status papan telah berubah. Periksa kembali catatan terbaru.";

                return new BoardSubmissionResult(
                    DiscoveryOutcome.RejectedStaleRevision,
                    succeeded: false,
                    mutatedWorld: false,
                    actionId: DiscoveryActionIds.InstallRope,
                    routeStage: world.RouteStage,
                    revision: world.Revision,
                    message: staleMsg,
                    worldSnapshot: world.Clone(),
                    playerSnapshot: player.Clone());
            }

            if (world.RouteStage >= RouteStage.RopeInstalled || world.RopeInstalled != null)
            {
                string installerName = world.RopeInstalled != null && !string.IsNullOrEmpty(world.RopeInstalled.PrimaryDisplayName)
                    ? world.RopeInstalled.PrimaryDisplayName
                    : PlayerState.DefaultDisplayName;
                return new BoardSubmissionResult(
                    DiscoveryOutcome.RejectedDuplicateSubmission,
                    succeeded: false,
                    mutatedWorld: false,
                    actionId: DiscoveryActionIds.InstallRope,
                    routeStage: world.RouteStage,
                    revision: world.Revision,
                    message: "Jalur tali sudah dipasang " + installerName + ".",
                    worldSnapshot: world.Clone(),
                    playerSnapshot: player.Clone());
            }

            if (world.RouteStage != RouteStage.TwoWayVerified || world.FirstFinder == null || world.VerifiedReturn == null)
            {
                return new BoardSubmissionResult(
                    DiscoveryOutcome.RejectedWrongStage,
                    succeeded: false,
                    mutatedWorld: false,
                    actionId: DiscoveryActionIds.InstallRope,
                    routeStage: world.RouteStage,
                    revision: world.Revision,
                    message: "Jalur dua arah harus disahkan dahulu sebelum memasang tali.",
                    worldSnapshot: world.Clone(),
                    playerSnapshot: player.Clone());
            }

            if (player.HasSubmittedRole(DiscoveryActionIds.InstallRope))
            {
                return new BoardSubmissionResult(
                    DiscoveryOutcome.RejectedDuplicateSubmission,
                    succeeded: false,
                    mutatedWorld: false,
                    actionId: DiscoveryActionIds.InstallRope,
                    routeStage: world.RouteStage,
                    revision: world.Revision,
                    message: "Pemasangan jalur tali sudah pernah dicatat.",
                    worldSnapshot: world.Clone(),
                    playerSnapshot: player.Clone());
            }

            if (!player.CarryingRope)
            {
                return new BoardSubmissionResult(
                    DiscoveryOutcome.RejectedMissingProof,
                    succeeded: false,
                    mutatedWorld: false,
                    actionId: DiscoveryActionIds.InstallRope,
                    routeStage: world.RouteStage,
                    revision: world.Revision,
                    message: "Ambil gulungan tali di dekat gerobak kayu terlebih dahulu.",
                    worldSnapshot: world.Clone(),
                    playerSnapshot: player.Clone());
            }

            string nowUtc = FormatUtcNow();
            WorldState candidateWorld = world.Clone();
            if (string.IsNullOrEmpty(candidateWorld.CreatedAtUtc))
                candidateWorld.CreatedAtUtc = nowUtc;

            candidateWorld.RouteStage = RouteStage.RopeInstalled;
            candidateWorld.Revision = baseRevision + 1;
            candidateWorld.UpdatedAtUtc = nowUtc;
            candidateWorld.RopeInstalled = new ContributionCredit
            {
                Role = DiscoveryActionIds.InstallRope,
                Members = new List<CreditMember> { new CreditMember(safePlayerId, resolvedName) },
                RecordedAtUtc = nowUtc,
                SubmissionKey = DiscoveryActionIds.InstallRope + ":" + safeWorldId
            };
            candidateWorld.History.Add(new ContributionHistoryEntry
            {
                Seq = candidateWorld.Revision,
                EventType = DiscoveryActionIds.InstallRope,
                ActorIds = new List<string> { safePlayerId },
                ActorNames = new List<string> { resolvedName },
                AtUtc = nowUtc,
                Detail = string.Empty
            });

            // Transaction safety (world-first): CAS disk wajib berhasil sebelum mengonsumsi CarryingRope atau membangun jembatan.
            if (!TrySaveWorldInternal(candidateWorld, baseRevision, out WorldState committedWorld, out StoreOperationStatus saveStatus))
            {
                if (saveStatus == StoreOperationStatus.StoreBusy)
                    return BuildStoreRejection(DiscoveryOutcome.RejectedStoreBusy, DiscoveryActionIds.InstallRope, world, player, "Penyimpanan dunia sedang sibuk. Jalur tali belum dipasang.");
                if (saveStatus == StoreOperationStatus.ReadOnlyFutureSchema)
                    return BuildStoreRejection(DiscoveryOutcome.RejectedReadOnlyFutureSchema, DiscoveryActionIds.InstallRope, committedWorld ?? world, player, "Data dunia berasal dari versi lebih baru dan dibuka hanya-baca.");
                if (saveStatus != StoreOperationStatus.StaleRevision)
                    return BuildStoreRejection(DiscoveryOutcome.RejectedStoreFailure, DiscoveryActionIds.InstallRope, committedWorld ?? world, player, "Gagal menyimpan pemasangan jalur tali. Gulungan tali tetap disimpan.");

                WorldState latest = committedWorld ?? store.LoadWorld(safeWorldId);
                if (latest != null && ApplyIdempotentReconciliation(latest, player))
                {
                    player.UpdatedAtUtc = FormatUtcNow();
                    SavePlayerInternal(player);
                }

                string conflictMsg = latest != null && latest.RouteStage >= RouteStage.RopeInstalled && latest.RopeInstalled != null
                    ? "Jalur tali sudah dipasang " + (string.IsNullOrEmpty(latest.RopeInstalled.PrimaryDisplayName) ? PlayerState.DefaultDisplayName : latest.RopeInstalled.PrimaryDisplayName) + "."
                    : "Status papan telah berubah. Periksa kembali catatan terbaru.";

                return new BoardSubmissionResult(
                    DiscoveryOutcome.RejectedStaleRevision,
                    succeeded: false,
                    mutatedWorld: false,
                    actionId: DiscoveryActionIds.InstallRope,
                    routeStage: latest != null ? latest.RouteStage : world.RouteStage,
                    revision: latest != null ? latest.Revision : world.Revision,
                    message: conflictMsg,
                    worldSnapshot: latest != null ? latest.Clone() : world.Clone(),
                    playerSnapshot: player.Clone());
            }

            // Fault-injection hook opsional untuk pengujian interrupted transaction pasca commit world
            transactionFaultHook?.Invoke(AtomicWriteStage.AfterWorldCommitBeforePlayerSave, safeWorldId);

            player.DisplayName = resolvedName;
            player.CarryingRope = false;
            if (!player.HasSubmittedRole(DiscoveryActionIds.InstallRope))
                player.SubmittedRoles.Add(DiscoveryActionIds.InstallRope);
            player.LastSyncedWorldRevision = Math.Max(player.LastSyncedWorldRevision, committedWorld.Revision);
            player.UpdatedAtUtc = nowUtc;
            StoreOperationStatus playerSaveStatus = SavePlayerInternal(player);
            bool playerSyncPending = playerSaveStatus != StoreOperationStatus.Ok;

            string installMsg = "Jalur tali terpasang oleh " + resolvedName + ". Lintasan aman siap dilalui meski arus tinggi.";
            if (playerSyncPending)
                installMsg += " Sinkronisasi profil tertunda dan akan dipulihkan otomatis.";

            return new BoardSubmissionResult(
                DiscoveryOutcome.Success,
                succeeded: true,
                mutatedWorld: true,
                actionId: DiscoveryActionIds.InstallRope,
                routeStage: committedWorld.RouteStage,
                revision: committedWorld.Revision,
                message: installMsg,
                worldSnapshot: committedWorld.Clone(),
                playerSnapshot: player.Clone(),
                playerSyncPending: playerSyncPending);
        }

        public const double PaperBoatRiverCycleSeconds = 12.0;
        public const double PaperBoatLaunchOpenCutoffSeconds = 8.0;

        /// <summary>
        /// Memeriksa perahu kertas di dermaga Hulu Laren.
        /// Hanya memutasi PlayerState.InspectedBoats = true; tidak pernah memutasi WorldState atau Revision.
        /// </summary>
        public BoardSubmissionResult InspectPaperBoats(
            string worldId,
            string playerId,
            string displayName = null)
        {
            string safeWorldId = SanitizeIdentifier(worldId);
            string safePlayerId = SanitizeIdentifier(playerId);
            if (string.IsNullOrEmpty(safeWorldId) || string.IsNullOrEmpty(safePlayerId))
            {
                return new BoardSubmissionResult(
                    DiscoveryOutcome.RejectedInvalidArgument,
                    succeeded: false,
                    mutatedWorld: false,
                    actionId: DiscoveryActionIds.InspectBoats,
                    routeStage: RouteStage.Unreported,
                    revision: 0,
                    message: "Identitas dunia atau pemain tidak valid.",
                    worldSnapshot: null,
                    playerSnapshot: null);
            }

            if (transactionalStore != null)
                return InspectPaperBoatsTransactional(safeWorldId, safePlayerId, displayName);

            WorldState world = LoadWorldInternal(safeWorldId, out StoreOperationStatus worldStatus, out bool worldReadOnly);
            if (worldStatus == StoreOperationStatus.StoreBusy)
                return BuildStoreRejection(DiscoveryOutcome.RejectedStoreBusy, DiscoveryActionIds.InspectBoats, world, null, "Penyimpanan dunia sedang sibuk. Coba lagi sesaat.");
            if (worldStatus == StoreOperationStatus.ReadOnlyFutureSchema || worldReadOnly)
                return BuildStoreRejection(DiscoveryOutcome.RejectedReadOnlyFutureSchema, DiscoveryActionIds.InspectBoats, world, null, "Data dunia berasal dari versi lebih baru dan dibuka hanya-baca.");
            if (worldStatus == StoreOperationStatus.IoError)
                return BuildStoreRejection(DiscoveryOutcome.RejectedStoreFailure, DiscoveryActionIds.InspectBoats, world, null, "Gagal membaca penyimpanan dunia.");

            PlayerState player = LoadPlayerInternal(safeWorldId, safePlayerId, out StoreOperationStatus playerStatus, out bool playerReadOnly);
            if (playerStatus == StoreOperationStatus.StoreBusy)
                return BuildStoreRejection(DiscoveryOutcome.RejectedStoreBusy, DiscoveryActionIds.InspectBoats, world, player, "Penyimpanan profil sedang sibuk. Coba lagi sesaat.");
            if (playerStatus == StoreOperationStatus.ReadOnlyFutureSchema || playerReadOnly)
                return BuildStoreRejection(DiscoveryOutcome.RejectedReadOnlyFutureSchema, DiscoveryActionIds.InspectBoats, world, player, "Data pemain berasal dari versi lebih baru dan dibuka hanya-baca.");
            if (playerStatus == StoreOperationStatus.IoError)
                return BuildStoreRejection(DiscoveryOutcome.RejectedStoreFailure, DiscoveryActionIds.InspectBoats, world, player, "Gagal membaca penyimpanan profil.");

            bool reconciled = ApplyIdempotentReconciliation(world, player);
            string resolvedName = ResolveDisplayName(displayName, player.DisplayName);
            bool nameChanged = !string.Equals(player.DisplayName, resolvedName, StringComparison.Ordinal);
            bool newlyInspected = !player.InspectedBoats;
            bool playerSyncPending = false;

            if (newlyInspected || reconciled || nameChanged)
            {
                player.DisplayName = resolvedName;
                player.InspectedBoats = true;
                player.UpdatedAtUtc = FormatUtcNow();
                StoreOperationStatus saveStatus = SavePlayerInternal(player);
                if (saveStatus == StoreOperationStatus.StoreBusy)
                    return BuildStoreRejection(DiscoveryOutcome.RejectedStoreBusy, DiscoveryActionIds.InspectBoats, world, player, "Penyimpanan profil sedang sibuk. Coba lagi sesaat.");
                if (saveStatus == StoreOperationStatus.ReadOnlyFutureSchema)
                    return BuildStoreRejection(DiscoveryOutcome.RejectedReadOnlyFutureSchema, DiscoveryActionIds.InspectBoats, world, player, "Data pemain berasal dari versi lebih baru dan dibuka hanya-baca.");
                if (saveStatus != StoreOperationStatus.Ok)
                    return BuildStoreRejection(DiscoveryOutcome.RejectedStoreFailure, DiscoveryActionIds.InspectBoats, world, player, "Gagal menyimpan status pemeriksaan perahu.");
            }

            return new BoardSubmissionResult(
                DiscoveryOutcome.Inspected,
                succeeded: true,
                mutatedWorld: false,
                actionId: DiscoveryActionIds.InspectBoats,
                routeStage: world.RouteStage,
                revision: world.Revision,
                message: FormatPaperBoatInspectionMessage(world),
                worldSnapshot: world.Clone(),
                playerSnapshot: player.Clone(),
                playerSyncPending: playerSyncPending);
        }

        /// <summary>
        /// Overload string untuk LaunchPaperBoat (memvalidasi 3 segel bawaan resmi: Gandum, Daun, Bintang).
        /// </summary>
        public BoardSubmissionResult LaunchPaperBoat(
            string worldId,
            string playerId,
            string sealName,
            double southPhaseSeconds,
            string displayName = null,
            int? expectedRevision = null)
        {
            if (!PaperBoatSeals.TryParse(sealName, out PaperBoatSeal parsedSeal))
            {
                return new BoardSubmissionResult(
                    DiscoveryOutcome.RejectedInvalidArgument,
                    succeeded: false,
                    mutatedWorld: false,
                    actionId: DiscoveryActionIds.LaunchBoat,
                    routeStage: RouteStage.Unreported,
                    revision: expectedRevision ?? 0,
                    message: "Segel perahu tidak dikenal. Pilih Gandum, Daun, atau Bintang.",
                    worldSnapshot: null,
                    playerSnapshot: null);
            }

            return LaunchPaperBoat(worldId, playerId, parsedSeal, southPhaseSeconds, displayName, expectedRevision);
        }

        /// <summary>
        /// Meluncurkan satu perahu kertas per karakter dengan segel bawaan (Gandum, Daun, Bintang).
        /// Independen terhadap RouteStage, ditolak jika southPhase >= 8 detik pada siklus 12 detik,
        /// menaikkan Revision sebesar 1 tanpa mengubah RouteStage, menjaga maksimal 16 entri launch_boat
        /// di WorldState.History, melindungi seluruh milestone permanen, dan melakukan sinkronisasi
        /// profil durabel sebelum eviction di bawah WorldLockScope yang sama.
        /// </summary>
        public BoardSubmissionResult LaunchPaperBoat(
            string worldId,
            string playerId,
            PaperBoatSeal seal,
            double southPhaseSeconds,
            string displayName = null,
            int? expectedRevision = null)
        {
            string safeWorldId = SanitizeIdentifier(worldId);
            string safePlayerId = SanitizeIdentifier(playerId);
            if (string.IsNullOrEmpty(safeWorldId) || string.IsNullOrEmpty(safePlayerId) || !PaperBoatSeals.IsValid(seal))
            {
                return new BoardSubmissionResult(
                    DiscoveryOutcome.RejectedInvalidArgument,
                    succeeded: false,
                    mutatedWorld: false,
                    actionId: DiscoveryActionIds.LaunchBoat,
                    routeStage: RouteStage.Unreported,
                    revision: expectedRevision ?? 0,
                    message: "Parameter peluncuran perahu kertas tidak valid.",
                    worldSnapshot: null,
                    playerSnapshot: null);
            }

            if (double.IsNaN(southPhaseSeconds) || double.IsInfinity(southPhaseSeconds) || southPhaseSeconds < 0.0)
            {
                return new BoardSubmissionResult(
                    DiscoveryOutcome.RejectedInvalidArgument,
                    succeeded: false,
                    mutatedWorld: false,
                    actionId: DiscoveryActionIds.LaunchBoat,
                    routeStage: RouteStage.Unreported,
                    revision: expectedRevision ?? 0,
                    message: "Fase arus selatan tidak valid.",
                    worldSnapshot: null,
                    playerSnapshot: null);
            }

            string canonicalSeal = PaperBoatSeals.ToCanonicalString(seal);

            if (transactionalStore != null)
                return LaunchPaperBoatTransactional(safeWorldId, safePlayerId, canonicalSeal, southPhaseSeconds, displayName, expectedRevision);

            WorldState world = LoadWorldInternal(safeWorldId, out StoreOperationStatus worldStatus, out bool worldReadOnly);
            if (worldStatus == StoreOperationStatus.StoreBusy)
                return BuildStoreRejection(DiscoveryOutcome.RejectedStoreBusy, DiscoveryActionIds.LaunchBoat, world, null, "Penyimpanan dunia sedang sibuk. Coba lagi sesaat.");
            if (worldStatus == StoreOperationStatus.ReadOnlyFutureSchema || worldReadOnly)
                return BuildStoreRejection(DiscoveryOutcome.RejectedReadOnlyFutureSchema, DiscoveryActionIds.LaunchBoat, world, null, "Data dunia berasal dari versi lebih baru dan dibuka hanya-baca.");
            if (worldStatus == StoreOperationStatus.IoError)
                return BuildStoreRejection(DiscoveryOutcome.RejectedStoreFailure, DiscoveryActionIds.LaunchBoat, world, null, "Gagal membaca penyimpanan dunia.");

            PlayerState player = LoadPlayerInternal(safeWorldId, safePlayerId, out StoreOperationStatus playerStatus, out bool playerReadOnly);
            if (playerStatus == StoreOperationStatus.StoreBusy)
                return BuildStoreRejection(DiscoveryOutcome.RejectedStoreBusy, DiscoveryActionIds.LaunchBoat, world, player, "Penyimpanan profil sedang sibuk. Coba lagi sesaat.");
            if (playerStatus == StoreOperationStatus.ReadOnlyFutureSchema || playerReadOnly)
                return BuildStoreRejection(DiscoveryOutcome.RejectedReadOnlyFutureSchema, DiscoveryActionIds.LaunchBoat, world, player, "Data pemain berasal dari versi lebih baru dan dibuka hanya-baca.");
            if (playerStatus == StoreOperationStatus.IoError)
                return BuildStoreRejection(DiscoveryOutcome.RejectedStoreFailure, DiscoveryActionIds.LaunchBoat, world, player, "Gagal membaca penyimpanan profil.");

            if (ApplyIdempotentReconciliation(world, player))
            {
                player.UpdatedAtUtc = FormatUtcNow();
                SavePlayerInternal(player);
            }

            if (!IsPaperBoatLaunchPhaseOpen(southPhaseSeconds))
            {
                return new BoardSubmissionResult(
                    DiscoveryOutcome.RejectedWrongPhase,
                    succeeded: false,
                    mutatedWorld: false,
                    actionId: DiscoveryActionIds.LaunchBoat,
                    routeStage: world.RouteStage,
                    revision: world.Revision,
                    message: "Kisi saluran tertutup saat arus tinggi. Tunggu arus surut untuk meluncurkan perahu.",
                    worldSnapshot: world.Clone(),
                    playerSnapshot: player.Clone());
            }

            string resolvedName = ResolveDisplayName(displayName, player.DisplayName);
            int baseRevision = expectedRevision ?? world.Revision;
            if (world.Revision != baseRevision)
            {
                return new BoardSubmissionResult(
                    DiscoveryOutcome.RejectedStaleRevision,
                    succeeded: false,
                    mutatedWorld: false,
                    actionId: DiscoveryActionIds.LaunchBoat,
                    routeStage: world.RouteStage,
                    revision: world.Revision,
                    message: "Status dunia telah berubah. Periksa kembali catatan terbaru.",
                    worldSnapshot: world.Clone(),
                    playerSnapshot: player.Clone());
            }

            if (player.HasSentBoat || player.HasSubmittedRole(DiscoveryActionIds.LaunchBoat))
            {
                return new BoardSubmissionResult(
                    DiscoveryOutcome.RejectedDuplicateSubmission,
                    succeeded: false,
                    mutatedWorld: false,
                    actionId: DiscoveryActionIds.LaunchBoat,
                    routeStage: world.RouteStage,
                    revision: world.Revision,
                    message: "Karakter ini sudah pernah meluncurkan perahu kertas.",
                    worldSnapshot: world.Clone(),
                    playerSnapshot: player.Clone());
            }

            string nowUtc = FormatUtcNow();
            WorldState candidateWorld = world.Clone();
            if (string.IsNullOrEmpty(candidateWorld.CreatedAtUtc))
                candidateWorld.CreatedAtUtc = nowUtc;

            List<ContributionHistoryEntry> evictedEntries = CollectAndTrimLaunchBoatHistory(candidateWorld);
            for (int i = 0; i < evictedEntries.Count; i++)
            {
                ContributionHistoryEntry evicted = evictedEntries[i];
                string evictedPlayerId = evicted != null && evicted.ActorIds != null && evicted.ActorIds.Count > 0
                    ? SanitizeIdentifier(evicted.ActorIds[0])
                    : string.Empty;
                if (string.IsNullOrEmpty(evictedPlayerId) || string.Equals(evictedPlayerId, safePlayerId, StringComparison.Ordinal))
                    continue;

                PlayerState evictedPlayer = LoadPlayerInternal(safeWorldId, evictedPlayerId, out StoreOperationStatus evLoadStatus, out bool evReadOnly);
                if (evLoadStatus == StoreOperationStatus.StoreBusy)
                    return BuildStoreRejection(DiscoveryOutcome.RejectedStoreBusy, DiscoveryActionIds.LaunchBoat, world, player, "Penyimpanan profil pengirim lama sedang sibuk. Coba lagi sesaat.");
                if (evLoadStatus == StoreOperationStatus.ReadOnlyFutureSchema || evReadOnly)
                    return BuildStoreRejection(DiscoveryOutcome.RejectedReadOnlyFutureSchema, DiscoveryActionIds.LaunchBoat, world, player, "Profil pengirim lama hanya-baca sehingga riwayat tidak dapat digeser.");
                if (evLoadStatus == StoreOperationStatus.IoError)
                    return BuildStoreRejection(DiscoveryOutcome.RejectedStoreFailure, DiscoveryActionIds.LaunchBoat, world, player, "Gagal menyinkronkan profil pengirim lama sebelum pemangkasan riwayat.");

                bool evMutated = ApplyEvictedLaunchBoatProof(world, evicted, evictedPlayer);
                if (evMutated)
                {
                    evictedPlayer.UpdatedAtUtc = nowUtc;
                    StoreOperationStatus evSaveStatus = SavePlayerInternal(evictedPlayer);
                    if (evSaveStatus != StoreOperationStatus.Ok)
                    {
                        DiscoveryOutcome evOutcome = evSaveStatus == StoreOperationStatus.StoreBusy
                            ? DiscoveryOutcome.RejectedStoreBusy
                            : DiscoveryOutcome.RejectedStoreFailure;
                        return BuildStoreRejection(evOutcome, DiscoveryActionIds.LaunchBoat, world, player, "Gagal mengamankan profil pengirim lama sebelum pemangkasan riwayat.");
                    }
                }
            }

            candidateWorld.Revision = baseRevision + 1;
            candidateWorld.UpdatedAtUtc = nowUtc;
            candidateWorld.TotalBoatsSent = world.TotalBoatsSent + 1;
            candidateWorld.PaperBoat = new PaperBoatState
            {
                SenderPlayerId = safePlayerId,
                SenderDisplayName = resolvedName,
                Seal = canonicalSeal,
                LaunchedAtUtc = nowUtc,
                IsNpcDefault = false
            };
            int nextSeq = ComputeNextHistorySeq(world, candidateWorld.Revision);
            candidateWorld.History.Add(new ContributionHistoryEntry
            {
                Seq = nextSeq,
                EventType = DiscoveryActionIds.LaunchBoat,
                ActorIds = new List<string> { safePlayerId },
                ActorNames = new List<string> { resolvedName },
                AtUtc = nowUtc,
                Detail = canonicalSeal
            });

            if (!TrySaveWorldInternal(candidateWorld, baseRevision, out WorldState committedWorld, out StoreOperationStatus saveStatus))
            {
                if (saveStatus == StoreOperationStatus.StoreBusy)
                    return BuildStoreRejection(DiscoveryOutcome.RejectedStoreBusy, DiscoveryActionIds.LaunchBoat, world, player, "Penyimpanan dunia sedang sibuk. Perahu belum diluncurkan.");
                if (saveStatus == StoreOperationStatus.ReadOnlyFutureSchema)
                    return BuildStoreRejection(DiscoveryOutcome.RejectedReadOnlyFutureSchema, DiscoveryActionIds.LaunchBoat, committedWorld ?? world, player, "Data dunia berasal dari versi lebih baru dan dibuka hanya-baca.");
                if (saveStatus != StoreOperationStatus.StaleRevision)
                    return BuildStoreRejection(DiscoveryOutcome.RejectedStoreFailure, DiscoveryActionIds.LaunchBoat, committedWorld ?? world, player, "Gagal menyimpan peluncuran perahu kertas.");

                WorldState latest = committedWorld ?? store.LoadWorld(safeWorldId);
                if (latest != null && ApplyIdempotentReconciliation(latest, player))
                {
                    player.UpdatedAtUtc = FormatUtcNow();
                    SavePlayerInternal(player);
                }

                return new BoardSubmissionResult(
                    DiscoveryOutcome.RejectedStaleRevision,
                    succeeded: false,
                    mutatedWorld: false,
                    actionId: DiscoveryActionIds.LaunchBoat,
                    routeStage: latest != null ? latest.RouteStage : world.RouteStage,
                    revision: latest != null ? latest.Revision : world.Revision,
                    message: "Status dunia telah berubah. Periksa kembali catatan terbaru.",
                    worldSnapshot: latest != null ? latest.Clone() : world.Clone(),
                    playerSnapshot: player.Clone());
            }

            transactionFaultHook?.Invoke(AtomicWriteStage.AfterWorldCommitBeforePlayerSave, safeWorldId);

            player.DisplayName = resolvedName;
            player.HasSentBoat = true;
            player.SentBoatSeal = canonicalSeal;
            if (!player.HasSubmittedRole(DiscoveryActionIds.LaunchBoat))
                player.SubmittedRoles.Add(DiscoveryActionIds.LaunchBoat);
            player.LastSyncedWorldRevision = Math.Max(player.LastSyncedWorldRevision, committedWorld.Revision);
            player.UpdatedAtUtc = nowUtc;
            StoreOperationStatus playerSaveStatus = SavePlayerInternal(player);
            bool playerSyncPending = playerSaveStatus != StoreOperationStatus.Ok;

            string launchMsg = "Perahu kertas bersegel " + canonicalSeal + " diluncurkan oleh " + resolvedName + ".";
            if (playerSyncPending)
                launchMsg += " Sinkronisasi profil tertunda dan akan dipulihkan otomatis.";

            return new BoardSubmissionResult(
                DiscoveryOutcome.Success,
                succeeded: true,
                mutatedWorld: true,
                actionId: DiscoveryActionIds.LaunchBoat,
                routeStage: committedWorld.RouteStage,
                revision: committedWorld.Revision,
                message: launchMsg,
                worldSnapshot: committedWorld.Clone(),
                playerSnapshot: player.Clone(),
                playerSyncPending: playerSyncPending);
        }

        public static bool IsPaperBoatLaunchPhaseOpen(double southPhaseSeconds)
        {
            if (double.IsNaN(southPhaseSeconds) || double.IsInfinity(southPhaseSeconds) || southPhaseSeconds < 0.0)
                return false;

            double normalized = southPhaseSeconds % PaperBoatRiverCycleSeconds;
            if (normalized >= PaperBoatRiverCycleSeconds)
                normalized = 0.0;
            return normalized < PaperBoatLaunchOpenCutoffSeconds;
        }

        public static string FormatPaperBoatInspectionMessage(WorldState world)
        {
            PaperBoatState boat = world != null && world.PaperBoat != null && !world.PaperBoat.IsEmpty()
                ? world.PaperBoat
                : PaperBoatState.CreateNpcDefault();
            string sender = string.IsNullOrWhiteSpace(boat.SenderDisplayName)
                ? PaperBoatSeals.DefaultNpcSenderName
                : boat.SenderDisplayName;
            string seal = PaperBoatSeals.IsValid(boat.Seal)
                ? PaperBoatSeals.Normalize(boat.Seal)
                : PaperBoatSeals.DefaultNpcSeal;
            return "Perahu terakhir dari " + sender + " (Segel " + seal + ").";
        }

        public static string FormatBoardInspectionMessage(bool isNorthBoard, WorldState world)
        {
            RouteStage stage = world != null ? world.RouteStage : RouteStage.Unreported;
            string finderName = world != null && world.FirstFinder != null && !string.IsNullOrEmpty(world.FirstFinder.PrimaryDisplayName)
                ? world.FirstFinder.PrimaryDisplayName
                : PlayerState.DefaultDisplayName;
            string verifierName = world != null && world.VerifiedReturn != null && !string.IsNullOrEmpty(world.VerifiedReturn.PrimaryDisplayName)
                ? world.VerifiedReturn.PrimaryDisplayName
                : PlayerState.DefaultDisplayName;

            if (stage >= RouteStage.RopeInstalled && world != null && world.RopeInstalled != null)
            {
                string installerName = !string.IsNullOrEmpty(world.RopeInstalled.PrimaryDisplayName)
                    ? world.RopeInstalled.PrimaryDisplayName
                    : PlayerState.DefaultDisplayName;
                return "Jalur tali terpasang. Penemu " + finderName + ", pemeriksa " + verifierName + ", pemasang " + installerName + ".";
            }

            if (stage >= RouteStage.TwoWayVerified)
                return "Jalur dua arah sah. Penemu " + finderName + ", pemeriksa " + verifierName + ".";

            if (stage == RouteStage.NorthReported)
            {
                return isNorthBoard
                    ? "Jalur utara dicatat " + finderName + ". Buktikan pulang ke selatan."
                    : "Jalur utara dicatat " + finderName + ". Buktikan perjalanan pulang lewat batu dan pulau.";
            }

            return isNorthBoard
                ? "Papan utara masih kosong. Seberangi batu dan pulau untuk melapor."
                : "Papan selatan kosong. Belum ada laporan lintasan dari utara.";
        }

        /// <summary>
        /// Pemeriksaan baca-saja status papan publik dan kesiapan bukti pemain.
        /// Dijamin tidak pernah memutasi WorldState maupun PlayerState.
        /// </summary>
        public BoardInspectionSnapshot InspectBoard(string worldId, string playerId)
        {
            string safeWorldId = SanitizeIdentifier(worldId);
            string safePlayerId = SanitizeIdentifier(playerId);
            WorldState world = store.LoadWorld(safeWorldId);
            PlayerState player = store.LoadPlayer(safeWorldId, safePlayerId);

            bool canReportNorth = world.RouteStage == RouteStage.Unreported
                && world.FirstFinder == null
                && player.HasNorthProof
                && !player.HasSubmittedRole(DiscoveryActionIds.ReportNorth);

            bool canVerifySouth = world.RouteStage == RouteStage.NorthReported
                && world.FirstFinder != null
                && world.VerifiedReturn == null
                && player.HasSouthProof
                && !player.HasSubmittedRole(DiscoveryActionIds.VerifySouth);

            string summary;
            if (world.RouteStage >= RouteStage.TwoWayVerified)
                summary = "Lintasan dua arah sudah disahkan secara publik.";
            else if (world.RouteStage == RouteStage.NorthReported)
                summary = "Laporan utara tercatat. Menunggu verifikasi arah selatan.";
            else
                summary = "Belum ada laporan lintasan di papan publik.";

            return new BoardInspectionSnapshot(
                worldId: world.WorldId,
                playerId: player.PlayerId,
                routeStage: world.RouteStage,
                revision: world.Revision,
                firstFinder: world.FirstFinder != null ? world.FirstFinder.Clone() : null,
                verifiedReturn: world.VerifiedReturn != null ? world.VerifiedReturn.Clone() : null,
                historyCount: world.History != null ? world.History.Count : 0,
                playerHasNorthProof: player.HasNorthProof,
                playerHasSouthProof: player.HasSouthProof,
                canReportNorth: canReportNorth,
                canVerifySouth: canVerifySouth,
                summaryMessage: summary);
        }

        public WorldState GetWorldSnapshot(string worldId)
        {
            return store.LoadWorld(SanitizeIdentifier(worldId));
        }

        public PlayerState GetPlayerSnapshot(string worldId, string playerId)
        {
            return store.LoadPlayer(SanitizeIdentifier(worldId), SanitizeIdentifier(playerId));
        }

        public void ResetWorld(string worldId)
        {
            string safeWorldId = SanitizeIdentifier(worldId);
            if (!string.IsNullOrEmpty(safeWorldId))
                store.ResetWorld(safeWorldId);
        }

        public static string SanitizeIdentifier(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return string.Empty;

            string trimmed = raw.Trim();
            if (trimmed.Length > MaxIdentifierLength)
                trimmed = trimmed.Substring(0, MaxIdentifierLength);

            for (int i = 0; i < trimmed.Length; i++)
            {
                char c = trimmed[i];
                bool ok = (c >= 'a' && c <= 'z')
                    || (c >= 'A' && c <= 'Z')
                    || (c >= '0' && c <= '9')
                    || c == '_'
                    || c == '-';
                if (!ok)
                    return string.Empty;
            }

            return trimmed;
        }

        public static string SanitizeDisplayName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return PlayerState.DefaultDisplayName;

            string trimmed = raw.Trim();
            if (trimmed.Length > MaxDisplayNameLength)
                trimmed = trimmed.Substring(0, MaxDisplayNameLength);
            return trimmed;
        }

        private static string ResolveDisplayName(string requestedName, string existingName)
        {
            if (!string.IsNullOrWhiteSpace(requestedName))
                return SanitizeDisplayName(requestedName);
            if (!string.IsNullOrWhiteSpace(existingName))
                return SanitizeDisplayName(existingName);
            return PlayerState.DefaultDisplayName;
        }

        private string FormatUtcNow()
        {
            return utcClock().ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ");
        }

        private WorldState LoadWorldInternal(string worldId, out StoreOperationStatus status, out bool isReadOnly)
        {
            if (persistentStore != null)
            {
                StoreLoadResult<WorldState> res = persistentStore.LoadWorldWithStatus(worldId);
                status = res.Status;
                isReadOnly = res.IsReadOnly;
                return res.Value ?? WorldState.CreateDefault(worldId);
            }

            status = StoreOperationStatus.Ok;
            isReadOnly = false;
            return store.LoadWorld(worldId);
        }

        private PlayerState LoadPlayerInternal(string worldId, string playerId, out StoreOperationStatus status, out bool isReadOnly)
        {
            if (persistentStore != null)
            {
                StoreLoadResult<PlayerState> res = persistentStore.LoadPlayerWithStatus(worldId, playerId);
                status = res.Status;
                isReadOnly = res.IsReadOnly;
                return res.Value ?? PlayerState.CreateDefault(worldId, playerId);
            }

            status = StoreOperationStatus.Ok;
            isReadOnly = false;
            return store.LoadPlayer(worldId, playerId);
        }

        private bool TrySaveWorldInternal(WorldState candidateWorld, int expectedRevision, out WorldState committedWorld, out StoreOperationStatus status)
        {
            if (persistentStore != null)
            {
                StoreSaveResult<WorldState> res = persistentStore.TrySaveWorldWithStatus(candidateWorld, expectedRevision);
                committedWorld = res.LatestSnapshot;
                status = res.Status;
                return res.Succeeded;
            }

            bool ok = store.TrySaveWorld(candidateWorld, expectedRevision, out committedWorld);
            status = ok ? StoreOperationStatus.Ok : StoreOperationStatus.StaleRevision;
            return ok;
        }

        private StoreOperationStatus SavePlayerInternal(PlayerState player)
        {
            if (persistentStore != null)
            {
                StoreSaveResult<PlayerState> res = persistentStore.TrySavePlayerWithStatus(player);
                return res.Status;
            }

            store.SavePlayer(player);
            return StoreOperationStatus.Ok;
        }

        private static bool ApplyIdempotentReconciliation(WorldState world, PlayerState player)
        {
            if (world == null || player == null)
                return false;

            bool mutated = false;
            string playerId = player.PlayerId;

            if (world.FirstFinder != null && world.FirstFinder.ContainsPlayer(playerId))
            {
                if (!player.HasNorthProof)
                {
                    player.HasNorthProof = true;
                    mutated = true;
                }
                if (!player.HasSubmittedRole(DiscoveryActionIds.ReportNorth))
                {
                    player.SubmittedRoles.Add(DiscoveryActionIds.ReportNorth);
                    mutated = true;
                }
            }

            if (world.VerifiedReturn != null && world.VerifiedReturn.ContainsPlayer(playerId))
            {
                if (!player.HasSouthProof)
                {
                    player.HasSouthProof = true;
                    mutated = true;
                }
                if (!player.HasSubmittedRole(DiscoveryActionIds.VerifySouth))
                {
                    player.SubmittedRoles.Add(DiscoveryActionIds.VerifySouth);
                    mutated = true;
                }
            }

            if (world.RouteStage >= RouteStage.RopeInstalled || world.RopeInstalled != null)
            {
                // Setelah jalur tali terpasang di world bersama, semua profil yang masih membawa tali direkonsiliasi
                if (player.CarryingRope)
                {
                    player.CarryingRope = false;
                    mutated = true;
                }
                if (world.RopeInstalled != null &&
                    world.RopeInstalled.ContainsPlayer(playerId) &&
                    !player.HasSubmittedRole(DiscoveryActionIds.InstallRope))
                {
                    player.SubmittedRoles.Add(DiscoveryActionIds.InstallRope);
                    mutated = true;
                }
            }

            if (world.PaperBoat != null &&
                !world.PaperBoat.IsNpcDefault &&
                string.Equals(world.PaperBoat.SenderPlayerId, playerId, StringComparison.Ordinal))
            {
                if (!player.HasSentBoat)
                {
                    player.HasSentBoat = true;
                    mutated = true;
                }
                if (string.IsNullOrWhiteSpace(player.SentBoatSeal) && PaperBoatSeals.IsValid(world.PaperBoat.Seal))
                {
                    player.SentBoatSeal = PaperBoatSeals.Normalize(world.PaperBoat.Seal);
                    mutated = true;
                }
                if (!player.HasSubmittedRole(DiscoveryActionIds.LaunchBoat))
                {
                    player.SubmittedRoles.Add(DiscoveryActionIds.LaunchBoat);
                    mutated = true;
                }
            }

            if (world.History != null)
            {
                for (int i = 0; i < world.History.Count; i++)
                {
                    ContributionHistoryEntry entry = world.History[i];
                    if (entry == null || !string.Equals(entry.EventType, DiscoveryActionIds.LaunchBoat, StringComparison.Ordinal))
                        continue;

                    if (entry.ActorIds == null)
                        continue;

                    bool matched = false;
                    for (int j = 0; j < entry.ActorIds.Count; j++)
                    {
                        if (string.Equals(entry.ActorIds[j], playerId, StringComparison.Ordinal))
                        {
                            matched = true;
                            break;
                        }
                    }

                    if (!matched)
                        continue;

                    if (!player.HasSentBoat)
                    {
                        player.HasSentBoat = true;
                        mutated = true;
                    }
                    if (string.IsNullOrWhiteSpace(player.SentBoatSeal) && PaperBoatSeals.IsValid(entry.Detail))
                    {
                        player.SentBoatSeal = PaperBoatSeals.Normalize(entry.Detail);
                        mutated = true;
                    }
                    if (!player.HasSubmittedRole(DiscoveryActionIds.LaunchBoat))
                    {
                        player.SubmittedRoles.Add(DiscoveryActionIds.LaunchBoat);
                        mutated = true;
                    }
                }
            }

            if (player.HasSentBoat && !player.HasSubmittedRole(DiscoveryActionIds.LaunchBoat))
            {
                player.SubmittedRoles.Add(DiscoveryActionIds.LaunchBoat);
                mutated = true;
            }
            else if (!player.HasSentBoat && player.HasSubmittedRole(DiscoveryActionIds.LaunchBoat))
            {
                player.HasSentBoat = true;
                mutated = true;
            }

            if (world.Revision > player.LastSyncedWorldRevision)
            {
                player.LastSyncedWorldRevision = world.Revision;
                mutated = true;
            }

            return mutated;
        }

        private static int ComputeNextHistorySeq(WorldState world, int candidateRevision)
        {
            int maxSeq = 0;
            if (world != null && world.History != null)
            {
                for (int i = 0; i < world.History.Count; i++)
                {
                    if (world.History[i] != null && world.History[i].Seq > maxSeq)
                        maxSeq = world.History[i].Seq;
                }
            }

            int next = maxSeq + 1;
            return candidateRevision > next ? candidateRevision : next;
        }

        private static List<ContributionHistoryEntry> CollectAndTrimLaunchBoatHistory(WorldState candidateWorld)
        {
            var evicted = new List<ContributionHistoryEntry>();
            if (candidateWorld == null || candidateWorld.History == null)
                return evicted;

            int launchBoatCount = 0;
            for (int i = 0; i < candidateWorld.History.Count; i++)
            {
                ContributionHistoryEntry entry = candidateWorld.History[i];
                if (entry != null && string.Equals(entry.EventType, DiscoveryActionIds.LaunchBoat, StringComparison.Ordinal))
                    launchBoatCount++;
            }

            while (launchBoatCount >= WorldState.MaxLaunchBoatHistoryEntries)
            {
                int oldestBoatIndex = -1;
                for (int i = 0; i < candidateWorld.History.Count; i++)
                {
                    ContributionHistoryEntry entry = candidateWorld.History[i];
                    if (entry != null && string.Equals(entry.EventType, DiscoveryActionIds.LaunchBoat, StringComparison.Ordinal))
                    {
                        oldestBoatIndex = i;
                        break;
                    }
                }

                if (oldestBoatIndex < 0)
                    break;

                evicted.Add(candidateWorld.History[oldestBoatIndex]);
                candidateWorld.History.RemoveAt(oldestBoatIndex);
                launchBoatCount--;
            }

            return evicted;
        }

        private static bool ApplyEvictedLaunchBoatProof(WorldState world, ContributionHistoryEntry evictedEntry, PlayerState evictedPlayer)
        {
            if (evictedEntry == null || evictedPlayer == null)
                return false;

            bool mutated = ApplyIdempotentReconciliation(world, evictedPlayer);

            if (!evictedPlayer.HasSentBoat)
            {
                evictedPlayer.HasSentBoat = true;
                mutated = true;
            }

            if (string.IsNullOrWhiteSpace(evictedPlayer.SentBoatSeal) && PaperBoatSeals.IsValid(evictedEntry.Detail))
            {
                evictedPlayer.SentBoatSeal = PaperBoatSeals.Normalize(evictedEntry.Detail);
                mutated = true;
            }

            if (!evictedPlayer.HasSubmittedRole(DiscoveryActionIds.LaunchBoat))
            {
                evictedPlayer.SubmittedRoles.Add(DiscoveryActionIds.LaunchBoat);
                mutated = true;
            }

            if (evictedEntry.ActorNames != null &&
                evictedEntry.ActorNames.Count > 0 &&
                !string.IsNullOrWhiteSpace(evictedEntry.ActorNames[0]) &&
                string.Equals(evictedPlayer.DisplayName, PlayerState.DefaultDisplayName, StringComparison.Ordinal))
            {
                string sanitized = SanitizeDisplayName(evictedEntry.ActorNames[0]);
                if (!string.Equals(evictedPlayer.DisplayName, sanitized, StringComparison.Ordinal))
                {
                    evictedPlayer.DisplayName = sanitized;
                    mutated = true;
                }
            }

            if (world != null && world.Revision > evictedPlayer.LastSyncedWorldRevision)
            {
                evictedPlayer.LastSyncedWorldRevision = world.Revision;
                mutated = true;
            }

            return mutated;
        }

        // =====================================================================
        // Single-Lock Consolidated Transactions (P2A.4-C1)
        // LoadWorldUnlocked -> LoadPlayerUnlocked -> Reconcile -> Validate CAS -> Commit World -> Fault Hook -> Commit Player
        // =====================================================================

        private BoardSubmissionResult SubmitNorthReportTransactional(
            string safeWorldId,
            string safePlayerId,
            string displayName,
            int? expectedRevision)
        {
            WorldTransactionResult<BoardSubmissionResult> txResult = transactionalStore.ExecuteWorldTransaction(
                safeWorldId,
                tx =>
                {
                    StoreLoadResult<WorldState> worldLoad = tx.LoadWorldUnlocked(safeWorldId);
                    WorldState world = worldLoad.Value ?? WorldState.CreateDefault(safeWorldId);
                    if (worldLoad.Status == StoreOperationStatus.ReadOnlyFutureSchema || worldLoad.IsReadOnly)
                        return BuildStoreRejection(DiscoveryOutcome.RejectedReadOnlyFutureSchema, DiscoveryActionIds.ReportNorth, world, null, "Data dunia berasal dari versi lebih baru dan dibuka hanya-baca.");
                    if (worldLoad.Status == StoreOperationStatus.IoError)
                        return BuildStoreRejection(DiscoveryOutcome.RejectedStoreFailure, DiscoveryActionIds.ReportNorth, world, null, "Gagal membaca penyimpanan dunia.");

                    StoreLoadResult<PlayerState> playerLoad = tx.LoadPlayerUnlocked(safeWorldId, safePlayerId);
                    PlayerState player = playerLoad.Value ?? PlayerState.CreateDefault(safeWorldId, safePlayerId);
                    if (playerLoad.Status == StoreOperationStatus.ReadOnlyFutureSchema || playerLoad.IsReadOnly)
                        return BuildStoreRejection(DiscoveryOutcome.RejectedReadOnlyFutureSchema, DiscoveryActionIds.ReportNorth, world, player, "Data pemain berasal dari versi lebih baru dan dibuka hanya-baca.");
                    if (playerLoad.Status == StoreOperationStatus.IoError)
                        return BuildStoreRejection(DiscoveryOutcome.RejectedStoreFailure, DiscoveryActionIds.ReportNorth, world, player, "Gagal membaca penyimpanan profil.");

                    bool reconciled = ApplyIdempotentReconciliation(world, player);
                    string resolvedName = ResolveDisplayName(displayName, player.DisplayName);

                    int baseRevision = expectedRevision ?? world.Revision;
                    if (world.Revision != baseRevision)
                    {
                        PersistReconciledPlayerIfNeededUnlocked(tx, player, reconciled);
                        return new BoardSubmissionResult(
                            DiscoveryOutcome.RejectedStaleRevision,
                            succeeded: false,
                            mutatedWorld: false,
                            actionId: DiscoveryActionIds.ReportNorth,
                            routeStage: world.RouteStage,
                            revision: world.Revision,
                            message: "Status papan telah berubah. Periksa kembali catatan terbaru.",
                            worldSnapshot: world.Clone(),
                            playerSnapshot: player.Clone());
                    }

                    if (world.RouteStage != RouteStage.Unreported || world.FirstFinder != null)
                    {
                        PersistReconciledPlayerIfNeededUnlocked(tx, player, reconciled);
                        string finderName = world.FirstFinder != null && !string.IsNullOrEmpty(world.FirstFinder.PrimaryDisplayName)
                            ? world.FirstFinder.PrimaryDisplayName
                            : PlayerState.DefaultDisplayName;
                        return new BoardSubmissionResult(
                            DiscoveryOutcome.RejectedDuplicateSubmission,
                            succeeded: false,
                            mutatedWorld: false,
                            actionId: DiscoveryActionIds.ReportNorth,
                            routeStage: world.RouteStage,
                            revision: world.Revision,
                            message: "Jalur utara sudah dicatat " + finderName + ".",
                            worldSnapshot: world.Clone(),
                            playerSnapshot: player.Clone());
                    }

                    if (player.HasSubmittedRole(DiscoveryActionIds.ReportNorth))
                    {
                        PersistReconciledPlayerIfNeededUnlocked(tx, player, reconciled);
                        return new BoardSubmissionResult(
                            DiscoveryOutcome.RejectedDuplicateSubmission,
                            succeeded: false,
                            mutatedWorld: false,
                            actionId: DiscoveryActionIds.ReportNorth,
                            routeStage: world.RouteStage,
                            revision: world.Revision,
                            message: "Laporan utara sudah pernah diajukan.",
                            worldSnapshot: world.Clone(),
                            playerSnapshot: player.Clone());
                    }

                    if (!player.HasNorthProof)
                    {
                        PersistReconciledPlayerIfNeededUnlocked(tx, player, reconciled);
                        return new BoardSubmissionResult(
                            DiscoveryOutcome.RejectedMissingProof,
                            succeeded: false,
                            mutatedWorld: false,
                            actionId: DiscoveryActionIds.ReportNorth,
                            routeStage: world.RouteStage,
                            revision: world.Revision,
                            message: "Belum ada bukti jalur utara lewat batu dan pulau.",
                            worldSnapshot: world.Clone(),
                            playerSnapshot: player.Clone());
                    }

                    string nowUtc = FormatUtcNow();
                    WorldState candidateWorld = world.Clone();
                    if (string.IsNullOrEmpty(candidateWorld.CreatedAtUtc))
                        candidateWorld.CreatedAtUtc = nowUtc;

                    candidateWorld.RouteStage = RouteStage.NorthReported;
                    candidateWorld.Revision = baseRevision + 1;
                    candidateWorld.UpdatedAtUtc = nowUtc;
                    candidateWorld.FirstFinder = new ContributionCredit
                    {
                        Role = DiscoveryActionIds.ReportNorth,
                        Members = new List<CreditMember> { new CreditMember(safePlayerId, resolvedName) },
                        RecordedAtUtc = nowUtc,
                        SubmissionKey = DiscoveryActionIds.ReportNorth + ":" + safeWorldId
                    };
                    candidateWorld.History.Add(new ContributionHistoryEntry
                    {
                        Seq = candidateWorld.Revision,
                        EventType = DiscoveryActionIds.ReportNorth,
                        ActorIds = new List<string> { safePlayerId },
                        ActorNames = new List<string> { resolvedName },
                        AtUtc = nowUtc,
                        Detail = string.Empty
                    });

                    StoreSaveResult<WorldState> worldSave = tx.TryCommitWorldUnlocked(candidateWorld, baseRevision, world);
                    if (!worldSave.Succeeded)
                    {
                        PersistReconciledPlayerIfNeededUnlocked(tx, player, reconciled);
                        if (worldSave.Status == StoreOperationStatus.ReadOnlyFutureSchema)
                            return BuildStoreRejection(DiscoveryOutcome.RejectedReadOnlyFutureSchema, DiscoveryActionIds.ReportNorth, worldSave.LatestSnapshot ?? world, player, "Data dunia berasal dari versi lebih baru dan dibuka hanya-baca.");
                        if (worldSave.Status != StoreOperationStatus.StaleRevision)
                            return BuildStoreRejection(DiscoveryOutcome.RejectedStoreFailure, DiscoveryActionIds.ReportNorth, worldSave.LatestSnapshot ?? world, player, "Gagal menyimpan perubahan papan dunia.");

                        WorldState latest = worldSave.LatestSnapshot ?? world;
                        return new BoardSubmissionResult(
                            DiscoveryOutcome.RejectedStaleRevision,
                            succeeded: false,
                            mutatedWorld: false,
                            actionId: DiscoveryActionIds.ReportNorth,
                            routeStage: latest.RouteStage,
                            revision: latest.Revision,
                            message: "Status papan telah berubah. Periksa kembali catatan terbaru.",
                            worldSnapshot: latest.Clone(),
                            playerSnapshot: player.Clone());
                    }

                    WorldState committedWorld = worldSave.LatestSnapshot ?? candidateWorld;

                    // Fault-injection hook opsional untuk pengujian interrupted transaction pasca commit world
                    transactionFaultHook?.Invoke(AtomicWriteStage.AfterWorldCommitBeforePlayerSave, safeWorldId);

                    player.DisplayName = resolvedName;
                    if (!player.HasSubmittedRole(DiscoveryActionIds.ReportNorth))
                        player.SubmittedRoles.Add(DiscoveryActionIds.ReportNorth);
                    player.LastSyncedWorldRevision = Math.Max(player.LastSyncedWorldRevision, committedWorld.Revision);
                    player.UpdatedAtUtc = nowUtc;

                    StoreSaveResult<PlayerState> playerSave = tx.TryCommitPlayerUnlocked(
                        player,
                        worldAlreadyValidatedWritable: true,
                        playerAlreadyValidatedWritable: true);
                    bool playerSyncPending = !playerSave.Succeeded || playerSave.Status != StoreOperationStatus.Ok;

                    string successMsg = "Jalur utara dicatat " + resolvedName + ". Buktikan perjalanan pulang lewat batu dan pulau.";
                    if (playerSyncPending)
                        successMsg += " Sinkronisasi profil tertunda dan akan dipulihkan otomatis.";

                    return new BoardSubmissionResult(
                        DiscoveryOutcome.Success,
                        succeeded: true,
                        mutatedWorld: true,
                        actionId: DiscoveryActionIds.ReportNorth,
                        routeStage: committedWorld.RouteStage,
                        revision: committedWorld.Revision,
                        message: successMsg,
                        worldSnapshot: committedWorld.Clone(),
                        playerSnapshot: player.Clone(),
                        playerSyncPending: playerSyncPending);
                });

            return txResult.Executed
                ? txResult.Value
                : MapTransactionLockFailure(txResult.LockStatus, DiscoveryActionIds.ReportNorth, "Penyimpanan dunia sedang sibuk. Coba lagi sesaat.", "Gagal membaca penyimpanan dunia.");
        }

        private BoardSubmissionResult SubmitSouthVerificationTransactional(
            string safeWorldId,
            string safePlayerId,
            string displayName,
            int? expectedRevision)
        {
            WorldTransactionResult<BoardSubmissionResult> txResult = transactionalStore.ExecuteWorldTransaction(
                safeWorldId,
                tx =>
                {
                    StoreLoadResult<WorldState> worldLoad = tx.LoadWorldUnlocked(safeWorldId);
                    WorldState world = worldLoad.Value ?? WorldState.CreateDefault(safeWorldId);
                    if (worldLoad.Status == StoreOperationStatus.ReadOnlyFutureSchema || worldLoad.IsReadOnly)
                        return BuildStoreRejection(DiscoveryOutcome.RejectedReadOnlyFutureSchema, DiscoveryActionIds.VerifySouth, world, null, "Data dunia berasal dari versi lebih baru dan dibuka hanya-baca.");
                    if (worldLoad.Status == StoreOperationStatus.IoError)
                        return BuildStoreRejection(DiscoveryOutcome.RejectedStoreFailure, DiscoveryActionIds.VerifySouth, world, null, "Gagal membaca penyimpanan dunia.");

                    StoreLoadResult<PlayerState> playerLoad = tx.LoadPlayerUnlocked(safeWorldId, safePlayerId);
                    PlayerState player = playerLoad.Value ?? PlayerState.CreateDefault(safeWorldId, safePlayerId);
                    if (playerLoad.Status == StoreOperationStatus.ReadOnlyFutureSchema || playerLoad.IsReadOnly)
                        return BuildStoreRejection(DiscoveryOutcome.RejectedReadOnlyFutureSchema, DiscoveryActionIds.VerifySouth, world, player, "Data pemain berasal dari versi lebih baru dan dibuka hanya-baca.");
                    if (playerLoad.Status == StoreOperationStatus.IoError)
                        return BuildStoreRejection(DiscoveryOutcome.RejectedStoreFailure, DiscoveryActionIds.VerifySouth, world, player, "Gagal membaca penyimpanan profil.");

                    bool reconciled = ApplyIdempotentReconciliation(world, player);
                    string resolvedName = ResolveDisplayName(displayName, player.DisplayName);

                    int baseRevision = expectedRevision ?? world.Revision;
                    if (world.Revision != baseRevision)
                    {
                        PersistReconciledPlayerIfNeededUnlocked(tx, player, reconciled);
                        return new BoardSubmissionResult(
                            DiscoveryOutcome.RejectedStaleRevision,
                            succeeded: false,
                            mutatedWorld: false,
                            actionId: DiscoveryActionIds.VerifySouth,
                            routeStage: world.RouteStage,
                            revision: world.Revision,
                            message: "Status papan telah berubah. Periksa kembali catatan terbaru.",
                            worldSnapshot: world.Clone(),
                            playerSnapshot: player.Clone());
                    }

                    if (world.RouteStage == RouteStage.Unreported || world.FirstFinder == null)
                    {
                        PersistReconciledPlayerIfNeededUnlocked(tx, player, reconciled);
                        return new BoardSubmissionResult(
                            DiscoveryOutcome.RejectedWrongStage,
                            succeeded: false,
                            mutatedWorld: false,
                            actionId: DiscoveryActionIds.VerifySouth,
                            routeStage: world.RouteStage,
                            revision: world.Revision,
                            message: "Papan masih kosong. Laporkan lintasan di Papan Utara dulu.",
                            worldSnapshot: world.Clone(),
                            playerSnapshot: player.Clone());
                    }

                    if (world.RouteStage >= RouteStage.TwoWayVerified || world.VerifiedReturn != null)
                    {
                        PersistReconciledPlayerIfNeededUnlocked(tx, player, reconciled);
                        string finderName = world.FirstFinder != null && !string.IsNullOrEmpty(world.FirstFinder.PrimaryDisplayName)
                            ? world.FirstFinder.PrimaryDisplayName
                            : PlayerState.DefaultDisplayName;
                        string verifierName = world.VerifiedReturn != null && !string.IsNullOrEmpty(world.VerifiedReturn.PrimaryDisplayName)
                            ? world.VerifiedReturn.PrimaryDisplayName
                            : PlayerState.DefaultDisplayName;
                        return new BoardSubmissionResult(
                            DiscoveryOutcome.RejectedDuplicateSubmission,
                            succeeded: false,
                            mutatedWorld: false,
                            actionId: DiscoveryActionIds.VerifySouth,
                            routeStage: world.RouteStage,
                            revision: world.Revision,
                            message: "Jalur dua arah sah. Penemu " + finderName + ", pemeriksa " + verifierName + ".",
                            worldSnapshot: world.Clone(),
                            playerSnapshot: player.Clone());
                    }

                    if (player.HasSubmittedRole(DiscoveryActionIds.VerifySouth))
                    {
                        PersistReconciledPlayerIfNeededUnlocked(tx, player, reconciled);
                        return new BoardSubmissionResult(
                            DiscoveryOutcome.RejectedDuplicateSubmission,
                            succeeded: false,
                            mutatedWorld: false,
                            actionId: DiscoveryActionIds.VerifySouth,
                            routeStage: world.RouteStage,
                            revision: world.Revision,
                            message: "Verifikasi selatan sudah pernah diajukan.",
                            worldSnapshot: world.Clone(),
                            playerSnapshot: player.Clone());
                    }

                    if (!player.HasSouthProof)
                    {
                        PersistReconciledPlayerIfNeededUnlocked(tx, player, reconciled);
                        return new BoardSubmissionResult(
                            DiscoveryOutcome.RejectedMissingProof,
                            succeeded: false,
                            mutatedWorld: false,
                            actionId: DiscoveryActionIds.VerifySouth,
                            routeStage: world.RouteStage,
                            revision: world.Revision,
                            message: "Belum ada bukti pulang ke selatan lewat batu dan pulau.",
                            worldSnapshot: world.Clone(),
                            playerSnapshot: player.Clone());
                    }

                    string nowUtc = FormatUtcNow();
                    WorldState candidateWorld = world.Clone();
                    if (string.IsNullOrEmpty(candidateWorld.CreatedAtUtc))
                        candidateWorld.CreatedAtUtc = nowUtc;

                    candidateWorld.RouteStage = RouteStage.TwoWayVerified;
                    candidateWorld.Revision = baseRevision + 1;
                    candidateWorld.UpdatedAtUtc = nowUtc;
                    candidateWorld.VerifiedReturn = new ContributionCredit
                    {
                        Role = DiscoveryActionIds.VerifySouth,
                        Members = new List<CreditMember> { new CreditMember(safePlayerId, resolvedName) },
                        RecordedAtUtc = nowUtc,
                        SubmissionKey = DiscoveryActionIds.VerifySouth + ":" + safeWorldId
                    };
                    candidateWorld.History.Add(new ContributionHistoryEntry
                    {
                        Seq = candidateWorld.Revision,
                        EventType = DiscoveryActionIds.VerifySouth,
                        ActorIds = new List<string> { safePlayerId },
                        ActorNames = new List<string> { resolvedName },
                        AtUtc = nowUtc,
                        Detail = string.Empty
                    });

                    StoreSaveResult<WorldState> worldSave = tx.TryCommitWorldUnlocked(candidateWorld, baseRevision, world);
                    if (!worldSave.Succeeded)
                    {
                        PersistReconciledPlayerIfNeededUnlocked(tx, player, reconciled);
                        if (worldSave.Status == StoreOperationStatus.ReadOnlyFutureSchema)
                            return BuildStoreRejection(DiscoveryOutcome.RejectedReadOnlyFutureSchema, DiscoveryActionIds.VerifySouth, worldSave.LatestSnapshot ?? world, player, "Data dunia berasal dari versi lebih baru dan dibuka hanya-baca.");
                        if (worldSave.Status != StoreOperationStatus.StaleRevision)
                            return BuildStoreRejection(DiscoveryOutcome.RejectedStoreFailure, DiscoveryActionIds.VerifySouth, worldSave.LatestSnapshot ?? world, player, "Gagal menyimpan perubahan papan dunia.");

                        WorldState latest = worldSave.LatestSnapshot ?? world;
                        return new BoardSubmissionResult(
                            DiscoveryOutcome.RejectedStaleRevision,
                            succeeded: false,
                            mutatedWorld: false,
                            actionId: DiscoveryActionIds.VerifySouth,
                            routeStage: latest.RouteStage,
                            revision: latest.Revision,
                            message: "Status papan telah berubah. Periksa kembali catatan terbaru.",
                            worldSnapshot: latest.Clone(),
                            playerSnapshot: player.Clone());
                    }

                    WorldState committedWorld = worldSave.LatestSnapshot ?? candidateWorld;

                    // Fault-injection hook opsional untuk pengujian interrupted transaction pasca commit world
                    transactionFaultHook?.Invoke(AtomicWriteStage.AfterWorldCommitBeforePlayerSave, safeWorldId);

                    player.DisplayName = resolvedName;
                    if (!player.HasSubmittedRole(DiscoveryActionIds.VerifySouth))
                        player.SubmittedRoles.Add(DiscoveryActionIds.VerifySouth);
                    player.LastSyncedWorldRevision = Math.Max(player.LastSyncedWorldRevision, committedWorld.Revision);
                    player.UpdatedAtUtc = nowUtc;

                    StoreSaveResult<PlayerState> playerSave = tx.TryCommitPlayerUnlocked(
                        player,
                        worldAlreadyValidatedWritable: true,
                        playerAlreadyValidatedWritable: true);
                    bool playerSyncPending = !playerSave.Succeeded || playerSave.Status != StoreOperationStatus.Ok;

                    string firstFinderName = committedWorld.FirstFinder != null && !string.IsNullOrEmpty(committedWorld.FirstFinder.PrimaryDisplayName)
                        ? committedWorld.FirstFinder.PrimaryDisplayName
                        : PlayerState.DefaultDisplayName;

                    string verifyMsg = "Jalur dua arah sah. Penemu " + firstFinderName + ", pemeriksa " + resolvedName + ".";
                    if (playerSyncPending)
                        verifyMsg += " Sinkronisasi profil tertunda dan akan dipulihkan otomatis.";

                    return new BoardSubmissionResult(
                        DiscoveryOutcome.Success,
                        succeeded: true,
                        mutatedWorld: true,
                        actionId: DiscoveryActionIds.VerifySouth,
                        routeStage: committedWorld.RouteStage,
                        revision: committedWorld.Revision,
                        message: verifyMsg,
                        worldSnapshot: committedWorld.Clone(),
                        playerSnapshot: player.Clone(),
                        playerSyncPending: playerSyncPending);
                });

            return txResult.Executed
                ? txResult.Value
                : MapTransactionLockFailure(txResult.LockStatus, DiscoveryActionIds.VerifySouth, "Penyimpanan dunia sedang sibuk. Coba lagi sesaat.", "Gagal membaca penyimpanan dunia.");
        }

        private BoardSubmissionResult PickupRopeTransactional(
            string safeWorldId,
            string safePlayerId,
            string displayName)
        {
            WorldTransactionResult<BoardSubmissionResult> txResult = transactionalStore.ExecuteWorldTransaction(
                safeWorldId,
                tx =>
                {
                    StoreLoadResult<WorldState> worldLoad = tx.LoadWorldUnlocked(safeWorldId);
                    WorldState world = worldLoad.Value ?? WorldState.CreateDefault(safeWorldId);
                    if (worldLoad.Status == StoreOperationStatus.ReadOnlyFutureSchema || worldLoad.IsReadOnly)
                        return BuildStoreRejection(DiscoveryOutcome.RejectedReadOnlyFutureSchema, DiscoveryActionIds.PickupRope, world, null, "Data dunia berasal dari versi lebih baru dan dibuka hanya-baca.");
                    if (worldLoad.Status == StoreOperationStatus.IoError)
                        return BuildStoreRejection(DiscoveryOutcome.RejectedStoreFailure, DiscoveryActionIds.PickupRope, world, null, "Gagal membaca penyimpanan dunia. Gulungan tali belum diambil.");

                    StoreLoadResult<PlayerState> playerLoad = tx.LoadPlayerUnlocked(safeWorldId, safePlayerId);
                    PlayerState player = playerLoad.Value ?? PlayerState.CreateDefault(safeWorldId, safePlayerId);
                    if (playerLoad.Status == StoreOperationStatus.ReadOnlyFutureSchema || playerLoad.IsReadOnly)
                        return BuildStoreRejection(DiscoveryOutcome.RejectedReadOnlyFutureSchema, DiscoveryActionIds.PickupRope, world, player, "Data profil berasal dari versi lebih baru dan dibuka hanya-baca.");
                    if (playerLoad.Status == StoreOperationStatus.IoError)
                        return BuildStoreRejection(DiscoveryOutcome.RejectedStoreFailure, DiscoveryActionIds.PickupRope, world, player, "Gagal membaca penyimpanan profil. Gulungan tali belum diambil.");

                    bool reconciled = ApplyIdempotentReconciliation(world, player);

                    if (world.RouteStage >= RouteStage.RopeInstalled || world.RopeInstalled != null)
                    {
                        PersistReconciledPlayerIfNeededUnlocked(tx, player, reconciled);
                        return new BoardSubmissionResult(
                            DiscoveryOutcome.RejectedDuplicateSubmission,
                            succeeded: false,
                            mutatedWorld: false,
                            actionId: DiscoveryActionIds.PickupRope,
                            routeStage: world.RouteStage,
                            revision: world.Revision,
                            message: "Jalur tali sudah terpasang di seberang sungai.",
                            worldSnapshot: world.Clone(),
                            playerSnapshot: player.Clone());
                    }

                    if (world.RouteStage != RouteStage.TwoWayVerified)
                    {
                        PersistReconciledPlayerIfNeededUnlocked(tx, player, reconciled);
                        return new BoardSubmissionResult(
                            DiscoveryOutcome.RejectedWrongStage,
                            succeeded: false,
                            mutatedWorld: false,
                            actionId: DiscoveryActionIds.PickupRope,
                            routeStage: world.RouteStage,
                            revision: world.Revision,
                            message: "Jalur dua arah belum disahkan. Sahkan laporan di Papan Selatan dahulu.",
                            worldSnapshot: world.Clone(),
                            playerSnapshot: player.Clone());
                    }

                    if (player.CarryingRope)
                    {
                        PersistReconciledPlayerIfNeededUnlocked(tx, player, reconciled);
                        return new BoardSubmissionResult(
                            DiscoveryOutcome.AlreadyRecorded,
                            succeeded: false,
                            mutatedWorld: false,
                            actionId: DiscoveryActionIds.PickupRope,
                            routeStage: world.RouteStage,
                            revision: world.Revision,
                            message: "Kamu sudah membawa gulungan tali. Pasang jalur penyeberangan di Papan Selatan.",
                            worldSnapshot: world.Clone(),
                            playerSnapshot: player.Clone());
                    }

                    string resolvedName = ResolveDisplayName(displayName, player.DisplayName);
                    PlayerState candidatePlayer = player.Clone();
                    candidatePlayer.DisplayName = resolvedName;
                    candidatePlayer.CarryingRope = true;
                    candidatePlayer.UpdatedAtUtc = FormatUtcNow();

                    // Pengambilan tali HANYA menyimpan PlayerState secara atomik dan TIDAK mengubah WorldState.Revision.
                    StoreSaveResult<PlayerState> saveRes = tx.TryCommitPlayerUnlocked(
                        candidatePlayer,
                        worldAlreadyValidatedWritable: true,
                        playerAlreadyValidatedWritable: true);
                    if (saveRes.Status == StoreOperationStatus.ReadOnlyFutureSchema)
                        return BuildStoreRejection(DiscoveryOutcome.RejectedReadOnlyFutureSchema, DiscoveryActionIds.PickupRope, world, player, "Data profil berasal dari versi lebih baru dan dibuka hanya-baca.");
                    if (!saveRes.Succeeded || saveRes.Status != StoreOperationStatus.Ok)
                        return BuildStoreRejection(DiscoveryOutcome.RejectedStoreFailure, DiscoveryActionIds.PickupRope, world, player, "Gagal menyimpan pengambilan tali. Coba lagi.");

                    return new BoardSubmissionResult(
                        DiscoveryOutcome.Success,
                        succeeded: true,
                        mutatedWorld: false,
                        actionId: DiscoveryActionIds.PickupRope,
                        routeStage: world.RouteStage,
                        revision: world.Revision,
                        message: "Gulungan tali siap digunakan. Pasang jalur penyeberangan di Papan Selatan.",
                        worldSnapshot: world.Clone(),
                        playerSnapshot: candidatePlayer.Clone());
                });

            return txResult.Executed
                ? txResult.Value
                : MapTransactionLockFailure(txResult.LockStatus, DiscoveryActionIds.PickupRope, "Penyimpanan dunia sedang sibuk. Gulungan tali belum diambil.", "Gagal membaca penyimpanan dunia. Gulungan tali belum diambil.");
        }

        private BoardSubmissionResult InstallRopeTransactional(
            string safeWorldId,
            string safePlayerId,
            string displayName,
            int? expectedRevision)
        {
            WorldTransactionResult<BoardSubmissionResult> txResult = transactionalStore.ExecuteWorldTransaction(
                safeWorldId,
                tx =>
                {
                    StoreLoadResult<WorldState> worldLoad = tx.LoadWorldUnlocked(safeWorldId);
                    WorldState world = worldLoad.Value ?? WorldState.CreateDefault(safeWorldId);
                    if (worldLoad.Status == StoreOperationStatus.ReadOnlyFutureSchema || worldLoad.IsReadOnly)
                        return BuildStoreRejection(DiscoveryOutcome.RejectedReadOnlyFutureSchema, DiscoveryActionIds.InstallRope, world, null, "Data dunia berasal dari versi lebih baru dan dibuka hanya-baca.");
                    if (worldLoad.Status == StoreOperationStatus.IoError)
                        return BuildStoreRejection(DiscoveryOutcome.RejectedStoreFailure, DiscoveryActionIds.InstallRope, world, null, "Gagal membaca penyimpanan dunia. Jalur tali belum dipasang.");

                    StoreLoadResult<PlayerState> playerLoad = tx.LoadPlayerUnlocked(safeWorldId, safePlayerId);
                    PlayerState player = playerLoad.Value ?? PlayerState.CreateDefault(safeWorldId, safePlayerId);
                    if (playerLoad.Status == StoreOperationStatus.ReadOnlyFutureSchema || playerLoad.IsReadOnly)
                        return BuildStoreRejection(DiscoveryOutcome.RejectedReadOnlyFutureSchema, DiscoveryActionIds.InstallRope, world, player, "Data profil berasal dari versi lebih baru dan dibuka hanya-baca.");
                    if (playerLoad.Status == StoreOperationStatus.IoError)
                        return BuildStoreRejection(DiscoveryOutcome.RejectedStoreFailure, DiscoveryActionIds.InstallRope, world, player, "Gagal membaca penyimpanan profil. Jalur tali belum dipasang.");

                    bool reconciled = ApplyIdempotentReconciliation(world, player);
                    string resolvedName = ResolveDisplayName(displayName, player.DisplayName);

                    int baseRevision = expectedRevision ?? world.Revision;
                    if (world.Revision != baseRevision)
                    {
                        PersistReconciledPlayerIfNeededUnlocked(tx, player, reconciled);
                        string staleMsg = world.RouteStage >= RouteStage.RopeInstalled && world.RopeInstalled != null
                            ? "Jalur tali sudah dipasang " + (string.IsNullOrEmpty(world.RopeInstalled.PrimaryDisplayName) ? PlayerState.DefaultDisplayName : world.RopeInstalled.PrimaryDisplayName) + "."
                            : "Status papan telah berubah. Periksa kembali catatan terbaru.";

                        return new BoardSubmissionResult(
                            DiscoveryOutcome.RejectedStaleRevision,
                            succeeded: false,
                            mutatedWorld: false,
                            actionId: DiscoveryActionIds.InstallRope,
                            routeStage: world.RouteStage,
                            revision: world.Revision,
                            message: staleMsg,
                            worldSnapshot: world.Clone(),
                            playerSnapshot: player.Clone());
                    }

                    if (world.RouteStage >= RouteStage.RopeInstalled || world.RopeInstalled != null)
                    {
                        PersistReconciledPlayerIfNeededUnlocked(tx, player, reconciled);
                        string installerName = world.RopeInstalled != null && !string.IsNullOrEmpty(world.RopeInstalled.PrimaryDisplayName)
                            ? world.RopeInstalled.PrimaryDisplayName
                            : PlayerState.DefaultDisplayName;
                        return new BoardSubmissionResult(
                            DiscoveryOutcome.RejectedDuplicateSubmission,
                            succeeded: false,
                            mutatedWorld: false,
                            actionId: DiscoveryActionIds.InstallRope,
                            routeStage: world.RouteStage,
                            revision: world.Revision,
                            message: "Jalur tali sudah dipasang " + installerName + ".",
                            worldSnapshot: world.Clone(),
                            playerSnapshot: player.Clone());
                    }

                    if (world.RouteStage != RouteStage.TwoWayVerified || world.FirstFinder == null || world.VerifiedReturn == null)
                    {
                        PersistReconciledPlayerIfNeededUnlocked(tx, player, reconciled);
                        return new BoardSubmissionResult(
                            DiscoveryOutcome.RejectedWrongStage,
                            succeeded: false,
                            mutatedWorld: false,
                            actionId: DiscoveryActionIds.InstallRope,
                            routeStage: world.RouteStage,
                            revision: world.Revision,
                            message: "Jalur dua arah harus disahkan dahulu sebelum memasang tali.",
                            worldSnapshot: world.Clone(),
                            playerSnapshot: player.Clone());
                    }

                    if (player.HasSubmittedRole(DiscoveryActionIds.InstallRope))
                    {
                        PersistReconciledPlayerIfNeededUnlocked(tx, player, reconciled);
                        return new BoardSubmissionResult(
                            DiscoveryOutcome.RejectedDuplicateSubmission,
                            succeeded: false,
                            mutatedWorld: false,
                            actionId: DiscoveryActionIds.InstallRope,
                            routeStage: world.RouteStage,
                            revision: world.Revision,
                            message: "Pemasangan jalur tali sudah pernah dicatat.",
                            worldSnapshot: world.Clone(),
                            playerSnapshot: player.Clone());
                    }

                    if (!player.CarryingRope)
                    {
                        PersistReconciledPlayerIfNeededUnlocked(tx, player, reconciled);
                        return new BoardSubmissionResult(
                            DiscoveryOutcome.RejectedMissingProof,
                            succeeded: false,
                            mutatedWorld: false,
                            actionId: DiscoveryActionIds.InstallRope,
                            routeStage: world.RouteStage,
                            revision: world.Revision,
                            message: "Ambil gulungan tali di dekat gerobak kayu terlebih dahulu.",
                            worldSnapshot: world.Clone(),
                            playerSnapshot: player.Clone());
                    }

                    string nowUtc = FormatUtcNow();
                    WorldState candidateWorld = world.Clone();
                    if (string.IsNullOrEmpty(candidateWorld.CreatedAtUtc))
                        candidateWorld.CreatedAtUtc = nowUtc;

                    candidateWorld.RouteStage = RouteStage.RopeInstalled;
                    candidateWorld.Revision = baseRevision + 1;
                    candidateWorld.UpdatedAtUtc = nowUtc;
                    candidateWorld.RopeInstalled = new ContributionCredit
                    {
                        Role = DiscoveryActionIds.InstallRope,
                        Members = new List<CreditMember> { new CreditMember(safePlayerId, resolvedName) },
                        RecordedAtUtc = nowUtc,
                        SubmissionKey = DiscoveryActionIds.InstallRope + ":" + safeWorldId
                    };
                    candidateWorld.History.Add(new ContributionHistoryEntry
                    {
                        Seq = candidateWorld.Revision,
                        EventType = DiscoveryActionIds.InstallRope,
                        ActorIds = new List<string> { safePlayerId },
                        ActorNames = new List<string> { resolvedName },
                        AtUtc = nowUtc,
                        Detail = string.Empty
                    });

                    // Transaction safety (world-first): CAS disk wajib berhasil sebelum mengonsumsi CarryingRope atau membangun jembatan.
                    StoreSaveResult<WorldState> worldSave = tx.TryCommitWorldUnlocked(candidateWorld, baseRevision, world);
                    if (!worldSave.Succeeded)
                    {
                        if (worldSave.Status == StoreOperationStatus.ReadOnlyFutureSchema)
                            return BuildStoreRejection(DiscoveryOutcome.RejectedReadOnlyFutureSchema, DiscoveryActionIds.InstallRope, worldSave.LatestSnapshot ?? world, player, "Data dunia berasal dari versi lebih baru dan dibuka hanya-baca.");
                        if (worldSave.Status != StoreOperationStatus.StaleRevision)
                            return BuildStoreRejection(DiscoveryOutcome.RejectedStoreFailure, DiscoveryActionIds.InstallRope, worldSave.LatestSnapshot ?? world, player, "Gagal menyimpan pemasangan jalur tali. Gulungan tali tetap disimpan.");

                        WorldState latest = worldSave.LatestSnapshot ?? world;
                        bool staleReconciled = reconciled || (latest != null && ApplyIdempotentReconciliation(latest, player));
                        PersistReconciledPlayerIfNeededUnlocked(tx, player, staleReconciled);

                        string conflictMsg = latest != null && latest.RouteStage >= RouteStage.RopeInstalled && latest.RopeInstalled != null
                            ? "Jalur tali sudah dipasang " + (string.IsNullOrEmpty(latest.RopeInstalled.PrimaryDisplayName) ? PlayerState.DefaultDisplayName : latest.RopeInstalled.PrimaryDisplayName) + "."
                            : "Status papan telah berubah. Periksa kembali catatan terbaru.";

                        return new BoardSubmissionResult(
                            DiscoveryOutcome.RejectedStaleRevision,
                            succeeded: false,
                            mutatedWorld: false,
                            actionId: DiscoveryActionIds.InstallRope,
                            routeStage: latest != null ? latest.RouteStage : world.RouteStage,
                            revision: latest != null ? latest.Revision : world.Revision,
                            message: conflictMsg,
                            worldSnapshot: latest != null ? latest.Clone() : world.Clone(),
                            playerSnapshot: player.Clone());
                    }

                    WorldState committedWorld = worldSave.LatestSnapshot ?? candidateWorld;

                    // Fault-injection hook opsional untuk pengujian interrupted transaction pasca commit world
                    transactionFaultHook?.Invoke(AtomicWriteStage.AfterWorldCommitBeforePlayerSave, safeWorldId);

                    player.DisplayName = resolvedName;
                    player.CarryingRope = false;
                    if (!player.HasSubmittedRole(DiscoveryActionIds.InstallRope))
                        player.SubmittedRoles.Add(DiscoveryActionIds.InstallRope);
                    player.LastSyncedWorldRevision = Math.Max(player.LastSyncedWorldRevision, committedWorld.Revision);
                    player.UpdatedAtUtc = nowUtc;

                    StoreSaveResult<PlayerState> playerSave = tx.TryCommitPlayerUnlocked(
                        player,
                        worldAlreadyValidatedWritable: true,
                        playerAlreadyValidatedWritable: true);
                    bool playerSyncPending = !playerSave.Succeeded || playerSave.Status != StoreOperationStatus.Ok;

                    string installMsg = "Jalur tali terpasang oleh " + resolvedName + ". Lintasan aman siap dilalui meski arus tinggi.";
                    if (playerSyncPending)
                        installMsg += " Sinkronisasi profil tertunda dan akan dipulihkan otomatis.";

                    return new BoardSubmissionResult(
                        DiscoveryOutcome.Success,
                        succeeded: true,
                        mutatedWorld: true,
                        actionId: DiscoveryActionIds.InstallRope,
                        routeStage: committedWorld.RouteStage,
                        revision: committedWorld.Revision,
                        message: installMsg,
                        worldSnapshot: committedWorld.Clone(),
                        playerSnapshot: player.Clone(),
                        playerSyncPending: playerSyncPending);
                });

            return txResult.Executed
                ? txResult.Value
                : MapTransactionLockFailure(txResult.LockStatus, DiscoveryActionIds.InstallRope, "Penyimpanan dunia sedang sibuk. Pemasangan jalur tali dibatalkan.", "Gagal membaca penyimpanan dunia. Jalur tali belum dipasang.");
        }

        private BoardSubmissionResult InspectPaperBoatsTransactional(
            string safeWorldId,
            string safePlayerId,
            string displayName)
        {
            WorldTransactionResult<BoardSubmissionResult> txResult = transactionalStore.ExecuteWorldTransaction(
                safeWorldId,
                tx =>
                {
                    StoreLoadResult<WorldState> worldLoad = tx.LoadWorldUnlocked(safeWorldId);
                    WorldState world = worldLoad.Value ?? WorldState.CreateDefault(safeWorldId);
                    if (worldLoad.Status == StoreOperationStatus.ReadOnlyFutureSchema || worldLoad.IsReadOnly)
                        return BuildStoreRejection(DiscoveryOutcome.RejectedReadOnlyFutureSchema, DiscoveryActionIds.InspectBoats, world, null, "Data dunia berasal dari versi lebih baru dan dibuka hanya-baca.");
                    if (worldLoad.Status == StoreOperationStatus.IoError)
                        return BuildStoreRejection(DiscoveryOutcome.RejectedStoreFailure, DiscoveryActionIds.InspectBoats, world, null, "Gagal membaca penyimpanan dunia.");

                    StoreLoadResult<PlayerState> playerLoad = tx.LoadPlayerUnlocked(safeWorldId, safePlayerId);
                    PlayerState player = playerLoad.Value ?? PlayerState.CreateDefault(safeWorldId, safePlayerId);
                    if (playerLoad.Status == StoreOperationStatus.ReadOnlyFutureSchema || playerLoad.IsReadOnly)
                        return BuildStoreRejection(DiscoveryOutcome.RejectedReadOnlyFutureSchema, DiscoveryActionIds.InspectBoats, world, player, "Data pemain berasal dari versi lebih baru dan dibuka hanya-baca.");
                    if (playerLoad.Status == StoreOperationStatus.IoError)
                        return BuildStoreRejection(DiscoveryOutcome.RejectedStoreFailure, DiscoveryActionIds.InspectBoats, world, player, "Gagal membaca penyimpanan profil.");

                    bool reconciled = ApplyIdempotentReconciliation(world, player);
                    string resolvedName = ResolveDisplayName(displayName, player.DisplayName);
                    bool nameChanged = !string.Equals(player.DisplayName, resolvedName, StringComparison.Ordinal);
                    bool newlyInspected = !player.InspectedBoats;

                    if (newlyInspected || reconciled || nameChanged)
                    {
                        player.DisplayName = resolvedName;
                        player.InspectedBoats = true;
                        player.UpdatedAtUtc = FormatUtcNow();

                        StoreSaveResult<PlayerState> saveRes = tx.TryCommitPlayerUnlocked(
                            player,
                            worldAlreadyValidatedWritable: true,
                            playerAlreadyValidatedWritable: true);

                        if (!saveRes.Succeeded || saveRes.Status != StoreOperationStatus.Ok)
                        {
                            DiscoveryOutcome outcome = saveRes.Status == StoreOperationStatus.ReadOnlyFutureSchema
                                ? DiscoveryOutcome.RejectedReadOnlyFutureSchema
                                : DiscoveryOutcome.RejectedStoreFailure;
                            return BuildStoreRejection(outcome, DiscoveryActionIds.InspectBoats, world, player, "Gagal menyimpan status pemeriksaan perahu.");
                        }
                    }

                    return new BoardSubmissionResult(
                        DiscoveryOutcome.Inspected,
                        succeeded: true,
                        mutatedWorld: false,
                        actionId: DiscoveryActionIds.InspectBoats,
                        routeStage: world.RouteStage,
                        revision: world.Revision,
                        message: FormatPaperBoatInspectionMessage(world),
                        worldSnapshot: world.Clone(),
                        playerSnapshot: player.Clone(),
                        playerSyncPending: false);
                });

            return txResult.Executed
                ? txResult.Value
                : MapTransactionLockFailure(txResult.LockStatus, DiscoveryActionIds.InspectBoats, "Penyimpanan dunia sedang sibuk. Coba lagi sesaat.", "Gagal membaca penyimpanan dunia.");
        }

        private BoardSubmissionResult LaunchPaperBoatTransactional(
            string safeWorldId,
            string safePlayerId,
            string canonicalSeal,
            double southPhaseSeconds,
            string displayName,
            int? expectedRevision)
        {
            WorldTransactionResult<BoardSubmissionResult> txResult = transactionalStore.ExecuteWorldTransaction(
                safeWorldId,
                tx =>
                {
                    StoreLoadResult<WorldState> worldLoad = tx.LoadWorldUnlocked(safeWorldId);
                    WorldState world = worldLoad.Value ?? WorldState.CreateDefault(safeWorldId);
                    if (worldLoad.Status == StoreOperationStatus.ReadOnlyFutureSchema || worldLoad.IsReadOnly)
                        return BuildStoreRejection(DiscoveryOutcome.RejectedReadOnlyFutureSchema, DiscoveryActionIds.LaunchBoat, world, null, "Data dunia berasal dari versi lebih baru dan dibuka hanya-baca.");
                    if (worldLoad.Status == StoreOperationStatus.IoError)
                        return BuildStoreRejection(DiscoveryOutcome.RejectedStoreFailure, DiscoveryActionIds.LaunchBoat, world, null, "Gagal membaca penyimpanan dunia.");

                    StoreLoadResult<PlayerState> playerLoad = tx.LoadPlayerUnlocked(safeWorldId, safePlayerId);
                    PlayerState player = playerLoad.Value ?? PlayerState.CreateDefault(safeWorldId, safePlayerId);
                    if (playerLoad.Status == StoreOperationStatus.ReadOnlyFutureSchema || playerLoad.IsReadOnly)
                        return BuildStoreRejection(DiscoveryOutcome.RejectedReadOnlyFutureSchema, DiscoveryActionIds.LaunchBoat, world, player, "Data pemain berasal dari versi lebih baru dan dibuka hanya-baca.");
                    if (playerLoad.Status == StoreOperationStatus.IoError)
                        return BuildStoreRejection(DiscoveryOutcome.RejectedStoreFailure, DiscoveryActionIds.LaunchBoat, world, player, "Gagal membaca penyimpanan profil.");

                    bool reconciled = ApplyIdempotentReconciliation(world, player);

                    if (!IsPaperBoatLaunchPhaseOpen(southPhaseSeconds))
                    {
                        PersistReconciledPlayerIfNeededUnlocked(tx, player, reconciled);
                        return new BoardSubmissionResult(
                            DiscoveryOutcome.RejectedWrongPhase,
                            succeeded: false,
                            mutatedWorld: false,
                            actionId: DiscoveryActionIds.LaunchBoat,
                            routeStage: world.RouteStage,
                            revision: world.Revision,
                            message: "Kisi saluran tertutup saat arus tinggi. Tunggu arus surut untuk meluncurkan perahu.",
                            worldSnapshot: world.Clone(),
                            playerSnapshot: player.Clone());
                    }

                    string resolvedName = ResolveDisplayName(displayName, player.DisplayName);
                    int baseRevision = expectedRevision ?? world.Revision;
                    if (world.Revision != baseRevision)
                    {
                        PersistReconciledPlayerIfNeededUnlocked(tx, player, reconciled);
                        return new BoardSubmissionResult(
                            DiscoveryOutcome.RejectedStaleRevision,
                            succeeded: false,
                            mutatedWorld: false,
                            actionId: DiscoveryActionIds.LaunchBoat,
                            routeStage: world.RouteStage,
                            revision: world.Revision,
                            message: "Status dunia telah berubah. Periksa kembali catatan terbaru.",
                            worldSnapshot: world.Clone(),
                            playerSnapshot: player.Clone());
                    }

                    if (player.HasSentBoat || player.HasSubmittedRole(DiscoveryActionIds.LaunchBoat))
                    {
                        PersistReconciledPlayerIfNeededUnlocked(tx, player, reconciled);
                        return new BoardSubmissionResult(
                            DiscoveryOutcome.RejectedDuplicateSubmission,
                            succeeded: false,
                            mutatedWorld: false,
                            actionId: DiscoveryActionIds.LaunchBoat,
                            routeStage: world.RouteStage,
                            revision: world.Revision,
                            message: "Karakter ini sudah pernah meluncurkan perahu kertas.",
                            worldSnapshot: world.Clone(),
                            playerSnapshot: player.Clone());
                    }

                    string nowUtc = FormatUtcNow();
                    WorldState candidateWorld = world.Clone();
                    if (string.IsNullOrEmpty(candidateWorld.CreatedAtUtc))
                        candidateWorld.CreatedAtUtc = nowUtc;

                    // Pre-eviction durable profile sync di bawah WorldLockScope yang sama:
                    // pastikan pengirim lama yang akan di-evict dari history memiliki HasSentBoat=true durabel di disk
                    // sebelum WorldState baru di-commit, sehingga bukti torn-write tidak pernah hilang.
                    List<ContributionHistoryEntry> evictedEntries = CollectAndTrimLaunchBoatHistory(candidateWorld);
                    for (int i = 0; i < evictedEntries.Count; i++)
                    {
                        ContributionHistoryEntry evicted = evictedEntries[i];
                        string evictedPlayerId = evicted != null && evicted.ActorIds != null && evicted.ActorIds.Count > 0
                            ? SanitizeIdentifier(evicted.ActorIds[0])
                            : string.Empty;
                        if (string.IsNullOrEmpty(evictedPlayerId) || string.Equals(evictedPlayerId, safePlayerId, StringComparison.Ordinal))
                            continue;

                        StoreLoadResult<PlayerState> evLoad = tx.LoadPlayerUnlocked(safeWorldId, evictedPlayerId);
                        if (evLoad.Status == StoreOperationStatus.ReadOnlyFutureSchema || evLoad.IsReadOnly)
                        {
                            PersistReconciledPlayerIfNeededUnlocked(tx, player, reconciled);
                            return BuildStoreRejection(DiscoveryOutcome.RejectedReadOnlyFutureSchema, DiscoveryActionIds.LaunchBoat, world, player, "Profil pengirim lama hanya-baca sehingga riwayat tidak dapat digeser.");
                        }
                        if (evLoad.Status == StoreOperationStatus.IoError)
                        {
                            PersistReconciledPlayerIfNeededUnlocked(tx, player, reconciled);
                            return BuildStoreRejection(DiscoveryOutcome.RejectedStoreFailure, DiscoveryActionIds.LaunchBoat, world, player, "Gagal membaca profil pengirim lama sebelum pemangkasan riwayat.");
                        }

                        PlayerState evictedPlayer = evLoad.Value ?? PlayerState.CreateDefault(safeWorldId, evictedPlayerId);
                        bool evMutated = ApplyEvictedLaunchBoatProof(world, evicted, evictedPlayer);
                        if (evLoad.IsFreshDefault || evMutated)
                        {
                            evictedPlayer.UpdatedAtUtc = nowUtc;
                            StoreSaveResult<PlayerState> evSave = tx.TryCommitPlayerUnlocked(
                                evictedPlayer,
                                worldAlreadyValidatedWritable: true,
                                playerAlreadyValidatedWritable: true);
                            if (!evSave.Succeeded || evSave.Status != StoreOperationStatus.Ok)
                            {
                                PersistReconciledPlayerIfNeededUnlocked(tx, player, reconciled);
                                DiscoveryOutcome evOutcome = evSave.Status == StoreOperationStatus.ReadOnlyFutureSchema
                                    ? DiscoveryOutcome.RejectedReadOnlyFutureSchema
                                    : DiscoveryOutcome.RejectedStoreFailure;
                                return BuildStoreRejection(evOutcome, DiscoveryActionIds.LaunchBoat, world, player, "Gagal menyinkronkan profil pengirim lama sebelum pemangkasan riwayat.");
                            }
                        }
                    }

                    candidateWorld.Revision = baseRevision + 1;
                    candidateWorld.UpdatedAtUtc = nowUtc;
                    candidateWorld.TotalBoatsSent = world.TotalBoatsSent + 1;
                    candidateWorld.PaperBoat = new PaperBoatState
                    {
                        SenderPlayerId = safePlayerId,
                        SenderDisplayName = resolvedName,
                        Seal = canonicalSeal,
                        LaunchedAtUtc = nowUtc,
                        IsNpcDefault = false
                    };
                    int nextSeq = ComputeNextHistorySeq(world, candidateWorld.Revision);
                    candidateWorld.History.Add(new ContributionHistoryEntry
                    {
                        Seq = nextSeq,
                        EventType = DiscoveryActionIds.LaunchBoat,
                        ActorIds = new List<string> { safePlayerId },
                        ActorNames = new List<string> { resolvedName },
                        AtUtc = nowUtc,
                        Detail = canonicalSeal
                    });

                    StoreSaveResult<WorldState> worldSave = tx.TryCommitWorldUnlocked(candidateWorld, baseRevision, world);
                    if (!worldSave.Succeeded)
                    {
                        PersistReconciledPlayerIfNeededUnlocked(tx, player, reconciled);
                        if (worldSave.Status == StoreOperationStatus.ReadOnlyFutureSchema)
                            return BuildStoreRejection(DiscoveryOutcome.RejectedReadOnlyFutureSchema, DiscoveryActionIds.LaunchBoat, worldSave.LatestSnapshot ?? world, player, "Data dunia berasal dari versi lebih baru dan dibuka hanya-baca.");
                        if (worldSave.Status != StoreOperationStatus.StaleRevision)
                            return BuildStoreRejection(DiscoveryOutcome.RejectedStoreFailure, DiscoveryActionIds.LaunchBoat, worldSave.LatestSnapshot ?? world, player, "Gagal menyimpan peluncuran perahu kertas.");

                        WorldState latest = worldSave.LatestSnapshot ?? world;
                        return new BoardSubmissionResult(
                            DiscoveryOutcome.RejectedStaleRevision,
                            succeeded: false,
                            mutatedWorld: false,
                            actionId: DiscoveryActionIds.LaunchBoat,
                            routeStage: latest.RouteStage,
                            revision: latest.Revision,
                            message: "Status dunia telah berubah. Periksa kembali catatan terbaru.",
                            worldSnapshot: latest.Clone(),
                            playerSnapshot: player.Clone());
                    }

                    WorldState committedWorld = worldSave.LatestSnapshot ?? candidateWorld;

                    transactionFaultHook?.Invoke(AtomicWriteStage.AfterWorldCommitBeforePlayerSave, safeWorldId);

                    player.DisplayName = resolvedName;
                    player.HasSentBoat = true;
                    player.SentBoatSeal = canonicalSeal;
                    if (!player.HasSubmittedRole(DiscoveryActionIds.LaunchBoat))
                        player.SubmittedRoles.Add(DiscoveryActionIds.LaunchBoat);
                    player.LastSyncedWorldRevision = Math.Max(player.LastSyncedWorldRevision, committedWorld.Revision);
                    player.UpdatedAtUtc = nowUtc;

                    StoreSaveResult<PlayerState> playerSave = tx.TryCommitPlayerUnlocked(
                        player,
                        worldAlreadyValidatedWritable: true,
                        playerAlreadyValidatedWritable: true);
                    bool playerSyncPending = !playerSave.Succeeded || playerSave.Status != StoreOperationStatus.Ok;

                    string launchMsg = "Perahu kertas bersegel " + canonicalSeal + " diluncurkan oleh " + resolvedName + ".";
                    if (playerSyncPending)
                        launchMsg += " Sinkronisasi profil tertunda dan akan dipulihkan otomatis.";

                    return new BoardSubmissionResult(
                        DiscoveryOutcome.Success,
                        succeeded: true,
                        mutatedWorld: true,
                        actionId: DiscoveryActionIds.LaunchBoat,
                        routeStage: committedWorld.RouteStage,
                        revision: committedWorld.Revision,
                        message: launchMsg,
                        worldSnapshot: committedWorld.Clone(),
                        playerSnapshot: player.Clone(),
                        playerSyncPending: playerSyncPending);
                });

            return txResult.Executed
                ? txResult.Value
                : MapTransactionLockFailure(txResult.LockStatus, DiscoveryActionIds.LaunchBoat, "Penyimpanan dunia sedang sibuk. Perahu belum diluncurkan.", "Gagal membaca penyimpanan dunia.");
        }

        private void PersistReconciledPlayerIfNeededUnlocked(IWorldTransactionScope tx, PlayerState player, bool reconciled)
        {
            if (!reconciled || player == null)
                return;

            player.UpdatedAtUtc = FormatUtcNow();
            tx.TryCommitPlayerUnlocked(player, worldAlreadyValidatedWritable: true, playerAlreadyValidatedWritable: true);
        }

        private static BoardSubmissionResult MapTransactionLockFailure(
            StoreOperationStatus lockStatus,
            string actionId,
            string busyMessage,
            string ioErrorMessage)
        {
            if (lockStatus == StoreOperationStatus.StoreBusy)
                return BuildStoreRejection(DiscoveryOutcome.RejectedStoreBusy, actionId, null, null, busyMessage);
            if (lockStatus == StoreOperationStatus.InvalidIdentifier)
                return BuildStoreRejection(DiscoveryOutcome.RejectedInvalidArgument, actionId, null, null, "Identitas dunia atau pemain tidak valid.");
            return BuildStoreRejection(DiscoveryOutcome.RejectedStoreFailure, actionId, null, null, ioErrorMessage);
        }

        private static BoardSubmissionResult BuildStoreRejection(
            DiscoveryOutcome outcome,
            string actionId,
            WorldState world,
            PlayerState player,
            string message)
        {
            return new BoardSubmissionResult(
                outcome,
                succeeded: false,
                mutatedWorld: false,
                actionId: actionId,
                routeStage: world != null ? world.RouteStage : RouteStage.Unreported,
                revision: world != null ? world.Revision : 0,
                message: message,
                worldSnapshot: world != null ? world.Clone() : null,
                playerSnapshot: player != null ? player.Clone() : null);
        }
    }
}
