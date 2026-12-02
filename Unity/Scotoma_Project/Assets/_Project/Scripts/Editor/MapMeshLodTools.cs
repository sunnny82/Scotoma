using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Scotoma.EditorScripts
{
    /// <summary>Generates native Mesh LODs for dense, fixed Poly Haven props used by the facility.</summary>
    public static class MapMeshLodTools
    {
        private const string ScenePath = "Assets/_Project/Scenes/Floor2_ResearchLab.unity";
        private const string SourceRoot = "Assets/ThirdParty/PolyHaven/";
        private const int MinimumTriangles = 2000;
        private const int MaximumLod = 4;

        [MenuItem("Scotoma/Map/Prepare Facility Mesh LODs")]
        public static void PrepareFacilityMeshLods()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != ScenePath || scene.isDirty)
                throw new InvalidOperationException("Open the saved facility scene in Edit mode first.");

            var paths = new HashSet<string>();
            foreach (var root in scene.GetRootGameObjects())
            {
                if (!root.name.EndsWith("_Decor", StringComparison.Ordinal)) continue;
                foreach (var filter in root.GetComponentsInChildren<MeshFilter>())
                {
                    var renderer = filter.GetComponent<MeshRenderer>();
                    var mesh = filter.sharedMesh;
                    if (renderer == null || !renderer.enabled || !filter.gameObject.activeInHierarchy || mesh == null)
                        continue;
                    if (filter.GetComponentInParent<MonoBehaviour>() != null ||
                        filter.GetComponentInParent<Rigidbody>() != null ||
                        filter.GetComponentInParent<Animator>() != null ||
                        filter.GetComponentInParent<Animation>() != null)
                        continue;
                    var path = AssetDatabase.GetAssetPath(mesh);
                    if (!path.StartsWith(SourceRoot, StringComparison.Ordinal) || TriangleCount(mesh) < MinimumTriangles)
                        continue;
                    if (AssetImporter.GetAtPath(path) is ModelImporter) paths.Add(path);
                }
            }

            int changed = 0;
            foreach (var path in paths.OrderBy(p => p, StringComparer.Ordinal))
            {
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                // Keep every intermediate level, the original close-up mesh and all existing import settings.
                if (importer.generateMeshLods && importer.maximumMeshLod == MaximumLod && importer.meshLodGenerationFlags == 0)
                    continue;
                importer.generateMeshLods = true;
                importer.maximumMeshLod = MaximumLod;
                importer.meshLodGenerationFlags = 0;
                importer.SaveAndReimport();
                changed++;
            }

            int lodMeshes = paths.SelectMany(AssetDatabase.LoadAllAssetsAtPath).OfType<Mesh>().Count(m => m.lodCount > 1);
            int shelfBooks = ConfigureShelfBooks(scene);
            Debug.Log($"SCOTOMA: facility Mesh LODs prepared ({paths.Count} model assets, {changed} imports changed, {lodMeshes} meshes with native LODs, {shelfBooks} shelf-book settings changed).");
        }

        private static int ConfigureShelfBooks(Scene scene)
        {
            int changed = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (!root.name.EndsWith("_Decor", StringComparison.Ordinal)) continue;
                foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>())
                {
                    var mesh = renderer.GetComponent<MeshFilter>()?.sharedMesh;
                    if (!renderer.enabled || mesh == null || mesh.lodCount <= 1 ||
                        !mesh.name.StartsWith("binder_notebook", StringComparison.Ordinal) ||
                        !IsShelfRecord(renderer.transform) || Mathf.Approximately(renderer.meshLodSelectionBias, 1f))
                        continue;
                    if (renderer.GetComponentInParent<MonoBehaviour>() != null ||
                        renderer.GetComponentInParent<Rigidbody>() != null || renderer.GetComponentInParent<Animator>() != null)
                        continue;
                    Undo.RecordObject(renderer, "Tune fixed shelf-book Mesh LOD selection");
                    renderer.meshLodSelectionBias = 1f;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                    changed++;
                }
            }
            if (changed > 0)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save shelf-book LOD settings.");
            }
            return changed;
        }

        private static bool IsShelfRecord(Transform target)
        {
            for (var t = target; t != null; t = t.parent)
                if (t.name.StartsWith("Shelf_Record_", StringComparison.Ordinal)) return true;
            return false;
        }

        private static long TriangleCount(Mesh mesh)
        {
            long count = 0;
            for (int i = 0; i < mesh.subMeshCount; i++) count += (long)mesh.GetIndexCount(i) / 3;
            return count;
        }
    }
}
