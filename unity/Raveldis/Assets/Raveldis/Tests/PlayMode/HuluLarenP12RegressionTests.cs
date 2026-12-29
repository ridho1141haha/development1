using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using Raveldis.P1.Diagnostics;
using Raveldis.P1.Feedback;
using Raveldis.P1.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

/// <summary>
/// Automated PlayMode regression suite covering P1.2 visual dressing, colliders,
/// shaders, batching idempotency, lifecycle cleanup, and P1 runtime optimizations.
/// Resolves P1.2 types from Assembly-CSharp so existing assembly layout & Assembly-CSharp.dll stay intact.
/// </summary>
public class HuluLarenP12RegressionTests : InputTestFixture
{
    private GameObject camObj;
    private GameObject p1Obj;
    private GameObject extraObj;

    private static Type ResolveExpType(string fullName)
    {
        Type t = Type.GetType(fullName + ", Assembly-CSharp");
        Assert.IsNotNull(t, $"Could not resolve type '{fullName}' from Assembly-CSharp.");
        return t;
    }

    [SetUp]
    public override void Setup()
    {
        base.Setup();
        Time.captureFramerate = 60;
        InputSystem.AddDevice<Keyboard>();
        InputSystem.AddDevice<Mouse>();
        foreach (var es in UnityEngine.Object.FindObjectsByType<UnityEngine.EventSystems.EventSystem>(FindObjectsSortMode.None))
            es.enabled = false;
    }

    [TearDown]
    public override void TearDown()
    {
        Time.captureFramerate = 0;
        if (extraObj != null) UnityEngine.Object.DestroyImmediate(extraObj);
        if (p1Obj != null) UnityEngine.Object.DestroyImmediate(p1Obj);
        if (camObj != null) UnityEngine.Object.DestroyImmediate(camObj);
        extraObj = null;
        p1Obj = null;
        camObj = null;
        base.TearDown();
    }

    private void CreateMainCamera()
    {
        camObj = new GameObject("P12TestCamera");
        camObj.tag = "MainCamera";
        camObj.AddComponent<Camera>();
    }

    [UnityTest]
    public IEnumerator P12_01_Architecture_Colliders_IdempotentBatching_AndCleanup()
    {
        CreateMainCamera();

        // Spawn Architecture BEFORE HuluLarenP1 to verify bootstrap-order resilience.
        Type archType = ResolveExpType("Raveldis.Experiments.P12Architecture.HuluLarenArchitectureDressing");
        Type optType = ResolveExpType("Raveldis.Experiments.P12Architecture.StaticBatchOptimizer");
        MethodInfo combineMethod = optType.GetMethod("CombineByMaterial", BindingFlags.Public | BindingFlags.Static);
        Assert.IsNotNull(combineMethod);

        extraObj = new GameObject("P12ArchTestBootstrap");
        extraObj.AddComponent(archType);

        p1Obj = new GameObject("HuluLarenP1Root");
        p1Obj.AddComponent<HuluLarenP1>();

        yield return null;
        yield return null;
        yield return null;

        GameObject oldMill = GameObject.Find("Mill");
        Assert.IsNotNull(oldMill, "Legacy Mill should exist under GrayboxWorld.");
        var oldMillRenderer = oldMill.GetComponent<MeshRenderer>();
        var oldMillCollider = oldMill.GetComponent<Collider>();
        Assert.IsFalse(oldMillRenderer.enabled, "Legacy Mill MeshRenderer must be hidden.");
        Assert.IsFalse(oldMillCollider.enabled, "Legacy Mill Collider must be disabled to prevent invisible walls.");

        GameObject newMill = GameObject.Find("ENV_Laren_Windmill_01");
        Assert.IsNotNull(newMill, "Visual windmill ENV_Laren_Windmill_01 must exist.");
        Assert.Less(Vector3.Distance(newMill.transform.position, new Vector3(3.2f, 0f, 8.8f)), 0.01f);
        var newMillCol = newMill.GetComponent<BoxCollider>();
        Assert.IsNotNull(newMillCol, "ENV_Laren_Windmill_01 must have a BoxCollider.");
        Assert.IsTrue(newMillCol.enabled);

        GameObject cart = GameObject.Find("WoodenFarmCart");
        Assert.IsNotNull(cart, "WoodenFarmCart must exist.");
        var cartCol = cart.GetComponent<BoxCollider>();
        Assert.IsNotNull(cartCol, "WoodenFarmCart must have a BoxCollider.");
        Assert.IsTrue(cartCol.enabled);

        GameObject archRoot = GameObject.Find("P12_HuluLaren_Architecture");
        Assert.IsNotNull(archRoot);
        Assert.IsNotNull(archRoot.transform.Find("CombinedStaticMeshes"), "StaticBatchOptimizer should create CombinedStaticMeshes.");

        int secondBatchCount = (int)combineMethod.Invoke(null, new object[] { archRoot, null });
        Assert.AreEqual(0, secondBatchCount, "StaticBatchOptimizer.CombineByMaterial must be idempotent.");

        UnityEngine.Object.Destroy(extraObj);
        extraObj = null;
        yield return null;
        Assert.IsNull(GameObject.Find("P12_HuluLaren_Architecture"), "Architecture root must be cleaned up on destroy.");
    }

    [UnityTest]
    public IEnumerator P12_02_Environment_VertexWindShader_NoGlobalRotation_AndFenceColliders()
    {
        CreateMainCamera();

        Type envType = ResolveExpType("Raveldis.Experiments.P12Environment.HuluLarenEnvironmentDressing");
        Shader windShader = Shader.Find("Raveldis/Exp/ToonFoliageWind");
        Assert.IsNotNull(windShader, "Raveldis/Exp/ToonFoliageWind shader must be available.");

        var keepMat = new Material(windShader);
        extraObj = new GameObject("P12EnvTestBootstrap");
        var envComp = extraObj.AddComponent(envType);
        envType.GetField("foliageWindMaterial").SetValue(envComp, keepMat);
        envType.GetField("grassInstanceTarget").SetValue(envComp, 400);

        yield return null;
        yield return null;

        GameObject grassGo = GameObject.Find("Grass_Chunked_6000");
        GameObject wheatGo = GameObject.Find("Wheat_Golden_Chunked");
        Assert.IsNotNull(grassGo, "Grass_Chunked_6000 must exist.");
        Assert.IsNotNull(wheatGo, "Wheat_Golden_Chunked must exist.");

        var grassMat = grassGo.GetComponent<MeshRenderer>().sharedMaterial;
        var wheatMat = wheatGo.GetComponent<MeshRenderer>().sharedMaterial;
        Assert.AreEqual("Raveldis/Exp/ToonFoliageWind", grassMat.shader.name);
        Assert.AreEqual("Raveldis/Exp/ToonFoliageWind", wheatMat.shader.name);
        Assert.Greater(grassMat.GetFloat("_WindSpeed"), 0f);

        for (int i = 0; i < 6; i++) yield return null;
        Assert.AreEqual(Quaternion.identity, grassGo.transform.localRotation, "Grass mesh must NOT rotate globally.");
        Assert.AreEqual(Quaternion.identity, wheatGo.transform.localRotation, "Wheat mesh must NOT rotate globally.");

        for (int i = 1; i <= 5; i++)
        {
            GameObject rail = GameObject.Find($"WoodenFence_Rail_{i}");
            GameObject post = GameObject.Find($"WoodenFence_Post_{i}");
            Assert.IsNotNull(rail);
            Assert.IsNotNull(post);
            Assert.AreEqual(1, rail.GetComponents<BoxCollider>().Length, $"Fence rail {i} should have exactly 1 BoxCollider.");
            Assert.AreEqual(1, post.GetComponents<BoxCollider>().Length, $"Fence post {i} should have exactly 1 BoxCollider.");
        }

        UnityEngine.Object.Destroy(extraObj);
        extraObj = null;
        UnityEngine.Object.Destroy(keepMat);
        yield return null;
        Assert.IsNull(GameObject.Find("P12_HuluLaren_Dressing"), "Environment root must be cleaned up on destroy.");
    }

    [UnityTest]
    public IEnumerator P12_03_River_HidesLegacyCurrent_AndPulsesFoamCollarsXZ()
    {
        CreateMainCamera();

        // Spawn River BEFORE HuluLarenP1 to test bootstrap-order resilience.
        Type riverType = ResolveExpType("Raveldis.Experiments.P12River.HuluLarenRiverDressing");
        extraObj = new GameObject("P12RiverTestBootstrap");
        extraObj.AddComponent(riverType);

        p1Obj = new GameObject("HuluLarenP1Root");
        p1Obj.AddComponent<HuluLarenP1>();

        yield return null;
        yield return null;
        yield return null;

        GameObject legacyCurrent = GameObject.Find("Current");
        Assert.IsNotNull(legacyCurrent, "Legacy GrayboxWorld Current must exist.");
        Assert.IsFalse(legacyCurrent.GetComponent<MeshRenderer>().enabled, "Legacy Current MeshRenderer must be hidden.");

        GameObject foamRoot = GameObject.Find("FoamCollars");
        Assert.IsNotNull(foamRoot);
        Assert.AreEqual(5, foamRoot.transform.childCount);
        Assert.AreEqual(Vector3.one, foamRoot.transform.localScale, "FoamCollars parent must not be scaled.");

        Transform firstRing = foamRoot.transform.GetChild(0);
        Vector3 s0 = firstRing.localScale;
        for (int i = 0; i < 15; i++) yield return null;
        Vector3 s1 = firstRing.localScale;

        Assert.AreEqual(s0.y, s1.y, 0.0001f, "Foam ring Y thickness should remain constant.");
        Assert.Greater(Mathf.Abs(s1.x - s0.x), 0.0005f, "Foam ring X scale should pulse over time.");
        Assert.Greater(Mathf.Abs(s1.z - s0.z), 0.0005f, "Foam ring Z scale should pulse over time.");
    }

    [UnityTest]
    public IEnumerator P12_04_Lighting_AppliesPresets_AndRestoresSkyboxOnDestroy()
    {
        CreateMainCamera();
        var sunObj = new GameObject("TestSun");
        var sunLight = sunObj.AddComponent<Light>();
        sunLight.type = LightType.Directional;

        Material originalSkybox = RenderSettings.skybox;
        Type lightingType = ResolveExpType("Raveldis.Experiments.P12Lighting.HuluLarenLightingDressing");
        MethodInfo applyPreset = lightingType.GetMethod("ApplyPreset", BindingFlags.Public | BindingFlags.Instance);
        Assert.IsNotNull(applyPreset);

        extraObj = new GameObject("P12LightTestBootstrap");
        var lightComp = extraObj.AddComponent(lightingType);
        yield return null;

        Assert.IsNotNull(RenderSettings.skybox);
        Assert.AreNotSame(originalSkybox, RenderSettings.skybox, "ToonSky skybox should be active.");
        Assert.IsTrue(RenderSettings.fog, "Horizon fog should be enabled.");

        applyPreset.Invoke(lightComp, new object[] { 0 });
        float clearIntensity = sunLight.intensity;
        applyPreset.Invoke(lightComp, new object[] { 2 });
        float sunsetIntensity = sunLight.intensity;
        Assert.AreNotEqual(clearIntensity, sunsetIntensity, "Lighting presets should update directional light intensity.");

        UnityEngine.Object.Destroy(extraObj);
        extraObj = null;
        yield return null;

        Assert.AreSame(originalSkybox, RenderSettings.skybox, "Lighting dressing must restore previous skybox on destroy.");
        UnityEngine.Object.DestroyImmediate(sunObj);
    }

    [UnityTest]
    public IEnumerator P12_05_Interaction_FootprintPoolTransparent_AndCleanup()
    {
        CreateMainCamera();
        p1Obj = new GameObject("HuluLarenP1Root");
        p1Obj.AddComponent<HuluLarenP1>();

        Type interType = ResolveExpType("Raveldis.Experiments.P12Interaction.HuluLarenEnvironmentInteraction");
        extraObj = new GameObject("P12InteractionTestBootstrap");
        var interComp = extraObj.AddComponent(interType);
        interType.GetField("ambientAudioEnabled").SetValue(interComp, false);

        yield return null;
        yield return null;

        Transform pool = extraObj.transform.Find("P12_FootprintPool");
        Assert.IsNotNull(pool);
        Assert.AreEqual(24, pool.childCount);

        var firstFpRenderer = pool.GetChild(0).GetComponent<Renderer>();
        Material fpMat = firstFpRenderer.sharedMaterial;
        Assert.IsNotNull(fpMat);
        Assert.AreEqual((int)RenderQueue.Transparent, fpMat.renderQueue);
        if (fpMat.HasProperty("_Surface"))
            Assert.AreEqual(1f, fpMat.GetFloat("_Surface"), 0.01f);

        UnityEngine.Object.Destroy(extraObj);
        extraObj = null;
        yield return null;
    }

    [UnityTest]
    public IEnumerator P12_06_Core_FeedbackPoolTransparent_DebugOverlayDisabled_AndLazyPerfSampler()
    {
        CreateMainCamera();
        p1Obj = new GameObject("HuluLarenP1Root");
        var p1 = p1Obj.AddComponent<HuluLarenP1>();

        yield return null;
        yield return null;

        // 1. FeedbackPool material must be Transparent so alpha fade works.
        FieldInfo sharedMatField = typeof(FeedbackPool).GetField("sharedMat", BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.IsNotNull(sharedMatField);
        var fxMat = sharedMatField.GetValue(p1.FeedbackPool) as Material;
        Assert.IsNotNull(fxMat);
        if (fxMat.shader.name != "Sprites/Default")
        {
            Assert.AreEqual((int)RenderQueue.Transparent, fxMat.renderQueue, "FeedbackPool material must use Transparent queue.");
            if (fxMat.HasProperty("_Surface"))
                Assert.AreEqual(1f, fxMat.GetFloat("_Surface"), 0.01f, "FeedbackPool material must enable URP Transparent surface.");
        }

        // 2. DebugHUDOverlay should be disabled in default Player mode and enabled in Debug mode.
        var overlay = p1Obj.GetComponent<DebugHUDOverlay>();
        Assert.IsNotNull(overlay, "DebugHUDOverlay should be attached to HuluLarenP1Root.");
        Assert.IsFalse(overlay.enabled, "DebugHUDOverlay must be disabled in default Player HUD mode.");
        p1.SetHUDMode(HUDMode.Debug);
        Assert.IsTrue(overlay.enabled, "DebugHUDOverlay must enable in Debug HUD mode.");
        p1.SetHUDMode(HUDMode.Player);
        Assert.IsFalse(overlay.enabled, "DebugHUDOverlay must disable when leaving Debug HUD mode.");

        // 3. PerformanceRecorder must NOT allocate FrameTimeSampler unless benchmark CLI flag is active.
        FieldInfo recField = typeof(HuluLarenP1).GetField("perfRecorder", BindingFlags.NonPublic | BindingFlags.Instance);
        var rec = recField.GetValue(p1) as PerformanceRecorder;
        Assert.IsNotNull(rec);
        FieldInfo samplerField = typeof(PerformanceRecorder).GetField("sampler", BindingFlags.NonPublic | BindingFlags.Instance);
        if (!rec.IsBenchmarkActive)
            Assert.IsNull(samplerField.GetValue(rec), "FrameTimeSampler should remain null during normal gameplay.");
    }

    [Test]
    public void P12_07_CustomShaders_Compile_AndToonHybridHasDepthOnlyPass()
    {
        string[] requiredShaders =
        {
            "Raveldis/P1/Lit",
            "Raveldis/P1/TransparentUnlit",
            "Raveldis/Exp/ToonHybridBE",
            "Raveldis/Exp/ToonRiver",
            "Raveldis/Exp/ToonFoliageWind",
            "Raveldis/Exp/ToonSky"
        };

        foreach (string name in requiredShaders)
        {
            Shader sh = Shader.Find(name);
            Assert.IsNotNull(sh, $"Required shader '{name}' not found.");
            Assert.AreNotEqual("Hidden/InternalErrorShader", sh.name, $"Shader '{name}' failed to compile.");
        }

        var p1LitMat = new Material(Shader.Find("Raveldis/P1/Lit"));
        try
        {
            Assert.GreaterOrEqual(p1LitMat.FindPass("ForwardLit"), 0, "Raveldis/P1/Lit must include a ForwardLit pass.");
            Assert.GreaterOrEqual(p1LitMat.FindPass("ShadowCaster"), 0, "Raveldis/P1/Lit must include a ShadowCaster pass.");
            Assert.GreaterOrEqual(p1LitMat.FindPass("DepthOnly"), 0, "Raveldis/P1/Lit must include a DepthOnly pass.");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(p1LitMat);
        }

        var hybridMat = new Material(Shader.Find("Raveldis/Exp/ToonHybridBE"));
        try
        {
            Assert.GreaterOrEqual(hybridMat.FindPass("DepthOnly"), 0, "ToonHybridBE must include a DepthOnly pass.");
            Assert.GreaterOrEqual(hybridMat.FindPass("ShadowCaster"), 0, "ToonHybridBE must include a ShadowCaster pass.");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(hybridMat);
        }
    }
}
