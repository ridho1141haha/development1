using System;
using System.Collections.Generic;
using UnityEngine;

namespace Raveldis.P2A.Discovery
{
    public enum SchemaValidationStatus
    {
        Valid = 0,
        MalformedJson = 1,
        InvalidSchema = 2,
        FutureSchema = 3,
        IoError = 4
    }

    public readonly struct DeserializationResult<T>
    {
        public readonly SchemaValidationStatus Status;
        public readonly T Value;
        public readonly int DetectedSchemaVersion;
        public readonly string Error;

        public DeserializationResult(
            SchemaValidationStatus status,
            T value,
            int detectedSchemaVersion,
            string error = null)
        {
            Status = status;
            Value = value;
            DetectedSchemaVersion = detectedSchemaVersion;
            Error = error ?? string.Empty;
        }
    }

    /// <summary>
    /// Serializer JSON deterministik + validator skema &amp; normalisasi nullable contribution
    /// yang kompatibel dengan Unity JsonUtility (Unity 6000.0 / .NET Standard 2.1).
    /// </summary>
    public static class WorldStateJsonSerializer
    {
        [Serializable]
        private sealed class WorldStateEnvelope
        {
            public string WorldId = string.Empty;
            public int SchemaVersion = -1;
            public int Revision = -1;
            public int RouteStage = -1;
            public ContributionCredit FirstFinder;
            public ContributionCredit VerifiedReturn;
            public ContributionCredit RopeInstalled;
            public PaperBoatState PaperBoat;
            public int TotalBoatsSent = 0;
            public List<ContributionHistoryEntry> History = new List<ContributionHistoryEntry>();
            public string CreatedAtUtc = string.Empty;
            public string UpdatedAtUtc = string.Empty;
        }

        [Serializable]
        private sealed class PlayerStateEnvelope
        {
            public string PlayerId = string.Empty;
            public string WorldId = string.Empty;
            public string DisplayName = string.Empty;
            public int SchemaVersion = -1;
            public bool HasNorthProof;
            public bool HasSouthProof;
            public bool CarryingRope;
            public bool HasSentBoat;
            public string SentBoatSeal = string.Empty;
            public bool InspectedBoats;
            public int LastSyncedWorldRevision = 0;
            public List<string> SubmittedRoles = new List<string>();
            public string UpdatedAtUtc = string.Empty;
        }

        public static string SerializeWorld(WorldState world)
        {
            if (world == null)
                throw new ArgumentNullException(nameof(world));

            WorldState normalized = world.Clone();
            normalized.NormalizeNullableContributions();

            var env = new WorldStateEnvelope
            {
                WorldId = normalized.WorldId ?? string.Empty,
                SchemaVersion = normalized.SchemaVersion,
                Revision = normalized.Revision,
                RouteStage = (int)normalized.RouteStage,
                FirstFinder = normalized.FirstFinder,
                VerifiedReturn = normalized.VerifiedReturn,
                RopeInstalled = normalized.RopeInstalled,
                PaperBoat = normalized.PaperBoat ?? PaperBoatState.CreateNpcDefault(),
                TotalBoatsSent = normalized.TotalBoatsSent,
                History = normalized.History ?? new List<ContributionHistoryEntry>(),
                CreatedAtUtc = normalized.CreatedAtUtc ?? string.Empty,
                UpdatedAtUtc = normalized.UpdatedAtUtc ?? string.Empty
            };

            return JsonUtility.ToJson(env, true);
        }

        public static string SerializePlayer(PlayerState player)
        {
            if (player == null)
                throw new ArgumentNullException(nameof(player));

            PlayerState normalized = player.Clone();
            normalized.NormalizePaperBoatFields();
            var env = new PlayerStateEnvelope
            {
                PlayerId = normalized.PlayerId ?? string.Empty,
                WorldId = normalized.WorldId ?? string.Empty,
                DisplayName = string.IsNullOrWhiteSpace(normalized.DisplayName)
                    ? PlayerState.DefaultDisplayName
                    : normalized.DisplayName.Trim(),
                SchemaVersion = normalized.SchemaVersion,
                HasNorthProof = normalized.HasNorthProof,
                HasSouthProof = normalized.HasSouthProof,
                CarryingRope = normalized.CarryingRope,
                HasSentBoat = normalized.HasSentBoat,
                SentBoatSeal = normalized.SentBoatSeal ?? string.Empty,
                InspectedBoats = normalized.InspectedBoats,
                LastSyncedWorldRevision = normalized.LastSyncedWorldRevision < 0 ? 0 : normalized.LastSyncedWorldRevision,
                SubmittedRoles = normalized.SubmittedRoles ?? new List<string>(),
                UpdatedAtUtc = normalized.UpdatedAtUtc ?? string.Empty
            };

            return JsonUtility.ToJson(env, true);
        }

        public static DeserializationResult<WorldState> DeserializeAndValidateWorld(string json, string expectedWorldId)
        {
            if (string.IsNullOrWhiteSpace(json))
                return new DeserializationResult<WorldState>(SchemaValidationStatus.MalformedJson, null, -1, "Empty JSON payload.");

            string trimmed = json.Trim();
            if (trimmed.Length < 2 || trimmed[0] != '{' || trimmed[trimmed.Length - 1] != '}')
                return new DeserializationResult<WorldState>(SchemaValidationStatus.MalformedJson, null, -1, "JSON payload is truncated or not an object.");

            WorldStateEnvelope env;
            try
            {
                env = JsonUtility.FromJson<WorldStateEnvelope>(trimmed);
            }
            catch (Exception ex)
            {
                return new DeserializationResult<WorldState>(SchemaValidationStatus.MalformedJson, null, -1, ex.Message);
            }

            if (env == null)
                return new DeserializationResult<WorldState>(SchemaValidationStatus.MalformedJson, null, -1, "Deserialized world envelope is null.");

            if (env.SchemaVersion > WorldState.CurrentSchemaVersion)
            {
                return new DeserializationResult<WorldState>(
                    SchemaValidationStatus.FutureSchema,
                    null,
                    env.SchemaVersion,
                    $"Unsupported future world schemaVersion {env.SchemaVersion} (supported <= {WorldState.CurrentSchemaVersion}).");
            }

            if (env.SchemaVersion < 1)
                return new DeserializationResult<WorldState>(SchemaValidationStatus.InvalidSchema, null, env.SchemaVersion, "Missing or invalid world schemaVersion.");

            if (env.Revision < 0)
                return new DeserializationResult<WorldState>(SchemaValidationStatus.InvalidSchema, null, env.SchemaVersion, "Missing or negative world revision.");

            if (env.RouteStage < (int)RouteStage.Unreported || env.RouteStage > (int)RouteStage.RopeInstalled)
                return new DeserializationResult<WorldState>(SchemaValidationStatus.InvalidSchema, null, env.SchemaVersion, "Invalid RouteStage value.");

            var world = new WorldState
            {
                WorldId = env.WorldId ?? string.Empty,
                SchemaVersion = env.SchemaVersion,
                Revision = env.Revision,
                RouteStage = (RouteStage)env.RouteStage,
                FirstFinder = env.FirstFinder,
                VerifiedReturn = env.VerifiedReturn,
                RopeInstalled = env.RopeInstalled,
                PaperBoat = env.PaperBoat,
                TotalBoatsSent = env.TotalBoatsSent,
                History = env.History ?? new List<ContributionHistoryEntry>(),
                CreatedAtUtc = env.CreatedAtUtc ?? string.Empty,
                UpdatedAtUtc = env.UpdatedAtUtc ?? string.Empty
            };

            // Unity JsonUtility menginstansiasi objek kosong untuk field [Serializable] yang null di JSON.
            // Normalisasikan kembali ke null sebelum validasi struktural.
            world.NormalizeNullableContributions();

            SchemaValidationStatus validStatus = ValidateWorldState(world, expectedWorldId, out string validationError);
            if (validStatus != SchemaValidationStatus.Valid)
                return new DeserializationResult<WorldState>(validStatus, null, world.SchemaVersion, validationError);

            return new DeserializationResult<WorldState>(SchemaValidationStatus.Valid, world, world.SchemaVersion);
        }

        public static DeserializationResult<PlayerState> DeserializeAndValidatePlayer(string json, string expectedWorldId, string expectedPlayerId)
        {
            if (string.IsNullOrWhiteSpace(json))
                return new DeserializationResult<PlayerState>(SchemaValidationStatus.MalformedJson, null, -1, "Empty JSON payload.");

            string trimmed = json.Trim();
            if (trimmed.Length < 2 || trimmed[0] != '{' || trimmed[trimmed.Length - 1] != '}')
                return new DeserializationResult<PlayerState>(SchemaValidationStatus.MalformedJson, null, -1, "JSON payload is truncated or not an object.");

            PlayerStateEnvelope env;
            try
            {
                env = JsonUtility.FromJson<PlayerStateEnvelope>(trimmed);
            }
            catch (Exception ex)
            {
                return new DeserializationResult<PlayerState>(SchemaValidationStatus.MalformedJson, null, -1, ex.Message);
            }

            if (env == null)
                return new DeserializationResult<PlayerState>(SchemaValidationStatus.MalformedJson, null, -1, "Deserialized player envelope is null.");

            if (env.SchemaVersion > PlayerState.CurrentSchemaVersion)
            {
                return new DeserializationResult<PlayerState>(
                    SchemaValidationStatus.FutureSchema,
                    null,
                    env.SchemaVersion,
                    $"Unsupported future player schemaVersion {env.SchemaVersion} (supported <= {PlayerState.CurrentSchemaVersion}).");
            }

            if (env.SchemaVersion < 1)
                return new DeserializationResult<PlayerState>(SchemaValidationStatus.InvalidSchema, null, env.SchemaVersion, "Missing or invalid player schemaVersion.");

            var player = new PlayerState
            {
                WorldId = env.WorldId ?? string.Empty,
                PlayerId = env.PlayerId ?? string.Empty,
                DisplayName = string.IsNullOrWhiteSpace(env.DisplayName)
                    ? PlayerState.DefaultDisplayName
                    : env.DisplayName.Trim(),
                SchemaVersion = env.SchemaVersion,
                HasNorthProof = env.HasNorthProof,
                HasSouthProof = env.HasSouthProof,
                CarryingRope = env.CarryingRope,
                HasSentBoat = env.HasSentBoat,
                SentBoatSeal = env.SentBoatSeal ?? string.Empty,
                InspectedBoats = env.InspectedBoats,
                LastSyncedWorldRevision = env.LastSyncedWorldRevision,
                SubmittedRoles = NormalizeSubmittedRoles(env.SubmittedRoles),
                UpdatedAtUtc = env.UpdatedAtUtc ?? string.Empty
            };
            player.NormalizePaperBoatFields();

            SchemaValidationStatus validStatus = ValidatePlayerState(player, expectedWorldId, expectedPlayerId, out string validationError);
            if (validStatus != SchemaValidationStatus.Valid)
                return new DeserializationResult<PlayerState>(validStatus, null, player.SchemaVersion, validationError);

            return new DeserializationResult<PlayerState>(SchemaValidationStatus.Valid, player, player.SchemaVersion);
        }

        public static SchemaValidationStatus ValidateWorldState(WorldState world, string expectedWorldId, out string error)
        {
            error = string.Empty;
            if (world == null)
            {
                error = "WorldState is null.";
                return SchemaValidationStatus.InvalidSchema;
            }

            if (world.SchemaVersion > WorldState.CurrentSchemaVersion)
            {
                error = $"Unsupported future world schemaVersion {world.SchemaVersion}.";
                return SchemaValidationStatus.FutureSchema;
            }

            if (world.SchemaVersion < 1)
            {
                error = "Invalid world schemaVersion.";
                return SchemaValidationStatus.InvalidSchema;
            }

            if (string.IsNullOrEmpty(world.WorldId) || (!string.IsNullOrEmpty(expectedWorldId) && !string.Equals(world.WorldId, expectedWorldId, StringComparison.Ordinal)))
            {
                error = $"WorldId mismatch (expected '{expectedWorldId}', got '{world.WorldId}').";
                return SchemaValidationStatus.InvalidSchema;
            }

            if (world.Revision < 0)
            {
                error = "World Revision cannot be negative.";
                return SchemaValidationStatus.InvalidSchema;
            }

            world.NormalizeNullableContributions();

            // Validasi konsistensi RouteStage vs ContributionCredit
            switch (world.RouteStage)
            {
                case RouteStage.Unreported:
                    if (world.FirstFinder != null || world.VerifiedReturn != null || world.RopeInstalled != null)
                    {
                        error = "Unreported world cannot contain contribution credits.";
                        return SchemaValidationStatus.InvalidSchema;
                    }
                    break;

                case RouteStage.NorthReported:
                    if (world.FirstFinder == null || world.VerifiedReturn != null || world.RopeInstalled != null)
                    {
                        error = "NorthReported world must have FirstFinder only.";
                        return SchemaValidationStatus.InvalidSchema;
                    }
                    break;

                case RouteStage.TwoWayVerified:
                    if (world.FirstFinder == null || world.VerifiedReturn == null || world.RopeInstalled != null)
                    {
                        error = "TwoWayVerified world must have FirstFinder and VerifiedReturn only.";
                        return SchemaValidationStatus.InvalidSchema;
                    }
                    break;

                case RouteStage.RopeInstalled:
                    if (world.FirstFinder == null || world.VerifiedReturn == null || world.RopeInstalled == null)
                    {
                        error = "RopeInstalled world must have FirstFinder, VerifiedReturn, and RopeInstalled.";
                        return SchemaValidationStatus.InvalidSchema;
                    }
                    break;

                default:
                    error = $"Unknown RouteStage value {(int)world.RouteStage}.";
                    return SchemaValidationStatus.InvalidSchema;
            }

            var seenKeys = new HashSet<string>(StringComparer.Ordinal);
            if (!ValidateCredit(world.FirstFinder, DiscoveryActionIds.ReportNorth, seenKeys, out error))
                return SchemaValidationStatus.InvalidSchema;
            if (!ValidateCredit(world.VerifiedReturn, DiscoveryActionIds.VerifySouth, seenKeys, out error))
                return SchemaValidationStatus.InvalidSchema;
            if (!ValidateCredit(world.RopeInstalled, DiscoveryActionIds.InstallRope, seenKeys, out error))
                return SchemaValidationStatus.InvalidSchema;

            // Validasi PaperBoat & TotalBoatsSent (additive schema v1; kompatibel save lama P2A.4)
            if (world.TotalBoatsSent < 0)
            {
                error = "World TotalBoatsSent cannot be negative.";
                return SchemaValidationStatus.InvalidSchema;
            }

            if (world.PaperBoat == null || !PaperBoatSeals.IsValid(world.PaperBoat.Seal))
            {
                error = "World PaperBoat seal is invalid.";
                return SchemaValidationStatus.InvalidSchema;
            }

            if (world.PaperBoat.IsNpcDefault)
            {
                if (world.TotalBoatsSent > 0)
                {
                    error = "World PaperBoat cannot remain NPC default when TotalBoatsSent > 0.";
                    return SchemaValidationStatus.InvalidSchema;
                }
            }
            else
            {
                if (string.IsNullOrWhiteSpace(world.PaperBoat.SenderPlayerId) ||
                    string.IsNullOrWhiteSpace(world.PaperBoat.SenderDisplayName))
                {
                    error = "Player-launched PaperBoat must have SenderPlayerId and SenderDisplayName.";
                    return SchemaValidationStatus.InvalidSchema;
                }

                if (world.TotalBoatsSent < 1)
                {
                    error = "Player-launched PaperBoat requires TotalBoatsSent >= 1.";
                    return SchemaValidationStatus.InvalidSchema;
                }
            }

            // Validasi riwayat kontribusi: tidak ada duplikat milestone singleton, batas 16 launch_boat, & Seq monotonik
            if (world.History != null)
            {
                var seenSingletonEvents = new HashSet<string>(StringComparer.Ordinal);
                int prevSeq = 0;
                int launchBoatCount = 0;
                for (int i = 0; i < world.History.Count; i++)
                {
                    ContributionHistoryEntry entry = world.History[i];
                    if (entry == null)
                    {
                        error = "History contains null entry.";
                        return SchemaValidationStatus.InvalidSchema;
                    }

                    if (entry.Seq <= prevSeq)
                    {
                        error = "History Seq must be strictly increasing and >= 1.";
                        return SchemaValidationStatus.InvalidSchema;
                    }
                    prevSeq = entry.Seq;

                    if (string.IsNullOrWhiteSpace(entry.EventType))
                    {
                        error = "History EventType cannot be empty.";
                        return SchemaValidationStatus.InvalidSchema;
                    }

                    bool isSingleton = string.Equals(entry.EventType, DiscoveryActionIds.ReportNorth, StringComparison.Ordinal)
                        || string.Equals(entry.EventType, DiscoveryActionIds.VerifySouth, StringComparison.Ordinal)
                        || string.Equals(entry.EventType, DiscoveryActionIds.InstallRope, StringComparison.Ordinal);

                    if (isSingleton && !seenSingletonEvents.Add(entry.EventType))
                    {
                        error = $"Duplicate singleton milestone '{entry.EventType}' in world history.";
                        return SchemaValidationStatus.InvalidSchema;
                    }

                    if (string.Equals(entry.EventType, DiscoveryActionIds.LaunchBoat, StringComparison.Ordinal))
                    {
                        launchBoatCount++;
                        if (launchBoatCount > WorldState.MaxLaunchBoatHistoryEntries)
                        {
                            error = $"World history exceeds maximum {WorldState.MaxLaunchBoatHistoryEntries} launch_boat entries.";
                            return SchemaValidationStatus.InvalidSchema;
                        }

                        if (entry.ActorIds == null || entry.ActorIds.Count == 0 || string.IsNullOrWhiteSpace(entry.ActorIds[0]))
                        {
                            error = "launch_boat history entry must have a valid ActorId.";
                            return SchemaValidationStatus.InvalidSchema;
                        }

                        if (!string.IsNullOrWhiteSpace(entry.Detail) && !PaperBoatSeals.IsValid(entry.Detail))
                        {
                            error = $"launch_boat history entry has invalid seal '{entry.Detail}'.";
                            return SchemaValidationStatus.InvalidSchema;
                        }
                    }
                }

                if (launchBoatCount > world.TotalBoatsSent)
                {
                    error = "launch_boat history count cannot exceed TotalBoatsSent.";
                    return SchemaValidationStatus.InvalidSchema;
                }
            }

            return SchemaValidationStatus.Valid;
        }

        public static SchemaValidationStatus ValidatePlayerState(PlayerState player, string expectedWorldId, string expectedPlayerId, out string error)
        {
            error = string.Empty;
            if (player == null)
            {
                error = "PlayerState is null.";
                return SchemaValidationStatus.InvalidSchema;
            }

            if (player.SchemaVersion > PlayerState.CurrentSchemaVersion)
            {
                error = $"Unsupported future player schemaVersion {player.SchemaVersion}.";
                return SchemaValidationStatus.FutureSchema;
            }

            if (player.SchemaVersion < 1)
            {
                error = "Invalid player schemaVersion.";
                return SchemaValidationStatus.InvalidSchema;
            }

            if (string.IsNullOrEmpty(player.WorldId) || (!string.IsNullOrEmpty(expectedWorldId) && !string.Equals(player.WorldId, expectedWorldId, StringComparison.Ordinal)))
            {
                error = $"Player WorldId mismatch (expected '{expectedWorldId}', got '{player.WorldId}').";
                return SchemaValidationStatus.InvalidSchema;
            }

            if (string.IsNullOrEmpty(player.PlayerId) || (!string.IsNullOrEmpty(expectedPlayerId) && !string.Equals(player.PlayerId, expectedPlayerId, StringComparison.Ordinal)))
            {
                error = $"PlayerId mismatch (expected '{expectedPlayerId}', got '{player.PlayerId}').";
                return SchemaValidationStatus.InvalidSchema;
            }

            if (player.LastSyncedWorldRevision < 0)
            {
                error = "LastSyncedWorldRevision cannot be negative.";
                return SchemaValidationStatus.InvalidSchema;
            }

            player.NormalizePaperBoatFields();
            if (player.HasSentBoat)
            {
                if (!string.IsNullOrWhiteSpace(player.SentBoatSeal) && !PaperBoatSeals.IsValid(player.SentBoatSeal))
                {
                    error = $"Invalid SentBoatSeal '{player.SentBoatSeal}'.";
                    return SchemaValidationStatus.InvalidSchema;
                }
            }
            else if (!string.IsNullOrWhiteSpace(player.SentBoatSeal))
            {
                error = "Player cannot have SentBoatSeal when HasSentBoat is false.";
                return SchemaValidationStatus.InvalidSchema;
            }

            return SchemaValidationStatus.Valid;
        }

        private static bool ValidateCredit(ContributionCredit credit, string expectedRole, HashSet<string> seenSubmissionKeys, out string error)
        {
            error = string.Empty;
            if (credit == null)
                return true;

            if (!string.Equals(credit.Role, expectedRole, StringComparison.Ordinal))
            {
                error = $"ContributionCredit role mismatch (expected '{expectedRole}', got '{credit.Role}').";
                return false;
            }

            if (credit.Members == null || credit.Members.Count == 0)
            {
                error = $"ContributionCredit '{expectedRole}' has no members.";
                return false;
            }

            for (int i = 0; i < credit.Members.Count; i++)
            {
                if (credit.Members[i] == null || string.IsNullOrWhiteSpace(credit.Members[i].PlayerId))
                {
                    error = $"ContributionCredit '{expectedRole}' has invalid member.";
                    return false;
                }
            }

            if (!string.IsNullOrWhiteSpace(credit.SubmissionKey) && !seenSubmissionKeys.Add(credit.SubmissionKey))
            {
                error = $"Duplicate ContributionCredit SubmissionKey '{credit.SubmissionKey}'.";
                return false;
            }

            return true;
        }

        private static List<string> NormalizeSubmittedRoles(List<string> raw)
        {
            var result = new List<string>(raw != null ? raw.Count : 0);
            if (raw == null)
                return result;

            for (int i = 0; i < raw.Count; i++)
            {
                string role = raw[i];
                if (string.IsNullOrWhiteSpace(role))
                    continue;

                bool exists = false;
                for (int j = 0; j < result.Count; j++)
                {
                    if (string.Equals(result[j], role, StringComparison.Ordinal))
                    {
                        exists = true;
                        break;
                    }
                }

                if (!exists)
                    result.Add(role);
            }

            return result;
        }
    }
}
