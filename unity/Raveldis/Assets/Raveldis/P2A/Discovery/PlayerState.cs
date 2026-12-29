using System;
using System.Collections.Generic;

namespace Raveldis.P2A.Discovery
{
    /// <summary>
    /// Status bukti pribadi per pemain dan per world yang terpisah dari status papan publik.
    /// </summary>
    [Serializable]
    public sealed class PlayerState
    {
        public const int CurrentSchemaVersion = 1;
        public const string DefaultDisplayName = "Penjelajah";

        public string PlayerId = string.Empty;
        public string WorldId = string.Empty;
        public string DisplayName = DefaultDisplayName;
        public int SchemaVersion = CurrentSchemaVersion;
        public bool HasNorthProof;
        public bool HasSouthProof;
        public bool CarryingRope;
        public int LastSyncedWorldRevision;
        public List<string> SubmittedRoles = new List<string>();
        public string UpdatedAtUtc = string.Empty;

        public bool HasSubmittedRole(string roleId)
        {
            if (string.IsNullOrEmpty(roleId) || SubmittedRoles == null)
                return false;

            for (int i = 0; i < SubmittedRoles.Count; i++)
            {
                if (string.Equals(SubmittedRoles[i], roleId, StringComparison.Ordinal))
                    return true;
            }

            return false;
        }

        public static PlayerState CreateDefault(
            string worldId,
            string playerId,
            string displayName = DefaultDisplayName,
            string utcIsoTimestamp = null)
        {
            return new PlayerState
            {
                WorldId = worldId ?? string.Empty,
                PlayerId = playerId ?? string.Empty,
                DisplayName = string.IsNullOrWhiteSpace(displayName) ? DefaultDisplayName : displayName.Trim(),
                SchemaVersion = CurrentSchemaVersion,
                HasNorthProof = false,
                HasSouthProof = false,
                CarryingRope = false,
                LastSyncedWorldRevision = 0,
                SubmittedRoles = new List<string>(),
                UpdatedAtUtc = utcIsoTimestamp ?? string.Empty
            };
        }

        public PlayerState Clone()
        {
            return new PlayerState
            {
                PlayerId = PlayerId ?? string.Empty,
                WorldId = WorldId ?? string.Empty,
                DisplayName = DisplayName ?? DefaultDisplayName,
                SchemaVersion = SchemaVersion,
                HasNorthProof = HasNorthProof,
                HasSouthProof = HasSouthProof,
                CarryingRope = CarryingRope,
                LastSyncedWorldRevision = LastSyncedWorldRevision,
                SubmittedRoles = SubmittedRoles != null ? new List<string>(SubmittedRoles) : new List<string>(),
                UpdatedAtUtc = UpdatedAtUtc ?? string.Empty
            };
        }
    }
}
