using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Scotoma.EditorScripts
{
    /// <summary>Aligns the reception backdrop to the front columns and extends the public entrance end.</summary>
    public static class LobbyReceptionFrontTools
    {
        public const string Output = "Assets/_Project/Materials/EntranceLobby/ReceptionFront";
        private static float distance;
        private static int meshId;
        private static Transform additions;
        private static Transform Find(string n) => GameObject.Find(n).transform;
        private static Transform[] Children(string n) => Find(n).Cast<Transform>().ToArray();
        private static Vector3 Offset => Vector3.back * distance;

        [MenuItem("Scotoma/Map/Align Reception Backdrop And Extend Entrance")]
        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != EntranceLobbyBuilder.ScenePath)
                throw new InvalidOperationException("Expected Entrance_Lobby in Edit mode.");
            if (AssetDatabase.IsValidFolder(Output) || Mathf.Abs(Find("Lobby_Floor").localScale.z - 18.6f) > .01f)
                throw new InvalidOperationException("Expected the 20x18m lobby; this layout revision runs once.");
            float columnZ = Children("03_Columns_And_Beams").Where(t => t.name.StartsWith("Column_", StringComparison.Ordinal)).Min(t => t.position.z);
            distance = Find("Reception_Backdrop").position.z - columnZ;
            if (distance < .1f || distance > 6) throw new InvalidOperationException("Unexpected backdrop offset.");
            foreach (string group in new[] { "Architectural_Finish", "Ceiling_Panels" })
                foreach (var f in Find(group).GetComponentsInChildren<MeshFilter>())
                    if (f.sharedMesh.vertexCount % 24 != 0) throw new InvalidOperationException("Unexpected finishing batch.");
            File.Copy(scene.path, "Temp/ReceptionFront_DiskBefore.unity", true);
            if (!EditorSceneManager.SaveScene(scene, "Temp/ReceptionFront_LiveBefore.unity", true)) throw new IOException("Could not preserve current scene.");
            foreach (var root in scene.GetRootGameObjects()) Undo.RegisterFullObjectHierarchyUndo(root, "Align backdrop and extend entrance");
            LobbyAssetMaterials.Folder(Output + "/Meshes"); meshId = 0;
            additions = new GameObject("Lobby_Reception_Front_Extension").transform;
            Undo.RegisterCreatedObjectUndo(additions.gameObject, "Extend reception gate returns");
            Envelope(); Reception(); PublicFurniture(); Lights(); SealReturns();
            Find("Lobby_Explorer").position += Offset;
            Find("01_Shell_20x18m").name = "01_Shell_20x22_2m";
            var probe = GameObject.Find("Lobby_Reflection").GetComponent<ReflectionProbe>();
            probe.transform.position = new Vector3(0, 2.3f, 9 - distance / 2); probe.size = new Vector3(20, 5.4f, 18 + distance);
            Physics.SyncTransforms(); AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Scene save failed.");
            LobbyDecorationTools.BakeReflection(); Selection.activeGameObject = GameObject.Find("Reception_Backdrop");
            Debug.Log("SCOTOMA: backdrop aligned to front columns; reception/public furniture moved forward and entrance extended by " + distance + "m; gate retained.");
        }

        private static void Envelope()
        {
            foreach (string name in new[] { "Lobby_Floor", "Roof_5m", "East_Outer_Wall_Continuous", "East_Baseboard_Continuous", "West_Wall_South", "West_Baseboard_South" })
            {
                var t = Find(name); var size = t.localScale; size.z += distance; Shape(t, t.position + Offset / 2, size, name == "Lobby_Floor" ? 1.2f : 2);
            }
            foreach (var t in Children("03_Columns_And_Beams"))
                if (t.name.StartsWith("Long_Beam", StringComparison.Ordinal)) { var size = t.localScale; size.z += distance; Shape(t, t.position + Offset / 2, size); }
            Find("02_Glass_Entrance").position += Offset;
            Find("09_Exterior_Context").position += Offset;
            Batch("Architectural_Finish", false);
            Batch("Ceiling_Panels", true);
            Batch("Door_And_Elevator_Trim", false, true);
        }

        private static void Reception()
        {
            foreach (string name in new[] { "04_Reception_Placeholder", "Reception_Detail", "Lobby_Reception_Workspace" }) Find(name).position += Offset;
            foreach (var t in Children("Lobby_Downloaded_Details"))
                if (t.name.StartsWith("Reception_", StringComparison.Ordinal)) t.position += Offset;
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == "Reception_Fittings" || t.name == "Additional_Documents" || t.name == "Back_Counter_Cabinet_Collision") t.position += Offset;
            Find("Reception_Backdrop_Wash").position += Offset;
        }

        private static void PublicFurniture()
        {
            Find("Lobby_Front_Waiting").position += Offset;
            Find("Waiting_Area").position += Offset;
            Find("Entry_And_Security").position += Offset;
            Find("Lobby_Building_Directory").position += Offset;
            Find("Lobby_Help_Point").position += Offset;
            foreach (var t in Children("Restrained_Use_Traces"))
                if (t.position.z < 9.3f && t.name != "Wall_Wear") t.position += Offset;
        }

        private static void Lights()
        {
            foreach (var t in Children("10_Blockout_Lighting"))
                if (t.name.StartsWith("Reception_", StringComparison.Ordinal) || (t.name.StartsWith("Lobby_Fill_", StringComparison.Ordinal) && t.position.z < 8)) t.position += Offset;
            foreach (var t in Children("Accent_Lighting"))
                if (t.name.StartsWith("Reception_", StringComparison.Ordinal) || (t.name == "Soft_Ambient_Dust" && t.position.z < 9)) t.position += Offset;
            foreach (var t in Children("Lobby_Facility_Style"))
                if ((t.name.Contains("Fluorescent") && (t.position.z < 8 || (t.position.z < 10.1f && t.position.x < -5) || (Mathf.Abs(t.position.x) < .1f && t.position.z < 11)))
                    || (t.name == "Waiting_Overhead_Pool" && t.position.x < 0)
                    || (t.name == "Facility_Wall_Bounce" && t.position.z < 8)) t.position += Offset;
            var beams = Find("03_Columns_And_Beams").GetComponentsInChildren<MeshRenderer>().Where(r => r.name.Contains("Beam")).ToArray();
            foreach (var t in Children("Lobby_Downloaded_Details"))
            {
                if (!t.name.StartsWith("Fluorescent_Asset_", StringComparison.Ordinal)) continue;
                var b = LobbyDownloadedDetailsTools.BoundsOf(t.gameObject);
                bool move = b.center.z < 8 || (Mathf.Abs(b.center.x) < .1f && b.center.z < 11) || (b.center.x < -5 && b.center.z < 9);
                if (!move) continue;
                t.position += Offset;
                b = LobbyDownloadedDetailsTools.BoundsOf(t.gameObject); t.position += Vector3.up * (4.96f - b.max.y);
                b = LobbyDownloadedDetailsTools.BoundsOf(t.gameObject);
                if (beams.Any(beam => beam.bounds.Intersects(b))) t.position += Vector3.up * (4.32f - b.max.y);
            }
        }

        private static void SealReturns()
        {
            var steel = Find("Partition_Frames").GetComponentInChildren<MeshRenderer>().sharedMaterial;
            var glass = Find("Partition_Glass").GetComponentInChildren<MeshRenderer>().sharedMaterial;
            foreach (float side in new[] { -1f, 1f })
            {
                var collision = new GameObject(side < 0 ? "Backdrop_West_Return_Collision" : "Backdrop_East_Return_Collision"); collision.transform.SetParent(additions, false);
                collision.transform.position = new Vector3(side * 2.8f, .63f, 9.84f); collision.AddComponent<BoxCollider>().size = new Vector3(.64f, 1.26f, .46f);
                foreach (float x in new[] { 2.5f, 3.1f }) Box("Backdrop_Return_Post", new Vector3(side * x, .63f, 9.67f), new Vector3(.04f, 1.26f, .06f), steel);
                Box("Backdrop_Return_Top", new Vector3(side * 2.8f, 1.245f, 9.67f), new Vector3(.54f, .045f, .06f), steel);
                Box("Backdrop_Return_Glass", new Vector3(side * 2.8f, .695f, 9.67f), new Vector3(.56f, 1.03f, .018f), glass);
                Box("Backdrop_Return_Bridge", new Vector3(side * 3.1f, 1.245f, 9.64375f), new Vector3(.06f, .045f, .1125f), steel);
                Box("Backdrop_Return_Side_Top", new Vector3(side * 2.5f, 1.245f, 9.845f), new Vector3(.06f, .045f, .41f), steel);
                Box("Backdrop_Return_Side_Glass", new Vector3(side * 2.5f, .695f, 9.86f), new Vector3(.018f, 1.03f, .34f), glass);
            }
        }

        public static void FinishEntranceTrim()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().path != EntranceLobbyBuilder.ScenePath) throw new InvalidOperationException("Expected lobby Edit mode.");
            if (Find("Door_And_Elevator_Trim").GetComponentsInChildren<MeshFilter>().All(f => f.sharedMesh.name.EndsWith("_FrontExtension", StringComparison.Ordinal))) return;
            distance = 4.2f; Batch("Door_And_Elevator_Trim", false, true);
            foreach (var t in Children("Lobby_Reception_Front_Extension"))
            {
                var p = t.position; var size = t.localScale;
                if (t.name == "Backdrop_Return_Top") size.x = .54f;
                else if (t.name == "Backdrop_Return_Bridge") { p.z = 9.64375f; size.z = .1125f; }
                else if (t.name == "Backdrop_Return_Side_Top") { p.z = 9.845f; size.z = .41f; }
                else continue;
                t.position = p; t.localScale = size;
            }
            AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene()); EditorSceneManager.SaveScene(SceneManager.GetActiveScene()); LobbyDecorationTools.BakeReflection();
        }
        private static void Box(string name, Vector3 p, Vector3 size, Material material)
        {
            var obj = GameObject.CreatePrimitive(PrimitiveType.Cube); obj.name = name; obj.transform.SetParent(additions, false);
            obj.transform.position = p; obj.transform.localScale = size; obj.GetComponent<MeshRenderer>().sharedMaterial = material;
            UnityEngine.Object.DestroyImmediate(obj.GetComponent<Collider>()); obj.isStatic = true;
        }
        private static void Shape(Transform t, Vector3 p, Vector3 size, float tile = 2)
        {
            t.position = p; t.localScale = size;
            var filter = t.GetComponent<MeshFilter>(); var mesh = UnityEngine.Object.Instantiate(filter.sharedMesh); var vertices = mesh.vertices; var normals = mesh.normals; var uv = mesh.uv;
            for (int i = 0; i < uv.Length; i++) uv[i] = UV(t.TransformPoint(vertices[i]), t.TransformDirection(normals[i]), tile);
            mesh.uv = uv; mesh.RecalculateTangents(); Save(filter, mesh);
        }
        private static void Batch(string group, bool ceiling, bool doorTrim = false)
        {
            foreach (var filter in Find(group).GetComponentsInChildren<MeshFilter>())
            {
                var mesh = UnityEngine.Object.Instantiate(filter.sharedMesh); var vertices = mesh.vertices; var normals = mesh.normals; var uv = mesh.uv;
                for (int start = 0; start < vertices.Length; start += 24)
                {
                    var b = new Bounds(filter.transform.TransformPoint(vertices[start]), Vector3.zero);
                    for (int i = 1; i < 24; i++) b.Encapsulate(filter.transform.TransformPoint(vertices[start + i]));
                    bool extend = !ceiling && Mathf.Abs(b.center.x) > 9.5f && b.min.z < 2 && b.size.z > 2;
                    for (int i = start; i < start + 24; i++)
                    {
                        var p = filter.transform.TransformPoint(vertices[i]);
                        if (doorTrim && b.center.z < 1) p.z -= distance;
                        else if (ceiling && p.z < 10) p.z -= distance * (1 - p.z / 10);
                        else if (extend) p.z = Mathf.Lerp(b.min.z - distance, b.max.z, Mathf.InverseLerp(b.min.z, b.max.z, p.z));
                        vertices[i] = filter.transform.InverseTransformPoint(p);
                        float tile = filter.name.Contains("Satin") ? .8f : 2; uv[i] = UV(p, filter.transform.TransformDirection(normals[i]), tile);
                    }
                }
                mesh.vertices = vertices; mesh.uv = uv; mesh.RecalculateBounds(); mesh.RecalculateTangents(); Save(filter, mesh);
            }
        }
        private static Vector2 UV(Vector3 p, Vector3 n, float tile) => Mathf.Abs(n.y) > .5f ? new Vector2(p.x, p.z) / tile : Mathf.Abs(n.x) > .5f ? new Vector2(p.z, p.y) / tile : new Vector2(p.x, p.y) / tile;
        private static void Save(MeshFilter filter, Mesh mesh)
        {
            mesh.name = filter.sharedMesh.name + "_FrontExtension"; AssetDatabase.CreateAsset(mesh, Output + "/Meshes/" + meshId++ + "_" + filter.name + ".asset"); filter.sharedMesh = mesh;
        }
    }
}
