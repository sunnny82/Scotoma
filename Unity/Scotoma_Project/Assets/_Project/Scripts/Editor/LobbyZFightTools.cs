using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Scotoma.EditorScripts
{
    /// <summary>Subtracts duplicate rectangular render surfaces. Original collision meshes remain unchanged.</summary>
    public static class LobbyZFightTools
    {
        private const string Output = "Assets/_Project/Materials/EntranceLobby/SurfaceRepair";
        private sealed class Source
        {
            public MeshFilter filter;
            public MeshRenderer renderer;
            public Vector3[] vertices, normals;
            public Vector2[] uv;
            public int[] triangles;
            public readonly List<Face> faces = new List<Face>();
            public bool changed;
        }
        private sealed class Face
        {
            public Source source;
            public int start, axis, u, v, priority;
            public float plane;
            public Rect rect;
            public List<Rect> pieces;
        }

        [MenuItem("Scotoma/Map/Repair Lobby Coplanar Surfaces")]
        public static void Apply() => Repair("Lobby_Surface_Repair_Final");

        public static void RepairRearService() => Repair("Rear_Service_Surface_Repair");

        private static void Repair(string markerName)
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != EntranceLobbyBuilder.ScenePath || scene.isDirty)
                throw new InvalidOperationException("Open the saved Entrance_Lobby in Edit mode.");
            if (GameObject.Find(markerName) != null) throw new InvalidOperationException("Surface repair already applied; preserve manual edits.");
            var sources = new List<Source>(); var groups = new Dictionary<(int, int, int), List<Face>>();
            foreach (var renderer in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!renderer.enabled || !renderer.gameObject.activeInHierarchy || renderer.sharedMaterials.Length != 1 || IsMoving(renderer.transform)) continue;
                if (renderer.sharedMaterial == null || renderer.sharedMaterial.renderQueue > 2500 || renderer.transform.root.name == "Lobby_Explorer") continue;
                if (renderer.transform.parent != null && renderer.transform.parent.name == "09_Exterior_Context") continue;
                var filter = renderer.GetComponent<MeshFilter>(); var mesh = filter == null ? null : filter.sharedMesh;
                if (mesh == null || !AssetDatabase.GetAssetPath(mesh).StartsWith("Assets/_Project/Materials/EntranceLobby/", StringComparison.Ordinal)) continue;
                var oldVertices = mesh.vertices; var oldTriangles = mesh.triangles; var oldNormals = mesh.normals; var oldUv = mesh.uv;
                if (oldTriangles.Length % 6 != 0 || oldNormals.Length != oldVertices.Length || oldUv.Length != oldVertices.Length) continue;
                // Unity's built-in Cube interleaves the top/back vertex indices. Recover each quad from its triangle pair.
                var vList = new List<Vector3>(); var nList = new List<Vector3>(); var uvList = new List<Vector2>(); var tList = new List<int>(); bool quads = true;
                for (int t = 0; t < oldTriangles.Length && quads; t += 6)
                {
                    var indices = oldTriangles.Skip(t).Take(6).Distinct().ToArray();
                    if (indices.Length != 4 || indices.Any(i => Vector3.Dot(oldNormals[i], oldNormals[indices[0]]) < .99999f)) { quads = false; break; }
                    int offset = vList.Count;
                    foreach (int i in indices) { vList.Add(oldVertices[i]); nList.Add(oldNormals[i]); uvList.Add(oldUv[i]); }
                    for (int j = 0; j < 6; j++) tList.Add(offset + Array.IndexOf(indices, oldTriangles[t + j]));
                }
                if (!quads) continue;
                var vertices = vList.ToArray(); var triangles = tList.ToArray();
                var source = new Source { filter = filter, renderer = renderer, vertices = vertices, normals = nList.ToArray(), uv = uvList.ToArray(), triangles = triangles };
                sources.Add(source);
                for (int start = 0; start < vertices.Length; start += 4)
                {
                    var face = new Face { source = source, start = start, axis = -1 }; source.faces.Add(face);
                    var p = new Vector3[4]; for (int i = 0; i < 4; i++) p[i] = filter.transform.TransformPoint(vertices[start + i]);
                    var normal = filter.transform.localToWorldMatrix.inverse.transpose.MultiplyVector(source.normals[start]).normalized;
                    int axis = Mathf.Abs(normal.x) > .99999f ? 0 : Mathf.Abs(normal.y) > .99999f ? 1 : Mathf.Abs(normal.z) > .99999f ? 2 : -1;
                    if (axis < 0) continue;
                    int u = (axis + 1) % 3, v = (axis + 2) % 3;
                    float x0 = p.Min(q => q[u]), x1 = p.Max(q => q[u]), y0 = p.Min(q => q[v]), y1 = p.Max(q => q[v]);
                    if (x1 - x0 < .00001f || y1 - y0 < .00001f || p.Any(q => Mathf.Abs(q[axis] - p[0][axis]) > .00001f ||
                        (Mathf.Abs(q[u] - x0) > .00001f && Mathf.Abs(q[u] - x1) > .00001f) || (Mathf.Abs(q[v] - y0) > .00001f && Mathf.Abs(q[v] - y1) > .00001f))) continue;
                    face.axis = axis; face.u = u; face.v = v; face.plane = p[0][axis]; face.rect = Rect.MinMaxRect(x0, y0, x1, y1); face.priority = Priority(renderer.name);
                    face.pieces = new List<Rect> { face.rect };
                    var key = (axis, normal[axis] > 0 ? 1 : -1, Mathf.RoundToInt(face.plane * 10000));
                    if (!groups.TryGetValue(key, out var group)) { group = new List<Face>(); groups.Add(key, group); } group.Add(face);
                }
            }
            int removedRegions = 0;
            foreach (var group in groups.Values)
            {
                var ordered = group.OrderByDescending(f => f.priority).ThenBy(f => PathOf(f.source.filter.transform), StringComparer.Ordinal).ThenBy(f => f.start).ToArray();
                for (int i = 0; i < ordered.Length; i++)
                    for (int j = 0; j < i && ordered[i].pieces.Count != 0; j++)
                    {
                        var face = ordered[i]; var cover = ordered[j];
                        if (Mathf.Abs(face.plane - cover.plane) > .00005f) continue;
                        var next = new List<Rect>(); bool changed = false;
                        foreach (var piece in face.pieces) changed |= Subtract(piece, cover.rect, next);
                        if (!changed) continue;
                        face.pieces = next; face.source.changed = true; removedRegions++;
                    }
            }
            ExpansionGeometry.Backup(scene, "LobbySurfaceRepair");
            var oldMarker = GameObject.Find("Lobby_Surface_Repair");
            if (oldMarker != null && oldMarker.transform.childCount == 0 && oldMarker.GetComponents<Component>().Length == 1) Undo.DestroyObjectImmediate(oldMarker);
            var marker = new GameObject(markerName); Undo.RegisterCreatedObjectUndo(marker, "Repair overlapping map surfaces");
            var build = new ExpansionGeometry(marker.transform, Output); int meshes = 0;
            foreach (var source in sources.Where(s => s.changed))
            {
                var vertices = new List<Vector3>(); var normals = new List<Vector3>(); var uv = new List<Vector2>(); var triangles = new List<int>();
                foreach (var face in source.faces)
                {
                    var pieces = face.axis < 0 ? new List<Rect> { default } : face.pieces;
                    foreach (var piece in pieces)
                    {
                        int offset = vertices.Count, f = face.start;
                        var p0 = source.filter.transform.TransformPoint(source.vertices[f]);
                        var e1 = source.filter.transform.TransformPoint(source.vertices[f + 1]) - p0;
                        var e2 = source.filter.transform.TransformPoint(source.vertices[f + 2]) - p0;
                        float aa = Vector3.Dot(e1, e1), ab = Vector3.Dot(e1, e2), bb = Vector3.Dot(e2, e2), det = aa * bb - ab * ab;
                        for (int i = 0; i < 4; i++)
                        {
                            var old = source.filter.transform.TransformPoint(source.vertices[f + i]); var p = old;
                            if (face.axis >= 0) { p[face.u] = Mathf.Lerp(piece.xMin, piece.xMax, Mathf.InverseLerp(face.rect.xMin, face.rect.xMax, old[face.u])); p[face.v] = Mathf.Lerp(piece.yMin, piece.yMax, Mathf.InverseLerp(face.rect.yMin, face.rect.yMax, old[face.v])); }
                            var d = p - p0;
                            vertices.Add(source.filter.transform.InverseTransformPoint(p)); normals.Add(source.normals[f + i]);
                            uv.Add(Mathf.Abs(det) < .00000001f ? source.uv[f + i] : source.uv[f] + (source.uv[f + 1] - source.uv[f]) * ((Vector3.Dot(d, e1) * bb - Vector3.Dot(d, e2) * ab) / det) + (source.uv[f + 2] - source.uv[f]) * ((Vector3.Dot(d, e2) * aa - Vector3.Dot(d, e1) * ab) / det));
                        }
                        for (int i = 0; i < 6; i++) triangles.Add(offset + source.triangles[f / 4 * 6 + i] - f);
                    }
                }
                var mesh = new Mesh { indexFormat = vertices.Count > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
                mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetUVs(0, uv); mesh.SetTriangles(triangles, 0); mesh.RecalculateBounds(); if (vertices.Count != 0) mesh.RecalculateTangents();
                Undo.RecordObject(source.filter, "Remove duplicate render faces"); build.SaveMesh(source.filter, mesh, source.filter.name + "_SurfaceRepair");
                if (vertices.Count == 0) { Undo.RecordObject(source.renderer, "Hide fully buried renderer"); source.renderer.enabled = false; }
                meshes++;
            }
            int lights = SeparateLights();
            AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Debug.Log($"SCOTOMA surface repair: {meshes} derived render meshes, {removedRegions} overlap regions, {lights} paired fixtures separated; collision meshes unchanged.");
        }

        private static bool Subtract(Rect a, Rect b, List<Rect> output)
        {
            float x0 = Mathf.Max(a.xMin, b.xMin), x1 = Mathf.Min(a.xMax, b.xMax), y0 = Mathf.Max(a.yMin, b.yMin), y1 = Mathf.Min(a.yMax, b.yMax);
            if (x1 - x0 < .00001f || y1 - y0 < .00001f) { output.Add(a); return false; }
            Add(output, a.xMin, a.yMin, x0, a.yMax); Add(output, x1, a.yMin, a.xMax, a.yMax);
            Add(output, x0, a.yMin, x1, y0); Add(output, x0, y1, x1, a.yMax); return true;
        }
        private static void Add(List<Rect> output, float x0, float y0, float x1, float y1) { if (x1 - x0 > .00001f && y1 - y0 > .00001f) output.Add(Rect.MinMaxRect(x0, y0, x1, y1)); }
        private static int Priority(string n) => n.Contains("Trim") || n.Contains("Baseboard") || n.Contains("Tile") || n.Contains("Dado") ? 30 : n.Contains("Floor") ? 20 : n.Contains("Wall") ? 15 : n.Contains("Ceiling") || n.Contains("Roof") ? 10 : 0;
        private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
        private static bool IsMoving(Transform target)
        {
            for (var t = target; t != null; t = t.parent)
                if (t.name == "Map_Lift_Car" || t.name.Contains("Hatch") || t.name.Contains("Ladder") || t.name.StartsWith("Steel_Stair_", StringComparison.Ordinal) ||
                    t.name.StartsWith("Door_", StringComparison.Ordinal) || t.name.StartsWith("Elevator_Door_", StringComparison.Ordinal) ||
                    t.name.StartsWith("LeftOutsideDoor", StringComparison.Ordinal) || t.name.StartsWith("RightOutsideDoor", StringComparison.Ordinal) || t.name == "Gate_Leaf" ||
                    t.GetComponent<Animator>() != null || t.GetComponent<Animation>() != null || t.GetComponent<Rigidbody>() != null || t.GetComponent<MonoBehaviour>() != null) return true;
            return false;
        }
        private static int SeparateLights()
        {
            var parent = GameObject.Find("Lobby_Downloaded_Details").transform; int count = 0;
            foreach (int i in new[] { 16, 18 })
            {
                var a = parent.Find("Fluorescent_Asset_" + i); var b = parent.Find("Fluorescent_Asset_" + (i + 1));
                if (a == null || b == null) continue;
                var ba = ExpansionGeometry.BoundsOf(a.gameObject); var bb = ExpansionGeometry.BoundsOf(b.gameObject);
                if (Vector3.Distance(ba.center, bb.center) > .1f) continue;
                float center = (ba.center.z + bb.center.z) * .5f;
                Undo.RecordObject(a, "Separate overlapping light housings"); Undo.RecordObject(b, "Separate overlapping light housings");
                a.position += Vector3.forward * (center - .16f - ba.center.z); b.position += Vector3.forward * (center + .16f - bb.center.z); count += 2;
            }
            return count;
        }

        [MenuItem("Scotoma/Map/Finish Surface Separation Details")]
        public static void FinishPrecisionDetails()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != EntranceLobbyBuilder.ScenePath || scene.isDirty)
                throw new InvalidOperationException("Open the saved lobby in Edit mode.");
            ExpansionGeometry.Backup(scene, "LobbySurfacePrecision");
            var marker = GameObject.Find("Lobby_Surface_Repair_Final");
            if (marker == null) throw new InvalidOperationException("Apply the main surface repair first.");
            var build = new ExpansionGeometry(marker.transform, Output); int count = 0;
            foreach (var renderer in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                bool post = renderer.transform.root.name == "Lobby_Basement_Stairs" && renderer.name == "Stair_Railing_Post";
                bool bridge = renderer.name == "Lift_To_Duct_Threshold";
                if (!renderer.enabled || (!post && !bridge)) continue;
                var filter = renderer.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null || filter.sharedMesh.name.EndsWith("_RenderSeparated", StringComparison.Ordinal)) continue;
                var mesh = UnityEngine.Object.Instantiate(filter.sharedMesh); var points = mesh.vertices; float center = renderer.bounds.center.x;
                for (int i = 0; i < points.Length; i++)
                {
                    var p = filter.transform.TransformPoint(points[i]);
                    if (post) p.x += p.x < center ? -.003f : .003f;
                    else p.y -= .006f;
                    points[i] = filter.transform.InverseTransformPoint(p);
                }
                mesh.vertices = points; mesh.RecalculateBounds(); mesh.RecalculateTangents();
                Undo.RecordObject(filter, "Separate rail and bridge render surfaces"); build.SaveMesh(filter, mesh, renderer.name + "_RenderSeparated"); count++;
            }
            AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Debug.Log($"SCOTOMA separated {count} rail/threshold render meshes; collision preserved.");
        }
    }
}
