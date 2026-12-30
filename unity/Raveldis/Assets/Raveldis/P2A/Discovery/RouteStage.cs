namespace Raveldis.P2A.Discovery
{
    /// <summary>
    /// Tahap publik monotonik rute penyeberangan Hulu Laren.
    /// Transisi sah: Unreported -> NorthReported -> TwoWayVerified -> RopeInstalled.
    /// </summary>
    public enum RouteStage
    {
        Unreported = 0,
        NorthReported = 1,
        TwoWayVerified = 2,
        RopeInstalled = 3
    }

    /// <summary>
    /// Identifier aksi dan peran stabil untuk kompatibilitas P2A.3, P2A.4, dan P2A.5.
    /// </summary>
    public static class DiscoveryActionIds
    {
        public const string ReportNorth = "report_north";
        public const string VerifySouth = "verify_south";
        public const string PickupRope = "pickup_rope";
        public const string InstallRope = "install_rope";
        public const string InspectBoats = "inspect_boats";
        public const string LaunchBoat = "launch_boat";
    }
}
