using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Validator audit-only aset eksperimen P1.2-003 (tidak memodifikasi aset produksi secara otomatis).
/// </summary>
public static class RaveldisAssetValidator
{
    public static void RunAudit()
    {
        string targetFolder = "Assets/Raveldis/Experiments/P12AssetPipeline";
        if (!AssetDatabase.IsValidFolder(targetFolder))
        {
            Debug.Log("[RAVELDIS_ASSET_AUDIT] Folder not yet populated: " + targetFolder);
            return;
        }

        string[] guids = AssetDatabase.FindAssets("t:Model", new[] { targetFolder });
        int totalIssues = 0;
        var lines = new List<string> { "asset,tris,materials,missing_tex,missing_shader,has_lod,bounds_xyz,status" };

        foreach (var g in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(g);
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (go == null) continue;

            int tris = 0;
            int matCount = 0;
            int missingShader = 0;
            int missingTex = 0;
            int smrCount = 0;
            int boneRefTotal = 0;
            int missingBones = 0;
            int bindposeCount = 0;
            bool hasLod = go.GetComponentInChildren<LODGroup>() != null;
            var anim = go.GetComponentInChildren<Animator>();
            bool validAvatar = anim != null && anim.avatar != null && anim.avatar.isValid && anim.avatar.isHuman;
            Bounds bounds = new Bounds(go.transform.position, Vector3.zero);
            bool hasBounds = false;

            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                tris += mf.sharedMesh.triangles.Length / 3;
                if (!hasBounds) { bounds = mf.sharedMesh.bounds; hasBounds = true; }
                else bounds.Encapsulate(mf.sharedMesh.bounds);
            }

            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smrCount++;
                if (smr.sharedMesh == null) continue;
                tris += smr.sharedMesh.triangles.Length / 3;
                bindposeCount += smr.sharedMesh.bindposes != null ? smr.sharedMesh.bindposes.Length : 0;
                if (smr.bones != null)
                {
                    boneRefTotal += smr.bones.Length;
                    foreach (var b in smr.bones) if (b == null) missingBones++;
                }
                if (!hasBounds) { bounds = smr.bounds; hasBounds = true; }
                else bounds.Encapsulate(smr.bounds);
            }

            var renderers = new List<Renderer>(go.GetComponentsInChildren<Renderer>(true));
            foreach (var r in renderers)
            {
                foreach (var m in r.sharedMaterials)
                {
                    matCount++;
                    if (m == null || m.shader == null) { missingShader++; continue; }
                    if (m.shader.name.Contains("Error") || m.shader.name.Contains("Hidden/InternalError"))
                    {
                        missingShader++;
                        continue;
                    }
                    // Check texture properties declared by shader that are non-empty when required
                    if (m.HasProperty("_MainTex") && m.GetTexture("_MainTex") == null && m.shader.name.Contains("Standard"))
                        missingTex++;
                }
            }

            string status = "PASS";
            if (tris <= 0 || missingBones > 0 || missingShader > 0)
                status = Application.isBatchMode && SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null
                    ? "UNAVAILABLE_HEADLESS"
                    : "MISSING_REFERENCE";
            if (status != "PASS") totalIssues++;

            string line = $"{Path.GetFileName(path)},{tris},{matCount},{missingTex},{missingShader},{hasLod},\"{bounds.size:F2}\",{status}|smr={smrCount}|bones={boneRefTotal}|missingBones={missingBones}|bindposes={bindposeCount}|humanAvatar={validAvatar}";
            lines.Add(line);
            Debug.Log("[RAVELDIS_ASSET_AUDIT] " + line);
        }

        string outPath = Raveldis.P1.Diagnostics.RaveldisPathUtility.GetLocalOutputPath(@"Art\AssetPipeline\Reports\unity-asset-audit.csv");
        Directory.CreateDirectory(Path.GetDirectoryName(outPath));
        File.WriteAllLines(outPath, lines);
        Debug.Log($"[RAVELDIS_ASSET_AUDIT] COMPLETE: models={guids.Length} | issues={totalIssues} | csv={outPath}");
    }

    public static void BuildAndValidateLimestoneLodPrefab()
    {
        const string fbxPath = "Assets/Raveldis/Experiments/P12AssetPipeline/ENV_Laren_LimestoneRock.fbx";
        const string prefabPath = "Assets/Raveldis/Experiments/P12AssetPipeline/ENV_Laren_LimestoneRock_LOD.prefab";
        var src = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        if (src == null)
        {
            Debug.LogError("[RAVELDIS_LOD] Missing FBX: " + fbxPath);
            return;
        }

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(src);
        instance.name = "ENV_Laren_LimestoneRock_LOD";

        var lod0 = new List<Renderer>();
        var lod1 = new List<Renderer>();
        var lod2 = new List<Renderer>();
        int tris0 = 0, tris1 = 0, tris2 = 0;

        var rockShader = Shader.Find("Raveldis/Exp/ToonHybridBE");
        if (rockShader == null) rockShader = Shader.Find("Universal Render Pipeline/Lit");
        const string rockMatPath = "Assets/Raveldis/Experiments/P12AssetPipeline/MAT_ENV_LimestoneRock.mat";
        var rockMat = AssetDatabase.LoadAssetAtPath<Material>(rockMatPath);
        if (rockMat == null)
        {
            rockMat = new Material(rockShader);
            rockMat.color = new Color(0.68f, 0.66f, 0.61f);
            AssetDatabase.CreateAsset(rockMat, rockMatPath);
        }
        foreach (var mf in instance.GetComponentsInChildren<MeshFilter>(true))
        {
            var r = mf.GetComponent<Renderer>();
            if (r == null || mf.sharedMesh == null) continue;
            r.sharedMaterial = rockMat;
            string n = mf.gameObject.name.ToUpperInvariant();
            int t = mf.sharedMesh.triangles.Length / 3;
            if (n.Contains("LOD2")) { lod2.Add(r); tris2 += t; }
            else if (n.Contains("LOD1")) { lod1.Add(r); tris1 += t; }
            else { lod0.Add(r); tris0 += t; }
        }

        var group = instance.GetComponent<LODGroup>();
        if (group == null) group = instance.AddComponent<LODGroup>();

        var lods = new[]
        {
            new LOD(0.45f, lod0.ToArray()),
            new LOD(0.20f, lod1.ToArray()),
            new LOD(0.05f, lod2.ToArray())
        };
        group.SetLODs(lods);
        group.RecalculateBounds();
        group.fadeMode = LODFadeMode.None;

        PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
        Object.DestroyImmediate(instance);

        var loaded = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        var loadedGroup = loaded.GetComponent<LODGroup>();
        var outCsv = Raveldis.P1.Diagnostics.RaveldisPathUtility.GetLocalOutputPath(@"Reports\P1.2-003A\lod-validation.csv");
        Directory.CreateDirectory(Path.GetDirectoryName(outCsv));
        var rows = new List<string>
        {
            "lod,screen_rel_height,renderer_count,triangles,missing_refs,status",
            $"LOD0,0.45,{lod0.Count},{tris0},{CountMissing(lod0)},{(lod0.Count > 0 && tris0 == 80 ? "PASS" : "CHECK")}",
            $"LOD1,0.20,{lod1.Count},{tris1},{CountMissing(lod1)},{(lod1.Count > 0 && tris1 == 44 ? "PASS" : "CHECK")}",
            $"LOD2,0.05,{lod2.Count},{tris2},{CountMissing(lod2)},{(lod2.Count > 0 && tris2 == 24 ? "PASS" : "CHECK")}"
        };
        File.WriteAllLines(outCsv, rows);
        Debug.Log($"[RAVELDIS_LOD] SAVED {prefabPath} | lodCount={loadedGroup.lodCount} | tris={tris0}/{tris1}/{tris2} | csv={outCsv}");
    }

    private static int CountMissing(List<Renderer> list)
    {
        int missing = 0;
        foreach (var r in list)
        {
            if (r == null) { missing++; continue; }
            foreach (var m in r.sharedMaterials)
                if (m == null || m.shader == null || m.shader.name.Contains("Error")) missing++;
        }
        return missing;
    }
}
