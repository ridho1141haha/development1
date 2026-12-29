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
        private FrameTimeSampler sampler;
        private readonly MemorySampler memory = new MemorySampler();

        private bool benchmarkActive;
        private bool screenshotActive;
        private bool quitOnDone;
        private bool finished;
        private bool warmupDone;
        private PlayerInputFrame screenshotSimulatedInput;
        private bool useScreenshotSimulatedInput;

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
        private int ssStage;
        private float ssStageTime;

        public bool IsBenchmarkActive => benchmarkActive && !finished;
        public bool IsScreenshotActive => screenshotActive && !finished;

        public PerformanceRecorder(HuluLarenP1 p1)
        {
            this.p1 = p1;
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
                sampler = new FrameTimeSampler(180000);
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
            if (IsScreenshotActive && useScreenshotSimulatedInput)
            {
                input = screenshotSimulatedInput;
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
                TickScreenshots(Mathf.Min(unscaledDt, 0.05f));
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

        private void TickScreenshots(float dt)
        {
            ssStageTime += dt;
            useScreenshotSimulatedInput = false;
            screenshotSimulatedInput = default;

            switch (ssStage)
            {
                case 0: // Wait for spawn & Idle grounding settle, then capture SS-01
                    if (ssStageTime >= 0.45f)
                    {
                        Capture("SS-01-spawn-gerbang-gandum.png");
                        AdvanceScreenshotStage(1);
                    }
                    break;

                case 1: // Position for SS-14 full river overview
                    p1.LocationBanner?.HideImmediate();
                    p1.SetHUDMode(HUDMode.Player);
                    TeleportForShot(new Vector3(-1.5f, 0.08f, -9.2f), 16f, 36f, 7.2f);
                    AdvanceScreenshotStage(2);
                    break;

                case 2:
                    if (ssStageTime >= 0.25f)
                    {
                        Capture("SS-14-full-river-overview.png");
                        AdvanceScreenshotStage(3);
                    }
                    break;

                case 3: // Position for SS-15 character idle close-up (front 3/4)
                    TeleportForShot(new Vector3(0f, 0.08f, -9.0f), 155f, 8f, 2.35f);
                    AdvanceScreenshotStage(4);
                    break;

                case 4:
                    if (ssStageTime >= 0.25f)
                    {
                        Capture("SS-15-character-idle-closeup.png");
                        AdvanceScreenshotStage(5);
                    }
                    break;

                case 5: // Position for SS-16 WetBank_South close-up
                    TeleportForShot(new Vector3(-2.6f, 0.08f, -6.2f), -38f, 16f, 4.2f);
                    AdvanceScreenshotStage(6);
                    break;

                case 6:
                    if (ssStageTime >= 0.25f)
                    {
                        Capture("SS-16-wetbank-south-closeup.png");
                        AdvanceScreenshotStage(7);
                    }
                    break;

                case 7: // Setup SS-17 bridge crossing
                    TeleportForShot(new Vector3(-7.0f, 0.10f, -4.6f), 0f, 18f, 4.6f);
                    AdvanceScreenshotStage(8);
                    break;

                case 8: // Walk north onto mid-bridge until z >= -0.3m (FPS-independent)
                    useScreenshotSimulatedInput = true;
                    screenshotSimulatedInput = new PlayerInputFrame(new Vector2(0f, 1f), Vector2.zero, false);
                    if (p1.Player.transform.position.z >= -0.3f || ssStageTime >= 2.0f)
                    {
                        Debug.Log($"[RAVELDIS_SS] SS-17 state: pos={p1.Player.transform.position:F2} | surface={p1.LastSupportSurface} | riverFalls={p1.RiverFalls}");
                        Capture("SS-17-bridge-crossing.png");
                        AdvanceScreenshotStage(9);
                    }
                    break;

                case 9: // Setup SS-18 river entry & dynamic respawn from west-center South bank (x=-2.8)
                    TeleportForShot(new Vector3(-2.8f, 0.08f, -8.2f), 0f, 18f, 4.5f);
                    p1.SetStartingSideForTest(false);
                    AdvanceScreenshotStage(10);
                    break;

                case 10: // Wait briefly so lastSafePosition records at (-2.8, 0.08, -8.2), then walk into river until respawn fires
                    if (ssStageTime >= 0.12f)
                    {
                        if (p1.RiverFalls == 0 && ssStageTime < 3.0f)
                        {
                            useScreenshotSimulatedInput = true;
                            screenshotSimulatedInput = new PlayerInputFrame(new Vector2(0f, 1f), Vector2.zero, false);
                        }
                        else
                        {
                            AdvanceScreenshotStage(11);
                        }
                    }
                    break;

                case 11: // Capture SS-18 shortly after dynamic respawn (shows Idle pose at dynamic safe point + river notification)
                    if (ssStageTime >= 0.25f)
                    {
                        Debug.Log($"[RAVELDIS_SS] SS-18 state: pos={p1.Player.transform.position:F2} | riverFalls={p1.RiverFalls} | lastSafe={p1.LastSafePosition:F2} | cause={p1.LastFallCause}");
                        Capture("SS-18-river-respawn.png");
                        AdvanceScreenshotStage(12);
                    }
                    break;

                case 12: // Setup SS-19 world boundary test (West edge at x=-13.85)
                    TeleportForShot(new Vector3(-11.8f, 0.08f, -9.0f), -90f, 18f, 4.5f);
                    AdvanceScreenshotStage(13);
                    break;

                case 13: // Push continuously against West world boundary for >= 0.9s
                    useScreenshotSimulatedInput = true;
                    screenshotSimulatedInput = new PlayerInputFrame(new Vector2(0f, 1f), Vector2.zero, false);
                    if (ssStageTime >= 0.95f)
                    {
                        p1.OrbitCamera?.SetOrientationForTest(-45f, 20f, 4.6f);
                        p1.SnapCameraToPlayer();
                        AdvanceScreenshotStage(14);
                    }
                    break;

                case 14:
                    if (ssStageTime >= 0.20f)
                    {
                        Debug.Log($"[RAVELDIS_SS] SS-19 state: pos={p1.Player.transform.position:F2} | oobFalls={p1.OutOfBoundsFalls} | grounded={p1.IsGrounded}");
                        Capture("SS-19-world-boundary.png");
                        AdvanceScreenshotStage(15);
                    }
                    break;

                case 15: // CHAR-01: Front full-body view (clean Spawn clearing, settled Idle)
                    p1.Notifications?.ClearExpiredForRespawn();
                    TeleportForShot(new Vector3(0f, 0.08f, -9.0f), 180f, 6f, 2.75f);
                    AdvanceScreenshotStage(16);
                    break;

                case 16:
                    if (ssStageTime >= 0.25f)
                    {
                        Capture("CHAR-01-front.png");
                        TeleportForShot(new Vector3(0f, 0.08f, -9.0f), 90f, 6f, 2.75f);
                        AdvanceScreenshotStage(17);
                    }
                    break;

                case 17: // CHAR-02: Side profile view
                    if (ssStageTime >= 0.25f)
                    {
                        Capture("CHAR-02-side.png");
                        TeleportForShot(new Vector3(0f, 0.08f, -9.0f), 0f, 6f, 2.75f);
                        AdvanceScreenshotStage(18);
                    }
                    break;

                case 18: // CHAR-03: Back full-body view
                    if (ssStageTime >= 0.25f)
                    {
                        Capture("CHAR-03-back.png");
                        TeleportForShot(new Vector3(0f, 0.08f, -12.0f), 35f, 10f, 3.1f);
                        AdvanceScreenshotStage(19);
                    }
                    break;

                case 19: // CHAR-04: Walk pose (WalkHeld=true)
                    useScreenshotSimulatedInput = true;
                    screenshotSimulatedInput = new PlayerInputFrame(new Vector2(0f, 1f), Vector2.zero, false, walkHeld: true);
                    if (ssStageTime >= 0.45f)
                    {
                        Capture("CHAR-04-walk.png");
                        AdvanceScreenshotStage(20);
                    }
                    break;

                case 20: // CHAR-05: Jog pose (full speed)
                    useScreenshotSimulatedInput = true;
                    screenshotSimulatedInput = new PlayerInputFrame(new Vector2(0f, 1f), Vector2.zero, false);
                    if (ssStageTime >= 0.45f)
                    {
                        Capture("CHAR-05-jog.png");
                        TeleportForShot(new Vector3(0f, 0.08f, -10.5f), 40f, 12f, 3.3f);
                        AdvanceScreenshotStage(21);
                    }
                    break;

                case 21: // CHAR-06: Trigger Jump -> Airborne capture near apex
                    if (ssStageTime < 0.06f)
                    {
                        useScreenshotSimulatedInput = true;
                        screenshotSimulatedInput = new PlayerInputFrame(new Vector2(0f, 0.6f), Vector2.zero, true);
                    }
                    else
                    {
                        useScreenshotSimulatedInput = true;
                        screenshotSimulatedInput = new PlayerInputFrame(new Vector2(0f, 0.6f), Vector2.zero, false);
                    }
                    if (!p1.IsGrounded && ssStageTime >= 0.24f)
                    {
                        Capture("CHAR-06-airborne.png");
                        AdvanceScreenshotStage(22);
                    }
                    else if (ssStageTime >= 0.90f)
                    {
                        Capture("CHAR-06-airborne.png");
                        AdvanceScreenshotStage(22);
                    }
                    break;

                case 22: // CHAR-07: SoftLanding capture immediately upon touching ground
                    if (p1.JustLanded || (p1.IsGrounded && ssStageTime >= 0.05f) || ssStageTime >= 1.2f)
                    {
                        Capture("CHAR-07-landing.png");
                        AdvanceScreenshotStage(23);
                    }
                    break;

                case 23:
                    if (ssStageTime >= 0.20f)
                    {
                        Debug.Log("[RAVELDIS_SS] Screenshot capture complete.");
                        finished = true;
                        if (quitOnDone) Application.Quit();
                    }
                    break;
            }
        }

        private void AdvanceScreenshotStage(int nextStage)
        {
            ssStage = nextStage;
            ssStageTime = 0f;
        }

        private void TeleportForShot(Vector3 pos, float yaw, float pitch, float dist)
        {
            p1.Player.enabled = false;
            p1.Player.transform.position = pos;
            p1.Player.enabled = true;
            Physics.SyncTransforms();
            p1.Crossing?.NotifyTeleportOrRespawn(pos);
            p1.OrbitCamera?.SetOrientationForTest(yaw, pitch, dist);
            p1.SnapCameraToPlayer();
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
