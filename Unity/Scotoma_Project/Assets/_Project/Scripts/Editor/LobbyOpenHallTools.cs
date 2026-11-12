using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Scotoma.EditorScripts
{
    /// <summary>Removes the interior room blocks, returning their footprint to the main hall.</summary>
    public static class LobbyOpenHallTools
    {
        private const string Output = "Assets/_Project/Materials/EntranceLobby/OpenHall";
        private static Transform root;

        [MenuItem("Scotoma/Map/Clear Interior Lobby Rooms")]
        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != EntranceLobbyBuilder.ScenePath || scene.isDirty)
                throw new InvalidOperationException("Open the saved lobby in Edit mode.");
            if (GameObject.Find("Lobby_Side_Rooms_Finish") == null || GameObject.Find("01_Shell_26x30m") == null || AssetDatabase.IsValidFolder(Output))
                throw new InvalidOperationException("Expected the 26m lobby with its original interior rooms; this revision runs once.");
            var batches = GameObject.Find("Door_And_Elevator_Trim").GetComponentsInChildren<MeshFilter>();
            if (batches.Any(f => f.sharedMesh.vertexCount % 24 != 0))
                throw new InvalidOperationException("Unexpected door-trim batch layout.");

            LobbyAssetMaterials.Folder(Output + "/Meshes");
            foreach (var sceneRoot in scene.GetRootGameObjects()) Undo.RegisterFullObjectHierarchyUndo(sceneRoot, "Clear lobby rooms");
            root = new GameObject("Lobby_Open_Hall").transform;
            Undo.RegisterCreatedObjectUndo(root.gameObject, "Clear lobby rooms");
            Remove("06_Side_Rooms"); Remove("08_Security_Passage"); Remove("Lobby_Side_Rooms_Finish");
            foreach (Transform t in Children("Rooms_And_Elevators"))
                if (!(t.position.z > 29.3f && Mathf.Abs(t.position.x) < 4.5f)) Remove(t.gameObject);
            foreach (Transform t in Children("Entry_And_Security"))
                if (t.name.StartsWith("Security_CCTV", StringComparison.Ordinal) || t.name == "Card_Reader_Placeholder" || t.name == "SERVICE ACCESS_Plate")
                    Remove(t.gameObject);
            foreach (Transform t in Children("10_Blockout_Lighting"))
                if (new[] { "Management_", "Restroom_", "Security_", "Transition_" }.Any(prefix => t.name.StartsWith(prefix, StringComparison.Ordinal)))
                    Remove(t.gameObject);
            foreach (Transform t in Children("Additional_Documents"))
                if (t.position.z > 23 && t.position.y > .5f) Remove(t.gameObject);
            foreach (Transform t in Children("Architecture_Trim"))
            {
                if (t.name == "Low_Room_Coping" || t.name.StartsWith("East_Baseboard_", StringComparison.Ordinal)) Remove(t.gameObject);
                else if (t.name == "Floor_Border_Long")
                {
                    var p = t.position; p.z = 15; t.position = p; t.localScale = new Vector3(.22f, .008f, 28);
                }
                else if (t.name == "Floor_Border_Cross" && t.position.z > 20)
                {
                    var p = t.position; p.z = 29; t.position = p; t.localScale = new Vector3(23.58f, .008f, .22f);
                }
            }
            foreach (var batch in batches) RemoveRoomJambs(batch);
            foreach (Transform t in Children("01_Shell_26x30m"))
                if (t.name.StartsWith("East_Outer_Wall", StringComparison.Ordinal)) Remove(t.gameObject);
            Box("East_Outer_Wall_Continuous", new Vector3(13.15f, 3.75f, 15), new Vector3(.3f, 7.5f, 30), LobbyAssetMaterials.Get("Plaster"), true, 2);
            Box("East_Baseboard_Continuous", new Vector3(12.96f, .12f, 15), new Vector3(.07f, .24f, 29.8f), LobbyAssetMaterials.Get("DarkPaint"));
            HallLights();
            Physics.SyncTransforms();
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            LobbyDecorationTools.BakeReflection();
            Selection.activeGameObject = GameObject.Find("Lobby_Explorer");
            Debug.Log("SCOTOMA: interior office, restroom, security and transition removed; the 26x30m hall is open.");
        }

        private static Transform[] Children(string name) => GameObject.Find(name).transform.Cast<Transform>().ToArray();
        private static void Remove(string name) => Remove(GameObject.Find(name));
        private static void Remove(GameObject obj) { if (obj != null) Undo.DestroyObjectImmediate(obj); }

        private static void RemoveRoomJambs(MeshFilter filter)
        {
            var source = filter.sharedMesh; var vertices = source.vertices; var normals = source.normals; var uv = source.uv;
            var positions = new List<Vector3>(); var normalList = new List<Vector3>(); var uvList = new List<Vector2>();
            var mapping = Enumerable.Repeat(-1, vertices.Length).ToArray();
            for (int start = 0; start < vertices.Length; start += 24)
            {
                var bounds = new Bounds(vertices[start], Vector3.zero);
                for (int i = 1; i < 24; i++) bounds.Encapsulate(vertices[start + i]);
                if (bounds.center.z > 15 && bounds.center.z < 29) continue;
                for (int i = 0; i < 24; i++)
                {
                    int old = start + i; mapping[old] = positions.Count;
                    positions.Add(vertices[old]); normalList.Add(normals[old]); uvList.Add(uv[old]);
                }
            }
            if (positions.Count == vertices.Length) return;
            var indices = new List<int>(); var original = source.triangles;
            for (int i = 0; i < original.Length; i += 3)
                if (mapping[original[i]] >= 0)
                    indices.AddRange(new[] { mapping[original[i]], mapping[original[i + 1]], mapping[original[i + 2]] });
            var mesh = new Mesh { name = source.name + "_OpenHall" };
            mesh.SetVertices(positions); mesh.SetNormals(normalList); mesh.SetUVs(0, uvList); mesh.SetTriangles(indices, 0);
            mesh.RecalculateBounds(); mesh.RecalculateTangents();
            AssetDatabase.CreateAsset(mesh, Output + "/Meshes/" + mesh.name + ".asset"); filter.sharedMesh = mesh;
        }

        private static void Box(string name, Vector3 position, Vector3 size, Material material, bool collision = false, float tileMeters = 0)
        {
            var obj = GameObject.CreatePrimitive(PrimitiveType.Cube); obj.name = name; obj.transform.SetParent(root, false);
            obj.transform.position = position; obj.transform.localScale = size; obj.GetComponent<MeshRenderer>().sharedMaterial = material;
            if (!collision) UnityEngine.Object.DestroyImmediate(obj.GetComponent<Collider>());
            if (tileMeters <= 0) return;
            var filter = obj.GetComponent<MeshFilter>(); var mesh = UnityEngine.Object.Instantiate(filter.sharedMesh);
            var vertices = mesh.vertices; var normals = mesh.normals; var uv = mesh.uv;
            for (int i = 0; i < uv.Length; i++)
            {
                var p = Vector3.Scale(vertices[i], size) / tileMeters; var n = normals[i];
                uv[i] = Mathf.Abs(n.y) > .5f ? new Vector2(p.x, p.z) : Mathf.Abs(n.x) > .5f ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y);
            }
            mesh.uv = uv; mesh.name = name; mesh.RecalculateTangents();
            AssetDatabase.CreateAsset(mesh, Output + "/Meshes/" + name + ".asset"); filter.sharedMesh = mesh;
        }

        private static void HallLights()
        {
            var panelMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/EntranceLobby/M_Lobby_LightPanel.mat");
            if (panelMaterial == null) panelMaterial = GameObject.Find("Lobby_Fill_-7_25_Panel").GetComponent<MeshRenderer>().sharedMaterial;
            foreach (float x in new[] { -9f, 9f })
            {
                var light = new GameObject(x < 0 ? "West_Reclaimed_Hall_Light" : "East_Reclaimed_Hall_Light").AddComponent<Light>();
                light.transform.SetParent(root, false); light.transform.position = new Vector3(x, 5.8f, 23);
                light.type = LightType.Point; light.range = 13; light.intensity = 1.5f; light.color = new Color(.76f, .84f, .83f); light.shadows = LightShadows.None;
                Box(light.name + "_Panel", new Vector3(x, 7.43f, 23), new Vector3(1.6f, .08f, .65f), panelMaterial);
                root.GetChild(root.childCount - 1).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
        }
    }
}
