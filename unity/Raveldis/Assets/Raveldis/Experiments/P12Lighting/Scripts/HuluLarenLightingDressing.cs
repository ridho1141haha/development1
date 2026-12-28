using System;
using System.Collections;
using System.IO;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Profiling;
using UnityEngine.Rendering;

namespace Raveldis.Experiments.P12Lighting
{
    /// <summary>
    /// P1.2-009 Isolated Lighting & Atmosphere Controller (3 static presets, zero SSAO, Rp0 procedural sky).
    /// [F6] Clear Day  |  [F7] Golden Afternoon (default)  |  [F8] Sunset
    /// </summary>
    public sealed class HuluLarenLightingDressing : MonoBehaviour
    {
        public Material skyMaterial;
        private Material activeSky;
        private Material previousSkybox;
        private Light sun;
        private int currentPreset = 1; // 0=ClearDay, 1=GoldenAfternoon, 2=Sunset

        void Start()
        {
            sun = FindAnyObjectByType<Light>();
            previousSkybox = RenderSettings.skybox;
            Shader s = Shader.Find("Raveldis/Exp/ToonSky");
            if (skyMaterial != null) activeSky = new Material(skyMaterial);
            else if (s != null) activeSky = new Material(s);

            if (activeSky != null)
            {
                RenderSettings.skybox = activeSky;
                RenderSettings.ambientMode = AmbientMode.Trilight;
            }
            ApplyPreset(currentPreset);

            if (Array.Exists(Environment.GetCommandLineArgs(), a => a == "-captureLight"))
                StartCoroutine(CaptureLightRoutine());
        }

        private void OnDestroy()
        {
            if (RenderSettings.skybox == activeSky)
                RenderSettings.skybox = previousSkybox;
            if (activeSky != null)
                Destroy(activeSky);
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.f6Key.wasPressedThisFrame) ApplyPreset(0);
            if (kb.f7Key.wasPressedThisFrame) ApplyPreset(1);
            if (kb.f8Key.wasPressedThisFrame) ApplyPreset(2);
        }

        public void ApplyPreset(int idx)
        {
            currentPreset = idx;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;

            if (idx == 0) // A: Clear Day (13:00, 60 deg)
            {
                if (sun != null)
                {
                    sun.transform.rotation = Quaternion.Euler(58f, -32f, 0f);
                    sun.color = Hex("#FFF9ED");
                    sun.intensity = 1.20f;
                }
                SetSky("#4D8AD2", "#74ACE2", "#B5D8F2", "#DCEBF5", "#FFF8DC", "#FFFFFF", "#B8CBE0", new Vector3(0.42f, 0.84f, 0.34f));
                RenderSettings.ambientSkyColor = Hex("#8EBCE5");
                RenderSettings.ambientEquatorColor = Hex("#B6CFE0");
                RenderSettings.ambientGroundColor = Hex("#5D734E");
                RenderSettings.fogColor = Hex("#D6E7F2");
                RenderSettings.fogStartDistance = 42f;
                RenderSettings.fogEndDistance = 155f;
            }
            else if (idx == 1) // B: Golden Afternoon (16:00, 32 deg — PRIMARY CANDIDATE!)
            {
                if (sun != null)
                {
                    sun.transform.rotation = Quaternion.Euler(32f, -42f, 0f);
                    sun.color = Hex("#FFE2B0");
                    sun.intensity = 1.32f;
                }
                SetSky("#679CD0", "#86B9E3", "#BBD9ED", "#F5D9AB", "#FFE4AC", "#FFF3DA", "#B7C7D7", new Vector3(0.55f, 0.44f, 0.70f));
                RenderSettings.ambientSkyColor = Hex("#92B9DC");
                RenderSettings.ambientEquatorColor = Hex("#DECBA8");
                RenderSettings.ambientGroundColor = Hex("#636647");
                RenderSettings.fogColor = Hex("#F0D7AC");
                RenderSettings.fogStartDistance = 40f;
                RenderSettings.fogEndDistance = 140f;
            }
            else // C: Sunset (17:30, 15 deg)
            {
                if (sun != null)
                {
                    sun.transform.rotation = Quaternion.Euler(16f, -55f, 0f);
                    sun.color = Hex("#FFAC70");
                    sun.intensity = 1.05f;
                }
                SetSky("#3C588C", "#6E76A8", "#C89598", "#F4AC76", "#FFD098", "#FFE2BE", "#9E849C", new Vector3(0.74f, 0.22f, 0.63f));
                RenderSettings.ambientSkyColor = Hex("#7A7DA8");
                RenderSettings.ambientEquatorColor = Hex("#CE9D84");
                RenderSettings.ambientGroundColor = Hex("#4E453B");
                RenderSettings.fogColor = Hex("#E5A77B");
                RenderSettings.fogStartDistance = 35f;
                RenderSettings.fogEndDistance = 125f;
            }
            DynamicGI.UpdateEnvironment();
        }

        private void SetSky(string zen, string up, string low, string hor, string sunC, string clL, string clS, Vector3 dir)
        {
            if (activeSky == null) return;
            activeSky.SetColor("_ZenithColor", Hex(zen));
            activeSky.SetColor("_UpperColor", Hex(up));
            activeSky.SetColor("_LowerColor", Hex(low));
            activeSky.SetColor("_HorizonColor", Hex(hor));
            activeSky.SetColor("_SunColor", Hex(sunC));
            activeSky.SetColor("_CloudLight", Hex(clL));
            activeSky.SetColor("_CloudShadow", Hex(clS));
            activeSky.SetVector("_SunDir", new Vector4(dir.x, dir.y, dir.z, 0f));
        }

        private static Color Hex(string h)
        {
            return ColorUtility.TryParseHtmlString(h, out Color c) ? c : Color.white;
        }

        private IEnumerator CaptureLightRoutine()
        {
            string outDir = Raveldis.P1.Diagnostics.RaveldisPathUtility.GetLocalOutputPath(@"Releases\P1.2-LightingPreview01\Evidence\Screenshots");
            Directory.CreateDirectory(outDir);
            var drawRec = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");

            // LGT-02: Clear Day
            ApplyPreset(0);
            yield return new WaitForSeconds(0.55f);
            ScreenCapture.CaptureScreenshot(Path.Combine(outDir, "LGT-02_ClearDay.png"));
            yield return new WaitForSeconds(0.35f);

            // LGT-03: Golden Afternoon (DEFAULT)
            ApplyPreset(1);
            yield return new WaitForSeconds(0.55f);
            ScreenCapture.CaptureScreenshot(Path.Combine(outDir, "LGT-03_GoldenAfternoon.png"));
            yield return new WaitForSeconds(0.35f);

            // Measure live Golden Afternoon FPS / P95 / DC
            var samples = new float[90];
            float sum = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                float ms = Time.unscaledDeltaTime * 1000f;
                samples[i] = ms; sum += ms; yield return null;
            }
            Array.Sort(samples);
            float avgFps = 1000f / Mathf.Max(0.0001f, sum / samples.Length);
            float p95 = samples[Mathf.Clamp(Mathf.RoundToInt(samples.Length * 0.95f), 0, samples.Length - 1)];
            long dc = drawRec.Valid ? drawRec.LastValue : -1;
            drawRec.Dispose();
            Debug.Log($"[RAVELDIS_LGT_PERF] preset=GoldenAfternoon | avgFps={avgFps:F2} | p95Ms={p95:F3} | drawCalls={dc} | allocMb={Profiler.GetTotalAllocatedMemoryLong() / (1024f * 1024f):F2}");

            // LGT-04: Sunset
            ApplyPreset(2);
            yield return new WaitForSeconds(0.55f);
            ScreenCapture.CaptureScreenshot(Path.Combine(outDir, "LGT-04_Sunset.png"));
            yield return new WaitForSeconds(0.35f);

            // Restore Golden Afternoon for hero shots
            ApplyPreset(1);
            yield return new WaitForSeconds(0.3f);
            var cam = Camera.main;
            var capGo = new GameObject("LgtCapCam");
            var cap = capGo.AddComponent<Camera>();
            cap.fieldOfView = 50f;
            cap.farClipPlane = 240f;
            if (cam != null) { cam.enabled = false; cap.clearFlags = CameraClearFlags.Skybox; }

            var shots = new (string name, Vector3 pos, Vector3 look)[]
            {
                ("LGT-07_WindmillWheat.png", new Vector3(-2.5f, 3.0f, -2.5f), new Vector3(3.2f, 4.2f, 8.8f)),
                ("LGT-08_RiverGlint.png",    new Vector3(-5.5f, 2.5f, -3.5f), new Vector3(2.2f, 1.2f, 3.8f)),
                ("LGT-12_Overview.png",      new Vector3(-16.5f, 11.5f, -18.5f), new Vector3(1.5f, 1.8f, 1.8f)),
            };
            foreach (var (name, pos, look) in shots)
            {
                cap.transform.position = pos;
                cap.transform.LookAt(look);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(outDir, name));
                yield return new WaitForSeconds(0.35f);
            }

            Debug.Log("[RAVELDIS_LGT] CAPTURE_COMPLETE -> " + outDir);
            Application.Quit(0);
        }
    }
}
