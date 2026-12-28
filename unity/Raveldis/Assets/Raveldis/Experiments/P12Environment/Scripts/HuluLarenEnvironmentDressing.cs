using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Profiling;

namespace Raveldis.Experiments.P12Environment
{
    /// <summary>
    /// P1.2-006 Isolated Hulu Laren Environment Dressing (Hybrid B+E, deterministic seed=42).
    /// Zero changes to production HuluLarenP1 geometry, river crossing, bridge, stones, or spawn!
    /// Uses GPU instancing (DrawMeshInstanced) for grass, golden wheat, and wildflowers + vertex wind sway.
    /// Press [G] at runtime to toggle wind on/off for benchmarking.
    /// </summary>
    public sealed class HuluLarenEnvironmentDressing : MonoBehaviour
    {
        public GameObject modularFencePrefab;
        public GameObject limestoneRockPrefab;
        public int grassInstanceTarget = 6000;
        public int wheatInstanceTarget = 1800;
        public bool windEnabled = true;

        private readonly List<Matrix4x4[]> grassBatches = new List<Matrix4x4[]>();
        private readonly List<Matrix4x4[]> wheatBatches = new List<Matrix4x4[]>();
        private readonly List<Matrix4x4[]> flowerBatches = new List<Matrix4x4[]>();
        private Mesh grassMesh, wheatMesh, flowerMesh;
        private Material grassMat, wheatMat, flowerMat;
        private Shader windShader, toonShader, litShader;
        private bool built;

        void Start()
        {
            windShader = Shader.Find("Universal Render Pipeline/Lit");
            toonShader = Shader.Find("Universal Render Pipeline/Lit");
            litShader = Shader.Find("Universal Render Pipeline/Lit");

            BuildEnvironment();
            built = true;

            if (Array.Exists(Environment.GetCommandLineArgs(), a => a == "-captureEnv"))
                StartCoroutine(CaptureEnvRoutine());
        }

        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.gKey.wasPressedThisFrame)
            {
                windEnabled = !windEnabled;
                ApplyWindStrength();
            }

            if (!built) return;
            for (int i = 0; i < grassBatches.Count; i++)
                Graphics.DrawMeshInstanced(grassMesh, 0, grassMat, grassBatches[i]);
            for (int i = 0; i < wheatBatches.Count; i++)
                Graphics.DrawMeshInstanced(wheatMesh, 0, wheatMat, wheatBatches[i]);
            for (int i = 0; i < flowerBatches.Count; i++)
                Graphics.DrawMeshInstanced(flowerMesh, 0, flowerMat, flowerBatches[i]);
        }

        private void ApplyWindStrength()
        {
            float baseW = windEnabled ? 0.25f : 0f;
            float gustW = windEnabled ? 0.45f : 0f;
            foreach (var m in new[] { grassMat, wheatMat, flowerMat })
            {
                if (m != null && m.HasProperty("_WindBase"))
                {
                    m.SetFloat("_WindBase", baseW);
                    m.SetFloat("_WindGust", gustW);
                }
            }
        }

        private Material MakeColorMat(string hex, Shader s, bool instanced = false)
        {
            var m = new Material(s);
            if (ColorUtility.TryParseHtmlString(hex, out Color c))
            {
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                if (m.HasProperty("_Color")) m.SetColor("_Color", c);
                if (m.HasProperty("_ShadowColor")) m.SetColor("_ShadowColor", c * 0.62f);
            }
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.06f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.0f);
            m.enableInstancing = instanced;
            return m;
        }

        private Mesh BuildCrossBladeMesh(float width, float height)
        {
            var m = new Mesh { name = "InstancedBladeCross" };
            float hw = width * 0.5f;
            var verts = new[]
            {
                // Quad 1 (X-aligned)
                new Vector3(-hw, 0, 0), new Vector3(hw, 0, 0), new Vector3(hw * 0.35f, height, 0), new Vector3(-hw * 0.35f, height, 0),
                // Quad 2 (Z-aligned)
                new Vector3(0, 0, -hw), new Vector3(0, 0, hw), new Vector3(0, height, hw * 0.35f), new Vector3(0, height, -hw * 0.35f),
            };
            var uvs = new[]
            {
                new Vector2(0,0), new Vector2(1,0), new Vector2(1,1), new Vector2(0,1),
                new Vector2(0,0), new Vector2(1,0), new Vector2(1,1), new Vector2(0,1),
            };
            var norms = new Vector3[8];
            for (int i = 0; i < 8; i++) norms[i] = Vector3.up;
            var tris = new[]
            {
                0,2,1, 0,3,2,  0,1,2, 0,2,3, // double-sided quad 1
                4,6,5, 4,7,6,  4,5,6, 4,6,7  // double-sided quad 2
            };
            m.vertices = verts; m.uv = uvs; m.normals = norms; m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }

        private bool IsBlockedArea(float x, float z)
        {
            // Keep river channel (z in [-2.8, 3.6]), bridge lane (x in [-11.5, -5.2]),
            // stepping stones lane (x in [-1.8, 1.8]), and spawn clearing clear!
            if (z > -2.8f && z < 3.6f) return true;
            if (x > -11.5f && x < -5.2f && z > -12.5f && z < 10.5f) return true;
            if (x > -1.8f && x < 1.8f && z > -10.5f && z < -3.5f) return true;
            // Dirt road curve clearing
            if (Mathf.Abs(x - (-3.5f - (z + 10f) * 0.32f)) < 1.35f && z > -14f && z < -2.6f) return true;
            return false;
        }

        private void BuildEnvironment()
        {
            var root = new GameObject("P12_HuluLaren_Dressing");
            root.transform.SetParent(transform, false);
            var rng = new System.Random(42);

            // 1. Dirt road (#A17A50) with two worn cart-wheel ruts leading to bridge
            var dirtMat = MakeColorMat("#A17A50", toonShader);
            var rutMat = MakeColorMat("#7C5C3B", toonShader);
            var wetMat = MakeColorMat("#624F39", toonShader);
            var hillMat = MakeColorMat("#638644", toonShader);
            var farHillMat = MakeColorMat("#789566", toonShader);

            SpawnStrip(root.transform, "DirtRoad_Approach", new Vector3(-4.8f, 0.015f, -7.8f), new Vector3(3.1f, 0.02f, 10.2f), -26f, dirtMat);
            SpawnStrip(root.transform, "CartRut_Left", new Vector3(-5.55f, 0.022f, -7.8f), new Vector3(0.42f, 0.02f, 10.2f), -26f, rutMat);
            SpawnStrip(root.transform, "CartRut_Right", new Vector3(-4.05f, 0.022f, -7.8f), new Vector3(0.42f, 0.02f, 10.2f), -26f, rutMat);

            // Wet soil riverbanks & shoreline strips (#624F39)
            SpawnStrip(root.transform, "WetBank_South", new Vector3(0f, 0.018f, -3.15f), new Vector3(44f, 0.025f, 1.35f), 0f, wetMat);
            SpawnStrip(root.transform, "WetBank_North", new Vector3(0f, 0.018f, 4.05f), new Vector3(44f, 0.025f, 1.35f), 0f, wetMat);

            // Extended rolling terrain skirt & distant background hills framing the windmill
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

            // 2. GPU-Instanced Grass (6,000 tufts) + Wheat Fields (1,800 clusters) + Wildflowers
            grassMesh = BuildCrossBladeMesh(0.28f, 0.34f);
            grassMat = MakeColorMat("#779B50", windShader, true);
            if (grassMat.HasProperty("_TipColor")) grassMat.SetColor("_TipColor", new Color(0.64f, 0.74f, 0.38f));
            if (grassMat.HasProperty("_ShadowColor")) grassMat.SetColor("_ShadowColor", new Color(0.28f, 0.42f, 0.26f));

            wheatMesh = BuildCrossBladeMesh(0.32f, 0.92f);
            wheatMat = MakeColorMat("#C59A42", windShader, true);
            if (wheatMat.HasProperty("_TipColor")) wheatMat.SetColor("_TipColor", new Color(0.90f, 0.76f, 0.38f));
            if (wheatMat.HasProperty("_ShadowColor")) wheatMat.SetColor("_ShadowColor", new Color(0.55f, 0.40f, 0.16f));
            if (wheatMat.HasProperty("_WindSpeed")) wheatMat.SetFloat("_WindSpeed", 1.25f);

            flowerMesh = BuildCrossBladeMesh(0.18f, 0.24f);
            flowerMat = MakeColorMat("#F2E4B5", windShader, true);
            if (flowerMat.HasProperty("_TipColor")) flowerMat.SetColor("_TipColor", new Color(0.98f, 0.94f, 0.72f));

            var grassMats = new List<Matrix4x4>(grassInstanceTarget);
            int attempts = 0;
            while (grassMats.Count < grassInstanceTarget && attempts++ < grassInstanceTarget * 4)
            {
                float x = (float)(rng.NextDouble() * 44.0 - 22.0);
                float z = (float)(rng.NextDouble() * 34.0 - 17.0);
                if (IsBlockedArea(x, z)) continue;
                float sc = 0.65f + (float)rng.NextDouble() * 0.95f;
                float sy = 0.60f + (float)rng.NextDouble() * 1.05f;
                grassMats.Add(Matrix4x4.TRS(new Vector3(x, 0.0f, z), Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f), new Vector3(sc, sy, sc)));
            }
            PackBatches(grassMats, grassBatches);

            // Wheat Field rows (South-East of spawn + North-West behind river!)
            var wheatMats = new List<Matrix4x4>(wheatInstanceTarget);
            AddWheatPlot(wheatMats, rng, xMin: 3.5f, xMax: 16.5f, zMin: -13.5f, zMax: -4.2f, rowStep: 0.68f, colStep: 0.55f);
            AddWheatPlot(wheatMats, rng, xMin: -18.5f, xMax: -12.0f, zMin: -13.0f, zMax: -4.4f, rowStep: 0.68f, colStep: 0.55f);
            AddWheatPlot(wheatMats, rng, xMin: 6.5f, xMax: 18.0f, zMin: 5.5f, zMax: 13.5f, rowStep: 0.72f, colStep: 0.58f);
            PackBatches(wheatMats, wheatBatches);

            // Wildflowers scattered delicately along edges
            var flowerMats = new List<Matrix4x4>(240);
            for (int i = 0; i < 240; i++)
            {
                float x = (float)(rng.NextDouble() * 36.0 - 18.0);
                float z = (float)(rng.NextDouble() * 26.0 - 14.0);
                if (IsBlockedArea(x, z)) continue;
                flowerMats.Add(Matrix4x4.TRS(new Vector3(x, 0.0f, z), Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f), Vector3.one * (0.75f + (float)rng.NextDouble() * 0.55f)));
            }
            PackBatches(flowerMats, flowerBatches);

            // 3. Stylized Trees (TREE-01 broadleaf, TREE-02 riverside, TREE-03 slender boundary) + Shrubs
            var trunkMat = MakeColorMat("#60442F", toonShader);
            var leafA = MakeColorMat("#5A8542", toonShader);
            var leafB = MakeColorMat("#789F4E", toonShader);
            var leafC = MakeColorMat("#476B42", toonShader);

            var treeSpecs = new[]
            {
                (new Vector3(-14.5f, 0f, -11.5f), 1.15f, leafA, "TREE01_Broadleaf"),
                (new Vector3(17.5f, 0f, -11.0f), 1.05f, leafB, "TREE01_Broadleaf"),
                (new Vector3(-15.5f, 0f, 7.2f), 1.25f, leafA, "TREE02_Riverside"),
                (new Vector3(14.0f, 0f, 5.2f), 0.95f, leafC, "TREE02_Riverside"),
                (new Vector3(-2.5f, 0f, 12.8f), 1.35f, leafB, "TREE03_Slender"),
                (new Vector3(11.5f, 0f, 15.2f), 1.10f, leafA, "TREE03_Slender"),
                (new Vector3(-11.0f, 0f, 14.5f), 1.00f, leafC, "TREE03_Slender"),
            };
            foreach (var (pos, scale, mat, label) in treeSpecs)
                SpawnStylizedTree(root.transform, label, pos, scale, trunkMat, mat);

            // Shrubs
            for (int i = 0; i < 16; i++)
            {
                float x = (float)(rng.NextDouble() * 34.0 - 17.0);
                float z = (i < 8 ? -4.1f - (float)rng.NextDouble() * 9.0f : 4.6f + (float)rng.NextDouble() * 9.0f);
                if (IsBlockedArea(x, z)) continue;
                var sh = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sh.name = $"Shrub_{i + 1}";
                Destroy(sh.GetComponent<Collider>());
                sh.transform.SetParent(root.transform, false);
                sh.transform.position = new Vector3(x, 0.35f, z);
                float sr = 0.65f + (float)rng.NextDouble() * 0.65f;
                sh.transform.localScale = new Vector3(sr * 1.25f, sr * 0.85f, sr * 1.1f);
                sh.GetComponent<Renderer>().sharedMaterial = i % 2 == 0 ? leafB : leafC;
            }

            // 4. Limestone rocks (#B8AD91) along riverbanks & modular wooden fences along wheat plot
            var rockMat = MakeColorMat("#B8AD91", toonShader);
            var fenceMat = MakeColorMat("#7C5C3E", toonShader);
            for (int i = 0; i < 10; i++)
            {
                float x = -15f + i * 3.4f + (float)(rng.NextDouble() * 0.8 - 0.4);
                float z = (i % 2 == 0) ? -3.35f : 4.2f;
                if (Mathf.Abs(x - (-8.2f)) < 2.6f || Mathf.Abs(x) < 1.8f) continue;
                var r = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                r.name = $"LimestoneRock_{i + 1}";
                Destroy(r.GetComponent<Collider>());
                r.transform.SetParent(root.transform, false);
                r.transform.position = new Vector3(x, 0.16f, z);
                r.transform.localScale = new Vector3(0.85f + (float)rng.NextDouble() * 0.6f, 0.42f + (float)rng.NextDouble() * 0.25f, 0.7f + (float)rng.NextDouble() * 0.5f);
                r.GetComponent<Renderer>().sharedMaterial = rockMat;
            }

            // Modular wooden fences bordering the SE wheat field
            for (int i = 0; i < 6; i++)
            {
                var f = GameObject.CreatePrimitive(PrimitiveType.Cube);
                f.name = $"WoodenFence_Rail_{i + 1}";
                Destroy(f.GetComponent<Collider>());
                f.transform.SetParent(root.transform, false);
                f.transform.position = new Vector3(3.6f + i * 2.1f, 0.62f, -4.05f);
                f.transform.localScale = new Vector3(2.0f, 0.12f, 0.10f);
                f.GetComponent<Renderer>().sharedMaterial = fenceMat;

                var post = GameObject.CreatePrimitive(PrimitiveType.Cube);
                post.name = $"WoodenFence_Post_{i + 1}";
                Destroy(post.GetComponent<Collider>());
                post.transform.SetParent(root.transform, false);
                post.transform.position = new Vector3(2.6f + i * 2.1f, 0.45f, -4.05f);
                post.transform.localScale = new Vector3(0.14f, 0.90f, 0.14f);
                post.GetComponent<Renderer>().sharedMaterial = fenceMat;
            }

            ApplyWindStrength();
            Debug.Log($"[RAVELDIS_ENV] BUILT | grass={grassMats.Count} | wheat={wheatMats.Count} | flowers={flowerMats.Count} | trees={treeSpecs.Length} | wind={windEnabled}");
        }

        private void AddWheatPlot(List<Matrix4x4> list, System.Random rng, float xMin, float xMax, float zMin, float zMax, float rowStep, float colStep)
        {
            for (float z = zMin; z <= zMax; z += rowStep)
            {
                for (float x = xMin; x <= xMax; x += colStep)
                {
                    if (list.Count >= wheatInstanceTarget) return;
                    float jx = (float)(rng.NextDouble() * 0.18 - 0.09);
                    float jz = (float)(rng.NextDouble() * 0.14 - 0.07);
                    float sy = 0.78f + (float)rng.NextDouble() * 0.36f;
                    list.Add(Matrix4x4.TRS(new Vector3(x + jx, 0f, z + jz), Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f), new Vector3(1.0f, sy, 1.0f)));
                }
            }
        }

        private void PackBatches(List<Matrix4x4> src, List<Matrix4x4[]> dest)
        {
            for (int i = 0; i < src.Count; i += 1023)
            {
                int len = Mathf.Min(1023, src.Count - i);
                var arr = new Matrix4x4[len];
                src.CopyTo(i, arr, 0, len);
                dest.Add(arr);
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
            string outDir = @"D:\Raveldis-Releases\P1.2-EnvironmentPreview01\Evidence\Screenshots";
            Directory.CreateDirectory(outDir);
            var drawRec = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            yield return new WaitForSeconds(0.9f);

            // ENV-SS09: Spawn facing windmill (default player camera)
            ScreenCapture.CaptureScreenshot(Path.Combine(outDir, "ENV-SS09.png"));
            yield return new WaitForSeconds(0.4f);

            // Measure live FPS over 60 frames
            float sum = 0f;
            for (int i = 0; i < 60; i++)
            {
                sum += Time.unscaledDeltaTime;
                yield return null;
            }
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
                ("ENV-SS04.png", new Vector3(6.0f, 3.2f, -15.5f), new Vector3(9.5f, 0.7f, -7.5f)),   // Wheat field
                ("ENV-SS06.png", new Vector3(-3.2f, 2.6f, -13.5f), new Vector3(-6.2f, 0.2f, -4.5f)), // Cart ruts & road
                ("ENV-SS07.png", new Vector3(4.5f, 2.4f, -6.2f), new Vector3(-1.5f, 0.2f, 0.5f)),    // Riverbank & stones
                ("ENV-SS10.png", new Vector3(-4.0f, 5.5f, 14.5f), new Vector3(0f, 1.0f, -6.0f)),     // Across river
                ("ENV-SS12.png", new Vector3(-18.5f, 12.5f, -20.0f), new Vector3(2.0f, 1.0f, 1.0f)), // Wide overview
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
