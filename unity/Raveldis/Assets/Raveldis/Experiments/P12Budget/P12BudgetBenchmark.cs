using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Profiling;

namespace Raveldis.Experiments.P12Budget
{
    /// <summary>
    /// Runner benchmark rendering terisolasi P1.2-002 (tidak mengubah scene/gameplay produksi Hulu Laren).
    /// Mengukur GEO-01..09 (10k-1M tris), DC-01..07 (50-1000 draw calls, instanced vs non-instanced),
    /// SH-01..04 (+ OutlinePass), dan skenario beban gabungan Sparse / Village / Crowded.
    /// </summary>
    public sealed class P12BudgetBenchmark : MonoBehaviour
    {
        private enum StageKind { Geo, DrawCall, ShaderExp, Combined, Screenshots, Done }

        private struct TestCase
        {
            public string Id;
            public StageKind Kind;
            public int ParamA;
            public int ParamB;
            public string Label;
        }

        private readonly List<TestCase> cases = new List<TestCase>();
        private readonly List<string> csvRows = new List<string>
        {
            "id,category,label,resolution,avg_fps,avg_ms,p50_ms,p95_ms,p99_ms,worst_ms,draw_calls,batches,setpass,triangles,vertices,gpu_ms,main_ms,total_alloc_mb"
        };
        private readonly List<GameObject> spawned = new List<GameObject>();
        private readonly List<UnityEngine.Object> tempAssets = new List<UnityEngine.Object>();
        private readonly List<Matrix4x4[]> grassBatches = new List<Matrix4x4[]>();
        private Mesh grassInstancedMesh;
        private Material grassInstancedMat;
        private bool renderInstancedGrass;
        private float[] frameBuf = new float[8192];
        private int frameCount;

        private ProfilerRecorder drawRec, batchRec, setPassRec, triRec, vertRec, gpuRec, mainRec;
        private Camera cam;
        private Light sun;
        private Shader shLit, shTwo, shThree, shHybrid, shOutline;

        private int caseIdx = -1;
        private float timer;
        private bool warming = true;
        private float warmupSec = 2.0f;
        private float measureSec = 4.0f;
        private string outDir = Raveldis.P1.Diagnostics.RaveldisPathUtility.GetLocalOutputPath(@"Reports\P1.2-002");
        private bool captureMode;
        private int ssStep;

        void Start()
        {
            Time.captureFramerate = 0;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Application.runInBackground = true;

            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-p12OutDir" && i + 1 < args.Length) outDir = args[++i];
                if (args[i] == "-p12CaptureShaders") captureMode = true;
                if (args[i] == "-p12Warmup" && i + 1 < args.Length && float.TryParse(args[++i], out float w)) warmupSec = w;
                if (args[i] == "-p12Measure" && i + 1 < args.Length && float.TryParse(args[++i], out float m)) measureSec = m;
            }
            Directory.CreateDirectory(outDir);
            Directory.CreateDirectory(Path.Combine(outDir, "screenshots"));

            cam = Camera.main;
            if (!cam)
            {
                cam = new GameObject("BenchCam").AddComponent<Camera>();
                cam.tag = "MainCamera";
            }
            cam.transform.position = new Vector3(0f, 9f, -24f);
            cam.transform.LookAt(new Vector3(0f, 1.5f, 0f));
            cam.fieldOfView = 60f;
            cam.farClipPlane = 220f;
            cam.backgroundColor = new Color(0.55f, 0.72f, 0.88f);
            cam.clearFlags = CameraClearFlags.SolidColor;

            sun = FindAnyObjectByType<Light>();
            if (!sun)
            {
                var lObj = new GameObject("Sun");
                sun = lObj.AddComponent<Light>();
                sun.type = LightType.Directional;
            }
            sun.transform.rotation = Quaternion.Euler(32f, -38f, 0f);
            sun.color = new Color(1.0f, 0.92f, 0.78f);
            sun.intensity = 1.25f;
            sun.shadows = LightShadows.Soft;

            shLit = Shader.Find("Universal Render Pipeline/Lit");
            shTwo = Shader.Find("Raveldis/Exp/ToonTwoTone");
            shThree = Shader.Find("Raveldis/Exp/ToonThreeTone");
            shHybrid = Shader.Find("Raveldis/Exp/ToonHybridBE");
            shOutline = Shader.Find("Raveldis/Exp/OutlinePass");

            drawRec = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            batchRec = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            setPassRec = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            triRec = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            vertRec = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Vertices Count");
            gpuRec = ProfilerRecorder.StartNew(ProfilerCategory.Render, "GPU Frame Time", 15);
            mainRec = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 15);

            if (captureMode)
            {
                BuildShaderShowcase(shHybrid, true);
                return;
            }

            // VAL-01..VAL-12 (fair ShadowCaster comparison, selective outline, Village/Crowded instanced vs non-instanced)
            cases.Add(new TestCase { Id = "VAL-01", Kind = StageKind.Geo, ParamA = 150000, Label = "150k_tris" });
            cases.Add(new TestCase { Id = "VAL-02", Kind = StageKind.Geo, ParamA = 350000, Label = "350k_tris" });
            cases.Add(new TestCase { Id = "VAL-03", Kind = StageKind.Geo, ParamA = 500000, Label = "500k_tris" });

            cases.Add(new TestCase { Id = "VAL-04", Kind = StageKind.ShaderExp, ParamA = 0, ParamB = 0, Label = "URP_Lit_100k_shadow" });
            cases.Add(new TestCase { Id = "VAL-05", Kind = StageKind.ShaderExp, ParamA = 1, ParamB = 0, Label = "ToonTwoTone_100k_shadow" });
            cases.Add(new TestCase { Id = "VAL-06", Kind = StageKind.ShaderExp, ParamA = 2, ParamB = 0, Label = "ToonThreeTone_100k_shadow" });
            cases.Add(new TestCase { Id = "VAL-07", Kind = StageKind.ShaderExp, ParamA = 3, ParamB = 0, Label = "ToonHybridBE_100k_shadow" });
            cases.Add(new TestCase { Id = "VAL-08", Kind = StageKind.ShaderExp, ParamA = 3, ParamB = 2, Label = "ToonHybridBE_SelectiveOutline" });

            cases.Add(new TestCase { Id = "VAL-09", Kind = StageKind.Combined, ParamA = 1, ParamB = 0, Label = "Village_NoInstancing" });
            cases.Add(new TestCase { Id = "VAL-10", Kind = StageKind.Combined, ParamA = 1, ParamB = 1, Label = "Village_InstancedGrass" });
            cases.Add(new TestCase { Id = "VAL-11", Kind = StageKind.Combined, ParamA = 2, ParamB = 0, Label = "Crowded_NoInstancing" });
            cases.Add(new TestCase { Id = "VAL-12", Kind = StageKind.Combined, ParamA = 2, ParamB = 1, Label = "Crowded_InstancedGrass" });

            NextCase();
        }

        void Update()
        {
            if (renderInstancedGrass && grassInstancedMesh != null && grassInstancedMat != null)
            {
                for (int b = 0; b < grassBatches.Count; b++)
                    Graphics.DrawMeshInstanced(grassInstancedMesh, 0, grassInstancedMat, grassBatches[b], grassBatches[b].Length, null, UnityEngine.Rendering.ShadowCastingMode.Off, false);
            }

            if (captureMode)
            {
                TickShaderScreenshots();
                return;
            }

            if (caseIdx >= cases.Count) return;

            float dt = Time.unscaledDeltaTime;
            timer += dt;

            if (warming)
            {
                if (timer >= warmupSec)
                {
                    warming = false;
                    timer = 0f;
                    frameCount = 0;
                }
                return;
            }

            if (frameCount < frameBuf.Length)
                frameBuf[frameCount++] = Mathf.Max(0.001f, dt * 1000f);

            if (timer >= measureSec)
            {
                RecordCurrentCase(cases[caseIdx]);
                NextCase();
            }
        }

        private void TickShaderScreenshots()
        {
            ssStep++;
            string ssDir = Path.Combine(outDir, "screenshots");
            if (ssStep == 12) ScreenCapture.CaptureScreenshot(Path.Combine(ssDir, "SH-04-hybrid-be-outline.png"));
            else if (ssStep == 20) { ClearScene(); BuildShaderShowcase(shLit, false); }
            else if (ssStep == 30) ScreenCapture.CaptureScreenshot(Path.Combine(ssDir, "SH-01-urp-lit.png"));
            else if (ssStep == 38) { ClearScene(); BuildShaderShowcase(shTwo, false); }
            else if (ssStep == 48) ScreenCapture.CaptureScreenshot(Path.Combine(ssDir, "SH-02-toon-two-tone.png"));
            else if (ssStep == 56) { ClearScene(); BuildShaderShowcase(shThree, false); }
            else if (ssStep == 66) ScreenCapture.CaptureScreenshot(Path.Combine(ssDir, "SH-03-toon-three-tone.png"));
            else if (ssStep == 74) { ClearScene(); BuildShaderShowcase(shHybrid, false); }
            else if (ssStep == 84) ScreenCapture.CaptureScreenshot(Path.Combine(ssDir, "SH-04-toon-hybrid-be.png"));
            else if (ssStep == 96) { ClearScene(); BuildCombinedEnv(1); }
            else if (ssStep == 106) ScreenCapture.CaptureScreenshot(Path.Combine(ssDir, "ENV-VILLAGE-proxy.png"));
            else if (ssStep == 118) { Debug.Log("[RAVELDIS_P12] Shader screenshots complete."); Application.Quit(); }
        }

        private void NextCase()
        {
            ClearScene();
            caseIdx++;
            if (caseIdx >= cases.Count)
            {
                string csvPath = Path.Combine(outDir, "csv", "p1.2-002-benchmark.csv");
                Directory.CreateDirectory(Path.GetDirectoryName(csvPath));
                File.WriteAllLines(csvPath, csvRows);
                Debug.Log("[RAVELDIS_P12] ALL BENCHMARKS COMPLETE -> " + csvPath);
                Application.Quit();
                return;
            }

            warming = true;
            timer = 0f;
            frameCount = 0;

            var tc = cases[caseIdx];
            if (tc.Kind == StageKind.Geo) BuildGeoLoad(tc.ParamA, shHybrid ?? shLit);
            else if (tc.Kind == StageKind.DrawCall) BuildDrawCallLoad(tc.ParamA, tc.ParamB == 1);
            else if (tc.Kind == StageKind.ShaderExp)
            {
                Shader sh = tc.ParamA == 0 ? shLit : tc.ParamA == 1 ? shTwo : tc.ParamA == 2 ? shThree : (shHybrid ?? shLit);
                BuildGeoLoad(100000, sh, tc.ParamB);
            }
            else if (tc.Kind == StageKind.Combined) BuildCombinedEnv(tc.ParamA, tc.ParamB == 1);
        }

        private void RecordCurrentCase(TestCase tc)
        {
            if (frameCount == 0) return;
            Array.Sort(frameBuf, 0, frameCount);
            double sum = 0;
            for (int i = 0; i < frameCount; i++) sum += frameBuf[i];
            float avgMs = (float)(sum / frameCount);
            float avgFps = avgMs > 0.001f ? 1000f / avgMs : 0f;
            float p50 = frameBuf[(int)((frameCount - 1) * 0.50f)];
            float p95 = frameBuf[(int)((frameCount - 1) * 0.95f)];
            float p99 = frameBuf[(int)((frameCount - 1) * 0.99f)];
            float worst = frameBuf[frameCount - 1];

            long dc = drawRec.Valid ? drawRec.LastValue : -1;
            long bat = batchRec.Valid ? batchRec.LastValue : -1;
            long sp = setPassRec.Valid ? setPassRec.LastValue : -1;
            long tri = triRec.Valid ? triRec.LastValue : -1;
            long vert = vertRec.Valid ? vertRec.LastValue : -1;
            string gpu = gpuRec.Valid ? (gpuRec.LastValue / 1e6f).ToString("F2", CultureInfo.InvariantCulture) : "UNAVAILABLE";
            string main = mainRec.Valid ? (mainRec.LastValue / 1e6f).ToString("F2", CultureInfo.InvariantCulture) : "UNAVAILABLE";
            float allocMb = Profiler.GetTotalAllocatedMemoryLong() / (1024f * 1024f);

            string cat = tc.Kind.ToString();
            string row = string.Format(CultureInfo.InvariantCulture,
                "{0},{1},{2},{3}x{4},{5:F2},{6:F3},{7:F3},{8:F3},{9:F3},{10:F3},{11},{12},{13},{14},{15},{16},{17},{18:F2}",
                tc.Id, cat, tc.Label, Screen.width, Screen.height, avgFps, avgMs, p50, p95, p99, worst, dc, bat, sp, tri, vert, gpu, main, allocMb);
            csvRows.Add(row);
            Debug.Log("[RAVELDIS_P12] " + row);
        }

        private void BuildGeoLoad(int targetTriangles, Shader sh, int outlineMode = 0)
        {
            cam.transform.position = new Vector3(0f, 8f, -22f);
            cam.transform.LookAt(new Vector3(0f, 1.5f, 0f));

            // Create a high-tessellation sphere mesh (roughly 2,048 tris per mesh, outward winding fixed!)
            Mesh mesh = CreateUvSphereMesh(32, 32);
            tempAssets.Add(mesh);
            Material mat = new Material(sh) { enableInstancing = true };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(0.80f, 0.72f, 0.58f));
            tempAssets.Add(mat);

            Material outMat = null;
            if (outlineMode > 0 && shOutline != null)
            {
                outMat = new Material(shOutline) { enableInstancing = true };
                tempAssets.Add(outMat);
            }

            int trisPerObj = mesh.triangles.Length / 3;
            int count = Mathf.Max(1, Mathf.RoundToInt((float)targetTriangles / trisPerObj));
            int cols = Mathf.CeilToInt(Mathf.Sqrt(count * 1.4f));
            float spacing = Mathf.Max(1.1f, Mathf.Min(2.4f, 26f / Mathf.Max(1, cols)));

            for (int i = 0; i < count; i++)
            {
                int cx = i % cols;
                int cz = i / cols;
                float x = (cx - cols * 0.5f) * spacing;
                float z = (cz - (count / cols) * 0.5f) * spacing;
                var go = new GameObject("Geo_" + i);
                go.transform.position = new Vector3(x, 1.0f + Mathf.Sin(i * 0.3f) * 0.4f, z);
                go.transform.localScale = Vector3.one * 0.9f;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                spawned.Add(go);

                // outlineMode 1 = all objects, 2 = selective (only 1 hero object)
                if (outMat != null && (outlineMode == 1 || (outlineMode == 2 && i == count / 2)))
                {
                    var oGo = new GameObject("Out_" + i);
                    oGo.transform.SetParent(go.transform, false);
                    oGo.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var omr = oGo.AddComponent<MeshRenderer>();
                    omr.sharedMaterial = outMat;
                    omr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
        }

        private void BuildDrawCallLoad(int objectCount, bool instancedSharedMat)
        {
            cam.transform.position = new Vector3(0f, 10f, -26f);
            cam.transform.LookAt(new Vector3(0f, 0.5f, 0f));

            Mesh cube = CreateSimpleCubeMesh();
            tempAssets.Add(cube);
            Material shared = new Material(shHybrid ?? shLit) { enableInstancing = true };
            tempAssets.Add(shared);

            int cols = Mathf.CeilToInt(Mathf.Sqrt(objectCount * 1.4f));
            float sp = Mathf.Clamp(30f / Mathf.Max(1, cols), 0.7f, 2.2f);
            for (int i = 0; i < objectCount; i++)
            {
                int cx = i % cols;
                int cz = i / cols;
                var go = new GameObject("DC_" + i);
                go.transform.position = new Vector3((cx - cols * 0.5f) * sp, 0.5f, (cz - (objectCount / cols) * 0.5f) * sp);
                go.transform.localScale = Vector3.one * (sp * 0.6f);
                go.AddComponent<MeshFilter>().sharedMesh = cube;
                var mr = go.AddComponent<MeshRenderer>();
                if (instancedSharedMat)
                {
                    mr.sharedMaterial = shared;
                }
                else
                {
                    var unique = new Material(shLit);
                    unique.SetColor("_BaseColor", Color.HSVToRGB((i * 0.037f) % 1f, 0.35f, 0.85f));
                    unique.enableInstancing = false;
                    mr.sharedMaterial = unique;
                    tempAssets.Add(unique);
                }
                spawned.Add(go);
            }
        }

        private void BuildCombinedEnv(int tier, bool useInstancing = false)
        {
            // 0=Sparse, 1=Village, 2=Crowded
            int proxies = tier == 0 ? 1 : tier == 1 ? 10 : 30;
            int trees = tier == 0 ? 20 : tier == 1 ? 60 : 120;
            int bldgs = tier == 0 ? 2 : tier == 1 ? 8 : 15;
            int props = tier == 0 ? 30 : tier == 1 ? 100 : 250;
            int grass = tier == 0 ? 500 : tier == 1 ? 2000 : 5000;

            cam.transform.position = new Vector3(0f, 9f, -24f);
            cam.transform.LookAt(new Vector3(0f, 1.5f, 4f));

            Shader sh = shHybrid ?? shLit;
            Material mGround = MakeMat(sh, new Color(0.45f, 0.62f, 0.33f));
            Material mWood = MakeMat(sh, new Color(0.55f, 0.36f, 0.22f));
            Material mStone = MakeMat(sh, new Color(0.76f, 0.72f, 0.62f));
            Material mCloak = MakeMat(sh, new Color(0.78f, 0.30f, 0.20f));
            Material mGrass = MakeMat(sh, new Color(0.52f, 0.68f, 0.32f));

            Mesh sphere = CreateUvSphereMesh(12, 12);
            Mesh cube = CreateSimpleCubeMesh();
            Mesh quad = CreateGrassQuadMesh();
            tempAssets.Add(sphere); tempAssets.Add(cube); tempAssets.Add(quad);

            SpawnMesh("Ground", cube, mGround, new Vector3(0f, -0.5f, 0f), new Vector3(90f, 1f, 90f));
            for (int i = 0; i < proxies; i++)
                SpawnMesh("Proxy_" + i, sphere, mCloak, new Vector3((i % 10 - 5) * 2.2f, 1.0f, -4f + (i / 10) * 3f), new Vector3(0.7f, 1.8f, 0.7f));
            for (int i = 0; i < trees; i++)
            {
                float x = ((i * 7) % 60) - 30f;
                float z = ((i * 11) % 40) - 6f;
                SpawnMesh("Tree_" + i, sphere, mGround, new Vector3(x, 3.2f, z), new Vector3(2.4f, 3.0f, 2.4f));
                SpawnMesh("Trunk_" + i, cube, mWood, new Vector3(x, 1.2f, z), new Vector3(0.45f, 2.4f, 0.45f));
            }
            for (int i = 0; i < bldgs; i++)
                SpawnMesh("Bldg_" + i, cube, mStone, new Vector3((i % 5 - 2) * 11f, 2.2f, 6f + (i / 5) * 10f), new Vector3(5.5f, 4.4f, 5.5f));
            for (int i = 0; i < props; i++)
                SpawnMesh("Prop_" + i, cube, mWood, new Vector3(((i * 5) % 46) - 23f, 0.35f, ((i * 9) % 34) - 8f), new Vector3(0.7f, 0.7f, 0.7f));

            if (useInstancing)
            {
                renderInstancedGrass = true;
                grassInstancedMesh = quad;
                grassInstancedMat = mGrass;
                grassBatches.Clear();
                int remaining = grass;
                int idx = 0;
                while (remaining > 0)
                {
                    int batchSize = Mathf.Min(1000, remaining);
                    var arr = new Matrix4x4[batchSize];
                    for (int k = 0; k < batchSize; k++)
                    {
                        float x = ((idx * 13) % 500) / 10f - 25f;
                        float z = ((idx * 29) % 360) / 10f - 10f;
                        arr[k] = Matrix4x4.TRS(new Vector3(x, 0.35f, z), Quaternion.identity, new Vector3(0.55f, 0.7f, 0.55f));
                        idx++;
                    }
                    grassBatches.Add(arr);
                    remaining -= batchSize;
                }
            }
            else
            {
                renderInstancedGrass = false;
                for (int i = 0; i < grass; i++)
                {
                    float x = ((i * 13) % 500) / 10f - 25f;
                    float z = ((i * 29) % 360) / 10f - 10f;
                    SpawnMesh("G_" + i, quad, mGrass, new Vector3(x, 0.35f, z), new Vector3(0.55f, 0.7f, 0.55f), false);
                }
            }
        }

        private void BuildShaderShowcase(Shader sh, bool withOutline)
        {
            cam.transform.position = new Vector3(0f, 2.2f, -7.2f);
            cam.transform.LookAt(new Vector3(0f, 1.1f, 0f));

            Mesh sphere = CreateUvSphereMesh(36, 24);
            Mesh cube = CreateSimpleCubeMesh();
            tempAssets.Add(sphere); tempAssets.Add(cube);

            Material mFloor = MakeMat(sh, new Color(0.46f, 0.62f, 0.34f));
            Material mStone = MakeMat(sh, new Color(0.78f, 0.72f, 0.58f));
            Material mCloak = MakeMat(sh, new Color(0.78f, 0.30f, 0.20f));
            Material mWood = MakeMat(sh, new Color(0.56f, 0.35f, 0.20f));

            SpawnMesh("Floor", cube, mFloor, new Vector3(0f, -0.25f, 0f), new Vector3(24f, 0.5f, 24f));
            var s = SpawnMesh("HeroSphere", sphere, mCloak, new Vector3(-2.1f, 1.2f, 0f), Vector3.one * 1.15f);
            var st = SpawnMesh("StoneBlock", sphere, mStone, new Vector3(0f, 1.1f, 0.5f), new Vector3(1.1f, 1.3f, 1.1f));
            var wd = SpawnMesh("WoodPost", cube, mWood, new Vector3(2.2f, 1.2f, 0.2f), new Vector3(1.0f, 2.2f, 1.0f));

            if (withOutline && shOutline != null)
            {
                Material outMat = new Material(shOutline);
                tempAssets.Add(outMat);
                foreach (var target in new[] { s, st, wd })
                {
                    var o = new GameObject("Outline");
                    o.transform.SetParent(target.transform, false);
                    o.AddComponent<MeshFilter>().sharedMesh = target.GetComponent<MeshFilter>().sharedMesh;
                    var mr = o.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = outMat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
        }

        private Material MakeMat(Shader sh, Color col)
        {
            var m = new Material(sh) { enableInstancing = true };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            tempAssets.Add(m);
            return m;
        }

        private GameObject SpawnMesh(string name, Mesh mesh, Material mat, Vector3 pos, Vector3 scale, bool shadow = true)
        {
            var go = new GameObject(name);
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = shadow ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            spawned.Add(go);
            return go;
        }

        private void ClearScene()
        {
            renderInstancedGrass = false;
            grassBatches.Clear();
            grassInstancedMesh = null;
            grassInstancedMat = null;
            for (int i = 0; i < spawned.Count; i++)
                if (spawned[i]) DestroyImmediate(spawned[i]);
            spawned.Clear();
            for (int i = 0; i < tempAssets.Count; i++)
                if (tempAssets[i]) DestroyImmediate(tempAssets[i]);
            tempAssets.Clear();
        }

        void OnDestroy()
        {
            drawRec.Dispose(); batchRec.Dispose(); setPassRec.Dispose();
            triRec.Dispose(); vertRec.Dispose(); gpuRec.Dispose(); mainRec.Dispose();
            ClearScene();
        }

        private static Mesh CreateSimpleCubeMesh()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var m = Instantiate(go.GetComponent<MeshFilter>().sharedMesh);
            DestroyImmediate(go);
            return m;
        }

        private static Mesh CreateGrassQuadMesh()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            var m = Instantiate(go.GetComponent<MeshFilter>().sharedMesh);
            DestroyImmediate(go);
            return m;
        }

        private static Mesh CreateUvSphereMesh(int segX, int segY)
        {
            var verts = new List<Vector3>((segX + 1) * (segY + 1));
            var norms = new List<Vector3>((segX + 1) * (segY + 1));
            var uvs = new List<Vector2>((segX + 1) * (segY + 1));
            var tris = new List<int>(segX * segY * 6);

            for (int y = 0; y <= segY; y++)
            {
                float v = y / (float)segY;
                float phi = v * Mathf.PI;
                for (int x = 0; x <= segX; x++)
                {
                    float u = x / (float)segX;
                    float theta = u * Mathf.PI * 2f;
                    var n = new Vector3(Mathf.Sin(phi) * Mathf.Cos(theta), Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(theta));
                    verts.Add(n);
                    norms.Add(n);
                    uvs.Add(new Vector2(u, v));
                }
            }
            for (int y = 0; y < segY; y++)
            {
                for (int x = 0; x < segX; x++)
                {
                    int i0 = y * (segX + 1) + x;
                    int i1 = i0 + 1;
                    int i2 = i0 + (segX + 1);
                    int i3 = i2 + 1;
                    // Outward-facing clockwise winding (Unity left-handed coordinate system)
                    tris.Add(i0); tris.Add(i1); tris.Add(i2);
                    tris.Add(i1); tris.Add(i3); tris.Add(i2);
                }
            }
            var mesh = new Mesh { name = $"Sphere_{segX}x{segY}" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
