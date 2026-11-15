using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Scotoma.EditorScripts
{
    /// <summary>One-time layout revision: 36m to 26m, preserving side-room and prop dimensions.</summary>
    public static class LobbyWidthTools
    {
        private const string Output = "Assets/_Project/Materials/EntranceLobby/CompactWidth";
        private static int meshIndex;

        [MenuItem("Scotoma/Map/Reduce Lobby Width To 26m")]
        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            var floor = GameObject.Find("Lobby_Floor");
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != EntranceLobbyBuilder.ScenePath || scene.isDirty)
                throw new InvalidOperationException("Open the saved lobby in Edit mode.");
            if (floor == null || Mathf.Abs(floor.transform.localScale.x - 36.6f) > .01f || GameObject.Find("Lobby_Side_Rooms_Finish") == null)
                throw new InvalidOperationException("Expected the completed 36m lobby; revision cannot be applied twice.");
            if (AssetDatabase.IsValidFolder(Output))
                throw new InvalidOperationException("Compact-width assets already exist; inspect the earlier revision first.");

            LobbyAssetMaterials.Folder(Output + "/Meshes");
            meshIndex = 0;
            foreach (var sceneRoot in scene.GetRootGameObjects())
                Undo.RegisterFullObjectHierarchyUndo(sceneRoot, "Reduce lobby width");
            Shell();
            FirstPass();
            SecondPass();
            SideRooms();
            GameObject.Find("01_Shell_36x30m").name = "01_Shell_26x30m";
            Physics.SyncTransforms();
            foreach (var probe in UnityEngine.Object.FindObjectsByType<ReflectionProbe>())
            {
                if (probe.gameObject.scene != scene || probe.name == "Lobby_Reflection") continue;
                var path = AssetDatabase.GetAssetPath(probe.customBakedTexture);
                probe.renderDynamicObjects = true;
                if (!Lightmapping.BakeReflectionProbe(probe, path)) throw new InvalidOperationException("Room reflection bake failed.");
                AssetDatabase.ImportAsset(path);
                probe.customBakedTexture = AssetDatabase.LoadAssetAtPath<Cubemap>(path);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            LobbyDecorationTools.BakeReflection();
            Selection.activeGameObject = GameObject.Find("Lobby_Explorer");
            Debug.Log("SCOTOMA: lobby width 36m -> 26m; side rooms translated 5m, central fixtures repacked.");
        }

        private static float Inward(float x) => x - Mathf.Sign(x) * 5f;
        private static float LiftShift(float x) => Mathf.Round(x / 4f) * -1.1f;
        private static void X(Transform t, float x) { var p = t.position; p.x = x; t.position = p; }
        private static void Move(Transform t, float dx) => X(t, t.position.x + dx);
        private static Transform Find(string name) => GameObject.Find(name).transform;

        private static void Width(Transform t, float width)
        {
            var scale = t.localScale; scale.x = width; t.localScale = scale;
            var filter = t.GetComponent<MeshFilter>();
            if (filter == null) return;
            var sourcePath = AssetDatabase.GetAssetPath(filter.sharedMesh);
            var match = System.Text.RegularExpressions.Regex.Match(sourcePath, @"_T([0-9.]+)\.asset$");
            if (!match.Success) return;
            float meters = float.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
            var mesh = UnityEngine.Object.Instantiate(filter.sharedMesh);
            var vertices = mesh.vertices; var normals = mesh.normals; var uv = mesh.uv;
            for (int i = 0; i < vertices.Length; i++)
            {
                var p = Vector3.Scale(vertices[i], t.lossyScale) / meters; var n = normals[i];
                uv[i] = Mathf.Abs(n.y) > .5f ? new Vector2(p.x, p.z) : Mathf.Abs(n.x) > .5f ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y);
            }
            mesh.uv = uv; mesh.RecalculateTangents(); SaveMesh(filter, mesh);
        }

        private static void Shell()
        {
            foreach (Transform group in Find("Entrance_Lobby_Blockout"))
            foreach (Transform t in group)
            {
                string n = t.name; float x = t.position.x;
                if (group.name == "09_Exterior_Context") continue;
                if (n == "Lobby_Floor" || n == "North_Outer_Wall" || n == "Roof_7_5m") Width(t, 26.6f);
                else if (n.StartsWith("Cross_Beam", StringComparison.Ordinal) || n == "Facade_Transom" || n == "Facade_Top") Width(t, 26);
                else if (n.StartsWith("Facade_Glass", StringComparison.Ordinal)) { X(t, Mathf.Sign(x) * 8); Width(t, 9.82f); }
                else if (n.StartsWith("Facade_Mullion", StringComparison.Ordinal)) X(t, Mathf.Sign(x) * (3 + (Mathf.Abs(x) - 3) * (2f / 3)));
                else if (n == "Reception_Desk_Block") Width(t, 6);
                else if (n == "Reception_Counter_Top") Width(t, 6.2f);
                else if (n == "Reception_Backdrop") Width(t, 5);
                else if (n.StartsWith("Elevator_Recess_", StringComparison.Ordinal))
                {
                    var p = t.position; p.z = 28.9f; t.position = p;
                    var scale = t.localScale; scale.z = 2.2f; t.localScale = scale;
                    if (n == "Elevator_Recess_Ceiling") Width(t, 9);
                    else X(t, Mathf.Sign(x) * 4.5f);
                }
                else if (group.name == "07_Elevator_Recess") Move(t, LiftShift(x));
                else if (group.name == "02_Glass_Entrance") { /* Preserve the 6m entry doors. */ }
                else if (Mathf.Abs(x) >= 8.9f) X(t, Inward(x));
                else if (group.name == "10_Blockout_Lighting" && Mathf.Abs(x) > 6.9f) X(t, Mathf.Sign(x) * 3);
            }
        }

        private static void FirstPass()
        {
            foreach (Transform t in Find("Architecture_Trim"))
            {
                if (t.name == "North_Baseboard") Width(t, 25.9f);
                else if (t.name == "Floor_Border_Cross") Width(t, t.localScale.x - 10);
                else if (Mathf.Abs(t.position.x) >= 8.9f) X(t, Inward(t.position.x));
            }
            foreach (Transform t in Find("Reception_Detail"))
            {
                if (t.name == "Counter_Kickplate" || t.name == "Counter_Shadowline") Width(t, 6);
                else if (t.name.StartsWith("Terminal_", StringComparison.Ordinal) || t.name == "Text_OFFLINE")
                    Move(t, -Mathf.Sign(t.position.x) * 1.28f);
                else X(t, t.position.x * .6f);
            }
            foreach (Transform t in Find("Waiting_Area")) X(t, Inward(t.position.x));
            foreach (Transform t in Find("Rooms_And_Elevators"))
            {
                if (t.position.z > 29.3f && Mathf.Abs(t.position.x) < 6) Move(t, LiftShift(t.position.x));
                else if (Mathf.Abs(t.position.x) > 9) X(t, Inward(t.position.x));
            }
            foreach (Transform t in Find("Entry_And_Security"))
                if (Mathf.Abs(t.position.x) > 7) X(t, Inward(t.position.x));
            var probe = GameObject.Find("Lobby_Reflection").GetComponent<ReflectionProbe>();
            probe.size = new Vector3(26, 8, 30);
        }

        private static void SecondPass()
        {
            RemapBoxes("Architectural_Finish", (p, v) => v + Vector3.right * (-Mathf.Sign(p.x) * 5));
            RemapBoxes("Ceiling_Panels", (p, v) => new Vector3(v.x * .5f, v.y, v.z), true);
            RemapBoxes("Reception_Fittings", (p, v) => v + Vector3.right *
                (p.y < 1 ? -Mathf.Sign(p.x) * 1.48f : p.x < -4 ? 1.7f : -Mathf.Sign(p.x) * 1.28f));
            RemapBoxes("Door_And_Elevator_Trim", (p, v) => v + Vector3.right *
                (p.z > 29 ? LiftShift(p.x) : p.z > 10 ? -Mathf.Sign(p.x) * 5 : 0));
            foreach (Transform t in Find("Additional_Documents"))
                X(t, Mathf.Abs(t.position.x) > 10 ? Inward(t.position.x) : t.position.x < -4 ? t.position.x + 1.7f : t.position.x * .6f);
            foreach (Transform t in Find("Restrained_Use_Traces")) X(t, Inward(t.position.x));
            foreach (Transform t in Find("Accent_Lighting"))
                X(t, Mathf.Abs(t.position.x) > 10 ? Inward(t.position.x) : t.position.x * .6f);
            foreach (Transform t in Find("Lobby_Second_Pass"))
                if (t.name == "Back_Counter_Cabinet_Collision") X(t, t.position.x * .6f);
        }

        private static void SideRooms()
        {
            foreach (Transform t in Find("Lobby_Side_Rooms_Finish"))
            {
                if (t.name.StartsWith("Management_", StringComparison.Ordinal) || t.name.StartsWith("Restroom_", StringComparison.Ordinal)) Move(t, 5);
                else if (t.name.StartsWith("Security_", StringComparison.Ordinal)) Move(t, -5);
                else if (Mathf.Abs(t.position.x) > 9) X(t, Inward(t.position.x));
            }
        }

        // The four second-pass batches contain box primitives (24 vertices each).
        // Translate each box as a unit, keeping small fittings and column trim at their original size.
        private static void RemapBoxes(string group, Func<Vector3, Vector3, Vector3> remap, bool retileWidth = false)
        {
            foreach (var filter in Find(group).GetComponentsInChildren<MeshFilter>())
            {
                var mesh = UnityEngine.Object.Instantiate(filter.sharedMesh); var vertices = mesh.vertices;
                if (vertices.Length % 24 != 0) throw new InvalidOperationException("Unexpected non-box batch: " + filter.name);
                for (int start = 0; start < vertices.Length; start += 24)
                {
                    var bounds = new Bounds(vertices[start], Vector3.zero);
                    for (int i = 1; i < 24; i++) bounds.Encapsulate(vertices[start + i]);
                    for (int i = 0; i < 24; i++) vertices[start + i] = remap(bounds.center, vertices[start + i]);
                }
                if (retileWidth)
                {
                    var uv = mesh.uv; var normals = mesh.normals;
                    for (int i = 0; i < uv.Length; i++) if (Mathf.Abs(normals[i].x) < .5f) uv[i].x *= .5f;
                    mesh.uv = uv;
                }
                mesh.vertices = vertices; mesh.RecalculateBounds(); mesh.RecalculateTangents(); SaveMesh(filter, mesh);
            }
        }

        private static void SaveMesh(MeshFilter filter, Mesh mesh)
        {
            mesh.name = filter.sharedMesh.name + "_26m";
            AssetDatabase.CreateAsset(mesh, Output + "/Meshes/" + meshIndex++ + "_" + mesh.name + ".asset");
            filter.sharedMesh = mesh;
        }
    }
}
