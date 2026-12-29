using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// P1.2-005: Imports the 5 core Blender locomotion FBX clips as Humanoid,
/// builds CHR_Locomotion.controller (Idle/Walk/Jog BlendTree + Airborne + SoftLanding, no root motion),
/// and validates avatar/animation retargeting.
/// </summary>
public static class P12LocomotionBuilder
{
    private const string AnimDir = "Assets/Raveldis/Experiments/P12Character/Models/Animations";
    private const string CtrlPath = "Assets/Raveldis/Experiments/P12Character/CHR_Locomotion.controller";
    private const string CharPrefabPath = "Assets/Raveldis/Experiments/P12Character/Prefabs/CHR_Human_Prototype.prefab";

    public static void BuildLocomotionController()
    {
        var avatar = AssetDatabase.LoadAssetAtPath<Avatar>("Assets/Raveldis/Experiments/P12Character/Models/CHR_Human_Prototype.fbx");
        var clipDefs = new (string file, bool loop)[]
        {
            ("ANM-01_Idle.fbx", true),
            ("ANM-02_Walk.fbx", true),
            ("ANM-03_Jog.fbx", true),
            ("ANM-09_Airborne.fbx", true),
            ("ANM-11_SoftLanding.fbx", false),
        };

        var clips = new Dictionary<string, AnimationClip>();
        var auditRows = new List<string> { "clip,length_s,loop,fps,status" };

        foreach (var (file, loop) in clipDefs)
        {
            string path = $"{AnimDir}/{file}";
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var imp = AssetImporter.GetAtPath(path) as ModelImporter;
            if (imp == null)
            {
                Debug.LogWarning("[RAVELDIS_ANM] Missing FBX: " + path);
                continue;
            }
            // Standardize ALL 5 animation clips to Humanoid sharing CHR_Human_Prototype's Avatar
            // so bone rest/bind delta retargets accurately instead of zeroing out posed bone angles.
            imp.animationType = ModelImporterAnimationType.Human;
            if (avatar != null)
            {
                imp.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                imp.sourceAvatar = avatar;
            }
            else
            {
                imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            }
            imp.importAnimation = true;
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.SaveAndReimport();
            var anims = imp.defaultClipAnimations;
            if (anims != null && anims.Length > 0)
            {
                foreach (var a in anims) a.loopTime = loop;
                imp.clipAnimations = anims;
                imp.SaveAndReimport();
            }

            AnimationClip found = null;
            int totalSubAnims = 0;
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (asset is AnimationClip c)
                {
                    totalSubAnims++;
                    Debug.Log($"[RAVELDIS_ANM_SUBASSET] {file} | {c.name} | duration={c.length:F3}s | fps={c.frameRate} | human={c.isHumanMotion} | empty={c.empty}");
                    if (!c.name.StartsWith("__preview__") && found == null)
                        found = c;
                }
            }
            if (found != null)
            {
                clips[file] = found;
                foreach (var binding in AnimationUtility.GetCurveBindings(found))
                {
                    if (binding.propertyName.Contains("Arm Down-Up") || binding.propertyName.Contains("Forearm Stretch"))
                    {
                        var curve = AnimationUtility.GetEditorCurve(found, binding);
                        if (curve != null && curve.length > 0)
                            Debug.Log($"[RAVELDIS_ANM_CURVE] {file} | {binding.propertyName} | t0={curve.Evaluate(0f):F3} | tMid={curve.Evaluate(found.length * 0.5f):F3}");
                    }
                }
                auditRows.Add($"{file},{found.length:F3},{loop},{found.frameRate:F0},PASS");
            }
            else
            {
                auditRows.Add($"{file},0,{loop},30,CHECK_SUB_{totalSubAnims}_DEF_{(anims != null ? anims.Length : 0)}");
            }
        }

        // Build AnimatorController
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(CtrlPath);
        ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
        ctrl.AddParameter("VerticalSpeed", AnimatorControllerParameterType.Float);
        ctrl.AddParameter(new AnimatorControllerParameter
        {
            name = "Grounded",
            type = AnimatorControllerParameterType.Bool,
            defaultBool = true
        });
        ctrl.AddParameter("Jump", AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter("Landed", AnimatorControllerParameterType.Trigger);

        var sm = ctrl.layers[0].stateMachine;
        var bt = new BlendTree { name = "LocomotionBlend", blendParameter = "Speed", blendType = BlendTreeType.Simple1D, useAutomaticThresholds = false };
        AssetDatabase.AddObjectToAsset(bt, ctrl);
        if (clips.TryGetValue("ANM-01_Idle.fbx", out var idle)) bt.AddChild(idle, 0.0f);
        if (clips.TryGetValue("ANM-02_Walk.fbx", out var walk)) bt.AddChild(walk, 1.8f);
        if (clips.TryGetValue("ANM-03_Jog.fbx", out var jog)) bt.AddChild(jog, 4.7f);

        var locoState = sm.AddState("Locomotion");
        locoState.motion = bt;
        sm.defaultState = locoState;

        var airState = sm.AddState("Airborne");
        if (clips.TryGetValue("ANM-09_Airborne.fbx", out var air)) airState.motion = air;

        var landState = sm.AddState("SoftLanding");
        if (clips.TryGetValue("ANM-11_SoftLanding.fbx", out var land)) landState.motion = land;

        var toAir = locoState.AddTransition(airState);
        toAir.hasExitTime = false;
        toAir.duration = 0.08f;
        toAir.AddCondition(AnimatorConditionMode.IfNot, 0, "Grounded");

        var toLand = airState.AddTransition(landState);
        toLand.hasExitTime = false;
        toLand.duration = 0.05f;
        toLand.AddCondition(AnimatorConditionMode.If, 0, "Grounded");

        var backToLoco = landState.AddTransition(locoState);
        backToLoco.hasExitTime = true;
        backToLoco.exitTime = 0.85f;
        backToLoco.duration = 0.08f;

        var landToAir = landState.AddTransition(airState);
        landToAir.hasExitTime = false;
        landToAir.duration = 0.05f;
        landToAir.AddCondition(AnimatorConditionMode.IfNot, 0, "Grounded");

        // Wire controller onto prefab (applyRootMotion = false)
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CharPrefabPath);
        if (prefab != null)
        {
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            var anim = inst.GetComponent<Animator>();
            if (anim != null)
            {
                anim.runtimeAnimatorController = ctrl;
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
            PrefabUtility.SaveAsPrefabAsset(inst, CharPrefabPath);
            Object.DestroyImmediate(inst);
        }

        AssetDatabase.SaveAssets();
        string csv = Raveldis.P1.Diagnostics.RaveldisPathUtility.GetLocalOutputPath(@"Art\Characters\HumanPrototype01\Validation\locomotion-clips-audit.csv");
        Directory.CreateDirectory(Path.GetDirectoryName(csv));
        File.WriteAllLines(csv, auditRows);
        Debug.Log($"[RAVELDIS_ANM] CONTROLLER_READY: {CtrlPath} | clips={clips.Count}/5 | csv={csv}");
    }
}
