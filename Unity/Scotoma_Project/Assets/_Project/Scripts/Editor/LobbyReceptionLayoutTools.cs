using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Scotoma.EditorScripts
{
    /// <summary>Moves reception onto the front column line and builds a usable staff workspace.</summary>
    public static class LobbyReceptionLayoutTools
    {
        private const string Output = "Assets/_Project/Materials/EntranceLobby/ReceptionRefit";
        private static Transform root;
        private static int meshId;
        private static readonly Quaternion StaffFacing = Quaternion.Euler(0, 180, 0);

        [MenuItem("Scotoma/Map/Refit Lobby Reception Workspace")]
        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != EntranceLobbyBuilder.ScenePath || scene.isDirty)
                throw new InvalidOperationException("Open the saved lobby in Edit mode.");
            if (GameObject.Find("Lobby_Facility_Style") == null || AssetDatabase.IsValidFolder(Output) || Mathf.Abs(GameObject.Find("Reception_Counter_Top").transform.position.z - 15) > .01f)
                throw new InvalidOperationException("Expected the facility-style reception before refitting; this revision runs once.");
            foreach (var f in Find("Reception_Fittings").GetComponentsInChildren<MeshFilter>())
                if (f.sharedMesh.vertexCount % 24 != 0) throw new InvalidOperationException("Unexpected fitting batch.");
            var source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/PolyHaven/metal_office_desk/metal_office_desk_2k.fbx");
            if (source == null) throw new InvalidOperationException("Missing existing metal office desk asset.");

            LobbyAssetMaterials.Folder(Output + "/Meshes"); meshId = 0;
            foreach (var r in scene.GetRootGameObjects()) Undo.RegisterFullObjectHierarchyUndo(r, "Refit reception workspace");
            root = new GameObject("Lobby_Reception_Workspace").transform;
            Undo.RegisterCreatedObjectUndo(root.gameObject, "Refit reception workspace");
            Find("04_Reception_Placeholder").position = new Vector3(0, 0, 10);
            Set("Reception_Desk_Block", new Vector3(0, .5f, 9.5f), new Vector3(6, 1, .2f));
            Set("Reception_Counter_Top", new Vector3(0, 1.055f, 10), new Vector3(6.2f, .11f, 1.4f));
            Find("Reception_Backdrop").position = new Vector3(0, 1.8f, 15);
            Retile(Find("Reception_Desk_Block").GetComponent<MeshFilter>(), .7f);
            Retile(Find("Reception_Counter_Top").GetComponent<MeshFilter>(), .7f);
            var panelMaterial = Find("Reception_Desk_Block").GetComponent<MeshRenderer>().sharedMaterial;
            foreach (float x in new[] { -2.9f, 2.9f })
            {
                var panel = GameObject.CreatePrimitive(PrimitiveType.Cube); panel.name = "Reception_End_Panel";
                panel.transform.SetParent(root, false); panel.transform.position = new Vector3(x, .5f, 10);
                panel.transform.localScale = new Vector3(.2f, 1, 1.4f); panel.GetComponent<MeshRenderer>().sharedMaterial = panelMaterial;
            }
            Details(); Fittings(); Documents();
            foreach (float x in new[] { -1.55f, 1.55f }) Desk(source, x);
            foreach (Transform t in Find("Lobby_Second_Pass"))
                if (t.name == "Back_Counter_Cabinet_Collision") t.position = new Vector3(t.position.x, t.position.y, 14.25f);
            Lighting();
            Physics.SyncTransforms(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            LobbyDecorationTools.BakeReflection(); Selection.activeGameObject = Find("04_Reception_Placeholder").gameObject;
            Debug.Log("SCOTOMA: reception aligned to front columns at Z10; two drawer desks, staff-facing enlarged terminals and clear rear passage.");
        }

        private static Transform Find(string name) => GameObject.Find(name).transform;
        private static void Set(string name, Vector3 position, Vector3 scale) { var t = Find(name); t.position = position; t.localScale = scale; }
        private static Vector3 Repose(Vector3 p, Vector3 oldAnchor, Vector3 newAnchor, float scale) => newAnchor + StaffFacing * ((p - oldAnchor) * scale);

        private static void Details()
        {
            foreach (Transform t in Find("Reception_Detail").Cast<Transform>().ToArray())
            {
                if (t.name.StartsWith("Counter_", StringComparison.Ordinal)) t.position += Vector3.back * 4.1f;
                else if (t.name.StartsWith("Terminal_", StringComparison.Ordinal) || t.name == "Text_OFFLINE")
                {
                    float side = Mathf.Sign(t.position.x);
                    t.position = Repose(t.position, new Vector3(side * 1.92f, 1.115f, 14.8f), new Vector3(side * 1.55f, .76f, 10.95f), 1.3f);
                    t.rotation = StaffFacing * t.rotation; t.localScale *= 1.3f;
                }
                else if (t.name == "Reception_Binder")
                {
                    float side = Mathf.Sign(t.position.x); t.localScale *= 1.25f; t.rotation = StaffFacing * t.rotation;
                    PlaceByBounds(t.gameObject, new Vector3(side < 0 ? -.92f : 2.25f, .768f, 10.98f));
                }
                else if (t.name == "Paper_Sheet")
                {
                    t.position = Repose(t.position, new Vector3(.06f, 1.115f, 14.1f), new Vector3(0, 1.115f, 10), 1.25f);
                    t.rotation = StaffFacing * t.rotation; t.localScale *= 1.25f;
                }
                else t.position += Vector3.back * 3;
            }
        }

        private static void Fittings()
        {
            foreach (var filter in Find("Reception_Fittings").GetComponentsInChildren<MeshFilter>())
            {
                var mesh = UnityEngine.Object.Instantiate(filter.sharedMesh); var vertices = mesh.vertices; var normals = mesh.normals;
                for (int start = 0; start < vertices.Length; start += 24)
                {
                    var bounds = new Bounds(vertices[start], Vector3.zero);
                    for (int i = 1; i < 24; i++) bounds.Encapsulate(vertices[start + i]);
                    bool cabinet = bounds.center.y < 1;
                    bool tray = bounds.center.x < -2.35f && bounds.center.z > 15;
                    float side = Mathf.Sign(bounds.center.x);
                    var oldAnchor = tray ? new Vector3(-2.55f, 1.115f, 15.3f) : new Vector3(side * 1.92f, 1.115f, 14.35f);
                    var newAnchor = tray ? new Vector3(-2.28f, .78f, 10.9f) : new Vector3(side * 1.55f, .76f, 11.38f);
                    for (int i = start; i < start + 24; i++)
                    {
                        if (cabinet) vertices[i] += Vector3.back * 2.85f;
                        else { vertices[i] = Repose(vertices[i], oldAnchor, newAnchor, 1.25f); normals[i] = StaffFacing * normals[i]; }
                    }
                }
                mesh.vertices = vertices; mesh.normals = normals; mesh.RecalculateBounds(); mesh.RecalculateTangents(); SaveMesh(filter, mesh);
            }
        }

        private static void Documents()
        {
            foreach (Transform t in Find("Additional_Documents"))
            {
                t.position = t.position.x < 0
                    ? Repose(t.position, new Vector3(-2.55f, 1.115f, 15.3f), new Vector3(-2.28f, .78f, 10.9f), 1.25f)
                    : new Vector3(2.22f, .768f, 11.36f);
                t.rotation = StaffFacing * t.rotation; t.localScale *= 1.25f;
            }
        }

        private static void Desk(GameObject source, float x)
        {
            var wrapper = new GameObject(x < 0 ? "Reception_Staff_Desk_Left" : "Reception_Staff_Desk_Right");
            wrapper.transform.SetParent(root, false); PrefabUtility.InstantiatePrefab(source, wrapper.transform);
            var bounds = BoundsOf(wrapper); wrapper.transform.localScale = Vector3.one * (.76f / bounds.size.y);
            PlaceByBounds(wrapper, new Vector3(x, 0, 11.1f)); bounds = BoundsOf(wrapper);
            var collision = wrapper.AddComponent<BoxCollider>(); collision.center = wrapper.transform.InverseTransformPoint(bounds.center);
            collision.size = bounds.size / wrapper.transform.lossyScale.x;
        }

        private static Bounds BoundsOf(GameObject obj)
        {
            var rs = obj.GetComponentsInChildren<Renderer>(); var bounds = rs[0].bounds;
            foreach (var r in rs) bounds.Encapsulate(r.bounds); return bounds;
        }
        private static void PlaceByBounds(GameObject obj, Vector3 floorCenter)
        {
            var b = BoundsOf(obj); obj.transform.position += floorCenter - new Vector3(b.center.x, b.min.y, b.center.z);
        }

        private static void Lighting()
        {
            Find("Reception_Light").position = new Vector3(0, 7.15f, 10);
            Find("Reception_Light_Panel").position = new Vector3(0, 7.31f, 10);
            foreach (Transform t in Find("Lobby_Facility_Style"))
                if (t.name == "Fluorescent_Fixture_Housing" && Mathf.Abs(t.position.x) < .01f && Mathf.Abs(t.position.z - 14) < .01f)
                    t.position += Vector3.back * 4;
            var back = Find("Reception_Backdrop_Wash"); back.position += Vector3.back * 3; back.LookAt(new Vector3(0, 1.7f, 15));
            var front = Find("Reception_Front_Wash"); front.position += Vector3.back * 4.1f; front.LookAt(new Vector3(0, .7f, 9.5f));
            Find("Reception_Spot_Housing").position += Vector3.back * 4.1f;
            Find("Reception_Spot_Lens").position += Vector3.back * 4.1f;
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
            mesh.name = filter.sharedMesh.name + "_StaffLayout";
            AssetDatabase.CreateAsset(mesh, Output + "/Meshes/" + meshId++ + "_" + mesh.name + ".asset"); filter.sharedMesh = mesh;
        }
    }
}
