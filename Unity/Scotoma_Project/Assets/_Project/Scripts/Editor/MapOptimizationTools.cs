using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Scotoma.EditorScripts
{
    /// <summary>Builds visibility data for the fixed facility map without changing its lighting or collision geometry.</summary>
    public static class MapOptimizationTools
    {
        private const string ScenePath = "Assets/_Project/Scenes/Floor2_ResearchLab.unity";
        private const string AreaName = "Map_Optimization";
        private const string MenuPath = "Scotoma/Map/Rebuild Facility Occlusion";
        private static Scene bakingScene;

        [MenuItem(MenuPath)]
        public static void RebuildOcclusion()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != ScenePath || SceneManager.sceneCount != 1)
            {
                throw new InvalidOperationException("Open Floor2_ResearchLab in Edit Mode before rebuilding its visibility data.");
            }
            if (StaticOcclusionCulling.isRunning) throw new InvalidOperationException("Wait for the current visibility bake to finish.");

            // Occluders are permanent building surfaces. Furniture, glass and curtains never hide other objects in the bake.
            int occludees = 0;
            int occluders = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (!IsMapRoot(root.name)) continue;

                foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    GameObject target = renderer.gameObject;
                    StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(target);
                    if (IsDynamic(renderer.transform))
                    {
                        // A former static prop may have gained an interaction or movement component since the previous bake.
                        ApplyFlags(target, flags & ~(StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic));
                        continue;
                    }
                    if (!renderer.enabled || !target.activeInHierarchy) continue;
                    MeshFilter filter = renderer.GetComponent<MeshFilter>();
                    if (filter == null || filter.sharedMesh == null || filter.sharedMesh.vertexCount == 0) continue;

                    flags |= StaticEditorFlags.OccludeeStatic;
                    bool structural = IsOpaqueStructure(renderer, root, filter.sharedMesh.name);
                    if (structural) flags |= StaticEditorFlags.OccluderStatic;
                    else flags &= ~StaticEditorFlags.OccluderStatic;

                    ApplyFlags(target, flags);
                    occludees++;
                    if (structural) occluders++;
                }
            }

            GameObject areaRoot = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == AreaName) { areaRoot = root; break; }
            }
            if (areaRoot == null)
            {
                areaRoot = new GameObject(AreaName);
                SceneManager.MoveGameObjectToScene(areaRoot, scene);
                Undo.RegisterCreatedObjectUndo(areaRoot, "Add facility visibility volume");
            }
            OcclusionArea area = areaRoot.GetComponent<OcclusionArea>();
            if (area == null) area = Undo.AddComponent<OcclusionArea>(areaRoot);
            Undo.RecordObject(area, "Size facility visibility volume");
            area.center = new Vector3(0f, 1.55f, 21f);
            area.size = new Vector3(56f, 3.1f, 44f);
            SerializedObject areaSettings = new SerializedObject(area);
            SerializedProperty viewVolume = areaSettings.FindProperty("m_IsViewVolume");
            if (viewVolume == null) throw new InvalidOperationException("The Editor's occlusion view-volume setting could not be found.");
            viewVolume.boolValue = true;
            areaSettings.ApplyModifiedProperties();

            StaticOcclusionCulling.smallestOccluder = 1f;
            StaticOcclusionCulling.smallestHole = 0.25f;
            StaticOcclusionCulling.backfaceThreshold = 100f;
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the facility scene.");
            if (!StaticOcclusionCulling.GenerateInBackground()) throw new InvalidOperationException("The facility visibility bake could not start.");
            bakingScene = scene;
            EditorApplication.update -= FinishBake;
            EditorApplication.update += FinishBake;
            Debug.Log($"SCOTOMA: baking facility visibility ({occludees} fixed renderers, {occluders} building surfaces).");
        }

        private static void ApplyFlags(GameObject target, StaticEditorFlags flags)
        {
            if (GameObjectUtility.GetStaticEditorFlags(target) == flags) return;
            Undo.RecordObject(target, "Prepare facility visibility");
            GameObjectUtility.SetStaticEditorFlags(target, flags);
        }

        private static void FinishBake()
        {
            if (StaticOcclusionCulling.isRunning) return;
            EditorApplication.update -= FinishBake;
            Scene scene = bakingScene;
            if (!scene.IsValid() || !scene.isLoaded || scene.path != ScenePath) return;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"SCOTOMA: facility visibility data saved ({StaticOcclusionCulling.umbraDataSize:N0} bytes).");
        }

        private static bool IsMapRoot(string name)
        {
            return name == "Map_Blockout_A_54x42m" || name == "Hall_Corridor_Decor" ||
                   name == "West_Wing_Decor" || name == "East_Wing_Decor" ||
                   name == "North_Wing_Decor" || name == "South_Wing_Decor";
        }

        private static bool IsDynamic(Transform transform)
        {
            // Future interactable doors, pickups, characters and animated props must stay outside the fixed-geometry bake.
            return transform.GetComponentInParent<Rigidbody>() != null ||
                   transform.GetComponentInParent<Animator>() != null ||
                   transform.GetComponentInParent<Animation>() != null ||
                   transform.GetComponentInParent<CharacterController>() != null ||
                   transform.GetComponentInParent<MonoBehaviour>() != null;
        }

        private static bool IsOpaqueStructure(MeshRenderer renderer, GameObject root, string meshName)
        {
            foreach (Material material in renderer.sharedMaterials)
            {
                if (material == null || material.renderQueue > 2500 ||
                    (material.HasProperty("_Surface") && material.GetFloat("_Surface") > 0f)) return false;
            }

            string name = renderer.name;
            bool wall = root.name == "Map_Blockout_A_54x42m" && name.StartsWith("Wall_", StringComparison.Ordinal);
            bool windowPatch = root.name == "North_Wing_Decor" && name.StartsWith("Window_Wall_Patch_", StringComparison.Ordinal);
            bool tiledSurface = meshName == "Floor_01" || meshName == "Ceiling_01";
            return wall || windowPatch || tiledSurface;
        }
    }
}
