using System;
using UnityEngine;

namespace Raveldis.P1.Diagnostics
{
    public struct FrameTimeStats
    {
        public int SampleCount;
        public float AverageFps;
        public float AverageMs;
        public float MedianMs;
        public float P95Ms;
        public float P99Ms;
        public float WorstMs;
        public int Over33Ms;
        public int Over50Ms;
        public int Over100Ms;
    }

    /// <summary>
    /// Pengumpul waktu frame aktual dengan buffer praalokasi (zero GC per frame).
    /// Tidak pernah menggunakan Time.captureFramerate.
    /// </summary>
    public sealed class FrameTimeSampler
    {
        private readonly float[] samples;
        private readonly float[] sortBuffer;
        private int count;

        public int Count => count;
        public int Capacity => samples.Length;

        public FrameTimeSampler(int capacity = 120000)
        {
            int cap = Mathf.Max(256, capacity);
            samples = new float[cap];
            sortBuffer = new float[cap];
            count = 0;
        }

        public void Reset() => count = 0;

        public void Record(float deltaTimeSeconds)
        {
            if (count >= samples.Length) return;
            float ms = Mathf.Max(0.001f, deltaTimeSeconds * 1000f);
            samples[count++] = ms;
        }

        public float GetSampleMs(int index) => samples[index];

        public FrameTimeStats ComputeStats()
        {
            var stats = new FrameTimeStats { SampleCount = count };
            if (count == 0) return stats;

            double sum = 0.0;
            float worst = 0f;
            int o33 = 0, o50 = 0, o100 = 0;

            for (int i = 0; i < count; i++)
            {
                float ms = samples[i];
                sortBuffer[i] = ms;
                sum += ms;
                if (ms > worst) worst = ms;
                if (ms > 33.333f) o33++;
                if (ms > 50f) o50++;
                if (ms > 100f) o100++;
            }

            Array.Sort(sortBuffer, 0, count);

            float avgMs = (float)(sum / count);
            stats.AverageMs = avgMs;
            stats.AverageFps = avgMs > 0.0001f ? 1000f / avgMs : 0f;
            stats.MedianMs = PercentileSorted(0.50f);
            stats.P95Ms = PercentileSorted(0.95f);
            stats.P99Ms = PercentileSorted(0.99f);
            stats.WorstMs = worst;
            stats.Over33Ms = o33;
            stats.Over50Ms = o50;
            stats.Over100Ms = o100;
            return stats;
        }

        private float PercentileSorted(float p)
        {
            if (count == 0) return 0f;
            float idx = Mathf.Clamp01(p) * (count - 1);
            int lo = Mathf.FloorToInt(idx);
            int hi = Mathf.Min(count - 1, lo + 1);
            float frac = idx - lo;
            return Mathf.Lerp(sortBuffer[lo], sortBuffer[hi], frac);
        }
    }
}
