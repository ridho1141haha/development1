using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class RaveldisSourceIntegrityAudit
{
    public static void RunAudit()
    {
        string pcPath = AssetDatabase.GUIDToAssetPath("4b83569d67af61e458304325a23e5dfd");
        string mobilePath = AssetDatabase.GUIDToAssetPath("5e6cbd92db86f4b18aec3ed561671858");
        var defaultRp = GraphicsSettings.defaultRenderPipeline;
        var qualityRp = QualitySettings.renderPipeline;
        var urpLitMat = Resources.Load<Material>("URPLitKeep");

        Debug.Log($"[RAVELDIS_AUDIT] GUID 4b83569d... -> '{pcPath}'");
        Debug.Log($"[RAVELDIS_AUDIT] GUID 5e6cbd92... -> '{mobilePath}'");
        Debug.Log($"[RAVELDIS_AUDIT] GraphicsSettings.defaultRenderPipeline -> {(defaultRp ? defaultRp.name + " (" + defaultRp.GetType().Name + ")" : "NULL")}");
        Debug.Log($"[RAVELDIS_AUDIT] QualitySettings.renderPipeline -> {(qualityRp ? qualityRp.name + " (" + qualityRp.GetType().Name + ")" : "NULL")}");
        Debug.Log($"[RAVELDIS_AUDIT] URP Active -> {(defaultRp is UniversalRenderPipelineAsset || qualityRp is UniversalRenderPipelineAsset)}");
        Debug.Log($"[RAVELDIS_AUDIT] URPLitKeep.mat -> {(urpLitMat != null && urpLitMat.shader != null ? urpLitMat.shader.name : "MISSING")}");

        var scene = EditorSceneManager.OpenScene("Assets/Scenes/HuluLarenP1.unity", OpenSceneMode.Single);
        int missingScripts = 0;
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var tr in root.GetComponentsInChildren<Transform>(true))
            {
                missingScripts += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(tr.gameObject);
            }
        }
        Debug.Log($"[RAVELDIS_AUDIT] Scene HuluLarenP1.unity MissingScripts -> {missingScripts}");

        bool ok = !string.IsNullOrEmpty(pcPath)
                  && !string.IsNullOrEmpty(mobilePath)
                  && (defaultRp is UniversalRenderPipelineAsset)
                  && (qualityRp is UniversalRenderPipelineAsset)
                  && urpLitMat != null
                  && missingScripts == 0;
        Debug.Log($"[RAVELDIS_AUDIT] OVERALL_INTEGRITY -> {(ok ? "PASS" : "FAIL")}");
        if (!ok) EditorApplication.Exit(1);
    }
}
