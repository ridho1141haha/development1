using System;
using System.Collections.Generic;
using Raveldis.P2A.Interaction;
using UnityEngine;
using UnityEngine.Rendering;

namespace Raveldis.P2A.Discovery
{
    /// <summary>
    /// Papan laporan fisik P2A.3 (Board_North / Board_South) yang mengimplementasikan IInteractableTarget.
    /// - Siluet terbaca dari jarak >= 6 m (tinggi 1.95 m, tiang kayu kembar, atap sirap, alas batu).
    /// - Status diegetik 100% terbaca tanpa warna maupun audio (Unreported / NorthReported / TwoWayVerified).
    /// - Zero-allocation pada steady-state evaluation: seluruh verb/label &amp; state visual di-cache dan
    ///   hanya diperbarui ketika RouteStage, Revision dunia, atau personal proof berubah.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ReportBoardTarget : MonoBehaviour, IInteractableTarget
    {
        public const string BoardNorthTargetId = "board_north";
        public const string BoardSouthTargetId = "board_south";

        private const string VerbInspect = "Periksa";
        private const string VerbReport = "Laporkan";
        private const string VerbVerify = "Verifikasi";
        private const string VerbInstall = "Pasang";
        private const string LabelNorth = "Papan Utara";
        private const string LabelSouth = "Papan Selatan";
        private const string LabelRopeRoute = "Jalur Tali";

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private string targetId = BoardSouthTargetId;
        private bool isNorthBoard;
        private Vector3 localInteractionOffset = new Vector3(0f, 1.15f, 0f);
        private Collider targetCollider;
        private Action<ReportBoardTarget> onInteracted;

        // Cached steady-state fields (0 B per frame)
        private bool stateInitialized;
        private RouteStage cachedStage = RouteStage.Unreported;
        private int cachedRevision = -1;
        private bool cachedHasNorthProof;
        private bool cachedHasSouthProof;
        private bool cachedCarryingRope;
        private string cachedVerbLabel = VerbInspect;
        private string cachedTargetLabel = LabelSouth;

        // Diegetic visual state toggles
        private GameObject parchmentLeft;
        private GameObject sealLeft;
        private GameObject parchmentRight;
        private GameObject sealRight;
        private GameObject twineCord;
        private GameObject pendingMarkerGroup;
        private GameObject verifiedCrestGroup;
        private GameObject ropeInstalledEmblemGroup;

        // Subtle focus highlight ring
        private GameObject highlightRingObj;
        private Mesh highlightRingMesh;
        private Material highlightRingMaterial;
        private Renderer highlightRingRenderer;
        private MaterialPropertyBlock highlightProps;
        private bool isFocused;

        private readonly List<Material> ownedMaterials = new List<Material>(10);

        public string TargetId => targetId;
        public Vector3 InteractionPoint => transform.TransformPoint(localInteractionOffset);
        public float EnterRadius => InteractionResolver.DefaultEnterRadius;
        public float ExitRadius => InteractionResolver.DefaultExitRadius;
        public float PriorityBias => 0.05f;
        public Collider TargetCollider => targetCollider;
        public Transform TargetRoot => transform;
        public bool IsEnabled => isActiveAndEnabled;

        public bool IsNorthBoard => isNorthBoard;
        public RouteStage VisualStage => cachedStage;
        public int CachedRevision => cachedRevision;
        public bool CachedHasNorthProof => cachedHasNorthProof;
        public bool CachedHasSouthProof => cachedHasSouthProof;
        public bool CachedCarryingRope => cachedCarryingRope;
        public string CachedVerbLabel => cachedVerbLabel;
        public string CachedTargetLabel => cachedTargetLabel;
        public bool IsFocused => isFocused;

        public int VisibleParchmentCount =>
            (parchmentLeft != null && parchmentLeft.activeSelf ? 1 : 0) +
            (parchmentRight != null && parchmentRight.activeSelf ? 1 : 0);

        public int VisibleSealCount =>
            (sealLeft != null && sealLeft.activeSelf ? 1 : 0) +
            (sealRight != null && sealRight.activeSelf ? 1 : 0);

        public bool IsPendingMarkerVisible => pendingMarkerGroup != null && pendingMarkerGroup.activeSelf;
        public bool IsVerifiedCrestVisible => verifiedCrestGroup != null && verifiedCrestGroup.activeSelf;
        public bool IsRopeInstalledEmblemVisible => ropeInstalledEmblemGroup != null && ropeInstalledEmblemGroup.activeSelf;

        public void Initialize(bool northBoard, Action<ReportBoardTarget> interactedCallback)
        {
            isNorthBoard = northBoard;
            targetId = northBoard ? BoardNorthTargetId : BoardSouthTargetId;
            cachedTargetLabel = northBoard ? LabelNorth : LabelSouth;
            cachedVerbLabel = VerbInspect;
            onInteracted = interactedCallback;

            EnsureColliderAndVisuals();
            stateInitialized = false;
            RefreshCachedState(RouteStage.Unreported, 0, false, false);
            SetFocused(false);
        }

        public bool CanInteract(in InteractionContext context)
        {
            return isActiveAndEnabled;
        }

        public string GetVerbLabel(in InteractionContext context) => cachedVerbLabel;

        public string GetTargetLabel(in InteractionContext context) => cachedTargetLabel;

        public void Execute(in InteractionContext context)
        {
            onInteracted?.Invoke(this);
        }

        /// <summary>
        /// Memperbarui cache verb/label dan tampilan diegetik papan hanya saat ada perubahan status/revisi/bukti/tali.
        /// Tidak mengalokasi string baru (seluruh verb dan label menggunakan konstanta pra-definisi).
        /// </summary>
        public void RefreshCachedState(RouteStage stage, int revision, bool hasNorthProof, bool hasSouthProof, bool carryingRope = false)
        {
            if (stateInitialized &&
                cachedStage == stage &&
                cachedRevision == revision &&
                cachedHasNorthProof == hasNorthProof &&
                cachedHasSouthProof == hasSouthProof &&
                cachedCarryingRope == carryingRope)
            {
                return;
            }

            stateInitialized = true;
            cachedStage = stage;
            cachedRevision = revision;
            cachedHasNorthProof = hasNorthProof;
            cachedHasSouthProof = hasSouthProof;
            cachedCarryingRope = carryingRope;

            if (isNorthBoard)
            {
                cachedVerbLabel = (stage == RouteStage.Unreported && hasNorthProof) ? VerbReport : VerbInspect;
                cachedTargetLabel = LabelNorth;
            }
            else
            {
                if (stage == RouteStage.NorthReported && hasSouthProof)
                {
                    cachedVerbLabel = VerbVerify;
                    cachedTargetLabel = LabelSouth;
                }
                else if (stage == RouteStage.TwoWayVerified && carryingRope)
                {
                    cachedVerbLabel = VerbInstall;
                    cachedTargetLabel = LabelRopeRoute;
                }
                else
                {
                    cachedVerbLabel = VerbInspect;
                    cachedTargetLabel = LabelSouth;
                }
            }

            ApplyDiegeticVisuals(stage);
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
            float alpha = Mathf.Lerp(0.32f, 0.62f, pulse);
            Color tint = new Color(0.894f, 0.765f, 0.451f, alpha);
            highlightProps.SetColor(BaseColorId, tint);
            highlightProps.SetColor(ColorId, tint);
            highlightRingRenderer.SetPropertyBlock(highlightProps);
        }

        private void ApplyDiegeticVisuals(RouteStage stage)
        {
            bool showLeftParchment = false;
            bool showLeftSeal = false;
            bool showRightParchment = false;
            bool showRightSeal = false;
            bool showTwine = false;
            bool showPending = false;
            bool showVerifiedCrest = false;

            if (stage == RouteStage.NorthReported)
            {
                if (isNorthBoard)
                {
                    // Papan Utara: satu perkamen + satu segel
                    showLeftParchment = true;
                    showLeftSeal = true;
                }
                else
                {
                    // Papan Selatan: penanda visual laporan masuk belum terverifikasi
                    showPending = true;
                }
            }
            else if (stage >= RouteStage.TwoWayVerified)
            {
                // Kedua papan: dua perkamen, dua segel, tali penghubung, dan penanda verifikasi atas
                showLeftParchment = true;
                showLeftSeal = true;
                showRightParchment = true;
                showRightSeal = true;
                showTwine = true;
                showVerifiedCrest = true;
            }

            SetActiveIfDifferent(parchmentLeft, showLeftParchment);
            SetActiveIfDifferent(sealLeft, showLeftSeal);
            SetActiveIfDifferent(parchmentRight, showRightParchment);
            SetActiveIfDifferent(sealRight, showRightSeal);
            SetActiveIfDifferent(twineCord, showTwine);
            SetActiveIfDifferent(pendingMarkerGroup, showPending);
            SetActiveIfDifferent(verifiedCrestGroup, showVerifiedCrest);
            SetActiveIfDifferent(ropeInstalledEmblemGroup, stage >= RouteStage.RopeInstalled);
        }

        private static void SetActiveIfDifferent(GameObject go, bool active)
        {
            if (go != null && go.activeSelf != active)
                go.SetActive(active);
        }

        private void EnsureColliderAndVisuals()
        {
            if (targetCollider == null)
            {
                var box = GetComponent<BoxCollider>();
                if (box == null)
                    box = gameObject.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, 0.96f, 0f);
                box.size = new Vector3(1.18f, 1.92f, 0.42f);
                targetCollider = box;
            }

            if (parchmentLeft != null)
                return;

            Shader litShader = Shader.Find("Raveldis/P1/Lit");
            if (litShader == null) litShader = Shader.Find("Universal Render Pipeline/Lit");

            Material darkWood = MakeMat(litShader, new Color(0.32f, 0.21f, 0.13f, 1f));
            Material warmOak = MakeMat(litShader, new Color(0.49f, 0.34f, 0.20f, 1f));
            Material plankBack = MakeMat(litShader, new Color(0.24f, 0.16f, 0.10f, 1f));
            Material stoneMat = MakeMat(litShader, new Color(0.60f, 0.57f, 0.49f, 1f));
            Material parchmentMat = MakeMat(litShader, new Color(0.95f, 0.91f, 0.80f, 1f));
            Material inkLineMat = MakeMat(litShader, new Color(0.24f, 0.19f, 0.14f, 1f));
            Material sealMat = MakeMat(litShader, new Color(0.76f, 0.29f, 0.18f, 1f));
            Material pendingMat = MakeMat(litShader, new Color(0.92f, 0.80f, 0.48f, 1f));
            Material crestMat = MakeMat(litShader, new Color(0.93f, 0.82f, 0.52f, 1f));
            Material twineMat = MakeMat(litShader, new Color(0.72f, 0.27f, 0.18f, 1f));

            // Alas batu & struktur kayu kembar + atap sirap (siluet jelas >= 6m)
            AddPart(transform, "StonePlinth", PrimitiveType.Cube, new Vector3(0f, 0.08f, 0f), new Vector3(1.24f, 0.16f, 0.38f), Vector3.zero, stoneMat);
            AddPart(transform, "Post_Left", PrimitiveType.Cube, new Vector3(-0.54f, 0.95f, 0f), new Vector3(0.13f, 1.82f, 0.13f), Vector3.zero, darkWood);
            AddPart(transform, "Post_Right", PrimitiveType.Cube, new Vector3(0.54f, 0.95f, 0f), new Vector3(0.13f, 1.82f, 0.13f), Vector3.zero, darkWood);
            AddPart(transform, "CrossBeam_Top", PrimitiveType.Cube, new Vector3(0f, 1.72f, 0f), new Vector3(1.24f, 0.11f, 0.15f), Vector3.zero, warmOak);
            AddPart(transform, "CrossBeam_Bottom", PrimitiveType.Cube, new Vector3(0f, 0.80f, 0f), new Vector3(1.16f, 0.09f, 0.14f), Vector3.zero, warmOak);
            AddPart(transform, "BoardBacking", PrimitiveType.Cube, new Vector3(0f, 1.26f, 0f), new Vector3(1.04f, 0.84f, 0.07f), Vector3.zero, plankBack);
            // Atap peneduh miring kembar (gable roof)
            AddPart(transform, "Roof_Front", PrimitiveType.Cube, new Vector3(0f, 1.86f, 0.12f), new Vector3(1.38f, 0.08f, 0.32f), new Vector3(22f, 0f, 0f), darkWood);
            AddPart(transform, "Roof_Back", PrimitiveType.Cube, new Vector3(0f, 1.86f, -0.12f), new Vector3(1.38f, 0.08f, 0.32f), new Vector3(-22f, 0f, 0f), darkWood);
            AddPart(transform, "Roof_Ridge", PrimitiveType.Cube, new Vector3(0f, 1.94f, 0f), new Vector3(1.40f, 0.07f, 0.10f), Vector3.zero, warmOak);

            // 1. Perkamen Kiri + garis tinta + Segel Kiri (muka depan & belakang agar terbaca dari kedua arah)
            parchmentLeft = new GameObject("Parchment_Left");
            parchmentLeft.transform.SetParent(transform, false);
            parchmentLeft.transform.localPosition = new Vector3(-0.24f, 1.28f, 0.048f);
            parchmentLeft.transform.localEulerAngles = new Vector3(0f, 0f, 3f);
            AddPart(parchmentLeft.transform, "Sheet", PrimitiveType.Cube, Vector3.zero, new Vector3(0.36f, 0.48f, 0.018f), Vector3.zero, parchmentMat);
            AddPart(parchmentLeft.transform, "Line1", PrimitiveType.Cube, new Vector3(0f, 0.12f, 0.011f), new Vector3(0.24f, 0.025f, 0.008f), Vector3.zero, inkLineMat);
            AddPart(parchmentLeft.transform, "Line2", PrimitiveType.Cube, new Vector3(-0.02f, 0.04f, 0.011f), new Vector3(0.20f, 0.025f, 0.008f), Vector3.zero, inkLineMat);
            AddPart(parchmentLeft.transform, "Line3", PrimitiveType.Cube, new Vector3(-0.01f, -0.04f, 0.011f), new Vector3(0.22f, 0.025f, 0.008f), Vector3.zero, inkLineMat);

            sealLeft = new GameObject("Seal_Left");
            sealLeft.transform.SetParent(transform, false);
            sealLeft.transform.localPosition = new Vector3(-0.14f, 1.12f, 0.064f);
            AddPart(sealLeft.transform, "WaxDisc", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.11f, 0.018f, 0.11f), new Vector3(90f, 0f, 0f), sealMat);

            // 2. Perkamen Kanan + garis tinta + Segel Kanan (aktif pada TwoWayVerified)
            parchmentRight = new GameObject("Parchment_Right");
            parchmentRight.transform.SetParent(transform, false);
            parchmentRight.transform.localPosition = new Vector3(0.24f, 1.26f, 0.048f);
            parchmentRight.transform.localEulerAngles = new Vector3(0f, 0f, -3f);
            AddPart(parchmentRight.transform, "Sheet", PrimitiveType.Cube, Vector3.zero, new Vector3(0.36f, 0.48f, 0.018f), Vector3.zero, parchmentMat);
            AddPart(parchmentRight.transform, "Line1", PrimitiveType.Cube, new Vector3(0f, 0.12f, 0.011f), new Vector3(0.24f, 0.025f, 0.008f), Vector3.zero, inkLineMat);
            AddPart(parchmentRight.transform, "Line2", PrimitiveType.Cube, new Vector3(0.01f, 0.04f, 0.011f), new Vector3(0.21f, 0.025f, 0.008f), Vector3.zero, inkLineMat);
            AddPart(parchmentRight.transform, "Line3", PrimitiveType.Cube, new Vector3(-0.02f, -0.04f, 0.011f), new Vector3(0.18f, 0.025f, 0.008f), Vector3.zero, inkLineMat);

            sealRight = new GameObject("Seal_Right");
            sealRight.transform.SetParent(transform, false);
            sealRight.transform.localPosition = new Vector3(0.33f, 1.10f, 0.064f);
            AddPart(sealRight.transform, "WaxDisc", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.11f, 0.018f, 0.11f), new Vector3(90f, 0f, 0f), sealMat);

            // 3. Tali penghubung antar dua perkamen (TwoWayVerified)
            twineCord = new GameObject("LinkingTwineCord");
            twineCord.transform.SetParent(transform, false);
            twineCord.transform.localPosition = new Vector3(0f, 1.38f, 0.062f);
            AddPart(twineCord.transform, "Cord", PrimitiveType.Cube, Vector3.zero, new Vector3(0.50f, 0.032f, 0.016f), new Vector3(0f, 0f, -4f), twineMat);

            // 4. Penanda Laporan Masuk Belum Terverifikasi pada Papan Selatan (bentuk siluet pita/belah ketupat + panah gantung, terbaca grayscale)
            pendingMarkerGroup = new GameObject("PendingVerificationMarker");
            pendingMarkerGroup.transform.SetParent(transform, false);
            pendingMarkerGroup.transform.localPosition = new Vector3(0f, 1.32f, 0.056f);
            AddPart(pendingMarkerGroup.transform, "DispatchTag", PrimitiveType.Cube, new Vector3(0f, 0.04f, 0f), new Vector3(0.28f, 0.28f, 0.026f), new Vector3(0f, 0f, 45f), pendingMat);
            AddPart(pendingMarkerGroup.transform, "DispatchCore", PrimitiveType.Cube, new Vector3(0f, 0.04f, 0.016f), new Vector3(0.14f, 0.14f, 0.018f), new Vector3(0f, 0f, 45f), inkLineMat);
            AddPart(pendingMarkerGroup.transform, "SideBanner", PrimitiveType.Cube, new Vector3(0.62f, 0.14f, 0f), new Vector3(0.16f, 0.34f, 0.04f), Vector3.zero, pendingMat);
            AddPart(pendingMarkerGroup.transform, "SideBannerStripe", PrimitiveType.Cube, new Vector3(0.62f, 0.14f, 0.024f), new Vector3(0.12f, 0.06f, 0.014f), Vector3.zero, inkLineMat);

            // 5. Penanda Verifikasi Dua Arah pada balok atas papan (siluet puncak berlian + palang kembar, terbaca >= 6m & grayscale)
            verifiedCrestGroup = new GameObject("TwoWayVerifiedCrest");
            verifiedCrestGroup.transform.SetParent(transform, false);
            verifiedCrestGroup.transform.localPosition = new Vector3(0f, 2.08f, 0.02f);
            AddPart(verifiedCrestGroup.transform, "CrestDiamond", PrimitiveType.Cube, Vector3.zero, new Vector3(0.28f, 0.28f, 0.06f), new Vector3(0f, 0f, 45f), crestMat);
            AddPart(verifiedCrestGroup.transform, "CrestBarLeft", PrimitiveType.Cube, new Vector3(-0.34f, -0.02f, 0f), new Vector3(0.28f, 0.07f, 0.05f), Vector3.zero, crestMat);
            AddPart(verifiedCrestGroup.transform, "CrestBarRight", PrimitiveType.Cube, new Vector3(0.34f, -0.02f, 0f), new Vector3(0.28f, 0.07f, 0.05f), Vector3.zero, crestMat);
            AddPart(verifiedCrestGroup.transform, "CrestCenterSeal", PrimitiveType.Cylinder, new Vector3(0f, 0f, 0.035f), new Vector3(0.11f, 0.018f, 0.11f), new Vector3(90f, 0f, 0f), sealMat);

            // 6. Penanda tambatan tali pada sisi tiang kiri saat RopeInstalled (siluet simpul tali terpasang, terbaca grayscale)
            Material ropeBadgeMat = MakeMat(litShader, new Color(0.76f, 0.65f, 0.43f, 1f));
            ropeInstalledEmblemGroup = new GameObject("RopeInstalledEmblem");
            ropeInstalledEmblemGroup.transform.SetParent(transform, false);
            ropeInstalledEmblemGroup.transform.localPosition = new Vector3(-0.54f, 1.46f, 0f);
            AddPart(ropeInstalledEmblemGroup.transform, "RopeCoilTop", PrimitiveType.Cylinder, new Vector3(0f, 0.07f, 0f), new Vector3(0.22f, 0.035f, 0.22f), Vector3.zero, ropeBadgeMat);
            AddPart(ropeInstalledEmblemGroup.transform, "RopeCoilMid", PrimitiveType.Cylinder, new Vector3(0f, 0f, 0f), new Vector3(0.23f, 0.035f, 0.23f), Vector3.zero, ropeBadgeMat);
            AddPart(ropeInstalledEmblemGroup.transform, "RopeCoilBot", PrimitiveType.Cylinder, new Vector3(0f, -0.07f, 0f), new Vector3(0.22f, 0.035f, 0.22f), Vector3.zero, ropeBadgeMat);
            AddPart(ropeInstalledEmblemGroup.transform, "RopeKnotTag", PrimitiveType.Cube, new Vector3(-0.11f, -0.13f, 0.03f), new Vector3(0.06f, 0.18f, 0.06f), new Vector3(0f, 0f, 14f), ropeBadgeMat);

            PropMeshBatch.Build(transform);
            PropMeshBatch.Build(parchmentLeft.transform);
            PropMeshBatch.Build(parchmentRight.transform);
            PropMeshBatch.Build(pendingMarkerGroup.transform);
            PropMeshBatch.Build(verifiedCrestGroup.transform);
            PropMeshBatch.Build(ropeInstalledEmblemGroup.transform);
            EnsureHighlightRing(0.95f, 0.03f);
            Physics.SyncTransforms();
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

        private static void AddPart(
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

        private void EnsureHighlightRing(float outerRadius, float localY)
        {
            if (highlightRingObj != null)
                return;

            float innerRadius = outerRadius * 0.84f;
            highlightRingMesh = BuildRingMesh("BoardHighlightRingMesh", innerRadius, outerRadius, 32);

            Shader shader = Shader.Find("Raveldis/P1/TransparentUnlit");
            if (shader == null) shader = Shader.Find("Raveldis/P1/Lit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");

            if (shader != null)
            {
                highlightRingMaterial = new Material(shader);
                Color tint = new Color(0.894f, 0.765f, 0.451f, 0.48f);
                if (highlightRingMaterial.HasProperty(BaseColorId)) highlightRingMaterial.SetColor(BaseColorId, tint);
                if (highlightRingMaterial.HasProperty(ColorId)) highlightRingMaterial.SetColor(ColorId, tint);
            }

            highlightRingObj = new GameObject("BoardHighlightRing");
            highlightRingObj.layer = 2; // Ignore Raycast
            highlightRingObj.transform.SetParent(transform, false);
            highlightRingObj.transform.localPosition = new Vector3(0f, localY, 0f);
            highlightRingObj.transform.localRotation = Quaternion.identity;
            highlightRingObj.transform.localScale = Vector3.one;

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
            if (highlightRingObj != null) Destroy(highlightRingObj);
            if (highlightRingMesh != null) Destroy(highlightRingMesh);
            if (highlightRingMaterial != null) Destroy(highlightRingMaterial);
            for (int i = 0; i < ownedMaterials.Count; i++)
            {
                if (ownedMaterials[i] != null)
                    Destroy(ownedMaterials[i]);
            }
            ownedMaterials.Clear();
        }
    }
}
