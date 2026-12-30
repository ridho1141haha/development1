using System;
using System.Collections;
using System.Collections.Generic;
using Raveldis.P2A.Interaction;
using UnityEngine;
using UnityEngine.Rendering;

namespace Raveldis.P2A.Discovery
{
    /// <summary>
    /// Kisi Air Hulu Barat P2A.5 di (-9.50, 0, -5.30):
    /// - Radius Enter = 2.20 m, Exit = 2.55 m.
    /// - Tersinkronisasi deterministik dengan DiscoveryService.IsPaperBoatLaunchPhaseOpen(southPhase) (&lt; 8.0s terbuka, &gt;= 8.0s tertutup).
    /// - Tanda kapur "II" dan sobekan kertas lipat serupa dengan Klaster Perahu Kertas (tanpa panah misi).
    /// - Animasi hanyut perahu ke arah timur (+X, searah _FlowDir sungai aktual) HANYA dijalankan setelah commit sukses.
    /// - Zero-GC steady-state; cleanup penuh saat disable/destroy/reset/profile switch.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WaterGrateTarget : MonoBehaviour, IInteractableTarget
    {
        public const string WaterGrateTargetId = "water_grate";
        public const float DefaultEnterRadius = 2.20f;
        public const float DefaultExitRadius = 2.55f;
        public const float LaunchDriftDurationSeconds = 2.8f;
        public const float GrateVisualYawDegrees = 25f;

        private const string VerbLaunch = "Luncurkan";
        private const string VerbInspect = "Periksa";
        private const string LabelPaperBoat = "Perahu Kertas";
        private const string LabelWaterGrate = "Kisi Air";

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private readonly Vector3 localInteractionOffset = new Vector3(0f, 0.78f, 0f);

        private BoxCollider targetCollider;
        private Transform grateVisualRoot;
        private Transform grateGateTransform;
        private GameObject highWaterFoamBar;
        private GameObject launchedBoatRoot;
        private GameObject launchedEmblemGandum;
        private GameObject launchedEmblemDaun;
        private GameObject launchedEmblemBintang;

        private Action<WaterGrateTarget> onInteracted;
        private bool isPhaseOpen = true;
        private bool cachedHasSentBoat;
        private string cachedSentSeal = string.Empty;
        private bool isAnimatingLaunchDrift;
        private float launchDriftProgress;
        private int launchAnimationPlayCount;
        private Coroutine launchDriftCoroutine;

        // Focus highlight ring
        private GameObject highlightRingObj;
        private Mesh highlightRingMesh;
        private Material highlightRingMaterial;
        private Renderer highlightRingRenderer;
        private MaterialPropertyBlock highlightProps;
        private bool isFocused;

        private readonly List<Material> ownedMaterials = new List<Material>(10);
        private readonly List<Mesh> ownedMeshes = new List<Mesh>(4);

        public string TargetId => WaterGrateTargetId;
        public Vector3 InteractionPoint => transform.TransformPoint(localInteractionOffset);
        public float EnterRadius => DefaultEnterRadius;
        public float ExitRadius => DefaultExitRadius;
        public float PriorityBias => 0.08f;
        public Collider TargetCollider => targetCollider;
        public Transform TargetRoot => transform;
        public bool IsEnabled => isActiveAndEnabled;
        public bool IsFocused => isFocused;

        public bool IsPhaseOpen => isPhaseOpen;
        public bool IsAnimatingLaunchDrift => isAnimatingLaunchDrift;
        public float LaunchDriftProgress => launchDriftProgress;
        public int LaunchAnimationPlayCount => launchAnimationPlayCount;
        public Transform LaunchedBoatTransform => launchedBoatRoot != null ? launchedBoatRoot.transform : null;
        public Transform GrateGateTransform => grateGateTransform;

        public string CachedVerbLabel => (!cachedHasSentBoat && isPhaseOpen) ? VerbLaunch : VerbInspect;
        public string CachedTargetLabel => (!cachedHasSentBoat && isPhaseOpen) ? LabelPaperBoat : LabelWaterGrate;

        public void Initialize(Action<WaterGrateTarget> interactedCallback)
        {
            onInteracted = interactedCallback;
            EnsureColliderAndVisuals();
            ApplyRiverPhase(0.0, force: true);
            RefreshPlayerState(hasSentBoat: false, sentSeal: string.Empty);
            SetFocused(false);
        }

        public bool CanInteract(in InteractionContext context) => isActiveAndEnabled;

        public string GetVerbLabel(in InteractionContext context) => CachedVerbLabel;

        public string GetTargetLabel(in InteractionContext context) => CachedTargetLabel;

        public void Execute(in InteractionContext context)
        {
            if (!isActiveAndEnabled)
                return;
            onInteracted?.Invoke(this);
        }

        /// <summary>
        /// Sinkronisasi pose kisi saluran terbuka/tertutup berdasarkan fase arus selatan aktual.
        /// Zero-GC steady-state; hanya menyentuh transform saat state terbuka/tertutup berubah.
        /// </summary>
        public void ApplyRiverPhase(double southLocalTimeSeconds, bool force = false)
        {
            bool nextOpen = DiscoveryService.IsPaperBoatLaunchPhaseOpen(southLocalTimeSeconds);
            if (!force && nextOpen == isPhaseOpen)
                return;

            isPhaseOpen = nextOpen;
            if (grateGateTransform != null)
            {
                // Terbuka: kisi terangkat (+0.48 m) menampakkan mulut saluran; Tertutup: kisi turun (+0.02 m) menutup penuh
                grateGateTransform.localPosition = new Vector3(0f, isPhaseOpen ? 0.48f : 0.02f, 0.34f);
            }

            if (highWaterFoamBar != null && highWaterFoamBar.activeSelf == isPhaseOpen)
                highWaterFoamBar.SetActive(!isPhaseOpen);
        }

        public void RefreshPlayerState(bool hasSentBoat, string sentSeal)
        {
            cachedHasSentBoat = hasSentBoat;
            cachedSentSeal = sentSeal ?? string.Empty;
        }

        /// <summary>
        /// Menjalankan animasi perahu hanyut ke timur (+X, searah arus sungai aktual) HANYA setelah commit peluncuran sukses.
        /// </summary>
        public void PlayLaunchDriftAnimation(PaperBoatSeal seal)
        {
            EnsureColliderAndVisuals();
            CancelLaunchDriftAnimation();

            if (launchedBoatRoot == null)
                return;

            bool isGandum = seal == PaperBoatSeal.Gandum;
            bool isDaun = seal == PaperBoatSeal.Daun;
            bool isBintang = seal == PaperBoatSeal.Bintang;
            if (launchedEmblemGandum != null) launchedEmblemGandum.SetActive(isGandum);
            if (launchedEmblemDaun != null) launchedEmblemDaun.SetActive(isDaun);
            if (launchedEmblemBintang != null) launchedEmblemBintang.SetActive(isBintang);

            launchAnimationPlayCount++;
            launchDriftProgress = 0f;
            isAnimatingLaunchDrift = true;
            launchedBoatRoot.SetActive(true);
            PositionLaunchedBoat(0f);

            if (isActiveAndEnabled)
                launchDriftCoroutine = StartCoroutine(LaunchDriftRoutine());
        }

        public void CancelLaunchDriftAnimation()
        {
            if (launchDriftCoroutine != null)
            {
                StopCoroutine(launchDriftCoroutine);
                launchDriftCoroutine = null;
            }
            isAnimatingLaunchDrift = false;
            launchDriftProgress = 0f;
            if (launchedBoatRoot != null && launchedBoatRoot.activeSelf)
                launchedBoatRoot.SetActive(false);
        }

        private IEnumerator LaunchDriftRoutine()
        {
            float elapsed = 0f;
            while (elapsed < LaunchDriftDurationSeconds)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / LaunchDriftDurationSeconds);
                launchDriftProgress = t;
                PositionLaunchedBoat(t);
                yield return null;
            }

            isAnimatingLaunchDrift = false;
            launchDriftProgress = 1f;
            launchDriftCoroutine = null;
            if (launchedBoatRoot != null)
                launchedBoatRoot.SetActive(false);
        }

        private void PositionLaunchedBoat(float t)
        {
            if (launchedBoatRoot == null)
                return;

            // Mulai di mulut saluran barat (-9.50 + 0.35 = -9.15, Z = -4.75) hanyut ke TIMUR (+X) mengikuti arus sungai _FlowDir=(1,0,0)
            float ease = t * t * (3f - 2f * t);
            float localX = Mathf.Lerp(0.35f, 4.95f, ease);
            float localZ = Mathf.Lerp(0.55f, 1.05f, ease) + Mathf.Sin(t * Mathf.PI * 3.0f) * 0.14f;
            float localY = -0.10f + Mathf.Sin(t * Mathf.PI * 5.0f) * 0.018f;
            float yaw = 10f + Mathf.Cos(t * Mathf.PI * 3.0f) * 12f;

            launchedBoatRoot.transform.localPosition = new Vector3(localX, localY, localZ);
            launchedBoatRoot.transform.localRotation = Quaternion.Euler(Mathf.Sin(t * 9f) * 3f, yaw, Mathf.Cos(t * 7f) * 3f);
        }

        public void SetFocused(bool focused)
        {
            if (isFocused == focused && highlightRingObj != null && highlightRingObj.activeSelf == focused)
                return;

            isFocused = focused;
            if (highlightRingObj != null && highlightRingObj.activeSelf != focused)
                highlightRingObj.SetActive(focused);
        }

        public void TickHighlightVisual(double timeSeconds)
        {
            if (!isFocused || highlightRingRenderer == null || highlightProps == null)
                return;

            float pulse = 0.5f + 0.5f * Mathf.Sin((float)(timeSeconds * 3.2));
            float alpha = Mathf.Lerp(0.36f, 0.70f, pulse);
            Color tint = new Color(0.92f, 0.78f, 0.44f, alpha);
            highlightProps.SetColor(BaseColorId, tint);
            highlightProps.SetColor(ColorId, tint);
            highlightRingRenderer.SetPropertyBlock(highlightProps);
        }

        private void EnsureColliderAndVisuals()
        {
            if (targetCollider == null)
            {
                targetCollider = GetComponent<BoxCollider>();
                if (targetCollider == null)
                    targetCollider = gameObject.AddComponent<BoxCollider>();
                targetCollider.center = new Vector3(0f, 0.44f, 0f);
                targetCollider.size = new Vector3(1.18f, 0.88f, 0.86f);
            }

            if (grateGateTransform != null)
                return;

            grateVisualRoot = new GameObject("WaterGrateVisualRoot").transform;
            grateVisualRoot.SetParent(transform, false);
            grateVisualRoot.localRotation = Quaternion.Euler(0f, GrateVisualYawDegrees, 0f);

            Shader litShader = Shader.Find("Raveldis/P1/Lit");
            if (litShader == null) litShader = Shader.Find("Universal Render Pipeline/Lit");

            Material stoneWallMat = MakeMat(litShader, new Color(0.55f, 0.52f, 0.46f, 1f));
            Material stoneDarkMat = MakeMat(litShader, new Color(0.36f, 0.35f, 0.32f, 1f));
            Material ironGrateMat = MakeMat(litShader, new Color(0.22f, 0.24f, 0.26f, 1f));
            Material channelWaterMat = MakeMat(litShader, new Color(0.18f, 0.52f, 0.58f, 1f));
            Material foamMat = MakeMat(litShader, new Color(0.91f, 0.96f, 0.93f, 1f));
            Material chalkMat = MakeMat(litShader, new Color(0.95f, 0.94f, 0.89f, 1f));
            Material yellowScrapMat = MakeMat(litShader, new Color(0.94f, 0.79f, 0.29f, 1f));
            Material yellowScrapDarkMat = MakeMat(litShader, new Color(0.83f, 0.66f, 0.21f, 1f));
            Material blueBoatMat = MakeMat(litShader, new Color(0.20f, 0.46f, 0.68f, 1f));
            Material blueCrestMat = MakeMat(litShader, new Color(0.13f, 0.31f, 0.50f, 1f));
            Material emblemMat = MakeMat(litShader, new Color(0.96f, 0.91f, 0.76f, 1f));

            // Bingkai saluran batu hulu barat (gaya low-poly Hulu Laren)
            AddPrimitiveVisual(grateVisualRoot, "CulvertFloor", PrimitiveType.Cube,
                new Vector3(0f, 0.04f, 0.06f), new Vector3(1.16f, 0.08f, 0.84f), Vector3.zero, stoneDarkMat);
            AddPrimitiveVisual(grateVisualRoot, "CulvertWaterBed", PrimitiveType.Cube,
                new Vector3(0f, 0.09f, 0.10f), new Vector3(0.74f, 0.025f, 0.82f), Vector3.zero, channelWaterMat);
            AddPrimitiveVisual(grateVisualRoot, "CulvertPillar_West", PrimitiveType.Cube,
                new Vector3(-0.48f, 0.44f, 0.06f), new Vector3(0.24f, 0.82f, 0.78f), Vector3.zero, stoneWallMat);
            AddPrimitiveVisual(grateVisualRoot, "CulvertPillar_East", PrimitiveType.Cube,
                new Vector3(0.48f, 0.44f, 0.06f), new Vector3(0.24f, 0.82f, 0.78f), Vector3.zero, stoneWallMat);
            AddPrimitiveVisual(grateVisualRoot, "CulvertLintelTop", PrimitiveType.Cube,
                new Vector3(0f, 0.86f, 0.04f), new Vector3(1.26f, 0.18f, 0.84f), Vector3.zero, stoneWallMat);
            AddPrimitiveVisual(grateVisualRoot, "CulvertGuideRail", PrimitiveType.Cube,
                new Vector3(0f, 0.98f, 0.34f), new Vector3(0.86f, 0.06f, 0.08f), Vector3.zero, ironGrateMat);

            // Kisi besi/kayu bergerak (terangkat saat surut < 8s, turun penuh saat arus tinggi >= 8s)
            grateGateTransform = new GameObject("GrateGateBars").transform;
            grateGateTransform.SetParent(grateVisualRoot, false);
            grateGateTransform.localPosition = new Vector3(0f, 0.48f, 0.34f);

            AddPrimitiveVisual(grateGateTransform, "GrateCrossTop", PrimitiveType.Cube,
                new Vector3(0f, 0.56f, 0f), new Vector3(0.76f, 0.065f, 0.065f), Vector3.zero, ironGrateMat);
            AddPrimitiveVisual(grateGateTransform, "GrateCrossMid", PrimitiveType.Cube,
                new Vector3(0f, 0.30f, 0f), new Vector3(0.76f, 0.055f, 0.06f), Vector3.zero, ironGrateMat);
            AddPrimitiveVisual(grateGateTransform, "GrateCrossBot", PrimitiveType.Cube,
                new Vector3(0f, 0.06f, 0f), new Vector3(0.76f, 0.06f, 0.065f), Vector3.zero, ironGrateMat);

            for (int i = -2; i <= 2; i++)
            {
                AddPrimitiveVisual(grateGateTransform, "GrateBar_" + (i + 2), PrimitiveType.Cube,
                    new Vector3(i * 0.15f, 0.31f, 0f), new Vector3(0.045f, 0.56f, 0.045f), Vector3.zero, ironGrateMat);
            }

            // Buih penanda arus tinggi tepat di mulut kisi saat tertutup (jelas terlihat juga di grayscale)
            highWaterFoamBar = new GameObject("HighWaterGrateFoam");
            highWaterFoamBar.transform.SetParent(grateVisualRoot, false);
            highWaterFoamBar.transform.localPosition = new Vector3(0f, 0.18f, 0.46f);
            AddPrimitiveVisual(highWaterFoamBar.transform, "FoamCrest_Main", PrimitiveType.Cube,
                Vector3.zero, new Vector3(0.92f, 0.14f, 0.24f), Vector3.zero, foamMat);
            AddPrimitiveVisual(highWaterFoamBar.transform, "FoamCrest_L", PrimitiveType.Cube,
                new Vector3(-0.34f, 0.05f, 0.08f), new Vector3(0.28f, 0.10f, 0.18f), new Vector3(0f, 12f, 0f), foamMat);
            AddPrimitiveVisual(highWaterFoamBar.transform, "FoamCrest_R", PrimitiveType.Cube,
                new Vector3(0.32f, 0.06f, 0.06f), new Vector3(0.30f, 0.11f, 0.18f), new Vector3(0f, -14f, 0f), foamMat);
            PropMeshBatch.Build(highWaterFoamBar.transform);
            highWaterFoamBar.SetActive(false);

            // Petunjuk diegetik identik dengan Klaster Perahu: tanda kapur "II" pada lintel selatan + atas lintel + sobekan kertas lipat serupa
            AddPrimitiveVisual(grateVisualRoot, "ChalkMark_II_Left", PrimitiveType.Cube,
                new Vector3(-0.07f, 0.86f, -0.43f), new Vector3(0.042f, 0.14f, 0.018f), Vector3.zero, chalkMat);
            AddPrimitiveVisual(grateVisualRoot, "ChalkMark_II_Right", PrimitiveType.Cube,
                new Vector3(0.06f, 0.86f, -0.43f), new Vector3(0.042f, 0.14f, 0.018f), Vector3.zero, chalkMat);
            AddPrimitiveVisual(grateVisualRoot, "ChalkMark_II_TopLeft", PrimitiveType.Cube,
                new Vector3(-0.07f, 0.958f, -0.14f), new Vector3(0.042f, 0.014f, 0.22f), Vector3.zero, chalkMat);
            AddPrimitiveVisual(grateVisualRoot, "ChalkMark_II_TopRight", PrimitiveType.Cube,
                new Vector3(0.06f, 0.958f, -0.14f), new Vector3(0.042f, 0.014f, 0.22f), Vector3.zero, chalkMat);

            Mesh scrapMesh = BuildFoldedPaperScrapMesh("GrateFoldedPaperScrapMesh");
            AddMeshVisual(grateVisualRoot, "PaperScrap_Grate_1", scrapMesh,
                new Vector3(0.45f, 0.955f, -0.16f), new Vector3(1.1f, 1.0f, 1.1f), new Vector3(0f, -24f, 0f), yellowScrapMat);
            AddMeshVisual(grateVisualRoot, "PaperScrap_Grate_2", scrapMesh,
                new Vector3(-0.48f, 0.085f, -0.44f), new Vector3(0.95f, 1.0f, 0.95f), new Vector3(0f, 34f, 0f), yellowScrapDarkMat);

            // Perahu hanyut pra-alokasi (disembunyikan sampai commit peluncuran benar-benar sukses)
            PropMeshBatch.Build(grateVisualRoot);
            PropMeshBatch.Build(grateGateTransform);
            Mesh launchBoatMesh = BuildOrigamiBoatMesh("LaunchedPaperBoatMesh", 0.54f, 0.27f, 0.11f, 0.24f);
            launchedBoatRoot = new GameObject("LaunchedPaperBoatVisual");
            launchedBoatRoot.transform.SetParent(transform, false);
            AddMeshVisual(launchedBoatRoot.transform, "Hull", launchBoatMesh, Vector3.zero, Vector3.one, Vector3.zero, blueBoatMat);
            AddPrimitiveVisual(launchedBoatRoot.transform, "TwinCanopyRear", PrimitiveType.Cube,
                new Vector3(-0.08f, 0.21f, 0f), new Vector3(0.14f, 0.16f, 0.03f), new Vector3(0f, 0f, 16f), blueCrestMat);
            AddPrimitiveVisual(launchedBoatRoot.transform, "PennantFlag", PrimitiveType.Cube,
                new Vector3(-0.03f, 0.31f, 0f), new Vector3(0.13f, 0.055f, 0.014f), new Vector3(0f, 0f, 6f), emblemMat);

            launchedEmblemGandum = CreateSimpleEmblem(launchedBoatRoot.transform, "LaunchSeal_Gandum", emblemMat, PaperBoatSeal.Gandum);
            launchedEmblemDaun = CreateSimpleEmblem(launchedBoatRoot.transform, "LaunchSeal_Daun", emblemMat, PaperBoatSeal.Daun);
            launchedEmblemBintang = CreateSimpleEmblem(launchedBoatRoot.transform, "LaunchSeal_Bintang", emblemMat, PaperBoatSeal.Bintang);
            launchedBoatRoot.SetActive(false);

            EnsureHighlightRing(0.92f, 0.04f);
            Physics.SyncTransforms();
        }

        private static GameObject CreateSimpleEmblem(Transform parent, string name, Material mat, PaperBoatSeal seal)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = new Vector3(0.03f, 0.15f, -0.105f);
            if (seal == PaperBoatSeal.Gandum)
            {
                AddPrimitiveVisual(g.transform, "Stalk", PrimitiveType.Cube, Vector3.zero, new Vector3(0.016f, 0.11f, 0.016f), Vector3.zero, mat);
                AddPrimitiveVisual(g.transform, "GrainL", PrimitiveType.Cube, new Vector3(-0.02f, 0.02f, 0f), new Vector3(0.035f, 0.016f, 0.016f), new Vector3(0f, 0f, 35f), mat);
                AddPrimitiveVisual(g.transform, "GrainR", PrimitiveType.Cube, new Vector3(0.02f, 0.02f, 0f), new Vector3(0.035f, 0.016f, 0.016f), new Vector3(0f, 0f, -35f), mat);
            }
            else if (seal == PaperBoatSeal.Daun)
            {
                AddPrimitiveVisual(g.transform, "Leaf", PrimitiveType.Cube, Vector3.zero, new Vector3(0.068f, 0.068f, 0.016f), new Vector3(0f, 0f, 45f), mat);
            }
            else
            {
                AddPrimitiveVisual(g.transform, "StarV", PrimitiveType.Cube, Vector3.zero, new Vector3(0.022f, 0.115f, 0.016f), Vector3.zero, mat);
                AddPrimitiveVisual(g.transform, "StarH", PrimitiveType.Cube, Vector3.zero, new Vector3(0.115f, 0.022f, 0.016f), Vector3.zero, mat);
            }
            g.SetActive(false);
            return g;
        }

        private Mesh BuildOrigamiBoatMesh(string meshName, float length, float width, float hullHeight, float peakHeight)
        {
            float halfL = length * 0.5f;
            float halfW = width * 0.5f;
            float innerL = halfL * 0.48f;
            var mesh = new Mesh { name = meshName };
            Vector3[] v =
            {
                new Vector3(halfL, hullHeight * 0.95f, 0f),
                new Vector3(-halfL, hullHeight * 0.95f, 0f),
                new Vector3(innerL * 0.7f, 0f, -halfW * 0.65f),
                new Vector3(innerL * 0.7f, 0f, halfW * 0.65f),
                new Vector3(-innerL * 0.7f, 0f, -halfW * 0.65f),
                new Vector3(-innerL * 0.7f, 0f, halfW * 0.65f),
                new Vector3(0f, hullHeight, -halfW),
                new Vector3(0f, hullHeight, halfW),
                new Vector3(0f, peakHeight, 0f)
            };
            int[] tris =
            {
                0, 2, 6,  6, 2, 4,  6, 4, 1,
                0, 7, 3,  7, 5, 3,  7, 1, 5,
                2, 3, 5,  2, 5, 4,
                0, 6, 8,  0, 8, 7,  1, 8, 6,  1, 7, 8,
                0, 8, 6,  0, 7, 8,  1, 6, 8,  1, 8, 7
            };
            mesh.vertices = v;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            ownedMeshes.Add(mesh);
            return mesh;
        }

        private Mesh BuildFoldedPaperScrapMesh(string meshName)
        {
            var mesh = new Mesh { name = meshName };
            Vector3[] v =
            {
                new Vector3(-0.09f, 0.005f, -0.06f),
                new Vector3(0.09f, 0.005f, -0.04f),
                new Vector3(0.02f, 0.048f, 0.01f),
                new Vector3(-0.07f, 0.005f, 0.07f),
                new Vector3(0.08f, 0.022f, 0.06f)
            };
            int[] tris =
            {
                0, 2, 1,  0, 3, 2,  2, 4, 1,  3, 4, 2,
                0, 1, 2,  0, 2, 3,  2, 1, 4,  3, 2, 4
            };
            mesh.vertices = v;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            ownedMeshes.Add(mesh);
            return mesh;
        }

        private Material MakeMat(Shader shader, Color color)
        {
            if (shader == null)
                return null;
            var mat = new Material(shader);
            if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, color);
            if (mat.HasProperty(ColorId)) mat.SetColor(ColorId, color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.08f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
            ownedMaterials.Add(mat);
            return mat;
        }

        private static void AddPrimitiveVisual(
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
                // Keep the masonry and moving gate shadows. Flat clues and foam only receive shadows.
                mr.shadowCastingMode = partName.StartsWith("CulvertPillar_", System.StringComparison.Ordinal) ||
                    partName == "CulvertLintelTop" || parent.name == "GrateGateBars"
                    ? ShadowCastingMode.On
                    : ShadowCastingMode.Off;
            }
        }

        private static void AddMeshVisual(
            Transform parent,
            string partName,
            Mesh mesh,
            Vector3 localPos,
            Vector3 localScale,
            Vector3 localEuler,
            Material mat)
        {
            var go = new GameObject(partName);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            go.transform.localEulerAngles = localEuler;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            if (mat != null) mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }

        private void EnsureHighlightRing(float outerRadius, float localY)
        {
            if (highlightRingObj != null)
                return;

            highlightRingMesh = BuildRingMesh("WaterGrateHighlightRingMesh", outerRadius * 0.84f, outerRadius, 32);
            ownedMeshes.Add(highlightRingMesh);

            Shader shader = Shader.Find("Raveldis/P1/TransparentUnlit");
            if (shader == null) shader = Shader.Find("Raveldis/P1/Lit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");

            if (shader != null)
            {
                highlightRingMaterial = new Material(shader);
                Color tint = new Color(0.92f, 0.78f, 0.44f, 0.50f);
                if (highlightRingMaterial.HasProperty(BaseColorId)) highlightRingMaterial.SetColor(BaseColorId, tint);
                if (highlightRingMaterial.HasProperty(ColorId)) highlightRingMaterial.SetColor(ColorId, tint);
                ownedMaterials.Add(highlightRingMaterial);
            }

            highlightRingObj = new GameObject("WaterGrateHighlightRing");
            highlightRingObj.layer = 2;
            highlightRingObj.transform.SetParent(transform, false);
            highlightRingObj.transform.localPosition = new Vector3(0f, localY, 0f);

            var mf = highlightRingObj.AddComponent<MeshFilter>();
            mf.sharedMesh = highlightRingMesh;
            var mr = highlightRingObj.AddComponent<MeshRenderer>();
            if (highlightRingMaterial != null) mr.sharedMaterial = highlightRingMaterial;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            highlightRingRenderer = mr;
            highlightProps = new MaterialPropertyBlock();
            highlightRingObj.SetActive(false);
        }

        private static Mesh BuildRingMesh(string meshName, float innerRadius, float outerRadius, int segments)
        {
            var mesh = new Mesh { name = meshName };
            int vertCount = segments * 2;
            var verts = new Vector3[vertCount];
            var norms = new Vector3[vertCount];
            var tris = new int[segments * 6];
            for (int i = 0; i < segments; i++)
            {
                float angle = (i / (float)segments) * Mathf.PI * 2f;
                float cos = Mathf.Cos(angle);
                float sin = Mathf.Sin(angle);
                int vi = i * 2;
                verts[vi] = new Vector3(cos * innerRadius, 0f, sin * innerRadius);
                verts[vi + 1] = new Vector3(cos * outerRadius, 0f, sin * outerRadius);
                norms[vi] = Vector3.up;
                norms[vi + 1] = Vector3.up;

                int nextVi = ((i + 1) % segments) * 2;
                int ti = i * 6;
                tris[ti] = vi;
                tris[ti + 1] = vi + 1;
                tris[ti + 2] = nextVi + 1;
                tris[ti + 3] = vi;
                tris[ti + 4] = nextVi + 1;
                tris[ti + 5] = nextVi;
            }
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        void OnDisable()
        {
            SetFocused(false);
            CancelLaunchDriftAnimation();
        }

        void OnDestroy()
        {
            CancelLaunchDriftAnimation();
            for (int i = 0; i < ownedMaterials.Count; i++)
            {
                if (ownedMaterials[i] != null)
                    Destroy(ownedMaterials[i]);
            }
            ownedMaterials.Clear();

            for (int i = 0; i < ownedMeshes.Count; i++)
            {
                if (ownedMeshes[i] != null)
                    Destroy(ownedMeshes[i]);
            }
            ownedMeshes.Clear();
        }
    }
}
