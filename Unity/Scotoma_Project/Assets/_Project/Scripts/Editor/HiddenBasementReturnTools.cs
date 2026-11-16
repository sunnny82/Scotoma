using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Scotoma.EditorScripts
{
    public static class HiddenBasementReturnTools
    {
        private const string Output = "Assets/_Project/Materials/EntranceLobby/HiddenReturn";

        [MenuItem("Scotoma/Map/Conceal Basement Return Vent")]
        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != EntranceLobbyBuilder.ScenePath || scene.isDirty)
                throw new InvalidOperationException("Open the saved Entrance_Lobby in Edit mode.");
            if (GameObject.Find("Hidden_Return_Ceiling_Casing") != null) throw new InvalidOperationException("Return vent is already concealed; preserve manual edits.");
            var route = GameObject.Find("Basement_Lift_And_Return");
            var ladder = route.transform.Find("Return_Wall_Ladder");
            var traversal = GameObject.Find("Lobby_Explorer").GetComponent<Scotoma.Player.BasementMapTraversal>();
            if (ladder == null || traversal == null) throw new InvalidOperationException("Expected the existing return route.");
            ExpansionGeometry.Backup(scene, "HiddenBasementReturn");
            var root = new GameObject("Hidden_Return_Ceiling_Casing").transform; root.SetParent(route.transform, false);
            Undo.RegisterCreatedObjectUndo(root.gameObject, "Conceal return vent");
            var build = new ExpansionGeometry(root, Output);
            var finish = GameObject.Find("Roof_5m").GetComponent<Renderer>().sharedMaterial;
            // An opaque service soffit hides the long duct; its lower face remains above standing head height.
            build.Box("Return_Casing_East", new Vector3(-6.49f, 3.63f, 12.1f), new Vector3(.08f, 2.82f, 11.8f), finish);
            build.Box("Return_Casing_West", new Vector3(-10.04f, 3.63f, 13.475f), new Vector3(.08f, 2.82f, 14.55f), finish);
            build.Box("Return_Casing_South", new Vector3(-8.225f, 3.63f, 6.24f), new Vector3(3.55f, 2.82f, .08f), finish);
            // Four bottom strips preserve the 0.9m opening, covered by a flush, unmarked ceiling panel.
            build.Box("Return_Casing_Bottom_West", new Vector3(-9.025f, 2.26f, 12.1f), new Vector3(1.95f, .08f, 11.8f), finish);
            build.Box("Return_Casing_Bottom_East", new Vector3(-6.8f, 2.26f, 12.1f), new Vector3(.7f, .08f, 11.8f), finish);
            build.Box("Return_Casing_Bottom_South", new Vector3(-7.6f, 2.26f, 6.35f), new Vector3(.9f, .08f, .3f), finish);
            build.Box("Return_Casing_Bottom_North", new Vector3(-7.6f, 2.26f, 12.7f), new Vector3(.9f, .08f, 10.6f), finish);
            // The rear service box follows the L-shaped route; no wall crosses the curved duct or cabin portal.
            build.Box("Return_Casing_Rear_Front", new Vector3(-5.375f, 3.63f, 18.04f), new Vector3(2.15f, 2.82f, .08f), finish);
            build.Box("Return_Casing_Rear_Back", new Vector3(-7.15f, 3.63f, 20.71f), new Vector3(5.7f, 2.82f, .08f), finish);
            build.Box("Return_Casing_Rear_Bottom", new Vector3(-7.15f, 2.26f, 19.375f), new Vector3(5.7f, .08f, 2.75f), finish);
            build.Box("Return_Casing_Rear_Top", new Vector3(-7.15f, 5.02f, 19.375f), new Vector3(5.7f, .08f, 2.75f), finish);

            var hinge = new GameObject("Hidden_Return_Hatch_Hinge").transform;
            hinge.SetParent(root, false); hinge.position = new Vector3(-7.6f, 2.26f, 6.5f);
            Undo.RegisterCreatedObjectUndo(hinge.gameObject, "Add flush return hatch");
            var hatch = build.Box("Hidden_Return_Hatch_Panel", new Vector3(-7.6f, 2.26f, 6.95f), new Vector3(.896f, .08f, .896f), finish);
            hatch.transform.SetParent(hinge, true);
            foreach (var t in hinge.GetComponentsInChildren<Transform>()) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
            hatch.GetComponent<Renderer>().allowOcclusionWhenDynamic = false;
            Undo.RecordObject(ladder.gameObject, "Retract lobby escape ladder");
            foreach (var t in ladder.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
            ladder.gameObject.SetActive(false);
            var backing = route.transform.Find("Return_Service_Backing");
            Undo.RecordObject(backing.gameObject, "Remove exposed ladder backing"); backing.gameObject.SetActive(false);
            Undo.RecordObject(traversal, "Require return vent approach from inside");
            traversal.ConfigureHiddenReturn(hinge, ladder);
            Physics.SyncTransforms(); AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        }
    }
}
