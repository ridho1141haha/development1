using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Raveldis.P2A;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Raveldis.P2A.Discovery
{
    public enum PersistenceBenchmarkAction
    {
        SubmitNorthReport = 0,
        SubmitSouthVerification = 1,
        PickupRope = 2,
        InstallRope = 3,
        LaunchPaperBoatNormal = 4,
        LaunchPaperBoatEviction17 = 5
    }

    public readonly struct BenchmarkPercentileStats
    {
        public readonly int Count;
        public readonly double P50;
        public readonly double P95;
        public readonly double P99;
        public readonly double Max;

        public BenchmarkPercentileStats(int count, double p50, double p95, double p99, double max)
        {
            Count = count;
            P50 = p50;
            P95 = p95;
            P99 = p99;
            Max = max;
        }
    }

    public readonly struct PersistenceBenchmarkSample
    {
        public readonly PersistenceBenchmarkAction Action;
        public readonly int SampleIndex;
        public readonly string WorldId;
        public readonly bool Valid;
        public readonly string FailureReason;
        public readonly double TransactionLatencyMs;
        public readonly double MainThreadSaveCallMs;
        public readonly double SyncOverheadMs;
        public readonly double EnqueueMs;
        public readonly double QueueWaitMs;
        public readonly double WorkerTransactionMs;
        public readonly double CompletionApplyMs;
        public readonly double CompletionFrameMs;
        public readonly double PostCompletionFrame1Ms;
        public readonly double EffectiveCompletionFrameMs;
        public readonly double EndToEndDurableCommitMs;
        public readonly double TriggerFrameMs;
        public readonly double PostFrame1Ms;
        public readonly double UnscaledDt0Ms;
        public readonly double UnscaledDt1Ms;
        public readonly double EffectiveTriggerFrameMs;
        public readonly double PreWindowMaxMs;
        public readonly double PostWindowMaxMs;
        public readonly double AnimMaxFrameMs;
        public readonly double AnimCompletionFrameMs;
        public readonly bool AnimColliderActivated;

        public PersistenceBenchmarkSample(
            PersistenceBenchmarkAction action,
            int sampleIndex,
            string worldId,
            bool valid,
            string failureReason,
            double transactionLatencyMs,
            double mainThreadSaveCallMs,
            double syncOverheadMs,
            double enqueueMs,
            double queueWaitMs,
            double workerTransactionMs,
            double completionApplyMs,
            double completionFrameMs,
            double postCompletionFrame1Ms,
            double effectiveCompletionFrameMs,
            double endToEndDurableCommitMs,
            double triggerFrameMs,
            double postFrame1Ms,
            double unscaledDt0Ms,
            double unscaledDt1Ms,
            double effectiveTriggerFrameMs,
            double preWindowMaxMs,
            double postWindowMaxMs,
            double animMaxFrameMs,
            double animCompletionFrameMs,
            bool animColliderActivated)
        {
            Action = action;
            SampleIndex = sampleIndex;
            WorldId = worldId ?? string.Empty;
            Valid = valid;
            FailureReason = failureReason ?? string.Empty;
            TransactionLatencyMs = transactionLatencyMs;
            MainThreadSaveCallMs = mainThreadSaveCallMs;
            SyncOverheadMs = syncOverheadMs;
            EnqueueMs = enqueueMs;
            QueueWaitMs = queueWaitMs;
            WorkerTransactionMs = workerTransactionMs;
            CompletionApplyMs = completionApplyMs;
            CompletionFrameMs = completionFrameMs;
            PostCompletionFrame1Ms = postCompletionFrame1Ms;
            EffectiveCompletionFrameMs = effectiveCompletionFrameMs;
            EndToEndDurableCommitMs = endToEndDurableCommitMs;
            TriggerFrameMs = triggerFrameMs;
            PostFrame1Ms = postFrame1Ms;
            UnscaledDt0Ms = unscaledDt0Ms;
            UnscaledDt1Ms = unscaledDt1Ms;
            EffectiveTriggerFrameMs = effectiveTriggerFrameMs;
            PreWindowMaxMs = preWindowMaxMs;
            PostWindowMaxMs = postWindowMaxMs;
            AnimMaxFrameMs = animMaxFrameMs;
            AnimCompletionFrameMs = animCompletionFrameMs;
            AnimColliderActivated = animColliderActivated;
        }
    }

    public sealed class PersistenceBenchmarkActionReport
    {
        public PersistenceBenchmarkAction Action;
        public string ActionName;
        public int RequestedSamples;
        public int SuccessSamples;
        public int FailedSamples;

        public BenchmarkPercentileStats TransactionLatencyMs;
        public BenchmarkPercentileStats MainThreadSaveCallMs;
        public BenchmarkPercentileStats SyncOverheadMs;
        public BenchmarkPercentileStats EnqueueMs;
        public BenchmarkPercentileStats QueueWaitMs;
        public BenchmarkPercentileStats WorkerTransactionMs;
        public BenchmarkPercentileStats CompletionApplyMs;
        public BenchmarkPercentileStats CompletionFrameMs;
        public BenchmarkPercentileStats PostCompletionFrame1Ms;
        public BenchmarkPercentileStats EffectiveCompletionFrameMs;
        public BenchmarkPercentileStats EndToEndDurableCommitMs;
        public BenchmarkPercentileStats TriggerFrameMs;
        public BenchmarkPercentileStats PostFrame1Ms;
        public BenchmarkPercentileStats UnscaledDt0Ms;
        public BenchmarkPercentileStats UnscaledDt1Ms;
        public BenchmarkPercentileStats EffectiveTriggerFrameMs;
        public BenchmarkPercentileStats PreWindowFrameMs;
        public BenchmarkPercentileStats PostWindowFrameMs;
        public BenchmarkPercentileStats AllWindowFrameMs;
        public BenchmarkPercentileStats AnimMaxFrameMs;
        public BenchmarkPercentileStats AnimCompletionFrameMs;

        public string ExecutionMode;
        public bool MeetsSaveCallP95Target;
        public bool MeetsEnqueueP95Target;
        public bool MeetsCompletionApplyP95Target;
        public bool MeetsEffectiveTriggerP95Target;
        public bool MeetsEffectiveCompletionP95Target;
        public PersistenceBenchmarkSample[] RawSamples;
    }

    public sealed class PersistenceBenchmarkSuiteReport
    {
        public string GeneratedAtUtc;
        public string QaRootDirectory;
        public string RuntimePlatform;
        public string UnityVersion;
        public string GraphicsDeviceType;
        public string ScreenResolution;
        public string FullScreenModeName;
        public int VSyncCount;
        public int TargetFrameRate;
        public int SampleCountPerAction;
        public int PreTriggerFrames;
        public int PostTriggerFrames;
        public double SaveCallP95TargetMs;
        public double EffectiveTriggerP95TargetMs;
        public List<PersistenceBenchmarkActionReport> Actions = new List<PersistenceBenchmarkActionReport>(4);

        public int TotalFailedSamples
        {
            get
            {
                int total = 0;
                for (int i = 0; i < Actions.Count; i++)
                    total += Actions[i].FailedSamples;
                return total;
            }
        }

        public bool AllSamplesValid => Actions.Count > 0 && TotalFailedSamples == 0;
    }

    /// <summary>
    /// Runtime benchmark runner untuk P2A.4-C (tanpa NUnit / UnityEngine.TestTools / dependency assembly pengujian).
    /// Kompatibel penuh dengan API publik baseline 5385dbf maupun kandidat optimasi C1.
    /// Selalu menggunakan direktori QA terisolasi (WorldStoreEnvironment.QA) dan tidak pernah menyentuh save produksi.
    /// </summary>
    public sealed class PersistenceBenchmarkRunner
    {
        public const int DefaultSampleCount = 30;
        public const int DefaultPreTriggerFrames = 30;
        public const int DefaultPostTriggerFrames = 120;
        public const double TargetMainThreadSaveCallP95Ms = 4.0;
        public const double TargetEffectiveTriggerFrameP95Ms = 16.67;

        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

        private readonly int sampleCount;
        private readonly int preTriggerFrames;
        private readonly int postTriggerFrames;
        private readonly int totalWindowFrames;

        // Pre-allocated measurement buffers (nol alokasi instrumen di dalam jendela pengukuran)
        private readonly string[] prebuiltWorldIds;
        private readonly bool[] preconditionOk;
        private readonly string[] preconditionError;
        private readonly BoardSubmissionResult[] sampleResults;
        private readonly double[] txLatencyMs;
        private readonly double[] mainThreadSaveCallMs;
        private readonly double[] syncOverheadMs;
        private readonly double[] enqueueMsArr;
        private readonly double[] queueWaitMsArr;
        private readonly double[] workerTxMsArr;
        private readonly double[] completionApplyMsArr;
        private readonly double[] completionFrameMsArr;
        private readonly double[] postCompletionFrame1MsArr;
        private readonly double[] effectiveCompletionFrameMsArr;
        private readonly double[] endToEndDurableMsArr;
        private readonly double[] triggerFrameMs;
        private readonly double[] postFrame1Ms;
        private readonly double[] unscaledDt0Ms;
        private readonly double[] unscaledDt1Ms;
        private readonly double[] effectiveTriggerFrameMs;
        private readonly double[] preWindowMaxMs;
        private readonly double[] postWindowMaxMs;
        private readonly double[] animMaxFrameMs;
        private readonly double[] animCompletionFrameMs;
        private readonly bool[] animColliderActivated;

        private readonly double[] preFramesFlatMs;
        private readonly double[] postFramesFlatMs;
        private readonly double[] allWindowFramesFlatMs;

        private readonly Stopwatch frameSw = new Stopwatch();
        private readonly Stopwatch txSw = new Stopwatch();
        private readonly Stopwatch saveCallSw = new Stopwatch();

        public PersistenceBenchmarkRunner(
            int sampleCount = DefaultSampleCount,
            int preTriggerFrames = DefaultPreTriggerFrames,
            int postTriggerFrames = DefaultPostTriggerFrames)
        {
            if (sampleCount < DefaultSampleCount)
                sampleCount = DefaultSampleCount;
            if (preTriggerFrames < DefaultPreTriggerFrames)
                preTriggerFrames = DefaultPreTriggerFrames;
            if (postTriggerFrames < DefaultPostTriggerFrames)
                postTriggerFrames = DefaultPostTriggerFrames;

            this.sampleCount = sampleCount;
            this.preTriggerFrames = preTriggerFrames;
            this.postTriggerFrames = postTriggerFrames;
            this.totalWindowFrames = preTriggerFrames + 1 + postTriggerFrames;

            prebuiltWorldIds = new string[sampleCount];
            preconditionOk = new bool[sampleCount];
            preconditionError = new string[sampleCount];
            sampleResults = new BoardSubmissionResult[sampleCount];

            txLatencyMs = new double[sampleCount];
            mainThreadSaveCallMs = new double[sampleCount];
            syncOverheadMs = new double[sampleCount];
            enqueueMsArr = new double[sampleCount];
            queueWaitMsArr = new double[sampleCount];
            workerTxMsArr = new double[sampleCount];
            completionApplyMsArr = new double[sampleCount];
            completionFrameMsArr = new double[sampleCount];
            postCompletionFrame1MsArr = new double[sampleCount];
            effectiveCompletionFrameMsArr = new double[sampleCount];
            endToEndDurableMsArr = new double[sampleCount];
            triggerFrameMs = new double[sampleCount];
            postFrame1Ms = new double[sampleCount];
            unscaledDt0Ms = new double[sampleCount];
            unscaledDt1Ms = new double[sampleCount];
            effectiveTriggerFrameMs = new double[sampleCount];
            preWindowMaxMs = new double[sampleCount];
            postWindowMaxMs = new double[sampleCount];
            animMaxFrameMs = new double[sampleCount];
            animCompletionFrameMs = new double[sampleCount];
            animColliderActivated = new bool[sampleCount];

            preFramesFlatMs = new double[sampleCount * preTriggerFrames];
            postFramesFlatMs = new double[sampleCount * postTriggerFrames];
            allWindowFramesFlatMs = new double[sampleCount * totalWindowFrames];
        }

        public static string GetActionName(PersistenceBenchmarkAction action)
        {
            switch (action)
            {
                case PersistenceBenchmarkAction.SubmitNorthReport:
                    return "SubmitNorthReport";
                case PersistenceBenchmarkAction.SubmitSouthVerification:
                    return "SubmitSouthVerification";
                case PersistenceBenchmarkAction.PickupRope:
                    return "PickupRope";
                case PersistenceBenchmarkAction.InstallRope:
                    return "InstallRope";
                case PersistenceBenchmarkAction.LaunchPaperBoatNormal:
                    return "LaunchPaperBoatNormal";
                case PersistenceBenchmarkAction.LaunchPaperBoatEviction17:
                    return "LaunchPaperBoatEviction17";
                default:
                    return action.ToString();
            }
        }

        public static string GetActionSlug(PersistenceBenchmarkAction action)
        {
            switch (action)
            {
                case PersistenceBenchmarkAction.SubmitNorthReport:
                    return "report_north";
                case PersistenceBenchmarkAction.SubmitSouthVerification:
                    return "verify_south";
                case PersistenceBenchmarkAction.PickupRope:
                    return "pickup_rope";
                case PersistenceBenchmarkAction.InstallRope:
                    return "install_rope";
                case PersistenceBenchmarkAction.LaunchPaperBoatNormal:
                    return "launch_boat_normal";
                case PersistenceBenchmarkAction.LaunchPaperBoatEviction17:
                    return "launch_boat_eviction17";
                default:
                    return "unknown";
            }
        }

        public IEnumerator RunPaperBoatActionsCoroutine(
            HuluLarenP2ACoordinator coordinator,
            string isolatedQaBaseDir,
            string reportDirectory,
            Action<PersistenceBenchmarkSuiteReport> onCompleted,
            Func<DateTime> utcClock = null)
        {
            if (coordinator == null)
                throw new ArgumentNullException(nameof(coordinator));

            bool ownsTempQaDir = string.IsNullOrWhiteSpace(isolatedQaBaseDir);
            string resolvedQaBase = ownsTempQaDir
                ? Path.Combine(Path.GetTempPath(), "raveldis_p2a5_qa_" + Guid.NewGuid().ToString("N"))
                : Path.GetFullPath(isolatedQaBaseDir.Trim());
            Directory.CreateDirectory(resolvedQaBase);

            Func<DateTime> clock = utcClock ?? (() => new DateTime(2026, 12, 30, 18, 0, 0, DateTimeKind.Utc));
            var suite = new PersistenceBenchmarkSuiteReport
            {
                GeneratedAtUtc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
                QaRootDirectory = resolvedQaBase,
                RuntimePlatform = Application.platform.ToString(),
                UnityVersion = Application.unityVersion,
                GraphicsDeviceType = SystemInfo.graphicsDeviceType.ToString(),
                ScreenResolution = Screen.width + "x" + Screen.height,
                FullScreenModeName = Screen.fullScreenMode.ToString(),
                VSyncCount = QualitySettings.vSyncCount,
                TargetFrameRate = Application.targetFrameRate,
                SampleCountPerAction = sampleCount,
                PreTriggerFrames = preTriggerFrames,
                PostTriggerFrames = postTriggerFrames,
                SaveCallP95TargetMs = TargetMainThreadSaveCallP95Ms,
                EffectiveTriggerP95TargetMs = TargetEffectiveTriggerFrameP95Ms
            };

            PersistenceBenchmarkAction[] boatActions =
            {
                PersistenceBenchmarkAction.LaunchPaperBoatNormal,
                PersistenceBenchmarkAction.LaunchPaperBoatEviction17
            };

            try
            {
                for (int i = 0; i < boatActions.Length; i++)
                {
                    PersistenceBenchmarkActionReport actionReport = null;
                    yield return RunSingleActionCoroutine(
                        coordinator,
                        boatActions[i],
                        resolvedQaBase,
                        r => actionReport = r,
                        clock);

                    if (actionReport != null)
                        suite.Actions.Add(actionReport);
                }

                if (!string.IsNullOrWhiteSpace(reportDirectory))
                    WriteSuiteReports(suite, reportDirectory, filePrefix: "p2a5_");

                Debug.Log(string.Format(
                    CultureInfo.InvariantCulture,
                    "[P2A5_BENCH_DONE] actions={0} samplesPerAction={1} totalFailed={2} allValid={3} reportDir={4}",
                    suite.Actions.Count,
                    suite.SampleCountPerAction,
                    suite.TotalFailedSamples,
                    suite.AllSamplesValid,
                    reportDirectory ?? string.Empty));
            }
            finally
            {
                if (ownsTempQaDir)
                {
                    try
                    {
                        if (Directory.Exists(resolvedQaBase))
                            Directory.Delete(resolvedQaBase, recursive: true);
                    }
                    catch (Exception)
                    {
                    }
                }
            }

            onCompleted?.Invoke(suite);
        }

        public IEnumerator RunAllActionsCoroutine(
            HuluLarenP2ACoordinator coordinator,
            string isolatedQaBaseDir,
            string reportDirectory,
            Action<PersistenceBenchmarkSuiteReport> onCompleted,
            Func<DateTime> utcClock = null)
        {
            if (coordinator == null)
                throw new ArgumentNullException(nameof(coordinator));

            bool ownsTempQaDir = string.IsNullOrWhiteSpace(isolatedQaBaseDir);
            string resolvedQaBase = ownsTempQaDir
                ? Path.Combine(Path.GetTempPath(), "raveldis_p2a4c_qa_" + Guid.NewGuid().ToString("N"))
                : Path.GetFullPath(isolatedQaBaseDir.Trim());
            Directory.CreateDirectory(resolvedQaBase);

            Func<DateTime> clock = utcClock ?? (() => new DateTime(2026, 12, 30, 16, 0, 0, DateTimeKind.Utc));
            var suite = new PersistenceBenchmarkSuiteReport
            {
                GeneratedAtUtc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
                QaRootDirectory = resolvedQaBase,
                RuntimePlatform = Application.platform.ToString(),
                UnityVersion = Application.unityVersion,
                GraphicsDeviceType = SystemInfo.graphicsDeviceType.ToString(),
                ScreenResolution = Screen.width + "x" + Screen.height,
                FullScreenModeName = Screen.fullScreenMode.ToString(),
                VSyncCount = QualitySettings.vSyncCount,
                TargetFrameRate = Application.targetFrameRate,
                SampleCountPerAction = sampleCount,
                PreTriggerFrames = preTriggerFrames,
                PostTriggerFrames = postTriggerFrames,
                SaveCallP95TargetMs = TargetMainThreadSaveCallP95Ms,
                EffectiveTriggerP95TargetMs = TargetEffectiveTriggerFrameP95Ms
            };

            PersistenceBenchmarkAction[] allActions =
            {
                PersistenceBenchmarkAction.SubmitNorthReport,
                PersistenceBenchmarkAction.SubmitSouthVerification,
                PersistenceBenchmarkAction.PickupRope,
                PersistenceBenchmarkAction.InstallRope
            };

            try
            {
                for (int i = 0; i < allActions.Length; i++)
                {
                    PersistenceBenchmarkActionReport actionReport = null;
                    yield return RunSingleActionCoroutine(
                        coordinator,
                        allActions[i],
                        resolvedQaBase,
                        r => actionReport = r,
                        clock);

                    if (actionReport != null)
                        suite.Actions.Add(actionReport);
                }

                if (!string.IsNullOrWhiteSpace(reportDirectory))
                    WriteSuiteReports(suite, reportDirectory);

                Debug.Log(string.Format(
                    CultureInfo.InvariantCulture,
                    "[P2A4C_BENCH_DONE] actions={0} samplesPerAction={1} totalFailed={2} allValid={3} reportDir={4}",
                    suite.Actions.Count,
                    suite.SampleCountPerAction,
                    suite.TotalFailedSamples,
                    suite.AllSamplesValid,
                    reportDirectory ?? string.Empty));
            }
            finally
            {
                if (ownsTempQaDir)
                {
                    try
                    {
                        if (Directory.Exists(resolvedQaBase))
                            Directory.Delete(resolvedQaBase, recursive: true);
                    }
                    catch (Exception)
                    {
                        // Best-effort isolated QA directory cleanup.
                    }
                }
            }

            onCompleted?.Invoke(suite);
        }

        public IEnumerator RunSingleActionCoroutine(
            HuluLarenP2ACoordinator coordinator,
            PersistenceBenchmarkAction action,
            string isolatedQaBaseDir,
            Action<PersistenceBenchmarkActionReport> onCompleted,
            Func<DateTime> utcClock = null)
        {
            if (coordinator == null)
                throw new ArgumentNullException(nameof(coordinator));

            bool ownsTempQaDir = string.IsNullOrWhiteSpace(isolatedQaBaseDir);
            string resolvedQaBase = ownsTempQaDir
                ? Path.Combine(Path.GetTempPath(), "raveldis_p2a4c_qa_" + Guid.NewGuid().ToString("N"))
                : Path.GetFullPath(isolatedQaBaseDir.Trim());
            Directory.CreateDirectory(resolvedQaBase);

            Func<DateTime> clock = utcClock ?? (() => new DateTime(2026, 12, 30, 16, 0, 0, DateTimeKind.Utc));
            string actionName = GetActionName(action);
            string slug = GetActionSlug(action);

            // Selalu pakai WorldStoreEnvironment.QA terisolasi (tidak pernah mengakses Production)
            var qaStore = new LocalJsonWorldStore(resolvedQaBase, WorldStoreEnvironment.QA, clock);

            // === FASE SETUP / SEED DI LUAR JENDELA PENGUKURAN ===
            for (int s = 0; s < sampleCount; s++)
            {
                string wid = "qa_" + slug + "_" + s.ToString("D2", CultureInfo.InvariantCulture);
                prebuiltWorldIds[s] = wid;
                preconditionOk[s] = SeedAndVerifyPrecondition(qaStore, wid, action, clock, out string err);
                preconditionError[s] = err;

                // Simulasikan first-load boot normal sebelum aksi pengguna agar hot-path terukur bersih
                if (preconditionOk[s])
                    qaStore.LoadWorldWithStatus(wid);
            }

            // Warm-up 15 frame di luar pengukuran
            for (int w = 0; w < 15; w++)
                yield return null;

            string playerId = action == PersistenceBenchmarkAction.SubmitSouthVerification
                ? "player_b"
                : (action == PersistenceBenchmarkAction.LaunchPaperBoatEviction17 ? "sender_17" : "player_a");
            string displayName = action == PersistenceBenchmarkAction.SubmitSouthVerification
                ? "Ranting"
                : (action == PersistenceBenchmarkAction.LaunchPaperBoatEviction17 ? "Pengirim17" : "Kendi");
            bool measuredAsyncMode = false;

            // Listener tunggal pra-alokasi untuk menangkap metrik completion C3 di main thread (termasuk EmitBoardFeedback)
            long activeRequestId = -1;
            bool capturedCompletion = false;
            AsyncDiscoveryCompletion capturedCompDto = default;
            AsyncDiscoveryOperationMetrics capturedCompMetrics = default;

            Action<AsyncDiscoveryCompletion, AsyncDiscoveryOperationMetrics, bool> completionListener = (comp, metrics, applied) =>
            {
                if (activeRequestId > 0 && comp.RequestId == activeRequestId)
                {
                    capturedCompletion = true;
                    capturedCompDto = comp;
                    capturedCompMetrics = metrics;
                }
            };

            coordinator.OnAsyncCompletionApplied += completionListener;
            try
            {
            for (int s = 0; s < sampleCount; s++)
            {
                string worldId = prebuiltWorldIds[s];

                // Setup session & sinkronisasi awal di luar jendela 151 frame
                coordinator.ConfigureDiscoverySession(qaStore, worldId, playerId, displayName, clock);
                coordinator.SyncDiscoveryCacheAndBoards(restoreSilentProofToTracker: false);
                yield return null;

                bool useAsyncPath = coordinator.HasAsyncDispatcher;
                if (useAsyncPath)
                    measuredAsyncMode = true;

                int preBase = s * preTriggerFrames;
                int postBase = s * postTriggerFrames;
                int allBase = s * totalWindowFrames;

                // =====================================================================
                // JENDELA PENGUKURAN KONTINU (30 pre + 1 trigger + 120 post = 151 frame)
                // NOL logging, NOL formatting, NOL file output instrumen, NOL alokasi
                // =====================================================================

                // 1. 30 frame sebelum trigger (-30..-1)
                double localPreMax = 0.0;
                for (int f = 0; f < preTriggerFrames; f++)
                {
                    frameSw.Restart();
                    yield return null;
                    frameSw.Stop();

                    double ms = frameSw.Elapsed.TotalMilliseconds;
                    preFramesFlatMs[preBase + f] = ms;
                    allWindowFramesFlatMs[allBase + f] = ms;
                    if (ms > localPreMax) localPreMax = ms;
                }
                preWindowMaxMs[s] = localPreMax;

                // 2. Trigger frame (0)
                activeRequestId = -1;
                capturedCompletion = false;
                capturedCompDto = default;
                capturedCompMetrics = default;

                BoardSubmissionResult res = default;
                double txMs = 0.0;
                double saveCallMs = 0.0;
                double enqMs = 0.0;

                frameSw.Restart();
                saveCallSw.Restart();

                if (useAsyncPath)
                {
                    txSw.Restart();
                    AsyncDispatchEnqueueResult enq = coordinator.TriggerAsyncGameplayAction(action, worldId, playerId, displayName);
                    txSw.Stop();
                    enqMs = txSw.Elapsed.TotalMilliseconds;
                    activeRequestId = enq.Accepted ? enq.RequestId : -1;
                    saveCallMs = enqMs;
                }
                else
                {
                    txSw.Restart();
                    res = ExecuteAction(coordinator.DiscoveryService, action, worldId, playerId, displayName);
                    txSw.Stop();

                    if (action == PersistenceBenchmarkAction.InstallRope)
                    {
                        coordinator.SyncDiscoveryCacheAndBoards(
                            restoreSilentProofToTracker: false,
                            playRopeConstructionAnimation: true,
                            ropeCompletionToast: res.Message);
                    }
                    else
                    {
                        coordinator.SyncDiscoveryCacheAndBoards(restoreSilentProofToTracker: false);
                    }

                    txMs = txSw.Elapsed.TotalMilliseconds;
                    enqMs = txMs;
                }

                saveCallSw.Stop();
                if (!useAsyncPath)
                    saveCallMs = saveCallSw.Elapsed.TotalMilliseconds;

                yield return null;
                frameSw.Stop();

                double trigMs = frameSw.Elapsed.TotalMilliseconds;
                double dt0Ms = Time.unscaledDeltaTime * 1000.0;

                triggerFrameMs[s] = trigMs;
                unscaledDt0Ms[s] = dt0Ms;
                allWindowFramesFlatMs[allBase + preTriggerFrames] = trigMs;

                // 3. 120 frame sesudah trigger (+1..+120)
                double localPostMax = 0.0;
                double localAnimMax = 0.0;
                double localAnimCompletionMs = 0.0;
                bool localColliderActivated = action != PersistenceBenchmarkAction.InstallRope;
                double localPostFrame1Ms = 0.0;
                double localDt1Ms = 0.0;

                bool sawCompOnPriorFrame = false;
                bool compFrameRecorded = !useAsyncPath;
                bool compNextFrameRecorded = !useAsyncPath;
                double localCompFrameMs = trigMs;
                double localCompDt0Ms = dt0Ms;
                double localPostCompFrame1Ms = 0.0;
                double localCompDt1Ms = 0.0;

                for (int f = 0; f < postTriggerFrames; f++)
                {
                    bool wasConstructing = action == PersistenceBenchmarkAction.InstallRope
                        && coordinator.RopeBridge != null
                        && coordinator.RopeBridge.IsConstructing;
                    bool hadCompBeforeYield = capturedCompletion;

                    frameSw.Restart();
                    yield return null;
                    frameSw.Stop();

                    double ms = frameSw.Elapsed.TotalMilliseconds;
                    double dtMs = Time.unscaledDeltaTime * 1000.0;

                    if (f == 0)
                    {
                        localPostFrame1Ms = ms;
                        localDt1Ms = dtMs;
                    }

                    if (useAsyncPath)
                    {
                        if (!compFrameRecorded && !hadCompBeforeYield && capturedCompletion)
                        {
                            localCompFrameMs = ms;
                            localCompDt0Ms = dtMs;
                            compFrameRecorded = true;
                            sawCompOnPriorFrame = true;
                        }
                        else if (sawCompOnPriorFrame && !compNextFrameRecorded)
                        {
                            localPostCompFrame1Ms = ms;
                            localCompDt1Ms = dtMs;
                            compNextFrameRecorded = true;
                            sawCompOnPriorFrame = false;
                        }
                    }

                    postFramesFlatMs[postBase + f] = ms;
                    allWindowFramesFlatMs[allBase + preTriggerFrames + 1 + f] = ms;
                    if (ms > localPostMax) localPostMax = ms;
                    if (wasConstructing && ms > localAnimMax) localAnimMax = ms;

                    if (action == PersistenceBenchmarkAction.InstallRope && !localColliderActivated && coordinator.RopeBridge != null)
                    {
                        if ((!useAsyncPath || capturedCompletion) &&
                            !coordinator.RopeBridge.IsConstructing &&
                            coordinator.RopeBridge.IsColliderActive)
                        {
                            localColliderActivated = true;
                            localAnimCompletionMs = ms;
                            if (ms > localAnimMax) localAnimMax = ms;
                        }
                    }
                }

                // Pengamatan tambahan jika completion async belum selesai (termasuk 1 frame setelah completion)
                // atau khusus InstallRope hingga animasi 1,10 detik selesai dan collider RopeRoute aktif
                bool needExtraObs = (useAsyncPath && (!compFrameRecorded || !compNextFrameRecorded))
                    || (action == PersistenceBenchmarkAction.InstallRope && coordinator.RopeBridge != null && !localColliderActivated);

                if (needExtraObs)
                {
                    double extraElapsedMs = 0.0;
                    while (extraElapsedMs < 3500.0)
                    {
                        bool wasConstructing = action == PersistenceBenchmarkAction.InstallRope
                            && coordinator.RopeBridge != null
                            && coordinator.RopeBridge.IsConstructing;
                        bool hadCompBeforeYield = capturedCompletion;

                        frameSw.Restart();
                        yield return null;
                        frameSw.Stop();

                        double ms = frameSw.Elapsed.TotalMilliseconds;
                        double dtMs = Time.unscaledDeltaTime * 1000.0;
                        extraElapsedMs += dtMs;

                        if (useAsyncPath)
                        {
                            if (!compFrameRecorded && !hadCompBeforeYield && capturedCompletion)
                            {
                                localCompFrameMs = ms;
                                localCompDt0Ms = dtMs;
                                compFrameRecorded = true;
                                sawCompOnPriorFrame = true;
                            }
                            else if (sawCompOnPriorFrame && !compNextFrameRecorded)
                            {
                                localPostCompFrame1Ms = ms;
                                localCompDt1Ms = dtMs;
                                compNextFrameRecorded = true;
                                sawCompOnPriorFrame = false;
                            }
                        }

                        if (wasConstructing && ms > localAnimMax) localAnimMax = ms;

                        if (action == PersistenceBenchmarkAction.InstallRope && !localColliderActivated && coordinator.RopeBridge != null)
                        {
                            if ((!useAsyncPath || capturedCompletion) &&
                                !coordinator.RopeBridge.IsConstructing &&
                                coordinator.RopeBridge.IsColliderActive)
                            {
                                localColliderActivated = true;
                                localAnimCompletionMs = ms;
                                if (ms > localAnimMax) localAnimMax = ms;
                            }
                        }

                        bool compDone = !useAsyncPath || (compFrameRecorded && compNextFrameRecorded);
                        bool animDone = action != PersistenceBenchmarkAction.InstallRope || localColliderActivated;
                        if (compDone && animDone)
                            break;
                    }
                }

                postFrame1Ms[s] = localPostFrame1Ms;
                unscaledDt1Ms[s] = localDt1Ms;
                postWindowMaxMs[s] = localPostMax;
                animMaxFrameMs[s] = localAnimMax;
                animCompletionFrameMs[s] = localAnimCompletionMs;
                animColliderActivated[s] = localColliderActivated;

                // effectiveTriggerFrameMs = max(triggerFrameMs, postFrame1Ms, unscaledDt0Ms, unscaledDt1Ms)
                double effTrig = trigMs;
                if (localPostFrame1Ms > effTrig) effTrig = localPostFrame1Ms;
                if (dt0Ms > effTrig) effTrig = dt0Ms;
                if (localDt1Ms > effTrig) effTrig = localDt1Ms;
                effectiveTriggerFrameMs[s] = effTrig;

                if (useAsyncPath)
                {
                    if (capturedCompletion)
                    {
                        sampleResults[s] = capturedCompDto.BoardSubmissionResult;
                        txLatencyMs[s] = capturedCompMetrics.WorkerTransactionMs;
                        mainThreadSaveCallMs[s] = enqMs;
                        syncOverheadMs[s] = capturedCompMetrics.CompletionApplyMs;
                        enqueueMsArr[s] = enqMs;
                        queueWaitMsArr[s] = capturedCompMetrics.QueueWaitMs;
                        workerTxMsArr[s] = capturedCompMetrics.WorkerTransactionMs;
                        completionApplyMsArr[s] = capturedCompMetrics.CompletionApplyMs;
                        endToEndDurableMsArr[s] = capturedCompMetrics.EndToEndDurableCommitMs;
                    }
                    else
                    {
                        sampleResults[s] = new BoardSubmissionResult(
                            DiscoveryOutcome.RejectedStoreFailure, false, false, string.Empty, RouteStage.Unreported, 0,
                            "Async completion did not arrive within observation window.", null, null);
                        txLatencyMs[s] = 0.0;
                        mainThreadSaveCallMs[s] = enqMs;
                        syncOverheadMs[s] = 0.0;
                        enqueueMsArr[s] = enqMs;
                        queueWaitMsArr[s] = 0.0;
                        workerTxMsArr[s] = 0.0;
                        completionApplyMsArr[s] = 0.0;
                        endToEndDurableMsArr[s] = 0.0;
                    }

                    completionFrameMsArr[s] = localCompFrameMs;
                    postCompletionFrame1MsArr[s] = localPostCompFrame1Ms;
                    double effComp = localCompFrameMs;
                    if (localPostCompFrame1Ms > effComp) effComp = localPostCompFrame1Ms;
                    if (localCompDt0Ms > effComp) effComp = localCompDt0Ms;
                    if (localCompDt1Ms > effComp) effComp = localCompDt1Ms;
                    effectiveCompletionFrameMsArr[s] = effComp;
                }
                else
                {
                    sampleResults[s] = res;
                    txLatencyMs[s] = txMs;
                    mainThreadSaveCallMs[s] = saveCallMs;
                    syncOverheadMs[s] = saveCallMs - txMs;
                    enqueueMsArr[s] = saveCallMs;
                    queueWaitMsArr[s] = 0.0;
                    workerTxMsArr[s] = txMs;
                    completionApplyMsArr[s] = saveCallMs - txMs;
                    completionFrameMsArr[s] = trigMs;
                    postCompletionFrame1MsArr[s] = localPostFrame1Ms;
                    effectiveCompletionFrameMsArr[s] = effTrig;
                    endToEndDurableMsArr[s] = txMs;
                }

                // === AKHIR JENDELA PENGUKURAN ===
            }
            }
            finally
            {
                coordinator.OnAsyncCompletionApplied -= completionListener;
            }

            // === FASE VERIFIKASI KONTRAK & AGREGASI DI LUAR JENDELA PENGUKURAN ===
            var rawSamples = new PersistenceBenchmarkSample[sampleCount];
            var validTx = new List<double>(sampleCount);
            var validSaveCall = new List<double>(sampleCount);
            var validSyncOverhead = new List<double>(sampleCount);
            var validEnqueue = new List<double>(sampleCount);
            var validQueueWait = new List<double>(sampleCount);
            var validWorkerTx = new List<double>(sampleCount);
            var validCompApply = new List<double>(sampleCount);
            var validCompFrame = new List<double>(sampleCount);
            var validPostComp1 = new List<double>(sampleCount);
            var validEffComp = new List<double>(sampleCount);
            var validEndToEnd = new List<double>(sampleCount);
            var validTrig = new List<double>(sampleCount);
            var validPost1 = new List<double>(sampleCount);
            var validDt0 = new List<double>(sampleCount);
            var validDt1 = new List<double>(sampleCount);
            var validEffTrig = new List<double>(sampleCount);
            var validAnimMax = new List<double>(sampleCount);
            var validAnimCompletion = new List<double>(sampleCount);
            var validPreFrames = new List<double>(sampleCount * preTriggerFrames);
            var validPostFrames = new List<double>(sampleCount * postTriggerFrames);
            var validAllFrames = new List<double>(sampleCount * totalWindowFrames);

            int successCount = 0;
            int failCount = 0;

            for (int s = 0; s < sampleCount; s++)
            {
                bool valid = preconditionOk[s];
                string failReason = preconditionError[s] ?? string.Empty;

                if (valid)
                {
                    valid = VerifyPostActionContract(qaStore, prebuiltWorldIds[s], playerId, action, sampleResults[s], out string postErr);
                    if (!valid)
                        failReason = postErr;
                    else if (action == PersistenceBenchmarkAction.InstallRope && !animColliderActivated[s])
                    {
                        valid = false;
                        failReason = "InstallRope animation did not finish and activate RopeRoute collider within observation window.";
                    }
                }

                rawSamples[s] = new PersistenceBenchmarkSample(
                    action: action,
                    sampleIndex: s,
                    worldId: prebuiltWorldIds[s],
                    valid: valid,
                    failureReason: failReason,
                    transactionLatencyMs: txLatencyMs[s],
                    mainThreadSaveCallMs: mainThreadSaveCallMs[s],
                    syncOverheadMs: syncOverheadMs[s],
                    enqueueMs: enqueueMsArr[s],
                    queueWaitMs: queueWaitMsArr[s],
                    workerTransactionMs: workerTxMsArr[s],
                    completionApplyMs: completionApplyMsArr[s],
                    completionFrameMs: completionFrameMsArr[s],
                    postCompletionFrame1Ms: postCompletionFrame1MsArr[s],
                    effectiveCompletionFrameMs: effectiveCompletionFrameMsArr[s],
                    endToEndDurableCommitMs: endToEndDurableMsArr[s],
                    triggerFrameMs: triggerFrameMs[s],
                    postFrame1Ms: postFrame1Ms[s],
                    unscaledDt0Ms: unscaledDt0Ms[s],
                    unscaledDt1Ms: unscaledDt1Ms[s],
                    effectiveTriggerFrameMs: effectiveTriggerFrameMs[s],
                    preWindowMaxMs: preWindowMaxMs[s],
                    postWindowMaxMs: postWindowMaxMs[s],
                    animMaxFrameMs: animMaxFrameMs[s],
                    animCompletionFrameMs: animCompletionFrameMs[s],
                    animColliderActivated: animColliderActivated[s]);

                if (valid)
                {
                    successCount++;
                    validTx.Add(txLatencyMs[s]);
                    validSaveCall.Add(mainThreadSaveCallMs[s]);
                    validSyncOverhead.Add(syncOverheadMs[s]);
                    validEnqueue.Add(enqueueMsArr[s]);
                    validQueueWait.Add(queueWaitMsArr[s]);
                    validWorkerTx.Add(workerTxMsArr[s]);
                    validCompApply.Add(completionApplyMsArr[s]);
                    validCompFrame.Add(completionFrameMsArr[s]);
                    validPostComp1.Add(postCompletionFrame1MsArr[s]);
                    validEffComp.Add(effectiveCompletionFrameMsArr[s]);
                    validEndToEnd.Add(endToEndDurableMsArr[s]);
                    validTrig.Add(triggerFrameMs[s]);
                    validPost1.Add(postFrame1Ms[s]);
                    validDt0.Add(unscaledDt0Ms[s]);
                    validDt1.Add(unscaledDt1Ms[s]);
                    validEffTrig.Add(effectiveTriggerFrameMs[s]);
                    validAnimMax.Add(animMaxFrameMs[s]);
                    validAnimCompletion.Add(animCompletionFrameMs[s]);

                    int preBase = s * preTriggerFrames;
                    for (int f = 0; f < preTriggerFrames; f++)
                        validPreFrames.Add(preFramesFlatMs[preBase + f]);

                    int postBase = s * postTriggerFrames;
                    for (int f = 0; f < postTriggerFrames; f++)
                        validPostFrames.Add(postFramesFlatMs[postBase + f]);

                    int allBase = s * totalWindowFrames;
                    for (int f = 0; f < totalWindowFrames; f++)
                        validAllFrames.Add(allWindowFramesFlatMs[allBase + f]);
                }
                else
                {
                    failCount++;
                }
            }

            BenchmarkPercentileStats saveCallStats = ComputeStats(validSaveCall);
            BenchmarkPercentileStats enqueueStats = ComputeStats(validEnqueue);
            BenchmarkPercentileStats compApplyStats = ComputeStats(validCompApply);
            BenchmarkPercentileStats effTrigStats = ComputeStats(validEffTrig);
            BenchmarkPercentileStats effCompStats = ComputeStats(validEffComp);

            var report = new PersistenceBenchmarkActionReport
            {
                Action = action,
                ActionName = actionName,
                ExecutionMode = measuredAsyncMode ? "AsyncC3" : "SyncBaseline",
                RequestedSamples = sampleCount,
                SuccessSamples = successCount,
                FailedSamples = failCount,
                TransactionLatencyMs = ComputeStats(validTx),
                MainThreadSaveCallMs = saveCallStats,
                SyncOverheadMs = ComputeStats(validSyncOverhead),
                EnqueueMs = enqueueStats,
                QueueWaitMs = ComputeStats(validQueueWait),
                WorkerTransactionMs = ComputeStats(validWorkerTx),
                CompletionApplyMs = compApplyStats,
                CompletionFrameMs = ComputeStats(validCompFrame),
                PostCompletionFrame1Ms = ComputeStats(validPostComp1),
                EffectiveCompletionFrameMs = effCompStats,
                EndToEndDurableCommitMs = ComputeStats(validEndToEnd),
                TriggerFrameMs = ComputeStats(validTrig),
                PostFrame1Ms = ComputeStats(validPost1),
                UnscaledDt0Ms = ComputeStats(validDt0),
                UnscaledDt1Ms = ComputeStats(validDt1),
                EffectiveTriggerFrameMs = effTrigStats,
                PreWindowFrameMs = ComputeStats(validPreFrames),
                PostWindowFrameMs = ComputeStats(validPostFrames),
                AllWindowFrameMs = ComputeStats(validAllFrames),
                AnimMaxFrameMs = ComputeStats(validAnimMax),
                AnimCompletionFrameMs = ComputeStats(validAnimCompletion),
                MeetsSaveCallP95Target = failCount == 0 && successCount >= DefaultSampleCount && saveCallStats.P95 <= TargetMainThreadSaveCallP95Ms,
                MeetsEnqueueP95Target = failCount == 0 && successCount >= DefaultSampleCount && enqueueStats.P95 <= TargetMainThreadSaveCallP95Ms,
                MeetsCompletionApplyP95Target = failCount == 0 && successCount >= DefaultSampleCount && compApplyStats.P95 <= TargetMainThreadSaveCallP95Ms,
                MeetsEffectiveTriggerP95Target = failCount == 0 && successCount >= DefaultSampleCount && effTrigStats.P95 <= TargetEffectiveTriggerFrameP95Ms,
                MeetsEffectiveCompletionP95Target = failCount == 0 && successCount >= DefaultSampleCount && effCompStats.P95 <= TargetEffectiveTriggerFrameP95Ms,
                RawSamples = rawSamples
            };

            Debug.Log(string.Format(
                CultureInfo.InvariantCulture,
                "[P2A4C_BENCH] mode={0} action={1} env=QA ok={2}/{3} failed={4} " +
                "enqP50={5:F3} enqP95={6:F3} enqMax={7:F3} " +
                "qWaitP50={8:F2} qWaitP95={9:F2} " +
                "workerTxP50={10:F2} workerTxP95={11:F2} " +
                "compApplyP50={12:F3} compApplyP95={13:F3} compApplyMax={14:F3} " +
                "e2eP50={15:F2} e2eP95={16:F2} e2eMax={17:F2} " +
                "effTrigP50={18:F2} effTrigP95={19:F2} effTrigMax={20:F2} " +
                "effCompP50={21:F2} effCompP95={22:F2} effCompMax={23:F2} " +
                "animMaxP50={24:F2} animWorst={25:F2} " +
                "passEnq={26} passCompApply={27} passTrig={28} passCompFrame={29}",
                report.ExecutionMode, report.ActionName, report.SuccessSamples, report.RequestedSamples, report.FailedSamples,
                report.EnqueueMs.P50, report.EnqueueMs.P95, report.EnqueueMs.Max,
                report.QueueWaitMs.P50, report.QueueWaitMs.P95,
                report.WorkerTransactionMs.P50, report.WorkerTransactionMs.P95,
                report.CompletionApplyMs.P50, report.CompletionApplyMs.P95, report.CompletionApplyMs.Max,
                report.EndToEndDurableCommitMs.P50, report.EndToEndDurableCommitMs.P95, report.EndToEndDurableCommitMs.Max,
                report.EffectiveTriggerFrameMs.P50, report.EffectiveTriggerFrameMs.P95, report.EffectiveTriggerFrameMs.Max,
                report.EffectiveCompletionFrameMs.P50, report.EffectiveCompletionFrameMs.P95, report.EffectiveCompletionFrameMs.Max,
                report.AnimMaxFrameMs.P50, report.AnimMaxFrameMs.Max,
                report.MeetsEnqueueP95Target, report.MeetsCompletionApplyP95Target,
                report.MeetsEffectiveTriggerP95Target, report.MeetsEffectiveCompletionP95Target));

            if (ownsTempQaDir)
            {
                coordinator.DetachAndDisposeAsyncDispatcher();
                try
                {
                    if (Directory.Exists(resolvedQaBase))
                        Directory.Delete(resolvedQaBase, recursive: true);
                }
                catch (Exception)
                {
                    // Best-effort isolated QA directory cleanup.
                }
            }

            onCompleted?.Invoke(report);
        }

        private static bool SeedAndVerifyPrecondition(
            LocalJsonWorldStore store,
            string worldId,
            PersistenceBenchmarkAction action,
            Func<DateTime> clock,
            out string error)
        {
            error = string.Empty;

            if (action == PersistenceBenchmarkAction.LaunchPaperBoatNormal)
            {
                WorldState wBoat = store.LoadWorld(worldId);
                PlayerState pBoat = store.LoadPlayer(worldId, "player_a");
                if (wBoat.Revision != 0 || wBoat.TotalBoatsSent != 0 || pBoat.HasSentBoat)
                {
                    error = $"Precondition LaunchPaperBoatNormal invalid: rev={wBoat.Revision}, totalBoats={wBoat.TotalBoatsSent}, sent={pBoat.HasSentBoat}.";
                    return false;
                }
                return true;
            }

            if (action == PersistenceBenchmarkAction.LaunchPaperBoatEviction17)
            {
                // Seed 16 pengirim sebelumnya termasuk simulasi torn-write pada sender_01 agar pengiriman ke-17
                // mengukur jalur terberat: pre-eviction durable profile sync sender_01 + eviction history + world commit + sender_17 commit!
                bool injectTorn = true;
                var tornSvc = new DiscoveryService(
                    store,
                    clock,
                    (stage, wid) =>
                    {
                        if (injectTorn && stage == AtomicWriteStage.AfterWorldCommitBeforePlayerSave)
                        {
                            injectTorn = false;
                            throw new IOException("Benchmark seed torn-write for sender_01");
                        }
                    });

                try
                {
                    tornSvc.LaunchPaperBoat(worldId, "sender_01", PaperBoatSeal.Gandum, 1.5, "Pengirim01", expectedRevision: 0);
                }
                catch (IOException)
                {
                    // Expected simulated torn-write on sender_01
                }

                var normalSeed = new DiscoveryService(store, clock);
                PaperBoatSeal[] seals = { PaperBoatSeal.Gandum, PaperBoatSeal.Daun, PaperBoatSeal.Bintang };
                for (int i = 2; i <= 16; i++)
                {
                    string pid = "sender_" + i.ToString("D2", CultureInfo.InvariantCulture);
                    BoardSubmissionResult r = normalSeed.LaunchPaperBoat(worldId, pid, seals[(i - 1) % 3], 2.0, pid, expectedRevision: i - 1);
                    if (!r.Succeeded || r.Revision != i)
                    {
                        error = $"Seed LaunchPaperBoatEviction17 failed at {pid}: {r.Outcome} ({r.Message})";
                        return false;
                    }
                }

                WorldState w16 = store.LoadWorld(worldId);
                PlayerState p01 = store.LoadPlayer(worldId, "sender_01");
                PlayerState p17 = store.LoadPlayer(worldId, "sender_17");
                if (w16.Revision != 16 || w16.TotalBoatsSent != 16 || w16.History.Count != 16 || p01.HasSentBoat || p17.HasSentBoat)
                {
                    error = $"Precondition LaunchPaperBoatEviction17 invalid: rev={w16.Revision}, boats={w16.TotalBoatsSent}, hist={w16.History.Count}, p01Sent={p01.HasSentBoat}, p17Sent={p17.HasSentBoat}.";
                    return false;
                }
                return true;
            }

            var seedSvc = new DiscoveryService(store, clock);

            PersonalProofResult pNorth = seedSvc.RecordPersonalProof(worldId, "player_a", ProofDirection.North, "Kendi");
            if (pNorth.Outcome != DiscoveryOutcome.Success && pNorth.Outcome != DiscoveryOutcome.AlreadyRecorded)
            {
                error = "Seed NorthProof failed: " + pNorth.Outcome;
                return false;
            }

            if (action == PersistenceBenchmarkAction.SubmitNorthReport)
            {
                WorldState w = store.LoadWorld(worldId);
                PlayerState p = store.LoadPlayer(worldId, "player_a");
                if (w.RouteStage != RouteStage.Unreported || w.Revision != 0 || w.History.Count != 0 || !p.HasNorthProof)
                {
                    error = $"Precondition SubmitNorthReport invalid: stage={w.RouteStage}, rev={w.Revision}, hist={w.History.Count}, northProof={p.HasNorthProof}.";
                    return false;
                }
                return true;
            }

            BoardSubmissionResult r1 = seedSvc.SubmitNorthReport(worldId, "player_a", "Kendi", expectedRevision: 0);
            if (!r1.Succeeded || r1.Revision != 1)
            {
                error = "Seed SubmitNorthReport failed: " + r1.Outcome + " (" + r1.Message + ")";
                return false;
            }

            PersonalProofResult pSouth = seedSvc.RecordPersonalProof(worldId, "player_b", ProofDirection.South, "Ranting");
            if (pSouth.Outcome != DiscoveryOutcome.Success && pSouth.Outcome != DiscoveryOutcome.AlreadyRecorded)
            {
                error = "Seed SouthProof failed: " + pSouth.Outcome;
                return false;
            }

            if (action == PersistenceBenchmarkAction.SubmitSouthVerification)
            {
                WorldState w = store.LoadWorld(worldId);
                PlayerState p = store.LoadPlayer(worldId, "player_b");
                if (w.RouteStage != RouteStage.NorthReported || w.Revision != 1 || w.History.Count != 1 || !p.HasSouthProof)
                {
                    error = $"Precondition SubmitSouthVerification invalid: stage={w.RouteStage}, rev={w.Revision}, hist={w.History.Count}, southProof={p.HasSouthProof}.";
                    return false;
                }
                return true;
            }

            BoardSubmissionResult r2 = seedSvc.SubmitSouthVerification(worldId, "player_b", "Ranting", expectedRevision: 1);
            if (!r2.Succeeded || r2.Revision != 2)
            {
                error = "Seed SubmitSouthVerification failed: " + r2.Outcome + " (" + r2.Message + ")";
                return false;
            }

            if (action == PersistenceBenchmarkAction.PickupRope)
            {
                WorldState w = store.LoadWorld(worldId);
                PlayerState p = store.LoadPlayer(worldId, "player_a");
                if (w.RouteStage != RouteStage.TwoWayVerified || w.Revision != 2 || w.History.Count != 2 || p.CarryingRope)
                {
                    error = $"Precondition PickupRope invalid: stage={w.RouteStage}, rev={w.Revision}, hist={w.History.Count}, carrying={p.CarryingRope}.";
                    return false;
                }
                return true;
            }

            BoardSubmissionResult r3 = seedSvc.PickupRope(worldId, "player_a", "Kendi");
            if (!r3.Succeeded || r3.Revision != 2)
            {
                error = "Seed PickupRope failed: " + r3.Outcome + " (" + r3.Message + ")";
                return false;
            }

            WorldState wInst = store.LoadWorld(worldId);
            PlayerState pInst = store.LoadPlayer(worldId, "player_a");
            if (wInst.RouteStage != RouteStage.TwoWayVerified || wInst.Revision != 2 || wInst.History.Count != 2 || !pInst.CarryingRope)
            {
                error = $"Precondition InstallRope invalid: stage={wInst.RouteStage}, rev={wInst.Revision}, hist={wInst.History.Count}, carrying={pInst.CarryingRope}.";
                return false;
            }

            return true;
        }

        private static BoardSubmissionResult ExecuteAction(
            DiscoveryService svc,
            PersistenceBenchmarkAction action,
            string worldId,
            string playerId,
            string displayName)
        {
            switch (action)
            {
                case PersistenceBenchmarkAction.SubmitNorthReport:
                    return svc.SubmitNorthReport(worldId, playerId, displayName, expectedRevision: 0);
                case PersistenceBenchmarkAction.SubmitSouthVerification:
                    return svc.SubmitSouthVerification(worldId, playerId, displayName, expectedRevision: 1);
                case PersistenceBenchmarkAction.PickupRope:
                    return svc.PickupRope(worldId, playerId, displayName);
                case PersistenceBenchmarkAction.InstallRope:
                    return svc.InstallRope(worldId, playerId, displayName, expectedRevision: 2);
                case PersistenceBenchmarkAction.LaunchPaperBoatNormal:
                    return svc.LaunchPaperBoat(worldId, playerId, PaperBoatSeal.Daun, 2.0, displayName, expectedRevision: 0);
                case PersistenceBenchmarkAction.LaunchPaperBoatEviction17:
                    return svc.LaunchPaperBoat(worldId, playerId, PaperBoatSeal.Bintang, 2.0, displayName, expectedRevision: 16);
                default:
                    throw new ArgumentOutOfRangeException(nameof(action), action, null);
            }
        }

        private static bool VerifyPostActionContract(
            LocalJsonWorldStore store,
            string worldId,
            string playerId,
            PersistenceBenchmarkAction action,
            BoardSubmissionResult res,
            out string error)
        {
            error = string.Empty;
            if (!res.Succeeded || res.Outcome != DiscoveryOutcome.Success)
            {
                error = $"Action returned Succeeded={res.Succeeded}, Outcome={res.Outcome}, Message={res.Message}";
                return false;
            }

            WorldState diskWorld = store.LoadWorld(worldId);
            PlayerState diskPlayer = store.LoadPlayer(worldId, playerId);

            switch (action)
            {
                case PersistenceBenchmarkAction.SubmitNorthReport:
                    if (!res.MutatedWorld || res.RouteStage != RouteStage.NorthReported || res.Revision != 1)
                    {
                        error = $"SubmitNorthReport result mismatch: mutated={res.MutatedWorld}, stage={res.RouteStage}, rev={res.Revision}";
                        return false;
                    }
                    if (diskWorld.RouteStage != RouteStage.NorthReported || diskWorld.Revision != 1 || diskWorld.History.Count != 1 || diskWorld.FirstFinder == null)
                    {
                        error = $"SubmitNorthReport disk world mismatch: stage={diskWorld.RouteStage}, rev={diskWorld.Revision}, hist={diskWorld.History.Count}";
                        return false;
                    }
                    if (!diskPlayer.HasSubmittedRole(DiscoveryActionIds.ReportNorth))
                    {
                        error = "SubmitNorthReport disk player missing report_north role.";
                        return false;
                    }
                    return true;

                case PersistenceBenchmarkAction.SubmitSouthVerification:
                    if (!res.MutatedWorld || res.RouteStage != RouteStage.TwoWayVerified || res.Revision != 2)
                    {
                        error = $"SubmitSouthVerification result mismatch: mutated={res.MutatedWorld}, stage={res.RouteStage}, rev={res.Revision}";
                        return false;
                    }
                    if (diskWorld.RouteStage != RouteStage.TwoWayVerified || diskWorld.Revision != 2 || diskWorld.History.Count != 2 || diskWorld.VerifiedReturn == null)
                    {
                        error = $"SubmitSouthVerification disk world mismatch: stage={diskWorld.RouteStage}, rev={diskWorld.Revision}, hist={diskWorld.History.Count}";
                        return false;
                    }
                    if (!diskPlayer.HasSubmittedRole(DiscoveryActionIds.VerifySouth))
                    {
                        error = "SubmitSouthVerification disk player missing verify_south role.";
                        return false;
                    }
                    return true;

                case PersistenceBenchmarkAction.PickupRope:
                    if (res.MutatedWorld || res.RouteStage != RouteStage.TwoWayVerified || res.Revision != 2)
                    {
                        error = $"PickupRope result mismatch: mutated={res.MutatedWorld}, stage={res.RouteStage}, rev={res.Revision}";
                        return false;
                    }
                    if (diskWorld.RouteStage != RouteStage.TwoWayVerified || diskWorld.Revision != 2 || diskWorld.History.Count != 2)
                    {
                        error = $"PickupRope disk world mismatch: stage={diskWorld.RouteStage}, rev={diskWorld.Revision}, hist={diskWorld.History.Count}";
                        return false;
                    }
                    if (!diskPlayer.CarryingRope)
                    {
                        error = "PickupRope disk player CarryingRope is false.";
                        return false;
                    }
                    return true;

                case PersistenceBenchmarkAction.InstallRope:
                    if (!res.MutatedWorld || res.RouteStage != RouteStage.RopeInstalled || res.Revision != 3)
                    {
                        error = $"InstallRope result mismatch: mutated={res.MutatedWorld}, stage={res.RouteStage}, rev={res.Revision}";
                        return false;
                    }
                    if (diskWorld.RouteStage != RouteStage.RopeInstalled || diskWorld.Revision != 3 || diskWorld.History.Count != 3 || diskWorld.RopeInstalled == null)
                    {
                        error = $"InstallRope disk world mismatch: stage={diskWorld.RouteStage}, rev={diskWorld.Revision}, hist={diskWorld.History.Count}";
                        return false;
                    }
                    if (diskPlayer.CarryingRope || !diskPlayer.HasSubmittedRole(DiscoveryActionIds.InstallRope))
                    {
                        error = $"InstallRope disk player mismatch: carrying={diskPlayer.CarryingRope}, role={diskPlayer.HasSubmittedRole(DiscoveryActionIds.InstallRope)}";
                        return false;
                    }
                    return true;

                case PersistenceBenchmarkAction.LaunchPaperBoatNormal:
                    if (!res.MutatedWorld || res.Revision != 1 || diskWorld.Revision != 1 || diskWorld.TotalBoatsSent != 1 ||
                        diskWorld.PaperBoat == null || !string.Equals(diskWorld.PaperBoat.SenderPlayerId, playerId, StringComparison.Ordinal))
                    {
                        error = $"LaunchPaperBoatNormal mismatch: rev={diskWorld.Revision}, boats={diskWorld.TotalBoatsSent}, sender={diskWorld.PaperBoat?.SenderPlayerId}";
                        return false;
                    }
                    if (!diskPlayer.HasSentBoat || !diskPlayer.HasSubmittedRole(DiscoveryActionIds.LaunchBoat))
                    {
                        error = "LaunchPaperBoatNormal disk player missing HasSentBoat/launch_boat role.";
                        return false;
                    }
                    return true;

                case PersistenceBenchmarkAction.LaunchPaperBoatEviction17:
                    if (!res.MutatedWorld || res.Revision != 17 || diskWorld.Revision != 17 || diskWorld.TotalBoatsSent != 17 ||
                        diskWorld.History.Count != WorldState.MaxLaunchBoatHistoryEntries ||
                        diskWorld.PaperBoat == null || !string.Equals(diskWorld.PaperBoat.SenderPlayerId, playerId, StringComparison.Ordinal))
                    {
                        error = $"LaunchPaperBoatEviction17 world mismatch: rev={diskWorld.Revision}, boats={diskWorld.TotalBoatsSent}, hist={diskWorld.History.Count}, sender={diskWorld.PaperBoat?.SenderPlayerId}";
                        return false;
                    }
                    PlayerState evictedSender01 = store.LoadPlayer(worldId, "sender_01");
                    if (!diskPlayer.HasSentBoat || !evictedSender01.HasSentBoat || !evictedSender01.HasSubmittedRole(DiscoveryActionIds.LaunchBoat))
                    {
                        error = $"LaunchPaperBoatEviction17 player sync mismatch: p17={diskPlayer.HasSentBoat}, sender01={evictedSender01.HasSentBoat}";
                        return false;
                    }
                    return true;

                default:
                    error = "Unsupported action: " + action;
                    return false;
            }
        }

        private static BenchmarkPercentileStats ComputeStats(List<double> values)
        {
            if (values == null || values.Count == 0)
                return new BenchmarkPercentileStats(0, 0.0, 0.0, 0.0, 0.0);

            double[] sorted = values.ToArray();
            Array.Sort(sorted);
            int n = sorted.Length;

            return new BenchmarkPercentileStats(
                n,
                PercentileSorted(sorted, n, 0.50),
                PercentileSorted(sorted, n, 0.95),
                PercentileSorted(sorted, n, 0.99),
                sorted[n - 1]);
        }

        private static double PercentileSorted(double[] sorted, int count, double p)
        {
            if (count <= 1)
                return count == 1 ? sorted[0] : 0.0;

            int idx = (int)Math.Ceiling(p * count) - 1;
            if (idx < 0) idx = 0;
            if (idx >= count) idx = count - 1;
            return sorted[idx];
        }

        public static void WriteSuiteReports(PersistenceBenchmarkSuiteReport suite, string reportDirectory, string filePrefix = "p2a4c_")
        {
            if (suite == null || string.IsNullOrWhiteSpace(reportDirectory))
                return;

            Directory.CreateDirectory(reportDirectory);
            string prefix = string.IsNullOrEmpty(filePrefix) ? "p2a4c_" : filePrefix;
            string jsonPath = Path.Combine(reportDirectory, prefix + "benchmark_summary.json");
            string csvPath = Path.Combine(reportDirectory, prefix + "benchmark_samples.csv");

            File.WriteAllText(jsonPath, BuildSummaryJson(suite), Utf8NoBom);
            File.WriteAllText(csvPath, BuildSamplesCsv(suite), Utf8NoBom);
        }

        private static string BuildSamplesCsv(PersistenceBenchmarkSuiteReport suite)
        {
            var sb = new StringBuilder(16384);
            sb.AppendLine("action,sample_index,world_id,valid,failure_reason,transaction_latency_ms,main_thread_save_call_ms,sync_overhead_ms,enqueue_ms,queue_wait_ms,worker_transaction_ms,completion_apply_ms,completion_frame_ms,post_completion_frame1_ms,effective_completion_frame_ms,end_to_end_durable_commit_ms,trigger_frame_ms,post_frame1_ms,unscaled_dt0_ms,unscaled_dt1_ms,effective_trigger_frame_ms,pre_window_max_ms,post_window_max_ms,anim_max_frame_ms,anim_completion_frame_ms,anim_collider_activated");

            for (int a = 0; a < suite.Actions.Count; a++)
            {
                PersistenceBenchmarkActionReport ar = suite.Actions[a];
                if (ar.RawSamples == null) continue;
                for (int i = 0; i < ar.RawSamples.Length; i++)
                {
                    PersistenceBenchmarkSample s = ar.RawSamples[i];
                    sb.Append(ar.ActionName).Append(',')
                        .Append(s.SampleIndex.ToString(CultureInfo.InvariantCulture)).Append(',')
                        .Append(CsvEscape(s.WorldId)).Append(',')
                        .Append(s.Valid ? "true" : "false").Append(',')
                        .Append(CsvEscape(s.FailureReason)).Append(',')
                        .Append(F4(s.TransactionLatencyMs)).Append(',')
                        .Append(F4(s.MainThreadSaveCallMs)).Append(',')
                        .Append(F4(s.SyncOverheadMs)).Append(',')
                        .Append(F4(s.EnqueueMs)).Append(',')
                        .Append(F4(s.QueueWaitMs)).Append(',')
                        .Append(F4(s.WorkerTransactionMs)).Append(',')
                        .Append(F4(s.CompletionApplyMs)).Append(',')
                        .Append(F4(s.CompletionFrameMs)).Append(',')
                        .Append(F4(s.PostCompletionFrame1Ms)).Append(',')
                        .Append(F4(s.EffectiveCompletionFrameMs)).Append(',')
                        .Append(F4(s.EndToEndDurableCommitMs)).Append(',')
                        .Append(F4(s.TriggerFrameMs)).Append(',')
                        .Append(F4(s.PostFrame1Ms)).Append(',')
                        .Append(F4(s.UnscaledDt0Ms)).Append(',')
                        .Append(F4(s.UnscaledDt1Ms)).Append(',')
                        .Append(F4(s.EffectiveTriggerFrameMs)).Append(',')
                        .Append(F4(s.PreWindowMaxMs)).Append(',')
                        .Append(F4(s.PostWindowMaxMs)).Append(',')
                        .Append(F4(s.AnimMaxFrameMs)).Append(',')
                        .Append(F4(s.AnimCompletionFrameMs)).Append(',')
                        .Append(s.AnimColliderActivated ? "true" : "false")
                        .AppendLine();
                }
            }

            return sb.ToString();
        }

        private static string BuildSummaryJson(PersistenceBenchmarkSuiteReport suite)
        {
            var sb = new StringBuilder(8192);
            sb.AppendLine("{");
            sb.Append("  \"generatedAtUtc\": \"").Append(JsonEscape(suite.GeneratedAtUtc)).AppendLine("\",");
            sb.Append("  \"runtimePlatform\": \"").Append(JsonEscape(suite.RuntimePlatform)).AppendLine("\",");
            sb.Append("  \"unityVersion\": \"").Append(JsonEscape(suite.UnityVersion)).AppendLine("\",");
            sb.Append("  \"graphicsDeviceType\": \"").Append(JsonEscape(suite.GraphicsDeviceType)).AppendLine("\",");
            sb.Append("  \"screenResolution\": \"").Append(JsonEscape(suite.ScreenResolution)).AppendLine("\",");
            sb.Append("  \"fullScreenMode\": \"").Append(JsonEscape(suite.FullScreenModeName)).AppendLine("\",");
            sb.Append("  \"vSyncCount\": ").Append(suite.VSyncCount).AppendLine(",");
            sb.Append("  \"targetFrameRate\": ").Append(suite.TargetFrameRate).AppendLine(",");
            sb.Append("  \"environment\": \"QA\",").AppendLine();
            sb.Append("  \"sampleCountPerAction\": ").Append(suite.SampleCountPerAction).AppendLine(",");
            sb.Append("  \"preTriggerFrames\": ").Append(suite.PreTriggerFrames).AppendLine(",");
            sb.Append("  \"postTriggerFrames\": ").Append(suite.PostTriggerFrames).AppendLine(",");
            sb.Append("  \"saveCallP95TargetMs\": ").Append(F2(suite.SaveCallP95TargetMs)).AppendLine(",");
            sb.Append("  \"effectiveTriggerP95TargetMs\": ").Append(F2(suite.EffectiveTriggerP95TargetMs)).AppendLine(",");
            sb.Append("  \"totalFailedSamples\": ").Append(suite.TotalFailedSamples).AppendLine(",");
            sb.Append("  \"allSamplesValid\": ").Append(suite.AllSamplesValid ? "true" : "false").AppendLine(",");
            sb.AppendLine("  \"actions\": [");

            for (int i = 0; i < suite.Actions.Count; i++)
            {
                PersistenceBenchmarkActionReport a = suite.Actions[i];
                sb.AppendLine("    {");
                sb.Append("      \"action\": \"").Append(JsonEscape(a.ActionName)).AppendLine("\",");
                sb.Append("      \"executionMode\": \"").Append(JsonEscape(a.ExecutionMode ?? "SyncBaseline")).AppendLine("\",");
                sb.Append("      \"requestedSamples\": ").Append(a.RequestedSamples).AppendLine(",");
                sb.Append("      \"successSamples\": ").Append(a.SuccessSamples).AppendLine(",");
                sb.Append("      \"failedSamples\": ").Append(a.FailedSamples).AppendLine(",");
                sb.Append("      \"meetsSaveCallP95Target\": ").Append(a.MeetsSaveCallP95Target ? "true" : "false").AppendLine(",");
                sb.Append("      \"meetsEnqueueP95Target\": ").Append(a.MeetsEnqueueP95Target ? "true" : "false").AppendLine(",");
                sb.Append("      \"meetsCompletionApplyP95Target\": ").Append(a.MeetsCompletionApplyP95Target ? "true" : "false").AppendLine(",");
                sb.Append("      \"meetsEffectiveTriggerP95Target\": ").Append(a.MeetsEffectiveTriggerP95Target ? "true" : "false").AppendLine(",");
                sb.Append("      \"meetsEffectiveCompletionP95Target\": ").Append(a.MeetsEffectiveCompletionP95Target ? "true" : "false").AppendLine(",");
                AppendStatsJson(sb, "transactionLatencyMs", a.TransactionLatencyMs, true);
                AppendStatsJson(sb, "mainThreadSaveCallMs", a.MainThreadSaveCallMs, true);
                AppendStatsJson(sb, "syncOverheadMs", a.SyncOverheadMs, true);
                AppendStatsJson(sb, "enqueueMs", a.EnqueueMs, true);
                AppendStatsJson(sb, "queueWaitMs", a.QueueWaitMs, true);
                AppendStatsJson(sb, "workerTransactionMs", a.WorkerTransactionMs, true);
                AppendStatsJson(sb, "completionApplyMs", a.CompletionApplyMs, true);
                AppendStatsJson(sb, "completionFrameMs", a.CompletionFrameMs, true);
                AppendStatsJson(sb, "postCompletionFrame1Ms", a.PostCompletionFrame1Ms, true);
                AppendStatsJson(sb, "effectiveCompletionFrameMs", a.EffectiveCompletionFrameMs, true);
                AppendStatsJson(sb, "endToEndDurableCommitMs", a.EndToEndDurableCommitMs, true);
                AppendStatsJson(sb, "triggerFrameMs", a.TriggerFrameMs, true);
                AppendStatsJson(sb, "postFrame1Ms", a.PostFrame1Ms, true);
                AppendStatsJson(sb, "unscaledDt0Ms", a.UnscaledDt0Ms, true);
                AppendStatsJson(sb, "unscaledDt1Ms", a.UnscaledDt1Ms, true);
                AppendStatsJson(sb, "effectiveTriggerFrameMs", a.EffectiveTriggerFrameMs, true);
                AppendStatsJson(sb, "preWindowFrameMs", a.PreWindowFrameMs, true);
                AppendStatsJson(sb, "postWindowFrameMs", a.PostWindowFrameMs, true);
                AppendStatsJson(sb, "allWindowFrameMs", a.AllWindowFrameMs, true);
                AppendStatsJson(sb, "animMaxFrameMs", a.AnimMaxFrameMs, true);
                AppendStatsJson(sb, "animCompletionFrameMs", a.AnimCompletionFrameMs, false);
                sb.Append("    }").AppendLine(i + 1 < suite.Actions.Count ? "," : string.Empty);
            }

            sb.AppendLine("  ]");
            sb.AppendLine("}");
            return sb.ToString();
        }

        private static void AppendStatsJson(StringBuilder sb, string key, BenchmarkPercentileStats st, bool comma)
        {
            sb.Append("      \"").Append(key).Append("\": { ")
                .Append("\"count\": ").Append(st.Count)
                .Append(", \"p50\": ").Append(F4(st.P50))
                .Append(", \"p95\": ").Append(F4(st.P95))
                .Append(", \"p99\": ").Append(F4(st.P99))
                .Append(", \"max\": ").Append(F4(st.Max))
                .Append(" }").AppendLine(comma ? "," : string.Empty);
        }

        private static string F2(double v) => v.ToString("F2", CultureInfo.InvariantCulture);
        private static string F4(double v) => v.ToString("F4", CultureInfo.InvariantCulture);

        private static string CsvEscape(string s)
        {
            if (string.IsNullOrEmpty(s))
                return string.Empty;
            if (s.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0)
                return "\"" + s.Replace("\"", "\"\"") + "\"";
            return s;
        }

        private static string JsonEscape(string s)
        {
            if (string.IsNullOrEmpty(s))
                return string.Empty;
            return s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "\\r").Replace("\n", "\\n");
        }
    }
}
