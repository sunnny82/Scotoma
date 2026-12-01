using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Scotoma.EditorScripts
{
    /// <summary>
    /// 작은 고정 장식물만 대상으로 그림자 비용을 줄이고, 네이티브 Mesh LOD가 없는 저밀도 메시를
    /// 정적 배치 대상으로 표시한다. 원본 메시/재질/충돌체/광원/오클루전 정보는 변경하지 않는다.
    /// </summary>
    public static class FacilityRenderOptimizationTools
    {
        private static readonly string[] SceneNames =
        {
            "Entrance_Lobby", "Floor2_ResearchLab", "Floor3_ExperimentLab", "Floor4_PatientWard"
        };

        private static readonly HashSet<string> DecorationRoots = new HashSet<string>(StringComparer.Ordinal)
        {
            "Lobby_Reception_Workspace", "Lobby_Reception_Front_Extension", "Lobby_Decor",
            "Lobby_Front_Waiting", "Lobby_Community_TV_Corner",
            "Hall_Corridor_Decor", "West_Wing_Decor", "East_Wing_Decor", "North_Wing_Decor", "South_Wing_Decor",
            "Floor3_Room_Dressing", "Floor3_Room_DetailExpansion", "Floor3_Clinical_Preparation",
            "Floor3_Facility_Style", "Floor4_Patient_Ward"
        };

        private static readonly string[] DynamicOrImportantNames =
        {
            "door", "hinge", "gate", "elevator", "lift", "hatch", "interactive", "interact", "pickup",
            "keycard", "key_cabinet", "clue", "switch", "lever", "breaker", "handle", "stair", "ladder",
            "slider", "screen", "indicator", "lens", "lamp", "light", "bulb", "signal", "emission",
            "fan", "moving", "monitor", "window", "glass", "player", "monster", "heli", "rotor",
            "syringe", "needle", "scanner", "reader", "terminal", "crt", "scanline", "canvas", "task",
            "led", "beacon", "puzzle", "label", "marker", "sign", "fire", "alarm", "intercom", "key_hook"
        };

        public readonly struct Result
        {
            public readonly int ShadowsDisabled;
            public readonly long RemovedShadowLod0Triangles;
            public readonly int BatchingEnabled;
            public readonly long BatchVertices;

            public Result(int shadowsDisabled, long removedShadowLod0Triangles, int batchingEnabled, long batchVertices)
            {
                ShadowsDisabled = shadowsDisabled;
                RemovedShadowLod0Triangles = removedShadowLod0Triangles;
                BatchingEnabled = batchingEnabled;
                BatchVertices = batchVertices;
            }
        }

        [MenuItem("Scotoma/Map/Optimize Fixed Detail Rendering")]
        public static void OptimizeStoryScenes()
        {
            Scene originalScene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.sceneCount != 1 || originalScene.isDirty)
                throw new InvalidOperationException("Open one saved scene in Edit Mode.");

            string originalPath = originalScene.path;
            try
            {
                foreach (string name in SceneNames)
                {
                    Scene scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/" + name + ".unity");
                    Result result = OptimizeScene(scene);
                    if (result.ShadowsDisabled == 0 && result.BatchingEnabled == 0) continue;
                    EditorSceneManager.MarkSceneDirty(scene);
                    if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save " + name);
                    Debug.Log($"[Render Optimization] {name}: shadow casters -{result.ShadowsDisabled}, LOD0 shadow tris -{result.RemovedShadowLod0Triangles:N0}, batch flags +{result.BatchingEnabled} ({result.BatchVertices:N0} vertices).");
                }
            }
            finally
            {
                EditorSceneManager.OpenScene(originalPath);
            }
        }

        public static Result OptimizeScene(Scene scene)
        {
            int shadows = 0, batched = 0;
            long removedTriangles = 0, batchVertices = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (!DecorationRoots.Contains(root.name)) continue;
                foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (!renderer.enabled || !renderer.gameObject.activeInHierarchy ||
                        !renderer.TryGetComponent<MeshFilter>(out MeshFilter filter) || filter.sharedMesh == null ||
                        !IsFixedDetail(renderer)) continue;
                    Mesh mesh = filter.sharedMesh;
                    Vector3 size = renderer.bounds.size;
                    float max = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
                    float min = Mathf.Min(size.x, Mathf.Min(size.y, size.z));

                    // 작은 입체/얇은 서류 장식은 접촉 그림자/기존 AO를 수신하지만 별도의 실시간 그림자를 만들지는 않는다.
                    if (renderer.shadowCastingMode == ShadowCastingMode.On &&
                        (max <= 0.32f || (max <= 0.48f && min <= 0.045f)))
                    {
                        Undo.RecordObject(renderer, "Remove tiny static prop shadow caster");
                        renderer.shadowCastingMode = ShadowCastingMode.Off;
                        PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                        shadows++;
                        for (int j = 0; j < mesh.subMeshCount; j++)
                            if (mesh.GetTopology(j) == MeshTopology.Triangles)
                                removedTriangles += (long)mesh.GetIndexCount(j) / 3;
                    }

                    StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(renderer.gameObject);
                    if ((flags & StaticEditorFlags.BatchingStatic) != 0 ||
                        mesh.lodCount > 1 || mesh.vertexCount > 1500 || mesh.subMeshCount != 1 ||
                        max > 2.5f || renderer.shadowCastingMode == ShadowCastingMode.ShadowsOnly) continue;
                    Material[] materials = renderer.sharedMaterials;
                    if (materials.Length != 1 || materials[0] == null || materials[0].renderQueue >= 2500) continue;
                    Undo.RecordObject(renderer.gameObject, "Mark fixed low-poly prop for static batching");
                    GameObjectUtility.SetStaticEditorFlags(renderer.gameObject, flags | StaticEditorFlags.BatchingStatic);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(renderer.gameObject);
                    batched++;
                    batchVertices += mesh.vertexCount;
                }
            }
            return new Result(shadows, removedTriangles, batched, batchVertices);
        }

        private static bool IsFixedDetail(MeshRenderer renderer)
        {
            Transform tr = renderer.transform;
            if (renderer.HasPropertyBlock() || tr.GetComponentInParent<Rigidbody>() != null ||
                tr.GetComponentInParent<Animator>() != null || tr.GetComponentInParent<Animation>() != null ||
                tr.GetComponentInParent<MonoBehaviour>() != null || tr.GetComponentInParent<LODGroup>() != null)
                return false;
            for (Transform t = tr; t != null; t = t.parent)
                for (int i = 0; i < DynamicOrImportantNames.Length; i++)
                    if (t.name.IndexOf(DynamicOrImportantNames[i], StringComparison.OrdinalIgnoreCase) >= 0)
                        return false;
            return true;
        }

        /// <summary>
        /// 정식 6개 스토리 씬과 몬스터 프리팹이 참조하는 자체(_Project) 3D 텍스처에 밉맵 스트리밍을 활성화하고
        /// 불필요한 CPU Read/Write 복사본을 해제합니다. 외부 라이선스 에셋(G5-01 매니페스트)은 건드리지 않습니다.
        /// </summary>
        [MenuItem("Scotoma/Map/Optimize Project Texture Streaming")]
        public static void OptimizeProjectTextureStreaming()
        {
            var roots = new List<string>(ReleaseBuildHygieneGuard.AllowedStoryBuildScenes)
            {
                "Assets/_Project/Resources/Prefabs/ScotomaMonster.prefab"
            };
            string[] deps = AssetDatabase.GetDependencies(roots.ToArray(), true);
            int updated = 0;
            int readableCleared = 0;

            AssetDatabase.StartAssetEditing();
            try
            {
                for (int i = 0; i < deps.Length; i++)
                {
                    string path = deps[i];
                    if (!path.StartsWith("Assets/_Project/", StringComparison.OrdinalIgnoreCase)) continue;
                    if (path.IndexOf("/UI/", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (importer == null) continue;
                    if (importer.textureType == TextureImporterType.Sprite ||
                        importer.textureType == TextureImporterType.GUI ||
                        importer.textureType == TextureImporterType.Cursor)
                        continue;

                    bool dirty = false;
                    if (!importer.mipmapEnabled)
                    {
                        importer.mipmapEnabled = true;
                        dirty = true;
                    }
                    if (!importer.streamingMipmaps)
                    {
                        importer.streamingMipmaps = true;
                        dirty = true;
                    }
                    if (importer.isReadable)
                    {
                        importer.isReadable = false;
                        readableCleared++;
                        dirty = true;
                    }
                    if (dirty)
                    {
                        importer.SaveAndReimport();
                        updated++;
                    }
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            if (updated > 0)
            {
                AssetDatabase.SaveAssets();
            }
            Debug.Log($"[Render Optimization] Project 3D texture streaming updated: {updated} textures (isReadable cleared: {readableCleared}).");
        }
    }
}
