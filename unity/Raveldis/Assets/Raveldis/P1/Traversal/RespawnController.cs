using Raveldis.P1.Character;
using Raveldis.P1.World;
using UnityEngine;

namespace Raveldis.P1.Traversal
{
    public enum FallCause
    {
        None,
        River,
        OutOfBounds
    }

    /// <summary>
    /// Hook generik zero-GC (tanpa referensi ke tipe P2A) agar modul eksternal dapat menandai
    /// permukaan pijakan solid tertentu sebagai berbahaya pada titik kontak aktual frame ini.
    /// </summary>
    public delegate bool SupportHazardEvaluator(
        string surfaceName,
        Vector3 supportPoint,
        out Vector3 waterContactPoint,
        out string feedbackMessage);

    /// <summary>
    /// Mendeteksi masuk ke zona sungai berbasis geometri aktual serta kondisi out-of-bounds secara terpisah,
    /// melacak lastSafePosition dinamis pada permukaan valid, dan memulihkan karakter tanpa respawn loop.
    /// </summary>
    public sealed class RespawnController
    {
        private readonly MovementSettings settings;
        private readonly Bounds riverZoneBounds;
        private readonly Bounds playableBounds;
        private readonly Collider[] clearanceBuffer = new Collider[16];
        private SupportHazardEvaluator supportHazardEvaluator;

        private Vector3 lastSafePosition;
        private bool hasValidSafePosition;
        private bool lastSafeSideIsNorth;
        private float lastRespawnTime = -10f;
        private Vector3 lastRespawnTarget;
        private int consecutiveRapidFalls;
        private int lastRespawnFrame = -1;

        public int Falls { get; private set; }
        public int RiverFalls { get; private set; }
        public int OutOfBoundsFalls { get; private set; }
        public FallCause LastFallCause { get; private set; } = FallCause.None;
        public string LastHazardFeedbackMessage { get; private set; } = string.Empty;
        public Vector3 LastWaterContactPoint { get; private set; }
        public bool HasCustomWaterContactPoint { get; private set; }
        public Vector3 LastSafePosition => lastSafePosition;
        public bool HasValidSafePosition => hasValidSafePosition;

        public void SetSupportHazardEvaluator(SupportHazardEvaluator evaluator)
        {
            supportHazardEvaluator = evaluator;
        }

        public void ClearSupportHazardEvaluator(SupportHazardEvaluator evaluator)
        {
            if (supportHazardEvaluator == evaluator)
                supportHazardEvaluator = null;
        }

        public RespawnController(MovementSettings settings, Bounds? riverBounds = null, Bounds? worldPlayableBounds = null)
        {
            this.settings = settings;
            riverZoneBounds = riverBounds ?? new Bounds(
                new Vector3(0f, -1.59f, 0f),
                new Vector3(GrayboxWorld.PlayableHalfWidthX * 2f, 2.82f, GrayboxWorld.RiverHalfLengthZ * 2f));
            playableBounds = worldPlayableBounds ?? new Bounds(
                new Vector3(0f, 1.0f, 0f),
                new Vector3(GrayboxWorld.PlayableHalfWidthX * 2f, 10.0f, GrayboxWorld.PlayableHalfLengthZ * 2f));
            ResetSafePosition(settings.SouthSpawn, false);
        }

        public void ResetSafePosition(Vector3 position, bool isNorth)
        {
            lastSafePosition = position;
            lastSafeSideIsNorth = isNorth;
            hasValidSafePosition = IsWithinSafeBankArea(position);
        }

        public void InvalidateSafePosition()
        {
            hasValidSafePosition = false;
            lastSafePosition = Vector3.zero;
        }

        public void SetSafePositionForTest(Vector3 position, bool isNorth)
        {
            lastSafePosition = position;
            lastSafeSideIsNorth = isNorth;
            hasValidSafePosition = true;
        }

        public void TryUpdateSafePosition(CharacterMotor motor, CrossingTracker tracker)
        {
            if (motor == null || tracker == null) return;
            if (!motor.IsGrounded || motor.VerticalVelocity > 0.05f) return;

            string surface = tracker.LastSupportSurface;
            if (surface != "South" && surface != "North")
                return;

            if (tracker.LastSupportNormalY < settings.MinSupportNormalY)
                return;

            Vector3 pos = motor.Position;
            if (!IsWithinSafeBankArea(pos))
                return;

            if (IsInRiverHorizontalFootprint(pos))
                return;

            // Pastikan tanah di sekitar titik aman benar-benar padat & datar (bukan tepi jurang/celah)
            Vector3 candidate = new Vector3(pos.x, tracker.LastSupportPoint.y + 0.08f, pos.z);
            if (!HasSolidSafeGroundAndClearance(candidate, motor.Controller.transform))
                return;

            lastSafePosition = candidate;
            lastSafeSideIsNorth = surface == "North";
            hasValidSafePosition = true;
        }

        public bool CheckAndHandleFall(CharacterMotor motor, CrossingTracker tracker, System.Action resetInput)
        {
            return CheckAndHandleFall(motor, tracker, resetInput, out _);
        }

        public bool CheckAndHandleFall(CharacterMotor motor, CrossingTracker tracker, System.Action resetInput, out FallCause cause)
        {
            cause = FallCause.None;
            if (motor == null || tracker == null) return false;

            // Cegah multiple-trigger pada frame yang sama
            if (lastRespawnFrame == Time.frameCount)
                return false;

            cause = EvaluateFallCause(motor, tracker);
            if (cause == FallCause.None)
                return false;

            Falls++;
            LastFallCause = cause;
            if (cause == FallCause.River) RiverFalls++;
            else OutOfBoundsFalls++;

            // Deteksi respawn loop: jika jatuh berulang terlalu cepat dari titik yang sama, paksa fallback ke spawn awal
            float now = Time.time;
            if (now - lastRespawnTime < 0.45f && Vector3.Distance(lastSafePosition, lastRespawnTarget) < 0.5f)
            {
                consecutiveRapidFalls++;
                if (consecutiveRapidFalls >= 2)
                    InvalidateSafePosition();
            }
            else
            {
                consecutiveRapidFalls = 0;
            }

            Vector3 respawnPos = ResolveRespawnPosition(tracker, motor.Controller != null ? motor.Controller.transform : null);
            lastRespawnTime = now;
            lastRespawnTarget = respawnPos;
            lastRespawnFrame = Time.frameCount;

            motor.TeleportAndResetVelocity(respawnPos);
            Physics.SyncTransforms();
            resetInput?.Invoke();

            if (cause == FallCause.River)
            {
                tracker.ClearTrace("Terjatuh. Bukti perjalanan ini terputus.");
            }
            else
            {
                bool hadPartial = tracker.HasActiveAttempt;
                if (hadPartial)
                    tracker.ClearTrace("Keluar batas wilayah. Kembali ke posisi aman.");
            }
            tracker.NotifyTeleportOrRespawn(respawnPos, clearActiveAttempt: true);
            return true;
        }

        public FallCause EvaluateFallCause(CharacterMotor motor, CrossingTracker tracker)
        {
            HasCustomWaterContactPoint = false;
            LastHazardFeedbackMessage = string.Empty;

            Vector3 pos = motor.Position;

            // Evaluasi pijakan AKTUAL frame ini (bukan LastSupportSurface frame sebelumnya)
            // agar standing-during-rise maupun landing-during-High terdeteksi pada tick yang sama
            // sebelum CrossingTracker memutasi bukti.
            if (motor.IsGrounded && motor.VerticalVelocity <= 0.05f)
            {
                if (TryProbeLiveSupport(pos, out string liveSurface, out Vector3 livePoint))
                {
                    // Island, Bridge, dan RopeRoute selalu aman dari hazard batu/air selama karakter benar-benar ditopang dek
                    if (liveSurface == "Island" || liveSurface == "Bridge" || liveSurface == "RopeRoute")
                        return FallCause.None;

                    if (supportHazardEvaluator != null
                        && supportHazardEvaluator(liveSurface, livePoint, out Vector3 waterContact, out string hazardMsg))
                    {
                        HasCustomWaterContactPoint = true;
                        LastWaterContactPoint = waterContact;
                        LastHazardFeedbackMessage = hazardMsg ?? string.Empty;
                        return FallCause.River;
                    }

                    if (liveSurface == "Stone" || liveSurface == "South" || liveSurface == "North")
                        return FallCause.None;
                }
            }

            // 1. Deteksi zona sungai berdasarkan volume geometri aktual kanal sungai (bukan ambang Y global semata)
            if (IsInRiverZone(pos))
            {
                // Tambahan proteksi jembatan: jika posisi tepat di atas dek jembatan, jangan pernah false positive
                if (IsOnOrAboveBridgeDeck(pos))
                    return FallCause.None;
                return FallCause.River;
            }

            // 2. Deteksi Out-of-Bounds (jatuh di luar zona sungai / ke void di bawah peta)
            if (pos.y < settings.FallThresholdY)
                return FallCause.OutOfBounds;

            return FallCause.None;
        }

        private bool TryProbeLiveSupport(Vector3 playerPosition, out string surfaceName, out Vector3 supportPoint)
        {
            surfaceName = string.Empty;
            supportPoint = playerPosition;
            if (!Physics.Raycast(playerPosition + Vector3.up * 0.25f, Vector3.down, out RaycastHit hit, 0.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return false;
            if (hit.normal.y < settings.MinSupportNormalY || hit.collider == null)
                return false;

            surfaceName = hit.collider.name;
            supportPoint = hit.point;
            return true;
        }

        public bool IsInRiverZone(Vector3 pos)
        {
            return IsInRiverHorizontalFootprint(pos) && pos.y <= settings.RiverFallThresholdY;
        }

        public bool IsInRiverHorizontalFootprint(Vector3 pos)
        {
            return pos.x >= riverZoneBounds.min.x && pos.x <= riverZoneBounds.max.x
                && pos.z >= riverZoneBounds.min.z && pos.z <= riverZoneBounds.max.z;
        }

        private static bool IsOnOrAboveBridgeDeck(Vector3 pos)
        {
            // GrayboxWorld Bridge: center (-7, 0, 0), size (2.6, 0.12, 10.4) -> X [-8.3, -5.7], Z [-5.2, 5.2], Y_top = 0.06
            return pos.x >= -8.35f && pos.x <= -5.65f
                && pos.z >= -5.25f && pos.z <= 5.25f
                && pos.y >= -0.08f;
        }

        private bool IsWithinSafeBankArea(Vector3 pos)
        {
            if (float.IsNaN(pos.x) || float.IsNaN(pos.y) || float.IsNaN(pos.z))
                return false;
            if (float.IsInfinity(pos.x) || float.IsInfinity(pos.y) || float.IsInfinity(pos.z))
                return false;
            if (pos.y < -0.10f || pos.y > 2.5f)
                return false;
            if (Mathf.Abs(pos.x) > settings.SafePerimeterMaxX)
                return false;
            if (Mathf.Abs(pos.z) > settings.SafePerimeterMaxZ)
                return false;
            // Jauh dari tepi jurang sungai (+/-5.0m) agar tidak pernah respawn tepat di pinggir air
            if (Mathf.Abs(pos.z) < settings.SafeRiverEdgeZ)
                return false;
            return true;
        }

        private Vector3 ResolveRespawnPosition(CrossingTracker tracker, Transform ignoredPlayerRoot)
        {
            if (hasValidSafePosition
                && lastSafeSideIsNorth == tracker.IsNorth
                && IsWithinSafeBankArea(lastSafePosition)
                && !IsInRiverHorizontalFootprint(lastSafePosition)
                && HasSolidSafeGroundAndClearance(lastSafePosition, ignoredPlayerRoot))
            {
                return lastSafePosition;
            }

            Vector3 fallback = tracker.IsNorth ? settings.NorthSpawn : settings.SouthSpawn;
            lastSafePosition = fallback;
            lastSafeSideIsNorth = tracker.IsNorth;
            hasValidSafePosition = true;
            return fallback;
        }

        private bool HasSolidSafeGroundAndClearance(Vector3 candidate, Transform ignoredPlayerRoot)
        {
            // Cek tanah padat tepat di bawah titik kandidat + 2 titik pengaman ke arah sungai/pinggir
            if (!ProbeMainlandGround(candidate, out RaycastHit centerHit))
                return false;

            float riverDir = candidate.z < 0f ? 0.35f : -0.35f;
            if (!ProbeMainlandGround(candidate + new Vector3(0f, 0f, riverDir), out _))
                return false;

            // Cek ruang kosong kapsul karakter agar tidak respawn di dalam kincir/gerobak/pagar
            float r = Mathf.Max(0.15f, settings.CharacterRadius * 0.85f);
            Vector3 p0 = new Vector3(candidate.x, centerHit.point.y + r + 0.12f, candidate.z);
            Vector3 p1 = new Vector3(candidate.x, centerHit.point.y + Mathf.Max(r + 0.25f, settings.CharacterHeight - r), candidate.z);
            int overlapCount = Physics.OverlapCapsuleNonAlloc(p0, p1, r, clearanceBuffer, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < overlapCount; i++)
            {
                Collider col = clearanceBuffer[i];
                if (col == null) continue;
                if (ignoredPlayerRoot != null && (col.transform == ignoredPlayerRoot || col.transform.IsChildOf(ignoredPlayerRoot)))
                    continue;
                if (col.name == "South" || col.name == "North")
                    continue;
                return false;
            }
            return true;
        }

        private bool ProbeMainlandGround(Vector3 pos, out RaycastHit hit)
        {
            if (!Physics.Raycast(pos + Vector3.up * 0.5f, Vector3.down, out hit, 1.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return false;
            if (hit.normal.y < settings.MinSupportNormalY)
                return false;
            return hit.collider != null && (hit.collider.name == "South" || hit.collider.name == "North");
        }
    }
}
