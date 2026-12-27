using System;
using System.IO;
using Raveldis.P1.Core;
using Raveldis.P1.UI;
using UnityEngine;

namespace Raveldis.P1.Diagnostics
{
    /// <summary>
    /// Pengendali benchmark & capture screenshot runtime (hanya aktif jika dipanggil via flag CLI).
    /// Nol beban pada gameplay normal.
    /// </summary>
    public sealed class PerformanceRecorder : IDisposable
    {
        private readonly HuluLarenP1 p1;
        private readonly FrameTimeSampler sampler;
        private readonly MemorySampler memory = new MemorySampler();

        private bool benchmarkActive;
        private bool screenshotActive;
        private bool quitOnDone;
        private bool finished;
        private bool warmupDone;

        private BenchmarkScenarioType scenario;
        private QualityPresetType preset;
        private string presetDesc = "Original";
        private string reportDir = string.Empty;
        private string runTag = "run";
        private float warmupSeconds = 5f;
        private float durationSeconds = 60f;
        private int capFps;
        private float elapsed;
        private int focusLostCount;
        private int nextCheckpointIdx;

        private static readonly float[] CheckpointMinutes = { 60f, 180f, 300f, 420f, 600f };
        private int ssFrame;

        public bool IsBenchmarkActive => benchmarkActive && !finished;
        public bool IsScreenshotActive => screenshotActive && !finished;

        public PerformanceRecorder(HuluLarenP1 p1)
        {
            this.p1 = p1;
            sampler = new FrameTimeSampler(180000);
            ParseCommandLine();
        }

        private void ParseCommandLine()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (string.Equals(a, "-raveldisBenchmark", StringComparison.OrdinalIgnoreCase))
                    benchmarkActive = true;
                else if (string.Equals(a, "-raveldisCaptureScreenshots", StringComparison.OrdinalIgnoreCase))
                    screenshotActive = true;
                else if (string.Equals(a, "-raveldisQuitOnDone", StringComparison.OrdinalIgnoreCase))
                    quitOnDone = true;
                else if (string.Equals(a, "-raveldisScenario", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                    scenario = BenchmarkScenario.Parse(args[++i]);
                else if (string.Equals(a, "-raveldisPreset", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                    preset = QualityPresetExperiment.Parse(args[++i]);
                else if (string.Equals(a, "-raveldisReportDir", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                    reportDir = args[++i];
                else if (string.Equals(a, "-raveldisRunTag", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                    runTag = args[++i];
                else if (string.Equals(a, "-raveldisDuration", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length && float.TryParse(args[++i], out float d))
                    durationSeconds = Mathf.Max(5f, d);
                else if (string.Equals(a, "-raveldisWarmup", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length && float.TryParse(args[++i], out float w))
                    warmupSeconds = Mathf.Max(1f, w);
                else if (string.Equals(a, "-raveldisCapFps", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length && int.TryParse(args[++i], out int c))
                    capFps = Mathf.Max(0, c);
            }

            if (string.IsNullOrWhiteSpace(reportDir))
                reportDir = Path.Combine(Application.persistentDataPath, "RaveldisPerf");

            if (benchmarkActive)
            {
                // Pastikan waktu frame aktual: matikan Time.captureFramerate
                Time.captureFramerate = 0;
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = capFps > 0 ? capFps : -1;
                Application.runInBackground = true;
                presetDesc = QualityPresetExperiment.ApplyRuntimeOverride(preset);
                memory.Start();
                Debug.Log($"[RAVELDIS_PERF] Started {runTag} | {BenchmarkScenario.GetId(scenario)} ({scenario}) | {Screen.width}x{Screen.height} | capFps={capFps} | preset={presetDesc} | warmup={warmupSeconds}s | duration={durationSeconds}s");
            }
            else if (screenshotActive)
            {
                Directory.CreateDirectory(reportDir);
                Application.runInBackground = true;
                Debug.Log($"[RAVELDIS_SS] Started runtime screenshot session -> {reportDir}");
            }
        }

        public void OnApplicationFocus(bool focused)
        {
            if (benchmarkActive && !focused) focusLostCount++;
        }

        public bool TryGetSimulatedInput(out PlayerInputFrame input)
        {
            if (IsBenchmarkActive)
            {
                input = BenchmarkScenario.EvaluateInput(scenario, elapsed, p1);
                return true;
            }
            input = default;
            return false;
        }

        public void Tick(float unscaledDt)
        {
            if (finished) return;

            if (screenshotActive)
            {
                TickScreenshots();
                return;
            }

            if (!benchmarkActive) return;

            elapsed += unscaledDt;
            if (!warmupDone)
            {
                if (elapsed >= warmupSeconds)
                {
                    warmupDone = true;
                    elapsed = 0f;
                    sampler.Reset();
                    memory.Capture("post_warmup", 0f);
                }
                return;
            }

            sampler.Record(unscaledDt);

            if (nextCheckpointIdx < CheckpointMinutes.Length && elapsed >= CheckpointMinutes[nextCheckpointIdx])
            {
                int min = Mathf.RoundToInt(CheckpointMinutes[nextCheckpointIdx] / 60f);
                memory.Capture($"min_{min}", elapsed);
                nextCheckpointIdx++;
            }

            if (elapsed >= durationSeconds)
            {
                memory.Capture("end", elapsed);
                PerformanceReportWriter.WriteAll(reportDir, runTag, scenario, preset, capFps, presetDesc, sampler, memory, focusLostCount);
                var stats = sampler.ComputeStats();
                Debug.Log($"[RAVELDIS_PERF] DONE {runTag}: FPS={stats.AverageFps:F1} | P50={stats.MedianMs:F2}ms | P95={stats.P95Ms:F2}ms | P99={stats.P99Ms:F2}ms | Worst={stats.WorstMs:F2}ms | >33={stats.Over33Ms} >50={stats.Over50Ms} >100={stats.Over100Ms} | FocusLost={focusLostCount}");
                finished = true;
                if (quitOnDone) Application.Quit();
            }
        }

        private void TickScreenshots()
        {
            ssFrame++;
            // Ambil rangkaian screenshot runtime nyata pada beberapa kondisi utama
            if (ssFrame == 20) Capture("SS-01-spawn-gerbang-gandum.png");
            else if (ssFrame == 50) { p1.OrbitCamera?.SetOrientationForTest(16f, 6f, 4.8f); p1.SnapCameraToPlayer(); }
            else if (ssFrame == 60) Capture("SS-13-spawn-facing-windmill.png");
            else if (ssFrame == 80) { p1.OrbitCamera?.SetOrientationForTest(0f, 15f, 4.5f); p1.SnapCameraToPlayer(); p1.SetHUDMode(HUDMode.Player); p1.LocationBanner?.HideImmediate(); }
            else if (ssFrame == 90) Capture("SS-02-player-hud-idle.png");
            else if (ssFrame == 102) { if (p1.MobileUI?.JoystickRect != null) p1.MobileUI.JoystickRect.Find("Thumb").GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 72f); }
            else if (ssFrame == 108) Capture("SS-03-joystick-active.png");
            else if (ssFrame == 112) { if (p1.MobileUI?.JoystickRect != null) p1.MobileUI.JoystickRect.Find("Thumb").GetComponent<RectTransform>().anchoredPosition = Vector2.zero; p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, 0.25f, -3.0f); p1.Player.enabled = true; p1.SnapCameraToPlayer(); }
            else if (ssFrame == 125) { p1.Notifications?.Enqueue("Pijakan batu tercatat.", NotificationCategory.Environment, FeedbackAccent.Success, 2.0f); p1.LandingFx?.OnLand(new Vector3(0f, 0f, -3f), -6.8f, true); }
            else if (ssFrame == 130) Capture("SS-04-stone-landing.png");
            else if (ssFrame == 145) { p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, 0.1f, 0f); p1.Player.enabled = true; p1.SnapCameraToPlayer(); }
            else if (ssFrame == 160) Capture("SS-05-island-landing.png");
            else if (ssFrame == 175) { p1.WaterFx?.OnWaterFall(new Vector3(0f, -0.6f, -4.5f)); p1.Notifications?.Enqueue("Jejak lintasan terputus.", NotificationCategory.Failure, FeedbackAccent.Warning, 2.5f); }
            else if (ssFrame == 180) Capture("SS-06-water-splash-notif.png");
            else if (ssFrame == 188) { p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, 0.08f, -9f); p1.Player.enabled = true; p1.SnapCameraToPlayer(); }
            else if (ssFrame == 194) Capture("SS-07-recovery-after-fall.png");
            else if (ssFrame == 202) { p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, 0.1f, 6.2f); p1.Player.enabled = true; p1.SnapCameraToPlayer(); p1.Notifications?.Enqueue("Lintasan baru berhasil dibuktikan.", NotificationCategory.Discovery, FeedbackAccent.Discovery, 3.0f); p1.DiscoveryFx?.OnDiscovery(new Vector3(0f, 0.2f, 6.2f)); }
            else if (ssFrame == 210) Capture("SS-08-discovery-banner.png");
            else if (ssFrame == 218) { p1.Player.enabled = false; p1.Player.transform.position = new Vector3(-7f, 0.1f, 0f); p1.Player.enabled = true; p1.SnapCameraToPlayer(); p1.Notifications?.Enqueue("Menyeberang melalui jembatan.", NotificationCategory.Environment, FeedbackAccent.Neutral, 2.5f); }
            else if (ssFrame == 228) Capture("SS-09-bridge-crossing.png");
            else if (ssFrame == 240) { p1.SetHUDMode(HUDMode.Minimal); }
            else if (ssFrame == 250) Capture("SS-10-minimal-hud.png");
            else if (ssFrame == 265) { p1.SetHUDMode(HUDMode.Debug); }
            else if (ssFrame == 275) Capture("SS-11-debug-hud.png");
            else if (ssFrame == 285) { p1.SetHUDMode(HUDMode.Player); p1.Player.enabled = false; p1.Player.transform.position = new Vector3(-2f, 0.1f, -9f); p1.Player.enabled = true; p1.OrbitCamera?.SetOrientationForTest(18f, 38f, 7.0f); p1.SnapCameraToPlayer(); }
            else if (ssFrame == 295) Capture("SS-14-full-river-overview.png");
            else if (ssFrame == 305) { p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, 0.1f, -9f); p1.Player.enabled = true; p1.OrbitCamera?.SetOrientationForTest(0f, 10f, 2.0f); p1.SnapCameraToPlayer(); }
            else if (ssFrame == 315) Capture("SS-15-closeup-character.png");
            else if (ssFrame == 325) { p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, 0.1f, 7.0f); p1.Player.enabled = true; p1.OrbitCamera?.SetOrientationForTest(180f, 16f, 4.5f); p1.SnapCameraToPlayer(); }
            else if (ssFrame == 335) Capture("SS-16-north-looking-south.png");
            else if (ssFrame == 350)
            {
                Debug.Log("[RAVELDIS_SS] Screenshot capture complete.");
                finished = true;
                if (quitOnDone) Application.Quit();
            }
        }

        private void Capture(string filename)
        {
            string full = Path.Combine(reportDir, filename);
            ScreenCapture.CaptureScreenshot(full);
            Debug.Log("[RAVELDIS_SS] Captured: " + full);
        }

        public void Dispose() => memory.Dispose();
    }
}
