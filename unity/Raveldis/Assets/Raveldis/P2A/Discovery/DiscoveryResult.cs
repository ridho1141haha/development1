namespace Raveldis.P2A.Discovery
{
    public enum ProofDirection
    {
        North = 0,
        South = 1
    }

    public enum DiscoveryOutcome
    {
        Success = 0,
        AlreadyRecorded = 1,
        RejectedMissingProof = 2,
        RejectedWrongStage = 3,
        RejectedDuplicateSubmission = 4,
        RejectedInvalidArgument = 5,
        Inspected = 6,
        RejectedStaleRevision = 7,
        RejectedStoreBusy = 8,
        RejectedReadOnlyFutureSchema = 9,
        RejectedStoreFailure = 10,
        RejectedWrongPhase = 11
    }

    /// <summary>
    /// Hasil pencatatan bukti pribadi (idempoten).
    /// </summary>
    public readonly struct PersonalProofResult
    {
        public readonly DiscoveryOutcome Outcome;
        public readonly ProofDirection Direction;
        public readonly bool NewlyRecorded;
        public readonly bool HasNorthProof;
        public readonly bool HasSouthProof;
        public readonly PlayerState PlayerSnapshot;

        public PersonalProofResult(
            DiscoveryOutcome outcome,
            ProofDirection direction,
            bool newlyRecorded,
            bool hasNorthProof,
            bool hasSouthProof,
            PlayerState playerSnapshot)
        {
            Outcome = outcome;
            Direction = direction;
            NewlyRecorded = newlyRecorded;
            HasNorthProof = hasNorthProof;
            HasSouthProof = hasSouthProof;
            PlayerSnapshot = playerSnapshot;
        }
    }

    /// <summary>
    /// Hasil aksi pelaporan atau verifikasi papan publik.
    /// </summary>
    public readonly struct BoardSubmissionResult
    {
        public readonly DiscoveryOutcome Outcome;
        public readonly bool Succeeded;
        public readonly bool MutatedWorld;
        public readonly bool PlayerSyncPending;
        public readonly string ActionId;
        public readonly RouteStage RouteStage;
        public readonly int Revision;
        public readonly string Message;
        public readonly WorldState WorldSnapshot;
        public readonly PlayerState PlayerSnapshot;

        public BoardSubmissionResult(
            DiscoveryOutcome outcome,
            bool succeeded,
            bool mutatedWorld,
            string actionId,
            RouteStage routeStage,
            int revision,
            string message,
            WorldState worldSnapshot,
            PlayerState playerSnapshot,
            bool playerSyncPending = false)
        {
            Outcome = outcome;
            Succeeded = succeeded;
            MutatedWorld = mutatedWorld;
            PlayerSyncPending = playerSyncPending;
            ActionId = actionId ?? string.Empty;
            RouteStage = routeStage;
            Revision = revision;
            Message = message ?? string.Empty;
            WorldSnapshot = worldSnapshot;
            PlayerSnapshot = playerSnapshot;
        }
    }

    /// <summary>
    /// Snapshot baca-saja untuk pemeriksaan status papan tanpa memutasi state dunia atau pemain.
    /// </summary>
    public readonly struct BoardInspectionSnapshot
    {
        public readonly string WorldId;
        public readonly string PlayerId;
        public readonly RouteStage RouteStage;
        public readonly int Revision;
        public readonly ContributionCredit FirstFinder;
        public readonly ContributionCredit VerifiedReturn;
        public readonly int HistoryCount;
        public readonly bool PlayerHasNorthProof;
        public readonly bool PlayerHasSouthProof;
        public readonly bool CanReportNorth;
        public readonly bool CanVerifySouth;
        public readonly string SummaryMessage;

        public BoardInspectionSnapshot(
            string worldId,
            string playerId,
            RouteStage routeStage,
            int revision,
            ContributionCredit firstFinder,
            ContributionCredit verifiedReturn,
            int historyCount,
            bool playerHasNorthProof,
            bool playerHasSouthProof,
            bool canReportNorth,
            bool canVerifySouth,
            string summaryMessage)
        {
            WorldId = worldId ?? string.Empty;
            PlayerId = playerId ?? string.Empty;
            RouteStage = routeStage;
            Revision = revision;
            FirstFinder = firstFinder;
            VerifiedReturn = verifiedReturn;
            HistoryCount = historyCount;
            PlayerHasNorthProof = playerHasNorthProof;
            PlayerHasSouthProof = playerHasSouthProof;
            CanReportNorth = canReportNorth;
            CanVerifySouth = canVerifySouth;
            SummaryMessage = summaryMessage ?? string.Empty;
        }
    }
}
