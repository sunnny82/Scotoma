using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Scotoma.EditorScripts
{
    /// <summary>Consolidates public furniture on the west side and clears the east gate approach.</summary>
    public static class LobbyCommunityTools
    {
        [MenuItem("Scotoma/Map/Arrange West Lobby Community Space")]
        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != EntranceLobbyBuilder.ScenePath || scene.isDirty)
                throw new InvalidOperationException("Open the saved Entrance_Lobby in Edit mode.");
            var waiting = GameObject.Find("Lobby_Front_Waiting").transform;
            var west = waiting.Find("West_Four_Seat_Waiting");
            var east = waiting.Find("East_Four_Seat_Waiting");
            var help = GameObject.Find("Lobby_Help_Point");
            var directory = GameObject.Find("Lobby_Building_Directory");
            if (west == null || east == null || help == null || directory == null)
                throw new InvalidOperationException("Expected the two waiting groups and amenity fixtures; this runs once.");
            var entry = GameObject.Find("Entry_And_Security").transform;
            var plants = entry.Cast<Transform>().Where(t => t.name == "Potted_Plant_1K" && t.gameObject.activeSelf).ToArray();
            if (plants.Length != 2) throw new InvalidOperationException("Expected two entrance plants.");
            System.IO.File.Copy(scene.path, "Temp/Lobby_Before_West_Community.unity", true);
            foreach (var root in scene.GetRootGameObjects()) Undo.RegisterFullObjectHierarchyUndo(root, "Arrange west lobby community space");

            // Move the whole groups so tabletop papers and cups follow their furniture.
            west.position += new Vector3(-1.9f, 0, -.6f);
            east.position += new Vector3(-12.6f, 0, -.6f);
            west.name = "West_Community_Window_Seating";
            east.name = "West_Community_Inner_Seating";
            Place(directory, new Vector3(-4.8f, 0, 2.3f));
            Place(plants.Single(t => t.position.x > 0).gameObject, new Vector3(-5.2f, 0, 7.9f));

            foreach (var partName in new[] { "Entry_Bin", "Entry_Bin_Lid" })
                foreach (var bin in entry.Cast<Transform>().Where(t => t.name == partName))
                    bin.position = new Vector3(-10.3f, bin.position.y, bin.position.x > 0 ? 1.2f : 2.2f);

            help.transform.rotation = Quaternion.identity;
            Place(help, new Vector3(-10.8f, .3f, 5.7f));
            help.transform.position += Vector3.right * (-10.985f - BoundsOf(help).min.x);

            var traces = GameObject.Find("Restrained_Use_Traces").transform;
            foreach (Transform trace in traces)
                if (trace.position.x > 3 && trace.position.z > 0 && trace.position.z < 9.2f)
                    trace.position += new Vector3(-15, 0, -.4f);
            foreach (var ball in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)
                         .Where(t => t.name == "Paper_Ball" && t.position.x > 3 && t.position.z < 9.2f))
                ball.position = new Vector3(-7.8f, ball.position.y, 3.8f);

            Physics.SyncTransforms();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save west community layout.");
            LobbyDecorationTools.BakeReflection(); Selection.activeGameObject = waiting.gameObject;
            Debug.Log("SCOTOMA: two tables/eight seats grouped west; east public-side furniture and loose props relocated west.");
        }

        private static Bounds BoundsOf(GameObject obj) => LobbyDownloadedDetailsTools.BoundsOf(obj);
        private static void Place(GameObject obj, Vector3 floorCenter)
        {
            var b = BoundsOf(obj);
            obj.transform.position += floorCenter - new Vector3(b.center.x, b.min.y, b.center.z);
        }
    }
}
