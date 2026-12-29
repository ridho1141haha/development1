using System;
using System.Collections.Generic;
using UnityEngine;

namespace Raveldis.P2A.Discovery
{
    /// <summary>
    /// Penyimpanan state sesi in-memory untuk P2A.3.
    /// Bertahan melewati reload scene dalam sesi aplikasi yang sama, tidak menulis ke disk/PlayerPrefs,
    /// serta selalu melakukan deep-copy saat Load dan Save agar referensi eksternal tidak memutasi store.
    /// </summary>
    public sealed class InMemoryWorldSessionStore : IWorldStateStore
    {
        private readonly struct PlayerKey : IEquatable<PlayerKey>
        {
            public readonly string WorldId;
            public readonly string PlayerId;

            public PlayerKey(string worldId, string playerId)
            {
                WorldId = worldId;
                PlayerId = playerId;
            }

            public bool Equals(PlayerKey other)
            {
                return string.Equals(WorldId, other.WorldId, StringComparison.Ordinal)
                    && string.Equals(PlayerId, other.PlayerId, StringComparison.Ordinal);
            }

            public override bool Equals(object obj) => obj is PlayerKey other && Equals(other);

            public override int GetHashCode()
            {
                unchecked
                {
                    int h1 = WorldId != null ? StringComparer.Ordinal.GetHashCode(WorldId) : 0;
                    int h2 = PlayerId != null ? StringComparer.Ordinal.GetHashCode(PlayerId) : 0;
                    return (h1 * 397) ^ h2;
                }
            }
        }

        private static InMemoryWorldSessionStore shared = new InMemoryWorldSessionStore();

        /// <summary>
        /// Instance sesi bersama dalam satu proses aplikasi (bertahan saat scene reload).
        /// Di-reset otomatis pada SubsystemRegistration agar Domain Reload Off tidak membocorkan state.
        /// </summary>
        public static InMemoryWorldSessionStore Shared => shared;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnSubsystemRegistration()
        {
            shared = new InMemoryWorldSessionStore();
        }

        private readonly Dictionary<string, WorldState> worlds = new Dictionary<string, WorldState>(StringComparer.Ordinal);
        private readonly Dictionary<PlayerKey, PlayerState> players = new Dictionary<PlayerKey, PlayerState>();
        private readonly List<PlayerKey> removalBuffer = new List<PlayerKey>(16);

        public int StoredWorldCount => worlds.Count;
        public int StoredPlayerCount => players.Count;

        public WorldState LoadWorld(string worldId)
        {
            string key = NormalizeKey(worldId);
            if (string.IsNullOrEmpty(key))
                return WorldState.CreateDefault(string.Empty);

            if (worlds.TryGetValue(key, out WorldState existing) && existing != null)
                return existing.Clone();

            return WorldState.CreateDefault(key);
        }

        public bool TrySaveWorld(WorldState world, int expectedRevision, out WorldState latestSnapshot)
        {
            if (world == null)
            {
                latestSnapshot = WorldState.CreateDefault(string.Empty);
                return false;
            }

            string key = NormalizeKey(world.WorldId);
            if (string.IsNullOrEmpty(key))
            {
                latestSnapshot = WorldState.CreateDefault(string.Empty);
                return false;
            }

            WorldState stored = worlds.TryGetValue(key, out WorldState existing) && existing != null
                ? existing
                : null;
            int storedRevision = stored != null ? stored.Revision : 0;

            // Optimistic concurrency (CAS): expectedRevision harus cocok dengan storedRevision
            // dan revision baru wajib tepat storedRevision + 1.
            if (storedRevision != expectedRevision || world.Revision != storedRevision + 1)
            {
                latestSnapshot = stored != null ? stored.Clone() : WorldState.CreateDefault(key);
                return false;
            }

            WorldState snapshot = world.Clone();
            snapshot.WorldId = key;
            worlds[key] = snapshot;
            latestSnapshot = snapshot.Clone();
            return true;
        }

        public PlayerState LoadPlayer(string worldId, string playerId)
        {
            string wKey = NormalizeKey(worldId);
            string pKey = NormalizeKey(playerId);
            if (string.IsNullOrEmpty(wKey) || string.IsNullOrEmpty(pKey))
                return PlayerState.CreateDefault(wKey, pKey);

            var composite = new PlayerKey(wKey, pKey);
            if (players.TryGetValue(composite, out PlayerState existing) && existing != null)
                return existing.Clone();

            return PlayerState.CreateDefault(wKey, pKey);
        }

        public void SavePlayer(PlayerState player)
        {
            if (player == null)
                return;

            string wKey = NormalizeKey(player.WorldId);
            string pKey = NormalizeKey(player.PlayerId);
            if (string.IsNullOrEmpty(wKey) || string.IsNullOrEmpty(pKey))
                return;

            PlayerState snapshot = player.Clone();
            snapshot.WorldId = wKey;
            snapshot.PlayerId = pKey;
            players[new PlayerKey(wKey, pKey)] = snapshot;
        }

        public void ResetWorld(string worldId)
        {
            string key = NormalizeKey(worldId);
            if (string.IsNullOrEmpty(key))
                return;

            worlds.Remove(key);

            removalBuffer.Clear();
            foreach (var kv in players)
            {
                if (string.Equals(kv.Key.WorldId, key, StringComparison.Ordinal))
                    removalBuffer.Add(kv.Key);
            }

            for (int i = 0; i < removalBuffer.Count; i++)
                players.Remove(removalBuffer[i]);
            removalBuffer.Clear();
        }

        /// <summary>
        /// Khusus pengujian otomatis: membersihkan seluruh state pada instance ini.
        /// Jangan dipanggil pada alur gameplay normal.
        /// </summary>
        public void ClearAllForTest()
        {
            worlds.Clear();
            players.Clear();
            removalBuffer.Clear();
        }

        /// <summary>
        /// Khusus pengujian otomatis: membersihkan seluruh state pada Shared session store.
        /// Jangan dipanggil pada alur gameplay normal.
        /// </summary>
        public static void ResetAllForTest()
        {
            shared.ClearAllForTest();
        }

        private static string NormalizeKey(string raw)
        {
            return string.IsNullOrWhiteSpace(raw) ? string.Empty : raw.Trim();
        }
    }
}
