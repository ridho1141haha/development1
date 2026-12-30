using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Raveldis.P1.Diagnostics
{
    /// <summary>
    /// Eksperimen quality preset runtime sementara (Low/Medium/High) tanpa mengubah aset URP asli di disk.
    /// </summary>
    public static class QualityPresetExperiment
    {
        public static System.IDisposable ApplyHuluLarenDesktopShadows()
        {
            if (!Application.isEditor && Application.platform != RuntimePlatform.WindowsPlayer)
                return null;
            if (QualitySettings.names[QualitySettings.GetQualityLevel()] != "PC" ||
                !(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset source))
                return null;

            return new DesktopShadowOverride(source);
        }

        private sealed class DesktopShadowOverride : System.IDisposable
        {
            private readonly RenderPipelineAsset previous;
            private readonly UniversalRenderPipelineAsset asset;

            public DesktopShadowOverride(UniversalRenderPipelineAsset source)
            {
                previous = QualitySettings.renderPipeline;
                asset = Object.Instantiate(source);
                asset.name = source.name + "_HuluLarenShadows";
                asset.shadowCascadeCount = 2;
                asset.shadowDistance = 25f;
                QualitySettings.renderPipeline = asset;
            }

            public void Dispose()
            {
                if (QualitySettings.renderPipeline == asset)
                    QualitySettings.renderPipeline = previous;
                Object.Destroy(asset);
            }
        }

        public static QualityPresetType Parse(string name)
        {
            if (string.IsNullOrEmpty(name)) return QualityPresetType.Original;
            switch (name.Trim().ToLowerInvariant())
            {
                case "low": return QualityPresetType.Low;
                case "medium": case "med": return QualityPresetType.Medium;
                case "high": return QualityPresetType.High;
                default: return QualityPresetType.Original;
            }
        }

        public static string ApplyRuntimeOverride(QualityPresetType preset)
        {
            if (preset == QualityPresetType.Original)
                return "Original (URP asset untouched)";

            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp == null)
                return $"{preset} (UNAVAILABLE: currentRenderPipeline is not URP)";

            // Gunakan instance runtime sementara agar aset URP asli dan GUID tidak pernah berubah di disk
            var clone = Object.Instantiate(urp);
            clone.name = $"{urp.name}_{preset}_RuntimeClone";
            clone.supportsHDR = false;

            switch (preset)
            {
                case QualityPresetType.Low:
                    clone.renderScale = 0.75f;
                    clone.shadowDistance = 20f;
                    clone.msaaSampleCount = 1;
                    break;
                case QualityPresetType.Medium:
                    clone.renderScale = 0.90f;
                    clone.shadowDistance = 35f;
                    clone.msaaSampleCount = 2;
                    break;
                case QualityPresetType.High:
                    clone.renderScale = 1.00f;
                    clone.shadowDistance = 50f;
                    clone.msaaSampleCount = 4;
                    break;
            }

            QualitySettings.renderPipeline = clone;
            return $"{preset} (renderScale={clone.renderScale:F2}, shadowDist={clone.shadowDistance:F0}m, msaa={clone.msaaSampleCount}x, hdr=Off)";
        }
    }
}
