using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace Raveldis.P1.Diagnostics
{
    /// <summary>
    /// Menulis laporan CSV mentah, ringkasan P50/P95/P99, dan memory checkpoints SETELAH sesi selesai.
    /// Tidak ada I/O sinkron di tengah loop frame.
    /// </summary>
    public static class PerformanceReportWriter
    {
        public static void WriteAll(
            string reportDir,
            string runTag,
            BenchmarkScenarioType scenario,
            QualityPresetType preset,
            int capFps,
            string presetDesc,
            FrameTimeSampler sampler,
            MemorySampler memory,
            int focusLostCount)
        {
            Directory.CreateDirectory(reportDir);
            var stats = sampler.ComputeStats();

            // 1. Raw frame time CSV
            string rawPath = Path.Combine(reportDir, $"{runTag}-frames.csv");
            var rawLines = new List<string>(sampler.Count + 1) { "frame_index,frame_ms" };
            for (int i = 0; i < sampler.Count; i++)
                rawLines.Add(string.Format(CultureInfo.InvariantCulture, "{0},{1:F3}", i, sampler.GetSampleMs(i)));
            File.WriteAllLines(rawPath, rawLines);

            // 2. Summary CSV (append-safe header)
            string sumPath = Path.Combine(reportDir, "summary.csv");
            bool writeHeader = !File.Exists(sumPath);
            using (var sw = new StreamWriter(sumPath, append: true))
            {
                if (writeHeader)
                {
                    sw.WriteLine("run_tag,scenario_id,scenario,preset,resolution,cap_fps,vsync,samples,avg_fps,avg_ms,p50_ms,p95_ms,p99_ms,worst_ms,over_33ms,over_50ms,over_100ms,focus_lost,gpu_api,preset_desc");
                }
                sw.WriteLine(string.Format(CultureInfo.InvariantCulture,
                    "{0},{1},{2},{3},{4}x{5},{6},{7},{8},{9:F2},{10:F3},{11:F3},{12:F3},{13:F3},{14:F3},{15},{16},{17},{18},{19},\"{20}\"",
                    runTag,
                    BenchmarkScenario.GetId(scenario),
                    scenario,
                    preset,
                    Screen.width,
                    Screen.height,
                    capFps,
                    QualitySettings.vSyncCount,
                    stats.SampleCount,
                    stats.AverageFps,
                    stats.AverageMs,
                    stats.MedianMs,
                    stats.P95Ms,
                    stats.P99Ms,
                    stats.WorstMs,
                    stats.Over33Ms,
                    stats.Over50Ms,
                    stats.Over100Ms,
                    focusLostCount,
                    SystemInfo.graphicsDeviceType,
                    presetDesc));
            }

            // 3. Memory checkpoints CSV
            string memPath = Path.Combine(reportDir, $"{runTag}-memory.csv");
            var memLines = new List<string>(memory.Checkpoints.Count + 1)
            {
                "label,elapsed_s,total_alloc_mb,total_reserved_mb,mono_used_mb,gc_alloc_frame_b,gc0,gc1,gc2,go_count,main_ms,render_ms,gpu_ms,draw_calls,batches,setpass,triangles,vertices"
            };
            foreach (var cp in memory.Checkpoints)
            {
                memLines.Add(string.Format(CultureInfo.InvariantCulture,
                    "{0},{1:F1},{2:F2},{3:F2},{4:F2},{5},{6},{7},{8},{9},{10},{11},{12},{13},{14},{15},{16},{17}",
                    cp.Label,
                    cp.ElapsedSeconds,
                    cp.TotalAllocatedBytes / (1024f * 1024f),
                    cp.TotalReservedBytes / (1024f * 1024f),
                    cp.MonoUsedBytes / (1024f * 1024f),
                    cp.GcAllocValid ? cp.GcAllocPerFrameBytes.ToString(CultureInfo.InvariantCulture) : "UNAVAILABLE",
                    cp.GcGen0,
                    cp.GcGen1,
                    cp.GcGen2,
                    cp.GameObjectCount,
                    cp.MainValid ? (cp.MainThreadNs / 1e6f).ToString("F3", CultureInfo.InvariantCulture) : "UNAVAILABLE",
                    cp.RenderValid ? (cp.RenderThreadNs / 1e6f).ToString("F3", CultureInfo.InvariantCulture) : "UNAVAILABLE",
                    cp.GpuValid ? (cp.GpuFrameNs / 1e6f).ToString("F3", CultureInfo.InvariantCulture) : "UNAVAILABLE",
                    cp.DrawValid ? cp.DrawCalls.ToString(CultureInfo.InvariantCulture) : "UNAVAILABLE",
                    cp.BatchValid ? cp.Batches.ToString(CultureInfo.InvariantCulture) : "UNAVAILABLE",
                    cp.SetPassValid ? cp.SetPassCalls.ToString(CultureInfo.InvariantCulture) : "UNAVAILABLE",
                    cp.TriValid ? cp.Triangles.ToString(CultureInfo.InvariantCulture) : "UNAVAILABLE",
                    cp.VertValid ? cp.Vertices.ToString(CultureInfo.InvariantCulture) : "UNAVAILABLE"));
            }
            File.WriteAllLines(memPath, memLines);
        }
    }
}
