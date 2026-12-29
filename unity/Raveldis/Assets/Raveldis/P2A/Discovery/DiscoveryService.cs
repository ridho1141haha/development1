using System;
using System.Collections.Generic;

namespace Raveldis.P2A.Discovery
{
    /// <summary>
    /// Layanan domain pure-C# untuk bukti pribadi (Personal Proof) dan state machine papan publik
    /// (Unreported -> NorthReported -> TwoWayVerified).
    /// </summary>
    public sealed class DiscoveryService
    {
        public const int MaxIdentifierLength = 32;
        public const int MaxDisplayNameLength = 18;

        private readonly IWorldStateStore store;
        private readonly Func<DateTime> utcClock;

        public IWorldStateStore Store => store;

        public DiscoveryService(IWorldStateStore store = null, Func<DateTime> utcClock = null)
        {
            this.store = store ?? InMemoryWorldSessionStore.Shared;
            this.utcClock = utcClock ?? (() => DateTime.UtcNow);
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

            PlayerState player = store.LoadPlayer(safeWorldId, safePlayerId);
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
            store.SavePlayer(player);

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

            WorldState world = store.LoadWorld(safeWorldId);
            PlayerState player = store.LoadPlayer(safeWorldId, safePlayerId);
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

            // Transaction safety: mutasi dunia via CAS wajib diterima sebelum mengubah PlayerState / kredit / feedback sukses.
            if (!store.TrySaveWorld(candidateWorld, baseRevision, out WorldState committedWorld))
            {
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

            player.DisplayName = resolvedName;
            if (!player.HasSubmittedRole(DiscoveryActionIds.ReportNorth))
                player.SubmittedRoles.Add(DiscoveryActionIds.ReportNorth);
            player.UpdatedAtUtc = nowUtc;
            store.SavePlayer(player);

            return new BoardSubmissionResult(
                DiscoveryOutcome.Success,
                succeeded: true,
                mutatedWorld: true,
                actionId: DiscoveryActionIds.ReportNorth,
                routeStage: committedWorld.RouteStage,
                revision: committedWorld.Revision,
                message: "Jalur utara dicatat " + resolvedName + ". Buktikan perjalanan pulang lewat batu dan pulau.",
                worldSnapshot: committedWorld.Clone(),
                playerSnapshot: player.Clone());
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

            WorldState world = store.LoadWorld(safeWorldId);
            PlayerState player = store.LoadPlayer(safeWorldId, safePlayerId);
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

            if (world.RouteStage == RouteStage.TwoWayVerified || world.VerifiedReturn != null)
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

            // Transaction safety: mutasi dunia via CAS wajib diterima sebelum mengubah PlayerState / kredit / feedback sukses.
            if (!store.TrySaveWorld(candidateWorld, baseRevision, out WorldState committedWorld))
            {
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

            player.DisplayName = resolvedName;
            if (!player.HasSubmittedRole(DiscoveryActionIds.VerifySouth))
                player.SubmittedRoles.Add(DiscoveryActionIds.VerifySouth);
            player.UpdatedAtUtc = nowUtc;
            store.SavePlayer(player);

            string firstFinderName = committedWorld.FirstFinder != null && !string.IsNullOrEmpty(committedWorld.FirstFinder.PrimaryDisplayName)
                ? committedWorld.FirstFinder.PrimaryDisplayName
                : PlayerState.DefaultDisplayName;

            return new BoardSubmissionResult(
                DiscoveryOutcome.Success,
                succeeded: true,
                mutatedWorld: true,
                actionId: DiscoveryActionIds.VerifySouth,
                routeStage: committedWorld.RouteStage,
                revision: committedWorld.Revision,
                message: "Jalur dua arah sah. Penemu " + firstFinderName + ", pemeriksa " + resolvedName + ".",
                worldSnapshot: committedWorld.Clone(),
                playerSnapshot: player.Clone());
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

            if (stage == RouteStage.TwoWayVerified)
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
            if (world.RouteStage == RouteStage.TwoWayVerified)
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
    }
}
