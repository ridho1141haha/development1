using System;
using System.Collections.Generic;

namespace Raveldis.P2A.Discovery
{
    /// <summary>
    /// Anggota kontributor tunggal dalam catatan kredit publik (kompatibel dengan struktur members[] G8).
    /// </summary>
    [Serializable]
    public sealed class CreditMember
    {
        public string PlayerId = string.Empty;
        public string DisplayName = string.Empty;

        public CreditMember() { }

        public CreditMember(string playerId, string displayName)
        {
            PlayerId = playerId ?? string.Empty;
            DisplayName = displayName ?? string.Empty;
        }

        public CreditMember Clone()
        {
            return new CreditMember(PlayerId, DisplayName);
        }
    }

    /// <summary>
    /// Catatan kredit kontribusi publik (mis. FirstFinder / VerifiedReturn) yang bersifat immutable setelah tercatat.
    /// </summary>
    [Serializable]
    public sealed class ContributionCredit
    {
        public string Role = string.Empty;
        public List<CreditMember> Members = new List<CreditMember>();
        public string RecordedAtUtc = string.Empty;
        public string SubmissionKey = string.Empty;

        public string PrimaryPlayerId => Members != null && Members.Count > 0 ? Members[0].PlayerId : string.Empty;
        public string PrimaryDisplayName => Members != null && Members.Count > 0 ? Members[0].DisplayName : string.Empty;

        public bool IsEmpty()
        {
            bool hasMember = false;
            if (Members != null)
            {
                for (int i = 0; i < Members.Count; i++)
                {
                    if (Members[i] != null && (!string.IsNullOrWhiteSpace(Members[i].PlayerId) || !string.IsNullOrWhiteSpace(Members[i].DisplayName)))
                    {
                        hasMember = true;
                        break;
                    }
                }
            }

            return !hasMember
                && string.IsNullOrWhiteSpace(Role)
                && string.IsNullOrWhiteSpace(RecordedAtUtc)
                && string.IsNullOrWhiteSpace(SubmissionKey);
        }

        public bool ContainsPlayer(string playerId)
        {
            if (string.IsNullOrEmpty(playerId) || Members == null)
                return false;

            for (int i = 0; i < Members.Count; i++)
            {
                if (Members[i] != null && string.Equals(Members[i].PlayerId, playerId, StringComparison.Ordinal))
                    return true;
            }

            return false;
        }

        public ContributionCredit Clone()
        {
            var copy = new ContributionCredit
            {
                Role = Role ?? string.Empty,
                RecordedAtUtc = RecordedAtUtc ?? string.Empty,
                SubmissionKey = SubmissionKey ?? string.Empty,
                Members = new List<CreditMember>(Members != null ? Members.Count : 0)
            };

            if (Members != null)
            {
                for (int i = 0; i < Members.Count; i++)
                {
                    if (Members[i] != null)
                        copy.Members.Add(Members[i].Clone());
                }
            }

            return copy;
        }
    }

    /// <summary>
    /// Entri riwayat kontribusi publik yang berurutan secara monotonik.
    /// </summary>
    [Serializable]
    public sealed class ContributionHistoryEntry
    {
        public int Seq;
        public string EventType = string.Empty;
        public List<string> ActorIds = new List<string>();
        public List<string> ActorNames = new List<string>();
        public string AtUtc = string.Empty;
        public string Detail = string.Empty;

        public ContributionHistoryEntry Clone()
        {
            return new ContributionHistoryEntry
            {
                Seq = Seq,
                EventType = EventType ?? string.Empty,
                ActorIds = ActorIds != null ? new List<string>(ActorIds) : new List<string>(),
                ActorNames = ActorNames != null ? new List<string>(ActorNames) : new List<string>(),
                AtUtc = AtUtc ?? string.Empty,
                Detail = Detail ?? string.Empty
            };
        }
    }

    /// <summary>
    /// Tiga segel bawaan resmi perahu kertas Hulu Laren (G2/G8): tanpa teks bebas dan tanpa reward berulang.
    /// </summary>
    public enum PaperBoatSeal
    {
        None = 0,
        Gandum = 1,
        Daun = 2,
        Bintang = 3
    }

    /// <summary>
    /// Konstanta dan helper validasi/normalisasi segel perahu kertas serta identitas default NPC Aldren.
    /// </summary>
    public static class PaperBoatSeals
    {
        public const string Gandum = "Gandum";
        public const string Daun = "Daun";
        public const string Bintang = "Bintang";

        public const string DefaultNpcSenderId = "npc_aldren";
        public const string DefaultNpcSenderName = "Aldren";
        public const string DefaultNpcSeal = Gandum;

        public static bool IsValid(PaperBoatSeal seal)
        {
            return seal == PaperBoatSeal.Gandum
                || seal == PaperBoatSeal.Daun
                || seal == PaperBoatSeal.Bintang;
        }

        public static bool IsValid(string rawSeal)
        {
            return TryParse(rawSeal, out _);
        }

        public static bool TryParse(string rawSeal, out PaperBoatSeal seal)
        {
            if (!string.IsNullOrWhiteSpace(rawSeal))
            {
                string trimmed = rawSeal.Trim();
                if (string.Equals(trimmed, Gandum, StringComparison.OrdinalIgnoreCase))
                {
                    seal = PaperBoatSeal.Gandum;
                    return true;
                }
                if (string.Equals(trimmed, Daun, StringComparison.OrdinalIgnoreCase))
                {
                    seal = PaperBoatSeal.Daun;
                    return true;
                }
                if (string.Equals(trimmed, Bintang, StringComparison.OrdinalIgnoreCase))
                {
                    seal = PaperBoatSeal.Bintang;
                    return true;
                }
            }

            seal = PaperBoatSeal.None;
            return false;
        }

        public static string ToCanonicalString(PaperBoatSeal seal)
        {
            switch (seal)
            {
                case PaperBoatSeal.Gandum: return Gandum;
                case PaperBoatSeal.Daun: return Daun;
                case PaperBoatSeal.Bintang: return Bintang;
                default: return string.Empty;
            }
        }

        public static string Normalize(string rawSeal)
        {
            return TryParse(rawSeal, out PaperBoatSeal parsed)
                ? ToCanonicalString(parsed)
                : string.Empty;
        }
    }

    /// <summary>
    /// Catatan perahu kertas terakhir yang diluncurkan di dermaga Hulu Laren.
    /// Default sebelum ada pemain mengirim: NPC Aldren dengan segel Gandum (G2/G8).
    /// </summary>
    [Serializable]
    public sealed class PaperBoatState
    {
        public string SenderPlayerId = string.Empty;
        public string SenderDisplayName = string.Empty;
        public string Seal = string.Empty;
        public string LaunchedAtUtc = string.Empty;
        public bool IsNpcDefault;

        public bool IsEmpty()
        {
            return !IsNpcDefault
                && string.IsNullOrWhiteSpace(SenderPlayerId)
                && string.IsNullOrWhiteSpace(SenderDisplayName)
                && string.IsNullOrWhiteSpace(Seal)
                && string.IsNullOrWhiteSpace(LaunchedAtUtc);
        }

        public static PaperBoatState CreateNpcDefault()
        {
            return new PaperBoatState
            {
                SenderPlayerId = PaperBoatSeals.DefaultNpcSenderId,
                SenderDisplayName = PaperBoatSeals.DefaultNpcSenderName,
                Seal = PaperBoatSeals.DefaultNpcSeal,
                LaunchedAtUtc = string.Empty,
                IsNpcDefault = true
            };
        }

        public PaperBoatState Clone()
        {
            return new PaperBoatState
            {
                SenderPlayerId = SenderPlayerId ?? string.Empty,
                SenderDisplayName = SenderDisplayName ?? string.Empty,
                Seal = Seal ?? string.Empty,
                LaunchedAtUtc = LaunchedAtUtc ?? string.Empty,
                IsNpcDefault = IsNpcDefault
            };
        }
    }

    /// <summary>
    /// Status dunia publik bersama (shared board state) yang terpisah penuh dari bukti pribadi pemain.
    /// </summary>
    [Serializable]
    public sealed class WorldState
    {
        public const int CurrentSchemaVersion = 1;
        public const int MaxLaunchBoatHistoryEntries = 16;

        public string WorldId = string.Empty;
        public int SchemaVersion = CurrentSchemaVersion;
        public int Revision;
        public RouteStage RouteStage = RouteStage.Unreported;
        public ContributionCredit FirstFinder;
        public ContributionCredit VerifiedReturn;
        public ContributionCredit RopeInstalled;
        public PaperBoatState PaperBoat = PaperBoatState.CreateNpcDefault();
        public int TotalBoatsSent;
        public List<ContributionHistoryEntry> History = new List<ContributionHistoryEntry>();
        public string CreatedAtUtc = string.Empty;
        public string UpdatedAtUtc = string.Empty;

        public void NormalizeNullableContributions()
        {
            if (FirstFinder != null && FirstFinder.IsEmpty())
                FirstFinder = null;
            if (VerifiedReturn != null && VerifiedReturn.IsEmpty())
                VerifiedReturn = null;
            if (RopeInstalled != null && RopeInstalled.IsEmpty())
                RopeInstalled = null;

            if (PaperBoat == null || PaperBoat.IsEmpty())
            {
                PaperBoat = PaperBoatState.CreateNpcDefault();
            }
            else if (PaperBoat.IsNpcDefault)
            {
                PaperBoat.SenderPlayerId = string.IsNullOrWhiteSpace(PaperBoat.SenderPlayerId)
                    ? PaperBoatSeals.DefaultNpcSenderId
                    : PaperBoat.SenderPlayerId.Trim();
                PaperBoat.SenderDisplayName = string.IsNullOrWhiteSpace(PaperBoat.SenderDisplayName)
                    ? PaperBoatSeals.DefaultNpcSenderName
                    : PaperBoat.SenderDisplayName.Trim();
                PaperBoat.Seal = PaperBoatSeals.IsValid(PaperBoat.Seal)
                    ? PaperBoatSeals.Normalize(PaperBoat.Seal)
                    : PaperBoatSeals.DefaultNpcSeal;
                PaperBoat.LaunchedAtUtc = PaperBoat.LaunchedAtUtc ?? string.Empty;
            }
            else
            {
                PaperBoat.SenderPlayerId = PaperBoat.SenderPlayerId != null ? PaperBoat.SenderPlayerId.Trim() : string.Empty;
                PaperBoat.SenderDisplayName = PaperBoat.SenderDisplayName != null ? PaperBoat.SenderDisplayName.Trim() : string.Empty;
                if (PaperBoatSeals.TryParse(PaperBoat.Seal, out PaperBoatSeal parsedSeal))
                    PaperBoat.Seal = PaperBoatSeals.ToCanonicalString(parsedSeal);
                else
                    PaperBoat.Seal = PaperBoat.Seal != null ? PaperBoat.Seal.Trim() : string.Empty;
                PaperBoat.LaunchedAtUtc = PaperBoat.LaunchedAtUtc ?? string.Empty;
            }

            if (History == null)
                History = new List<ContributionHistoryEntry>();
        }

        public static WorldState CreateDefault(string worldId, string utcIsoTimestamp = null)
        {
            string stamp = utcIsoTimestamp ?? string.Empty;
            return new WorldState
            {
                WorldId = worldId ?? string.Empty,
                SchemaVersion = CurrentSchemaVersion,
                Revision = 0,
                RouteStage = RouteStage.Unreported,
                FirstFinder = null,
                VerifiedReturn = null,
                RopeInstalled = null,
                PaperBoat = PaperBoatState.CreateNpcDefault(),
                TotalBoatsSent = 0,
                History = new List<ContributionHistoryEntry>(),
                CreatedAtUtc = stamp,
                UpdatedAtUtc = stamp
            };
        }

        public WorldState Clone()
        {
            var copy = new WorldState
            {
                WorldId = WorldId ?? string.Empty,
                SchemaVersion = SchemaVersion,
                Revision = Revision,
                RouteStage = RouteStage,
                FirstFinder = FirstFinder != null && !FirstFinder.IsEmpty() ? FirstFinder.Clone() : null,
                VerifiedReturn = VerifiedReturn != null && !VerifiedReturn.IsEmpty() ? VerifiedReturn.Clone() : null,
                RopeInstalled = RopeInstalled != null && !RopeInstalled.IsEmpty() ? RopeInstalled.Clone() : null,
                PaperBoat = PaperBoat != null && !PaperBoat.IsEmpty() ? PaperBoat.Clone() : PaperBoatState.CreateNpcDefault(),
                TotalBoatsSent = TotalBoatsSent,
                History = new List<ContributionHistoryEntry>(History != null ? History.Count : 0),
                CreatedAtUtc = CreatedAtUtc ?? string.Empty,
                UpdatedAtUtc = UpdatedAtUtc ?? string.Empty
            };

            if (History != null)
            {
                for (int i = 0; i < History.Count; i++)
                {
                    if (History[i] != null)
                        copy.History.Add(History[i].Clone());
                }
            }

            return copy;
        }
    }
}
