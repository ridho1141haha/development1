using System;
using System.Collections.Generic;
using Raveldis.P2A.Interaction;
using UnityEngine;
using UnityEngine.Rendering;

namespace Raveldis.P2A.Discovery
{
    /// <summary>
    /// Prop Gulungan Tali P2A.4-B2 di dekat WoodenFarmCart (substitusi sementara crafting G7).
    /// - Menggunakan IInteractableTarget existing dengan TargetRoot khusus prop.
    /// - Aktif HANYA saat RouteStage == TwoWayVerified dan profil aktif belum membawa tali.
    /// - Zero-allocation pada evaluasi steady-state; seluruh resource dibersihkan pada OnDestroy.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RopePickupTarget : MonoBehaviour, IInteractableTarget
    {
        public const string RopePickupTargetId = "rope_bundle";
        private const string VerbTake = "Ambil";
        private const string LabelRopeBundle = "Gulungan Tali";

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private readonly Vector3 localInteractionOffset = new Vector3(0f, 0.56f, 0f);
        private BoxCollider targetCollider;
        private GameObject visualRoot;
        private Action<RopePickupTarget> onInteracted;
        private bool isAvailable;

        // Subtle focus highlight ring (zero-GC steady-state via MaterialPropertyBlock)
        private GameObject highlightRingObj;
        private Mesh highlightRingMesh;
        private Material highlightRingMaterial;
        private Renderer highlightRingRenderer;
        private MaterialPropertyBlock highlightProps;
        private bool isFocused;

        private readonly List<Material> ownedMaterials = new List<Material>(5);

        public string TargetId => RopePickupTargetId;
        public Vector3 InteractionPoint => transform.TransformPoint(localInteractionOffset);
        public float EnterRadius => InteractionResolver.DefaultEnterRadius;
        public float ExitRadius => InteractionResolver.DefaultExitRadius;
        // Sedikit lebih tinggi dari WoodenFarmCart (0f) agar pemain di dekat gulungan tali memilih tali secara konsisten
        public float PriorityBias => 0.08f;
        public Collider TargetCollider => targetCollider;
        public Transform TargetRoot => transform;
        public bool IsEnabled => isActiveAndEnabled && isAvailable;
        public bool IsAvailable => isAvailable;
        public bool IsFocused => isFocused;
        public string CachedVerbLabel => VerbTake;
        public string CachedTargetLabel => LabelRopeBundle;

        public void Initialize(Action<RopePickupTarget> interactedCallback)
        {
            onInteracted = interactedCallback;
            EnsureColliderAndVisuals();
            RefreshAvailability(RouteStage.Unreported, carryingRope: false);
            SetFocused(false);
        }

        public bool CanInteract(in InteractionContext context)
        {
            return isActiveAndEnabled && isAvailable;
        }

        public string GetVerbLabel(in InteractionContext context) => VerbTake;

        public string GetTargetLabel(in InteractionContext context) => LabelRopeBundle;

        public void Execute(in InteractionContext context)
        {
            if (!isAvailable)
                return;
            onInteracted?.Invoke(this);
        }

        /// <summary>
        /// Memperbarui visibilitas dan collider Gulungan Tali secara idempoten.
        /// Aktif HANYA jika RouteStage == TwoWayVerified dan profil belum membawa tali.
        /// </summary>
        public void RefreshAvailability(RouteStage stage, bool carryingRope)
        {
            bool nextAvailable = stage == RouteStage.TwoWayVerified && !carryingRope;
            if (isAvailable == nextAvailable &&
                visualRoot != null && visualRoot.activeSelf == nextAvailable &&
                targetCollider != null && targetCollider.enabled == nextAvailable)
            {
                return;
            }

            isAvailable = nextAvailable;
            if (visualRoot != null && visualRoot.activeSelf != nextAvailable)
                visualRoot.SetActive(nextAvailable);
            if (targetCollider != null && targetCollider.enabled != nextAvailable)
                targetCollider.enabled = nextAvailable;
            if (!nextAvailable)
                SetFocused(false);
        }

        public void SetFocused(bool focused)
        {
            bool effective = focused && isAvailable;
            if (isFocused == effective && highlightRingObj != null && highlightRingObj.activeSelf == effective)
                return;

            isFocused = effective;
            if (highlightRingObj != null && highlightRingObj.activeSelf != effective)
                highlightRingObj.SetActive(effective);
        }

        public void TickHighlightVisual(double timeSeconds)
        {
            if (!isFocused || !isAvailable || highlightRingRenderer == null || highlightProps == null)
                return;

            float pulse = 0.5f + 0.5f * Mathf.Sin((float)(timeSeconds * 3.2));
            float alpha = Mathf.Lerp(0.35f, 0.68f, pulse);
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
                targetCollider.center = new Vector3(0f, 0.34f, 0f);
                targetCollider.size = new Vector3(0.68f, 0.68f, 0.68f);
            }

            if (visualRoot != null)
                return;

            visualRoot = new GameObject("RopeBundleVisual");
            visualRoot.transform.SetParent(transform, false);

            Shader litShader = Shader.Find("Raveldis/P1/Lit");
            if (litShader == null) litShader = Shader.Find("Universal Render Pipeline/Lit");

            Material crateWood = MakeMat(litShader, new Color(0.46f, 0.31f, 0.19f, 1f));
            Material darkWood = MakeMat(litShader, new Color(0.30f, 0.20f, 0.12f, 1f));
            Material hempLight = MakeMat(litShader, new Color(0.80f, 0.69f, 0.47f, 1f));
            Material hempMid = MakeMat(litShader, new Color(0.70f, 0.58f, 0.38f, 1f));
            Material bindingBand = MakeMat(litShader, new Color(0.58f, 0.26f, 0.16f, 1f));

            // Peti kayu pendek sebagai alas agar gulungan tali jelas terbaca dari berbagai sudut
            AddVisualPart(visualRoot.transform, "RopeCrateBase", PrimitiveType.Cube,
                new Vector3(0f, 0.14f, 0f), new Vector3(0.62f, 0.28f, 0.56f), Vector3.zero, crateWood);
            AddVisualPart(visualRoot.transform, "RopeCrateTrim", PrimitiveType.Cube,
                new Vector3(0f, 0.29f, 0f), new Vector3(0.66f, 0.04f, 0.60f), Vector3.zero, darkWood);

            // Tumpukan tiga lapis gulungan tali rami stylized dengan tali pengikat kontras
            AddVisualPart(visualRoot.transform, "RopeCoil_Bottom", PrimitiveType.Cylinder,
                new Vector3(0f, 0.36f, 0f), new Vector3(0.52f, 0.055f, 0.52f), Vector3.zero, hempMid);
            AddVisualPart(visualRoot.transform, "RopeCoil_Middle", PrimitiveType.Cylinder,
                new Vector3(0.01f, 0.45f, -0.01f), new Vector3(0.46f, 0.055f, 0.46f), new Vector3(2f, 12f, -2f), hempLight);
            AddVisualPart(visualRoot.transform, "RopeCoil_Top", PrimitiveType.Cylinder,
                new Vector3(-0.01f, 0.53f, 0.01f), new Vector3(0.38f, 0.05f, 0.38f), new Vector3(-2f, -15f, 3f), hempMid);
            AddVisualPart(visualRoot.transform, "RopeInnerCore", PrimitiveType.Cylinder,
                new Vector3(0f, 0.47f, 0f), new Vector3(0.18f, 0.12f, 0.18f), Vector3.zero, darkWood);

            // Sabuk pengikat & ujung tali menjuntai agar siluet gulungan mudah dikenali tanpa warna
            AddVisualPart(visualRoot.transform, "RopeTieBand_L", PrimitiveType.Cube,
                new Vector3(-0.19f, 0.45f, 0f), new Vector3(0.06f, 0.22f, 0.10f), new Vector3(0f, 0f, 8f), bindingBand);
            AddVisualPart(visualRoot.transform, "RopeTieBand_R", PrimitiveType.Cube,
                new Vector3(0.19f, 0.45f, 0f), new Vector3(0.06f, 0.22f, 0.10f), new Vector3(0f, 0f, -8f), bindingBand);
            AddVisualPart(visualRoot.transform, "RopeTail_Drape", PrimitiveType.Cube,
                new Vector3(0.24f, 0.24f, 0.14f), new Vector3(0.06f, 0.28f, 0.06f), new Vector3(16f, 22f, -24f), hempLight);

            // Patok kayu kecil yang terselip di samping gulungan tali
            AddVisualPart(visualRoot.transform, "SpareAnchorPeg", PrimitiveType.Cylinder,
                new Vector3(-0.22f, 0.38f, -0.16f), new Vector3(0.07f, 0.26f, 0.07f), new Vector3(12f, 0f, 28f), darkWood);

            EnsureHighlightRing(0.68f, 0.03f);
            Physics.SyncTransforms();
        }

        private Material MakeMat(Shader shader, Color color)
        {
            if (shader == null)
                return null;
            var mat = new Material(shader);
            if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, color);
            if (mat.HasProperty(ColorId)) mat.SetColor(ColorId, color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.07f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
            ownedMaterials.Add(mat);
            return mat;
        }

        private static void AddVisualPart(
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

            float innerRadius = outerRadius * 0.82f;
            highlightRingMesh = BuildRingMesh("RopePickupHighlightRingMesh", innerRadius, outerRadius, 32);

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
            }

            highlightRingObj = new GameObject("RopePickupHighlightRing");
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
