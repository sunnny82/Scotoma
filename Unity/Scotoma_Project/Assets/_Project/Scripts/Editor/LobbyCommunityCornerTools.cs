using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Scotoma.EditorScripts
{
    /// <summary>Reuses existing furniture to join the west seating and vending areas.</summary>
    public static class LobbyCommunityCornerTools
    {
        [MenuItem("Scotoma/Map/Add West Community TV Corner")]
        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != EntranceLobbyBuilder.ScenePath)
                throw new InvalidOperationException("Open Entrance_Lobby in Edit mode.");
            if (GameObject.Find("Lobby_Community_TV_Corner") != null)
                throw new InvalidOperationException("The community corner already exists; edit the current objects.");
            var cabinetSource = GameObject.Find("Reception_Filing_Cabinet_Left");
            var tabletop = GameObject.Find("Reception_Tabletop_Props").transform;
            var binderSource = tabletop.Cast<Transform>().First(t => t.name == "Reception_Binder");
            var notesSource = tabletop.Cast<Transform>().First(t => t.name == "Reception_Notepads" && t.position.x > 0);
            var tvSource = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/PolyHaven/television_02/television_02_2k.fbx");
            if (cabinetSource == null || tvSource == null) throw new InvalidOperationException("Missing existing furniture assets.");

            System.IO.File.Copy(scene.path, "Temp/CommunityCorner_DiskBefore.unity", true);
            EditorSceneManager.SaveScene(scene, "Temp/CommunityCorner_LiveBefore.unity", true);
            Undo.IncrementCurrentGroup(); int undo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Dress west community TV corner");
            foreach (var existing in scene.GetRootGameObjects()) Undo.RegisterFullObjectHierarchyUndo(existing, "Dress west community TV corner");
            var root = new GameObject("Lobby_Community_TV_Corner").transform;
            Undo.RegisterCreatedObjectUndo(root.gameObject, "Dress west community TV corner");

            var cabinet = Copy(cabinetSource, "Community_Low_Cabinet", root);
            cabinet.transform.rotation = Quaternion.Euler(0, 90, 0);
            Place(cabinet, new Vector3(-9.5f, 0, 5.9f));
            float surface = BoundsOf(cabinet).max.y;

            var television = new GameObject("Community_TV_Off");
            Undo.RegisterCreatedObjectUndo(television, "Dress west community TV corner");
            television.transform.SetParent(root, false);
            PrefabUtility.InstantiatePrefab(tvSource, television.transform);
            television.transform.rotation = Quaternion.Euler(0, 105, 0);
            television.transform.localScale = Vector3.one * (.52f / BoundsOf(television).size.y);
            Place(television, new Vector3(-9.5f, surface + .005f, 5.62f));

            var binder = Copy(binderSource.gameObject, "Community_Binder", root);
            binder.transform.rotation = Quaternion.Euler(0, 88, 0);
            Place(binder, new Vector3(-9.49f, surface + .004f, 6.16f));
            var notes = Copy(notesSource.gameObject, "Community_Notepads", root);
            notes.transform.rotation = Quaternion.Euler(0, 97, 0);
            Place(notes, new Vector3(-9.49f, surface + .004f, 6.49f));

            var notice = GameObject.Find("Wall_Notice").transform;
            notice.position = new Vector3(-9.91f, 2.3f, 5.9f);
            notice.SetParent(root, true);
            var plant = GameObject.Find("Vending_Corner_Plant");
            Place(plant, new Vector3(-9.4f, 0, 7.55f));
            plant.transform.SetParent(root, true);
            foreach (var t in root.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = true;

            Physics.SyncTransforms(); Undo.CollapseUndoOperations(undo);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save community corner.");
            Selection.activeGameObject = root.gameObject;
        }

        private static GameObject Copy(GameObject source, string name, Transform parent)
        {
            var copy = UnityEngine.Object.Instantiate(source, parent);
            copy.name = name;
            Undo.RegisterCreatedObjectUndo(copy, "Dress west community TV corner");
            return copy;
        }
        private static Bounds BoundsOf(GameObject obj) => LobbyDownloadedDetailsTools.BoundsOf(obj);
        private static void Place(GameObject obj, Vector3 baseCenter)
        {
            var b = BoundsOf(obj);
            obj.transform.position += baseCenter - new Vector3(b.center.x, b.min.y, b.center.z);
        }
    }
}
