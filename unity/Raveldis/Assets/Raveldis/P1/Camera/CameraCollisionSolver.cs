using UnityEngine;

namespace Raveldis.P1.Cam
{
    public readonly struct CameraCollisionResult
    {
        public readonly float SafeDistance;
        public readonly bool IsObstructed;
        public readonly float HitDistance;

        public CameraCollisionResult(float safeDistance, bool isObstructed, float hitDistance)
        {
            SafeDistance = safeDistance;
            IsObstructed = isObstructed;
            HitDistance = hitDistance;
        }
    }

    /// <summary>
    /// Menyelesaikan kolisi kamera berbasis SphereCast + pemeriksaan OverlapSphere (tanpa alokasi heap).
    /// Mengabaikan collider milik karakter sendiri, melindungi near clipping plane, dan mengizinkan jarak
    /// lebih dekat dari MinZoom saat dibutuhkan untuk mencegah clipping.
    /// </summary>
    public sealed class CameraCollisionSolver
    {
        private readonly RaycastHit[] hitBuffer = new RaycastHit[16];
        private readonly Collider[] overlapBuffer = new Collider[16];

        public CameraCollisionResult Resolve(
            Vector3 pivot,
            Vector3 backDirection,
            float desiredDistance,
            CameraSettings settings,
            Transform ignoredRoot)
        {
            float radius = Mathf.Max(0.05f, settings.CollisionRadius);
            float padding = Mathf.Max(0f, settings.CollisionPadding);
            float minDist = Mathf.Max(settings.NearClipPlane + 0.05f, settings.MinCollisionDistance);

            int hitCount = Physics.SphereCastNonAlloc(
                pivot,
                radius,
                backDirection,
                hitBuffer,
                desiredDistance,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);

            float closestHit = desiredDistance;
            bool obstructed = false;

            for (int i = 0; i < hitCount; i++)
            {
                var col = hitBuffer[i].collider;
                if (col == null || IsIgnored(col.transform, ignoredRoot))
                    continue;

                float d = hitBuffer[i].distance;
                // Jika jarak == 0 dan titik == 0, artinya SphereCast dimulai dalam keadaan overlap; tangani dengan fallback overlap.
                if (d <= 0.0001f && hitBuffer[i].point == Vector3.zero)
                {
                    obstructed = true;
                    closestHit = Mathf.Min(closestHit, minDist);
                    continue;
                }

                if (d < closestHit)
                {
                    closestHit = d;
                    obstructed = true;
                }
            }

            float safeDist = obstructed
                ? Mathf.Clamp(closestHit - padding, minDist, desiredDistance)
                : desiredDistance;

            // Pemeriksaan overlap di posisi kandidat untuk menangani sudut sempit, lorong, dan langit-langit rendah
            Vector3 candidate = pivot + backDirection * safeDist;
            if (HasBlockingOverlap(candidate, radius + padding * 0.5f, ignoredRoot))
            {
                obstructed = true;
                float low = minDist;
                float high = safeDist;
                float best = minDist;

                // Binary search 6 iterasi mencari jarak maksimum yang benar-benar bebas overlap
                for (int iter = 0; iter < 6; iter++)
                {
                    float mid = 0.5f * (low + high);
                    Vector3 probe = pivot + backDirection * mid;
                    if (HasBlockingOverlap(probe, radius, ignoredRoot))
                    {
                        high = mid;
                    }
                    else
                    {
                        best = mid;
                        low = mid;
                    }
                }

                safeDist = Mathf.Clamp(best - padding * 0.5f, minDist, desiredDistance);
            }

            return new CameraCollisionResult(safeDist, obstructed, obstructed ? closestHit : desiredDistance);
        }

        private bool HasBlockingOverlap(Vector3 point, float radius, Transform ignoredRoot)
        {
            int count = Physics.OverlapSphereNonAlloc(
                point,
                radius,
                overlapBuffer,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++)
            {
                var col = overlapBuffer[i];
                if (col == null || IsIgnored(col.transform, ignoredRoot))
                    continue;
                return true;
            }

            return false;
        }

        private static bool IsIgnored(Transform candidate, Transform ignoredRoot)
        {
            if (ignoredRoot == null || candidate == null)
                return false;
            return candidate == ignoredRoot || candidate.IsChildOf(ignoredRoot);
        }
    }
}
