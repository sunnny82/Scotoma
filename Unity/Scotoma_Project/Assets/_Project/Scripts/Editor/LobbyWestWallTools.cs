using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Scotoma.EditorScripts
{
    /// <summary>Replaces the west checkpoint with an opaque wall while retaining east access.</summary>
    public static class LobbyWestWallTools
    {
        private const string Output = "Assets/_Project/Materials/EntranceLobby/StaffGate/WestWall";

        [MenuItem("Scotoma/Map/Close West Checkpoint With Wall")]
        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != EntranceLobbyBuilder.ScenePath || scene.isDirty)
                throw new InvalidOperationException("Open the saved Entrance_Lobby in Edit mode.");
            var checkpoint = GameObject.Find("Lobby_Staff_Checkpoint");
            var oldWest = checkpoint == null ? null : checkpoint.transform.Find("West_Staff_Gate");
            if (oldWest == null || !oldWest.gameObject.activeSelf || checkpoint.transform.Find("West_Opaque_Wall") != null || AssetDatabase.IsValidFolder(Output))
                throw new InvalidOperationException("Expected the two-gate lobby; this conversion runs once.");
            var beam = GameObject.Find("Cross_Beam_10").GetComponent<MeshRenderer>().bounds;
            float height = beam.min.y;
            const float minX = -11, maxX = -4.45f, z = 10, depth = .24f;
            float width = maxX - minX, x = (minX + maxX) / 2;
            var plaster = Finish("Plaster"); var tiles = Finish("Wainscot"); var steel = Finish("Steel");
            if (height < 6 || height > 7.5f || plaster == null || tiles == null || steel == null)
                throw new InvalidOperationException("Unexpected beam or missing lobby finishes.");
            File.Copy(scene.path, "Temp/Lobby_Before_West_Opaque_Wall.unity", true);
            foreach (var obj in scene.GetRootGameObjects()) Undo.RegisterFullObjectHierarchyUndo(obj, "Close west checkpoint with wall");
            LobbyAssetMaterials.Folder(Output);
            oldWest.gameObject.SetActive(false);
            var root = new GameObject("West_Opaque_Wall").transform; root.SetParent(checkpoint.transform, false);
            Undo.RegisterCreatedObjectUndo(root.gameObject, "Create opaque west wall");
            var collision = root.gameObject.AddComponent<BoxCollider>();
            collision.center = new Vector3(x, height / 2, z); collision.size = new Vector3(width, height, depth);

            Box("Plaster", new Vector3(x, height / 2, z), new Vector3(width, height, depth), plaster);
            foreach (float side in new[] { -1f, 1f })
            {
                Box("Tiles", new Vector3(x, .76f, z + side * .135f), new Vector3(width, .96f, .024f), tiles);
                Box("Steel", new Vector3(x, 1.27f, z + side * .155f), new Vector3(width, .04f, .07f), steel);
                Box("Steel", new Vector3(x, .12f, z + side * .155f), new Vector3(width, .24f, .07f), steel);
            }
            Combine(root, "Plaster", plaster, 2);
            Combine(root, "Tiles", tiles, .8f);
            Combine(root, "Steel", steel, .7f);

            foreach (var obj in scene.GetRootGameObjects())
                foreach (var t in obj.GetComponentsInChildren<Transform>())
                {
                    if (t.position.x >= -4.45f || Mathf.Abs(t.position.z - 10) > .02f) continue;
                    if (t.name == "Wall_Sconce_Housing" || t.name == "Wall_Sconce_Diffuser" || t.name == "Waiting_Wall_Light")
                        t.position += Vector3.back * 1.2f;
                    else if (t.name == "Waiting_Overhead_Pool") t.position += Vector3.back * 1.5f;
                }
            var decor = GameObject.Find("Lobby_Downloaded_Details").transform;
            foreach (Transform fixture in decor)
            {
                if (!fixture.name.StartsWith("Fluorescent_Asset_", StringComparison.Ordinal)) continue;
                var b = LobbyDownloadedDetailsTools.BoundsOf(fixture.gameObject);
                if (b.center.x >= -4.45f || Mathf.Abs(b.center.z - 10) > .3f) continue;
                fixture.position += Vector3.back * 1.5f + Vector3.up * (7.46f - b.max.y);
            }
            AssetDatabase.SaveAssets(); Physics.SyncTransforms(); EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save west wall.");
            LobbyDecorationTools.BakeReflection(); Selection.activeGameObject = root.gameObject;
            Debug.Log("SCOTOMA: east gate retained; west wall sealed to beam with matching finishes and relocated waiting lights.");

            void Box(string name, Vector3 center, Vector3 size, Material material)
            {
                var obj = GameObject.CreatePrimitive(PrimitiveType.Cube); obj.name = name; obj.transform.SetParent(root, false);
                obj.transform.position = center; obj.transform.localScale = size; obj.GetComponent<MeshRenderer>().sharedMaterial = material;
                obj.isStatic = true; UnityEngine.Object.DestroyImmediate(obj.GetComponent<Collider>());
            }
        }

        private static Material Finish(string role) => AssetDatabase.LoadAssetAtPath<Material>(
            "Assets/_Project/Materials/EntranceLobby/FacilityStyle/M_Lobby_Facility_" + role + ".mat");

        private static void Combine(Transform root, string role, Material material, float tileMeters)
        {
            var sources = root.GetComponentsInChildren<MeshFilter>().Where(f => f.name == role).ToArray();
            var mesh = new Mesh { name = "West_Wall_" + role };
            mesh.CombineMeshes(sources.Select(f => new CombineInstance { mesh = f.sharedMesh, transform = f.transform.localToWorldMatrix }).ToArray(), true, true);
            var vertices = mesh.vertices; var normals = mesh.normals; var uv = mesh.uv;
            for (int i = 0; i < uv.Length; i++)
            {
                var p = vertices[i] / tileMeters; var n = normals[i];
                uv[i] = Mathf.Abs(n.y) > .5f ? new Vector2(p.x, p.z) : Mathf.Abs(n.x) > .5f ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y);
            }
            mesh.uv = uv; mesh.RecalculateBounds(); mesh.RecalculateTangents();
            AssetDatabase.CreateAsset(mesh, Output + "/" + mesh.name + ".asset");
            foreach (var f in sources) UnityEngine.Object.DestroyImmediate(f.gameObject);
            var obj = new GameObject(mesh.name); obj.transform.SetParent(root, false);
            obj.AddComponent<MeshFilter>().sharedMesh = mesh; obj.AddComponent<MeshRenderer>().sharedMaterial = material; obj.isStatic = true;
        }
    }
}
