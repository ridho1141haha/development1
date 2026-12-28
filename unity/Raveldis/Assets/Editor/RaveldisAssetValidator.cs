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
            bool hasLod = go.GetComponentInChildren<LODGroup>() != null;
            Bounds bounds = new Bounds(go.transform.position, Vector3.zero);

            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                tris += mf.sharedMesh.triangles.Length / 3;
                bounds.Encapsulate(mf.sharedMesh.bounds);
            }

            foreach (var mr in go.GetComponentsInChildren<MeshRenderer>())
            {
                foreach (var m in mr.sharedMaterials)
                {
                    matCount++;
                    if (m == null || m.shader == null || m.shader.name.Contains("Error"))
                        missingShader++;
                }
            }

            string status = (missingShader == 0 && missingTex == 0 && tris > 0) ? "PASS" : "ISSUE";
            if (status != "PASS") totalIssues++;

            string line = $"{Path.GetFileName(path)},{tris},{matCount},{missingTex},{missingShader},{hasLod},\"{bounds.size:F2}\",{status}";
            lines.Add(line);
            Debug.Log("[RAVELDIS_ASSET_AUDIT] " + line);
        }

        string outPath = @"D:\Raveldis-Art\AssetPipeline\Reports\unity-asset-audit.csv";
        Directory.CreateDirectory(Path.GetDirectoryName(outPath));
        File.WriteAllLines(outPath, lines);
        Debug.Log($"[RAVELDIS_ASSET_AUDIT] COMPLETE: models={guids.Length} | issues={totalIssues} | csv={outPath}");
    }
}
