using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Scotoma.EditorScripts
{
    /// <summary>Connects the approved hub to the existing west lift axis and a physical return duct.</summary>
    public static class BasementReturnTools
    {
        public const string Output = "Assets/_Project/Materials/EntranceLobby/BasementReturn";
        private const string CabinPrefab = "Assets/_Project/Prefabs/IndustrialEscape/LiftCabin_Map.prefab";
        private static Transform root;
        private static ExpansionGeometry build;
        private static Material wall, floor, steel;
#pragma warning disable CS0649
        [Serializable] private class Interior { public InteriorPart[] parts; }
        [Serializable] private class InteriorPart { public string name; public int material; public Vector3[] vertices, normals; public Vector2[] uv; public int[] triangles; }
#pragma warning restore CS0649

        [MenuItem("Scotoma/Map/Connect Basement Lift And Return Duct")]
        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != EntranceLobbyBuilder.ScenePath || scene.isDirty)
                throw new InvalidOperationException("Open the saved lobby in Edit mode.");
            if (GameObject.Find("Basement_Lift_And_Return") != null) throw new InvalidOperationException("Return route already exists; preserve manual changes.");
            if (GameObject.Find("Electrical_Hub_16x14m") == null) throw new InvalidOperationException("Build the machinery hub first.");
            ExpansionGeometry.Backup(scene, "BasementReturn");
            root = new GameObject("Basement_Lift_And_Return").transform; Undo.RegisterCreatedObjectUndo(root.gameObject, "Connect basement return route");
            build = new ExpansionGeometry(root, Output);
            wall = GameObject.Find("Hub_West_Wall").GetComponent<Renderer>().sharedMaterial;
            floor = GameObject.Find("Electrical_Floor").GetComponent<Renderer>().sharedMaterial;
            steel = BasementHubTools.PaintedSteel();
            PrepareCabin();
            CutArchitecture(new Bounds(new Vector3(-2.9f, 2.145f, 19.4f), new Vector3(2.5f, 4.91f, 3.1f)));
            CutArchitecture(new Bounds(new Vector3(-6.85f, 2.95f, 18.15f), new Vector3(3.8f, 1.1f, .7f)));
            CutArchitecture(new Bounds(new Vector3(-7.6f, 2.95f, 12.6f), new Vector3(2.2f, 1.1f, 10.4f)));

            // Non-overlapping floor rectangles form the L-shaped link around the stairwell.
            Box("Lift_Link_Floor", new Vector3(-9.225f, -3.45f, 18.1f), new Vector3(10.15f, .3f, 1.8f), floor);
            Box("Lift_Foyer_Floor", new Vector3(-3.425f, -3.45f, 16.55f), new Vector3(3.55f, .3f, 1.3f), floor);
            Box("Lift_Door_Landing", new Vector3(-2.9f, -3.45f, 17.55f), new Vector3(2.5f, .3f, .7f), floor);
            Box("Lift_Link_Ceiling", new Vector3(-9.225f, -.1f, 18.1f), new Vector3(10.15f, .2f, 1.8f), wall);
            Box("Lift_Foyer_Ceiling", new Vector3(-3.425f, -.1f, 16.55f), new Vector3(3.55f, .2f, 1.3f), wall);
            Box("Lift_Link_North_Wall", new Vector3(-9.225f, -1.75f, 19.1f), new Vector3(10.15f, 3.1f, .2f), wall);
            Box("Lift_Link_South_Wall", new Vector3(-9.75f, -1.75f, 17.1f), new Vector3(9.1f, 3.1f, .2f), wall);
            Box("Lift_Foyer_West_Wall", new Vector3(-5.3f, -1.75f, 16.55f), new Vector3(.2f, 3.1f, 1.3f), wall);
            Box("Lift_Foyer_South_Wall", new Vector3(-3.425f, -1.75f, 15.8f), new Vector3(3.75f, 3.1f, .2f), wall);
            Box("Lift_Foyer_East_Wall", new Vector3(-1.55f, -1.75f, 16.9f), new Vector3(.2f, 3.1f, 2.2f), wall);
            // The upper landing door is mechanically blocked; the new lift uses the actual existing west shaft axis.
            Box("Lift_Shaft_Pit", new Vector3(-2.9f, -3.65f, 19.35f), new Vector3(2.9f, .3f, 3), floor);
            Box("Lift_Shaft_East_Wall", new Vector3(-1.55f, .6f, 19.35f), new Vector3(.2f, 7.8f, 3), wall);
            Box("Lift_Shaft_Back_Wall", new Vector3(-2.9f, .6f, 20.85f), new Vector3(2.9f, 7.8f, .2f), wall);
            Box("Lift_Shaft_Roof", new Vector3(-2.9f, 4.6f, 19.35f), new Vector3(2.9f, .2f, 3.2f), wall);
            Box("Lift_Upper_Blocked_Landing", new Vector3(-2.9f, 1.85f, 17.96f), new Vector3(2.5f, 5.3f, .12f), wall);
            Box("Lift_Shaft_West_Lower", new Vector3(-4.25f, -.425f, 19.35f), new Vector3(.2f, 5.75f, 3), wall);
            Box("Lift_Shaft_West_Upper", new Vector3(-4.25f, 4.025f, 19.35f), new Vector3(.2f, .95f, 3), wall);
            Box("Lift_Shaft_West_Front", new Vector3(-4.25f, 3, 18.225f), new Vector3(.2f, 1.1f, .75f), wall);
            Box("Lift_Shaft_West_Back", new Vector3(-4.25f, 3, 20.775f), new Vector3(.2f, 1.1f, .15f), wall);
            var exterior = GameObject.Find("Elevator_Exterior_-2.9");
            var lowerFrame = UnityEngine.Object.Instantiate(exterior, root); lowerFrame.name = "Lift_B1_Open_Door_Frame"; lowerFrame.transform.position += Vector3.down * 3.3f;
            Undo.RegisterCreatedObjectUndo(lowerFrame, "Add basement lift landing");
            foreach (var c in lowerFrame.GetComponentsInChildren<Collider>()) UnityEngine.Object.DestroyImmediate(c);
            foreach (var r in lowerFrame.GetComponentsInChildren<Renderer>()) if (r.name.StartsWith("LeftOutsideDoor", StringComparison.Ordinal) || r.name.StartsWith("RightOutsideDoor", StringComparison.Ordinal)) r.enabled = false;

            var car = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(CabinPrefab), root);
            car.name = "Map_Lift_Car"; car.transform.position = new Vector3(-2.9f, -3.3f, 19.3f); Undo.RegisterCreatedObjectUndo(car, "Place map lift cabin");
            var collisionFloor = new GameObject("Lift_Floor_Collision"); collisionFloor.transform.SetParent(car.transform, false); collisionFloor.transform.localPosition = new Vector3(0, -.05f, 0); collisionFloor.AddComponent<BoxCollider>().size = new Vector3(2.2f, .1f, 2.8f);
            CabBox(car.transform, "Lift_Collision_Left", new Vector3(-1.08f, 1.15f, 0), new Vector3(.08f, 2.3f, 2.6f), false);
            CabBox(car.transform, "Lift_Collision_Right", new Vector3(1.08f, 1.15f, 0), new Vector3(.08f, 2.3f, 2.6f), false);
            CabBox(car.transform, "Lift_Collision_Back", new Vector3(0, 1.15f, 1.3f), new Vector3(2.2f, 2.3f, .08f), false);
            // Roof strips leave a 0.9 m hatch over the internal ladder. No closed mesh face remains over it.
            CabBox(car.transform, "Lift_Roof_Left", new Vector3(-1.025f, 2.4f, 0), new Vector3(.15f, .1f, 2.6f));
            CabBox(car.transform, "Lift_Roof_Right", new Vector3(.525f, 2.4f, 0), new Vector3(1.15f, .1f, 2.6f));
            CabBox(car.transform, "Lift_Roof_Front", new Vector3(-.5f, 2.4f, -.7425f), new Vector3(.9f, .1f, 1.115f));
            CabBox(car.transform, "Lift_Roof_Back", new Vector3(-.5f, 2.4f, 1.0075f), new Vector3(.9f, .1f, .585f));
            var lid = CabBox(car.transform, "Lift_Open_Roof_Hatch", new Vector3(-.5f, 2.9f, .85f), new Vector3(.88f, .025f, .88f)); lid.transform.localRotation = Quaternion.Euler(80, 0, 0); UnityEngine.Object.DestroyImmediate(lid.GetComponent<Collider>());
            var lightBuild = new ExpansionGeometry(car.transform, Output);
            lightBuild.Light("Lift_Cabin_Light", new Vector3(-2.9f, -1.12f, 18.65f), new Color(.7f, .75f, .71f), 2.2f, 4, false);
            var insideBottom = Point("Lift_Ladder_Bottom", car.transform, new Vector3(-.5f, .02f, .2653f), true);
            var insideTop = Point("Lift_Ladder_Top", car.transform, new Vector3(-1.55f, 2.45f, .2653f), true);
            Ladder("Lift_Internal_Ladder", car.transform, new Vector3(-3.4f, -3.25f, 19.69f), 2.3f, 180);
            foreach (var t in car.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = false;

            BuildDuct();
            Box("Return_Service_Backing", new Vector3(-7.6f, 1.2f, 6.45f), new Vector3(1.05f, 2.4f, .35f), steel);
            Ladder("Return_Wall_Ladder", root, new Vector3(-7.6f, .05f, 6.8f), 2.4f, 0);
            // The upper service platform has an actual opening at the ladder axis.
            Box("Return_Platform_Left", new Vector3(-8.175f, 2.4f, 6.925f), new Vector3(.25f, .1f, 1.15f), steel);
            Box("Return_Platform_Right", new Vector3(-7.025f, 2.4f, 6.925f), new Vector3(.25f, .1f, 1.15f), steel);
            Box("Return_Platform_South", new Vector3(-7.6f, 2.4f, 6.425f), new Vector3(.9f, .1f, .15f), steel);
            Box("Return_Platform_North", new Vector3(-7.6f, 2.4f, 7.45f), new Vector3(.9f, .1f, .1f), steel);
            var outsideBottom = Point("Return_Ladder_Bottom", root, new Vector3(-7.6f, .02f, 6.95f), false);
            var outsideTop = Point("Return_Ladder_Top", root, new Vector3(-7.6f, 2.45f, 7.7f), false);
            foreach (float x in new[] { -8.3f, -6.9f })
                Box("Return_Platform_Rail", new Vector3(x, 2.95f, 6.925f), new Vector3(.04f, 1, 1.15f), steel);
            var player = GameObject.Find("Lobby_Explorer"); Undo.RecordObject(player, "Enable local map traversal");
            var traversal = Undo.AddComponent<Scotoma.Player.BasementMapTraversal>(player);
            traversal.Configure(car.transform, car.transform.position, new Vector3(-2.9f, 0, 19.3f), insideBottom, insideTop, outsideBottom, outsideTop);
            for (int i = 0; i < 3; i++) build.Light("Lift_Link_Light_" + i, new Vector3(-12.5f + i * 3.5f, -.4f, 18.1f), new Color(.66f, .75f, .74f), 2.6f, 4.8f, false);
            build.Light("Lift_Foyer_Light", new Vector3(-3.4f, -.4f, 16.7f), new Color(.73f, .73f, .65f), 2.5f, 4, true);
            foreach (float z in new[] { 9, 12.5f, 16 }) build.Light("Return_Duct_Light", new Vector3(-7.6f, 3.28f, z), new Color(.6f, .72f, .72f), .8f, 3.3f, false);
            build.Light("Return_Duct_Corner_Light", new Vector3(-6.8f, 3.28f, 19.3f), new Color(.7f, .7f, .6f), .9f, 4.5f, false);
            build.Reflection("Lift_Link_Reflection", new Vector3(-9.2f, -1.75f, 18.1f), new Vector3(10.2f, 3.1f, 1.8f));
            build.Reflection("Lift_Cabin_Reflection", new Vector3(-2.9f, -2, 19.3f), new Vector3(2.4f, 2.5f, 2.8f));
            GameObject.Find("Lift_Cabin_Reflection").transform.SetParent(car.transform, true);
            build.Reflection("Return_Duct_Reflection", new Vector3(-7.6f, 2.94f, 12.4f), new Vector3(2.1f, 1.1f, 10));
            build.Reflection("Return_Corner_Reflection", new Vector3(-6.8f, 2.94f, 19), new Vector3(5, 1.1f, 3.8f));
            Physics.SyncTransforms(); AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); Selection.activeGameObject = root.gameObject;
        }

        private static GameObject Box(string name, Vector3 p, Vector3 size, Material material) => build.Box(name, p, size, material);
        private static GameObject CabBox(Transform car, string name, Vector3 local, Vector3 size, bool visible = true)
        {
            var geometry = new ExpansionGeometry(car, Output); var obj = geometry.Box(name, car.TransformPoint(local), size, steel);
            if (!visible) obj.GetComponent<Renderer>().enabled = false; return obj;
        }
        private static Transform Point(string name, Transform parent, Vector3 position, bool local)
        {
            var obj = new GameObject(name); obj.transform.SetParent(parent, false); if (local) obj.transform.localPosition = position; else obj.transform.position = position; return obj.transform;
        }
        private static void Ladder(string name, Transform parent, Vector3 bottom, float height, float yaw)
        {
            const string path = "Assets/_Project/Prefabs/IndustrialEscape/LadderRailingFloodLight/078_Ladder_low_Ladder_Railing_FLight_Mat_0_0.prefab";
            var obj = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), parent); obj.name = name; Undo.RegisterCreatedObjectUndo(obj, "Place wall ladder");
            obj.transform.localScale *= height / ExpansionGeometry.BoundsOf(obj).size.y; obj.transform.rotation = Quaternion.Euler(0, yaw, 0); ExpansionGeometry.Place(obj, bottom);
        }
        private static void BuildDuct()
        {
            const string directory = "Assets/_Project/Prefabs/IndustrialEscape/ModularAirDuctKit/";
            var corner = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(directory + "013_air_duct_sideways_90.prefab"), root);
            corner.name = "Return_Duct_90_Corner"; corner.transform.localScale = Vector3.one * .8f; corner.transform.rotation = Quaternion.Euler(0, 90, 0);
            // Measured open boundary loops of the original mesh, relative to its floor-centred prefab pivot.
            var portA = new Vector3(-.887f, .6f, 2.142f); var portB = new Vector3(2.0696f, .6f, -.95935f);
            corner.transform.position += new Vector3(-7.6f, 2.93f, 17.2f) - corner.transform.TransformPoint(portB);
            foreach (var f in corner.GetComponentsInChildren<MeshFilter>()) f.gameObject.AddComponent<MeshCollider>().sharedMesh = f.sharedMesh;
            var east = corner.transform.TransformPoint(portA); var south = corner.transform.TransformPoint(portB);
            DuctStraight(new Vector3(-4.05f, east.y, east.z), east);
            DuctStraight(south, new Vector3(-7.6f, south.y, 7.5f));
            foreach (float z in new[] { 8.2f, 11.6f, 15 })
            {
                foreach (float x in new[] { -8.62f, -6.58f }) build.Box("Return_Duct_Suspension", new Vector3(x, 4.22f, z), new Vector3(.025f, 1.56f, .025f), steel, false);
                build.Box("Return_Duct_Support_Crossbar", new Vector3(-7.6f, 2.4f, z), new Vector3(2.1f, .055f, .06f), steel, false);
            }
            Box("Lift_To_Duct_Threshold", new Vector3(-4.025f, 2.4f, east.z), new Vector3(.1f, .1f, 1.7f), steel);
        }
        private static void DuctStraight(Vector3 from, Vector3 to)
        {
            const string path = "Assets/_Project/Prefabs/IndustrialEscape/ModularAirDuctKit/014_air_duct_I.prefab";
            float length = Vector3.Distance(from, to); int count = Mathf.CeilToInt(length / 2.4f);
            for (int i = 0; i < count; i++)
            {
                var obj = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), root); obj.name = "Return_Duct_Straight";
                obj.transform.rotation = Quaternion.LookRotation(to - from, Vector3.up); obj.transform.localScale = new Vector3(.8f, .8f, length / count / 2.9444f);
                obj.transform.position = Vector3.Lerp(from, to, (i + .5f) / count) - Vector3.up * .48f;
                foreach (var f in obj.GetComponentsInChildren<MeshFilter>()) f.gameObject.AddComponent<MeshCollider>().sharedMesh = f.sharedMesh;
            }
        }
        private static void PrepareCabin()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(CabinPrefab) != null) return;
            var data = JsonUtility.FromJson<Interior>(File.ReadAllText(Path.GetFullPath("../../Temp/HubSources/LiftInterior.json")));
            var cage = data.parts.Where(p => p.name.StartsWith("ElevatorCage", StringComparison.Ordinal)).SelectMany(p => p.vertices).ToArray();
            var bounds = new Bounds(cage[0], Vector3.zero); foreach (var p in cage) bounds.Encapsulate(p);
            var scale = new Vector3(2.2f / bounds.size.x, 2.4f / bounds.size.y, 2.6f / bounds.size.z);
            var offset = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            string materials = LobbyDownloadedAssets.Output + "/";
            var metal = AssetDatabase.LoadAssetAtPath<Material>(materials + "M_Elevator_Metal.mat"); var dark = AssetDatabase.LoadAssetAtPath<Material>(materials + "M_Elevator_Dark.mat"); var lit = AssetDatabase.LoadAssetAtPath<Material>(materials + "M_Elevator_Indicator.mat");
            var preview = EditorSceneManager.NewPreviewScene(); var holder = new GameObject("LiftCabin_Map"); SceneManager.MoveGameObjectToScene(holder, preview);
            try
            {
                foreach (var part in data.parts)
                {
                    var vertices = part.vertices.Select(v => Vector3.Scale(v - offset, scale)).ToArray();
                    var triangles = new List<int>();
                    for (int i = 0; i < part.triangles.Length; i += 3)
                    {
                        if (part.name.StartsWith("ElevatorCage", StringComparison.Ordinal) && vertices[part.triangles[i]].y > 2.29f && vertices[part.triangles[i + 1]].y > 2.29f && vertices[part.triangles[i + 2]].y > 2.29f) continue;
                        triangles.Add(part.triangles[i]); triangles.Add(part.triangles[i + 1]); triangles.Add(part.triangles[i + 2]);
                    }
                    var mesh = new Mesh { name = part.name, indexFormat = vertices.Length > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
                    mesh.vertices = vertices; mesh.uv = part.uv; mesh.normals = part.normals.Select(n => new Vector3(n.x / scale.x, n.y / scale.y, n.z / scale.z).normalized).ToArray(); mesh.SetTriangles(triangles, 0); mesh.RecalculateBounds(); mesh.RecalculateTangents();
                    AssetDatabase.CreateAsset(mesh, Output + "/Meshes/Car_" + part.name + ".asset");
                    var obj = new GameObject(part.name); obj.transform.SetParent(holder.transform, false); obj.AddComponent<MeshFilter>().sharedMesh = mesh;
                    obj.AddComponent<MeshRenderer>().sharedMaterial = part.material == 2 ? lit : part.material == 3 || part.material == 4 ? dark : metal;
                }
                PrefabUtility.SaveAsPrefabAsset(holder, CabinPrefab);
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }
        private static void CutArchitecture(Bounds hole)
        {
            foreach (var filter in UnityEngine.Object.FindObjectsByType<MeshFilter>())
            {
                var renderer = filter.GetComponent<MeshRenderer>(); var mesh = filter.sharedMesh;
                if (renderer == null || mesh == null || mesh.subMeshCount != 1 || mesh.vertexCount % 24 != 0 || !renderer.bounds.Intersects(hole)) continue;
                CutCuboids(filter, hole);
            }
        }
        private static void CutCuboids(MeshFilter filter, Bounds hole) => CutFixedCuboids(filter, hole, build);

        internal static void CutFixedCuboids(MeshFilter filter, Bounds hole, ExpansionGeometry geometry)
        {
            var source = filter.sharedMesh; var points = source.vertices; var normals = source.normals; var oldUV = source.uv; var oldTriangles = source.triangles;
            var verts = new List<Vector3>(); var norms = new List<Vector3>(); var uv = new List<Vector2>(); var triangles = new List<int>(); bool changed = false;
            for (int start = 0; start < points.Length; start += 24)
            {
                var b = new Bounds(filter.transform.TransformPoint(points[start]), Vector3.zero); for (int i = 1; i < 24; i++) b.Encapsulate(filter.transform.TransformPoint(points[start + i]));
                var pieces = new List<Bounds>(); var min = Vector3.Max(b.min, hole.min); var max = Vector3.Min(b.max, hole.max);
                bool cut = max.x - min.x > .0001f && max.y - min.y > .0001f && max.z - min.z > .0001f;
                void Piece(Vector3 lo, Vector3 hi) { if (hi.x - lo.x > .0001f && hi.y - lo.y > .0001f && hi.z - lo.z > .0001f) pieces.Add(new Bounds((lo + hi) / 2, hi - lo)); }
                if (!cut) pieces.Add(b);
                else
                {
                    changed = true;
                    Piece(b.min, new Vector3(min.x, b.max.y, b.max.z)); Piece(new Vector3(max.x, b.min.y, b.min.z), b.max);
                    Piece(new Vector3(min.x, b.min.y, b.min.z), new Vector3(max.x, min.y, b.max.z)); Piece(new Vector3(min.x, max.y, b.min.z), new Vector3(max.x, b.max.y, b.max.z));
                    Piece(new Vector3(min.x, min.y, b.min.z), new Vector3(max.x, max.y, min.z)); Piece(new Vector3(min.x, min.y, max.z), new Vector3(max.x, max.y, b.max.z));
                }
                foreach (var span in pieces)
                {
                    int offsetIndex = verts.Count;
                    for (int i = start; i < start + 24; i++)
                    {
                        var old = filter.transform.TransformPoint(points[i]); var p = old;
                        if (cut) p = new Vector3(Mathf.Lerp(span.min.x, span.max.x, Mathf.InverseLerp(b.min.x, b.max.x, old.x)), Mathf.Lerp(span.min.y, span.max.y, Mathf.InverseLerp(b.min.y, b.max.y, old.y)), Mathf.Lerp(span.min.z, span.max.z, Mathf.InverseLerp(b.min.z, b.max.z, old.z)));
                        verts.Add(filter.transform.InverseTransformPoint(p)); norms.Add(normals[i]);
                        int face = start + (i - start) / 4 * 4;
                        var p0 = filter.transform.TransformPoint(points[face]); var e1 = filter.transform.TransformPoint(points[face + 1]) - p0; var e2 = filter.transform.TransformPoint(points[face + 2]) - p0; var d = p - p0;
                        float aa = Vector3.Dot(e1, e1), ab = Vector3.Dot(e1, e2), bb = Vector3.Dot(e2, e2), det = aa * bb - ab * ab;
                        uv.Add(!cut || Mathf.Abs(det) < .000001f ? oldUV[i] : oldUV[face] + (oldUV[face + 1] - oldUV[face]) * ((Vector3.Dot(d, e1) * bb - Vector3.Dot(d, e2) * ab) / det) + (oldUV[face + 2] - oldUV[face]) * ((Vector3.Dot(d, e2) * aa - Vector3.Dot(d, e1) * ab) / det));
                    }
                    foreach (int index in oldTriangles) if (index >= start && index < start + 24) triangles.Add(offsetIndex + index - start);
                }
            }
            if (!changed) return;
            var result = new Mesh(); result.SetVertices(verts); result.SetNormals(norms); result.SetUVs(0, uv); result.SetTriangles(triangles, 0); result.RecalculateBounds(); result.RecalculateTangents(); geometry.SaveMesh(filter, result, filter.name + "_ReturnOpening");
            var box = filter.GetComponent<BoxCollider>(); var collider = filter.GetComponent<MeshCollider>();
            if (box != null) box.enabled = false;
            if (box != null || collider != null) { if (collider == null) collider = filter.gameObject.AddComponent<MeshCollider>(); collider.sharedMesh = result; }
        }
        public static void BakeReflections()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Expected Edit mode.");
            var probes = GameObject.Find("Basement_Lift_And_Return").GetComponentsInChildren<ReflectionProbe>();
            foreach (var probe in probes) probe.customBakedTexture = null;
            foreach (var probe in probes)
            {
                string path = Output + "/" + probe.name + ".exr"; probe.renderDynamicObjects = true;
                if (!Lightmapping.BakeReflectionProbe(probe, path)) throw new InvalidOperationException("Reflection bake failed");
                AssetDatabase.ImportAsset(path); probe.customBakedTexture = AssetDatabase.LoadAssetAtPath<Cubemap>(path); probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Custom;
            }
            LobbyDecorationTools.BakeReflection(); EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        }

        [MenuItem("Scotoma/Map/Finish Interior Duct Collision")]
        public static void FinishInteriorCollision()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != EntranceLobbyBuilder.ScenePath || scene.isDirty) throw new InvalidOperationException("Expected saved lobby Edit mode.");
            ExpansionGeometry.Backup(scene, "ReturnInteriorCollision");
            var route = GameObject.Find("Basement_Lift_And_Return").transform;
            foreach (var filter in route.GetComponentsInChildren<MeshFilter>())
            {
                if (!filter.name.StartsWith("air_duct_", StringComparison.Ordinal) || filter.sharedMesh.name.StartsWith("Return_DoubleSurface_", StringComparison.Ordinal)) continue;
                string path = Output + "/Meshes/InsideCollision_" + filter.sharedMesh.name + ".asset";
                var inside = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (inside == null)
                {
                    inside = UnityEngine.Object.Instantiate(filter.sharedMesh); inside.name = "InsideCollision_" + filter.sharedMesh.name;
                    var tris = inside.triangles; for (int i = 0; i < tris.Length; i += 3) { int t = tris[i + 1]; tris[i + 1] = tris[i + 2]; tris[i + 2] = t; }
                    inside.triangles = tris; AssetDatabase.CreateAsset(inside, path);
                }
                filter.GetComponent<MeshCollider>().sharedMesh = inside;
            }
            var hole = new Bounds(new Vector3(-7.6f, 2.95f, 12.6f), new Vector3(2.2f, 1.1f, 10.4f));
            foreach (var collider in UnityEngine.Object.FindObjectsByType<BoxCollider>().Where(c => c.enabled && c.GetComponent<MeshFilter>() == null && c.bounds.Intersects(hole)).ToArray())
            {
                var b = collider.bounds; var lo = Vector3.Max(b.min, hole.min); var hi = Vector3.Min(b.max, hole.max);
                if (hi.x - lo.x < .0001f || hi.y - lo.y < .0001f || hi.z - lo.z < .0001f) continue;
                void Piece(Vector3 min, Vector3 max)
                {
                    if (max.x - min.x < .0001f || max.y - min.y < .0001f || max.z - min.z < .0001f) return;
                    var part = Undo.AddComponent<BoxCollider>(collider.gameObject);
                    part.center = collider.transform.InverseTransformPoint((min + max) / 2);
                    var size = collider.transform.InverseTransformVector(max - min); part.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z)); part.sharedMaterial = collider.sharedMaterial;
                }
                Undo.RecordObject(collider, "Open only the high duct passage"); collider.enabled = false;
                Piece(b.min, new Vector3(lo.x, b.max.y, b.max.z)); Piece(new Vector3(hi.x, b.min.y, b.min.z), b.max);
                Piece(new Vector3(lo.x, b.min.y, b.min.z), new Vector3(hi.x, lo.y, b.max.z)); Piece(new Vector3(lo.x, hi.y, b.min.z), new Vector3(hi.x, b.max.y, b.max.z));
                Piece(new Vector3(lo.x, lo.y, b.min.z), new Vector3(hi.x, hi.y, lo.z)); Piece(new Vector3(lo.x, lo.y, hi.z), new Vector3(hi.x, hi.y, b.max.z));
            }
            var strip = GameObject.Find("Lift_Roof_Left"); strip.transform.localPosition = new Vector3(-1.025f, 2.4f, 0); strip.transform.localScale = new Vector3(.15f, .1f, 2.6f);
            Physics.SyncTransforms(); AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        }

        [MenuItem("Scotoma/Map/Finish Machinery Hub Surfaces")]
        public static void FinishSurfaces()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != EntranceLobbyBuilder.ScenePath || scene.isDirty) throw new InvalidOperationException("Expected saved lobby Edit mode.");
            ExpansionGeometry.Backup(scene, "HubSurfaceFinish");
            root = GameObject.Find("Basement_Lift_And_Return").transform; build = new ExpansionGeometry(root, Output); steel = BasementHubTools.PaintedSteel();
            var oldSteel = AssetDatabase.LoadAssetAtPath<Material>(LobbyBasementTools.Output + "/M_Stair_Rail_Steel.mat");
            var hub = GameObject.Find("Electrical_Hub_16x14m");
            foreach (var renderer in hub.GetComponentsInChildren<Renderer>().Concat(root.GetComponentsInChildren<Renderer>()))
                renderer.sharedMaterials = renderer.sharedMaterials.Select(m => m == oldSteel ? steel : m).ToArray();
            string materialPath = Output + "/M_Return_Duct_Lit.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                material = new Material(AssetDatabase.LoadAssetAtPath<Material>(IndustrialEscapeAssets.Materials + "/ModularAirDuctKit/M_ModularAirDuctKit.mat")) { name = "M_Return_Duct_Lit", enableInstancing = true };
                material.SetFloat("_Cull", 2); ExpansionGeometry.Validate(material); AssetDatabase.CreateAsset(material, materialPath);
            }
            material.SetTexture("_MetallicGlossMap", null); material.SetFloat("_Metallic", .25f); material.SetFloat("_Smoothness", .28f);
            material.SetColor("_BaseColor", new Color(.45f, .48f, .46f)); ExpansionGeometry.Validate(material); EditorUtility.SetDirty(material);
            // Cull each side separately so interior lights use inward normals without coplanar duplicate drawing.
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>())
            {
                if (!filter.name.StartsWith("air_duct_", StringComparison.Ordinal) || filter.sharedMesh.name.StartsWith("Return_DoubleSurface_", StringComparison.Ordinal)) continue;
                var source = filter.sharedMesh; string path = Output + "/Meshes/Return_DoubleSurface_" + source.name + ".asset";
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (mesh == null)
                {
                    var vertices = source.vertices; var normals = source.normals; var sourceUV = source.uv; var original = source.triangles; int count = vertices.Length;
                    var indices = new int[original.Length * 2]; Array.Copy(original, indices, original.Length);
                    for (int i = 0; i < original.Length; i += 3) { indices[original.Length + i] = count + original[i]; indices[original.Length + i + 1] = count + original[i + 2]; indices[original.Length + i + 2] = count + original[i + 1]; }
                    mesh = new Mesh { name = "Return_DoubleSurface_" + source.name, indexFormat = count * 2 > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
                    mesh.vertices = vertices.Concat(vertices).ToArray(); mesh.normals = normals.Concat(normals.Select(n => -n)).ToArray(); mesh.uv = sourceUV.Concat(sourceUV).ToArray(); mesh.triangles = indices; mesh.RecalculateBounds(); mesh.RecalculateTangents(); AssetDatabase.CreateAsset(mesh, path);
                }
                filter.sharedMesh = mesh; filter.GetComponent<Renderer>().sharedMaterial = material;
            }
            var fixture = GameObject.Find("Hub_Fluorescent_0");
            if (root.Find("Return_Fixture_0") == null)
            {
                var positions = new[] { new Vector3(-12.5f, -.31f, 18.1f), new Vector3(-9, -.31f, 18.1f), new Vector3(-5.5f, -.31f, 18.1f), new Vector3(-3.4f, -.31f, 16.7f), new Vector3(-7.6f, 3.36f, 9), new Vector3(-7.6f, 3.36f, 12.5f), new Vector3(-7.6f, 3.36f, 16), new Vector3(-6.8f, 3.36f, 19.3f) };
                for (int i = 0; i < positions.Length; i++)
                {
                    var copy = UnityEngine.Object.Instantiate(fixture, root); copy.name = "Return_Fixture_" + i; BasementHubTools.Center(copy, positions[i]); Undo.RegisterCreatedObjectUndo(copy, "Place return-route light fixture");
                    if (i < 4)
                    {
                        var b = ExpansionGeometry.BoundsOf(copy);
                        foreach (float x in new[] { b.center.x - .35f, b.center.x + .35f }) build.Box("Return_Fixture_Hanger", new Vector3(x, (b.max.y - .2f) / 2, b.center.z), new Vector3(.014f, -.2f - b.max.y, .014f), steel, false);
                    }
                }
            }
            foreach (var light in root.GetComponentsInChildren<Light>())
                if (light.name.StartsWith("Return_Duct_", StringComparison.Ordinal)) { light.type = LightType.Point; light.intensity = .12f; light.range = 2.8f; light.shadows = LightShadows.None; }
            foreach (var probe in root.GetComponentsInChildren<ReflectionProbe>()) if (probe.name.StartsWith("Return_", StringComparison.Ordinal)) probe.intensity = .35f;
            foreach (var fuse in hub.GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith("Hub_Spare_Fuse_", StringComparison.Ordinal)))
                if (fuse.childCount == 0) foreach (float side in new[] { -1f, 1f })
                {
                    var cap = GameObject.CreatePrimitive(PrimitiveType.Cylinder); cap.name = "Fuse_Metal_End"; cap.transform.SetParent(fuse, false); cap.transform.localPosition = Vector3.up * side;
                    cap.transform.localScale = new Vector3(1.04f, .1f, 1.04f); cap.GetComponent<Renderer>().sharedMaterial = steel; UnityEngine.Object.DestroyImmediate(cap.GetComponent<Collider>()); Undo.RegisterCreatedObjectUndo(cap, "Finish spare fuse");
                }
            AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        }
    }
}
