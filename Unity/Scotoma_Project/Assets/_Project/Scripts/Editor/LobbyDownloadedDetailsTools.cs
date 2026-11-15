using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Scotoma.EditorScripts
{
    /// <summary>One-time visual replacement; the counter, shell, lighting and explorer remain intact.</summary>
    public static class LobbyDownloadedDetailsTools
    {
        private static Transform root;

        [MenuItem("Scotoma/Map/Apply Downloaded Lobby Details")]
        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != EntranceLobbyBuilder.ScenePath || scene.isDirty)
                throw new InvalidOperationException("Open the saved Entrance_Lobby in Edit mode.");
            if (GameObject.Find("Lobby_Downloaded_Details") != null) throw new InvalidOperationException("Already applied; edit the existing details.");
            foreach (string path in new[] { LobbyDownloadedAssets.Computer, LobbyDownloadedAssets.Cabinet, LobbyDownloadedAssets.Lamp,
                         LobbyDownloadedAssets.Notepads, LobbyDownloadedAssets.Stationery, LobbyDownloadedAssets.Elevator })
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) throw new InvalidOperationException("Prepare downloads first: " + path);

            System.IO.File.Copy(scene.path, "Temp/Lobby_Before_Downloaded_Details.unity", true);
            foreach (var obj in scene.GetRootGameObjects()) Undo.RegisterFullObjectHierarchyUndo(obj, "Replace lobby placeholder props");
            root = new GameObject("Lobby_Downloaded_Details").transform; Undo.RegisterCreatedObjectUndo(root.gameObject, "Add downloaded details");
            ComputersAndStorage(); Documents(); Lamps(); Elevators(); Finish();
            Physics.SyncTransforms(); EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save lobby details.");
            LobbyDecorationTools.BakeReflection(); Selection.activeGameObject = root.gameObject;
            Debug.Log("SCOTOMA: downloaded computers, cabinets, stationery, notepads, fluorescent housings and elevator exteriors applied.");
        }

        private static void ComputersAndStorage()
        {
            var detail = GameObject.Find("Reception_Detail").transform;
            foreach (Transform child in detail)
                if (child.name.StartsWith("Terminal_", StringComparison.Ordinal) || child.name == "Text_OFFLINE") child.gameObject.SetActive(false);
            // This batch contains the old keyboards, mice, document trays and rear cabinets only.
            GameObject.Find("Reception_Fittings").SetActive(false);
            foreach (var t in GameObject.Find("Lobby_Second_Pass").GetComponentsInChildren<Transform>())
                if (t.name == "Back_Counter_Cabinet_Collision") t.gameObject.SetActive(false);

            foreach (float x in new[] { -1.55f, 1.55f })
            {
                var pc = Model(LobbyDownloadedAssets.Computer, "Reception_Computer_" + (x < 0 ? "Left" : "Right"));
                ScaleTo(pc, .65f, 1); Place(pc, new Vector3(x, .768f, 11.05f));
            }
            foreach (float x in new[] { -2.22f, 2.22f })
            {
                var cabinet = Model(LobbyDownloadedAssets.Cabinet, "Reception_Filing_Cabinet_" + (x < 0 ? "Left" : "Right"));
                cabinet.transform.rotation = Quaternion.Euler(0, 180, 0);
                ScaleTo(cabinet, .78f, 1); Place(cabinet, new Vector3(x, 0, 14.25f)); AddBox(cabinet);
            }
        }

        private static void Documents()
        {
            foreach (string groupName in new[] { "Reception_Detail", "Waiting_Area" })
                foreach (Transform t in GameObject.Find(groupName).transform)
                    if (t.name == "Paper_Sheet") t.gameObject.SetActive(false);

            foreach (float x in new[] { -.35f, 2.22f })
            {
                var notes = Model(LobbyDownloadedAssets.Notepads, "Reception_Notepads", x < 0 ? "office_notepads_yellow_pad" : "office_notepads_a4_stack");
                notes.transform.rotation = Quaternion.Euler(0, x < 0 ? 168 : 193, 0);
                ScaleTo(notes, .23f, 0); Place(notes, new Vector3(x, x < 0 ? 1.115f : .768f, x < 0 ? 10 : 11.4f));
            }
            foreach (float x in new[] { -2.35f, .78f })
            {
                var cup = Model(LobbyDownloadedAssets.Stationery, "Reception_Pencil_Cup", "stationery_supplies_pencilcup");
                ScaleTo(cup, .11f, 1); Place(cup, new Vector3(x, .768f, 11.05f));
                int index = 0;
                foreach (string item in new[] { "pencil_new_a", "pencil_new_b", "pen_blue" })
                {
                    var pen = Model(LobbyDownloadedAssets.Stationery, "Reception_Cup_" + item, "stationery_supplies_" + item);
                    pen.transform.rotation = Quaternion.Euler(0, index * 55, 85 + index * 5);
                    ScaleTo(pen, .17f, 1); Place(pen, new Vector3(x + (index - 1) * .018f, .81f, 11.05f)); index++;
                }
                var flat = Model(LobbyDownloadedAssets.Stationery, "Reception_Desk_Pen", "stationery_supplies_pen_fancy");
                flat.transform.rotation = Quaternion.Euler(0, x < 0 ? 20 : -14, 0);
                ScaleTo(flat, .15f, 0); Place(flat, new Vector3(x + .16f, .771f, 11.25f));
            }
            foreach (var table in GameObject.Find("Waiting_Area").GetComponentsInChildren<Transform>().Where(t => t.name == "Waiting_Table"))
            {
                var b = BoundsOf(table.gameObject); var notes = Model(LobbyDownloadedAssets.Notepads, "Waiting_Notepads", table.position.x < 0 ? "office_notepads_a4_b" : "office_notepads_yellow_pad");
                ScaleTo(notes, .21f, 0); notes.transform.rotation = Quaternion.Euler(0, table.position.x < 0 ? 15 : -22, 0);
                Place(notes, new Vector3(b.center.x, b.max.y + .004f, b.center.z));
            }
        }

        /// <summary>Also safe on an already dressed lobby: remove obsolete tray papers and switch off desktop screens.</summary>
        public static void Finish()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().path != EntranceLobbyBuilder.ScenePath)
                throw new InvalidOperationException("Expected lobby Edit mode.");
            var oldPapers = GameObject.Find("Additional_Documents");
            if (oldPapers != null) oldPapers.SetActive(false);
            var details = GameObject.Find("Lobby_Downloaded_Details");
            if (details == null) throw new InvalidOperationException("Apply lobby details first.");
            string output = LobbyDownloadedAssets.Output;
            string materialPath = output + "/M_Computer_Screen_Off.mat";
            var screen = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (screen == null)
            {
                screen = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                screen.SetColor("_BaseColor", new Color(.008f, .018f, .02f)); screen.SetFloat("_Smoothness", .28f);
                screen.SetFloat("_SpecularHighlights", 0); screen.SetFloat("_EnvironmentReflections", 0);
                AssetDatabase.CreateAsset(screen, materialPath);
            }
            string meshPath = output + "/Meshes/Computer_Screen_Off.asset";
            var saved = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            foreach (var filter in details.GetComponentsInChildren<MeshFilter>().Where(f => f.name == "Computer_Low"))
            {
                if (saved == null)
                {
                    var source = filter.sharedMesh; var vertices = source.vertices; var triangles = source.triangles;
                    var candidates = Enumerable.Range(0, triangles.Length / 3).Select(i => i * 3).Select(i => new
                    {
                        index = i,
                        cross = Vector3.Cross(filter.transform.TransformVector(vertices[triangles[i + 1]] - vertices[triangles[i]]),
                            filter.transform.TransformVector(vertices[triangles[i + 2]] - vertices[triangles[i]]))
                    }).Where(t => t.cross.normalized.z > .99f).OrderByDescending(t => t.cross.sqrMagnitude).Take(2).Select(t => t.index).ToArray();
                    if (candidates.Length != 2) throw new InvalidOperationException("Expected two screen triangles.");
                    var body = new System.Collections.Generic.List<int>(); var face = new System.Collections.Generic.List<int>();
                    for (int i = 0; i < triangles.Length; i += 3)
                    {
                        var target = candidates.Contains(i) ? face : body;
                        target.Add(triangles[i]); target.Add(triangles[i + 1]); target.Add(triangles[i + 2]);
                    }
                    saved = UnityEngine.Object.Instantiate(source); saved.name = "Computer_Screen_Off";
                    saved.subMeshCount = 2; saved.SetTriangles(body, 0); saved.SetTriangles(face, 1);
                    AssetDatabase.CreateAsset(saved, meshPath);
                }
                filter.sharedMesh = saved;
                filter.GetComponent<MeshRenderer>().sharedMaterials = new[] { AssetDatabase.LoadAssetAtPath<Material>(output + "/M_Computer.mat"), screen };
            }
            foreach (Transform fixture in details.transform)
            {
                if (!fixture.name.StartsWith("Fluorescent_", StringComparison.Ordinal)) continue;
                var b = BoundsOf(fixture.gameObject);
                if (b.center.y < 6) continue;
                if (Mathf.Abs(b.center.z - 10) < .3f)
                    fixture.position += Vector3.up * (6.845f - b.max.y); // Flush to the cross-beam underside, not inside it.
                else
                {
                    var shift = Vector3.zero;
                    if (Mathf.Abs(Mathf.Abs(b.center.x) - 3) < .01f) shift.x = Mathf.Sign(b.center.x) * 2.6f - b.center.x;
                    if (b.center.z > 18.2f && b.center.z < 18.7f) shift.z = 18.85f - b.center.z;
                    fixture.position += shift;
                }
            }
            AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        }

        private static void Lamps()
        {
            var all = SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshRenderer>()).ToArray();
            var panels = all.Where(r => !r.transform.IsChildOf(root) && r.bounds.center.y > 3 && r.bounds.size.y < .15f &&
                r.sharedMaterial != null && r.sharedMaterial.name.IndexOf("Fluorescent", StringComparison.OrdinalIgnoreCase) >= 0).ToArray();
            if (panels.Length == 0) throw new InvalidOperationException("Expected fluorescent panel placeholders.");
            int index = 0;
            foreach (var panel in panels)
            {
                var center = panel.bounds.center;
                foreach (float offset in new[] { -.16f, .16f })
                {
                    var lamp = Model(LobbyDownloadedAssets.Lamp, "Fluorescent_Asset_" + index++, offset < 0 ? "mounted_fluorescent_lights_b" : "mounted_fluorescent_lights_d");
                    ScaleTo(lamp, 1.6f, 0); var b = BoundsOf(lamp);
                    lamp.transform.position += new Vector3(center.x - b.center.x, (center.y > 6 ? 7.46f : 3.59f) - b.max.y, center.z + offset - b.center.z);
                }
                panel.enabled = false;
            }
            foreach (var r in all)
                if (r.name == "Fluorescent_Fixture_Housing" || r.name == "Waiting_Fluorescent_Housing") r.enabled = false;
        }

        private static void Elevators()
        {
            foreach (var r in GameObject.Find("07_Elevator_Recess").GetComponentsInChildren<MeshRenderer>())
                if (r.name.StartsWith("Elevator_Door_", StringComparison.Ordinal) || r.name.StartsWith("Elevator_Header_", StringComparison.Ordinal)) r.enabled = false;
            var old = GameObject.Find("Rooms_And_Elevators");
            foreach (Transform t in old.transform)
                if (t.name.StartsWith("Elevator_", StringComparison.Ordinal) || t.name == "Text_01")
                {
                    // Keep the existing blocking colliders; only replace their visible geometry.
                    foreach (var r in t.GetComponentsInChildren<Renderer>()) r.enabled = false;
                }
            foreach (float x in new[] { -2.9f, 0, 2.9f })
            {
                var elevator = Model(LobbyDownloadedAssets.Elevator, "Elevator_Exterior_" + x);
                elevator.transform.rotation = Quaternion.Euler(0, 90, 0);
                var frame = elevator.GetComponentsInChildren<MeshRenderer>().First(r => r.name == "ElevatorOutsideArmature_0");
                elevator.transform.localScale *= 2.85f / frame.bounds.size.y;
                var b = frame.bounds;
                var door = elevator.GetComponentsInChildren<MeshRenderer>().First(r => r.name == "LeftOutsideDoor_0");
                elevator.transform.position += new Vector3(x - b.center.x, -b.min.y, 21.68f - door.bounds.min.z);
            }
        }

        private static GameObject Model(string path, string name, string part = null)
        {
            var obj = new GameObject(name); obj.transform.SetParent(root, false);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), obj.transform);
            if (part != null)
            {
                var renderers = instance.GetComponentsInChildren<MeshRenderer>();
                if (!renderers.Any(r => r.name == part)) throw new InvalidOperationException("Missing model variant: " + part);
                foreach (var r in renderers) if (r.name != part) r.gameObject.SetActive(false);
            }
            foreach (var t in obj.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = true;
            return obj;
        }
        public static Bounds BoundsOf(GameObject obj)
        {
            var rs = obj.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) throw new InvalidOperationException("Empty model " + obj.name);
            var b = rs[0].bounds; foreach (var r in rs.Skip(1)) b.Encapsulate(r.bounds); return b;
        }
        private static void ScaleTo(GameObject obj, float meters, int axis) => obj.transform.localScale *= meters / BoundsOf(obj).size[axis];
        private static void Place(GameObject obj, Vector3 floorCenter)
        {
            var b = BoundsOf(obj); obj.transform.position += floorCenter - new Vector3(b.center.x, b.min.y, b.center.z);
        }
        private static void AddBox(GameObject obj)
        {
            var b = BoundsOf(obj); var box = obj.AddComponent<BoxCollider>();
            box.center = obj.transform.InverseTransformPoint(b.center); box.size = b.size / obj.transform.lossyScale.x;
        }
    }
}
