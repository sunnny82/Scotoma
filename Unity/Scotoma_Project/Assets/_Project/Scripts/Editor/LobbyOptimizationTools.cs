using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Scotoma.EditorScripts
{
    /// <summary>Rebuild after moving fixed walls or furniture. Keeps geometry, lights and collision unchanged.</summary>
    public static class LobbyOptimizationTools
    {
        private const string AreaRoot = "Lobby_Optimization";
        private const string LodFolder = "Assets/_Project/Materials/EntranceLobby/Optimization/Meshes";
        private static Scene bakingScene;

        [MenuItem("Scotoma/Map/Prepare Lobby Mesh LODs")]
        public static void PrepareMeshLods()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != EntranceLobbyBuilder.ScenePath || scene.isDirty || SceneManager.sceneCount != 1)
                throw new InvalidOperationException("Open the saved Entrance_Lobby alone in Edit mode.");
            ExpansionGeometry.Backup(scene, "LobbyMeshLods");
            if (GameObject.Find("Shop_Stock_Render_Clusters") != null) throw new InvalidOperationException("Stock clusters already exist. Preserve manual edits; restore individual stock renderers before rebuilding.");
            var stock = GameObject.Find("Shop_Stock_Dressing").transform;
            var sources = stock.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled && !IsMovable(r.transform) && IsStockMesh(r.GetComponent<MeshFilter>()?.sharedMesh)).ToArray();
            if (sources.Length == 0) throw new InvalidOperationException("No fixed stock to optimize.");
            if (sources.Any(r => r.lightmapIndex >= 0)) throw new InvalidOperationException("Reconfigure clusters for baked lightmaps before combining lightmapped stock.");
            var holder = new GameObject("Shop_Stock_Render_Clusters"); holder.transform.SetParent(stock, false);
            Undo.RegisterCreatedObjectUndo(holder, "Combine fixed stock by fixture");
            EnsureFolder(LodFolder); int clusters = 0;
            foreach (var fixture in sources.GroupBy(r => StockFixture(r.transform, stock)))
            {
                var parts = new Dictionary<Material, List<CombineInstance>>();
                foreach (var renderer in fixture)
                {
                    var filter = renderer.GetComponent<MeshFilter>();
                    var mesh = filter.sharedMesh;
                    for (int sub = 0; sub < mesh.subMeshCount; sub++)
                    {
                        var material = renderer.sharedMaterials[sub];
                        if (!parts.TryGetValue(material, out var list)) { list = new List<CombineInstance>(); parts.Add(material, list); }
                        list.Add(new CombineInstance { mesh = mesh, subMeshIndex = sub, transform = holder.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix });
                    }
                }
                foreach (var part in parts)
                {
                    var name = fixture.Key + "_" + clusters + "_LOD";
                    var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                    mesh.CombineMeshes(part.Value.ToArray(), true, true, false);
                    MeshLodUtility.GenerateMeshLods(mesh, (MeshLodUtility.LodGenerationFlags)0, 4);
                    string output = AssetDatabase.GenerateUniqueAssetPath(LodFolder + "/" + name + ".asset");
                    AssetDatabase.CreateAsset(mesh, output);
                    var obj = new GameObject(name); obj.transform.SetParent(holder.transform, false);
                    obj.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var renderer = obj.AddComponent<MeshRenderer>(); var original = fixture.First();
                    obj.layer = original.gameObject.layer; renderer.sharedMaterial = part.Key;
                    renderer.shadowCastingMode = original.shadowCastingMode; renderer.receiveShadows = original.receiveShadows;
                    renderer.lightProbeUsage = original.lightProbeUsage; renderer.reflectionProbeUsage = original.reflectionProbeUsage;
                    renderer.renderingLayerMask = original.renderingLayerMask; renderer.allowOcclusionWhenDynamic = original.allowOcclusionWhenDynamic;
                    clusters++;
                }
            }
            foreach (var renderer in sources)
            {
                Undo.RecordObject(renderer, "Preserve source stock behind render clusters"); renderer.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }
            AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Debug.Log($"SCOTOMA lobby Mesh LODs: {sources.Length} fixed stock renderers combined into {clusters} fixture/material clusters; sources and collision retained. Rebuild lobby optimization next.");
        }

        [MenuItem("Scotoma/Map/Restore Individual Lobby Stock Renderers")]
        public static void RestoreStockRenderers()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != EntranceLobbyBuilder.ScenePath || scene.isDirty || SceneManager.sceneCount != 1)
                throw new InvalidOperationException("Open the saved Entrance_Lobby alone in Edit mode.");
            var holder = GameObject.Find("Shop_Stock_Render_Clusters");
            if (holder == null) throw new InvalidOperationException("No stock render clusters to restore.");
            ExpansionGeometry.Backup(scene, "RestoreLobbyStock");
            foreach (var renderer in GameObject.Find("Shop_Stock_Dressing").GetComponentsInChildren<MeshRenderer>())
            {
                if (renderer.transform.IsChildOf(holder.transform) || !IsStockMesh(renderer.GetComponent<MeshFilter>()?.sharedMesh)) continue;
                Undo.RecordObject(renderer, "Restore individual stock renderer"); renderer.enabled = true;
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }
            Undo.DestroyObjectImmediate(holder);
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        }

        private static bool IsStockMesh(Mesh mesh)
        {
            if (mesh == null) return false;
            if (!AssetDatabase.GetAssetPath(mesh).StartsWith("Assets/RetroStyleGames/GasStation/Models/", StringComparison.Ordinal)) return false;
            var name = mesh.name;
            return name == "SM_RSG_SodaCan" || name == "SM_RSG_WaterBottle" || name == "SM_RSG_FoodCan";
        }

        private static string StockFixture(Transform target, Transform stock)
        {
            while (target.parent != stock) target = target.parent;
            int tier = target.name.IndexOf("_Tier_", StringComparison.Ordinal);
            return tier < 0 ? target.name : target.name.Substring(0, tier);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int split = path.LastIndexOf('/'); var parent = path.Substring(0, split);
            EnsureFolder(parent); AssetDatabase.CreateFolder(parent, path.Substring(split + 1));
        }

        private static bool UsesDenseMeshLod(Mesh mesh)
        {
            if (mesh.lodCount <= 1) return false;
            if (AssetDatabase.GetAssetPath(mesh).StartsWith(LodFolder + "/", StringComparison.Ordinal)) return true;
            long indices = 0;
            for (int i = 0; i < mesh.subMeshCount; i++) indices += (long)mesh.GetIndexCount(i);
            return indices >= 6000;
        }

        [MenuItem("Scotoma/Map/Rebuild Lobby Optimization")]
        public static void Rebuild()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != EntranceLobbyBuilder.ScenePath || scene.isDirty || SceneManager.sceneCount != 1)
                throw new InvalidOperationException("Open the saved Entrance_Lobby alone in Edit mode.");
            if (StaticOcclusionCulling.isRunning) throw new InvalidOperationException("A visibility bake is already running.");
            ExpansionGeometry.Backup(scene, "LobbyOptimization");
            int fixedRenderers = 0, occluders = 0, movableRenderers = 0, smallControlShadows = 0, lodRenderers = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (!renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
                    MeshFilter filter = renderer.GetComponent<MeshFilter>();
                    if (filter == null || filter.sharedMesh == null) continue;
                    Vector3 size = renderer.bounds.size;
                    Material material = renderer.sharedMaterial;
                    if (root.name == "Lobby_Electrical_Room" && material != null && material.name.Contains("Knob") &&
                        Mathf.Max(size.x, size.y, size.z) <= .12f)
                    {
                        Undo.RecordObject(renderer, "Reduce tiny panel control shadow cost");
                        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        smallControlShadows++;
                    }
                    StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(renderer.gameObject);
                    if (IsMovable(renderer.transform))
                    {
                        flags &= ~(StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ContributeGI);
                        movableRenderers++;
                    }
                    else
                    {
                        flags |= StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic;
                        // Static batching always renders native Mesh LOD0. Let dense props select their own LOD.
                        if (UsesDenseMeshLod(filter.sharedMesh)) { flags &= ~StaticEditorFlags.BatchingStatic; lodRenderers++; }
                        // Thin fixture housings touch ceilings: keep them out of the coarse visibility cells.
                        if (IsFixture(renderer.transform))
                        {
                            flags &= ~StaticEditorFlags.OccludeeStatic;
                            Undo.RecordObject(renderer, "Keep thin ceiling fixtures visible");
                            renderer.allowOcclusionWhenDynamic = false;
                        }
                        if (IsOpaqueStructure(renderer)) { flags |= StaticEditorFlags.OccluderStatic; occluders++; }
                        else flags &= ~StaticEditorFlags.OccluderStatic;
                        fixedRenderers++;
                    }
                    if (flags == GameObjectUtility.GetStaticEditorFlags(renderer.gameObject)) continue;
                    Undo.RecordObject(renderer.gameObject, "Prepare lobby visibility and batching");
                    GameObjectUtility.SetStaticEditorFlags(renderer.gameObject, flags);
                }
            }
            GameObject areas = GameObject.Find(AreaRoot);
            if (areas == null) { areas = new GameObject(AreaRoot); Undo.RegisterCreatedObjectUndo(areas, "Add lobby visibility volumes"); }
            Volume(areas.transform, "Lobby_Views", new Vector3(0, 2.5f, 8.3f), new Vector3(20.8f, 5.4f, 25.8f));
            Volume(areas.transform, "Shop_Views", new Vector3(14.3f, 1.7f, 4), new Vector3(8.4f, 3.8f, 10.4f));
            Volume(areas.transform, "Basement_Views", new Vector3(-16.05f, -1.65f, 13.4f), new Vector3(29.3f, 3.7f, 15.4f));
            Volume(areas.transform, "Stair_Views", new Vector3(-12.3f, 0, 12.5f), new Vector3(4.8f, 7, 7));
            if (GameObject.Find("Ceiling_Return_Plenum") != null)
                Volume(areas.transform, "Ceiling_Return_Views", new Vector3(-5.9f, 5.95f, 13.5f), new Vector3(6, 1.5f, 15.2f));
            if (GameObject.Find("Broken_Left_Lift_Service") != null)
            {
                Volume(areas.transform, "Rear_Ladder_Views", new Vector3(-2.9f, 1.65f, 22.1f), new Vector3(3.1f, 10.1f, 2.8f));
                Volume(areas.transform, "Rear_Duct_Views", new Vector3(-6.3f, 5.95f, 21.7f), new Vector3(5.3f, 1.5f, 4));
            }
            // The crouched camera needs its own small-hole data; do not let the bake close the hatch or gate.
            StaticOcclusionCulling.smallestOccluder = 1;
            StaticOcclusionCulling.smallestHole = .15f;
            StaticOcclusionCulling.backfaceThreshold = 100;
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save lobby optimization.");
            bakingScene = scene;
            if (!StaticOcclusionCulling.GenerateInBackground()) throw new InvalidOperationException("Could not start lobby visibility bake.");
            EditorApplication.update -= FinishBake;
            EditorApplication.update += FinishBake;
            Debug.Log($"SCOTOMA lobby optimization: {fixedRenderers} fixed renderers, {occluders} opaque structural occluders, {movableRenderers} movable renderers excluded, {smallControlShadows} tiny control shadows removed, {lodRenderers} dense renderers retain native Mesh LOD selection.");
        }

        private static bool IsMovable(Transform target)
        {
            for (Transform t = target; t != null; t = t.parent)
            {
                string name = t.name;
                if (name == "Map_Lift_Car" || name == "Hidden_Return_Hatch_Hinge" || name == "Return_Wall_Ladder" || name == "Ceiling_Return_Ladder" || name.StartsWith("Steel_Stair_", StringComparison.Ordinal) ||
                    name.StartsWith("Hub_Spare_Fuse_", StringComparison.Ordinal) || name == "Hub_Fuse_End_Cap" ||
                    name.StartsWith("Door_", StringComparison.Ordinal) || name.StartsWith("Elevator_Door_", StringComparison.Ordinal) ||
                    name.StartsWith("LeftOutsideDoor", StringComparison.Ordinal) || name.StartsWith("RightOutsideDoor", StringComparison.Ordinal) || name == "Gate_Leaf") return true;
                if (t.GetComponent<Rigidbody>() != null || t.GetComponent<Animator>() != null || t.GetComponent<Animation>() != null ||
                    t.GetComponent<CharacterController>() != null || t.GetComponent<MonoBehaviour>() != null) return true;
            }
            return false;
        }

        private static bool IsOpaqueStructure(MeshRenderer renderer)
        {
            if (IsFixture(renderer.transform) ||
                AssetDatabase.GetAssetPath(renderer.GetComponent<MeshFilter>()?.sharedMesh).StartsWith(LodFolder + "/", StringComparison.Ordinal)) return false;
            foreach (Material material in renderer.sharedMaterials)
                if (material == null || material.renderQueue > 2500 ||
                    (material.HasProperty("_Surface") && material.GetFloat("_Surface") > 0) ||
                    (material.HasProperty("_AlphaClip") && material.GetFloat("_AlphaClip") > 0)) return false;
            string n = renderer.name;
            bool building = n.Contains("_Wall") || n.Contains("_Floor") || n.Contains("_Ceiling") || n.StartsWith("Roof_", StringComparison.Ordinal) ||
                n.StartsWith("Column_", StringComparison.Ordinal) || n.Contains("Door_Header") || n == "Reception_Backdrop" ||
                n.StartsWith("Hub_Core_", StringComparison.Ordinal) || n.StartsWith("Hub_Fuse_Store_North", StringComparison.Ordinal) ||
                n.StartsWith("Hub_Fuse_Store_Side_", StringComparison.Ordinal) || n.StartsWith("Hub_Breaker_Room_North", StringComparison.Ordinal) ||
                n.StartsWith("Hub_Breaker_Room_Side_", StringComparison.Ordinal) || n.StartsWith("Hub_East_Extension_", StringComparison.Ordinal) ||
                n.StartsWith("Stairwell_", StringComparison.Ordinal) || n == "Lift_Upper_Blocked_Landing";
            // Furniture, glass, doors, ladders and open ducts never become solid occluders.
            return building;
        }

        private static bool IsFixture(Transform target)
        {
            for (Transform t = target; t != null; t = t.parent)
                if (t.name.Contains("Fluorescent") || t.name.Contains("Fixture") || t.name.EndsWith("_Light_Panel", StringComparison.Ordinal) ||
                    t.name.StartsWith("Lobby_Fill_", StringComparison.Ordinal)) return true;
            return false;
        }

        private static void Volume(Transform parent, string name, Vector3 center, Vector3 size)
        {
            Transform child = parent.Find(name);
            if (child == null) { var obj = new GameObject(name); Undo.RegisterCreatedObjectUndo(obj, "Add visibility volume"); child = obj.transform; child.SetParent(parent, false); }
            OcclusionArea area = child.GetComponent<OcclusionArea>();
            if (area == null) area = Undo.AddComponent<OcclusionArea>(child.gameObject);
            Undo.RecordObject(area, "Size lobby visibility volume"); area.center = center; area.size = size;
            var settings = new SerializedObject(area);
            var viewVolume = settings.FindProperty("m_IsViewVolume");
            if (viewVolume == null) throw new InvalidOperationException("Cannot configure visibility view volume.");
            viewVolume.boolValue = true; settings.ApplyModifiedProperties();
        }

        private static void FinishBake()
        {
            if (StaticOcclusionCulling.isRunning) return;
            EditorApplication.update -= FinishBake;
            if (!bakingScene.IsValid() || !bakingScene.isLoaded) return;
            EditorSceneManager.MarkSceneDirty(bakingScene); EditorSceneManager.SaveScene(bakingScene);
            // umbraDataSize can still report zero immediately after the asynchronous bake completes.
            Debug.Log("SCOTOMA lobby visibility bake finished; verify the saved OcclusionCullingData asset and scene reference.");
        }
    }
}
