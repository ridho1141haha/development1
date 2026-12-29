using UnityEngine;

namespace Raveldis.P2A.Interaction
{
    /// <summary>
    /// Adapter Line-of-Sight berbasis Physics.RaycastNonAlloc yang terpisah dari InteractionResolver.
    /// Menggunakan buffer awal pra-alokasi RaycastHit[8] dengan cadangan lebih besar, serta penolakan
    /// konservatif apabila buffer tetap penuh agar objek di balik penghalang tidak lolos secara keliru.
    /// </summary>
    public sealed class InteractionLineOfSight
    {
        public const float DefaultEyeHeight = 1.35f;
        public const int InitialBufferCapacity = 8;
        public const int FallbackBufferCapacity = 32;
        public const float MinRayDistance = 0.001f;

        private readonly RaycastHit[] primaryBuffer;
        private readonly RaycastHit[] fallbackBuffer;
        private readonly int layerMask;
        private readonly float eyeHeight;

        // Cache validasi TargetRoot pra-alokasi agar hot-path LOS tidak memanggil Transform.name / GetComponent setiap frame (0 B alloc).
        public const int RootValidationCacheCapacity = InteractableRegistry.DefaultCapacity;
        private readonly Transform[] validatedRootKeys = new Transform[RootValidationCacheCapacity];
        private readonly bool[] validatedRootAllowed = new bool[RootValidationCacheCapacity];
        private int validatedRootCacheCount;
        private int validatedRootNextOverwrite;

        public bool LastQueryUsedFallback { get; private set; }
        public bool LastQueryRejectedBySaturation { get; private set; }
        public int PrimaryBufferCapacity => primaryBuffer.Length;
        public int FallbackBufferCapacityActual => fallbackBuffer != null ? fallbackBuffer.Length : 0;
        public int ValidatedRootCacheCount => validatedRootCacheCount;

        public void ClearRootValidationCache()
        {
            for (int i = 0; i < validatedRootKeys.Length; i++)
            {
                validatedRootKeys[i] = null;
                validatedRootAllowed[i] = false;
            }
            validatedRootCacheCount = 0;
            validatedRootNextOverwrite = 0;
        }

        public InteractionLineOfSight(
            int primaryCapacity = InitialBufferCapacity,
            int fallbackCapacity = FallbackBufferCapacity,
            int layerMask = Physics.DefaultRaycastLayers,
            float eyeHeight = DefaultEyeHeight)
        {
            int safePrimary = primaryCapacity > 0 ? primaryCapacity : InitialBufferCapacity;
            primaryBuffer = new RaycastHit[safePrimary];
            fallbackBuffer = fallbackCapacity > safePrimary ? new RaycastHit[fallbackCapacity] : null;
            this.layerMask = layerMask;
            this.eyeHeight = eyeHeight >= 0f ? eyeHeight : DefaultEyeHeight;
        }

        public bool HasLineOfSight(in InteractionContext context, IInteractableTarget target)
        {
            LastQueryUsedFallback = false;
            LastQueryRejectedBySaturation = false;

            if (!InteractableRegistry.IsTargetAlive(target) || !target.IsEnabled)
                return false;

            Vector3 origin = context.PlayerPosition + new Vector3(0f, eyeHeight, 0f);
            Vector3 toTarget = target.InteractionPoint - origin;
            float distance = toTarget.magnitude;
            if (distance <= MinRayDistance)
                return true;

            Vector3 direction = toTarget / distance;
            Collider targetCollider = target.TargetCollider;
            Transform targetRoot = ResolveValidatedTargetRootCached(target.TargetRoot);

            int hitCount = Physics.RaycastNonAlloc(
                origin,
                direction,
                primaryBuffer,
                distance,
                layerMask,
                QueryTriggerInteraction.Ignore);

            if (hitCount < primaryBuffer.Length)
            {
                return EvaluateHitsInternal(primaryBuffer, hitCount, context.PlayerRoot, targetCollider, targetRoot);
            }

            // Buffer primer penuh: hindari menganggap hasil terpotong sebagai LOS bersih.
            if (fallbackBuffer != null)
            {
                LastQueryUsedFallback = true;
                int fallbackHitCount = Physics.RaycastNonAlloc(
                    origin,
                    direction,
                    fallbackBuffer,
                    distance,
                    layerMask,
                    QueryTriggerInteraction.Ignore);

                if (fallbackHitCount >= fallbackBuffer.Length)
                {
                    LastQueryRejectedBySaturation = true;
                    return false;
                }

                return EvaluateHitsInternal(fallbackBuffer, fallbackHitCount, context.PlayerRoot, targetCollider, targetRoot);
            }

            LastQueryRejectedBySaturation = true;
            return false;
        }

        private Transform ResolveValidatedTargetRootCached(Transform targetRoot)
        {
            // Tolak null maupun UnityEngine.Object yang sudah dihancurkan
            if (targetRoot == null)
                return null;

            int freeDestroyedSlot = -1;
            for (int i = 0; i < validatedRootCacheCount; i++)
            {
                Transform cached = validatedRootKeys[i];
                if (cached == null)
                {
                    if (freeDestroyedSlot < 0)
                        freeDestroyedSlot = i;
                    validatedRootKeys[i] = null;
                    validatedRootAllowed[i] = false;
                    continue;
                }

                if (ReferenceEquals(cached, targetRoot))
                    return validatedRootAllowed[i] ? targetRoot : null;
            }

            bool allowed = !IsEnvironmentContainerRoot(targetRoot);
            int slot;
            if (freeDestroyedSlot >= 0)
            {
                slot = freeDestroyedSlot;
            }
            else if (validatedRootCacheCount < RootValidationCacheCapacity)
            {
                slot = validatedRootCacheCount++;
            }
            else
            {
                slot = validatedRootNextOverwrite++ % RootValidationCacheCapacity;
            }

            validatedRootKeys[slot] = targetRoot;
            validatedRootAllowed[slot] = allowed;
            return allowed ? targetRoot : null;
        }

        /// <summary>
        /// Evaluasi daftar hit raycast tanpa mengasumsikan urutan jarak dari Physics.RaycastNonAlloc.
        /// Mengabaikan seluruh collider milik hierarchy pemain dan memeriksa apakah hit terdekat adalah target.
        /// </summary>
        public static bool EvaluateHits(
            RaycastHit[] hits,
            int hitCount,
            Transform playerRoot,
            Collider targetCollider)
        {
            return EvaluateHitsInternal(hits, hitCount, playerRoot, targetCollider, validatedTargetRoot: null);
        }

        /// <summary>
        /// Evaluasi daftar hit raycast dengan dukungan TargetRoot khusus prop untuk sibling/child collider.
        /// TargetRoot yang merupakan container lingkungan ditolak secara otomatis.
        /// </summary>
        public static bool EvaluateHits(
            RaycastHit[] hits,
            int hitCount,
            Transform playerRoot,
            Collider targetCollider,
            Transform targetRoot)
        {
            Transform safeTargetRoot = ResolveValidatedTargetRoot(targetRoot);
            return EvaluateHitsInternal(hits, hitCount, playerRoot, targetCollider, safeTargetRoot);
        }

        private static bool EvaluateHitsInternal(
            RaycastHit[] hits,
            int hitCount,
            Transform playerRoot,
            Collider targetCollider,
            Transform validatedTargetRoot)
        {
            if (hits == null || hitCount <= 0)
                return true;

            int clampedCount = hitCount < hits.Length ? hitCount : hits.Length;
            float nearestDistance = float.PositiveInfinity;
            Collider nearestCollider = null;

            for (int i = 0; i < clampedCount; i++)
            {
                Collider col = hits[i].collider;
                if (col == null)
                    continue;

                if (IsSelfCollider(col, playerRoot))
                    continue;

                float hitDist = hits[i].distance;
                if (hitDist < nearestDistance)
                {
                    nearestDistance = hitDist;
                    nearestCollider = col;
                }
            }

            if (nearestCollider == null)
                return true;

            return IsTargetColliderValidated(nearestCollider, targetCollider, validatedTargetRoot);
        }

        public static bool IsSelfCollider(Collider candidate, Transform playerRoot)
        {
            if (candidate == null || playerRoot == null)
                return false;

            Transform current = candidate.transform;
            while (current != null)
            {
                if (ReferenceEquals(current, playerRoot))
                    return true;
                current = current.parent;
            }

            return false;
        }

        public static bool IsTargetCollider(Collider hitCollider, Collider targetCollider)
        {
            return IsTargetColliderValidated(hitCollider, targetCollider, validatedTargetRoot: null);
        }

        public static bool IsTargetCollider(Collider hitCollider, Collider targetCollider, Transform targetRoot)
        {
            Transform safeTargetRoot = ResolveValidatedTargetRoot(targetRoot);
            return IsTargetColliderValidated(hitCollider, targetCollider, safeTargetRoot);
        }

        private static bool IsTargetColliderValidated(Collider hitCollider, Collider targetCollider, Transform validatedTargetRoot)
        {
            if (hitCollider == null)
                return false;

            if (targetCollider != null)
            {
                if (ReferenceEquals(hitCollider, targetCollider))
                    return true;

                Transform targetTransform = targetCollider.transform;
                Transform current = hitCollider.transform;
                while (current != null)
                {
                    if (ReferenceEquals(current, targetTransform))
                        return true;
                    current = current.parent;
                }
            }

            if (validatedTargetRoot != null)
            {
                Transform current = hitCollider.transform;
                while (current != null)
                {
                    if (ReferenceEquals(current, validatedTargetRoot))
                        return true;
                    current = current.parent;
                }
            }

            return false;
        }

        /// <summary>
        /// Menolak root container lingkungan/scene agar sibling collider hanya diterima pada root khusus prop.
        /// Zero heap allocation (OrdinalIgnoreCase prefix/substring check tanpa LINQ/regex).
        /// </summary>
        public static bool IsEnvironmentContainerRoot(Transform root)
        {
            if (root == null)
                return true;

            if (root.GetComponent<HuluLarenP1>() != null)
                return true;

            string name = root.name;
            if (string.IsNullOrEmpty(name))
                return false;

            return name.StartsWith("ENV_", System.StringComparison.OrdinalIgnoreCase) ||
                   name.StartsWith("P12_", System.StringComparison.OrdinalIgnoreCase) ||
                   name.StartsWith("HuluLaren", System.StringComparison.OrdinalIgnoreCase) ||
                   name.StartsWith("WorldBound", System.StringComparison.OrdinalIgnoreCase) ||
                   name.StartsWith("CombinedStatic", System.StringComparison.OrdinalIgnoreCase) ||
                   name.Equals("Environment", System.StringComparison.OrdinalIgnoreCase) ||
                   name.Equals("EnvironmentRoot", System.StringComparison.OrdinalIgnoreCase) ||
                   name.Equals("SceneRoot", System.StringComparison.OrdinalIgnoreCase) ||
                   name.Equals("PropsRoot", System.StringComparison.OrdinalIgnoreCase) ||
                   name.Equals("RuralProps", System.StringComparison.OrdinalIgnoreCase) ||
                   name.Equals("Architecture", System.StringComparison.OrdinalIgnoreCase);
        }

        public static Transform ResolveValidatedTargetRoot(Transform targetRoot)
        {
            if (targetRoot == null || IsEnvironmentContainerRoot(targetRoot))
                return null;
            return targetRoot;
        }
    }
}
