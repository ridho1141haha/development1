using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Raveldis.P2A.Interaction
{
    /// <summary>
    /// Target inspeksi baca-saja (read-only) untuk objek lingkungan P2A.2.
    /// Menyediakan highlight visual halus (zero per-frame heap allocation) dan feedback naratif singkat.
    /// Tidak memiliki quest, reward, inventory, ataupun persistensi.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class InspectablePropTarget : MonoBehaviour, IInteractableTarget
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private string targetId = string.Empty;
        private string verbLabel = "Periksa";
        private string targetLabel = "Objek";
        private string inspectionMessage = string.Empty;
        private float enterRadius = InteractionResolver.DefaultEnterRadius;
        private float exitRadius = InteractionResolver.DefaultExitRadius;
        private float priorityBias;
        private Vector3 localInteractionOffset = new Vector3(0f, 0.9f, 0f);
        private Collider targetCollider;
        private Transform targetRoot;
        private Action<InspectablePropTarget> onInspected;

        private GameObject highlightRingObj;
        private Mesh highlightRingMesh;
        private Material highlightRingMaterial;
        private Renderer highlightRingRenderer;
        private MaterialPropertyBlock highlightProps;
        private bool isFocused;
        private int inspectionCount;

        public string TargetId => targetId;
        public Vector3 InteractionPoint => (targetRoot != null ? targetRoot : transform).TransformPoint(localInteractionOffset);
        public float EnterRadius => enterRadius;
        public float ExitRadius => exitRadius;
        public float PriorityBias => priorityBias;
        public Collider TargetCollider => targetCollider;
        public Transform TargetRoot => targetRoot != null ? targetRoot : transform;
        public bool IsEnabled => isActiveAndEnabled;
        public string InspectionMessage => inspectionMessage;
        public bool IsFocused => isFocused;
        public int InspectionCount => inspectionCount;

        public void Configure(
            string id,
            string verb,
            string label,
            string narrativeMessage,
            Vector3 localOffset,
            Collider colliderRef,
            Transform propRoot,
            Action<InspectablePropTarget> inspectedCallback,
            float enterRadiusValue = InteractionResolver.DefaultEnterRadius,
            float exitRadiusValue = InteractionResolver.DefaultExitRadius,
            float bias = 0f,
            float highlightRadius = 0.85f,
            float highlightLocalY = 0.03f)
        {
            targetId = id ?? string.Empty;
            verbLabel = string.IsNullOrWhiteSpace(verb) ? "Periksa" : verb;
            targetLabel = label ?? string.Empty;
            inspectionMessage = narrativeMessage ?? string.Empty;
            localInteractionOffset = localOffset;
            targetCollider = colliderRef;
            targetRoot = propRoot != null ? propRoot : transform;
            onInspected = inspectedCallback;
            enterRadius = enterRadiusValue > 0f ? enterRadiusValue : InteractionResolver.DefaultEnterRadius;
            exitRadius = exitRadiusValue >= enterRadius ? exitRadiusValue : Mathf.Max(enterRadius, InteractionResolver.DefaultExitRadius);
            priorityBias = bias;

            EnsureHighlightRing(highlightRadius, highlightLocalY);
            SetFocused(false);
        }

        public bool CanInteract(in InteractionContext context)
        {
            return isActiveAndEnabled && !string.IsNullOrEmpty(targetId);
        }

        public string GetVerbLabel(in InteractionContext context) => verbLabel;

        public string GetTargetLabel(in InteractionContext context) => targetLabel;

        public void Execute(in InteractionContext context)
        {
            inspectionCount++;
            onInspected?.Invoke(this);
        }

        public void SetFocused(bool focused)
        {
            if (isFocused == focused && highlightRingObj != null && highlightRingObj.activeSelf == focused)
                return;

            isFocused = focused;
            if (highlightRingObj != null && highlightRingObj.activeSelf != focused)
                highlightRingObj.SetActive(focused);
        }

        /// <summary>
        /// Pembaruan visual highlight halus tanpa alokasi heap setiap frame.
        /// </summary>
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

        private void EnsureHighlightRing(float outerRadius, float localY)
        {
            if (highlightRingObj != null)
                return;

            float safeOuter = Mathf.Max(0.35f, outerRadius);
            float innerRadius = safeOuter * 0.84f;
            highlightRingMesh = BuildRingMesh("InspectHighlightRingMesh", innerRadius, safeOuter, 32);

            Shader shader = Shader.Find("Raveldis/P1/TransparentUnlit");
            if (shader == null) shader = Shader.Find("Raveldis/P1/Lit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");

            if (shader != null)
            {
                highlightRingMaterial = new Material(shader);
                Color baseTint = new Color(0.894f, 0.765f, 0.451f, 0.48f);
                if (highlightRingMaterial.HasProperty(BaseColorId))
                    highlightRingMaterial.SetColor(BaseColorId, baseTint);
                if (highlightRingMaterial.HasProperty(ColorId))
                    highlightRingMaterial.SetColor(ColorId, baseTint);
            }

            highlightRingObj = new GameObject("InspectHighlightRing");
            highlightRingObj.layer = 2; // Ignore Raycast
            highlightRingObj.transform.SetParent(TargetRoot, false);
            highlightRingObj.transform.localPosition = new Vector3(0f, localY, 0f);
            highlightRingObj.transform.localRotation = Quaternion.identity;
            highlightRingObj.transform.localScale = Vector3.one;

            var mf = highlightRingObj.AddComponent<MeshFilter>();
            mf.sharedMesh = highlightRingMesh;

            var mr = highlightRingObj.AddComponent<MeshRenderer>();
            if (highlightRingMaterial != null)
                mr.sharedMaterial = highlightRingMaterial;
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
            if (highlightRingObj != null)
                Destroy(highlightRingObj);
            if (highlightRingMesh != null)
                Destroy(highlightRingMesh);
            if (highlightRingMaterial != null)
                Destroy(highlightRingMaterial);
        }
    }
}
