using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Scotoma.EditorScripts
{
    /// <summary>Compacts the finished 26x30m lobby to 22x22m without scaling its furniture or staff workspace.</summary>
    public static class LobbyCompactFootprintTools
    {
        private const string Output = "Assets/_Project/Materials/EntranceLobby/Compact22";
        private static int meshId;

        [MenuItem("Scotoma/Map/Compact Lobby To 22x22m")]
        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene(); var floor = Find("Lobby_Floor");
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != EntranceLobbyBuilder.ScenePath || scene.isDirty)
                throw new InvalidOperationException("Open the saved lobby in Edit mode.");
            if (Mathf.Abs(floor.localScale.x - 26.6f) > .01f || Mathf.Abs(floor.localScale.z - 30.6f) > .01f || GameObject.Find("Lobby_Reception_Workspace") == null || AssetDatabase.IsValidFolder(Output))
                throw new InvalidOperationException("Expected the 26x30m lobby after reception refit; compaction runs once.");
            foreach (string name in new[] { "Architectural_Finish", "Ceiling_Panels", "Door_And_Elevator_Trim" })
                foreach (var filter in Find(name).GetComponentsInChildren<MeshFilter>())
                    if (filter.sharedMesh.vertexCount % 24 != 0) throw new InvalidOperationException("Unexpected trim batch: " + filter.name);

            LobbyAssetMaterials.Folder(Output + "/Meshes"); meshId = 0;
            foreach (var r in scene.GetRootGameObjects()) Undo.RegisterFullObjectHierarchyUndo(r, "Compact lobby to 22x22m");
            Shell(); Decor(); SecondPass(); OpenHall(); FacilityStyle();
            var probe = GameObject.Find("Lobby_Reflection").GetComponent<ReflectionProbe>();
            probe.transform.position = new Vector3(0, 3, 11); probe.size = new Vector3(22, 8, 22);
            Find("01_Shell_26x30m").name = "01_Shell_22x22m";
            Physics.SyncTransforms(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            LobbyDecorationTools.BakeReflection(); Selection.activeGameObject = Find("Lobby_Floor").gameObject;
            Debug.Log("SCOTOMA: lobby compacted 26x30m -> 22x22m. Furniture sizes, reception and staff aisle preserved; lifts moved forward 8m.");
        }

        private static Transform Find(string name) => GameObject.Find(name).transform;
        private static Transform[] Children(string name) => Find(name).Cast<Transform>().ToArray();
        private static float SideX(float x) => Mathf.Abs(x) > 6 ? x - Mathf.Sign(x) * 2 : x;
        private static float RearZ(float z) => z > 15 ? z * .5f + 7 : z;
        private static void Shift(Transform t)
        {
            var p = t.position; p.x = SideX(p.x); p.z = RearZ(p.z); t.position = p;
        }
        private static void Shape(Transform t, Vector3 position, Vector3 size, float meters = 0)
        {
            t.position = position; t.localScale = size;
            if (meters > 0) Retile(t.GetComponent<MeshFilter>(), meters);
        }

        private static void Shell()
        {
            foreach (Transform t in Children("01_Shell_26x30m"))
            {
                switch (t.name)
                {
                    case "Lobby_Floor": Shape(t, new Vector3(0, -.15f, 11), new Vector3(22.6f, .3f, 22.6f), 1.2f); break;
                    case "Roof_7_5m": Shape(t, new Vector3(0, 7.65f, 11), new Vector3(22.6f, .3f, 22.6f), 2); break;
                    case "West_Outer_Wall": Shape(t, new Vector3(-11.15f, 3.75f, 11), new Vector3(.3f, 7.5f, 22), 2); break;
                    case "North_Outer_Wall": Shape(t, new Vector3(0, 3.75f, 22.15f), new Vector3(22.6f, 7.5f, .3f), 2); break;
                }
            }
            foreach (Transform t in Children("02_Glass_Entrance"))
            {
                var p = t.position; var size = t.localScale;
                if (t.name.StartsWith("Facade_Glass", StringComparison.Ordinal))
                { p.x = Mathf.Sign(p.x) * 7; size.x = 7.82f; Shape(t, p, size); }
                else if (t.name.StartsWith("Facade_Mullion", StringComparison.Ordinal))
                { p.x = Mathf.Sign(p.x) * (3 + (Mathf.Abs(p.x) - 3) * .8f); t.position = p; }
                else if (t.name == "Facade_Transom" || t.name == "Facade_Top")
                { size.x = 22; Shape(t, p, size, .7f); }
            }
            foreach (Transform t in Children("03_Columns_And_Beams"))
            {
                var p = t.position; var size = t.localScale;
                if (t.name.StartsWith("Long_Beam", StringComparison.Ordinal)) { p.z = 11; size.z = 22; Shape(t, p, size, 2); }
                else if (t.name.StartsWith("Cross_Beam", StringComparison.Ordinal)) { if (p.z > 20) p.z -= 4; size.x = 22; Shape(t, p, size, 2); }
                else if (p.z > 20) { p.z -= 4; t.position = p; }
            }
            foreach (Transform t in Children("05_Waiting_Placeholders")) Shift(t);
            Find("07_Elevator_Recess").position += Vector3.back * 8;
            foreach (Transform t in Children("10_Blockout_Lighting"))
            {
                if (t.name.StartsWith("Elevators_", StringComparison.Ordinal)) t.position += Vector3.back * 8;
                else Shift(t);
            }
        }

        private static void Decor()
        {
            foreach (Transform t in Children("Architecture_Trim"))
            {
                if (t.name == "West_Baseboard") Shape(t, new Vector3(-10.96f, .12f, 11), new Vector3(.07f, .24f, 21.8f));
                else if (t.name == "North_Baseboard") Shape(t, new Vector3(0, .12f, 21.96f), new Vector3(21.9f, .24f, .07f));
                else if (t.name.StartsWith("Column_", StringComparison.Ordinal) && t.position.z > 20) t.position += Vector3.back * 4;
            }
            foreach (Transform t in Children("Waiting_Area")) Shift(t);
            foreach (Transform t in Children("Entry_And_Security")) Shift(t);
            Find("Rooms_And_Elevators").position += Vector3.back * 8;
        }

        private static void SecondPass()
        {
            RemapBatch("Architectural_Finish", p => true, (p, v) =>
                v + new Vector3(SideX(p.x) - p.x, 0, p.z > 20 ? -4 : 0));
            // Retain the five front rows at Z=4/7/13/16/19; remove the rows outside the new rear wall.
            RemapBatch("Ceiling_Panels", p => p.z < 22, (p, v) => v);
            RemapBatch("Door_And_Elevator_Trim", p => true, (p, v) => v + Vector3.back * (p.z > 20 ? 8 : 0));
            foreach (Transform t in Children("Accent_Lighting")) Shift(t);
            foreach (Transform t in Children("Restrained_Use_Traces")) Shift(t);
        }

        private static void OpenHall()
        {
            foreach (Transform t in Children("Lobby_Open_Hall"))
            {
                if (t.name == "East_Outer_Wall_Continuous") Shape(t, new Vector3(11.15f, 3.75f, 11), new Vector3(.3f, 7.5f, 22), 2);
                else if (t.name == "East_Baseboard_Continuous") Shape(t, new Vector3(10.96f, .12f, 11), new Vector3(.07f, .24f, 21.8f));
                else Shift(t);
            }
        }

        private static void FacilityStyle()
        {
            foreach (Transform t in Children("Lobby_Facility_Style"))
            {
                var p = t.position; var size = t.localScale;
                if (t.name == "Rear_Side_Tile_Dado" || t.name == "Rear_Side_Dado_Cap")
                {
                    p.x = SideX(p.x); p.z = 19.2f; size.z = 5.36f;
                    Shape(t, p, size, t.name == "Rear_Side_Tile_Dado" ? .8f : 0);
                }
                else if (t.name == "Rear_Tile_Dado" || t.name == "Rear_Dado_Cap")
                {
                    p.x = Mathf.Sign(p.x) * 7.75f; p.z -= 8; size.x = 6.3f;
                    Shape(t, p, size, t.name == "Rear_Tile_Dado" ? .8f : 0);
                }
                else if (t.name == "Fluorescent_Fixture_Housing" && p.y < 5 && p.z > 22) t.position += Vector3.back * 8;
                else Shift(t);
            }
        }

        private static void RemapBatch(string group, Func<Vector3, bool> keep, Func<Vector3, Vector3, Vector3> move)
        {
            foreach (var filter in Find(group).GetComponentsInChildren<MeshFilter>())
            {
                var source = filter.sharedMesh; var vertices = source.vertices; var normals = source.normals; var uv = source.uv;
                var positions = new List<Vector3>(); var normalList = new List<Vector3>(); var uvList = new List<Vector2>();
                var mapping = Enumerable.Repeat(-1, vertices.Length).ToArray();
                for (int start = 0; start < vertices.Length; start += 24)
                {
                    var bounds = new Bounds(vertices[start], Vector3.zero);
                    for (int i = 1; i < 24; i++) bounds.Encapsulate(vertices[start + i]);
                    if (!keep(bounds.center)) continue;
                    for (int i = 0; i < 24; i++)
                    {
                        int old = start + i; mapping[old] = positions.Count;
                        positions.Add(move(bounds.center, vertices[old])); normalList.Add(normals[old]); uvList.Add(uv[old]);
                    }
                }
                var original = source.triangles; var indices = new List<int>();
                for (int i = 0; i < original.Length; i += 3)
                    if (mapping[original[i]] >= 0) indices.AddRange(new[] { mapping[original[i]], mapping[original[i + 1]], mapping[original[i + 2]] });
                var mesh = new Mesh(); mesh.SetVertices(positions); mesh.SetNormals(normalList); mesh.SetUVs(0, uvList); mesh.SetTriangles(indices, 0);
                mesh.RecalculateBounds(); mesh.RecalculateTangents(); SaveMesh(filter, mesh);
            }
        }

        private static void Retile(MeshFilter filter, float meters)
        {
            var mesh = UnityEngine.Object.Instantiate(filter.sharedMesh); var vertices = mesh.vertices; var normals = mesh.normals; var uv = mesh.uv;
            for (int i = 0; i < uv.Length; i++)
            {
                var p = filter.transform.TransformPoint(vertices[i]) / meters; var n = filter.transform.TransformDirection(normals[i]);
                uv[i] = Mathf.Abs(n.y) > .5f ? new Vector2(p.x, p.z) : Mathf.Abs(n.x) > .5f ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y);
            }
            mesh.uv = uv; mesh.RecalculateTangents(); SaveMesh(filter, mesh);
        }
        private static void SaveMesh(MeshFilter filter, Mesh mesh)
        {
            mesh.name = filter.sharedMesh.name + "_22x22";
            AssetDatabase.CreateAsset(mesh, Output + "/Meshes/" + meshId++ + "_" + mesh.name + ".asset"); filter.sharedMesh = mesh;
        }
    }
}
