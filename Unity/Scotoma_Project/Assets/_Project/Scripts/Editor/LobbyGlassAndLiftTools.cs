using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Scotoma.EditorScripts
{
    public static class LobbyGlassAndLiftTools
    {
        private const string Output = "Assets/_Project/Materials/EntranceLobby/GlassAndLiftFinish";

        [MenuItem("Scotoma/Map/Refine Lobby Glass And Lift Mounting")]
        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != EntranceLobbyBuilder.ScenePath || scene.isDirty || SceneManager.sceneCount != 1)
                throw new InvalidOperationException("Open the saved lobby alone in Edit mode.");
            if (GameObject.Find("Lobby_Glass_And_Lift_Finish") != null) throw new InvalidOperationException("Finish already applied; preserve manual edits.");
            ExpansionGeometry.Backup(scene, "GlassAndLiftFinish");
            var root = new GameObject("Lobby_Glass_And_Lift_Finish"); Undo.RegisterCreatedObjectUndo(root, "Finish lobby glass and lifts");
            var build = new ExpansionGeometry(root.transform, Output);
            var source = GameObject.Find("Shop_Lobby_Window").GetComponent<Renderer>().sharedMaterial;
            var south = Tint(source, "M_Shop_South_Smoked_Glass", new Color(.009f, .014f, .018f, .94f));
            var lobby = Tint(source, "M_Shop_Lobby_Smoked_Glass", new Color(.018f, .026f, .03f, .78f));
            var renderers = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MeshRenderer>()).ToArray();
            foreach (var renderer in renderers)
                if (renderer.name == "Shop_South_Glass" || renderer.name == "Shop_Lobby_Window")
                {
                    Undo.RecordObject(renderer, "Darken shop glazing"); renderer.sharedMaterial = renderer.name == "Shop_South_Glass" ? south : lobby;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                }
            var black = Plain("M_Facade_Black_Metal", new Color(.022f, .027f, .03f), .4f, .32f);
            foreach (var glass in renderers.Where(r => r.name.StartsWith("Facade_Glass_", StringComparison.Ordinal)))
            {
                var b = glass.bounds;
                build.Box("Facade_Black_Kickplate", new Vector3(b.center.x, .21f, b.max.z + .048f), new Vector3(b.size.x, .42f, .08f), black, false);
                build.Box("Facade_Black_Sill_Cap", new Vector3(b.center.x, .4325f, b.max.z + .055f), new Vector3(b.size.x, .025f, .11f), black, false);
            }

            var wall = GameObject.Find("North_Outer_Wall").GetComponent<Renderer>().sharedMaterial;
            // Add a shallow continuous face around the existing openings rather than moving the rear shaft.
            float[,] spans = { { -4.375f, -3.95f }, { -1.85f, -1.05f }, { 1.05f, 1.85f }, { 3.95f, 4.375f } };
            for (int i = 0; i < 4; i++)
                build.Box("Lift_Recess_Wall_Pier_" + i, new Vector3((spans[i, 0] + spans[i, 1]) / 2, 1.45f, 17.75f), new Vector3(spans[i, 1] - spans[i, 0], 2.9f, .3f), wall);
            build.Box("Lift_Recess_Header", new Vector3(0, 3.25f, 17.75f), new Vector3(8.75f, .7f, .3f), wall);
            foreach (var lift in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>()).Where(t => t.name.StartsWith("Elevator_Exterior_", StringComparison.Ordinal)))
            {
                Undo.RecordObject(lift, "Recess elevator exterior"); lift.position += Vector3.forward * .20f;
                foreach (var part in lift.GetComponentsInChildren<MeshRenderer>().Where(r => r.name.StartsWith("ElevatorCallingButtons", StringComparison.Ordinal)))
                {
                    Undo.RecordObject(part.transform, "Mount elevator controls on wall face"); part.transform.position -= Vector3.forward * .16f;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(part.transform);
                }
            }
            foreach (float x in new[] { 0f, 2.9f })
                build.Box("Lift_Indicator_Mount", new Vector3(x, 3.14f, 17.6f), new Vector3(.45f, .27f, .035f), black, false);
            var blocker = GameObject.Find("Lift_Upper_Blocked_Landing");
            Undo.RecordObject(blocker.transform, "Keep broken elevator blocker behind recessed doors"); blocker.transform.position += Vector3.forward * .095f;
            var junction = GameObject.Find("Broken_Lift_Junction").transform;
            foreach (Transform t in junction)
            {
                if (t.name == "Lift_Trim_Debris") continue;
                var wire = t.GetComponent<LineRenderer>();
                if (wire != null && wire.useWorldSpace)
                {
                    Undo.RecordObject(wire, "Mount exposed wires on new wall face");
                    for (int i = 0; i < wire.positionCount; i++) wire.SetPosition(i, wire.GetPosition(i) + Vector3.forward * .02f);
                }
                else { Undo.RecordObject(t, "Mount broken lift junction"); t.position += Vector3.forward * .02f; }
            }
            for (int i = 16; i <= 19; i++)
            {
                var fixture = GameObject.Find("Fluorescent_Asset_" + i);
                var bounds = ExpansionGeometry.BoundsOf(fixture);
                Undo.RecordObject(fixture.transform, "Attach floating light housing to ceiling");
                fixture.transform.position += Vector3.up * (4.995f - bounds.max.y);
            }
            Physics.SyncTransforms(); AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        }

        public static void FinishDoorClearance()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != EntranceLobbyBuilder.ScenePath || scene.isDirty)
                throw new InvalidOperationException("Open the saved lobby in Edit mode.");
            ExpansionGeometry.Backup(scene, "LiftDoorRearClearance");
            foreach (var lift in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>()).Where(t => t.name.StartsWith("Elevator_Exterior_", StringComparison.Ordinal)))
            {
                float delta = 17.9047462f - lift.position.z;
                Undo.RecordObject(lift, "Keep recessed door faces ahead of original back wall"); lift.position += Vector3.forward * delta;
                foreach (var part in lift.GetComponentsInChildren<MeshRenderer>().Where(r => r.name.StartsWith("ElevatorCallingButtons", StringComparison.Ordinal)))
                {
                    Undo.RecordObject(part.transform, "Preserve wall-mounted elevator controls"); part.transform.position -= Vector3.forward * delta;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(part.transform);
                }
            }
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        }

        private static Material Tint(Material source, string name, Color color)
        {
            var material = new Material(source) { name = name };
            material.SetColor("_BaseColor", color); material.SetColor("_Color", color);
            material.SetFloat("_BlendModePreserveSpecular", 0); material.SetFloat("_Smoothness", .35f); material.SetFloat("_Cull", 0);
            ExpansionGeometry.Validate(material); AssetDatabase.CreateAsset(material, Output + "/" + name + ".mat"); return material;
        }

        private static Material Plain(string name, Color color, float metal, float smoothness)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            material.SetColor("_BaseColor", color); material.SetFloat("_Metallic", metal); material.SetFloat("_Smoothness", smoothness);
            ExpansionGeometry.Validate(material); AssetDatabase.CreateAsset(material, Output + "/" + name + ".mat"); return material;
        }
    }
}
