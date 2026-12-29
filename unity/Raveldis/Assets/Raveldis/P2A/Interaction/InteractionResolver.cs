using System;
using UnityEngine;

namespace Raveldis.P2A.Interaction
{
    /// <summary>
    /// Resolver target interaksi deterministik P2A.2 (zero LINQ, zero sorting, zero closure, zero per-frame alloc).
    /// Menerapkan scoring jarak + arah kamera/tubuh, tie-breaker TargetId, hysteresis enter/exit,
    /// dwell time minimum, keunggulan skor perpindahan, dan cooldown interaksi dengan waktu terinjeksi.
    /// </summary>
    public sealed class InteractionResolver
    {
        public const float DefaultEnterRadius = 2.20f;
        public const float DefaultExitRadius = 2.55f;
        public const float MaxVerticalDelta = 1.80f;
        public const float MinViewDot = 0.26f;
        public const float DistanceWeight = 0.65f;
        public const float ViewWeight = 0.35f;
        public const float SwitchScoreAdvantage = 0.12f;
        public const float MinDwellTimeSeconds = 0.15f;
        public const float InteractionCooldownSeconds = 0.35f;
        public const float MaxPriorityBias = 0.25f;

        private const float ScoreTieEpsilon = 1e-5f;

        private readonly InteractableRegistry registry;
        private readonly LineOfSightPredicate lineOfSightPredicate;

        private IInteractableTarget activeTarget;
        private double activeTargetAcquiredTime = double.NegativeInfinity;
        private double lastExecuteTime = double.NegativeInfinity;
        private float activeTargetScore;
        private float activeTargetDistance;

        public InteractableRegistry Registry => registry;
        public IInteractableTarget ActiveTarget => activeTarget;
        public bool HasActiveTarget => activeTarget != null;
        public double ActiveTargetAcquiredTime => activeTargetAcquiredTime;
        public double LastExecuteTime => lastExecuteTime;

        public InteractionResolver(
            InteractableRegistry registry,
            LineOfSightPredicate lineOfSightPredicate = null)
        {
            this.registry = registry ?? new InteractableRegistry();
            this.lineOfSightPredicate = lineOfSightPredicate;
        }

        public bool IsOnCooldown(double timeSeconds)
        {
            if (double.IsNegativeInfinity(lastExecuteTime))
                return false;

            double elapsed = timeSeconds - lastExecuteTime;
            return elapsed >= 0.0 && elapsed < InteractionCooldownSeconds;
        }

        public void ClearActiveTarget()
        {
            activeTarget = null;
            activeTargetAcquiredTime = double.NegativeInfinity;
            activeTargetScore = 0f;
            activeTargetDistance = 0f;
        }

        public void ResetCooldown()
        {
            lastExecuteTime = double.NegativeInfinity;
        }

        public void ClearAll()
        {
            ClearActiveTarget();
            ResetCooldown();
        }

        public InteractionResolution Resolve(in InteractionContext context)
        {
            if (!context.CanPerformInteraction)
            {
                ClearActiveTarget();
                return InteractionResolution.None;
            }

            Vector2 camFwd = NormalizeHorizontal(context.CameraForward);
            Vector2 bodyFwd = NormalizeHorizontal(context.PlayerForward);

            bool activeValid = false;
            float currentActiveScore = float.NegativeInfinity;
            float currentActiveDistance = 0f;

            if (activeTarget != null)
            {
                if (registry.Contains(activeTarget) &&
                    TryEvaluateTarget(
                        activeTarget,
                        in context,
                        camFwd,
                        bodyFwd,
                        useExitRadius: true,
                        out currentActiveDistance,
                        out currentActiveScore))
                {
                    activeValid = true;
                }
                else
                {
                    // Lepaskan target invalid, nonaktif, keluar hysteresis, atau terhalang pada frame yang sama.
                    ClearActiveTarget();
                }
            }

            IInteractableTarget bestCandidate = null;
            float bestScore = float.NegativeInfinity;
            float bestDistance = 0f;

            int count = registry.Count;
            for (int i = 0; i < count; i++)
            {
                IInteractableTarget candidate = registry.GetAt(i);
                if (candidate == null || ReferenceEquals(candidate, activeTarget))
                    continue;

                if (!TryEvaluateTarget(
                    candidate,
                    in context,
                    camFwd,
                    bodyFwd,
                    useExitRadius: false,
                    out float dist,
                    out float score))
                {
                    continue;
                }

                if (bestCandidate == null || IsBetterCandidate(candidate, score, bestCandidate, bestScore))
                {
                    bestCandidate = candidate;
                    bestScore = score;
                    bestDistance = dist;
                }
            }

            if (!activeValid)
            {
                if (bestCandidate != null)
                {
                    activeTarget = bestCandidate;
                    activeTargetAcquiredTime = context.TimeSeconds;
                    activeTargetScore = bestScore;
                    activeTargetDistance = bestDistance;
                }
            }
            else
            {
                activeTargetScore = currentActiveScore;
                activeTargetDistance = currentActiveDistance;

                if (bestCandidate != null)
                {
                    double dwellElapsed = context.TimeSeconds - activeTargetAcquiredTime;
                    bool dwellSatisfied = dwellElapsed >= MinDwellTimeSeconds;
                    bool advantageSatisfied = (bestScore - currentActiveScore) >= SwitchScoreAdvantage;

                    if (dwellSatisfied && advantageSatisfied)
                    {
                        activeTarget = bestCandidate;
                        activeTargetAcquiredTime = context.TimeSeconds;
                        activeTargetScore = bestScore;
                        activeTargetDistance = bestDistance;
                    }
                }
            }

            if (activeTarget == null)
                return InteractionResolution.None;

            return new InteractionResolution(
                activeTarget,
                activeTargetDistance,
                activeTargetScore,
                activeTarget.GetVerbLabel(in context),
                activeTarget.GetTargetLabel(in context));
        }

        public bool TryExecuteActive(in InteractionContext context, bool interactPressed)
        {
            if (!interactPressed || activeTarget == null)
                return false;

            return TryExecuteActive(in context, interactPressed: true, expectedTargetId: activeTarget.TargetId);
        }

        /// <summary>
        /// Mengeksekusi target aktif hanya apabila identitas target identik dengan target yang
        /// telah ditampilkan pada frame sebelumnya (expectedTargetId / lastDisplayedTargetId).
        /// Menolak eksekusi jika target berubah, hilang, terhalang, atau belum pernah ditampilkan.
        /// </summary>
        public bool TryExecuteActive(
            in InteractionContext context,
            bool interactPressed,
            string expectedTargetId)
        {
            if (!interactPressed || !context.CanPerformInteraction || activeTarget == null)
                return false;

            if (string.IsNullOrEmpty(expectedTargetId) ||
                !string.Equals(activeTarget.TargetId, expectedTargetId, StringComparison.Ordinal))
            {
                return false;
            }

            if (IsOnCooldown(context.TimeSeconds))
                return false;

            if (!InteractableRegistry.IsTargetAlive(activeTarget) ||
                !registry.Contains(activeTarget) ||
                !activeTarget.IsEnabled ||
                !activeTarget.CanInteract(in context))
            {
                ClearActiveTarget();
                return false;
            }

            Vector2 camFwd = NormalizeHorizontal(context.CameraForward);
            Vector2 bodyFwd = NormalizeHorizontal(context.PlayerForward);
            if (!TryEvaluateTarget(
                activeTarget,
                in context,
                camFwd,
                bodyFwd,
                useExitRadius: true,
                out _,
                out _))
            {
                ClearActiveTarget();
                return false;
            }

            lastExecuteTime = context.TimeSeconds;
            activeTarget.Execute(in context);
            return true;
        }

        public static float ClampPriorityBias(float rawBias)
        {
            if (float.IsNaN(rawBias) || float.IsInfinity(rawBias))
                return 0f;
            return Mathf.Clamp(rawBias, -MaxPriorityBias, MaxPriorityBias);
        }

        public static float ComputeScore(float distance, float exitRadius, float maxViewDot, float priorityBias)
        {
            float safeExit = exitRadius > 0.001f ? exitRadius : DefaultExitRadius;
            float clampedBias = ClampPriorityBias(priorityBias);
            return DistanceWeight * (1f - distance / safeExit) + ViewWeight * maxViewDot + clampedBias;
        }

        private bool TryEvaluateTarget(
            IInteractableTarget target,
            in InteractionContext context,
            Vector2 camFwd,
            Vector2 bodyFwd,
            bool useExitRadius,
            out float distance,
            out float score)
        {
            distance = 0f;
            score = float.NegativeInfinity;

            if (!InteractableRegistry.IsTargetAlive(target))
                return false;

            if (!target.IsEnabled)
                return false;

            if (!target.CanInteract(in context))
                return false;

            Vector3 point = target.InteractionPoint;
            float verticalDelta = Mathf.Abs(point.y - context.PlayerPosition.y);
            if (verticalDelta > MaxVerticalDelta)
                return false;

            float enterRadius = target.EnterRadius > 0f ? target.EnterRadius : DefaultEnterRadius;
            float exitRadius = target.ExitRadius > 0f ? target.ExitRadius : DefaultExitRadius;
            if (exitRadius < enterRadius)
                exitRadius = enterRadius;

            float allowedRadius = useExitRadius ? exitRadius : enterRadius;
            float dx = point.x - context.PlayerPosition.x;
            float dz = point.z - context.PlayerPosition.z;
            float horizDistSq = dx * dx + dz * dz;
            if (horizDistSq > allowedRadius * allowedRadius)
                return false;

            distance = Mathf.Sqrt(horizDistSq);

            float maxViewDot = ComputeMaxHorizontalViewDot(camFwd, bodyFwd, dx, dz, distance);
            if (maxViewDot < MinViewDot)
                return false;

            if (lineOfSightPredicate != null && !lineOfSightPredicate(in context, target))
                return false;

            score = ComputeScore(distance, exitRadius, maxViewDot, target.PriorityBias);
            return true;
        }

        private static bool IsBetterCandidate(
            IInteractableTarget candidate,
            float candidateScore,
            IInteractableTarget currentBest,
            float currentBestScore)
        {
            float diff = candidateScore - currentBestScore;
            if (diff > ScoreTieEpsilon)
                return true;
            if (diff < -ScoreTieEpsilon)
                return false;

            // Tie-breaker deterministik berdasarkan urutan leksikografis TargetId.
            return string.CompareOrdinal(candidate.TargetId, currentBest.TargetId) < 0;
        }

        private static Vector2 NormalizeHorizontal(Vector3 forward)
        {
            float sqr = forward.x * forward.x + forward.z * forward.z;
            if (sqr <= 1e-8f)
                return Vector2.zero;
            float inv = 1f / Mathf.Sqrt(sqr);
            return new Vector2(forward.x * inv, forward.z * inv);
        }

        private static float ComputeMaxHorizontalViewDot(
            Vector2 camFwd,
            Vector2 bodyFwd,
            float dx,
            float dz,
            float horizDist)
        {
            if (horizDist <= 1e-5f)
                return 1f;

            float invDist = 1f / horizDist;
            float dirX = dx * invDist;
            float dirZ = dz * invDist;

            bool hasCam = camFwd.sqrMagnitude > 0.5f;
            bool hasBody = bodyFwd.sqrMagnitude > 0.5f;
            if (!hasCam && !hasBody)
                return 1f;

            float bestDot = -1f;
            if (hasCam)
            {
                float d = camFwd.x * dirX + camFwd.y * dirZ;
                if (d > bestDot) bestDot = d;
            }
            if (hasBody)
            {
                float d = bodyFwd.x * dirX + bodyFwd.y * dirZ;
                if (d > bestDot) bestDot = d;
            }

            return bestDot;
        }
    }
}
