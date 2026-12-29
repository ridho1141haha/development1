using UnityEngine;

namespace Raveldis.P1.Feedback
{
    public enum FeedbackKind
    {
        GroundDust,
        StoneContact,
        WaterSplash,
        WaterRipple,
        DiscoveryPulse
    }

    /// <summary>
    /// Pool efek ringan teralokasi awal (zero Instantiate/Destroy saat runtime).
    /// Mendaur ulang elemen tertua ketika kapasitas penuh agar tidak terjadi lonjakan memori.
    /// </summary>
    public sealed class FeedbackPool
    {
        private struct PoolItem
        {
            public bool Active;
            public FeedbackKind Kind;
            public GameObject Go;
            public Renderer Rend;
            public Vector3 StartPos;
            public Vector3 Velocity;
            public float Age;
            public float Lifetime;
            public float StartScale;
            public float EndScale;
            public Color BaseColor;
        }

        private readonly Transform root;
        private readonly PoolItem[] items;
        private readonly Material sharedMat;
        private readonly MaterialPropertyBlock propBlock = new MaterialPropertyBlock();
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private int nextRecycleCursor;

        public int Capacity => items.Length;
        public int SpawnCount { get; private set; }
        public int RecycleCount { get; private set; }

        public int ActiveCount
        {
            get
            {
                int c = 0;
                for (int i = 0; i < items.Length; i++)
                    if (items[i].Active) c++;
                return c;
            }
        }

        public FeedbackPool(Transform parent, int capacity = 24)
        {
            var container = new GameObject("P1FeedbackPool");
            container.transform.SetParent(parent, false);
            root = container.transform;

            Shader sh = Shader.Find("Raveldis/P1/TransparentUnlit");
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/Lit");
            sharedMat = sh != null ? new Material(sh) : null;
            ConfigureTransparentMaterial(sharedMat);

            int cap = Mathf.Max(4, capacity);
            items = new PoolItem[cap];

            for (int i = 0; i < cap; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                go.name = "FX_" + i;
                go.transform.SetParent(root, false);
                var col = go.GetComponent<Collider>();
                if (col != null) Object.DestroyImmediate(col);

                var rend = go.GetComponent<Renderer>();
                if (rend != null && sharedMat != null)
                {
                    rend.sharedMaterial = sharedMat;
                    rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    rend.receiveShadows = false;
                }
                go.SetActive(false);

                items[i] = new PoolItem
                {
                    Active = false,
                    Go = go,
                    Rend = rend
                };
            }
        }

        public void Spawn(
            FeedbackKind kind,
            Vector3 position,
            Vector3 velocity,
            Quaternion rotation,
            float lifetime,
            float startScale,
            float endScale,
            Color color)
        {
            int idx = FindInactiveSlot();
            if (idx < 0)
            {
                idx = nextRecycleCursor;
                nextRecycleCursor = (nextRecycleCursor + 1) % items.Length;
                RecycleCount++;
            }

            ref var it = ref items[idx];
            it.Active = true;
            it.Kind = kind;
            it.StartPos = position;
            it.Velocity = velocity;
            it.Age = 0f;
            it.Lifetime = Mathf.Max(0.05f, lifetime);
            it.StartScale = startScale;
            it.EndScale = endScale;
            it.BaseColor = color;

            it.Go.transform.SetPositionAndRotation(position, rotation);
            it.Go.transform.localScale = Vector3.one * startScale;
            it.Go.SetActive(true);
            ApplyColor(it.Rend, color);
            SpawnCount++;
        }

        public void Tick(float dt)
        {
            if (dt <= 0f) return;
            for (int i = 0; i < items.Length; i++)
            {
                ref var it = ref items[i];
                if (!it.Active) continue;

                it.Age += dt;
                if (it.Age >= it.Lifetime)
                {
                    it.Active = false;
                    it.Go.SetActive(false);
                    continue;
                }

                float t = it.Age / it.Lifetime;
                it.Go.transform.position = it.StartPos + it.Velocity * it.Age;
                float scale = Mathf.Lerp(it.StartScale, it.EndScale, t);
                it.Go.transform.localScale = Vector3.one * scale;

                Color c = it.BaseColor;
                c.a = it.BaseColor.a * (1f - t);
                ApplyColor(it.Rend, c);
            }
        }

        public int CountActiveOfKind(FeedbackKind kind)
        {
            int c = 0;
            for (int i = 0; i < items.Length; i++)
                if (items[i].Active && items[i].Kind == kind) c++;
            return c;
        }

        public void ClearAll()
        {
            for (int i = 0; i < items.Length; i++)
            {
                items[i].Active = false;
                if (items[i].Go != null) items[i].Go.SetActive(false);
            }
        }

        public void Dispose()
        {
            if (root != null) Object.DestroyImmediate(root.gameObject);
            if (sharedMat != null) Object.DestroyImmediate(sharedMat);
        }

        private int FindInactiveSlot()
        {
            for (int i = 0; i < items.Length; i++)
            {
                if (!items[i].Active)
                    return i;
            }
            return -1;
        }

        private void ApplyColor(Renderer rend, Color c)
        {
            if (rend == null) return;
            propBlock.SetColor(BaseColorId, c);
            propBlock.SetColor(ColorId, c);
            rend.SetPropertyBlock(propBlock);
        }

        private static void ConfigureTransparentMaterial(Material material)
        {
            if (material == null || material.shader.name == "Sprites/Default") return;
            if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 1f);
            if (material.HasProperty("_Blend")) material.SetFloat("_Blend", 0f);
            if (material.HasProperty("_SrcBlend")) material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (material.HasProperty("_DstBlend")) material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (material.HasProperty("_SrcBlendAlpha")) material.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            if (material.HasProperty("_DstBlendAlpha")) material.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (material.HasProperty("_ZWrite")) material.SetFloat("_ZWrite", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.DisableKeyword("_ALPHATEST_ON");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }
    }
}
