using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Scotoma.EditorScripts
{
    /// <summary>Consolidates the four waiting pairs into two public-side four-seat groups.</summary>
    public static class LobbyFrontWaitingTools
    {
        [MenuItem("Scotoma/Map/Arrange Four Seat Lobby Waiting Areas")]
        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != EntranceLobbyBuilder.ScenePath || scene.isDirty)
                throw new InvalidOperationException("Open the saved Entrance_Lobby in Edit mode.");
            if (GameObject.Find("Lobby_Front_Waiting") != null) throw new InvalidOperationException("Already arranged; edit the existing groups.");
            var waiting = GameObject.Find("Waiting_Area").transform;
            var chairs = waiting.Cast<Transform>().Where(t => t.name == "Lounge_Chair" && t.gameObject.activeSelf).ToArray();
            var tables = waiting.Cast<Transform>().Where(t => t.name == "Waiting_Table" && t.gameObject.activeSelf).ToArray();
            var notes = GameObject.Find("Lobby_Downloaded_Details").transform.Cast<Transform>().Where(t => t.name == "Waiting_Notepads").ToArray();
            if (chairs.Length != 8 || tables.Length != 4 || notes.Length != 4)
                throw new InvalidOperationException("Expected eight waiting chairs, four tables and four notepads.");

            System.IO.File.Copy(scene.path, "Temp/Lobby_Before_Front_Waiting.unity", true);
            foreach (var obj in scene.GetRootGameObjects()) Undo.RegisterFullObjectHierarchyUndo(obj, "Consolidate front waiting areas");
            var root = new GameObject("Lobby_Front_Waiting").transform;
            Undo.RegisterCreatedObjectUndo(root.gameObject, "Create front waiting groups");
            foreach (float side in new[] { -1f, 1f })
            {
                var group = new GameObject(side < 0 ? "West_Four_Seat_Waiting" : "East_Four_Seat_Waiting").transform;
                group.SetParent(root, false); float x = side * 7;
                var sideChairs = chairs.Where(t => Mathf.Sign(t.position.x) == side).OrderBy(t => t.position.z).ToArray();
                for (int i = 0; i < sideChairs.Length; i++)
                {
                    var chair = sideChairs[i]; chair.SetParent(group, true);
                    chair.rotation = Quaternion.Euler(0, i < 2 ? 0 : 180, 0);
                    Place(chair, new Vector3(x + (i % 2 == 0 ? -.55f : .55f), 0, i < 2 ? 5.05f : 7.35f));
                }
                var sideTables = tables.Where(t => Mathf.Sign(t.position.x) == side).OrderBy(t => t.position.z).ToArray();
                var table = sideTables[0]; table.SetParent(group, true);
                var b = BoundsOf(table); var scale = table.localScale;
                scale.x *= 1.5f / b.size.x; scale.z *= .78f / b.size.z; table.localScale = scale;
                Place(table, new Vector3(x, 0, 6.2f)); sideTables[1].gameObject.SetActive(false);
                float top = BoundsOf(table).max.y;
                var sideNotes = notes.Where(t => Mathf.Sign(t.position.x) == side).OrderBy(t => t.position.z).ToArray();
                for (int i = 0; i < sideNotes.Length; i++)
                {
                    sideNotes[i].SetParent(group, true);
                    Place(sideNotes[i], new Vector3(x + (i == 0 ? -.3f : .08f), top + .004f, 6.2f));
                }
                var cup = GameObject.Find(side < 0 ? "Left_Table_Cup" : "Right_Table_Cup").transform;
                cup.SetParent(group, true); Place(cup, new Vector3(x + .53f, top + .01f, 6.16f));
            }
            // Loose public-side dressing follows the waiting area; staff-workspace props stay with reception.
            var traces = GameObject.Find("Restrained_Use_Traces").transform;
            foreach (Transform t in traces)
            {
                if (t.name == "Loose_Document" && t.position.z > 9)
                    t.position = new Vector3(t.position.x, t.position.y, t.position.z > 20 ? 8.2f : t.position.x < 0 ? 6.6f : 7.8f);
                else if (t.name == "Floor_Wear" && t.position.z > 9)
                    t.position = new Vector3(t.position.x, t.position.y, t.position.z > 20 ? 8.4f : 6.9f);
            }
            var notice = GameObject.Find("Wall_Notice");
            if (notice != null) notice.transform.position += Vector3.back * 4;
            Physics.SyncTransforms(); EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save waiting layout.");
            LobbyDecorationTools.BakeReflection(); Selection.activeGameObject = root.gameObject;
            Debug.Log("SCOTOMA: two front waiting groups at X +/-7, Z6.2; one 1.5x0.78m table and four chairs per side.");
        }

        private static Bounds BoundsOf(Transform t) => LobbyDownloadedDetailsTools.BoundsOf(t.gameObject);
        private static void Place(Transform t, Vector3 floorCenter)
        {
            var b = BoundsOf(t); t.position += floorCenter - new Vector3(b.center.x, b.min.y, b.center.z);
        }
    }
}
