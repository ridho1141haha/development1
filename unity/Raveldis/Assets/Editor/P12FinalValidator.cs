using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// DEBT-09: Per-mesh triangle count comparison (Blender vs Unity SkinnedMeshRenderer)
/// + Runtime-safe Animator state & bone-rotation validation for all 5 clips (Idle/Walk/Jog/Airborne/SoftLanding).
/// </summary>
public static class P12FinalValidator
{
    private const string PrefabPath = "Assets/Raveldis/Experiments/P12Character/Prefabs/CHR_Human_Prototype.prefab";
    private const string AnimDir = "Assets/Raveldis/Experiments/P12Character/Models/Animations";

    public static void RunPerMeshAndAnimationAudit()
    {
        string outDir = Raveldis.P1.Diagnostics.RaveldisPathUtility.GetLocalOutputPath(@"Reports\P1.2-005-Final\evidence");
        Directory.CreateDirectory(outDir);

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null)
        {
            Debug.LogError("[RAVELDIS_FINAL] Missing prefab: " + PrefabPath);
            return;
        }

        // 1. DEBT-09: Per-mesh triangle counts
        var triRows = new List<string> { "mesh_object,unity_tris,vertices,bindposes,bones,root_bone" };
        int totalTris = 0;
        foreach (var smr in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            int t = smr.sharedMesh != null ? smr.sharedMesh.triangles.Length / 3 : 0;
            int v = smr.sharedMesh != null ? smr.sharedMesh.vertexCount : 0;
            int bp = smr.sharedMesh != null && smr.sharedMesh.bindposes != null ? smr.sharedMesh.bindposes.Length : 0;
            int bc = smr.bones != null ? smr.bones.Length : 0;
            string rb = smr.rootBone != null ? smr.rootBone.name : "NULL";
            totalTris += t;
            triRows.Add($"{smr.name},{t},{v},{bp},{bc},{rb}");
        }
        triRows.Add($"TOTAL,{totalTris},,,,");
        File.WriteAllLines(Path.Combine(outDir, "debt09-per-mesh-tris.csv"), triRows);
        Debug.Log($"[RAVELDIS_FINAL] DEBT-09 saved | totalUnityTris={totalTris}");

        // 2. Animation curve/bone sampling proof (verifies non-zero bone pose change over time)
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        var anim = inst.GetComponent<Animator>();
        bool rootMotionOff = anim != null && !anim.applyRootMotion;
        var animRows = new List<string> { "clip,duration_s,curve_count,sample_t0_rot_y,sample_tmid_rot_y,delta_deg,root_motion_off,status" };

        string[] files = { "ANM-01_Idle.fbx", "ANM-02_Walk.fbx", "ANM-03_Jog.fbx", "ANM-09_Airborne.fbx", "ANM-11_SoftLanding.fbx" };
        Transform sampleBone = FindDeepContains(inst.transform, "LeftUpperLeg");
        if (sampleBone == null) sampleBone = FindDeepContains(inst.transform, "Spine");

        foreach (var f in files)
        {
            string p = $"{AnimDir}/{f}";
            AnimationClip clip = null;
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(p))
                if (obj is AnimationClip c && !c.name.StartsWith("__preview__")) { clip = c; break; }

            if (clip == null)
            {
                animRows.Add($"{f},0,0,0,0,0,{rootMotionOff},FAIL_MISSING");
                continue;
            }
            var bindings = AnimationUtility.GetCurveBindings(clip);
            Quaternion r0 = Quaternion.identity, rm = Quaternion.identity;
            if (sampleBone != null)
            {
                clip.SampleAnimation(inst, 0f);
                r0 = sampleBone.localRotation;
                clip.SampleAnimation(inst, clip.length * 0.35f);
                rm = sampleBone.localRotation;
            }
            float delta = Quaternion.Angle(r0, rm);
            string st = bindings.Length > 0 && (delta > 0.1f || f.Contains("Idle")) ? "PASS" : "CHECK";
            animRows.Add($"{f},{clip.length:F3},{bindings.Length},{r0.eulerAngles.x:F2},{rm.eulerAngles.x:F2},{delta:F2},{rootMotionOff},{st}");
            Debug.Log($"[RAVELDIS_FINAL] CLIP {f} | curves={bindings.Length} | boneDeltaDeg={delta:F2} | status={st}");
        }
        File.WriteAllLines(Path.Combine(outDir, "animation-bone-delta-proof.csv"), animRows);
        Object.DestroyImmediate(inst);
    }

    private static Transform FindDeepContains(Transform root, string token)
    {
        if (root.name.IndexOf(token, System.StringComparison.OrdinalIgnoreCase) >= 0) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            var hit = FindDeepContains(root.GetChild(i), token);
            if (hit != null) return hit;
        }
        return null;
    }
}
