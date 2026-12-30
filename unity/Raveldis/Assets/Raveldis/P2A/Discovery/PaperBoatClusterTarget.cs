using System;
using System.Collections.Generic;
using Raveldis.P2A.Interaction;
using UnityEngine;
using UnityEngine.Rendering;

namespace Raveldis.P2A.Discovery
{
    /// <summary>
    /// Klaster Perahu Kertas P2A.5 di tepi selatan (-1.35, -0.05, -5.15):
    /// - Dua perahu kuning identik + satu perahu biru dengan siluet berbeda (kanopi lipat tinggi + haluan miring + emblem segel 3D)
    ///   sehingga tetap terbaca jelas bahkan dalam mode grayscale tanpa bergantung warna.
    /// - Drift pusaran halus maksimal &lt;= 0.35 m pada visual perahu saja; InteractionPoint tetap 100% statis.
    /// - Radius Enter = 1.75 m, Exit = 2.05 m.
    /// - Identitas pengirim TIDAK pernah ditampilkan di label/prompt sebelum pemain menjalankan aksi Periksa.
    /// - Tanda kapur "II" dan sobekan kertas lipat serupa di tepi batu sebagai petunjuk diegetik menuju Kisi Air.
    /// - Zero-GC pada tick steady-state; state visual hanya diperbarui saat sinkronisasi event.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PaperBoatClusterTarget : MonoBehaviour, IInteractableTarget
    {
        public const string PaperBoatTargetId = "paper_boats_cluster";
        public const float DefaultEnterRadius = 1.75f;
        public const float DefaultExitRadius = 2.05f;
        public const float MaxDriftRadiusMeters = 0.35f;

        private const string VerbInspect = "Periksa";
        private const string LabelPaperBoats = "Perahu Kertas";

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private readonly Vector3 localInteractionOffset = new Vector3(0f, 0.52f, 0f);

        private BoxCollider targetCollider;
        private Transform boatsDriftGroup;
        private Transform yellowBoatA;
        private Transform yellowBoatB;
        private Transform blueBoatLatest;

        private GameObject sealEmblemGandum;
        private GameObject sealEmblemDaun;
        private GameObject sealEmblemBintang;

        private Vector3 yellowBoatABaseLocalPos;
        private Vector3 yellowBoatBBaseLocalPos;
        private Vector3 blueBoatBaseLocalPos;

        private Action<PaperBoatClusterTarget> onInteracted;

        // Cached visual state (updated ONLY on sync events — never clones PaperBoatState per frame)
        private string appliedSenderName = PaperBoatSeals.DefaultNpcSenderName;
        private string appliedSeal = PaperBoatSeals.DefaultNpcSeal;
        private bool appliedIsNpcDefault = true;
        private float lastMeasuredDriftMagnitude;

        // Focus highlight ring (zero-GC steady-state via MaterialPropertyBlock)
        private GameObject highlightRingObj;
        private Mesh highlightRingMesh;
        private Material highlightRingMaterial;
        private Renderer highlightRingRenderer;
        private MaterialPropertyBlock highlightProps;
        private bool isFocused;

        private readonly List<Material> ownedMaterials = new List<Material>(10);
        private readonly List<Mesh> ownedMeshes = new List<Mesh>(6);

        public string TargetId => PaperBoatTargetId;
        public Vector3 InteractionPoint => transform.TransformPoint(localInteractionOffset);
        public float EnterRadius => DefaultEnterRadius;
        public float ExitRadius => DefaultExitRadius;
        public float PriorityBias => 0.06f;
        public Collider TargetCollider => targetCollider;
        public Transform TargetRoot => transform;
        public bool IsEnabled => isActiveAndEnabled;
        public bool IsFocused => isFocused;

        public string AppliedSenderName => appliedSenderName;
        public string AppliedSeal => appliedSeal;
        public bool AppliedIsNpcDefault => appliedIsNpcDefault;
        public float LastMeasuredDriftMagnitude => lastMeasuredDriftMagnitude;
        public Transform YellowBoatATransform => yellowBoatA;
        public Transform YellowBoatBTransform => yellowBoatB;
        public Transform BlueBoatTransform => blueBoatLatest;

        public void Initialize(Action<PaperBoatClusterTarget> interactedCallback)
        {
            onInteracted = interactedCallback;
            EnsureColliderAndVisuals();
            ApplyBoatVisualState(PaperBoatSeals.DefaultNpcSenderName, PaperBoatSeals.DefaultNpcSeal, isNpcDefault: true);
            SetFocused(false);
        }

        public bool CanInteract(in InteractionContext context) => isActiveAndEnabled;

        // Identitas pengirim tidak pernah ditampilkan sebelum aksi Periksa
        public string GetVerbLabel(in InteractionContext context) => VerbInspect;
        public string GetTargetLabel(in InteractionContext context) => LabelPaperBoats;

        public void Execute(in InteractionContext context)
        {
            if (!isActiveAndEnabled)
                return;
            onInteracted?.Invoke(this);
        }

        /// <summary>
        /// Memperbarui emblem segel pada perahu biru hanya ketika sinkronisasi event terjadi.
        /// Tidak dipanggil per frame dan tidak mengalokasikan heap.
        /// </summary>
        public void ApplyBoatVisualState(string senderName, string seal, bool isNpcDefault)
        {
            string normSender = string.IsNullOrWhiteSpace(senderName) ? PaperBoatSeals.DefaultNpcSenderName : senderName;
            string normSeal = PaperBoatSeals.IsValid(seal) ? PaperBoatSeals.Normalize(seal) : PaperBoatSeals.DefaultNpcSeal;

            appliedSenderName = normSender;
            appliedSeal = normSeal;
            appliedIsNpcDefault = isNpcDefault;

            bool isGandum = string.Equals(normSeal, PaperBoatSeals.Gandum, StringComparison.Ordinal);
            bool isDaun = string.Equals(normSeal, PaperBoatSeals.Daun, StringComparison.Ordinal);
            bool isBintang = string.Equals(normSeal, PaperBoatSeals.Bintang, StringComparison.Ordinal);

            if (sealEmblemGandum != null && sealEmblemGandum.activeSelf != isGandum)
                sealEmblemGandum.SetActive(isGandum);
            if (sealEmblemDaun != null && sealEmblemDaun.activeSelf != isDaun)
                sealEmblemDaun.SetActive(isDaun);
            if (sealEmblemBintang != null && sealEmblemBintang.activeSelf != isBintang)
                sealEmblemBintang.SetActive(isBintang);
        }

        /// <summary>
        /// Menggerakkan visual ketiga perahu dalam pusaran tepi yang tenang (drift maksimal &lt;= 0.35 m).
        /// InteractionPoint dan TargetCollider tidak pernah bergeser. Zero heap allocation.
        /// </summary>
        public void TickDriftVisual(double timeSeconds)
        {
            if (boatsDriftGroup == null)
                return;

            float t = (float)timeSeconds;

            // Pusaran grup ringan di dalam batas ketat <= 0.35 m (radius efektif ~0.18 m + per-boat ~0.07 m <= 0.27 m)
            float groupDx = Mathf.Sin(t * 0.55f) * 0.16f;
            float groupDz = Mathf.Cos(t * 0.42f) * 0.11f;
            float groupBob = Mathf.Sin(t * 1.45f) * 0.014f;
            boatsDriftGroup.localPosition = new Vector3(groupDx, groupBob, groupDz);

            float maxOffset = 0f;
            if (yellowBoatA != null)
            {
                Vector3 off = new Vector3(Mathf.Cos(t * 0.78f + 0.4f) * 0.055f, Mathf.Sin(t * 1.8f) * 0.010f, Mathf.Sin(t * 0.66f) * 0.045f);
                Vector3 total = new Vector3(groupDx + off.x, 0f, groupDz + off.z);
                if (total.magnitude > MaxDriftRadiusMeters)
                {
                    total = total.normalized * MaxDriftRadiusMeters;
                    off.x = total.x - groupDx;
                    off.z = total.z - groupDz;
                }
                yellowBoatA.localPosition = yellowBoatABaseLocalPos + off;
                yellowBoatA.localRotation = Quaternion.Euler(Mathf.Sin(t * 1.3f) * 3.5f, 18f + Mathf.Sin(t * 0.6f) * 7f, Mathf.Cos(t * 1.5f) * 3.0f);
                if (total.magnitude > maxOffset) maxOffset = total.magnitude;
            }

            if (yellowBoatB != null)
            {
                Vector3 off = new Vector3(Mathf.Sin(t * 0.72f + 2.1f) * 0.055f, Mathf.Sin(t * 1.7f + 1.4f) * 0.010f, Mathf.Cos(t * 0.61f + 1.1f) * 0.045f);
                Vector3 total = new Vector3(groupDx + off.x, 0f, groupDz + off.z);
                if (total.magnitude > MaxDriftRadiusMeters)
                {
                    total = total.normalized * MaxDriftRadiusMeters;
                    off.x = total.x - groupDx;
                    off.z = total.z - groupDz;
                }
                yellowBoatB.localPosition = yellowBoatBBaseLocalPos + off;
                yellowBoatB.localRotation = Quaternion.Euler(Mathf.Cos(t * 1.25f) * 3.5f, -24f + Mathf.Cos(t * 0.55f) * 8f, Mathf.Sin(t * 1.45f) * 3.0f);
                if (total.magnitude > maxOffset) maxOffset = total.magnitude;
            }

            if (blueBoatLatest != null)
            {
                Vector3 off = new Vector3(Mathf.Sin(t * 0.64f + 4.0f) * 0.060f, Mathf.Sin(t * 1.6f + 2.6f) * 0.012f, Mathf.Cos(t * 0.58f + 2.2f) * 0.050f);
                Vector3 total = new Vector3(groupDx + off.x, 0f, groupDz + off.z);
                if (total.magnitude > MaxDriftRadiusMeters)
                {
                    total = total.normalized * MaxDriftRadiusMeters;
                    off.x = total.x - groupDx;
                    off.z = total.z - groupDz;
                }
                blueBoatLatest.localPosition = blueBoatBaseLocalPos + off;
                blueBoatLatest.localRotation = Quaternion.Euler(Mathf.Sin(t * 1.15f + 0.8f) * 3.2f, 6f + Mathf.Sin(t * 0.48f) * 6f, Mathf.Cos(t * 1.35f + 0.5f) * 3.2f);
                if (total.magnitude > maxOffset) maxOffset = total.magnitude;
            }

            lastMeasuredDriftMagnitude = maxOffset;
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
                targetCollider.center = new Vector3(0f, 0.28f, 0f);
                targetCollider.size = new Vector3(0.96f, 0.56f, 0.76f);
            }

            if (boatsDriftGroup != null)
                return;

            Shader litShader = Shader.Find("Raveldis/P1/Lit");
            if (litShader == null) litShader = Shader.Find("Universal Render Pipeline/Lit");

            Material yellowPaperMat = MakeMat(litShader, new Color(0.95f, 0.80f, 0.30f, 1f));
            Material yellowFoldMat = MakeMat(litShader, new Color(0.84f, 0.67f, 0.22f, 1f));
            Material bluePaperMat = MakeMat(litShader, new Color(0.20f, 0.46f, 0.68f, 1f));
            Material blueCrestMat = MakeMat(litShader, new Color(0.13f, 0.31f, 0.50f, 1f));
            Material waxEmblemMat = MakeMat(litShader, new Color(0.96f, 0.91f, 0.76f, 1f));
            Material chalkMat = MakeMat(litShader, new Color(0.94f, 0.93f, 0.88f, 1f));
            Material bankStoneMat = MakeMat(litShader, new Color(0.46f, 0.44f, 0.40f, 1f));

            Mesh yellowHullMesh = BuildOrigamiBoatMesh("OrigamiYellowBoatMesh", length: 0.54f, width: 0.28f, hullHeight: 0.11f, peakHeight: 0.21f);
            Mesh blueHullMesh = BuildOrigamiBoatMesh("OrigamiBlueBoatMesh", length: 0.70f, width: 0.35f, hullHeight: 0.14f, peakHeight: 0.32f);
            Mesh scrapMesh = BuildFoldedPaperScrapMesh("FoldedPaperScrapMesh");

            boatsDriftGroup = new GameObject("PaperBoatsDriftGroup").transform;
            boatsDriftGroup.SetParent(transform, false);
            boatsDriftGroup.localPosition = Vector3.zero;

            // Dua perahu kuning identik mengapung bersih di permukaan air (-0.17 world Y, Z = -4.42..-4.18, bebas dari bibir tepi selatan Z = -5.0)
            yellowBoatABaseLocalPos = new Vector3(-0.48f, -0.12f, 0.74f);
            yellowBoatA = CreateSimpleYellowBoat(boatsDriftGroup, "YellowBoat_A", yellowBoatABaseLocalPos, 18f, yellowHullMesh, yellowPaperMat, yellowFoldMat);

            yellowBoatBBaseLocalPos = new Vector3(0.42f, -0.12f, 0.94f);
            yellowBoatB = CreateSimpleYellowBoat(boatsDriftGroup, "YellowBoat_B", yellowBoatBBaseLocalPos, -24f, yellowHullMesh, yellowPaperMat, yellowFoldMat);

            // Satu perahu biru dengan siluet jelas berbeda (lebih besar, kanopi lipat ganda + layar miring + tiang bendera + emblem segel 3D)
            blueBoatBaseLocalPos = new Vector3(-0.04f, -0.12f, 1.18f);
            blueBoatLatest = CreateDistinctBlueBoat(boatsDriftGroup, "BlueBoat_Latest", blueBoatBaseLocalPos, blueHullMesh, bluePaperMat, blueCrestMat, waxEmblemMat);

            // Petunjuk diegetik di bibir tepi selatan (statis, selaras dengan Kisi Air): batu kapur "II" + sobekan kertas lipat
            Transform cluesRoot = new GameObject("ClusterDiegeticClues").transform;
            cluesRoot.SetParent(transform, false);
            cluesRoot.localPosition = new Vector3(0f, 0.06f, -0.58f);

            AddPrimitiveVisual(cluesRoot, "ClueStoneSlab", PrimitiveType.Cube,
                new Vector3(-0.18f, 0.02f, -0.06f), new Vector3(0.56f, 0.09f, 0.40f), new Vector3(0f, 8f, 0f), bankStoneMat);
            // Tanda kapur "II" paralel kontras tinggi
            AddPrimitiveVisual(cluesRoot, "ChalkMark_II_Left", PrimitiveType.Cube,
                new Vector3(-0.24f, 0.072f, -0.05f), new Vector3(0.036f, 0.012f, 0.22f), new Vector3(0f, 8f, 0f), chalkMat);
            AddPrimitiveVisual(cluesRoot, "ChalkMark_II_Right", PrimitiveType.Cube,
                new Vector3(-0.13f, 0.072f, -0.07f), new Vector3(0.036f, 0.012f, 0.22f), new Vector3(0f, 8f, 0f), chalkMat);

            // Dua sobekan kertas kuning terlipat dengan motif lipatan identik seperti di Kisi Air
            AddMeshVisual(cluesRoot, "PaperScrap_Cluster_1", scrapMesh,
                new Vector3(0.24f, 0.055f, -0.02f), new Vector3(1.1f, 1.0f, 1.1f), new Vector3(0f, 28f, 0f), yellowPaperMat);
            AddMeshVisual(cluesRoot, "PaperScrap_Cluster_2", scrapMesh,
                new Vector3(0.06f, 0.055f, -0.18f), new Vector3(0.85f, 1.0f, 0.85f), new Vector3(0f, -42f, 0f), yellowFoldMat);

            PropMeshBatch.Build(cluesRoot);
            PropMeshBatch.Build(yellowBoatA);
            PropMeshBatch.Build(yellowBoatB);
            PropMeshBatch.Build(blueBoatLatest);
            EnsureHighlightRing(0.82f, 0.06f);
            Physics.SyncTransforms();
        }

        private static Transform CreateSimpleYellowBoat(
            Transform parent,
            string name,
            Vector3 localPos,
            float yawDeg,
            Mesh hullMesh,
            Material hullMat,
            Material creaseMat)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.localPosition = localPos;
            root.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

            AddMeshVisual(root, "Hull", hullMesh, Vector3.zero, Vector3.one, Vector3.zero, hullMat);
            AddPrimitiveVisual(root, "CenterCrease", PrimitiveType.Cube,
                new Vector3(0f, 0.095f, 0f), new Vector3(0.20f, 0.02f, 0.018f), Vector3.zero, creaseMat);
            return root;
        }

        private Transform CreateDistinctBlueBoat(
            Transform parent,
            string name,
            Vector3 localPos,
            Mesh hullMesh,
            Material hullMat,
            Material crestMat,
            Material emblemMat)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.localPosition = localPos;
            root.localRotation = Quaternion.Euler(0f, 6f, 0f);

            AddMeshVisual(root, "BlueHull", hullMesh, Vector3.zero, Vector3.one, Vector3.zero, hullMat);

            // Siluet pembeda khusus perahu biru: puncak kanopi ganda + layar lipat miring + tiang bendera tinggi
            AddPrimitiveVisual(root, "TwinCanopyRear", PrimitiveType.Cube,
                new Vector3(-0.10f, 0.26f, 0f), new Vector3(0.18f, 0.22f, 0.04f), new Vector3(0f, 0f, 16f), crestMat);
            AddPrimitiveVisual(root, "ProwFin", PrimitiveType.Cube,
                new Vector3(0.28f, 0.17f, 0f), new Vector3(0.16f, 0.10f, 0.04f), new Vector3(0f, 0f, -26f), crestMat);
            AddPrimitiveVisual(root, "MastPin", PrimitiveType.Cylinder,
                new Vector3(0.03f, 0.34f, 0f), new Vector3(0.024f, 0.18f, 0.024f), Vector3.zero, emblemMat);
            AddPrimitiveVisual(root, "PennantFlag", PrimitiveType.Cube,
                new Vector3(-0.05f, 0.45f, 0f), new Vector3(0.19f, 0.08f, 0.02f), new Vector3(0f, 0f, 6f), emblemMat);

            // Emblem segel 3D kontras tinggi di sisi lambung (Gandum / Daun / Bintang — siluet berbeda di grayscale)
            sealEmblemGandum = CreateSealEmblemGandum(root, emblemMat);
            sealEmblemDaun = CreateSealEmblemDaun(root, emblemMat);
            sealEmblemBintang = CreateSealEmblemBintang(root, emblemMat);

            return root;
        }

        private static GameObject CreateSealEmblemGandum(Transform parent, Material mat)
        {
            var g = new GameObject("SealEmblem_Gandum");
            g.transform.SetParent(parent, false);
            g.transform.localPosition = new Vector3(0.03f, 0.15f, -0.105f);
            AddPrimitiveVisual(g.transform, "Stalk", PrimitiveType.Cube, Vector3.zero, new Vector3(0.016f, 0.11f, 0.016f), Vector3.zero, mat);
            AddPrimitiveVisual(g.transform, "GrainL1", PrimitiveType.Cube, new Vector3(-0.022f, 0.02f, 0f), new Vector3(0.035f, 0.016f, 0.016f), new Vector3(0f, 0f, 35f), mat);
            AddPrimitiveVisual(g.transform, "GrainR1", PrimitiveType.Cube, new Vector3(0.022f, 0.02f, 0f), new Vector3(0.035f, 0.016f, 0.016f), new Vector3(0f, 0f, -35f), mat);
            AddPrimitiveVisual(g.transform, "GrainL2", PrimitiveType.Cube, new Vector3(-0.020f, -0.02f, 0f), new Vector3(0.035f, 0.016f, 0.016f), new Vector3(0f, 0f, 35f), mat);
            AddPrimitiveVisual(g.transform, "GrainR2", PrimitiveType.Cube, new Vector3(0.020f, -0.02f, 0f), new Vector3(0.035f, 0.016f, 0.016f), new Vector3(0f, 0f, -35f), mat);
            return g;
        }

        private static GameObject CreateSealEmblemDaun(Transform parent, Material mat)
        {
            var g = new GameObject("SealEmblem_Daun");
            g.transform.SetParent(parent, false);
            g.transform.localPosition = new Vector3(0.03f, 0.15f, -0.105f);
            AddPrimitiveVisual(g.transform, "LeafBlade", PrimitiveType.Cube, Vector3.zero, new Vector3(0.068f, 0.068f, 0.016f), new Vector3(0f, 0f, 45f), mat);
            AddPrimitiveVisual(g.transform, "LeafStem", PrimitiveType.Cube, new Vector3(-0.035f, -0.038f, 0f), new Vector3(0.015f, 0.045f, 0.015f), new Vector3(0f, 0f, -38f), mat);
            return g;
        }

        private static GameObject CreateSealEmblemBintang(Transform parent, Material mat)
        {
            var g = new GameObject("SealEmblem_Bintang");
            g.transform.SetParent(parent, false);
            g.transform.localPosition = new Vector3(0.03f, 0.15f, -0.105f);
            AddPrimitiveVisual(g.transform, "StarV", PrimitiveType.Cube, Vector3.zero, new Vector3(0.022f, 0.115f, 0.016f), Vector3.zero, mat);
            AddPrimitiveVisual(g.transform, "StarH", PrimitiveType.Cube, Vector3.zero, new Vector3(0.115f, 0.022f, 0.016f), Vector3.zero, mat);
            AddPrimitiveVisual(g.transform, "StarDiag", PrimitiveType.Cube, Vector3.zero, new Vector3(0.056f, 0.056f, 0.016f), new Vector3(0f, 0f, 45f), mat);
            return g;
        }

        public Mesh BuildOrigamiBoatMesh(string meshName, float length, float width, float hullHeight, float peakHeight)
        {
            float halfL = length * 0.5f;
            float halfW = width * 0.5f;
            float innerL = halfL * 0.48f;

            var mesh = new Mesh { name = meshName };
            // 9 vertices: pointed bow (+X), pointed stern (-X), port/starboard bottom & gunwale, and center folded triangular peak
            Vector3[] v =
            {
                new Vector3(halfL, hullHeight * 0.95f, 0f),          // 0: bow tip
                new Vector3(-halfL, hullHeight * 0.95f, 0f),         // 1: stern tip
                new Vector3(innerL * 0.7f, 0f, -halfW * 0.65f),      // 2: bottom front-right
                new Vector3(innerL * 0.7f, 0f, halfW * 0.65f),       // 3: bottom front-left
                new Vector3(-innerL * 0.7f, 0f, -halfW * 0.65f),     // 4: bottom rear-right
                new Vector3(-innerL * 0.7f, 0f, halfW * 0.65f),      // 5: bottom rear-left
                new Vector3(0f, hullHeight, -halfW),                 // 6: mid rim right
                new Vector3(0f, hullHeight, halfW),                  // 7: mid rim left
                new Vector3(0f, peakHeight, 0f)                      // 8: origami center peak
            };

            int[] tris =
            {
                // Right hull side
                0, 2, 6,  6, 2, 4,  6, 4, 1,
                // Left hull side
                0, 7, 3,  7, 5, 3,  7, 1, 5,
                // Bottom
                2, 3, 5,  2, 5, 4,
                // Bow & stern inner slopes up to center origami peak
                0, 6, 8,  0, 8, 7,
                1, 8, 6,  1, 7, 8,
                // Double-sided peak silhouette visibility
                0, 8, 6,  0, 7, 8,
                1, 6, 8,  1, 8, 7
            };

            mesh.vertices = v;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            ownedMeshes.Add(mesh);
            return mesh;
        }

        public Mesh BuildFoldedPaperScrapMesh(string meshName)
        {
            var mesh = new Mesh { name = meshName };
            // Sobekan kertas terlipat dengan lipatan V khas (dipakai seragam di klaster perahu & Kisi Air)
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
                mr.shadowCastingMode = ShadowCastingMode.On;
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
            mr.shadowCastingMode = ShadowCastingMode.On;
        }

        private void EnsureHighlightRing(float outerRadius, float localY)
        {
            if (highlightRingObj != null)
                return;

            highlightRingMesh = BuildRingMesh("PaperBoatHighlightRingMesh", outerRadius * 0.84f, outerRadius, 32);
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

            highlightRingObj = new GameObject("PaperBoatHighlightRing");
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
        }

        void OnDestroy()
        {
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
