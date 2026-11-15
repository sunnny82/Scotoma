using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Scotoma.EditorScripts
{
    /// <summary>Combines the existing reception counter and the two metal desks' drawers.</summary>
    public static class LobbyReceptionDrawerTools
    {
        [MenuItem("Scotoma/Map/Integrate Reception Drawers")]
        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != EntranceLobbyBuilder.ScenePath)
                throw new InvalidOperationException("Open Entrance_Lobby in Edit mode.");
            if (GameObject.Find("Reception") != null)
                throw new InvalidOperationException("Reception already exists; inspect the current layout before editing.");

            var top = Find("Reception_Counter_Top");
            var desks = new[] { Find("Reception_Staff_Desk_Left"), Find("Reception_Staff_Desk_Right") };
            foreach (var desk in desks)
                if (desk.GetComponentsInChildren<Renderer>().Count(r => r.name.StartsWith("metal_office_desk_drawer_", StringComparison.Ordinal)) != 6)
                    throw new InvalidOperationException("Expected six separate drawers per desk.");
            System.IO.File.Copy(scene.path, "Temp/ReceptionMerge_DiskBefore.unity", true);
            EditorSceneManager.SaveScene(scene, "Temp/ReceptionMerge_LiveBefore.unity", true);
            Undo.IncrementCurrentGroup();
            int undo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Integrate reception and drawers");
            foreach (var root in scene.GetRootGameObjects()) Undo.RegisterFullObjectHierarchyUndo(root, "Integrate reception and drawers");

            float targetZ = (desks[0].position.z + desks[1].position.z) * .5f;
            float dz = targetZ - top.position.z;
            var reception = new GameObject("Reception").transform;
            Undo.RegisterCreatedObjectUndo(reception.gameObject, "Integrate reception and drawers");
            reception.position = new Vector3(0, 0, targetZ);
            reception.SetParent(Find("Lobby_Reception_Workspace"), true);
            Move(Find("Reception_Desk_Block"), dz, reception);
            Move(top, dz, reception);
            foreach (var panel in Find("Lobby_Reception_Workspace").Cast<Transform>().Where(t => t.name == "Reception_End_Panel").ToArray())
                Move(panel, dz, reception);
            var detail = Find("Reception_Detail");
            foreach (var trim in detail.Cast<Transform>().Where(t => t.name.StartsWith("Counter_", StringComparison.Ordinal)).ToArray())
                Move(trim, dz, reception);

            float tabletop = top.GetComponent<Renderer>().bounds.max.y;
            var props = new GameObject("Reception_Tabletop_Props").transform;
            Undo.RegisterCreatedObjectUndo(props.gameObject, "Integrate reception and drawers");
            props.SetParent(reception, false);
            foreach (var t in Find("Lobby_Downloaded_Details").Cast<Transform>().ToArray())
            {
                bool tabletopProp = t.name.StartsWith("Reception_Computer_", StringComparison.Ordinal)
                    || t.name == "Reception_Notepads" || t.name == "Reception_Pencil_Cup"
                    || t.name.StartsWith("Reception_Cup_", StringComparison.Ordinal) || t.name == "Reception_Desk_Pen";
                if (!tabletopProp || !t.gameObject.activeInHierarchy) continue;
                bool publicNotes = t.name == "Reception_Notepads" && BoundsOf(t.gameObject).min.y > 1;
                t.position += publicNotes ? Vector3.forward * dz : Vector3.up * (tabletop + .005f - .768f);
                t.SetParent(props, true);
            }
            foreach (var binder in detail.Cast<Transform>().Where(t => t.name == "Reception_Binder" && t.gameObject.activeInHierarchy).ToArray())
            {
                binder.position += Vector3.up * (tabletop + .005f - .768f);
                binder.SetParent(props, true);
            }

            var paint = Find("Reception_Desk_Block").GetComponent<Renderer>().sharedMaterial;
            var metal = reception.GetComponentsInChildren<Renderer>().First(r => r.name == "Counter_Shadowline").sharedMaterial;
            float frontZ = top.GetComponent<Renderer>().bounds.max.z - .035f;
            foreach (var desk in desks)
            {
                var drawers = desk.GetComponentsInChildren<Renderer>().Where(r => r.name.StartsWith("metal_office_desk_drawer_", StringComparison.Ordinal)).ToArray();
                var bounds = drawers[0].bounds;
                foreach (var drawer in drawers) bounds.Encapsulate(drawer.bounds);
                float stretch = .81f / bounds.size.y;
                float pivotY = desk.position.y;
                var scale = desk.localScale; scale.y *= stretch; desk.localScale = scale;
                var p = desk.position;
                p.y += .12f - (pivotY + (bounds.min.y - pivotY) * stretch);
                p.z += frontZ - bounds.max.z; desk.position = p;
                foreach (var renderer in desk.GetComponentsInChildren<Renderer>())
                    renderer.enabled = renderer.name.StartsWith("metal_office_desk_drawer_", StringComparison.Ordinal);
                foreach (var collision in desk.GetComponentsInChildren<Collider>()) collision.enabled = false;
                desk.SetParent(reception, true);

                foreach (var bank in drawers.GroupBy(r => r.bounds.center.x < desk.position.x))
                {
                    var b = bank.First().bounds;
                    foreach (var r in bank) b.Encapsulate(r.bounds);
                    float x = b.center.x, width = b.size.x + .06f;
                    float back = b.min.z - .035f, front = frontZ - .012f, depth = front - back;
                    var cabinet = new GameObject("Reception_Drawer_Carcass").transform;
                    Undo.RegisterCreatedObjectUndo(cabinet.gameObject, "Integrate reception and drawers");
                    cabinet.SetParent(reception, false);
                    foreach (float sign in new[] { -1f, 1f })
                        Box(cabinet, "Drawer_Side", new Vector3(x + sign * (width - .024f) * .5f, .55f, (back + front) * .5f), new Vector3(.024f, .90f, depth), paint);
                    Box(cabinet, "Drawer_Back", new Vector3(x, .55f, back), new Vector3(width - .048f, .9f, .025f), paint);
                    Box(cabinet, "Drawer_Base", new Vector3(x, .095f, (back + front) * .5f), new Vector3(width, .05f, depth), metal);
                    Box(cabinet, "Drawer_Header", new Vector3(x, .965f, (back + front) * .5f), new Vector3(width - .048f, .07f, depth), paint);
                    var collision = cabinet.gameObject.AddComponent<BoxCollider>();
                    collision.center = cabinet.InverseTransformPoint(new Vector3(x, .53f, (back + front) * .5f));
                    collision.size = new Vector3(width, .94f, depth);
                }
            }
            Physics.SyncTransforms();
            Undo.CollapseUndoOperations(undo);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save reception layout.");
            Selection.activeGameObject = reception.gameObject;
        }

        private static Transform Find(string name) => GameObject.Find(name)?.transform ?? throw new InvalidOperationException("Missing " + name);
        private static void Move(Transform t, float dz, Transform parent) { t.position += Vector3.forward * dz; t.SetParent(parent, true); }
        private static Bounds BoundsOf(GameObject obj) => LobbyDownloadedDetailsTools.BoundsOf(obj);

        private static void Box(Transform parent, string name, Vector3 position, Vector3 size, Material material)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            Undo.RegisterCreatedObjectUndo(box, "Integrate reception and drawers");
            box.transform.SetParent(parent, false);
            box.transform.position = position; box.transform.localScale = size;
            box.GetComponent<Renderer>().sharedMaterial = material;
            UnityEngine.Object.DestroyImmediate(box.GetComponent<Collider>());
        }
    }
}
