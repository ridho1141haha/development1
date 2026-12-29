using System;

namespace Raveldis.P2A.River
{
    /// <summary>
    /// Model pure C# deterministik untuk siklus sungai 12 detik Hulu Laren (G8):
    /// - Low:       [0.0, 6.0) detik (batu aman, buih tenang)
    /// - Telegraph: [6.0, 8.0) detik (batu masih aman, buih membesar hingga 1.42x & berdenyut cepat)
    /// - High:      [8.0, 12.0) detik (batu terendam & berbahaya)
    /// - Batu Utara bergeser +1.2 detik lebih awal dari Batu Selatan sesuai prototipe/laren/world.js
    ///   (di world.js Utara adalah z &lt; 0 sehingga (t + 1.2) % 12; di Unity GrayboxWorld Utara adalah z &gt; 0).
    /// Zero heap allocation pada Advance/SetTime/Evaluate.
    /// </summary>
    public sealed class RiverCycleModel
    {
        public const double CycleDurationSeconds = 12.0;
        public const double TelegraphStartSeconds = 6.0;
        public const double HighStartSeconds = 8.0;
        public const double NorthOffsetSeconds = 1.2;

        public const float BaselineWaterY = -0.18f;
        public const float TelegraphPeakWaterY = 0.02f;
        public const float HighWaterY = 0.115f;

        public const float LowFoamScale = 1.0f;
        public const float MaxFoamScale = 1.42f;
        public const float LowPulseSpeed = 2.2f;
        public const float TelegraphPulseSpeed = 6.5f;
        public const float HighPulseSpeed = 7.2f;

        private double worldTime;
        private RiverCycleSnapshot current;

        public double WorldTime => worldTime;
        public RiverCycleSnapshot Current => current;

        public RiverCycleModel(double initialTimeSeconds = 0.0)
        {
            SetTime(initialTimeSeconds);
        }

        /// <summary>
        /// Memajukan siklus dengan delta waktu (mengabaikan delta negatif, nol, atau non-finite).
        /// Tidak dipanggil ulang saat respawn; frame lambat mendarat tepat pada fase target.
        /// </summary>
        public RiverCycleSnapshot Advance(double deltaSeconds)
        {
            if (double.IsNaN(deltaSeconds) || double.IsInfinity(deltaSeconds) || deltaSeconds <= 0.0)
                return current;

            worldTime += deltaSeconds;
            current = Evaluate(worldTime);
            return current;
        }

        /// <summary>
        /// Menginjeksi waktu deterministik secara langsung (mendukung pengujian &amp; negatif modulo).
        /// </summary>
        public RiverCycleSnapshot SetTime(double absoluteTimeSeconds)
        {
            if (double.IsNaN(absoluteTimeSeconds) || double.IsInfinity(absoluteTimeSeconds))
                absoluteTimeSeconds = 0.0;

            worldTime = absoluteTimeSeconds;
            current = Evaluate(worldTime);
            return current;
        }

        /// <summary>
        /// Reset eksplisit hanya untuk restart scene/pengujian (jangan dipanggil saat respawn pemain).
        /// </summary>
        public RiverCycleSnapshot Reset(double startTimeSeconds = 0.0)
        {
            return SetTime(startTimeSeconds);
        }

        public static double NormalizeCycleTime(double timeSeconds)
        {
            if (double.IsNaN(timeSeconds) || double.IsInfinity(timeSeconds))
                return 0.0;

            double mod = timeSeconds % CycleDurationSeconds;
            if (mod < 0.0)
                mod += CycleDurationSeconds;
            if (mod >= CycleDurationSeconds)
                mod = 0.0;
            return mod;
        }

        public static RiverCycleSnapshot Evaluate(double worldTimeSeconds)
        {
            if (double.IsNaN(worldTimeSeconds) || double.IsInfinity(worldTimeSeconds))
                worldTimeSeconds = 0.0;

            long cycleIndex = (long)Math.Floor(worldTimeSeconds / CycleDurationSeconds);
            StoneCycleState south = EvaluateStone(NormalizeCycleTime(worldTimeSeconds));
            StoneCycleState north = EvaluateStone(NormalizeCycleTime(worldTimeSeconds + NorthOffsetSeconds));
            return new RiverCycleSnapshot(worldTimeSeconds, cycleIndex, south, north);
        }

        public static StoneCycleState EvaluateStone(double localTime)
        {
            double t = NormalizeCycleTime(localTime);

            if (t < TelegraphStartSeconds)
            {
                float progress = (float)(t / TelegraphStartSeconds);
                return new StoneCycleState(
                    (float)t,
                    RiverCyclePhase.Low,
                    progress,
                    0f,
                    0f,
                    BaselineWaterY,
                    LowFoamScale,
                    LowPulseSpeed);
            }

            if (t < HighStartSeconds)
            {
                double duration = HighStartSeconds - TelegraphStartSeconds;
                float progress = Clamp01((float)((t - TelegraphStartSeconds) / duration));
                float smooth = SmoothStep01(progress);
                float foamScale = Lerp(LowFoamScale, MaxFoamScale, smooth);
                float waterY = Lerp(BaselineWaterY, TelegraphPeakWaterY, smooth);
                float pulseSpeed = Lerp(LowPulseSpeed, TelegraphPulseSpeed, smooth);
                return new StoneCycleState(
                    (float)t,
                    RiverCyclePhase.Telegraph,
                    progress,
                    progress,
                    smooth * 0.55f,
                    waterY,
                    foamScale,
                    pulseSpeed);
            }

            {
                double duration = CycleDurationSeconds - HighStartSeconds;
                float progress = Clamp01((float)((t - HighStartSeconds) / duration));
                // Naik cepat di awal High agar batu langsung tertutup visual, lalu bertahan tinggi hingga menjelang surut
                float riseRamp = Clamp01(progress / 0.15f);
                float waterY = Lerp(TelegraphPeakWaterY, HighWaterY, SmoothStep01(riseRamp));
                float swell01 = Lerp(0.65f, 1.0f, SmoothStep01(riseRamp));
                return new StoneCycleState(
                    (float)t,
                    RiverCyclePhase.High,
                    progress,
                    1f,
                    swell01,
                    waterY,
                    MaxFoamScale,
                    HighPulseSpeed);
            }
        }

        private static float Clamp01(float v)
        {
            if (v < 0f) return 0f;
            if (v > 1f) return 1f;
            return v;
        }

        private static float SmoothStep01(float x)
        {
            float c = Clamp01(x);
            return c * c * (3f - 2f * c);
        }

        private static float Lerp(float a, float b, float t)
        {
            return a + (b - a) * Clamp01(t);
        }
    }
}
