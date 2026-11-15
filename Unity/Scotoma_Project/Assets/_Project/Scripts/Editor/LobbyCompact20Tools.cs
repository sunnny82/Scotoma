using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Scotoma.EditorScripts
{
    /// <summary>Reduces the main lobby envelope while retaining furniture and service-room dimensions.</summary>
    public static class LobbyCompact20Tools
    {
        public const string Output = "Assets/_Project/Materials/EntranceLobby/Compact20x18";
        private static int meshId;
        private static Transform Find(string n) => GameObject.Find(n).transform;
        private static Transform[] Children(string n) => Find(n).Cast<Transform>().Where(t => t.gameObject.activeSelf).ToArray();
        private static float X(float x) => x < -4.45f ? -4.45f + (x + 4.45f) * (5.55f / 6.55f) : x > 6.6f ? 6.6f + (x - 6.6f) * (3.4f / 4.4f) : x;
        private static float Z(float z) => z <= 14.5f ? z : 14.5f + (z - 14.5f) * (3.5f / 7.5f);
        private static float Y(float y) => y <= 3.2f ? y : 3.2f + (y - 3.2f) * (1.8f / 4.3f);

        [MenuItem("Scotoma/Map/Compact Lobby To 20x18m And 5m Ceiling")]
        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != EntranceLobbyBuilder.ScenePath)
                throw new InvalidOperationException("Expected Entrance_Lobby in Edit mode.");
            if (Mathf.Abs(Find("Lobby_Floor").localScale.x - 22.6f) > .01f || AssetDatabase.IsValidFolder(Output))
                throw new InvalidOperationException("Expected the 22x22m lobby; compaction runs once.");
            foreach (string group in new[] { "Architectural_Finish", "Ceiling_Panels", "Door_And_Elevator_Trim", "Partition_Frames", "Partition_Glass", "West_Opaque_Wall" })
                foreach (var f in Find(group).GetComponentsInChildren<MeshFilter>())
                    if (f.sharedMesh.vertexCount % 24 != 0) throw new InvalidOperationException("Unexpected box batch: " + f.name);
            File.Copy(scene.path, "Temp/Lobby20_DiskBefore.unity", true);
            if (!EditorSceneManager.SaveScene(scene, "Temp/Lobby20_LiveBefore.unity", true)) throw new IOException("Could not preserve current edits.");
            foreach (var root in scene.GetRootGameObjects()) Undo.RegisterFullObjectHierarchyUndo(root, "Compact lobby envelope");
            LobbyAssetMaterials.Folder(Output + "/Meshes"); meshId = 0;
            Shell(); Finishes(); Furniture(); Lighting();
            Find("01_Shell_22x22m").name = "01_Shell_20x18m";
            var probe = GameObject.Find("Lobby_Reflection").GetComponent<ReflectionProbe>();
            probe.transform.position = new Vector3(0, 2.3f, 9); probe.size = new Vector3(20, 5.4f, 18);
            Physics.SyncTransforms(); AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Compacted scene save failed.");
            var electrical = GameObject.Find("Electrical_Reflection").GetComponent<ReflectionProbe>();
            string path = LobbyElectricalRoomTools.Output + "/Electrical_Reflection.exr";
            if (!Lightmapping.BakeReflectionProbe(electrical, path)) throw new IOException("Electrical reflection bake failed.");
            AssetDatabase.ImportAsset(path); electrical.customBakedTexture = AssetDatabase.LoadAssetAtPath<Cubemap>(path);
            LobbyDecorationTools.BakeReflection(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Selection.activeGameObject = GameObject.Find("Lobby_Floor");
        }

        private static void Shell()
        {
            Shape(Find("Lobby_Floor"), new Vector3(0, -.15f, 9), new Vector3(20.6f, .3f, 18.6f), 1.2f);
            var roof = Find("Roof_7_5m"); Shape(roof, new Vector3(0, 5.15f, 9), new Vector3(20.6f, .3f, 18.6f)); roof.name = "Roof_5m";
            Shape(Find("North_Outer_Wall"), new Vector3(0, 2.5f, 18.15f), new Vector3(20.6f, 5, .3f));
            Shape(Find("East_Outer_Wall_Continuous"), new Vector3(10.15f, 2.5f, 9), new Vector3(.3f, 5, 18));
            Shape(Find("East_Baseboard_Continuous"), new Vector3(9.96f, .12f, 9), new Vector3(.07f, .24f, 17.8f));
            foreach (var t in Children("02_Glass_Entrance"))
            {
                var p = t.position; var size = t.localScale;
                if (t.name.StartsWith("Facade_Glass", StringComparison.Ordinal)) { p.x = Mathf.Sign(p.x) * 6.5f; p.y = 2.5f; size.x = 6.82f; size.y = 4.8f; }
                else if (t.name.StartsWith("Facade_Mullion", StringComparison.Ordinal)) { p.x = Mathf.Sign(p.x) * (3 + (Mathf.Abs(p.x) - 3) * .875f); p.y = 2.5f; size.y = 5; }
                else if (t.name == "Entry_Upper_Glass") { p.y = (3.2f + 4.96f) / 2; size.y = 4.96f - 3.2f; }
                else if (t.name == "Facade_Transom") { p.y = 4.1f; size.x = 20; }
                else if (t.name == "Facade_Top") { p.y = 4.94f; size.x = 20; }
                else continue;
                Shape(t, p, size);
            }
            foreach (var t in Children("03_Columns_And_Beams"))
            {
                var p = t.position; var size = t.localScale;
                if (t.name.StartsWith("Column_", StringComparison.Ordinal)) { p.y = 2.5f; p.z = Z(p.z); size.y = 5; }
                else if (t.name.StartsWith("Long_Beam", StringComparison.Ordinal)) { p.y -= 2.5f; p.z = 9; size.z = 18; }
                else if (t.name.StartsWith("Cross_Beam", StringComparison.Ordinal)) { p.y -= 2.5f; p.z = Z(p.z); size.x = 20; }
                Shape(t, p, size);
            }
            Find("07_Elevator_Recess").position += Vector3.back * 4;
            Find("Rooms_And_Elevators").position += Vector3.back * 4;
            foreach (var t in Children("Lobby_Downloaded_Details"))
                if (t.name.StartsWith("Elevator_Exterior_", StringComparison.Ordinal)) t.position += Vector3.back * 4;
            // Every part of the electrical room moves as a unit, including its doorway and cut-wall pieces.
            Find("Lobby_Electrical_Room").position += Vector3.right;
            Shape(Find("West_Wall_South"), new Vector3(-10.15f, 2.5f, 6.65f), new Vector3(.3f, 5, 13.3f));
            Shape(Find("West_Wall_North"), new Vector3(-10.15f, 2.5f, 16.25f), new Vector3(.3f, 5, 3.5f));
            Shape(Find("West_Wall_Door_Header"), new Vector3(-10.15f, 3.65f, 13.9f), new Vector3(.3f, 2.7f, 1.2f));
            var northBase = Find("West_Baseboard_North"); Shape(northBase, new Vector3(-9.96f, .12f, 16.2f), new Vector3(.07f, .24f, 3.4f));
        }

        private static void Finishes()
        {
            foreach (var t in Children("Architecture_Trim"))
            {
                if (t.name == "North_Baseboard") Shape(t, new Vector3(0, .12f, 17.96f), new Vector3(19.9f, .24f, .07f));
                else if (t.name.StartsWith("Column_", StringComparison.Ordinal)) t.position = new Vector3(t.position.x, t.position.y, Z(t.position.z));
            }
            Batch("Architectural_Finish", p => new Vector3(X(p.x), p.y, Z(p.z)));
            Batch("Ceiling_Panels", p => new Vector3(X(p.x), p.y - 2.5f, Z(p.z)));
            Batch("Door_And_Elevator_Trim", p => p.z > 19 ? p + Vector3.back * 4 : p);
            Batch("Partition_Frames", p => new Vector3(X(p.x), p.y, p.z));
            Batch("Partition_Glass", p => new Vector3(X(p.x), p.y, p.z));
            Batch("West_Opaque_Wall", p => new Vector3(X(p.x), p.y > 6 ? p.y - 2.5f : p.y, p.z));
            foreach (var box in Find("Lobby_Staff_Checkpoint").GetComponentsInChildren<BoxCollider>())
            {
                if (box.name.StartsWith("Gate_", StringComparison.Ordinal)) continue;
                var b = box.bounds; float minX = X(b.min.x), maxX = X(b.max.x);
                float maxY = b.max.y > 6 ? b.max.y - 2.5f : b.max.y;
                box.center = box.transform.InverseTransformPoint(new Vector3((minX + maxX) / 2, (b.min.y + maxY) / 2, b.center.z));
                var local = box.transform.InverseTransformVector(new Vector3(maxX - minX, maxY - b.min.y, b.size.z));
                box.size = new Vector3(Mathf.Abs(local.x), Mathf.Abs(local.y), Mathf.Abs(local.z));
            }
            foreach (var t in Children("Lobby_Facility_Style"))
            {
                var p = t.position; var size = t.localScale;
                if (t.name.StartsWith("Rear_Side_", StringComparison.Ordinal))
                {
                    float lo = Z(p.z - size.z / 2), hi = Z(p.z + size.z / 2); p.x -= Mathf.Sign(p.x); p.z = (lo + hi) / 2; size.z = hi - lo; Shape(t, p, size, .8f);
                }
                else if (t.name.StartsWith("Rear_Tile_", StringComparison.Ordinal) || t.name == "Rear_Dado_Cap")
                {
                    float lo = X(p.x - size.x / 2), hi = X(p.x + size.x / 2); p.x = (lo + hi) / 2; p.z -= 4; size.x = hi - lo; Shape(t, p, size, .8f);
                }
                else if (t.name == "Facility_Wall_Wear") t.position = new Vector3(p.x - Mathf.Sign(p.x), p.y, Z(p.z));
            }
        }

        private static void Furniture()
        {
            foreach (var t in Children("Lobby_Front_Waiting")) t.position += Vector3.right;
            var notice = GameObject.Find("Wall_Notice"); if (notice != null) notice.transform.position += Vector3.right;
            foreach (var t in Children("Entry_And_Security"))
                if (t.position.x < -6) t.position += Vector3.right;
            foreach (var t in Children("Lobby_Amenities"))
                if (t.name != "Lobby_Building_Directory") t.position += Vector3.right;
            foreach (var t in Children("Restrained_Use_Traces"))
            {
                var p = t.position;
                if (p.x < -10.8f) p.x += 1;
                else if (p.x > 10.8f) p.x -= 1;
                else if (p.x < -3 && p.z < 10) p.x += 1;
                p.z = Z(p.z); t.position = p;
            }
        }

        private static void Lighting()
        {
            foreach (string group in new[] { "10_Blockout_Lighting", "Accent_Lighting", "Lobby_Facility_Style", "Lobby_Open_Hall" })
                foreach (var t in Children(group))
                {
                    var p = t.position;
                    bool fixture = t.name.Contains("Fluorescent") || t.name.Contains("Sconce") || t.name.StartsWith("Reception_Spot_", StringComparison.Ordinal) || t.name.Contains("Light") || t.name.Contains("_Panel") || t.name == "Waiting_Overhead_Pool" || t.name == "Facility_Wall_Bounce";
                    if (!fixture || t.name == "Exterior_Dusk_Light") continue;
                    if (Mathf.Abs(p.x) > 6) p.x -= Mathf.Sign(p.x);
                    if (p.z > 19) p.z -= 4; else p.z = Z(p.z);
                    if (p.y > 5) p.y -= 2.5f;
                    if (t.GetComponent<Light>() != null && Mathf.Abs(p.z - 10) < .55f && p.y > 4.36f) p.y = 4.18f;
                    t.position = p;
                }
            foreach (var t in Children("Lobby_Downloaded_Details"))
            {
                if (!t.name.StartsWith("Fluorescent_Asset_", StringComparison.Ordinal)) continue;
                var b = LobbyDownloadedDetailsTools.BoundsOf(t.gameObject); var p = t.position;
                if (Mathf.Abs(b.center.x) > 6) p.x -= Mathf.Sign(b.center.x);
                p.z += b.center.z > 19 ? -4 : Z(b.center.z) - b.center.z;
                if (b.center.y > 5) p.y -= 2.5f;
                t.position = p;
                b = LobbyDownloadedDetailsTools.BoundsOf(t.gameObject);
                if (Find("03_Columns_And_Beams").GetComponentsInChildren<MeshRenderer>().Any(beam => beam.name.Contains("Beam") && beam.bounds.Intersects(b)) && b.max.y > 4.32f)
                    t.position += Vector3.up * (4.32f - b.max.y);
            }
            // Shorter distance to the same working surfaces requires less direct light.
            foreach (var light in Find("10_Blockout_Lighting").GetComponentsInChildren<Light>())
                if (light.type != LightType.Directional && light.transform.position.y > 4) light.intensity *= .6f;
            foreach (var light in UnityEngine.Object.FindObjectsByType<Light>())
                if (light.transform.position.y > 4 && (light.name == "Waiting_Overhead_Pool" || light.name.EndsWith("Reclaimed_Hall_Light", StringComparison.Ordinal))) light.intensity *= .4f;
            var wash = GameObject.Find("Reception_Front_Wash").GetComponent<Light>(); wash.intensity *= .6f;
        }

        private static void Shape(Transform t, Vector3 position, Vector3 size, float tile = 2)
        {
            t.position = position; t.localScale = size;
            var filter = t.GetComponent<MeshFilter>(); if (filter == null) return;
            var mesh = UnityEngine.Object.Instantiate(filter.sharedMesh); var uv = mesh.uv; var vertices = mesh.vertices; var normals = mesh.normals;
            for (int i = 0; i < uv.Length; i++) uv[i] = UV(t.TransformPoint(vertices[i]), t.TransformDirection(normals[i]), tile);
            mesh.uv = uv; mesh.RecalculateTangents(); Save(filter, mesh);
        }
        private static void Batch(string group, Func<Vector3, Vector3> map)
        {
            foreach (var filter in Find(group).GetComponentsInChildren<MeshFilter>())
            {
                var mesh = UnityEngine.Object.Instantiate(filter.sharedMesh); var vertices = mesh.vertices; var normals = mesh.normals; var uv = mesh.uv;
                for (int i = 0; i < vertices.Length; i++)
                {
                    var p = map(filter.transform.TransformPoint(vertices[i])); vertices[i] = filter.transform.InverseTransformPoint(p);
                    float tile = filter.name.Contains("Satin") || filter.name.Contains("Tiles") ? .8f : 2;
                    uv[i] = UV(p, filter.transform.TransformDirection(normals[i]), tile);
                }
                mesh.vertices = vertices; mesh.uv = uv; mesh.RecalculateBounds(); mesh.RecalculateTangents(); Save(filter, mesh);
            }
        }
        private static Vector2 UV(Vector3 p, Vector3 n, float tile) => Mathf.Abs(n.y) > .5f ? new Vector2(p.x, p.z) / tile : Mathf.Abs(n.x) > .5f ? new Vector2(p.z, p.y) / tile : new Vector2(p.x, p.y) / tile;
        private static void Save(MeshFilter filter, Mesh mesh)
        {
            mesh.name = filter.sharedMesh.name + "_20x18";
            AssetDatabase.CreateAsset(mesh, Output + "/Meshes/" + meshId++ + "_" + filter.name + ".asset"); filter.sharedMesh = mesh;
        }
    }
}
