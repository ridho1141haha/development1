using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Raveldis.P1.Character;
using Raveldis.P1.Diagnostics;
using Raveldis.P1.Feedback;
using Raveldis.P1.Traversal;
using Raveldis.P1.UI;
using Raveldis.P1.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor;
#endif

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
    private readonly List<GameObject> spawnedExtras = new List<GameObject>();
    private Keyboard keyboard;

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
        keyboard = InputSystem.AddDevice<Keyboard>();
        InputSystem.AddDevice<Mouse>();
        foreach (var es in UnityEngine.Object.FindObjectsByType<UnityEngine.EventSystems.EventSystem>(FindObjectsSortMode.None))
            es.enabled = false;
    }

    [TearDown]
    public override void TearDown()
    {
        Time.captureFramerate = 0;
        for (int i = spawnedExtras.Count - 1; i >= 0; i--)
            if (spawnedExtras[i] != null) UnityEngine.Object.DestroyImmediate(spawnedExtras[i]);
        spawnedExtras.Clear();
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

    private HuluLarenP1 SpawnCoreP1()
    {
        CreateMainCamera();
        p1Obj = new GameObject("HuluLarenP1Root");
        var p1 = p1Obj.AddComponent<HuluLarenP1>();
        p1.ApplyMovementProfile(MovementProfileType.Responsive, false, AirControlProfileType.BalancedAir, JumpTimingProfileType.Forgiving);
        return p1;
    }

    private static Transform FindChildDeep(Transform root, string name)
    {
        if (root == null) return null;
        if (root.name == name) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform hit = FindChildDeep(root.GetChild(i), name);
            if (hit != null) return hit;
        }
        return null;
    }

    private static float MeasureUpperArmAngleFromDownDeg(GameObject humanoidRoot, bool left)
    {
        Transform upper = FindChildDeep(humanoidRoot.transform, left ? "LeftUpperArm" : "RightUpperArm");
        Transform lower = FindChildDeep(humanoidRoot.transform, left ? "LeftLowerArm" : "RightLowerArm");
        Assert.IsNotNull(upper, "Upper arm bone missing.");
        Assert.IsNotNull(lower, "Lower arm bone missing.");
        Vector3 dir = (lower.position - upper.position).normalized;
        return Vector3.Angle(dir, Vector3.down);
    }

    private Component AttachHumanoidSpawner()
    {
#if UNITY_EDITOR
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Raveldis/Experiments/P12Character/Prefabs/CHR_Human_Prototype.prefab");
        Assert.IsNotNull(prefab, "CHR_Human_Prototype.prefab must exist.");
        Type spawnerType = ResolveExpType("Raveldis.Experiments.P12Character.P12PreviewCharacterSpawner");
        var spawnerObj = new GameObject("P12CharTestBootstrap");
        spawnedExtras.Add(spawnerObj);
        Component comp = spawnerObj.AddComponent(spawnerType);
        spawnerType.GetField("humanoidPrefab").SetValue(comp, prefab);
        return comp;
#else
        Assert.Ignore("Requires Editor AssetDatabase to load CHR_Human_Prototype.prefab.");
        return null;
#endif
    }

    [UnityTest]
    public IEnumerator P12_08_Character_IdleInitialization_NoAPose_AndLocomotionTransitions()
    {
        HuluLarenP1 p1 = SpawnCoreP1();
        Component spawner = AttachHumanoidSpawner();

        for (int i = 0; i < 15; i++) yield return null;

        Type spawnerType = spawner.GetType();
        var humanoid = spawnerType.GetProperty("SpawnedHumanoid").GetValue(spawner) as GameObject;
        var animator = spawnerType.GetProperty("ActiveAnimator").GetValue(spawner) as Animator;
        Assert.IsNotNull(humanoid, "Spawned humanoid must exist.");
        Assert.IsNotNull(animator, "Humanoid Animator must exist.");
        Assert.IsFalse(animator.applyRootMotion, "Root motion must stay disabled to prevent drift.");
        Assert.IsTrue(animator.GetBool("Grounded"), "Animator Grounded must initialize to true.");
        Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName("Locomotion"), "Animator must start in Locomotion state.");
        Assert.Less(animator.GetFloat("Speed"), 0.05f, "Idle Speed parameter must be near zero at spawn.");

        float leftAngle = MeasureUpperArmAngleFromDownDeg(humanoid, true);
        float rightAngle = MeasureUpperArmAngleFromDownDeg(humanoid, false);
        var clipInfos = animator.GetCurrentAnimatorClipInfo(0);
        string clipDesc = clipInfos.Length > 0 && clipInfos[0].clip != null
            ? $"{clipInfos[0].clip.name}(w={clipInfos[0].weight:F2},human={clipInfos[0].clip.isHumanMotion},empty={clipInfos[0].clip.empty})"
            : "NONE";
        var stInfo = animator.GetCurrentAnimatorStateInfo(0);
        Debug.Log($"[P12_08_DIAG] isInit={animator.isInitialized} isHuman={animator.isHuman} hasAvatar={(animator.avatar != null)} avatarValid={(animator.avatar != null && animator.avatar.isValid)} avatarHuman={(animator.avatar != null && animator.avatar.isHuman)} ctrl={(animator.runtimeAnimatorController != null ? animator.runtimeAnimatorController.name : "NULL")} culling={animator.cullingMode} enabled={animator.enabled} stateNormTime={stInfo.normalizedTime:F3} clip={clipDesc} leftAngle={leftAngle:F2} rightAngle={rightAngle:F2}");
        Assert.Less(leftAngle, 25f, $"Left arm should hang naturally in Idle (not A-pose), got {leftAngle:F1} deg.");
        Assert.Less(rightAngle, 25f, $"Right arm should hang naturally in Idle (not A-pose), got {rightAngle:F1} deg.");

        Vector3 idleStartPos = p1.Player.transform.position;
        for (int i = 0; i < 20; i++) yield return null;
        Assert.Less(Vector3.Distance(idleStartPos, p1.Player.transform.position), 0.02f, "Idle must not cause root motion drift.");

        // Walk transition (W + LeftCtrl)
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.LeftCtrl));
        for (int i = 0; i < 25; i++) yield return null;
        float walkSpeed = animator.GetFloat("Speed");
        Assert.Greater(walkSpeed, 1.0f, $"Walk Speed parameter should increase, got {walkSpeed:F2}.");

        // Jog/Run transition (W)
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
        for (int i = 0; i < 25; i++) yield return null;
        float jogSpeed = animator.GetFloat("Speed");
        Assert.Greater(jogSpeed, 3.2f, $"Jog Speed parameter should rise above walk, got {jogSpeed:F2}.");

        // Return cleanly to Idle
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        for (int i = 0; i < 40; i++) yield return null;
        Assert.Less(animator.GetFloat("Speed"), 0.05f, "Animator Speed must settle back to Idle (0).");
        Assert.IsTrue(animator.GetBool("Grounded"), "Animator Grounded must stay true after stopping.");
        Assert.Less(MeasureUpperArmAngleFromDownDeg(humanoid, true), 25f, "Left arm must return to relaxed Idle pose.");
        Assert.Less(MeasureUpperArmAngleFromDownDeg(humanoid, false), 25f, "Right arm must return to relaxed Idle pose.");
    }

    [UnityTest]
    public IEnumerator P12_09_Character_IdleAfterRespawn_ResetsAnimatorCleanly()
    {
        HuluLarenP1 p1 = SpawnCoreP1();
        Component spawner = AttachHumanoidSpawner();

        for (int i = 0; i < 15; i++) yield return null;

        Type spawnerType = spawner.GetType();
        var humanoid = spawnerType.GetProperty("SpawnedHumanoid").GetValue(spawner) as GameObject;
        var animator = spawnerType.GetProperty("ActiveAnimator").GetValue(spawner) as Animator;
        Assert.IsNotNull(humanoid);
        Assert.IsNotNull(animator);

        // Walk off South bank into river until respawn fires
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
        int guard = 0;
        while (p1.RiverFalls == 0 && guard++ < 240) yield return null;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return null;
        yield return null;

        Assert.AreEqual(1, p1.RiverFalls, "Player should have triggered one river respawn.");
        Assert.IsFalse(animator.applyRootMotion, "Root motion must stay disabled after respawn.");
        Assert.IsTrue(animator.GetBool("Grounded"), "Animator Grounded must reset to true after respawn.");
        Assert.Less(animator.GetFloat("Speed"), 0.05f, "Animator Speed must reset to 0 after respawn.");
        Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName("Locomotion"), "Animator must be in Locomotion Idle after respawn.");
        Assert.Less(MeasureUpperArmAngleFromDownDeg(humanoid, true), 25f, "Left arm must be relaxed Idle (not A-pose) after respawn.");
        Assert.Less(MeasureUpperArmAngleFromDownDeg(humanoid, false), 25f, "Right arm must be relaxed Idle (not A-pose) after respawn.");
    }

    [UnityTest]
    public IEnumerator P12_12_ColdBoot_AttachesTravelerBeforeFirstRenderedFrame_AndKeepsCameraFree()
    {
        HuluLarenP1 p1 = SpawnCoreP1();
        Component spawner = AttachHumanoidSpawner();

        yield return null;

        Type spawnerType = spawner.GetType();
        Assert.AreEqual(typeof(void), spawnerType.GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic).ReturnType,
            "Character startup must not defer initialization through a yielding Start coroutine.");
        var humanoid = spawnerType.GetProperty("SpawnedHumanoid").GetValue(spawner) as GameObject;
        Assert.IsNotNull(humanoid, "Traveler must be attached during startup, before the first rendered frame.");
        Transform fallbackCoat = FindChildDeep(p1.BodyVisual, "Coat");
        Assert.IsNotNull(fallbackCoat);
        Assert.IsFalse(fallbackCoat.GetComponent<Renderer>().enabled,
            "The red fallback Coat must not render with the first-frame Traveler.");
        Assert.AreEqual(-25f, p1.Yaw, 0.001f);
        Assert.AreEqual(18f, p1.Pitch, 0.001f);
        Assert.AreEqual(4.5f, p1.CameraCurrentDistance, 0.001f);
        Assert.AreEqual(0.30f, p1.OrbitCamera.ShoulderOffset, 0.001f);

        p1.OrbitCamera.ApplyLook(new Vector2(4f, 0f));
        Assert.AreEqual(-21f, p1.Yaw, 0.001f, "The startup composition must not lock camera orbit.");
    }

    [UnityTest]
    public IEnumerator P12_10_RiverDetection_BothSides_AndWaterElevationSync()
    {
        HuluLarenP1 p1 = SpawnCoreP1();
        Type riverType = ResolveExpType("Raveldis.Experiments.P12River.HuluLarenRiverDressing");
        var riverObj = new GameObject("P12RiverSyncTest");
        spawnedExtras.Add(riverObj);
        riverObj.AddComponent(riverType);

        for (int i = 0; i < 5; i++) yield return null;

        GameObject waterSurf = GameObject.Find("StylizedRiver_Surface");
        Assert.IsNotNull(waterSurf, "StylizedRiver_Surface must exist.");
        Assert.AreEqual(GrayboxWorld.RiverSurfaceY, waterSurf.transform.position.y, 0.001f, "River surface Y must match GrayboxWorld.RiverSurfaceY.");

        FieldInfo wfYField = typeof(WaterFeedback).GetField("waterSurfaceY", BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.IsNotNull(wfYField);
        Assert.AreEqual(GrayboxWorld.RiverSurfaceY, (float)wfYField.GetValue(p1.WaterFx), 0.001f, "WaterFeedback splash Y must match StylizedRiver_Surface Y.");

        // 1. River entry from South side
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
        int guard = 0;
        while (p1.RiverFalls < 1 && guard++ < 260) yield return null;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return null;

        Assert.AreEqual(1, p1.RiverFalls, "South entry must record RiverFall.");
        Assert.AreEqual(FallCause.River, p1.LastFallCause);
        Assert.AreEqual(1, p1.WaterFx.SplashCount, "South river fall must spawn splash VFX.");
        Assert.Less(p1.Player.transform.position.z, -5.5f, "South fall must respawn on South bank.");

        // 2. River entry from North side
        p1.Player.enabled = false;
        p1.Player.transform.position = new Vector3(2.0f, 0.08f, 8.2f);
        p1.Player.enabled = true;
        Physics.SyncTransforms();
        p1.SetStartingSideForTest(true);
        for (int i = 0; i < 8; i++) yield return null;

        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.S));
        guard = 0;
        while (p1.RiverFalls < 2 && guard++ < 260) yield return null;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return null;

        Assert.AreEqual(2, p1.RiverFalls, "North entry must record second RiverFall.");
        Assert.AreEqual(FallCause.River, p1.LastFallCause);
        Assert.AreEqual(2, p1.WaterFx.SplashCount, "North river fall must spawn splash VFX.");
        Assert.Greater(p1.Player.transform.position.z, 5.5f, "North fall must respawn on North bank.");
    }

    [UnityTest]
    public IEnumerator P12_11_BridgeCrossing_BothDirections_ZeroFalseRiverTrigger()
    {
        HuluLarenP1 p1 = SpawnCoreP1();
        Type riverType = ResolveExpType("Raveldis.Experiments.P12River.HuluLarenRiverDressing");
        Type archType = ResolveExpType("Raveldis.Experiments.P12Architecture.HuluLarenArchitectureDressing");
        var riverObj = new GameObject("P12RiverBridgeTest");
        var archObj = new GameObject("P12ArchBridgeTest");
        spawnedExtras.Add(riverObj);
        spawnedExtras.Add(archObj);
        riverObj.AddComponent(riverType);
        archObj.AddComponent(archType);

        for (int i = 0; i < 5; i++) yield return null;

        // Place at South bridge entrance and walk across South -> North
        p1.Player.enabled = false;
        p1.Player.transform.position = new Vector3(-7.0f, 0.08f, -6.2f);
        p1.Player.enabled = true;
        Physics.SyncTransforms();
        yield return null;

        bool sawBridgeSurface = false;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
        int guard = 0;
        while (p1.Player.transform.position.z < 6.5f && guard++ < 320)
        {
            yield return null;
            if (p1.LastSupportSurface == "Bridge") sawBridgeSurface = true;
        }
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return null;

        Assert.IsTrue(sawBridgeSurface, "Player must be supported by Bridge surface.");
        Assert.GreaterOrEqual(p1.Player.transform.position.z, 6.0f, "Player must reach North bank via bridge.");
        Assert.AreEqual(0, p1.Falls, "South->North bridge crossing must NOT trigger any fall.");
        Assert.AreEqual(0, p1.RiverFalls, "South->North bridge crossing must NOT false-trigger river.");

        // Walk back across North -> South
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.S));
        guard = 0;
        while (p1.Player.transform.position.z > -6.5f && guard++ < 320) yield return null;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return null;

        Assert.LessOrEqual(p1.Player.transform.position.z, -6.0f, "Player must reach South bank via bridge.");
        Assert.AreEqual(0, p1.Falls, "North->South bridge crossing must NOT trigger any fall.");
        Assert.AreEqual(0, p1.RiverFalls, "North->South bridge crossing must NOT false-trigger river.");
    }

    [UnityTest]
    public IEnumerator P12_12_DynamicLastSafePosition_UpdatesOnValidGround_IgnoresUnsafeZones()
    {
        HuluLarenP1 p1 = SpawnCoreP1();
        for (int i = 0; i < 4; i++) yield return null;

        // Walk west on valid South mainland to establish a non-spawn safe position around x = -3.0
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.A));
        int guard = 0;
        while (p1.Player.transform.position.x > -3.0f && guard++ < 120) yield return null;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        for (int i = 0; i < 8; i++) yield return null;

        Vector3 recordedSafe = p1.LastSafePosition;
        Assert.IsTrue(p1.HasValidSafePosition);
        Assert.Less(recordedSafe.x, -2.2f, $"LastSafePosition should update dynamically west, got {recordedSafe}.");

        // Jump in air -> LastSafePosition must NOT record airborne height
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
        yield return null;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        for (int i = 0; i < 10; i++)
        {
            yield return null;
            Assert.Less(p1.LastSafePosition.y, 0.35f, "Airborne position must never overwrite LastSafePosition.");
        }
        for (int i = 0; i < 30; i++) yield return null;

        // Walk north toward cliff edge and into river -> cliff edge (> -7.05) must NOT overwrite LastSafePosition
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
        guard = 0;
        while (p1.RiverFalls == 0 && guard++ < 260) yield return null;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return null;

        Assert.AreEqual(1, p1.RiverFalls);
        Vector3 respawned = p1.Player.transform.position;
        Assert.Less(respawned.x, -2.0f, $"Dynamic respawn should return near x=-3.0 instead of fixed spawn (0,-9), got {respawned}.");
        Assert.LessOrEqual(respawned.z, -7.0f, $"Dynamic respawn must stay clear of river cliff edge, got z={respawned.z:F2}.");
        Assert.Less(p1.HorizontalSpeed, 0.05f, "Velocity must reset on respawn.");
    }

    [UnityTest]
    public IEnumerator P12_13_InvalidSafePosition_FallsBackToInitialSpawn()
    {
        HuluLarenP1 p1 = SpawnCoreP1();
        for (int i = 0; i < 4; i++) yield return null;

        // Corrupt LastSafePosition with a point inside the river channel
        p1.Respawn.SetSafePositionForTest(new Vector3(0f, -0.4f, 0f), false);

        // Drop player directly into river channel
        p1.Player.enabled = false;
        p1.Player.transform.position = new Vector3(1.5f, -0.7f, -2.0f);
        p1.Player.enabled = true;
        Physics.SyncTransforms();
        yield return null;
        yield return null;

        Assert.AreEqual(1, p1.RiverFalls);
        Assert.Less(Vector3.Distance(p1.Player.transform.position, p1.Settings.SouthSpawn), 0.15f,
            $"Invalid safe position inside river must fall back to SouthSpawn, got {p1.Player.transform.position}.");

        // Now invalidate safe position completely on North side and trigger river fall
        p1.SetStartingSideForTest(true);
        p1.Respawn.InvalidateSafePosition();
        p1.Player.enabled = false;
        p1.Player.transform.position = new Vector3(1.5f, -0.7f, 2.0f);
        p1.Player.enabled = true;
        Physics.SyncTransforms();
        yield return null;
        yield return null;

        Assert.AreEqual(2, p1.RiverFalls);
        Assert.Less(Vector3.Distance(p1.Player.transform.position, p1.Settings.NorthSpawn), 0.15f,
            $"Cleared safe position on North side must fall back to NorthSpawn, got {p1.Player.transform.position}.");
    }

    [UnityTest]
    public IEnumerator P12_14_OutOfBoundsRecovery_DistinctFromRiver_NoWaterSplash()
    {
        HuluLarenP1 p1 = SpawnCoreP1();
        for (int i = 0; i < 4; i++) yield return null;

        // Place player below ground OUTSIDE river horizontal bounds (e.g., void east of map)
        p1.Player.enabled = false;
        p1.Player.transform.position = new Vector3(24f, -1.5f, -10f);
        p1.Player.enabled = true;
        Physics.SyncTransforms();
        yield return null;
        yield return null;

        Assert.AreEqual(1, p1.OutOfBoundsFalls, "Fall outside river footprint must count as OutOfBoundsFalls.");
        Assert.AreEqual(0, p1.RiverFalls, "Out-of-bounds fall must NOT count as RiverFalls.");
        Assert.AreEqual(FallCause.OutOfBounds, p1.LastFallCause);
        Assert.AreEqual(0, p1.WaterFx.SplashCount, "Out-of-bounds fall must NOT spawn water splash VFX.");
        Assert.Less(Mathf.Abs(p1.Player.transform.position.x), 13.5f, "Player must recover back inside playable map.");
        Assert.Greater(p1.Player.transform.position.y, -0.1f, "Player must recover onto solid ground elevation.");
    }

    [UnityTest]
    public IEnumerator P12_15_RepeatedRespawn_NoLoop_NoMultipleTrigger()
    {
        HuluLarenP1 p1 = SpawnCoreP1();
        for (int i = 0; i < 4; i++) yield return null;

        for (int attempt = 1; attempt <= 3; attempt++)
        {
            p1.Player.enabled = false;
            p1.Player.transform.position = new Vector3(0f, -0.75f, -2.5f);
            p1.Player.enabled = true;
            Physics.SyncTransforms();

            // Wait several frames after respawn to verify zero double-trigger or respawn loop
            for (int f = 0; f < 10; f++) yield return null;

            Assert.AreEqual(attempt, p1.RiverFalls, $"Attempt {attempt} must trigger exactly once (no multiple-trigger/loop).");
            Assert.Less(p1.HorizontalSpeed, 0.05f, "Velocity must stay zero after respawn.");
            Assert.Greater(p1.Player.transform.position.y, -0.1f, "Player must stand stably on ground after respawn.");
        }
    }

    [UnityTest]
    public IEnumerator P12_16_WorldBoundary_BlocksVoidFall_AllFourSides()
    {
        HuluLarenP1 p1 = SpawnCoreP1();
        for (int i = 0; i < 4; i++) yield return null;

        // 1. West boundary
        p1.Player.enabled = false; p1.Player.transform.position = new Vector3(-12.5f, 0.08f, -9f); p1.Player.enabled = true; Physics.SyncTransforms();
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.A));
        for (int f = 0; f < 60; f++) yield return null;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        Assert.Greater(p1.Player.transform.position.x, -14.0f, "West boundary must block player inside playable area.");

        // 2. East boundary
        p1.Player.enabled = false; p1.Player.transform.position = new Vector3(12.5f, 0.08f, -9f); p1.Player.enabled = true; Physics.SyncTransforms();
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.D));
        for (int f = 0; f < 60; f++) yield return null;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        Assert.Less(p1.Player.transform.position.x, 14.0f, "East boundary must block player inside playable area.");

        // 3. South boundary
        p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, 0.08f, -13.5f); p1.Player.enabled = true; Physics.SyncTransforms();
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.S));
        for (int f = 0; f < 60; f++) yield return null;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        Assert.Greater(p1.Player.transform.position.z, -15.0f, "South boundary must block player inside playable area.");

        // 4. North boundary
        p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, 0.08f, 13.5f); p1.Player.enabled = true; Physics.SyncTransforms();
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
        for (int f = 0; f < 60; f++) yield return null;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        Assert.Less(p1.Player.transform.position.z, 15.0f, "North boundary must block player inside playable area.");

        Assert.AreEqual(0, p1.Falls, "Pushing against all 4 world boundaries must cause 0 void falls.");
    }

    [UnityTest]
    public IEnumerator P12_17_ObjectiveContinuity_PreservesVerifiedCrossing_AfterRespawn()
    {
        HuluLarenP1 p1 = SpawnCoreP1();
        for (int i = 0; i < 4; i++) yield return null;

        // Complete verified South -> North crossing (Stone -> Island -> North)
        p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, 0.5f, -3.0f); p1.Player.enabled = true; Physics.SyncTransforms();
        for (int f = 0; f < 20; f++) yield return null;
        Assert.IsTrue(p1.StoneFlag, "Stone should be recorded.");

        p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, 0.5f, 0.0f); p1.Player.enabled = true; Physics.SyncTransforms();
        for (int f = 0; f < 20; f++) yield return null;
        Assert.IsTrue(p1.IslandFlag, "Island should be recorded.");

        p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, 0.3f, 7.5f); p1.Player.enabled = true; Physics.SyncTransforms();
        for (int f = 0; f < 20; f++) yield return null;
        Assert.IsTrue(p1.Crossing.VerifiedNorth, "North crossing objective must be verified.");

        // Step on North stone (partial return proof), then fall into river
        p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, 0.5f, 3.0f); p1.Player.enabled = true; Physics.SyncTransforms();
        for (int f = 0; f < 20; f++) yield return null;
        Assert.IsTrue(p1.StoneFlag, "Partial return stone proof should be active.");

        p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, -0.75f, 1.5f); p1.Player.enabled = true; Physics.SyncTransforms();
        for (int f = 0; f < 5; f++) yield return null;

        Assert.AreEqual(1, p1.RiverFalls);
        Assert.IsFalse(p1.StoneFlag, "Unfinished partial crossing proof must clear on river fall.");
        Assert.IsTrue(p1.Crossing.VerifiedNorth, "Already-verified crossing objective MUST persist after river respawn.");

        // Also trigger Out-of-Bounds recovery and confirm VerifiedNorth still persists
        p1.Player.enabled = false; p1.Player.transform.position = new Vector3(-25f, -1.5f, 8.0f); p1.Player.enabled = true; Physics.SyncTransforms();
        for (int f = 0; f < 5; f++) yield return null;

        Assert.AreEqual(1, p1.OutOfBoundsFalls);
        Assert.IsTrue(p1.Crossing.VerifiedNorth, "Already-verified crossing objective MUST persist after out-of-bounds recovery.");
    }

    [UnityTest]
    public IEnumerator P12_18_E2E_FullJourney_20Respawns_AndSceneReload()
    {
        // End-to-End journey: Spawn -> Movement -> Exploration -> Bridge Crossing -> Stones Objective
        // -> River Fall (both sides) -> 20 Repeated Respawn Cycles -> 4-Side Boundary -> Scene Reload
        HuluLarenP1 p1 = SpawnCoreP1();
        Component spawner = AttachHumanoidSpawner();
        Type riverType = ResolveExpType("Raveldis.Experiments.P12River.HuluLarenRiverDressing");
        Type archType = ResolveExpType("Raveldis.Experiments.P12Architecture.HuluLarenArchitectureDressing");
        Type envType = ResolveExpType("Raveldis.Experiments.P12Environment.HuluLarenEnvironmentDressing");
        var riverObj = new GameObject("E2E_River"); spawnedExtras.Add(riverObj); riverObj.AddComponent(riverType);
        var archObj = new GameObject("E2E_Arch"); spawnedExtras.Add(archObj); archObj.AddComponent(archType);
        var envObj = new GameObject("E2E_Env"); spawnedExtras.Add(envObj);
        var envComp = envObj.AddComponent(envType);
        envType.GetField("grassInstanceTarget").SetValue(envComp, 400);

        for (int i = 0; i < 15; i++) yield return null;

        // 1. Spawn & Idle Initialization
        Type spawnerType = spawner.GetType();
        var humanoid = spawnerType.GetProperty("SpawnedHumanoid").GetValue(spawner) as GameObject;
        var animator = spawnerType.GetProperty("ActiveAnimator").GetValue(spawner) as Animator;
        Assert.IsNotNull(humanoid);
        Assert.IsNotNull(animator);
        Assert.IsFalse(animator.applyRootMotion);
        Assert.IsTrue(animator.GetBool("Grounded"));
        Assert.Less(MeasureUpperArmAngleFromDownDeg(humanoid, true), 25f, "E2E spawn must be relaxed Idle (not A-pose).");
        Assert.Less(MeasureUpperArmAngleFromDownDeg(humanoid, false), 25f, "E2E spawn must be relaxed Idle (not A-pose).");

        // 2. Movement: Walk, Jog, Jump, Landing, and Camera Orbit
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.LeftCtrl));
        for (int i = 0; i < 15; i++) yield return null;
        Assert.Greater(p1.HorizontalSpeed, 0.8f, "E2E Walk must move player.");
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
        for (int i = 0; i < 15; i++) yield return null;
        Assert.Greater(p1.HorizontalSpeed, 3.0f, "E2E Jog must accelerate cleanly.");
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space)); yield return null;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        bool sawAir = false, sawLand = false;
        for (int i = 0; i < 65; i++)
        {
            yield return null;
            if (!p1.IsGrounded) sawAir = true;
            if (sawAir && p1.JustLanded) { sawLand = true; break; }
        }
        Assert.IsTrue(sawAir && sawLand, "E2E Jump and Landing must complete cleanly.");

        float yawBefore = p1.Yaw;
        p1.OrbitCamera.ApplyLook(new Vector2(28f, -4f));
        yield return null;
        Assert.Greater(Mathf.Abs(p1.Yaw - yawBefore), 20f, "E2E Camera orbit must respond cleanly.");
        p1.OrbitCamera.SetOrientationForTest(0f, 15f, 4.5f);
        p1.SnapCameraToPlayer();

        // 3. Bridge Crossing Both Directions (South -> North -> South)
        p1.Player.enabled = false; p1.Player.transform.position = new Vector3(-7.0f, 0.08f, -6.2f); p1.Player.enabled = true; Physics.SyncTransforms();
        yield return null;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
        int guard = 0;
        while (p1.Player.transform.position.z < 6.4f && guard++ < 320) yield return null;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
        Assert.GreaterOrEqual(p1.Player.transform.position.z, 6.0f, "E2E Bridge S->N must succeed.");
        Assert.AreEqual(0, p1.Falls, "E2E Bridge S->N must have 0 falls.");

        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.S));
        guard = 0;
        while (p1.Player.transform.position.z > -6.4f && guard++ < 320) yield return null;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return null;
        Assert.LessOrEqual(p1.Player.transform.position.z, -6.0f, "E2E Bridge N->S must succeed.");
        Assert.AreEqual(0, p1.Falls, "E2E Bridge N->S must have 0 falls.");

        // 4. Objective Completion via Stepping Stones & Island (South -> North)
        p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, 0.5f, -3.0f); p1.Player.enabled = true; Physics.SyncTransforms();
        for (int i = 0; i < 18; i++) yield return null;
        p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, 0.5f, 0.0f); p1.Player.enabled = true; Physics.SyncTransforms();
        for (int i = 0; i < 18; i++) yield return null;
        p1.Player.enabled = false; p1.Player.transform.position = new Vector3(0f, 0.3f, 7.6f); p1.Player.enabled = true; Physics.SyncTransforms();
        for (int i = 0; i < 18; i++) yield return null;
        Assert.IsTrue(p1.Crossing.VerifiedNorth, "E2E North crossing objective must verify via Stone + Island.");

        // 5. 20 Repeated Respawn Cycles (alternating North & South river entries) + Object Leak Audit
        int goCountBefore = UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
        for (int cycle = 1; cycle <= 20; cycle++)
        {
            bool northSide = (cycle % 2 == 1);
            p1.SetStartingSideForTest(northSide);
            Vector3 safeAnchor = northSide ? new Vector3(-2.5f, 0.08f, 8.2f) : new Vector3(-2.5f, 0.08f, -8.2f);
            p1.Player.enabled = false; p1.Player.transform.position = safeAnchor; p1.Player.enabled = true; Physics.SyncTransforms();
            for (int f = 0; f < 3; f++) yield return null;

            Vector3 riverEntry = northSide ? new Vector3(-2.5f, -0.75f, 2.2f) : new Vector3(-2.5f, -0.75f, -2.2f);
            p1.Player.enabled = false; p1.Player.transform.position = riverEntry; p1.Player.enabled = true; Physics.SyncTransforms();
            for (int f = 0; f < 5; f++) yield return null;

            Assert.AreEqual(cycle, p1.RiverFalls, $"Cycle {cycle} must increment RiverFalls exactly once (no duplicate trigger).");
            Assert.AreEqual(FallCause.River, p1.LastFallCause);
            Assert.Less(p1.HorizontalSpeed, 0.05f, $"Cycle {cycle} velocity must reset.");
            Assert.IsTrue(p1.Crossing.VerifiedNorth, $"Cycle {cycle} must preserve VerifiedNorth objective.");
            Assert.IsTrue(animator.GetBool("Grounded"), $"Cycle {cycle} Animator Grounded must reset to true.");
            Assert.Less(MeasureUpperArmAngleFromDownDeg(humanoid, true), 25f, $"Cycle {cycle} must return to relaxed Idle.");
        }
        int goCountAfter = UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
        Debug.Log($"[RAVELDIS_E2E] 20_RESPAWNS_OK | goBefore={goCountBefore} | goAfter={goCountAfter} | riverFalls={p1.RiverFalls} | verifiedNorth={p1.Crossing.VerifiedNorth}");
        Assert.AreEqual(goCountBefore, goCountAfter, "20 repeated respawns must not leak GameObjects.");

        // 6. World Boundary Enforcement (4 sides)
        var boundaryChecks = new (Vector3 start, Key key, Func<Vector3, bool> valid, string label)[]
        {
            (new Vector3(-12.5f, 0.08f, -9f), Key.A, pos => pos.x > -14.0f, "West"),
            (new Vector3( 12.5f, 0.08f, -9f), Key.D, pos => pos.x <  14.0f, "East"),
            (new Vector3(  0.0f, 0.08f,-13.5f), Key.S, pos => pos.z > -15.0f, "South"),
            (new Vector3(  0.0f, 0.08f, 13.5f), Key.W, pos => pos.z <  15.0f, "North"),
        };
        int fallsBeforeBounds = p1.Falls;
        foreach (var (start, key, valid, label) in boundaryChecks)
        {
            p1.Player.enabled = false; p1.Player.transform.position = start; p1.Player.enabled = true; Physics.SyncTransforms();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            for (int f = 0; f < 45; f++) yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            Assert.IsTrue(valid(p1.Player.transform.position), $"E2E {label} boundary must keep player inside map.");
        }
        Assert.AreEqual(fallsBeforeBounds, p1.Falls, "E2E boundary pushes must produce 0 void falls.");

        // 7. Full Scene Reload / Restart Cycle & Post-Reload Control Verification
        for (int i = spawnedExtras.Count - 1; i >= 0; i--)
            if (spawnedExtras[i] != null) UnityEngine.Object.DestroyImmediate(spawnedExtras[i]);
        spawnedExtras.Clear();
        UnityEngine.Object.DestroyImmediate(p1Obj); p1Obj = null;
        UnityEngine.Object.DestroyImmediate(camObj); camObj = null;
        yield return null;

        p1 = SpawnCoreP1();
        spawner = AttachHumanoidSpawner();
        for (int i = 0; i < 15; i++) yield return null;

        humanoid = spawner.GetType().GetProperty("SpawnedHumanoid").GetValue(spawner) as GameObject;
        animator = spawner.GetType().GetProperty("ActiveAnimator").GetValue(spawner) as Animator;
        Assert.IsNotNull(humanoid, "Post-reload humanoid must spawn cleanly.");
        Assert.IsNotNull(animator, "Post-reload Animator must initialize cleanly.");
        Assert.AreEqual(0, p1.Falls, "Post-reload fall counter must reset cleanly.");
        Assert.Less(MeasureUpperArmAngleFromDownDeg(humanoid, true), 25f, "Post-reload character must be in Idle (not A-pose).");

        Vector3 reloadedStart = p1.Player.transform.position;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
        for (int i = 0; i < 20; i++) yield return null;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        Assert.Greater(p1.Player.transform.position.z, reloadedStart.z + 0.4f, "Post-reload player control must remain fully responsive.");
        Debug.Log("[RAVELDIS_E2E] FULL_JOURNEY_AND_RELOAD_PASS");
    }
}
