using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Profiling;
using UnityEngine.Rendering;

namespace Raveldis.Experiments.P12Environment
{
    /// <summary>
    /// P1.2-006B Polished Hulu Laren Environment Dressing (Hybrid B+E, deterministic seed=42).
    /// Root-cause fix: uses chunked combined double-sided 3D meshes (100% guaranteed visible on D3D11/Android,
    /// zero shader stripping!) for 6,000 grass tufts, golden wheat rows, and wildflowers, with live GPU-friendly
    /// vertex sway toggleable via [G]. Trims WetBank strips cleanly to platform bounds!
    /// </summary>
    public sealed class HuluLarenEnvironmentDressing : MonoBehaviour
    {
        public GameObject modularFencePrefab;
        public GameObject limestoneRockPrefab;
        public Material foliageWindMaterial;
        public int grassInstanceTarget = 6000;
        public int wheatInstanceTarget = 1800;
        public bool windEnabled = true;

        private Material grassWindMaterial, wheatWindMaterial;
        private Shader litShader;
        private GameObject environmentRoot;
        private readonly List<Material> runtimeMaterials = new List<Material>();
        private readonly List<Mesh> runtimeMeshes = new List<Mesh>();

        void Start()
        {
            litShader = Shader.Find("Raveldis/P1/Lit");
            if (litShader == null) litShader = Shader.Find("Universal Render Pipeline/Lit");
            BuildEnvironment();

            if (Array.Exists(Environment.GetCommandLineArgs(), a => a == "-captureEnv"))
                StartCoroutine(CaptureEnvRoutine());
        }

        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.gKey.wasPressedThisFrame)
            {
                windEnabled = !windEnabled;
                ApplyWindState();
            }
        }

        private Material MakeMat(string hex, float smoothness = 0.05f)
        {
            var m = new Material(litShader);
            if (ColorUtility.TryParseHtmlString(hex, out Color c))
            {
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            }
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            runtimeMaterials.Add(m);
            return m;
        }

        private bool IsBlockedArea(float x, float z)
        {
            // Keep entire GrayboxWorld river channel Z=[-5..5] + wet bank borders completely free of floating foliage
            if (z > -5.75f && z < 5.75f) return true;
            // Keep outside playable ground clear
            if (Mathf.Abs(x) > 13.3f || Mathf.Abs(z) > 14.2f) return true;
            // Keep bridge approach corridor clear on both banks
            if (x > -8.9f && x < -5.1f && z > -13.5f && z < 11.5f) return true;
            // Keep south spawn clearing clear
            if (x > -1.9f && x < 1.9f && z > -10.8f && z < -5.2f) return true;
            // Keep windmill foundation pad clear
            if (x > 0.8f && x < 5.8f && z > 6.0f && z < 11.4f) return true;
            // Keep dirt road approach corridor clear (from (-3.8, -12.6) to (-7.0, -5.2))
            if (z > -13.2f && z < -5.0f)
            {
                float roadCenterX = -5.4f + (z + 8.9f) * (-3.2f / 7.4f);
                if (Mathf.Abs(x - roadCenterX) < 1.85f) return true;
            }
            return false;
        }

        private void AddCrossTuft(List<Vector3> verts, List<Vector3> norms, List<int> tris, Vector3 pos, float w, float h, float yawRad)
        {
            int b = verts.Count;
            float hw = w * 0.5f;
            float c = Mathf.Cos(yawRad), s = Mathf.Sin(yawRad);

            // Quad 1 (double-sided tapered blade)
            Vector3 p0 = pos + new Vector3(-hw * c, 0f, -hw * s);
            Vector3 p1 = pos + new Vector3( hw * c, 0f,  hw * s);
            Vector3 p2 = pos + new Vector3( hw * 0.25f * c, h,  hw * 0.25f * s);
            Vector3 p3 = pos + new Vector3(-hw * 0.25f * c, h, -hw * 0.25f * s);
            verts.Add(p0); verts.Add(p1); verts.Add(p2); verts.Add(p3);
            Vector3 n1 = Vector3.up;
            for (int i = 0; i < 4; i++) norms.Add(n1);
            tris.Add(b); tris.Add(b+2); tris.Add(b+1);
            tris.Add(b); tris.Add(b+3); tris.Add(b+2);
            tris.Add(b); tris.Add(b+1); tris.Add(b+2);
            tris.Add(b); tris.Add(b+2); tris.Add(b+3);

            // Quad 2 (perpendicular cross blade)
            int b2 = verts.Count;
            Vector3 q0 = pos + new Vector3( hw * s, 0f, -hw * c);
            Vector3 q1 = pos + new Vector3(-hw * s, 0f,  hw * c);
            Vector3 q2 = pos + new Vector3(-hw * 0.25f * s, h,  hw * 0.25f * c);
            Vector3 q3 = pos + new Vector3( hw * 0.25f * s, h, -hw * 0.25f * c);
            verts.Add(q0); verts.Add(q1); verts.Add(q2); verts.Add(q3);
            for (int i = 0; i < 4; i++) norms.Add(n1);
            tris.Add(b2); tris.Add(b2+2); tris.Add(b2+1);
            tris.Add(b2); tris.Add(b2+3); tris.Add(b2+2);
            tris.Add(b2); tris.Add(b2+1); tris.Add(b2+2);
            tris.Add(b2); tris.Add(b2+2); tris.Add(b2+3);
        }

        private GameObject FinishCombinedMesh(Transform parent, string name, List<Vector3> verts, List<Vector3> norms, List<int> tris, Material mat)
        {
            var mesh = new Mesh { name = name };
            runtimeMeshes.Add(mesh);
            if (verts.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        private void BuildEnvironment()
        {
            environmentRoot = new GameObject("P12_HuluLaren_Dressing");
            environmentRoot.transform.SetParent(transform, false);
            var root = environmentRoot;
            var rng = new System.Random(42);

            // 1. Dirt road (#A17A50) with two worn cart-wheel ruts aligned cleanly to bridge south entrance (-7.0, -5.2)
            var dirtMat = MakeMat("#A17A50");
            var rutMat = MakeMat("#7C5C3B");
            var wetMat = MakeMat("#624F39");
            var bankWallMat = MakeMat("#584532");
            var hillMat = MakeMat("#638644");
            var farHillMat = MakeMat("#789566");

            SpawnStrip(root.transform, "DirtRoad_Approach", new Vector3(-5.4f, 0.014f, -8.9f), new Vector3(3.0f, 0.02f, 8.05f), -23.4f, dirtMat);
            SpawnStrip(root.transform, "CartRut_Left", new Vector3(-6.09f, 0.020f, -8.60f), new Vector3(0.40f, 0.02f, 8.05f), -23.4f, rutMat);
            SpawnStrip(root.transform, "CartRut_Right", new Vector3(-4.71f, 0.020f, -9.20f), new Vector3(0.40f, 0.02f, 8.05f), -23.4f, rutMat);

            // Synchronized wet soil riverbanks & earthen bank walls matching GrayboxWorld South (Z=-5) and North (Z=+5)
            // Eliminates dark gap at WetBank_South & WetBank_North from all camera angles (visual-only, zero colliders)
            SpawnStrip(root.transform, "WetBank_South", new Vector3(0f, 0.012f, -5.52f), new Vector3(28.0f, 0.024f, 1.16f), 0f, wetMat);
            SpawnStrip(root.transform, "WetBank_North", new Vector3(0f, 0.012f,  5.52f), new Vector3(28.0f, 0.024f, 1.16f), 0f, wetMat);
            SpawnStrip(root.transform, "RiverBankWall_South", new Vector3(0f, -0.35f, -5.02f), new Vector3(28.0f, 0.72f, 0.16f), 0f, bankWallMat);
            SpawnStrip(root.transform, "RiverBankWall_North", new Vector3(0f, -0.35f,  5.02f), new Vector3(28.0f, 0.72f, 0.16f), 0f, bankWallMat);

            // Distant rolling meadow skirt & background hills framing the windmill
            var skirt = GameObject.CreatePrimitive(PrimitiveType.Plane);
            skirt.name = "DistantMeadowSkirt";
            Destroy(skirt.GetComponent<Collider>());
            skirt.transform.SetParent(root.transform, false);
            skirt.transform.position = new Vector3(0f, -1.25f, 0f);
            skirt.transform.localScale = new Vector3(16f, 1f, 16f);
            skirt.GetComponent<Renderer>().sharedMaterial = hillMat;

            var hillDefs = new[]
            {
                (new Vector3(-34f, -1.5f, 38f), new Vector3(42f, 10f, 26f)),
                (new Vector3(4f, -2.0f, 48f), new Vector3(52f, 12f, 28f)),
                (new Vector3(38f, -1.5f, 34f), new Vector3(40f, 9.5f, 26f)),
                (new Vector3(-42f, -2.0f, -12f), new Vector3(30f, 7f, 34f)),
                (new Vector3(42f, -2.0f, -10f), new Vector3(30f, 7.5f, 34f)),
            };
            for (int i = 0; i < hillDefs.Length; i++)
            {
                var h = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                h.name = $"DistantHill_{i + 1}";
                Destroy(h.GetComponent<Collider>());
                h.transform.SetParent(root.transform, false);
                h.transform.position = hillDefs[i].Item1;
                h.transform.localScale = hillDefs[i].Item2;
                h.GetComponent<Renderer>().sharedMaterial = i % 2 == 0 ? hillMat : farHillMat;
            }

            // 2. Chunked Combined DOUBLE-SIDED Grass (6,000 tufts) — strictly on solid South/North banks!
            var gv = new List<Vector3>(grassInstanceTarget * 8);
            var gn = new List<Vector3>(grassInstanceTarget * 8);
            var gt = new List<int>(grassInstanceTarget * 12);
            int placedGrass = 0, tries = 0;
            while (placedGrass < grassInstanceTarget && tries++ < grassInstanceTarget * 6)
            {
                float x = (float)(rng.NextDouble() * 26.2 - 13.1);
                float z = (float)(rng.NextDouble() * 28.0 - 14.0);
                if (IsBlockedArea(x, z)) continue;
                float w = 0.18f + (float)rng.NextDouble() * 0.18f;
                float h = 0.18f + (float)rng.NextDouble() * 0.34f;
                AddCrossTuft(gv, gn, gt, new Vector3(x, 0.0f, z), w, h, (float)rng.NextDouble() * Mathf.PI);
                placedGrass++;
            }
            grassWindMaterial = MakeFoliageMaterial("#92B84F", "#B6D06D");
            var grassGo = FinishCombinedMesh(root.transform, "Grass_Chunked_6000", gv, gn, gt, grassWindMaterial);

            // 3. Golden Wheat Fields (rich #E5B946 rows strictly inside solid SE, NW, and NE plots!)
            var wv = new List<Vector3>(1500 * 8);
            var wn = new List<Vector3>(1500 * 8);
            var wt = new List<int>(1500 * 12);
            int placedWheat = 0;
            placedWheat += AddWheatPlot(wv, wn, wt, rng, 3.0f, 12.6f, -13.2f, -6.25f, 0.52f, 0.44f);
            placedWheat += AddWheatPlot(wv, wn, wt, rng, -12.6f, -8.8f, 6.25f, 13.2f, 0.56f, 0.48f);
            placedWheat += AddWheatPlot(wv, wn, wt, rng, 6.0f, 12.6f, 6.25f, 13.2f, 0.56f, 0.48f);
            wheatWindMaterial = MakeFoliageMaterial("#D6A835", "#F2D36B");
            var wheatGo = FinishCombinedMesh(root.transform, "Wheat_Golden_Chunked", wv, wn, wt, wheatWindMaterial);

            // 4. Wildflowers (warm cream tufts scattered along borders)
            var fv = new List<Vector3>(240 * 8);
            var fn = new List<Vector3>(240 * 8);
            var ft = new List<int>(240 * 12);
            int placedFlowers = 0;
            for (int i = 0; i < 600 && placedFlowers < 180; i++)
            {
                float x = (float)(rng.NextDouble() * 25.6 - 12.8);
                float z = (float)(rng.NextDouble() * 27.0 - 13.5);
                if (IsBlockedArea(x, z)) continue;
                AddCrossTuft(fv, fn, ft, new Vector3(x, 0.02f, z), 0.16f, 0.28f, (float)rng.NextDouble() * Mathf.PI);
                placedFlowers++;
            }
            var flowerGo = FinishCombinedMesh(root.transform, "Wildflowers_Chunked", fv, fn, ft, MakeMat("#F8EAB8"));

            // 5. Stylized Matte Trees (grounded solidly on banks or DistantMeadowSkirt — zero floating trunks!)
            var trunkMat = MakeMat("#60442F");
            var leafA = MakeMat("#5A8542");
            var leafB = MakeMat("#789F4E");
            var leafC = MakeMat("#476B42");
            var treeSpecs = new[]
            {
                (new Vector3(-13.0f, 0f, -12.2f), 1.15f, leafA, "TREE01_Broadleaf"),
                (new Vector3( 16.5f, -1.25f, -10.5f), 1.25f, leafB, "TREE01_Broadleaf"),
                (new Vector3(-13.0f, 0f,  9.2f), 1.20f, leafA, "TREE02_Riverside"),
                (new Vector3( 15.5f, -1.25f,  7.0f), 1.15f, leafC, "TREE02_Riverside"),
                (new Vector3( -2.5f, 0f, 13.2f), 1.30f, leafB, "TREE03_Slender"),
                (new Vector3( 11.8f, 0f, 13.6f), 1.10f, leafA, "TREE03_Slender"),
                (new Vector3(-11.2f, 0f, 13.4f), 1.00f, leafC, "TREE03_Slender"),
            };
            foreach (var (pos, scale, mat, label) in treeSpecs)
                SpawnStylizedTree(root.transform, label, pos, scale, trunkMat, mat);

            for (int i = 0; i < 14; i++)
            {
                float x = (float)(rng.NextDouble() * 24.0 - 12.0);
                float z = (i < 7 ? -6.3f - (float)rng.NextDouble() * 6.8f : 6.3f + (float)rng.NextDouble() * 6.8f);
                if (IsBlockedArea(x, z)) continue;
                var sh = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sh.name = $"Shrub_{i + 1}";
                Destroy(sh.GetComponent<Collider>());
                sh.transform.SetParent(root.transform, false);
                sh.transform.position = new Vector3(x, 0.35f, z);
                float sr = 0.65f + (float)rng.NextDouble() * 0.55f;
                sh.transform.localScale = new Vector3(sr * 1.25f, sr * 0.85f, sr * 1.1f);
                sh.GetComponent<Renderer>().sharedMaterial = i % 2 == 0 ? leafB : leafC;
            }

            var rockMat = MakeMat("#B8AD91");
            var fenceMat = MakeMat("#7C5C3E");
            for (int i = 0; i < 8; i++)
            {
                float x = -11.5f + i * 3.3f;
                float z = (i % 2 == 0) ? -5.55f : 5.55f;
                if (Mathf.Abs(x - (-7.0f)) < 2.2f || Mathf.Abs(x) < 1.8f) continue;
                var r = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                r.name = $"LimestoneRock_{i + 1}";
                Destroy(r.GetComponent<Collider>());
                r.transform.SetParent(root.transform, false);
                r.transform.position = new Vector3(x, 0.16f, z);
                r.transform.localScale = new Vector3(0.85f, 0.42f, 0.72f);
                r.GetComponent<Renderer>().sharedMaterial = rockMat;
            }

            // Wooden fence cleanly on South bank behind WetBank_South (Z = -5.65, zero river overhang)
            for (int i = 0; i < 5; i++)
            {
                var f = GameObject.CreatePrimitive(PrimitiveType.Cube);
                f.name = $"WoodenFence_Rail_{i + 1}";
                f.transform.SetParent(root.transform, false);
                f.transform.position = new Vector3(3.4f + i * 2.0f, 0.62f, -5.65f);
                f.transform.localScale = new Vector3(1.95f, 0.12f, 0.10f);
                f.GetComponent<Renderer>().sharedMaterial = fenceMat;

                var post = GameObject.CreatePrimitive(PrimitiveType.Cube);
                post.name = $"WoodenFence_Post_{i + 1}";
                post.transform.SetParent(root.transform, false);
                post.transform.position = new Vector3(2.45f + i * 2.0f, 0.45f, -5.65f);
                post.transform.localScale = new Vector3(0.14f, 0.90f, 0.14f);
                post.GetComponent<Renderer>().sharedMaterial = fenceMat;
            }

            // Low visual wooden perimeter markers along outer playable boundary (visual-only; physics handled by GrayboxWorld.WorldBoundaries)
            BuildPerimeterBoundaryVisuals(root.transform, fenceMat);
            if (gameObject.scene.name == "HuluLaren_P12_RC1")
                Raveldis.P2A.Discovery.PropMeshBatch.Build(root.transform, includeDescendants: true,
                    zoneLength: 10f, zoneWidth: 10f);

            Debug.Log($"[RAVELDIS_ENV] BUILT_CHUNKED | grass={placedGrass} | wheat={placedWheat} | flowers={placedFlowers} | trees={treeSpecs.Length} | wind={windEnabled}");
            ApplyWindState();
        }

        private Material MakeFoliageMaterial(string baseColor, string tipColor)
        {
            Material material = foliageWindMaterial != null
                ? new Material(foliageWindMaterial)
                : new Material(litShader);
            if (ColorUtility.TryParseHtmlString(baseColor, out Color baseTint) && material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", baseTint);
            if (ColorUtility.TryParseHtmlString(tipColor, out Color tipTint) && material.HasProperty("_TipColor"))
                material.SetColor("_TipColor", tipTint);
            if (material.HasProperty("_HeightScale"))
                material.SetFloat("_HeightScale", baseColor == "#92B84F" ? 2.2f : 1.0f);
            runtimeMaterials.Add(material);
            return material;
        }

        private void ApplyWindState()
        {
            float speed = windEnabled ? 1.65f : 0f;
            if (grassWindMaterial != null && grassWindMaterial.HasProperty("_WindSpeed"))
                grassWindMaterial.SetFloat("_WindSpeed", speed);
            if (wheatWindMaterial != null && wheatWindMaterial.HasProperty("_WindSpeed"))
                wheatWindMaterial.SetFloat("_WindSpeed", speed);
        }

        private void OnDestroy()
        {
            if (environmentRoot != null)
                Destroy(environmentRoot);
            for (int i = 0; i < runtimeMeshes.Count; i++)
                if (runtimeMeshes[i] != null) Destroy(runtimeMeshes[i]);
            for (int i = 0; i < runtimeMaterials.Count; i++)
                if (runtimeMaterials[i] != null) Destroy(runtimeMaterials[i]);
        }

        private int AddWheatPlot(List<Vector3> v, List<Vector3> n, List<int> t, System.Random rng, float xMin, float xMax, float zMin, float zMax, float rowStep, float colStep)
        {
            int count = 0;
            for (float z = zMin; z <= zMax; z += rowStep)
            {
                for (float x = xMin; x <= xMax; x += colStep)
                {
                    float jx = (float)(rng.NextDouble() * 0.12 - 0.06);
                    float jz = (float)(rng.NextDouble() * 0.10 - 0.05);
                    float h = 0.72f + (float)rng.NextDouble() * 0.38f;
                    AddCrossTuft(v, n, t, new Vector3(x + jx, 0f, z + jz), 0.30f, h, (float)rng.NextDouble() * Mathf.PI);
                    count++;
                }
            }
            return count;
        }

        private void BuildPerimeterBoundaryVisuals(Transform parent, Material fenceMat)
        {
            var borderRoot = new GameObject("PerimeterBoundaryVisuals").transform;
            borderRoot.SetParent(parent, false);

            // Low rustic perimeter rails along South (Z=-14.85), North (Z=+14.85), and bank sides West/East (X=+-13.85)
            // Leaves river opening clear so water flows naturally off-map while clearly framing playable ground
            SpawnStrip(borderRoot, "PerimeterRail_South", new Vector3(0f, 0.56f, -14.85f), new Vector3(27.7f, 0.10f, 0.10f), 0f, fenceMat);
            SpawnStrip(borderRoot, "PerimeterRail_North", new Vector3(0f, 0.56f,  14.85f), new Vector3(27.7f, 0.10f, 0.10f), 0f, fenceMat);
            SpawnStrip(borderRoot, "PerimeterRail_WestSouth", new Vector3(-13.85f, 0.56f, -10.0f), new Vector3(0.10f, 0.10f, 9.7f), 0f, fenceMat);
            SpawnStrip(borderRoot, "PerimeterRail_WestNorth", new Vector3(-13.85f, 0.56f,  10.0f), new Vector3(0.10f, 0.10f, 9.7f), 0f, fenceMat);
            SpawnStrip(borderRoot, "PerimeterRail_EastSouth", new Vector3( 13.85f, 0.56f, -10.0f), new Vector3(0.10f, 0.10f, 9.7f), 0f, fenceMat);
            SpawnStrip(borderRoot, "PerimeterRail_EastNorth", new Vector3( 13.85f, 0.56f,  10.0f), new Vector3(0.10f, 0.10f, 9.7f), 0f, fenceMat);

            for (float x = -13.85f; x <= 13.9f; x += 3.46f)
            {
                SpawnStrip(borderRoot, "PerimeterPost_S", new Vector3(x, 0.40f, -14.85f), new Vector3(0.14f, 0.80f, 0.14f), 0f, fenceMat);
                SpawnStrip(borderRoot, "PerimeterPost_N", new Vector3(x, 0.40f,  14.85f), new Vector3(0.14f, 0.80f, 0.14f), 0f, fenceMat);
            }
            for (float z = -14.85f; z <= -5.2f; z += 3.2f)
            {
                SpawnStrip(borderRoot, "PerimeterPost_WS", new Vector3(-13.85f, 0.40f, z), new Vector3(0.14f, 0.80f, 0.14f), 0f, fenceMat);
                SpawnStrip(borderRoot, "PerimeterPost_ES", new Vector3( 13.85f, 0.40f, z), new Vector3(0.14f, 0.80f, 0.14f), 0f, fenceMat);
            }
            for (float z = 5.2f; z <= 14.9f; z += 3.2f)
            {
                SpawnStrip(borderRoot, "PerimeterPost_WN", new Vector3(-13.85f, 0.40f, z), new Vector3(0.14f, 0.80f, 0.14f), 0f, fenceMat);
                SpawnStrip(borderRoot, "PerimeterPost_EN", new Vector3( 13.85f, 0.40f, z), new Vector3(0.14f, 0.80f, 0.14f), 0f, fenceMat);
            }
        }

        private void SpawnStrip(Transform parent, string name, Vector3 pos, Vector3 scale, float yaw, Material mat)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = name;
            Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.position = pos;
            g.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            g.transform.localScale = scale;
            g.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private void SpawnStylizedTree(Transform parent, string name, Vector3 pos, float s, Material trunkMat, Material leafMat)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;

            var trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(trunk.GetComponent<Collider>());
            trunk.transform.SetParent(root.transform, false);
            trunk.transform.localPosition = new Vector3(0f, 1.75f * s, 0f);
            trunk.transform.localScale = new Vector3(0.42f * s, 1.75f * s, 0.42f * s);
            trunk.GetComponent<Renderer>().sharedMaterial = trunkMat;

            var crownOffsets = new[] { new Vector3(0, 3.8f, 0), new Vector3(0.95f, 3.2f, 0.4f), new Vector3(-0.85f, 3.35f, -0.35f) };
            var crownScales = new[] { 2.45f, 1.75f, 1.65f };
            for (int i = 0; i < 3; i++)
            {
                var c = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(c.GetComponent<Collider>());
                c.transform.SetParent(root.transform, false);
                c.transform.localPosition = crownOffsets[i] * s;
                c.transform.localScale = new Vector3(crownScales[i], crownScales[i] * 0.78f, crownScales[i]) * s;
                c.GetComponent<Renderer>().sharedMaterial = leafMat;
            }
        }

        private IEnumerator CaptureEnvRoutine()
        {
            string outDir = Raveldis.P1.Diagnostics.RaveldisPathUtility.GetLocalOutputPath(@"Releases\P1.2-EnvironmentPreview02\Evidence\Screenshots");
            Directory.CreateDirectory(outDir);
            var drawRec = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            yield return new WaitForSeconds(0.9f);

            ScreenCapture.CaptureScreenshot(Path.Combine(outDir, "ENV-SS09.png"));
            yield return new WaitForSeconds(0.4f);

            float sum = 0f;
            for (int i = 0; i < 60; i++) { sum += Time.unscaledDeltaTime; yield return null; }
            float fps = 60f / Mathf.Max(0.0001f, sum);
            long dc = drawRec.Valid ? drawRec.LastValue : -1;
            drawRec.Dispose();
            Debug.Log($"[RAVELDIS_ENV_PERF] avgFps={fps:F2} | drawCalls={dc} | allocMb={Profiler.GetTotalAllocatedMemoryLong() / (1024f * 1024f):F2} | wind={windEnabled}");

            var cam = Camera.main;
            var capGo = new GameObject("EnvCapCam");
            var cap = capGo.AddComponent<Camera>();
            cap.fieldOfView = 52f;
            cap.farClipPlane = 220f;
            if (cam != null) { cam.enabled = false; cap.clearFlags = cam.clearFlags; cap.backgroundColor = cam.backgroundColor; }

            var shots = new (string name, Vector3 pos, Vector3 look)[]
            {
                ("ENV-SS04.png", new Vector3(4.5f, 2.5f, -14.2f), new Vector3(8.0f, 0.7f, -7.2f)),
                ("ENV-SS06.png", new Vector3(-3.2f, 2.6f, -13.5f), new Vector3(-6.2f, 0.2f, -4.5f)),
                ("ENV-SS12.png", new Vector3(-16.5f, 11.5f, -18.5f), new Vector3(2.0f, 0.8f, 0.5f)),
            };
            foreach (var (name, pos, look) in shots)
            {
                cap.transform.position = pos;
                cap.transform.LookAt(look);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(outDir, name));
                yield return new WaitForSeconds(0.35f);
            }

            Debug.Log("[RAVELDIS_ENV] CAPTURE_COMPLETE -> " + outDir);
            Application.Quit(0);
        }
    }
}
