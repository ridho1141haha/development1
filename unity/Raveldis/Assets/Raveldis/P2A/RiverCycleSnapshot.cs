namespace Raveldis.P2A.River
{
    /// <summary>
    /// Fase deterministik siklus sungai 12 detik (selaras G8):
    /// Low [0, 6) = aman, Telegraph [6, 8) = aman dengan buih meningkat, High [8, 12) = terendam/berbahaya.
    /// </summary>
    public enum RiverCyclePhase : byte
    {
        Low = 0,
        Telegraph = 1,
        High = 2
    }

    /// <summary>
    /// Value-type snapshot per batu (zero heap allocation per frame) untuk konsistensi penuh hazard & visual.
    /// </summary>
    public readonly struct StoneCycleState
    {
        public readonly float LocalTime;
        public readonly RiverCyclePhase Phase;
        public readonly float PhaseProgress01;
        public readonly float Telegraph01;
        public readonly float Swell01;
        public readonly float WaterSurfaceY;
        public readonly float FoamScaleMultiplier;
        public readonly float FoamPulseSpeed;

        public bool IsHazardous => Phase == RiverCyclePhase.High;
        public bool IsTelegraphing => Phase == RiverCyclePhase.Telegraph;

        public StoneCycleState(
            float localTime,
            RiverCyclePhase phase,
            float phaseProgress01,
            float telegraph01,
            float swell01,
            float waterSurfaceY,
            float foamScaleMultiplier,
            float foamPulseSpeed)
        {
            LocalTime = localTime;
            Phase = phase;
            PhaseProgress01 = phaseProgress01;
            Telegraph01 = telegraph01;
            Swell01 = swell01;
            WaterSurfaceY = waterSurfaceY;
            FoamScaleMultiplier = foamScaleMultiplier;
            FoamPulseSpeed = foamPulseSpeed;
        }
    }

    /// <summary>
    /// Snapshot bersama satu frame untuk seluruh sistem visual dan hazard sungai Hulu Laren.
    /// </summary>
    public readonly struct RiverCycleSnapshot
    {
        public readonly double WorldTime;
        public readonly long CycleIndex;
        public readonly StoneCycleState South;
        public readonly StoneCycleState North;

        public RiverCycleSnapshot(double worldTime, long cycleIndex, StoneCycleState south, StoneCycleState north)
        {
            WorldTime = worldTime;
            CycleIndex = cycleIndex;
            South = south;
            North = north;
        }

        /// <summary>
        /// Memetakan koordinat Z Unity GrayboxWorld (Selatan Z &lt; 0, Utara Z &gt;= 0) ke status batu terkait.
        /// </summary>
        public StoneCycleState GetStoneStateForZ(float worldZ)
        {
            return worldZ >= 0f ? North : South;
        }
    }
}
