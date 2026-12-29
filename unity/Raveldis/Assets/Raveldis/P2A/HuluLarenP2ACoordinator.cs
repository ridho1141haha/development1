using System;
using System.Collections;
using System.IO;
using Raveldis.P1.Core;
using Raveldis.P1.Traversal;
using Raveldis.P1.UI;
using Raveldis.P2A.River;
using UnityEngine;

namespace Raveldis.P2A
{
    /// <summary>
    /// Koordinator siklus sungai P2A.1 yang menempel ke HuluLarenP1 melalui hook generik satu arah (P2A -> P1).
    /// Menjamin satu timer tunggal dan satu RiverCycleSnapshot konsisten antara evaluasi hazard dan rendering visual.
    /// Jika komponen ini nonaktif atau tidak ada di scene, HuluLarenP1 berjalan 100% identik dengan perilaku RC3.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HuluLarenP2ACoordinator : MonoBehaviour
    {
        public const string FloodHazardFeedbackMessage = "Buih tadi menutup pijakan. Tunggu air surut.";

        [SerializeField] private HuluLarenP1 targetController;
        [SerializeField] private double initialCycleTimeSeconds = 0.0;
        [SerializeField] private bool autoAdvance = true;

        private RiverCycleModel model;
        private HuluLarenP1 boundController;
        private bool paused;
        private bool captureModeActive;
        private string captureOutputDir;
        private bool quitAfterCapture;

        public static HuluLarenP2ACoordinator ActiveInstance { get; private set; }

        public event Action<RiverCycleSnapshot> OnSnapshotUpdated;

        public RiverCycleModel Model
        {
            get
            {
                if (model == null)
                    model = new RiverCycleModel(initialCycleTimeSeconds);
                return model;
            }
        }

        public RiverCycleSnapshot CurrentSnapshot => Model.Current;
        public bool IsBoundToController => boundController != null;
        public bool AutoAdvance
        {
            get => autoAdvance;
            set => autoAdvance = value;
        }

        void Awake()
        {
            if (model == null)
                model = new RiverCycleModel(initialCycleTimeSeconds);
            ParseCaptureCommandLine();
        }

        void OnEnable()
        {
            ActiveInstance = this;
            TryBindController();
            BroadcastSnapshot();
        }

        void Start()
        {
            TryBindController();
            BroadcastSnapshot();

            if (captureModeActive)
                StartCoroutine(CaptureP2A1EvidenceRoutine());
        }

        void Update()
        {
            // Lazy re-bind jika HuluLarenP1 dibuat setelah coordinator pada scene/test bootstrap
            if (boundController == null)
            {
                TryBindController();
                if (boundController != null)
                    BroadcastSnapshot();
            }
        }

        void OnApplicationPause(bool pauseStatus)
        {
            paused = pauseStatus;
        }

        void OnDisable()
        {
            UnbindController();
            if (ActiveInstance == this)
                ActiveInstance = null;
        }

        void OnDestroy()
        {
            UnbindController();
            if (ActiveInstance == this)
                ActiveInstance = null;
        }

        public void BindTo(HuluLarenP1 controller)
        {
            if (boundController == controller) return;
            UnbindController();
            targetController = controller;
            TryBindController();
            BroadcastSnapshot();
        }

        /// <summary>
        /// Mengatur waktu siklus secara deterministik (untuk pengujian &amp; capture screenshot).
        /// </summary>
        public RiverCycleSnapshot SetCycleTime(double absoluteTimeSeconds)
        {
            RiverCycleSnapshot snap = Model.SetTime(absoluteTimeSeconds);
            BroadcastSnapshot();
            return snap;
        }

        /// <summary>
        /// Memajukan siklus secara eksplisit tanpa bergantung pada Time.deltaTime.
        /// </summary>
        public RiverCycleSnapshot AdvanceCycle(double deltaSeconds)
        {
            RiverCycleSnapshot snap = Model.Advance(deltaSeconds);
            BroadcastSnapshot();
            return snap;
        }

        /// <summary>
        /// Reset siklus eksplisit untuk restart scene (tidak pernah dipanggil oleh respawn pemain).
        /// </summary>
        public RiverCycleSnapshot ResetCycle(double startTimeSeconds = 0.0)
        {
            RiverCycleSnapshot snap = Model.Reset(startTimeSeconds);
            BroadcastSnapshot();
            return snap;
        }

        /// <summary>
        /// Evaluasi hazard batu pada tick aktual setelah CharacterMotor.Step dan sebelum CrossingTracker.EvaluateGround.
        /// Island, Bridge, South, dan North selalu dikembalikan aman (false).
        /// </summary>
        public bool EvaluateSupportHazard(
            string surfaceName,
            Vector3 supportPoint,
            out Vector3 waterContactPoint,
            out string feedbackMessage)
        {
            waterContactPoint = supportPoint;
            feedbackMessage = string.Empty;

            if (!isActiveAndEnabled)
                return false;

            if (!string.Equals(surfaceName, "Stone", StringComparison.Ordinal))
                return false;

            StoneCycleState stoneState = Model.Current.GetStoneStateForZ(supportPoint.z);
            if (!stoneState.IsHazardous)
                return false;

            waterContactPoint = new Vector3(supportPoint.x, stoneState.WaterSurfaceY, supportPoint.z);
            feedbackMessage = FloodHazardFeedbackMessage;
            return true;
        }

        private void TryBindController()
        {
            if (boundController != null) return;
            HuluLarenP1 candidate = targetController != null
                ? targetController
                : FindFirstObjectByType<HuluLarenP1>();
            if (candidate == null) return;

            boundController = candidate;
            boundController.OnPreSimulationTick += HandlePreSimulationTick;
            boundController.SetSupportHazardEvaluator(EvaluateSupportHazard);
        }

        private void UnbindController()
        {
            if (boundController == null) return;
            boundController.OnPreSimulationTick -= HandlePreSimulationTick;
            boundController.ClearSupportHazardEvaluator(EvaluateSupportHazard);
            boundController = null;
        }

        private void HandlePreSimulationTick(float dt)
        {
            if (!isActiveAndEnabled || paused)
                return;

            if (autoAdvance && dt > 0f)
                Model.Advance(dt);

            BroadcastSnapshot();
        }

        private void BroadcastSnapshot()
        {
            OnSnapshotUpdated?.Invoke(Model.Current);
        }

        private void ParseCaptureCommandLine()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "-raveldisCaptureP2A1Screenshots", StringComparison.OrdinalIgnoreCase))
                    captureModeActive = true;
                else if (string.Equals(args[i], "-raveldisReportDir", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                    captureOutputDir = args[++i];
                else if (string.Equals(args[i], "-raveldisQuitOnDone", StringComparison.OrdinalIgnoreCase))
                    quitAfterCapture = true;
            }
            if (captureModeActive && string.IsNullOrWhiteSpace(captureOutputDir))
                captureOutputDir = Path.Combine(Application.persistentDataPath, "P2A1Evidence");
        }

        private IEnumerator CaptureP2A1EvidenceRoutine()
        {
            Directory.CreateDirectory(captureOutputDir);
            Application.runInBackground = true;
            autoAdvance = false;

            // Tunggu HuluLarenP1, Traveler preview, dan HuluLarenRiverDressing siap
            yield return new WaitForSeconds(0.55f);
            TryBindController();
            if (boundController == null || boundController.Player == null)
            {
                Debug.LogError("[RAVELDIS_P2A1_SS] HuluLarenP1 not ready for screenshot capture.");
                if (quitAfterCapture) Application.Quit(1);
                yield break;
            }

            boundController.LocationBanner?.HideImmediate();
            boundController.SetHUDMode(HUDMode.Player);

            // Sudut kamera konsisten untuk perbandingan Low / Telegraph / High pada Batu Selatan (0, 0, -3)
            Vector3 bankObservePos = new Vector3(-2.6f, 0.08f, -7.2f);
            const float compareYaw = 30f;
            const float comparePitch = 28f;
            const float compareDist = 4.6f;

            // SS-01: Low (t = 2.0s)
            yield return CaptureStaticPhaseShot("SS-01-low.png", 2.0, bankObservePos, compareYaw, comparePitch, compareDist);

            // SS-02: Telegraph Start (t = 6.2s)
            yield return CaptureStaticPhaseShot("SS-02-telegraph-start.png", 6.2, bankObservePos, compareYaw, comparePitch, compareDist);

            // SS-03: Telegraph Peak (t = 7.85s)
            yield return CaptureStaticPhaseShot("SS-03-telegraph-peak.png", 7.85, bankObservePos, compareYaw, comparePitch, compareDist);

            // SS-04: High (t = 9.5s — batu selatan tertutup buih/air tinggi)
            yield return CaptureStaticPhaseShot("SS-04-high.png", 9.5, bankObservePos, compareYaw, comparePitch, compareDist);

            // SS-05: North/South Offset (t = 7.4s -> South=Telegraph 7.4s, North=High 8.6s!)
            yield return CaptureStaticPhaseShot("SS-05-north-south-offset.png", 7.4, new Vector3(-3.8f, 0.08f, -7.6f), 26f, 34f, 6.8f);

            // SS-06: Standing Sweep — berdiri di Batu Selatan saat t=7.95s, lalu naik ke High (t=8.15s)
            boundController.Notifications?.ClearExpiredForRespawn();
            SetCycleTime(2.0);
            TeleportPlayer(new Vector3(-1.8f, 0.08f, -7.8f), 14f, 22f, 4.8f);
            yield return WaitFixedFrames(4); // Rekam lastSafePosition valid di tepi selatan
            SetCycleTime(7.90);
            TeleportPlayer(new Vector3(0f, 0.14f, -3.0f), 16f, 24f, 4.8f);
            yield return WaitFixedFrames(4); // Mendarat aman saat Telegraph akhir
            int fallsBeforeStanding = boundController.RiverFalls;
            SetCycleTime(8.25); // Transisi langsung ke High saat berdiri di batu
            yield return WaitFixedFrames(2);
            Debug.Log($"[RAVELDIS_P2A1_SS] SS-06 standingSweep fallsBefore={fallsBeforeStanding} fallsAfter={boundController.RiverFalls} pos={boundController.Player.transform.position:F2} stoneFlag={boundController.StoneFlag}");
            yield return CaptureSingle("SS-06-standing-sweep.png");

            // SS-07: Landing During High — jatuh turun ke Batu Selatan saat t=9.2s -> langsung tersapu pada tick mendarat
            boundController.Notifications?.ClearExpiredForRespawn();
            SetCycleTime(2.0);
            TeleportPlayer(new Vector3(2.2f, 0.08f, -7.8f), -16f, 22f, 4.8f);
            yield return WaitFixedFrames(4); // Rekam lastSafePosition di (+2.2, -7.8)
            SetCycleTime(9.2);
            TeleportPlayer(new Vector3(0f, 0.55f, -3.0f), -16f, 24f, 4.8f);
            int fallsBeforeLanding = boundController.RiverFalls;
            for (int f = 0; f < 30 && boundController.RiverFalls == fallsBeforeLanding; f++)
                yield return null;
            yield return WaitFixedFrames(2);
            Debug.Log($"[RAVELDIS_P2A1_SS] SS-07 landingDuringHigh fallsBefore={fallsBeforeLanding} fallsAfter={boundController.RiverFalls} pos={boundController.Player.transform.position:F2} stoneFlag={boundController.StoneFlag}");
            yield return CaptureSingle("SS-07-landing-during-high.png");

            // SS-08: Safe Island during High (t = 9.2s — tunggu toast 2.6s dari SS-07 selesai alami agar bukti tidak ambigu)
            SetCycleTime(9.2);
            TeleportPlayer(new Vector3(0f, 0.14f, 0.0f), 20f, 22f, 4.6f);
            yield return new WaitForSeconds(2.9f);
            yield return WaitFixedFrames(6);
            Debug.Log($"[RAVELDIS_P2A1_SS] SS-08 safeIsland pos={boundController.Player.transform.position:F2} surface={boundController.LastSupportSurface} falls={boundController.RiverFalls} activeNotifs={boundController.Notifications.Visible.Count}");
            yield return CaptureSingle("SS-08-safe-island.png");

            // SS-09: Safe Bridge during High (t = 9.2s — Jembatan Barat tetap aman tanpa toast tersisa)
            SetCycleTime(9.2);
            TeleportPlayer(new Vector3(-7.0f, 0.14f, 0.0f), 14f, 20f, 4.6f);
            yield return WaitFixedFrames(8);
            Debug.Log($"[RAVELDIS_P2A1_SS] SS-09 safeBridge pos={boundController.Player.transform.position:F2} surface={boundController.LastSupportSurface} falls={boundController.RiverFalls} activeNotifs={boundController.Notifications.Visible.Count}");
            yield return CaptureSingle("SS-09-safe-bridge.png");

            // SS-10: Respawn Recovery — karakter pulih Idle di lastSafePosition dinamis & siklus tidak direset (t tetap 9.2s+)
            double timeBeforeRespawnCheck = Model.WorldTime;
            SetCycleTime(9.4);
            TeleportPlayer(new Vector3(-2.4f, 0.08f, -7.6f), 150f, 12f, 3.0f);
            yield return WaitFixedFrames(4);
            TeleportPlayer(new Vector3(0f, 0.14f, -3.0f), 150f, 12f, 3.0f);
            yield return WaitFixedFrames(4);
            boundController.OrbitCamera?.SetOrientationForTest(155f, 12f, 3.1f);
            boundController.SnapCameraToPlayer();
            yield return WaitFixedFrames(6);
            Debug.Log($"[RAVELDIS_P2A1_SS] SS-10 respawnRecovery pos={boundController.Player.transform.position:F2} lastSafe={boundController.LastSafePosition:F2} timeBefore={timeBeforeRespawnCheck:F2} timeAfter={Model.WorldTime:F2}");
            yield return CaptureSingle("SS-10-respawn-recovery.png");

            Debug.Log("[RAVELDIS_P2A1_SS] CAPTURE_COMPLETE -> " + captureOutputDir);
            if (quitAfterCapture) Application.Quit(0);
        }

        private IEnumerator CaptureStaticPhaseShot(string fileName, double cycleTime, Vector3 playerPos, float yaw, float pitch, float dist)
        {
            SetCycleTime(cycleTime);
            TeleportPlayer(playerPos, yaw, pitch, dist);
            yield return WaitFixedFrames(6);
            StoneCycleState s = Model.Current.South;
            StoneCycleState n = Model.Current.North;
            Debug.Log($"[RAVELDIS_P2A1_SS] {fileName} | t={cycleTime:F2} | South={s.Phase}({s.LocalTime:F2}s,foam={s.FoamScaleMultiplier:F2}x,y={s.WaterSurfaceY:F3}) | North={n.Phase}({n.LocalTime:F2}s,foam={n.FoamScaleMultiplier:F2}x,y={n.WaterSurfaceY:F3})");
            yield return CaptureSingle(fileName);
        }

        private void TeleportPlayer(Vector3 pos, float yaw, float pitch, float dist)
        {
            var cc = boundController.Player;
            cc.enabled = false;
            cc.transform.position = pos;
            cc.enabled = true;
            Physics.SyncTransforms();
            boundController.OrbitCamera?.SetOrientationForTest(yaw, pitch, dist);
            boundController.SnapCameraToPlayer();
        }

        private IEnumerator CaptureSingle(string fileName)
        {
            yield return new WaitForEndOfFrame();
            string path = Path.Combine(captureOutputDir, fileName);
            ScreenCapture.CaptureScreenshot(path);
            yield return WaitFixedFrames(3);
            Debug.Log("[RAVELDIS_P2A1_SS] Captured: " + path);
        }

        private static IEnumerator WaitFixedFrames(int count)
        {
            for (int i = 0; i < count; i++)
                yield return null;
        }
    }
}
