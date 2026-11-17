using System;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Scotoma.EditorScripts
{
    public static class TwoElevatorLayoutTools
    {
        private const string Output = "Assets/_Project/Materials/EntranceLobby/TwoElevators";

        [MenuItem("Scotoma/Map/Build Two Elevator Lobby Layout")]
        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != EntranceLobbyBuilder.ScenePath || SceneManager.sceneCount != 1)
                throw new InvalidOperationException("Open the lobby alone in Edit mode.");
            if (GameObject.Find("Two_Elevator_Layout") != null) throw new InvalidOperationException("Two-elevator layout already exists; preserve manual edits.");
            // Preserve the user's unsaved placement, as well as the previous disk state.
            ExpansionGeometry.Backup(scene, "TwoElevatorLayout");
            var root = new GameObject("Two_Elevator_Layout"); Undo.RegisterCreatedObjectUndo(root, "Build two elevator layout");
            var build = new ExpansionGeometry(root.transform, Output);
            var black = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "M_Lift_Black_Void" };
            black.SetColor("_BaseColor", new Color(.002f, .003f, .004f)); AssetDatabase.CreateAsset(black, Output + "/M_Lift_Black_Void.mat");
            var oldWall = GameObject.Find("North_Outer_Wall"); var wallRenderer = oldWall.GetComponent<MeshRenderer>();
            var wall = wallRenderer.sharedMaterial; var bounds = wallRenderer.bounds;
            KeepInactive(GameObject.Find("Elevator_Exterior_0"));
            foreach (var r in GameObject.Find("Lobby_Glass_And_Lift_Finish").GetComponentsInChildren<MeshRenderer>())
                if (r.name == "Lift_Indicator_Mount" && Mathf.Abs(r.bounds.center.x) < .5f) KeepInactive(r.gameObject);
            build.Box("Lift_Central_Infill_Wall", new Vector3(0, 1.45f, 17.75f), new Vector3(2.1f, 2.9f, .3f), wall);
            KeepInactive(GameObject.Find("Lift_Upper_Blocked_Landing"));
            build.Box("Broken_Lift_Black_Background", new Vector3(-2.9f, 1.45f, 17.96f), new Vector3(2.12f, 2.9f, .02f), black);

            // A real opening for the normal cabin. The broken lift's rear escape shaft stays untouched.
            Undo.RecordObject(wallRenderer, "Replace north wall with cabin opening"); wallRenderer.enabled = false;
            foreach (var c in oldWall.GetComponents<Collider>()) { Undo.RecordObject(c, "Open normal lift landing"); c.enabled = false; }
            const float x0 = 1.84f, x1 = 3.96f, openingTop = 2.9f;
            build.Box("North_Lift_Wall_Left", new Vector3((bounds.min.x + x0) / 2, bounds.center.y, bounds.center.z), new Vector3(x0 - bounds.min.x, bounds.size.y, bounds.size.z), wall);
            build.Box("North_Lift_Wall_Right", new Vector3((x1 + bounds.max.x) / 2, bounds.center.y, bounds.center.z), new Vector3(bounds.max.x - x1, bounds.size.y, bounds.size.z), wall);
            build.Box("North_Lift_Wall_Header", new Vector3(2.9f, (openingTop + bounds.max.y) / 2, bounds.center.z), new Vector3(x1 - x0, bounds.max.y - openingTop, bounds.size.z), wall);

            foreach (string name in new[] { "07_Elevator_Recess", "Rooms_And_Elevators" })
                foreach (var c in GameObject.Find(name).GetComponentsInChildren<Collider>(true))
                    if (Mathf.Abs(c.bounds.center.x - 2.9f) < 1.2f && c.bounds.center.z > 17.3f && c.bounds.center.z < 18.2f)
                    { Undo.RecordObject(c, "Retire old normal-lift blocking colliders"); c.enabled = false; }

            var control = new GameObject("Next_Area_Elevator"); control.transform.SetParent(root.transform, false);
            var normal = GameObject.Find("Elevator_Exterior_2.9"); Undo.SetTransformParent(normal.transform, control.transform, "Prepare normal elevator");
            var cabin = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/IndustrialEscape/LiftCabin_Map.prefab"), control.transform);
            cabin.name = "Next_Area_Lift_Cabin"; cabin.transform.position = new Vector3(2.9f, -.006f, 19.3f);
            Undo.RegisterCreatedObjectUndo(cabin, "Place next-area cabin");
            var darkMetal = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "M_Normal_Lift_Dark_Metal" };
            darkMetal.SetColor("_BaseColor", new Color(.025f, .03f, .033f)); darkMetal.SetFloat("_Metallic", .55f); darkMetal.SetFloat("_Smoothness", .25f);
            ExpansionGeometry.Validate(darkMetal); AssetDatabase.CreateAsset(darkMetal, Output + "/M_Normal_Lift_Dark_Metal.mat");
            foreach (var r in cabin.GetComponentsInChildren<MeshRenderer>())
                if (r.name.StartsWith("ElevatorCage", StringComparison.Ordinal)) { r.sharedMaterial = darkMetal; PrefabUtility.RecordPrefabInstancePropertyModifications(r); }
            build.Box("Normal_Lift_Black_Background", new Vector3(2.9f, 1.3f, 20.68f), new Vector3(2.4f, 2.6f, .08f), black);
            build.Box("Normal_Lift_Ceiling", new Vector3(2.9f, 2.45f, 19.3f), new Vector3(2.4f, .1f, 2.8f), darkMetal);
            var floor = new GameObject("Normal_Lift_Floor_Collision"); floor.transform.SetParent(control.transform, false); floor.transform.position = new Vector3(2.9f, -.05f, 19.3f); floor.AddComponent<BoxCollider>().size = new Vector3(2.2f, .1f, 2.8f);
            foreach (var p in new[] { new Vector3(1.82f, 1.2f, 19.3f), new Vector3(3.98f, 1.2f, 19.3f) })
            {
                var side = new GameObject("Normal_Lift_Side_Collision"); side.transform.SetParent(control.transform, false); side.transform.position = p; side.AddComponent<BoxCollider>().size = new Vector3(.08f, 2.4f, 2.8f);
            }
            var parts = normal.GetComponentsInChildren<MeshRenderer>();
            var left = parts.Single(r => r.name == "LeftOutsideDoor_0").transform;
            var right = parts.Single(r => r.name == "RightOutsideDoor_0").transform;
            foreach (var door in new[] { left, right })
            {
                var collider = Undo.AddComponent<BoxCollider>(door.gameObject); var meshBounds = door.GetComponent<MeshFilter>().sharedMesh.bounds;
                collider.center = meshBounds.center; collider.size = meshBounds.size;
                GameObjectUtility.SetStaticEditorFlags(door.gameObject, 0);
            }
            var button = new GameObject("Normal_Lift_Call_Point").transform; button.SetParent(control.transform, false); button.position = new Vector3(4.17f, 1.35f, 17.57f);
            var center = new GameObject("Normal_Lift_Cabin_Center").transform; center.SetParent(control.transform, false); center.position = new Vector3(2.9f, 0, 19.3f);
            var runtime = Undo.AddComponent<Scotoma.Player.NextAreaElevator>(control); runtime.Configure(left, right, button, center, GameObject.Find("Lobby_Explorer").GetComponent<Scotoma.Player.PlayerController>());
            var light = new GameObject("Normal_Lift_Cabin_Light").AddComponent<Light>(); light.transform.SetParent(control.transform, false); light.transform.position = new Vector3(2.9f, 2.15f, 19.3f); light.type = LightType.Point; light.range = 3; light.intensity = .65f; light.color = new Color(.7f, .77f, .75f); light.shadows = LightShadows.None;
            build.Reflection("Normal_Lift_Reflection", new Vector3(2.9f, 1.2f, 19.3f), new Vector3(2.2f, 2.4f, 2.8f));
            Physics.SyncTransforms(); AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        }

        private static void KeepInactive(GameObject obj)
        {
            if (obj == null) return;
            Undo.RecordObject(obj, "Preserve superseded lift structure"); obj.SetActive(false);
        }

        public static void CompactAndClearTrim()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != EntranceLobbyBuilder.ScenePath || scene.isDirty)
                throw new InvalidOperationException("Saved Edit lobby required.");
            var root = GameObject.Find("Two_Elevator_Layout").transform;
            if (root.Find("Compact_Two_Lift_Face") != null) throw new InvalidOperationException("Compact layout already applied.");
            ExpansionGeometry.Backup(scene, "CompactTwoElevators");
            var build = new ExpansionGeometry(root, Output);
            var originalWall = GameObject.Find("North_Outer_Wall").GetComponent<Renderer>();
            var wall = originalWall.sharedMaterial; var bounds = originalWall.bounds;
            if (bounds.size.x < 18) throw new InvalidOperationException("Original north-wall bounds unavailable.");
            var broken = GameObject.Find("Elevator_Exterior_-2.9").transform;
            Undo.RecordObject(broken, "Bring broken lift toward center"); broken.position += Vector3.right * 1.45f;
            var normal = GameObject.Find("Next_Area_Elevator").transform;
            Undo.RecordObject(normal, "Bring next-area lift toward center"); normal.position += Vector3.left * 1.45f;
            foreach (string name in new[] { "Normal_Lift_Black_Background", "Normal_Lift_Ceiling", "Normal_Lift_Reflection" })
            { var t = GameObject.Find(name).transform; Undo.RecordObject(t, "Move normal lift shell"); t.position += Vector3.left * 1.45f; }
            var background = GameObject.Find("Broken_Lift_Black_Background").transform;
            Undo.RecordObject(background, "Move black broken-lift background"); background.position += Vector3.right * 1.45f;
            var junction = GameObject.Find("Broken_Lift_Junction").transform;
            Undo.RecordObject(junction, "Move fault details with broken lift"); junction.position += Vector3.right * 1.45f;
            foreach (var wire in junction.GetComponentsInChildren<LineRenderer>())
                if (wire.useWorldSpace) { Undo.RecordObject(wire, "Move world-space fault wiring"); for (int i = 0; i < wire.positionCount; i++) wire.SetPosition(i, wire.GetPosition(i) + Vector3.right * 1.45f); }
            foreach (var r in GameObject.Find("Lobby_Glass_And_Lift_Finish").GetComponentsInChildren<MeshRenderer>())
                if (r.name.StartsWith("Lift_Recess_Wall_Pier_", StringComparison.Ordinal)) KeepInactive(r.gameObject);
                else if (r.name == "Lift_Indicator_Mount") { Undo.RecordObject(r.transform, "Move normal lift indicator mount"); r.transform.position += Vector3.left * 1.45f; }
            KeepInactive(GameObject.Find("Lift_Central_Infill_Wall"));
            foreach (string name in new[] { "North_Lift_Wall_Left", "North_Lift_Wall_Right", "North_Lift_Wall_Header" }) KeepInactive(GameObject.Find(name));
            var marker = new GameObject("Compact_Two_Lift_Face"); marker.transform.SetParent(root, false); Undo.RegisterCreatedObjectUndo(marker, "Compact elevator face");
            var face = new ExpansionGeometry(marker.transform, Output);
            foreach (var span in new[] { new Vector2(-4.375f, -2.51f), new Vector2(-.39f, .39f), new Vector2(2.51f, 4.375f) })
                face.Box("Compact_Lift_Wall_Pier", new Vector3((span.x + span.y) / 2, 1.45f, 17.75f), new Vector3(span.y - span.x, 2.9f, .3f), wall);
            face.Box("Compact_North_Wall_Left", new Vector3((bounds.min.x + .39f) / 2, bounds.center.y, bounds.center.z), new Vector3(.39f - bounds.min.x, bounds.size.y, bounds.size.z), wall);
            face.Box("Compact_North_Wall_Right", new Vector3((2.51f + bounds.max.x) / 2, bounds.center.y, bounds.center.z), new Vector3(bounds.max.x - 2.51f, bounds.size.y, bounds.size.z), wall);
            face.Box("Compact_North_Wall_Header", new Vector3(1.45f, (2.9f + bounds.max.y) / 2, bounds.center.z), new Vector3(2.12f, bounds.max.y - 2.9f, bounds.size.z), wall);
            foreach (string name in new[] { "07_Elevator_Recess", "Rooms_And_Elevators" })
                foreach (var c in GameObject.Find(name).GetComponentsInChildren<Collider>(true))
                    if (c.name.StartsWith("Elevator_", StringComparison.Ordinal)) { Undo.RecordObject(c, "Retire displaced placeholder collision"); c.enabled = false; }
            var trim = GameObject.Find("Lobby_Second_Pass").GetComponentsInChildren<MeshFilter>().Single(f => f.name == "Lobby2_Door_And_Elevator_Trim_M_Lobby2_Satin_Stone");
            CutRenderOpening(trim, new Bounds(new Vector3(-1.45f, 1.45f, 17.95f), new Vector3(2.12f, 2.9f, .8f)), build);
            CutRenderOpening(trim, new Bounds(new Vector3(1.45f, 1.45f, 17.95f), new Vector3(2.12f, 2.9f, .8f)), build);
            Physics.SyncTransforms(); AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        }

        private struct Vertex
        {
            public Vector3 p, normal; public Vector2 uv; public Vector4 tangent;
            public static Vertex Lerp(Vertex a, Vertex b, float t) => new Vertex { p = Vector3.Lerp(a.p, b.p, t), normal = Vector3.Lerp(a.normal, b.normal, t), uv = Vector2.Lerp(a.uv, b.uv, t), tangent = Vector4.Lerp(a.tangent, b.tangent, t) };
        }

        public static void FinishVisibleSurfaces()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != EntranceLobbyBuilder.ScenePath || scene.isDirty)
                throw new InvalidOperationException("Saved Edit lobby required.");
            ExpansionGeometry.Backup(scene, "TwoLiftSurfaceClearance");
            var holder = GameObject.Find("Adjusted_Two_Lift_Face").transform;
            var b = GameObject.Find("North_Outer_Wall").GetComponent<Renderer>().bounds;
            float center = GameObject.Find("Normal_Lift_Cabin_Center").transform.position.x;
            float inner = center - 1.1f, outer = center + 1.1f;
            void Shape(string name, float x, float width)
            {
                var t = holder.Find(name); Undo.RecordObject(t, "Separate cabin and north wall surfaces");
                var position = t.position; position.x = x; position.z = b.center.z + .003f; t.position = position;
                var scale = t.localScale; scale.x = width; scale.z = b.size.z - .006f; t.localScale = scale;
            }
            Shape("Adjusted_North_Wall_Left", (b.min.x + inner) / 2, inner - b.min.x);
            Shape("Adjusted_North_Wall_Right", (outer + b.max.x) / 2, b.max.x - outer);
            Shape("Adjusted_North_Wall_Header", center, 2.2f);
            KeepInactive(GameObject.Find("North_Return_OldOpening_Infill"));
            var build = new ExpansionGeometry(holder, Output);
            foreach (var filter in GameObject.Find("Lobby_Second_Pass").transform.Find("Door_And_Elevator_Trim").GetComponentsInChildren<MeshFilter>())
            {
                CutRenderOpening(filter, new Bounds(new Vector3(-center, 1.45f, 17.95f), new Vector3(2.12f, 2.9f, .8f)), build);
                CutRenderOpening(filter, new Bounds(new Vector3(center, 1.45f, 17.95f), new Vector3(2.12f, 2.9f, .8f)), build);
            }
            Physics.SyncTransforms(); AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        }

        public static void SetHalfSpacing(float halfSpacing)
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != EntranceLobbyBuilder.ScenePath || halfSpacing < 1.25f || halfSpacing > 2.9f)
                throw new InvalidOperationException("Edit lobby and half spacing 1.25–2.9m required.");
            ExpansionGeometry.Backup(scene, "AdjustTwoLiftSpacing");
            var root = GameObject.Find("Two_Elevator_Layout").transform;
            var brokenBackground = GameObject.Find("Broken_Lift_Black_Background").transform;
            float leftDelta = -halfSpacing - brokenBackground.position.x;
            float rightDelta = halfSpacing - GameObject.Find("Normal_Lift_Cabin_Center").transform.position.x;
            foreach (var t in new[] { GameObject.Find("Elevator_Exterior_-2.9").transform, brokenBackground, GameObject.Find("Broken_Lift_Junction").transform })
            { Undo.RecordObject(t, "Adjust broken elevator spacing"); t.position += Vector3.right * leftDelta; }
            foreach (var wire in GameObject.Find("Broken_Lift_Junction").GetComponentsInChildren<LineRenderer>())
                if (wire.useWorldSpace) { Undo.RecordObject(wire, "Adjust fault wiring spacing"); for (int i = 0; i < wire.positionCount; i++) wire.SetPosition(i, wire.GetPosition(i) + Vector3.right * leftDelta); }
            foreach (string name in new[] { "Next_Area_Elevator", "Normal_Lift_Black_Background", "Normal_Lift_Ceiling", "Normal_Lift_Reflection" })
            { var t = GameObject.Find(name).transform; Undo.RecordObject(t, "Adjust normal elevator spacing"); t.position += Vector3.right * rightDelta; }
            foreach (var r in GameObject.Find("Lobby_Glass_And_Lift_Finish").GetComponentsInChildren<MeshRenderer>())
                if (r.name == "Lift_Indicator_Mount") { Undo.RecordObject(r.transform, "Adjust lift indicator spacing"); r.transform.position += Vector3.right * rightDelta; }
            KeepInactive(GameObject.Find("Compact_Two_Lift_Face"));
            var previous = GameObject.Find("Adjusted_Two_Lift_Face"); if (previous != null) Undo.DestroyObjectImmediate(previous);
            var holder = new GameObject("Adjusted_Two_Lift_Face"); holder.transform.SetParent(root, false); Undo.RegisterCreatedObjectUndo(holder, "Adjust lift wall gaps");
            var build = new ExpansionGeometry(holder.transform, Output);
            var original = GameObject.Find("North_Outer_Wall").GetComponent<Renderer>(); var wall = original.sharedMaterial; var b = original.bounds;
            float inner = halfSpacing - 1.06f, outer = halfSpacing + 1.06f;
            foreach (var span in new[] { new Vector2(-4.375f, -outer), new Vector2(-inner, inner), new Vector2(outer, 4.375f) })
                build.Box("Adjusted_Lift_Wall_Pier", new Vector3((span.x + span.y) / 2, 1.45f, 17.75f), new Vector3(span.y - span.x, 2.9f, .3f), wall);
            build.Box("Adjusted_North_Wall_Left", new Vector3((b.min.x + inner) / 2, b.center.y, b.center.z), new Vector3(inner - b.min.x, b.size.y, b.size.z), wall);
            build.Box("Adjusted_North_Wall_Right", new Vector3((outer + b.max.x) / 2, b.center.y, b.center.z), new Vector3(b.max.x - outer, b.size.y, b.size.z), wall);
            build.Box("Adjusted_North_Wall_Header", new Vector3(halfSpacing, (2.9f + b.max.y) / 2, b.center.z), new Vector3(2.12f, b.max.y - 2.9f, b.size.z), wall);
            var trim = GameObject.Find("Lobby_Second_Pass").GetComponentsInChildren<MeshFilter>().Single(f => f.name == "Lobby2_Door_And_Elevator_Trim_M_Lobby2_Satin_Stone");
            CutRenderOpening(trim, new Bounds(new Vector3(-halfSpacing, 1.45f, 17.95f), new Vector3(2.12f, 2.9f, .8f)), build);
            CutRenderOpening(trim, new Bounds(new Vector3(halfSpacing, 1.45f, 17.95f), new Vector3(2.12f, 2.9f, .8f)), build);
            Physics.SyncTransforms(); AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        }

        // Subtract a world-space box from render triangles; do not replace the original collision mesh.
        private static void CutRenderOpening(MeshFilter filter, Bounds box, ExpansionGeometry build)
        {
            var source = filter.sharedMesh; var points = source.vertices; var normals = source.normals; var uv = source.uv; var tangents = source.tangents;
            var output = new List<Vertex>(); var submeshes = new List<int[]>();
            for (int sub = 0; sub < source.subMeshCount; sub++)
            {
                var indices = source.GetIndices(sub); var triangles = new List<int>();
                void Emit(List<Vertex> polygon)
                {
                    if (polygon.Count < 3) return; int offset = output.Count; output.AddRange(polygon);
                    for (int i = 1; i + 1 < polygon.Count; i++) { triangles.Add(offset); triangles.Add(offset + i); triangles.Add(offset + i + 1); }
                }
                for (int i = 0; i < indices.Length; i += 3)
                {
                    var polygon = new List<Vertex>();
                    for (int k = 0; k < 3; k++) { int j = indices[i + k]; polygon.Add(new Vertex { p = filter.transform.TransformPoint(points[j]), normal = normals[j], uv = uv.Length == points.Length ? uv[j] : Vector2.zero, tangent = tangents.Length == points.Length ? tangents[j] : new Vector4(1, 0, 0, 1) }); }
                    for (int plane = 0; plane < 6 && polygon.Count > 0; plane++)
                    {
                        int axis = plane / 2; bool minimum = plane % 2 == 0; float boundary = minimum ? box.min[axis] : box.max[axis];
                        var inside = new List<Vertex>(); var outside = new List<Vertex>();
                        for (int j = 0; j < polygon.Count; j++)
                        {
                            var a = polygon[j]; var b = polygon[(j + 1) % polygon.Count]; float da = minimum ? a.p[axis] - boundary : boundary - a.p[axis]; float db = minimum ? b.p[axis] - boundary : boundary - b.p[axis];
                            bool ia = da >= 0, ib = db >= 0;
                            (ia ? inside : outside).Add(a);
                            if (ia != ib) { var intersection = Vertex.Lerp(a, b, da / (da - db)); inside.Add(intersection); outside.Add(intersection); }
                        }
                        Emit(outside); polygon = inside;
                    }
                }
                submeshes.Add(triangles.ToArray());
            }
            var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(output.Select(v => filter.transform.InverseTransformPoint(v.p)).ToList()); mesh.SetNormals(output.Select(v => v.normal).ToList()); mesh.SetUVs(0, output.Select(v => v.uv).ToList()); mesh.SetTangents(output.Select(v => v.tangent).ToList());
            mesh.subMeshCount = submeshes.Count; for (int i = 0; i < submeshes.Count; i++) mesh.SetTriangles(submeshes[i], i); mesh.RecalculateBounds();
            Undo.RecordObject(filter, "Cut elevator opening through decorative wall layer"); build.SaveMesh(filter, mesh, "Lift_Trim_Opening");
        }
    }
}
