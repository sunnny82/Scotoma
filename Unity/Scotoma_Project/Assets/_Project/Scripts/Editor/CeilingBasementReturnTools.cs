using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Scotoma.EditorScripts
{
    /// <summary>Moves the escape route above the existing lobby ceiling and removes the low soffit.</summary>
    public static class CeilingBasementReturnTools
    {
        private const float Raise = 2.9f;
        private const string Output = "Assets/_Project/Materials/EntranceLobby/CeilingReturn";
        private const string LadderPrefab = "Assets/_Project/Prefabs/IndustrialEscape/LadderRailingFloodLight/078_Ladder_low_Ladder_Railing_FLight_Mat_0_0.prefab";

        [MenuItem("Scotoma/Map/Move Return Vent Above Lobby Ceiling")]
        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != EntranceLobbyBuilder.ScenePath || scene.isDirty)
                throw new InvalidOperationException("Open the saved lobby in Edit mode.");
            if (GameObject.Find("Ceiling_Return_Plenum") != null) throw new InvalidOperationException("Ceiling return already exists; preserve manual edits.");
            var route = GameObject.Find("Basement_Lift_And_Return").transform;
            var oldCasing = route.Find("Hidden_Return_Ceiling_Casing");
            var hinge = oldCasing.Find("Hidden_Return_Hatch_Hinge");
            var car = route.Find("Map_Lift_Car");
            var traversal = GameObject.Find("Lobby_Explorer").GetComponent<Scotoma.Player.BasementMapTraversal>();
            ExpansionGeometry.Backup(scene, "CeilingBasementReturn");
            var root = new GameObject("Ceiling_Return_Plenum").transform; root.SetParent(route, false);
            Undo.RegisterCreatedObjectUndo(root.gameObject, "Move return above ceiling");
            var build = new ExpansionGeometry(root, Output);
            var finish = GameObject.Find("Roof_5m").GetComponent<Renderer>().sharedMaterial;
            var plaster = GameObject.Find("North_Outer_Wall").GetComponent<Renderer>().sharedMaterial;
            var steel = BasementHubTools.PaintedSteel();

            foreach (Transform t in route.Cast<Transform>().ToArray())
            {
                bool fixture = t.name.StartsWith("Return_Fixture_", StringComparison.Ordinal) && int.TryParse(t.name.Substring(15), out int n) && n >= 4;
                if (t.name.StartsWith("Return_Duct_", StringComparison.Ordinal) || t.name.StartsWith("Return_Platform_", StringComparison.Ordinal) ||
                    t.name == "Return_Corner_Reflection" || t.name == "Return_Ladder_Top" || t.name == "Lift_To_Duct_Threshold" || fixture)
                { Undo.RecordObject(t, "Raise fixed return route"); t.position += Vector3.up * Raise; }
            }
            var threshold = route.Find("Lift_To_Duct_Threshold"); threshold.localScale = new Vector3(.35f, .1f, 1.7f);
            foreach (Transform t in route)
                if (t.name == "Return_Duct_Suspension") { t.position = new Vector3(t.position.x, 6.445f, t.position.z); t.localScale = new Vector3(t.localScale.x, .21f, t.localScale.z); }
            Undo.RecordObject(car.Find("Lift_Ladder_Top"), "Extend cabin climb to ceiling void"); car.Find("Lift_Ladder_Top").localPosition += Vector3.up * Raise;

            // Restore the obsolete visible duct openings in the lobby partitions.
            build.Box("North_Return_OldOpening_Infill", new Vector3(-6.85f, 2.95f, 18.15f), new Vector3(3.8f, 1.1f, .3f), plaster);
            build.Box("West_Return_OldOpening_Infill", new Vector3(-7.6f, 2.95f, 10), new Vector3(2.2f, 1.1f, .24f), plaster);
            // Cut only the fixed ceiling surfaces, retaining original source meshes and materials.
            var exitHole = new Bounds(new Vector3(-7.6f, 5.2f, 6.95f), new Vector3(.9f, .9f, .9f));
            foreach (var filter in GameObject.Find("Entrance_Lobby_Blockout").GetComponentsInChildren<MeshFilter>())
            {
                var renderer = filter.GetComponent<Renderer>(); var mesh = filter.sharedMesh;
                if (renderer != null && mesh != null && mesh.subMeshCount == 1 && mesh.vertexCount % 24 == 0 && renderer.bounds.Intersects(exitHole))
                    BasementReturnTools.CutFixedCuboids(filter, exitHole, build);
            }
            BasementReturnTools.CutFixedCuboids(route.Find("Lift_Shaft_Roof").GetComponent<MeshFilter>(),
                new Bounds(new Vector3(-3.4f, 4.6f, 19.5653f), new Vector3(.92f, .8f, .92f)), build);
            Undo.SetTransformParent(hinge, root, "Keep flush ceiling hatch"); hinge.position = new Vector3(-7.6f, 5.04f, 6.5f);
            Undo.RecordObject(oldCasing.gameObject, "Remove low lobby soffit"); oldCasing.gameObject.SetActive(false);

            // The upper cover stays entirely above the lobby roof, with no box hanging into the room.
            build.Box("Ceiling_Void_West_Wall", new Vector3(-8.71f, 5.95f, 13.475f), new Vector3(.08f, 1.4f, 14.55f), finish);
            build.Box("Ceiling_Void_East_Wall", new Vector3(-6.49f, 5.95f, 12.1f), new Vector3(.08f, 1.4f, 11.8f), finish);
            build.Box("Ceiling_Void_South_Wall", new Vector3(-7.6f, 5.95f, 6.24f), new Vector3(2.3f, 1.4f, .08f), finish);
            build.Box("Ceiling_Void_Rear_Front", new Vector3(-5.375f, 5.95f, 18.04f), new Vector3(2.15f, 1.4f, .08f), finish);
            build.Box("Ceiling_Void_Rear_Back", new Vector3(-6.525f, 5.95f, 20.71f), new Vector3(4.45f, 1.4f, .08f), finish);
            build.Box("Ceiling_Void_Long_Roof", new Vector3(-7.6f, 6.6f, 12.1f), new Vector3(2.3f, .1f, 11.8f), finish);
            build.Box("Ceiling_Void_Rear_Roof", new Vector3(-6.525f, 6.6f, 19.375f), new Vector3(4.45f, .1f, 2.75f), finish);

            // The cabin ladder now continues through a small roof opening into the ceiling service void.
            build.Box("Ceiling_Lift_East_Wall", new Vector3(-2.9f, 5.55f, 19.5653f), new Vector3(.1f, 2.1f, 1.12f), steel);
            build.Box("Ceiling_Lift_South_Wall", new Vector3(-3.4f, 5.55f, 19.0553f), new Vector3(.9f, 2.1f, .1f), steel);
            build.Box("Ceiling_Lift_North_Wall", new Vector3(-3.4f, 5.55f, 20.0753f), new Vector3(.9f, 2.1f, .1f), steel);
            build.Box("Ceiling_Lift_West_Lower", new Vector3(-3.9f, 4.925f, 19.5653f), new Vector3(.1f, .85f, 1.12f), steel);
            build.Box("Ceiling_Lift_West_Header", new Vector3(-3.9f, 6.5f, 19.5653f), new Vector3(.1f, .3f, 1.12f), steel);
            build.Box("Ceiling_Lift_Roof", new Vector3(-3.4f, 6.6f, 19.5653f), new Vector3(1.1f, .1f, 1.12f), steel);
            LadderRun(root, "Lift_Upper_Service_Ladder", new Vector3(-3.4f, 2.45f, 19.69f), 2.9f, 2, 180);
            var ladder = LadderRun(root, "Ceiling_Return_Ladder", new Vector3(-7.6f, .05f, 6.8f), 5.3f, 3, 0);
            foreach (var t in ladder.GetComponentsInChildren<Transform>()) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
            ladder.gameObject.SetActive(false);
            Undo.RecordObject(traversal, "Configure ceiling exit ladder"); traversal.ConfigureHiddenReturn(hinge, ladder, 5.3f);
            Physics.SyncTransforms(); AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        }

        private static Transform LadderRun(Transform parent, string name, Vector3 bottom, float height, int count, float yaw)
        {
            var holder = new GameObject(name).transform; holder.SetParent(parent, false); holder.position = bottom;
            Undo.RegisterCreatedObjectUndo(holder.gameObject, "Extend service ladder");
            for (int i = 0; i < count; i++)
            {
                var obj = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(LadderPrefab), holder);
                Undo.RegisterCreatedObjectUndo(obj, "Add ladder section"); obj.transform.rotation = Quaternion.Euler(0, yaw, 0);
                obj.transform.localScale *= height / count / ExpansionGeometry.BoundsOf(obj).size.y;
                ExpansionGeometry.Place(obj, bottom + Vector3.up * (height * i / count));
            }
            return holder;
        }
    }
}
