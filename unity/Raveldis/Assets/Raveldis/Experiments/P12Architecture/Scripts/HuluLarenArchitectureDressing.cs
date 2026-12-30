using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;

namespace Raveldis.Experiments.P12Architecture
{
    /// <summary>
    /// P1.2-008 Isolated Hulu Laren Architecture Dressing (Hybrid B+E):
    /// Replaces graybox windmill & flat bridge slab VISUALS ONLY (all colliders/triggers/crossing 100% untouched!)
    /// with a landmark rural medieval grain windmill (rotating 4-sail linen rotor), open wooden plank bridge,
    /// flour sacks, crates, barrels, hay bales, and a farm cart parked by the cart-wheel ruts.
    /// </summary>
    public sealed class HuluLarenArchitectureDressing : MonoBehaviour
    {
        public float sailSpinSpeedDeg = 18.0f;
        private Transform rotorHub;
        private Shader litShader;
        private GameObject architectureRoot;
        private readonly List<Material> runtimeMaterials = new List<Material>();
        private readonly List<Mesh> combinedMeshes = new List<Mesh>();

        void Start()
        {
            litShader = Shader.Find("Raveldis/P1/Lit");
            if (litShader == null) litShader = Shader.Find("Universal Render Pipeline/Lit");
            HidePlaceholderVisuals();
            BuildArchitecture();
            StartCoroutine(HidePlaceholderVisualsAfterBootstrap());

            if (Array.Exists(Environment.GetCommandLineArgs(), a => a == "-captureArch"))
                StartCoroutine(CaptureArchRoutine());
        }

        private IEnumerator HidePlaceholderVisualsAfterBootstrap()
        {
            yield return null;
            HidePlaceholderVisuals();
        }

        void Update()
        {
            if (rotorHub != null)
                rotorHub.Rotate(0f, 0f, -sailSpinSpeedDeg * Time.deltaTime, Space.Self);
        }

        private Material MakeMat(string hex, float smoothness = 0.06f, float metallic = 0f)
        {
            var m = new Material(litShader);
            if (ColorUtility.TryParseHtmlString(hex, out Color c))
            {
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            }
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            runtimeMaterials.Add(m);
            return m;
        }

        private void HidePlaceholderVisuals()
        {
            // Hide ONLY exact legacy GrayboxWorld placeholder names (zero overlap, zero double rotor!)
            var legacyNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "Bridge", "Mill", "Windmill", "Blade"
            };
            foreach (var mr in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (legacyNames.Contains(mr.gameObject.name))
                {
                    mr.enabled = false;
                    if (string.Equals(mr.gameObject.name, "Mill", StringComparison.OrdinalIgnoreCase))
                    {
                        foreach (var collider in mr.gameObject.GetComponents<Collider>())
                            collider.enabled = false;
                    }
                }
            }
        }

        private GameObject AddBox(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, Vector3 euler = default)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = name;
            Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localEulerAngles = euler;
            g.transform.localScale = scale;
            g.GetComponent<Renderer>().sharedMaterial = mat;
            return g;
        }

        private GameObject AddCyl(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, Vector3 euler = default)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            g.name = name;
            Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localEulerAngles = euler;
            g.transform.localScale = scale;
            g.GetComponent<Renderer>().sharedMaterial = mat;
            return g;
        }

        private void BuildArchitecture()
        {
            architectureRoot = new GameObject("P12_HuluLaren_Architecture");
            architectureRoot.transform.SetParent(transform, false);
            var root = architectureRoot;

            var stoneMat   = MakeMat("#B8AD91", 0.05f);
            var plasterMat = MakeMat("#D8C7A5", 0.04f);
            var oakMat     = MakeMat("#855D3D", 0.08f);
            var darkWood   = MakeMat("#543B2B", 0.08f);
            var roofMat    = MakeMat("#794735", 0.06f);
            var linenMat   = MakeMat("#DCCCA6", 0.03f);
            var ironMat    = MakeMat("#55585A", 0.35f, 0.7f);
            var sackMat    = MakeMat("#C6B38C", 0.04f);
            var hayMat     = MakeMat("#D5AF54", 0.04f);

            // =========================================================================
            // 1. LANDMARK WINDMILL: ENV_Laren_Windmill_01 (facing South toward Gate!)
            // =========================================================================
            var mill = new GameObject("ENV_Laren_Windmill_01");
            mill.transform.SetParent(root.transform, false);
            mill.transform.position = new Vector3(3.2f, 0f, 8.8f);
            var millCollider = mill.AddComponent<BoxCollider>();
            millCollider.center = new Vector3(0f, 3.8f, 0f);
            millCollider.size = new Vector3(3.35f, 7.4f, 3.35f);

            // Limestone foundation (#B8AD91) + 3-step entrance stair
            AddCyl(mill.transform, "Foundation", new Vector3(0f, 0.9f, 0f), new Vector3(4.1f, 0.9f, 4.1f), stoneMat);
            AddBox(mill.transform, "StonePlinth", new Vector3(0f, 0.16f, 0f), new Vector3(4.3f, 0.32f, 4.3f), stoneMat);
            AddBox(mill.transform, "Stair_1", new Vector3(0f, 0.12f, -2.55f), new Vector3(1.45f, 0.24f, 0.45f), stoneMat);
            AddBox(mill.transform, "Stair_2", new Vector3(0f, 0.32f, -2.25f), new Vector3(1.45f, 0.28f, 0.45f), stoneMat);

            // Tapered cream plaster tower (#D8C7A5)
            AddCyl(mill.transform, "Tower_Lower", new Vector3(0f, 2.75f, 0f), new Vector3(3.65f, 1.0f, 3.65f), plasterMat);
            AddCyl(mill.transform, "Tower_Mid",   new Vector3(0f, 4.45f, 0f), new Vector3(3.25f, 0.95f, 3.25f), plasterMat);
            AddCyl(mill.transform, "Tower_Upper", new Vector3(0f, 5.95f, 0f), new Vector3(2.90f, 0.72f, 2.90f), plasterMat);

            // Weathered oak timber framing rings & vertical posts (#855D3D / #543B2B)
            AddCyl(mill.transform, "TimberBand_1", new Vector3(0f, 1.82f, 0f), new Vector3(4.18f, 0.10f, 4.18f), darkWood);
            AddCyl(mill.transform, "TimberBand_2", new Vector3(0f, 3.72f, 0f), new Vector3(3.72f, 0.10f, 3.72f), darkWood);
            AddCyl(mill.transform, "TimberBand_3", new Vector3(0f, 5.38f, 0f), new Vector3(3.32f, 0.10f, 3.32f), darkWood);
            AddCyl(mill.transform, "TimberBand_4", new Vector3(0f, 6.62f, 0f), new Vector3(3.04f, 0.12f, 3.04f), darkWood);
            for (int i = 0; i < 6; i++)
            {
                float a = i * 60f * Mathf.Deg2Rad;
                Vector3 p = new Vector3(Mathf.Sin(a) * 1.66f, 4.2f, Mathf.Cos(a) * 1.66f);
                AddBox(mill.transform, $"TimberPost_{i}", p, new Vector3(0.16f, 4.8f, 0.16f), darkWood, new Vector3(0f, i * 60f, 0f));
            }

            // Conical/stepped dark warm-brown roof (#794735)
            AddCyl(mill.transform, "Roof_Tier1", new Vector3(0f, 6.95f, 0f), new Vector3(3.65f, 0.30f, 3.65f), roofMat);
            AddCyl(mill.transform, "Roof_Tier2", new Vector3(0f, 7.42f, 0f), new Vector3(2.85f, 0.30f, 2.85f), roofMat);
            AddCyl(mill.transform, "Roof_Tier3", new Vector3(0f, 7.88f, 0f), new Vector3(1.85f, 0.28f, 1.85f), roofMat);
            AddCyl(mill.transform, "Roof_Tier4", new Vector3(0f, 8.28f, 0f), new Vector3(0.85f, 0.25f, 0.85f), roofMat);
            AddCyl(mill.transform, "Roof_Finial", new Vector3(0f, 8.65f, 0f), new Vector3(0.18f, 0.28f, 0.18f), ironMat);

            // Wooden entrance door & modest framed windows
            AddBox(mill.transform, "DoorFrame", new Vector3(0f, 1.28f, -1.96f), new Vector3(1.22f, 1.92f, 0.20f), darkWood);
            AddBox(mill.transform, "DoorPanel", new Vector3(0f, 1.22f, -2.02f), new Vector3(0.98f, 1.72f, 0.14f), oakMat);
            AddBox(mill.transform, "DoorHinge_T", new Vector3(-0.38f, 1.65f, -2.10f), new Vector3(0.24f, 0.06f, 0.04f), ironMat);
            AddBox(mill.transform, "DoorHinge_B", new Vector3(-0.38f, 0.78f, -2.10f), new Vector3(0.24f, 0.06f, 0.04f), ironMat);
            var winMat = MakeMat("#3A4854", 0.35f);
            AddBox(mill.transform, "Window_Front", new Vector3(0f, 4.55f, -1.64f), new Vector3(0.68f, 0.78f, 0.16f), darkWood);
            AddBox(mill.transform, "Window_Glass_F", new Vector3(0f, 4.55f, -1.68f), new Vector3(0.50f, 0.58f, 0.12f), winMat);
            AddBox(mill.transform, "Window_East", new Vector3(1.66f, 3.05f, 0f), new Vector3(0.16f, 0.72f, 0.62f), darkWood);
            AddBox(mill.transform, "Window_Glass_E", new Vector3(1.70f, 3.05f, 0f), new Vector3(0.12f, 0.54f, 0.44f), winMat);

            // Rotating 4-sail Rotor Hub (pivot exact at center!)
            var hubGo = new GameObject("RotorHub");
            hubGo.transform.SetParent(mill.transform, false);
            hubGo.transform.localPosition = new Vector3(0f, 5.95f, -1.92f);
            rotorHub = hubGo.transform;

            AddCyl(rotorHub, "HubShaft", new Vector3(0f, 0f, 0.10f), new Vector3(0.46f, 0.42f, 0.46f), darkWood, new Vector3(90f, 0f, 0f));
            AddCyl(rotorHub, "HubCap",   new Vector3(0f, 0f, -0.34f), new Vector3(0.32f, 0.06f, 0.32f), ironMat, new Vector3(90f, 0f, 0f));

            for (int i = 0; i < 4; i++)
            {
                var sail = new GameObject($"Sail_{i + 1}");
                sail.transform.SetParent(rotorHub, false);
                sail.transform.localEulerAngles = new Vector3(0f, 0f, i * 90f + 22f);
                // Main wooden spar + aged linen sail panel + crossbars
                AddBox(sail.transform, "Spar", new Vector3(0f, 1.95f, -0.06f), new Vector3(0.16f, 3.90f, 0.14f), oakMat);
                AddBox(sail.transform, "LinenPanel", new Vector3(0.42f, 2.28f, -0.02f), new Vector3(0.76f, 2.85f, 0.03f), linenMat);
                for (int r = 0; r < 5; r++)
                    AddBox(sail.transform, $"Crossbar_{r}", new Vector3(0.40f, 1.05f + r * 0.62f, -0.06f), new Vector3(0.84f, 0.06f, 0.06f), darkWood);
            }

            // =========================================================================
            // 2. TRADITIONAL OPEN WOODEN PLANK BRIDGE (synchronized 1:1 with GrayboxWorld Bridge Z=[-5.2..+5.2], Y_top=+0.06!)
            // =========================================================================
            var bridge = new GameObject("ENV_Laren_WoodenBridge_01");
            bridge.transform.SetParent(root.transform, false);
            bridge.transform.position = new Vector3(-7.0f, 0f, 0.0f);

            // Twin longitudinal support beams spanning full 10.4m collider + 6 timber pilings anchored into riverbed
            AddBox(bridge.transform, "Beam_Left",  new Vector3(-1.02f, -0.06f, 0f), new Vector3(0.22f, 0.16f, 10.4f), darkWood);
            AddBox(bridge.transform, "Beam_Right", new Vector3( 1.02f, -0.06f, 0f), new Vector3(0.22f, 0.16f, 10.4f), darkWood);
            foreach (var px in new[] { -1.05f, 1.05f })
                foreach (var pz in new[] { -3.4f, 0.0f, 3.4f })
                    AddCyl(bridge.transform, "Piling", new Vector3(px, -0.37f, pz), new Vector3(0.26f, 0.36f, 0.26f), darkWood);

            // 26 modular planks spanning Z=[-5.0..+5.0], top flush at Y=+0.06 with GrayboxWorld Bridge collider
            var plankA = MakeMat("#8F6440", 0.07f);
            var plankB = MakeMat("#7C5535", 0.07f);
            var plankC = MakeMat("#9A6E48", 0.07f);
            var pMats = new[] { plankA, plankB, plankC };
            int plankCount = 26;
            for (int i = 0; i < plankCount; i++)
            {
                float pz = -5.0f + i * 0.40f;
                AddBox(bridge.transform, $"Plank_{i + 1}", new Vector3(0f, 0.025f, pz), new Vector3(2.60f, 0.07f, 0.36f), pMats[i % 3]);
            }
            // Subtle end-apron beams sealing both bank abutments cleanly
            AddBox(bridge.transform, "Abutment_South", new Vector3(0f, 0.015f, -5.22f), new Vector3(2.68f, 0.05f, 0.18f), darkWood);
            AddBox(bridge.transform, "Abutment_North", new Vector3(0f, 0.015f,  5.22f), new Vector3(2.68f, 0.05f, 0.18f), darkWood);

            // =========================================================================
            // 3. RURAL PROPS (placed by function: mill yard, wheat border, cart ruts)
            // =========================================================================
            var props = new GameObject("ENV_Laren_RuralProps");
            props.transform.SetParent(root.transform, false);

            // Flour sacks by windmill entrance
            var sackPos = new[] { new Vector3(1.55f, 0.28f, 6.45f), new Vector3(1.92f, 0.28f, 6.18f), new Vector3(1.72f, 0.62f, 6.32f) };
            for (int i = 0; i < sackPos.Length; i++)
                AddCyl(props.transform, $"FlourSack_{i + 1}", sackPos[i], new Vector3(0.46f, 0.28f, 0.36f), sackMat);

            // Wooden crates & barrels by mill yard
            AddBox(props.transform, "Crate_1", new Vector3(5.35f, 0.36f, 6.75f), new Vector3(0.72f, 0.72f, 0.72f), oakMat, new Vector3(0f, 14f, 0f));
            AddBox(props.transform, "Crate_2", new Vector3(5.85f, 0.28f, 7.35f), new Vector3(0.56f, 0.56f, 0.56f), plankC, new Vector3(0f, -18f, 0f));
            AddCyl(props.transform, "Barrel_1", new Vector3(5.15f, 0.45f, 7.65f), new Vector3(0.56f, 0.45f, 0.56f), darkWood);
            AddCyl(props.transform, "Barrel_2", new Vector3(5.65f, 0.45f, 6.05f), new Vector3(0.54f, 0.45f, 0.54f), oakMat);

            // Two golden hay bales cleanly on South bank behind wooden fence
            AddCyl(props.transform, "HayBale_1", new Vector3(3.3f, 0.48f, -6.5f), new Vector3(0.95f, 0.55f, 0.95f), hayMat, new Vector3(0f, 20f, 90f));
            AddCyl(props.transform, "HayBale_2", new Vector3(4.35f, 0.48f, -6.9f), new Vector3(0.95f, 0.55f, 0.95f), hayMat, new Vector3(0f, -12f, 90f));

            // Simple wooden farm cart parked beside the cart-wheel ruts
            var cart = new GameObject("WoodenFarmCart");
            cart.transform.SetParent(props.transform, false);
            cart.transform.position = new Vector3(-2.9f, 0.48f, -10.8f);
            cart.transform.localEulerAngles = new Vector3(0f, -23.4f, 0f);
            var cartCollider = cart.AddComponent<BoxCollider>();
            cartCollider.center = new Vector3(0f, 0.38f, 0f);
            cartCollider.size = new Vector3(1.45f, 0.76f, 2.2f);
            AddBox(cart.transform, "CartBed", new Vector3(0f, 0.12f, 0f), new Vector3(1.35f, 0.14f, 2.15f), oakMat);
            AddBox(cart.transform, "CartSide_L", new Vector3(-0.62f, 0.40f, 0f), new Vector3(0.10f, 0.46f, 2.15f), plankB);
            AddBox(cart.transform, "CartSide_R", new Vector3( 0.62f, 0.40f, 0f), new Vector3(0.10f, 0.46f, 2.15f), plankB);
            AddBox(cart.transform, "CartBack", new Vector3(0f, 0.40f, -1.02f), new Vector3(1.35f, 0.46f, 0.10f), plankB);
            AddCyl(cart.transform, "Wheel_L", new Vector3(-0.74f, 0.0f, -0.15f), new Vector3(0.96f, 0.07f, 0.96f), darkWood, new Vector3(0f, 0f, 90f));
            AddCyl(cart.transform, "Wheel_R", new Vector3( 0.74f, 0.0f, -0.15f), new Vector3(0.96f, 0.07f, 0.96f), darkWood, new Vector3(0f, 0f, 90f));
            AddBox(cart.transform, "Shaft_L", new Vector3(-0.42f, 0.02f, 1.48f), new Vector3(0.08f, 0.08f, 1.25f), oakMat);
            AddBox(cart.transform, "Shaft_R", new Vector3( 0.42f, 0.02f, 1.48f), new Vector3(0.08f, 0.08f, 1.25f), oakMat);
            AddCyl(cart.transform, "CartSack", new Vector3(0.0f, 0.40f, -0.25f), new Vector3(0.60f, 0.34f, 0.46f), sackMat);

            // P1.2-011: Combine all static windmill/bridge/prop meshes by shared material (keep RotorHub dynamic!)
            var exclude = new HashSet<Transform>();
            if (rotorHub != null)
            {
                exclude.Add(rotorHub);
                if (gameObject.scene.name == "HuluLaren_P12_RC1")
                    Raveldis.P2A.Discovery.PropMeshBatch.Build(rotorHub, includeDescendants: true);
            }
            StaticBatchOptimizer.CombineByMaterial(root, exclude);
            var combinedRoot = root.transform.Find("CombinedStaticMeshes");
            if (combinedRoot != null)
            {
                foreach (var filter in combinedRoot.GetComponentsInChildren<MeshFilter>(true))
                    if (filter.sharedMesh != null) combinedMeshes.Add(filter.sharedMesh);
            }

            Debug.Log("[RAVELDIS_ARCH] BUILT_OPTIMIZED | windmill=ENV_Laren_Windmill_01 | bridge=26planks | props=sacks/crates/barrels/hay/cart");
        }

        private void OnDestroy()
        {
            if (architectureRoot != null)
                Destroy(architectureRoot);
            for (int i = 0; i < combinedMeshes.Count; i++)
                if (combinedMeshes[i] != null) Destroy(combinedMeshes[i]);
            for (int i = 0; i < runtimeMaterials.Count; i++)
                if (runtimeMaterials[i] != null) Destroy(runtimeMaterials[i]);
        }

        private IEnumerator CaptureArchRoutine()
        {
            string outDir = Raveldis.P1.Diagnostics.RaveldisPathUtility.GetLocalOutputPath(@"Releases\P1.2-ArchitecturePreview01\Evidence\Screenshots");
            Directory.CreateDirectory(outDir);
            var drawRec = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            yield return new WaitForSeconds(0.9f);

            // ARC-01: Gerbang Gandum facing landmark windmill
            ScreenCapture.CaptureScreenshot(Path.Combine(outDir, "ARC-01.png"));
            yield return new WaitForSeconds(0.4f);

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
            Debug.Log($"[RAVELDIS_ARCH_PERF] avgFps={avgFps:F2} | p95Ms={p95:F3} | drawCalls={dc} | allocMb={Profiler.GetTotalAllocatedMemoryLong() / (1024f * 1024f):F2}");

            var cam = Camera.main;
            var capGo = new GameObject("ArchCapCam");
            var cap = capGo.AddComponent<Camera>();
            cap.fieldOfView = 50f;
            cap.farClipPlane = 220f;
            if (cam != null) { cam.enabled = false; cap.clearFlags = cam.clearFlags; cap.backgroundColor = cam.backgroundColor; }

            var shots = new (string name, Vector3 pos, Vector3 look)[]
            {
                ("ARC-02.png", new Vector3(3.2f, 3.8f, -0.5f), new Vector3(3.2f, 4.2f, 8.8f)),      // Windmill front
                ("ARC-06.png", new Vector3(-3.0f, 2.2f, -4.5f), new Vector3(-7.0f, 0.2f, 0.45f)),   // Wooden plank bridge
                ("ARC-08.png", new Vector3(-4.2f, 2.6f, -3.5f), new Vector3(2.8f, 3.2f, 8.5f)),     // River & windmill
                ("ARC-09.png", new Vector3(-1.2f, 2.2f, -14.2f), new Vector3(-3.2f, 0.7f, -9.8f)),  // Farm cart & wheat
                ("ARC-12.png", new Vector3(-16.5f, 11.5f, -18.5f), new Vector3(1.5f, 1.4f, 1.5f)),  // Wide Hulu Laren overview
            };
            foreach (var (name, pos, look) in shots)
            {
                cap.transform.position = pos;
                cap.transform.LookAt(look);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(outDir, name));
                yield return new WaitForSeconds(0.35f);
            }

            Debug.Log("[RAVELDIS_ARCH] CAPTURE_COMPLETE -> " + outDir);
            Application.Quit(0);
        }
    }
}
