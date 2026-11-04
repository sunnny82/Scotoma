using UnityEngine;
using UnityEditor;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Scotoma.EditorScripts
{
    public static class URPConfigurator
    {
        [MenuItem("Scotoma/Configure URP")]
        public static void ConfigureURP()
        {
            string settingsDir = "Assets/_Project/Settings";
            if (!AssetDatabase.IsValidFolder(settingsDir))
            {
                AssetDatabase.CreateFolder("Assets/_Project", "Settings");
            }

            string rendererPath = settingsDir + "/UniversalRendererData.asset";
            UniversalRendererData rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
            if (rendererData == null)
            {
                rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(rendererData, rendererPath);
            }

            string urpAssetPath = settingsDir + "/UniversalRenderPipelineAsset.asset";
            UniversalRenderPipelineAsset urpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(urpAssetPath);
            if (urpAsset == null)
            {
                urpAsset = UniversalRenderPipelineAsset.Create(rendererData);
                AssetDatabase.CreateAsset(urpAsset, urpAssetPath);
            }

            // GraphicsSettings 및 QualitySettings에 등록
            GraphicsSettings.defaultRenderPipeline = urpAsset;
            QualitySettings.renderPipeline = urpAsset;

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[URPConfigurator] URP Asset successfully configured and assigned to GraphicsSettings!");
        }
    }
}
