namespace Raveldis.P2A.Discovery
{
    /// <summary>
    /// Kontrak penyimpanan state dunia dan pemain.
    /// Pada P2A.3 diimplementasikan oleh penyimpanan in-memory per sesi aplikasi.
    /// </summary>
    public interface IWorldStateStore
    {
        WorldState LoadWorld(string worldId);
        bool TrySaveWorld(WorldState world, int expectedRevision, out WorldState latestSnapshot);
        PlayerState LoadPlayer(string worldId, string playerId);
        void SavePlayer(PlayerState player);
        void ResetWorld(string worldId);
    }
}
