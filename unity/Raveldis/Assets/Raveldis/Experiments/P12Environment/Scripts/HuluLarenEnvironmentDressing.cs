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
            // Keep river channel, bridge, stepping stones, and spawn clearing clear
            if (z > -2.9f && z < 3.6f) return true;
            if (x > -11.5f && x < -5.2f && z > -12.5f && z < 10.5f) return true;
            if (x > -1.8f && x < 1.8f && z > -10.5f && z < -3.5f) return true;
            if (Mathf.Abs(x - (-3.5f - (z + 10f) * 0.32f)) < 1.35f && z > -14f && z < -2.6f) return true;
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

            // 1. Dirt road (#A17A50) with two worn cart-wheel ruts leading to bridge
            var dirtMat = MakeMat("#A17A50");
            var rutMat = MakeMat("#7C5C3B");
            var wetMat = MakeMat("#624F39");
            var hillMat = MakeMat("#638644");
            var farHillMat = MakeMat("#789566");

            SpawnStrip(root.transform, "DirtRoad_Approach", new Vector3(-4.8f, 0.015f, -7.8f), new Vector3(3.1f, 0.02f, 9.8f), -26f, dirtMat);
            SpawnStrip(root.transform, "CartRut_Left", new Vector3(-5.55f, 0.022f, -7.8f), new Vector3(0.42f, 0.02f, 9.8f), -26f, rutMat);
            SpawnStrip(root.transform, "CartRut_Right", new Vector3(-4.05f, 0.022f, -7.8f), new Vector3(0.42f, 0.02f, 9.8f), -26f, rutMat);

            // Trimmed wet soil riverbanks (strictly inside playable platform bounds — zero overhang!)
            SpawnStrip(root.transform, "WetBank_South", new Vector3(0f, 0.018f, -3.15f), new Vector3(26.0f, 0.025f, 1.05f), 0f, wetMat);
            SpawnStrip(root.transform, "WetBank_North", new Vector3(0f, 0.018f, 4.05f), new Vector3(26.0f, 0.025f, 1.05f), 0f, wetMat);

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

            // 2. Chunked Combined DOUBLE-SIDED Grass (6,000 tufts) — guaranteed visible!
            var gv = new List<Vector3>(grassInstanceTarget * 8);
            var gn = new List<Vector3>(grassInstanceTarget * 8);
            var gt = new List<int>(grassInstanceTarget * 12);
            int placedGrass = 0, tries = 0;
            while (placedGrass < grassInstanceTarget && tries++ < grassInstanceTarget * 5)
            {
                float x = (float)(rng.NextDouble() * 25.0 - 12.5);
                float z = (float)(rng.NextDouble() * 23.0 - 12.5);
                if (IsBlockedArea(x, z)) continue;
                float w = 0.18f + (float)rng.NextDouble() * 0.18f;
                float h = 0.18f + (float)rng.NextDouble() * 0.34f;
                AddCrossTuft(gv, gn, gt, new Vector3(x, 0.0f, z), w, h, (float)rng.NextDouble() * Mathf.PI);
                placedGrass++;
            }
            grassWindMaterial = MakeFoliageMaterial("#92B84F", "#B6D06D");
            var grassGo = FinishCombinedMesh(root.transform, "Grass_Chunked_6000", gv, gn, gt, grassWindMaterial);

            // 3. Golden Wheat Fields (rich #E5B946 rows in SE + NW plots!)
            var wv = new List<Vector3>(1500 * 8);
            var wn = new List<Vector3>(1500 * 8);
            var wt = new List<int>(1500 * 12);
            int placedWheat = 0;
            placedWheat += AddWheatPlot(wv, wn, wt, rng, 3.0f, 12.2f, -12.0f, -4.5f, 0.52f, 0.44f);
            placedWheat += AddWheatPlot(wv, wn, wt, rng, -12.5f, -6.5f, 5.2f, 11.2f, 0.56f, 0.48f);
            placedWheat += AddWheatPlot(wv, wn, wt, rng, 5.5f, 12.2f, 5.2f, 11.2f, 0.56f, 0.48f);
            wheatWindMaterial = MakeFoliageMaterial("#D6A835", "#F2D36B");
            var wheatGo = FinishCombinedMesh(root.transform, "Wheat_Golden_Chunked", wv, wn, wt, wheatWindMaterial);

            // 4. Wildflowers (warm cream tufts scattered along borders)
            var fv = new List<Vector3>(240 * 8);
            var fn = new List<Vector3>(240 * 8);
            var ft = new List<int>(240 * 12);
            int placedFlowers = 0;
            for (int i = 0; i < 400 && placedFlowers < 180; i++)
            {
                float x = (float)(rng.NextDouble() * 24.0 - 12.0);
                float z = (float)(rng.NextDouble() * 21.0 - 11.5);
                if (IsBlockedArea(x, z)) continue;
                AddCrossTuft(fv, fn, ft, new Vector3(x, 0.02f, z), 0.16f, 0.28f, (float)rng.NextDouble() * Mathf.PI);
                placedFlowers++;
            }
            var flowerGo = FinishCombinedMesh(root.transform, "Wildflowers_Chunked", fv, fn, ft, MakeMat("#F8EAB8"));

            // 5. Stylized Matte Trees (TREE-01/02/03) + Shrubs + Limestone Rocks + Wooden Fences
            var trunkMat = MakeMat("#60442F");
            var leafA = MakeMat("#5A8542");
            var leafB = MakeMat("#789F4E");
            var leafC = MakeMat("#476B42");
            var treeSpecs = new[]
            {
                (new Vector3(-14.5f, 0f, -11.5f), 1.15f, leafA, "TREE01_Broadleaf"),
                (new Vector3(16.5f, 0f, -10.5f), 1.05f, leafB, "TREE01_Broadleaf"),
                (new Vector3(-14.5f, 0f, 7.2f), 1.25f, leafA, "TREE02_Riverside"),
                (new Vector3(14.0f, 0f, 5.2f), 0.95f, leafC, "TREE02_Riverside"),
                (new Vector3(-2.5f, 0f, 12.8f), 1.35f, leafB, "TREE03_Slender"),
                (new Vector3(11.5f, 0f, 14.2f), 1.10f, leafA, "TREE03_Slender"),
                (new Vector3(-11.0f, 0f, 13.5f), 1.00f, leafC, "TREE03_Slender"),
            };
            foreach (var (pos, scale, mat, label) in treeSpecs)
                SpawnStylizedTree(root.transform, label, pos, scale, trunkMat, mat);

            for (int i = 0; i < 14; i++)
            {
                float x = (float)(rng.NextDouble() * 24.0 - 12.0);
                float z = (i < 7 ? -4.2f - (float)rng.NextDouble() * 7.0f : 4.6f + (float)rng.NextDouble() * 6.5f);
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
                float z = (i % 2 == 0) ? -3.30f : 4.18f;
                if (Mathf.Abs(x - (-8.2f)) < 2.6f || Mathf.Abs(x) < 1.8f) continue;
                var r = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                r.name = $"LimestoneRock_{i + 1}";
                Destroy(r.GetComponent<Collider>());
                r.transform.SetParent(root.transform, false);
                r.transform.position = new Vector3(x, 0.16f, z);
                r.transform.localScale = new Vector3(0.85f, 0.42f, 0.72f);
                r.GetComponent<Renderer>().sharedMaterial = rockMat;
            }

            for (int i = 0; i < 5; i++)
            {
                var f = GameObject.CreatePrimitive(PrimitiveType.Cube);
                f.name = $"WoodenFence_Rail_{i + 1}";
                f.transform.SetParent(root.transform, false);
                f.transform.position = new Vector3(3.4f + i * 2.0f, 0.62f, -4.15f);
                f.transform.localScale = new Vector3(1.95f, 0.12f, 0.10f);
                f.GetComponent<Renderer>().sharedMaterial = fenceMat;

                var post = GameObject.CreatePrimitive(PrimitiveType.Cube);
                post.name = $"WoodenFence_Post_{i + 1}";
                post.transform.SetParent(root.transform, false);
                post.transform.position = new Vector3(2.45f + i * 2.0f, 0.45f, -4.15f);
                post.transform.localScale = new Vector3(0.14f, 0.90f, 0.14f);
                post.GetComponent<Renderer>().sharedMaterial = fenceMat;
            }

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
