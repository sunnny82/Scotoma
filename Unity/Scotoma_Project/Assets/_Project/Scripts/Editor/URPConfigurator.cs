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

        [MenuItem("Scotoma/Setup URP Materials")]
        public static void SetupURPMaterials()
        {
            Shader urpLitShader = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLitShader == null)
            {
                Debug.LogError("Could not find Universal Render Pipeline/Lit shader!");
                return;
            }

            string matDir = "Assets/_Project/Materials";
            if (!AssetDatabase.IsValidFolder(matDir))
            {
                AssetDatabase.CreateFolder("Assets/_Project", "Materials");
            }

            // 1. 바닥 머티리얼 (어두운 콘크리트 계열)
            string floorPath = matDir + "/M_Floor.mat";
            Material floorMat = AssetDatabase.LoadAssetAtPath<Material>(floorPath);
            if (floorMat == null)
            {
                floorMat = new Material(urpLitShader) { color = new Color(0.22f, 0.23f, 0.25f) };
                AssetDatabase.CreateAsset(floorMat, floorPath);
            }

            // 2. 벽체 머티리얼 (중간 톤 연구소 벽면)
            string wallPath = matDir + "/M_Wall.mat";
            Material wallMat = AssetDatabase.LoadAssetAtPath<Material>(wallPath);
            if (wallMat == null)
            {
                wallMat = new Material(urpLitShader) { color = new Color(0.42f, 0.44f, 0.46f) };
                AssetDatabase.CreateAsset(wallMat, wallPath);
            }

            // 3. 괴물 머티리얼 (어두운 크림슨 레드)
            string monsterPath = matDir + "/M_Monster.mat";
            Material monsterMat = AssetDatabase.LoadAssetAtPath<Material>(monsterPath);
            if (monsterMat == null)
            {
                monsterMat = new Material(urpLitShader) { color = new Color(0.72f, 0.12f, 0.15f) };
                AssetDatabase.CreateAsset(monsterMat, monsterPath);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // 씬의 렌더러에 머티리얼 매핑
            GameObject floor = GameObject.Find("/Environment/Floor");
            if (floor != null && floor.TryGetComponent<MeshRenderer>(out var floorRend))
            {
                floorRend.sharedMaterial = floorMat;
            }

            string[] wallNames = { "/Environment/Wall_North", "/Environment/Wall_South", "/Environment/Wall_East", "/Environment/Wall_West" };
            foreach (var wName in wallNames)
            {
                GameObject wall = GameObject.Find(wName);
                if (wall != null && wall.TryGetComponent<MeshRenderer>(out var wallRend))
                {
                    wallRend.sharedMaterial = wallMat;
                }
            }

            GameObject monster = GameObject.Find("/Monster");
            if (monster != null && monster.TryGetComponent<MeshRenderer>(out var monRend))
            {
                monRend.sharedMaterial = monsterMat;
            }

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene());
            UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();

            Debug.Log("[URPConfigurator] URP Lit materials successfully created and applied to scene objects!");
        }
    }
}
