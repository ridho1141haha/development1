using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Profiling;
using UnityEngine.Rendering;

namespace Raveldis.Experiments.P12River
{
    /// <summary>
    /// P1.2-007 Isolated Stylized River Dressing (Anime turquoise palette, directional flow, shoreline & rock foam,
    /// visual-only riverbed pebbles with ZERO colliders so P1.1 fall/crossing physics remain 100% untouched!).
    /// Press [Q] at runtime to cycle Low / Medium / High presets.
    /// </summary>
    public sealed class HuluLarenRiverDressing : MonoBehaviour
    {
        public Material riverMaterial;
        private readonly List<Transform> foamRings = new List<Transform>();
        private readonly List<Vector3> foamRingBaseScales = new List<Vector3>();
        private readonly List<Material> runtimeMaterials = new List<Material>();
        private int qualityPreset = 1; // 0=Low, 1=Medium, 2=High
        private Material activeMat;
        private GameObject riverRoot;
        private Mesh riverMesh;

        void Start()
        {
            Shader riverShader = Shader.Find("Raveldis/Exp/ToonRiver");
            if (riverMaterial != null)
                activeMat = new Material(riverMaterial);
            else if (riverShader != null)
                activeMat = new Material(riverShader);
            else
            {
                activeMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                activeMat.SetColor("_BaseColor", new Color(0.21f, 0.62f, 0.64f, 0.90f));
            }
            if (activeMat != null) runtimeMaterials.Add(activeMat);

            BuildRiver();
            ApplyPreset(qualityPreset);
            StartCoroutine(HideLegacyRiverAfterBootstrap());

            if (Array.Exists(Environment.GetCommandLineArgs(), a => a == "-captureRiver"))
                StartCoroutine(CaptureRiverRoutine());
        }

        private IEnumerator HideLegacyRiverAfterBootstrap()
        {
            yield return null;
            HideLegacyRiverVisuals();
        }

        private void HideLegacyRiverVisuals()
        {
            if (riverRoot == null) return;
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (r.gameObject.name.IndexOf("River", StringComparison.OrdinalIgnoreCase) >= 0
                    || r.gameObject.name.IndexOf("Water", StringComparison.OrdinalIgnoreCase) >= 0
                    || string.Equals(r.gameObject.name, "Current", StringComparison.OrdinalIgnoreCase))
                {
                    if (!r.transform.IsChildOf(riverRoot.transform))
                        r.enabled = false;
                }
            }
        }

        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame)
            {
                qualityPreset = (qualityPreset + 1) % 3;
                ApplyPreset(qualityPreset);
                Debug.Log($"[RAVELDIS_RIVER] Preset switched -> {qualityPreset}");
            }

            // Gentle pulsing foam collar breathing around stones/island (zero GC alloc)
            for (int i = 0; i < foamRings.Count; i++)
            {
                var t = foamRings[i];
                if (t == null) continue;
                Vector3 baseS = foamRingBaseScales[i];
                float ringPulse = 1f + Mathf.Sin(Time.time * 2.2f + i * 0.55f) * 0.045f;
                t.localScale = new Vector3(baseS.x * ringPulse, baseS.y, baseS.z * ringPulse);
            }
        }

        private void ApplyPreset(int preset)
        {
            if (activeMat == null) return;
            if (preset == 0) // Low
            {
                if (activeMat.HasProperty("_DetailStrength")) activeMat.SetFloat("_DetailStrength", 0.12f);
                if (activeMat.HasProperty("_FoamIntensity")) activeMat.SetFloat("_FoamIntensity", 0.25f);
                if (activeMat.HasProperty("_WaveAmp")) activeMat.SetFloat("_WaveAmp", 0.0f);
            }
            else if (preset == 1) // Medium
            {
                if (activeMat.HasProperty("_DetailStrength")) activeMat.SetFloat("_DetailStrength", 0.28f);
                if (activeMat.HasProperty("_FoamIntensity")) activeMat.SetFloat("_FoamIntensity", 0.42f);
                if (activeMat.HasProperty("_WaveAmp")) activeMat.SetFloat("_WaveAmp", 0.015f);
            }
            else // High
            {
                if (activeMat.HasProperty("_DetailStrength")) activeMat.SetFloat("_DetailStrength", 0.45f);
                if (activeMat.HasProperty("_FoamIntensity")) activeMat.SetFloat("_FoamIntensity", 0.55f);
                if (activeMat.HasProperty("_WaveAmp")) activeMat.SetFloat("_WaveAmp", 0.024f);
            }
        }

        private Mesh BuildSubdividedPlane(float width, float length, int segX, int segZ)
        {
            var m = new Mesh { name = "StylizedRiverSurface" };
            var verts = new Vector3[(segX + 1) * (segZ + 1)];
            var norms = new Vector3[verts.Length];
            var uvs = new Vector2[verts.Length];
            var tris = new int[segX * segZ * 6];
            int vi = 0;
            for (int z = 0; z <= segZ; z++)
            {
                float vz = (float)z / segZ;
                for (int x = 0; x <= segX; x++)
                {
                    float vx = (float)x / segX;
                    verts[vi] = new Vector3((vx - 0.5f) * width, 0f, (vz - 0.5f) * length);
                    norms[vi] = Vector3.up;
                    uvs[vi] = new Vector2(vx, vz);
                    vi++;
                }
            }
            int ti = 0;
            for (int z = 0; z < segZ; z++)
            {
                for (int x = 0; x < segX; x++)
                {
                    int i0 = z * (segX + 1) + x;
                    int i1 = i0 + 1;
                    int i2 = i0 + segX + 1;
                    int i3 = i2 + 1;
                    tris[ti++] = i0; tris[ti++] = i2; tris[ti++] = i1;
                    tris[ti++] = i1; tris[ti++] = i2; tris[ti++] = i3;
                }
            }
            m.vertices = verts; m.normals = norms; m.uv = uvs; m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }

        private void BuildRiver()
        {
            riverRoot = new GameObject("P12_StylizedRiver");
            riverRoot.transform.SetParent(transform, false);
            var root = riverRoot;

            // Hide original flat blue river cube visual ONLY (keep any colliders/triggers intact!)
            HideLegacyRiverVisuals();

            // 1. Visual-only riverbed (#245969 / sandy pebbles, ZERO colliders!)
            Shader propShader = Shader.Find("Raveldis/P1/Lit");
            if (propShader == null) propShader = Shader.Find("Universal Render Pipeline/Lit");
            var bedMat = new Material(propShader);
            runtimeMaterials.Add(bedMat);
            bedMat.SetColor("_BaseColor", new Color(0.14f, 0.35f, 0.41f));
            if (bedMat.HasProperty("_Smoothness")) bedMat.SetFloat("_Smoothness", 0.05f);
            var bed = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bed.name = "RiverBed_VisualOnly";
            Destroy(bed.GetComponent<Collider>());
            bed.transform.SetParent(root.transform, false);
            bed.transform.position = new Vector3(0f, -0.58f, 0.45f);
            bed.transform.localScale = new Vector3(26.0f, 0.12f, 6.8f);
            bed.GetComponent<Renderer>().sharedMaterial = bedMat;

            var pebbleMat = new Material(propShader);
            runtimeMaterials.Add(pebbleMat);
            pebbleMat.SetColor("_BaseColor", new Color(0.32f, 0.46f, 0.45f));
            var rng = new System.Random(77);
            for (int i = 0; i < 24; i++)
            {
                var p = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                p.name = $"RiverPebble_{i + 1}";
                Destroy(p.GetComponent<Collider>());
                p.transform.SetParent(root.transform, false);
                p.transform.position = new Vector3((float)(rng.NextDouble() * 23.0 - 11.5), -0.45f, (float)(rng.NextDouble() * 5.2 - 2.1));
                p.transform.localScale = new Vector3(0.45f + (float)rng.NextDouble() * 0.55f, 0.16f, 0.35f + (float)rng.NextDouble() * 0.45f);
                p.GetComponent<Renderer>().sharedMaterial = pebbleMat;
            }

            // 2. Main stylized turquoise river surface (widened +0.8m on Z to cover legacy blue plane completely!)
            var surf = new GameObject("StylizedRiver_Surface");
            surf.transform.SetParent(root.transform, false);
            surf.transform.position = new Vector3(0f, -0.14f, 0.45f);
            var mf = surf.AddComponent<MeshFilter>();
            riverMesh = BuildSubdividedPlane(26.0f, 7.2f, 40, 12);
            mf.sharedMesh = riverMesh;
            var mr = surf.AddComponent<MeshRenderer>();
            mr.sharedMaterial = activeMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;

            // 3. Soft animated foam collars around stepping stones & center island (#E5F4E8)
            var foamRoot = new GameObject("FoamCollars").transform;
            foamRoot.SetParent(root.transform, false);
            var foamMat = new Material(propShader);
            runtimeMaterials.Add(foamMat);
            foamMat.SetColor("_BaseColor", new Color(0.90f, 0.96f, 0.91f));
            if (foamMat.HasProperty("_Smoothness")) foamMat.SetFloat("_Smoothness", 0.08f);

            var foamSpecs = new[]
            {
                (new Vector3(0f, -0.12f, -1.55f), new Vector3(1.95f, 0.03f, 1.45f)), // stone 1
                (new Vector3(0f, -0.12f,  0.45f), new Vector3(3.15f, 0.03f, 2.35f)), // center island
                (new Vector3(0f, -0.12f,  2.45f), new Vector3(1.95f, 0.03f, 1.45f)), // stone 2
                (new Vector3(-7.0f, -0.12f, -2.15f), new Vector3(1.3f, 0.03f, 0.7f)), // bridge piling foam S
                (new Vector3(-7.0f, -0.12f,  3.05f), new Vector3(1.3f, 0.03f, 0.7f)), // bridge piling foam N
            };
            foreach (var (pos, scale) in foamSpecs)
            {
                var f = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                f.name = "FoamRing";
                Destroy(f.GetComponent<Collider>());
                f.transform.SetParent(foamRoot, false);
                f.transform.position = pos;
                f.transform.localScale = scale;
                f.GetComponent<Renderer>().sharedMaterial = foamMat;
                foamRings.Add(f.transform);
                foamRingBaseScales.Add(scale);
            }

            Debug.Log("[RAVELDIS_RIVER] BUILT | palette=#65C7B1/#359DA2/#256F86 | foamRings=" + foamRings.Count + " | pebbles=24");
        }

        private void OnDestroy()
        {
            if (riverRoot != null)
                Destroy(riverRoot);
            if (riverMesh != null)
                Destroy(riverMesh);
            for (int i = 0; i < runtimeMaterials.Count; i++)
                if (runtimeMaterials[i] != null) Destroy(runtimeMaterials[i]);
        }

        private IEnumerator CaptureRiverRoutine()
        {
            string outDir = Raveldis.P1.Diagnostics.RaveldisPathUtility.GetLocalOutputPath(@"Releases\P1.2-RiverPreview01\Evidence\Screenshots");
            Directory.CreateDirectory(outDir);
            var drawRec = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            yield return new WaitForSeconds(0.9f);

            // RIV-09: Spawn facing river & windmill
            ScreenCapture.CaptureScreenshot(Path.Combine(outDir, "RIV-09.png"));
            yield return new WaitForSeconds(0.4f);

            // Measure 90 frames for FPS + P95
            var samples = new float[90];
            float sum = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                float ms = Time.unscaledDeltaTime * 1000f;
                samples[i] = ms;
                sum += ms;
                yield return null;
            }
            Array.Sort(samples);
            float avgMs = sum / samples.Length;
            float avgFps = 1000f / Mathf.Max(0.0001f, avgMs);
            float p95 = samples[Mathf.Clamp(Mathf.RoundToInt(samples.Length * 0.95f), 0, samples.Length - 1)];
            float p99 = samples[samples.Length - 1];
            long dc = drawRec.Valid ? drawRec.LastValue : -1;
            drawRec.Dispose();
            Debug.Log($"[RAVELDIS_RIVER_PERF] avgFps={avgFps:F2} | p95Ms={p95:F3} | p99Ms={p99:F3} | drawCalls={dc} | allocMb={Profiler.GetTotalAllocatedMemoryLong() / (1024f * 1024f):F2}");

            var cam = Camera.main;
            var capGo = new GameObject("RivCapCam");
            var cap = capGo.AddComponent<Camera>();
            cap.fieldOfView = 50f;
            cap.farClipPlane = 220f;
            if (cam != null) { cam.enabled = false; cap.clearFlags = cam.clearFlags; cap.backgroundColor = cam.backgroundColor; }

            var shots = new (string name, Vector3 pos, Vector3 look)[]
            {
                ("RIV-02.png", new Vector3(3.2f, 2.8f, -5.2f), new Vector3(-1.0f, -0.1f, 0.8f)),
                ("RIV-05.png", new Vector3(2.8f, 1.9f, -2.5f), new Vector3(0.0f, -0.1f, 0.4f)),
                ("RIV-08.png", new Vector3(-6.2f, 2.4f, -3.5f), new Vector3(1.5f, -0.1f, 1.2f)),
                ("RIV-14.png", new Vector3(-16.5f, 11.5f, -18.5f), new Vector3(2.0f, 0.8f, 0.5f)),
            };
            foreach (var (name, pos, look) in shots)
            {
                cap.transform.position = pos;
                cap.transform.LookAt(look);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(outDir, name));
                yield return new WaitForSeconds(0.35f);
            }

            Debug.Log("[RAVELDIS_RIVER] CAPTURE_COMPLETE -> " + outDir);
            Application.Quit(0);
        }
    }
}
