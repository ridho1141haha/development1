using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Raveldis.P2A.Discovery
{
    /// <summary>
    /// Konstruksi dan lifecycle jembatan tali persisten P2A.4-B2.
    /// - Geometri terverifikasi bebas tabrakan: X = -3.50 m, Z = -5.20..+5.20 m (panjang 10.40 m),
    ///   lebar = 1.20 m, deck top Y = +0.14 m (di atas puncak swell High 0.115 m dan <= StepOffset 0.20 m).
    /// - Tepat SATU BoxCollider bernama "RopeRoute"; tiang tambat dan tali pegangan murni visual.
    /// - Animasi pemasangan pertama berdurasi 1.10 s (South -> North) tanpa mengunci gerak atau kamera.
    /// - Idempoten dengan generation token agar callback tertunda dari world sebelumnya tidak pernah
    ///   mengaktifkan ulang collider atau visual setelah reset/world switch/disable.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RopeBridgeController : MonoBehaviour
    {
        public const string RopeRouteColliderName = "RopeRoute";
        public const float CenterX = -3.50f;
        public const float SouthZ = -5.20f;
        public const float NorthZ = 5.20f;
        public const float DeckWidth = 1.20f;
        public const float DeckLength = NorthZ - SouthZ; // 10.40 m
        public const float DeckThickness = 0.12f;
        public const float DeckTopY = 0.14f;
        public const float ConstructionDurationSeconds = 1.10f;

        private const int PlankCount = 26;
        private const int RopeSegmentCount = 12;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private GameObject colliderHost;
        private BoxCollider ropeRouteCollider;
        private GameObject visualRoot;
        private PropMeshBatch completedVisualBatch;

        private readonly List<Transform> anchorPosts = new List<Transform>(4);
        private readonly List<Vector3> anchorPostTargetPos = new List<Vector3>(4);
        private readonly List<Transform> deckPlanks = new List<Transform>(PlankCount);
        private readonly List<Vector3> deckPlankTargetScale = new List<Vector3>(PlankCount);
        private readonly List<Transform> ropeSegments = new List<Transform>(RopeSegmentCount * 4);
        private readonly List<Vector3> ropeSegmentTargetScale = new List<Vector3>(RopeSegmentCount * 4);
        private readonly List<Transform> dropperRopes = new List<Transform>(16);
        private readonly List<Vector3> dropperRopeTargetScale = new List<Vector3>(16);
        private readonly List<float> dropperRopeFrac = new List<float>(16);
        private readonly List<Material> ownedMaterials = new List<Material>(8);

        private Coroutine constructionCoroutine;
        private int lifecycleGeneration;
        private bool isInstalled;
        private bool isConstructing;
        private bool interruptedDuringConstruction;
        private Action pendingConstructionCompletedCallback;
        private float constructionProgress;
        private string activeWorldId = string.Empty;

        public bool IsInstalled => isInstalled;
        public bool IsConstructing => isConstructing;
        public float ConstructionProgress => constructionProgress;
        public bool IsColliderActive => ropeRouteCollider != null && ropeRouteCollider.enabled && colliderHost != null && colliderHost.activeInHierarchy;
        public BoxCollider RopeRouteCollider => ropeRouteCollider;
        public int OwnedMaterialCount => ownedMaterials.Count;
        public int PlankVisualCount => deckPlanks.Count;
        public string ActiveWorldId => activeWorldId;

        public void Initialize()
        {
            transform.position = new Vector3(CenterX, 0f, 0f);
            transform.rotation = Quaternion.identity;
            transform.localScale = Vector3.one;

            EnsureStructure();
            ApplyHiddenState();
        }

        /// <summary>
        /// Sinkronisasi idempoten dari WorldState:
        /// - RouteStage &lt; RopeInstalled -> batalkan animasi, sembunyikan visual &amp; nonaktifkan collider.
        /// - RouteStage &gt;= RopeInstalled &amp;&amp; !playConstructionAnimation -> langsung tampil penuh &amp; collider aktif tanpa replay.
        /// - RouteStage &gt;= RopeInstalled &amp;&amp; playConstructionAnimation -> jalankan animasi 1.10 s, collider aktif setelah selesai.
        /// </summary>
        public void SyncFromWorldState(
            RouteStage stage,
            string worldId,
            bool playConstructionAnimation,
            Action<Vector3> onDustPulse = null,
            Action onConstructionCompleted = null)
        {
            EnsureStructure();

            string safeWorldId = worldId ?? string.Empty;
            bool worldChanged = !string.Equals(activeWorldId, safeWorldId, StringComparison.Ordinal);

            if (stage < RouteStage.RopeInstalled)
            {
                CancelConstructionAndHide();
                activeWorldId = safeWorldId;
                return;
            }

            if (!playConstructionAnimation)
            {
                if (!worldChanged && isInstalled && !isConstructing && IsColliderActive)
                    return;

                CancelConstructionInternal();
                activeWorldId = safeWorldId;
                ApplyCompletedState();
                return;
            }

            // Mulai animasi pemasangan pertama (1.10 s) untuk world aktif saat ini
            CancelConstructionInternal();
            activeWorldId = safeWorldId;
            int myGen = ++lifecycleGeneration;
            isInstalled = true;
            isConstructing = true;
            constructionProgress = 0f;
            completedVisualBatch?.SetBatched(false);

            if (visualRoot != null && !visualRoot.activeSelf)
                visualRoot.SetActive(true);
            if (ropeRouteCollider != null)
                ropeRouteCollider.enabled = false;

            if (!isActiveAndEnabled)
            {
                pendingConstructionCompletedCallback = null;
                ApplyCompletedState();
                onConstructionCompleted?.Invoke();
                return;
            }

            pendingConstructionCompletedCallback = onConstructionCompleted;
            constructionCoroutine = StartCoroutine(RunConstructionRoutine(myGen, onDustPulse, onConstructionCompleted));
        }

        public void CancelConstructionAndHide()
        {
            interruptedDuringConstruction = false;
            pendingConstructionCompletedCallback = null;
            CancelConstructionInternal();
            ApplyHiddenState();
        }

        private void CancelConstructionInternal()
        {
            lifecycleGeneration++;
            if (constructionCoroutine != null)
            {
                StopCoroutine(constructionCoroutine);
                constructionCoroutine = null;
            }
            isConstructing = false;
        }

        private void ApplyHiddenState()
        {
            isInstalled = false;
            isConstructing = false;
            interruptedDuringConstruction = false;
            pendingConstructionCompletedCallback = null;
            constructionProgress = 0f;
            if (ropeRouteCollider != null)
                ropeRouteCollider.enabled = false;
            if (visualRoot != null && visualRoot.activeSelf)
                visualRoot.SetActive(false);
            Physics.SyncTransforms();
        }

        private void ApplyCompletedState()
        {
            isInstalled = true;
            isConstructing = false;
            interruptedDuringConstruction = false;
            constructionProgress = 1f;
            if (visualRoot != null && !visualRoot.activeSelf)
                visualRoot.SetActive(true);

            ApplyAnimationPose(1f);
            if (completedVisualBatch == null)
                completedVisualBatch = PropMeshBatch.Build(visualRoot.transform, includeDescendants: true, zoneLength: 5.5f);
            else
                completedVisualBatch.SetBatched(true);

            if (ropeRouteCollider != null)
                ropeRouteCollider.enabled = true;
            Physics.SyncTransforms();
        }

        private IEnumerator RunConstructionRoutine(
            int generationToken,
            Action<Vector3> onDustPulse,
            Action onConstructionCompleted)
        {
            bool southDustFired = false;
            bool midDustFired = false;
            bool northDustFired = false;

            float elapsed = 0f;
            ApplyAnimationPose(0f);

            while (elapsed < ConstructionDurationSeconds)
            {
                if (generationToken != lifecycleGeneration || !isActiveAndEnabled)
                    yield break;

                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / ConstructionDurationSeconds);
                constructionProgress = t;
                ApplyAnimationPose(t);

                if (!southDustFired && t >= 0.14f)
                {
                    southDustFired = true;
                    onDustPulse?.Invoke(new Vector3(CenterX, 0.08f, SouthZ - 0.15f));
                }
                if (!midDustFired && t >= 0.56f)
                {
                    midDustFired = true;
                    onDustPulse?.Invoke(new Vector3(CenterX, DeckTopY, 0f));
                }
                if (!northDustFired && t >= 0.90f)
                {
                    northDustFired = true;
                    onDustPulse?.Invoke(new Vector3(CenterX, 0.08f, NorthZ + 0.15f));
                }

                yield return null;
            }

            if (generationToken != lifecycleGeneration || !isActiveAndEnabled)
                yield break;

            constructionCoroutine = null;
            pendingConstructionCompletedCallback = null;
            ApplyCompletedState();
            onConstructionCompleted?.Invoke();
        }

        private void ApplyAnimationPose(float normalizedT)
        {
            // Tahap 1 (0.00 - 0.25): Tiang tambat selatan & utara naik dari tanah
            float postT = Mathf.Clamp01(normalizedT / 0.25f);
            float postSmooth = postT * postT * (3f - 2f * postT);
            for (int i = 0; i < anchorPosts.Count; i++)
            {
                Transform post = anchorPosts[i];
                if (post == null) continue;
                Vector3 target = anchorPostTargetPos[i];
                float dropOffset = (1f - postSmooth) * 1.15f;
                post.localPosition = new Vector3(target.x, target.y - dropOffset, target.z);
                float scaleY = Mathf.Lerp(0.05f, 1f, postSmooth);
                post.localScale = new Vector3(1f, scaleY, 1f);
            }

            // Tahap 2 (0.20 - 1.00): Papan kayu & segmen tali membentang berurutan Selatan -> Utara
            float spanT = Mathf.Clamp01((normalizedT - 0.20f) / 0.80f);

            int plankCount = deckPlanks.Count;
            for (int i = 0; i < plankCount; i++)
            {
                Transform plank = deckPlanks[i];
                if (plank == null) continue;
                float threshold = plankCount > 1 ? (i / (float)(plankCount - 1)) * 0.82f : 0f;
                float localP = Mathf.Clamp01((spanT - threshold) / 0.18f);
                float eased = localP * localP * (3f - 2f * localP);
                Vector3 targetScale = deckPlankTargetScale[i];
                plank.localScale = eased > 0.001f
                    ? new Vector3(targetScale.x * eased, targetScale.y * Mathf.Lerp(0.25f, 1f, eased), targetScale.z * eased)
                    : Vector3.zero;
            }

            int segCount = ropeSegments.Count;
            for (int i = 0; i < segCount; i++)
            {
                Transform seg = ropeSegments[i];
                if (seg == null) continue;
                int longitudinalIndex = i % RopeSegmentCount;
                float threshold = RopeSegmentCount > 1 ? (longitudinalIndex / (float)(RopeSegmentCount - 1)) * 0.82f : 0f;
                float localP = Mathf.Clamp01((spanT - threshold) / 0.18f);
                float eased = localP * localP * (3f - 2f * localP);
                Vector3 targetScale = ropeSegmentTargetScale[i];
                seg.localScale = eased > 0.001f
                    ? new Vector3(targetScale.x, targetScale.y, targetScale.z * eased)
                    : Vector3.zero;
            }

            int dropperCount = dropperRopes.Count;
            for (int i = 0; i < dropperCount; i++)
            {
                Transform drop = dropperRopes[i];
                if (drop == null) continue;
                float threshold = dropperRopeFrac[i] * 0.82f;
                float localP = Mathf.Clamp01((spanT - threshold) / 0.18f);
                float eased = localP * localP * (3f - 2f * localP);
                Vector3 targetScale = dropperRopeTargetScale[i];
                drop.localScale = eased > 0.001f
                    ? new Vector3(targetScale.x, targetScale.y * eased, targetScale.z)
                    : Vector3.zero;
            }
        }

        private void EnsureStructure()
        {
            if (colliderHost == null)
            {
                colliderHost = new GameObject(RopeRouteColliderName);
                colliderHost.transform.SetParent(transform, false);
                colliderHost.transform.localPosition = Vector3.zero;
                colliderHost.transform.localRotation = Quaternion.identity;

                // Tepat SATU BoxCollider bernama "RopeRoute"
                // Center Y = DeckTopY - DeckThickness * 0.5 = 0.14 - 0.06 = 0.08 -> permukaan atas tepat +0.14 m!
                ropeRouteCollider = colliderHost.AddComponent<BoxCollider>();
                ropeRouteCollider.center = new Vector3(0f, DeckTopY - DeckThickness * 0.5f, 0f);
                ropeRouteCollider.size = new Vector3(DeckWidth, DeckThickness, DeckLength);
                ropeRouteCollider.enabled = false;
            }

            if (visualRoot != null)
                return;

            visualRoot = new GameObject("RopeBridgeVisuals");
            visualRoot.transform.SetParent(transform, false);

            Shader litShader = Shader.Find("Raveldis/P1/Lit");
            if (litShader == null) litShader = Shader.Find("Universal Render Pipeline/Lit");

            // Palet warna natural selaras Hulu Laren (variasi kayu lapuk + tali rami)
            Material postDarkWood = MakeMat(litShader, new Color(0.31f, 0.21f, 0.13f, 1f));
            Material plankWoodA = MakeMat(litShader, new Color(0.51f, 0.36f, 0.22f, 1f));
            Material plankWoodB = MakeMat(litShader, new Color(0.44f, 0.31f, 0.19f, 1f));
            Material plankWoodC = MakeMat(litShader, new Color(0.56f, 0.41f, 0.26f, 1f));
            Material ropeHemp = MakeMat(litShader, new Color(0.75f, 0.64f, 0.42f, 1f));
            Material ropeTieDark = MakeMat(litShader, new Color(0.60f, 0.48f, 0.30f, 1f));
            Material stoneCollar = MakeMat(litShader, new Color(0.58f, 0.55f, 0.48f, 1f));

            Material[] plankPalette = { plankWoodA, plankWoodB, plankWoodC };

            // 1. Empat tiang tambat kayu di tepi Selatan (-5.32) dan Utara (+5.32) + ikatan tali & alas batu (VISUAL SAJA)
            float halfRailX = DeckWidth * 0.5f + 0.08f; // +/-0.68 m
            Vector3[] postPositions =
            {
                new Vector3(-halfRailX, 0f, SouthZ - 0.12f),
                new Vector3( halfRailX, 0f, SouthZ - 0.12f),
                new Vector3(-halfRailX, 0f, NorthZ + 0.12f),
                new Vector3( halfRailX, 0f, NorthZ + 0.12f)
            };

            string[] postNames = { "AnchorPost_SW", "AnchorPost_SE", "AnchorPost_NW", "AnchorPost_NE" };
            for (int i = 0; i < postPositions.Length; i++)
            {
                var postRoot = new GameObject(postNames[i]);
                postRoot.transform.SetParent(visualRoot.transform, false);
                postRoot.transform.localPosition = postPositions[i];

                // Alas batu penahan tiang
                AddVisualPrimitive(postRoot.transform, "StoneCollar", PrimitiveType.Cylinder,
                    new Vector3(0f, 0.07f, 0f), new Vector3(0.30f, 0.08f, 0.30f), Vector3.zero, stoneCollar);
                // Batang tiang tambat
                AddVisualPrimitive(postRoot.transform, "TimberPost", PrimitiveType.Cylinder,
                    new Vector3(0f, 0.58f, 0f), new Vector3(0.17f, 0.58f, 0.17f), Vector3.zero, postDarkWood);
                // Kepala tiang sedikit melandai
                AddVisualPrimitive(postRoot.transform, "PostCap", PrimitiveType.Cube,
                    new Vector3(0f, 1.15f, 0f), new Vector3(0.20f, 0.07f, 0.20f), new Vector3(0f, 18f, 0f), plankWoodB);
                // Ikatan tali atas (handrail lashing) & bawah (deck stringer lashing)
                AddVisualPrimitive(postRoot.transform, "TopLashing", PrimitiveType.Cylinder,
                    new Vector3(0f, 0.94f, 0f), new Vector3(0.22f, 0.065f, 0.22f), Vector3.zero, ropeTieDark);
                AddVisualPrimitive(postRoot.transform, "BaseLashing", PrimitiveType.Cylinder,
                    new Vector3(0f, 0.22f, 0f), new Vector3(0.22f, 0.06f, 0.22f), Vector3.zero, ropeTieDark);

                anchorPosts.Add(postRoot.transform);
                anchorPostTargetPos.Add(postPositions[i]);
            }

            // 2. 26 papan kayu individual dengan variasi warna & sedikit rotasi organik (Deck top tepat Y = +0.14 m)
            float plankPitch = DeckLength / PlankCount; // 0.40 m
            for (int i = 0; i < PlankCount; i++)
            {
                float z = SouthZ + (i + 0.5f) * plankPitch;
                // Variasi tinggi sangat kecil (+/-0.004 m) dan kemiringan halus agar terasa buatan tangan tanpa mengganggu pijakan
                float yawJitter = ((i % 5) - 2) * 0.85f;
                float widthVar = DeckWidth - 0.02f + ((i % 3) - 1) * 0.025f;
                Vector3 scale = new Vector3(widthVar, 0.055f, plankPitch * 0.82f);

                GameObject plank = AddVisualPrimitive(
                    visualRoot.transform,
                    "DeckPlank_" + (i + 1),
                    PrimitiveType.Cube,
                    new Vector3(0f, DeckTopY - 0.028f, z),
                    scale,
                    new Vector3(0f, yawJitter, 0f),
                    plankPalette[i % plankPalette.Length]);

                // Ikatan tali kecil di kedua ujung papan (visual)
                if (i % 2 == 0)
                {
                    AddVisualPrimitive(plank.transform, "Tie_L", PrimitiveType.Cube,
                        new Vector3(-0.44f, 0.10f, 0f), new Vector3(0.05f, 1.25f, 0.22f), Vector3.zero, ropeTieDark);
                    AddVisualPrimitive(plank.transform, "Tie_R", PrimitiveType.Cube,
                        new Vector3(0.44f, 0.10f, 0f), new Vector3(0.05f, 1.25f, 0.22f), Vector3.zero, ropeTieDark);
                }

                deckPlanks.Add(plank.transform);
                deckPlankTargetScale.Add(scale);
            }

            // 3. Dua tali pegangan kiri & kanan (kurva catenary halus) + dua tali penyangga bawah dek (VISUAL SAJA)
            BuildRopeLine("Handrail_Left", -halfRailX, 0.94f, 0.16f, 0.048f, ropeHemp);
            BuildRopeLine("Handrail_Right", halfRailX, 0.94f, 0.16f, 0.048f, ropeHemp);
            BuildRopeLine("Stringer_Left", -(DeckWidth * 0.44f), DeckTopY - 0.055f, 0.02f, 0.042f, ropeTieDark);
            BuildRopeLine("Stringer_Right", (DeckWidth * 0.44f), DeckTopY - 0.055f, 0.02f, 0.042f, ropeTieDark);

            // Tali pengikat vertikal halus (dropper ropes) dari pegangan ke sisi dek tiap 2 segmen
            for (int i = 1; i < RopeSegmentCount; i += 2)
            {
                float frac = i / (float)RopeSegmentCount;
                float z = Mathf.Lerp(SouthZ, NorthZ, frac);
                float sag = 4f * frac * (1f - frac) * 0.16f;
                float topY = 0.94f - sag;
                float botY = DeckTopY;
                float h = Mathf.Max(0.15f, topY - botY);
                float midY = (topY + botY) * 0.5f;

                Vector3 dropScale = new Vector3(0.026f, h, 0.026f);
                GameObject dropL = AddVisualPrimitive(visualRoot.transform, "Dropper_L_" + i, PrimitiveType.Cube,
                    new Vector3(-halfRailX + 0.03f, midY, z), dropScale, Vector3.zero, ropeTieDark);
                GameObject dropR = AddVisualPrimitive(visualRoot.transform, "Dropper_R_" + i, PrimitiveType.Cube,
                    new Vector3(halfRailX - 0.03f, midY, z), dropScale, Vector3.zero, ropeTieDark);
                dropperRopes.Add(dropL.transform);
                dropperRopeTargetScale.Add(dropScale);
                dropperRopeFrac.Add(frac);
                dropperRopes.Add(dropR.transform);
                dropperRopeTargetScale.Add(dropScale);
                dropperRopeFrac.Add(frac);
            }
        }

        private void BuildRopeLine(string prefix, float xOffset, float endY, float midSag, float thickness, Material mat)
        {
            float zStart = SouthZ - 0.12f;
            float zEnd = NorthZ + 0.12f;

            for (int i = 0; i < RopeSegmentCount; i++)
            {
                float f0 = i / (float)RopeSegmentCount;
                float f1 = (i + 1) / (float)RopeSegmentCount;
                float z0 = Mathf.Lerp(zStart, zEnd, f0);
                float z1 = Mathf.Lerp(zStart, zEnd, f1);
                float y0 = endY - 4f * f0 * (1f - f0) * midSag;
                float y1 = endY - 4f * f1 * (1f - f1) * midSag;

                Vector3 p0 = new Vector3(xOffset, y0, z0);
                Vector3 p1 = new Vector3(xOffset, y1, z1);
                Vector3 mid = (p0 + p1) * 0.5f;
                Vector3 delta = p1 - p0;
                float len = delta.magnitude + 0.03f;

                var seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                seg.name = prefix + "_" + (i + 1);
                var col = seg.GetComponent<Collider>();
                if (col != null) Destroy(col);
                seg.transform.SetParent(visualRoot.transform, false);
                seg.transform.localPosition = mid;
                seg.transform.localRotation = Quaternion.LookRotation(delta.normalized, Vector3.up);
                Vector3 targetScale = new Vector3(thickness, thickness, len);
                seg.transform.localScale = targetScale;

                var mr = seg.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    if (mat != null) mr.sharedMaterial = mat;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                }

                ropeSegments.Add(seg.transform);
                ropeSegmentTargetScale.Add(targetScale);
            }
        }

        private Material MakeMat(Shader shader, Color color)
        {
            if (shader == null)
                return null;
            var mat = new Material(shader);
            if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, color);
            if (mat.HasProperty(ColorId)) mat.SetColor(ColorId, color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.06f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
            ownedMaterials.Add(mat);
            return mat;
        }

        private static GameObject AddVisualPrimitive(
            Transform parent,
            string partName,
            PrimitiveType primitive,
            Vector3 localPos,
            Vector3 localScale,
            Vector3 localEuler,
            Material mat)
        {
            var go = GameObject.CreatePrimitive(primitive);
            go.name = partName;
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            go.transform.localEulerAngles = localEuler;
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                if (mat != null) mr.sharedMaterial = mat;
                // The deck and anchor timbers establish the bridge silhouette.
                mr.shadowCastingMode = partName == "TimberPost" || partName.StartsWith("DeckPlank_", StringComparison.Ordinal)
                    ? ShadowCastingMode.On
                    : ShadowCastingMode.Off;
            }
            return go;
        }

        void OnEnable()
        {
            if (isInstalled && (interruptedDuringConstruction || constructionProgress < 1f || !IsColliderActive))
            {
                interruptedDuringConstruction = false;
                Action pendingCallback = pendingConstructionCompletedCallback;
                pendingConstructionCompletedCallback = null;
                EnsureStructure();
                ApplyCompletedState();
                pendingCallback?.Invoke();
            }
        }

        void OnDisable()
        {
            if (isInstalled && (isConstructing || constructionProgress < 1f || !IsColliderActive))
                interruptedDuringConstruction = true;
            CancelConstructionInternal();
        }

        void OnDestroy()
        {
            interruptedDuringConstruction = false;
            pendingConstructionCompletedCallback = null;
            CancelConstructionInternal();
            if (colliderHost != null) Destroy(colliderHost);
            if (visualRoot != null) Destroy(visualRoot);
            for (int i = 0; i < ownedMaterials.Count; i++)
            {
                if (ownedMaterials[i] != null)
                    Destroy(ownedMaterials[i]);
            }
            ownedMaterials.Clear();
            anchorPosts.Clear();
            anchorPostTargetPos.Clear();
            deckPlanks.Clear();
            deckPlankTargetScale.Clear();
            ropeSegments.Clear();
            ropeSegmentTargetScale.Clear();
            dropperRopes.Clear();
            dropperRopeTargetScale.Clear();
            dropperRopeFrac.Clear();
        }
    }
}
