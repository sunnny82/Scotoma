using System;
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
        private static Scene bakingScene;

        [MenuItem("Scotoma/Map/Rebuild Lobby Optimization")]
        public static void Rebuild()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != EntranceLobbyBuilder.ScenePath || scene.isDirty || SceneManager.sceneCount != 1)
                throw new InvalidOperationException("Open the saved Entrance_Lobby alone in Edit mode.");
            if (StaticOcclusionCulling.isRunning) throw new InvalidOperationException("A visibility bake is already running.");
            ExpansionGeometry.Backup(scene, "LobbyOptimization");
            int fixedRenderers = 0, occluders = 0, movableRenderers = 0, smallControlShadows = 0;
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
            Debug.Log($"SCOTOMA lobby optimization: {fixedRenderers} fixed renderers, {occluders} opaque structural occluders, {movableRenderers} movable renderers excluded, {smallControlShadows} tiny control shadows removed.");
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
            if (IsFixture(renderer.transform)) return false;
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
