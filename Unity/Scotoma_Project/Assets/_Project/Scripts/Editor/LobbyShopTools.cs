using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Scotoma.EditorScripts
{
    /// <summary>One-time east-side shop extension using the user's imported store furniture.</summary>
    public static class LobbyShopTools
    {
        public const string Output = "Assets/_Project/Materials/EntranceLobby/ConvenienceStore";
        public const string Source = "Assets/RetroStyleGames/GasStation";

        [MenuItem("Scotoma/Map/Build East Convenience Store")]
        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != EntranceLobbyBuilder.ScenePath || scene.isDirty)
                throw new InvalidOperationException("Open the saved lobby in Edit mode.");
            if (GameObject.Find("Lobby_Convenience_Store") != null || AssetDatabase.IsValidFolder(Output))
                throw new InvalidOperationException("The shop already exists; inspect and edit the current layout.");
            foreach (string name in new[] { "Shelf", "ShopCounter", "CashRegister", "IceFreezer", "FoodCan", "SodaCan", "WaterBottle" })
                if (AssetDatabase.LoadAssetAtPath<GameObject>(Source + "/Prefabs/P_RSG_" + name + ".prefab") == null)
                    throw new InvalidOperationException("Import the free store pack first: " + name);
            ExpansionGeometry.Backup(scene, "ConvenienceStore");
            var root = new GameObject("Lobby_Convenience_Store").transform;
            Undo.RegisterCreatedObjectUndo(root.gameObject, "Build east convenience store");
            var build = new ExpansionGeometry(root, Output);
            var wall = GameObject.Find("East_Outer_Wall_Continuous").GetComponent<Renderer>().sharedMaterial;
            var floor = GameObject.Find("Lobby_Floor").GetComponent<Renderer>().sharedMaterial;
            var steel = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/EntranceLobby/FacilityStyle/M_Lobby_Facility_Steel.mat");
            var tiles = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/EntranceLobby/FacilityStyle/M_Lobby_Facility_Wainscot.mat");
            var glass = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/EntranceLobby/Decor/M_Lobby_Clock_Glass.mat");

            // Cut the actual wall and its combined finishing meshes, including collision geometry.
            var filters = UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None)
                .Where(f => f.sharedMesh != null && f.sharedMesh.vertexCount % 24 == 0 &&
                    (f.name == "East_Outer_Wall_Continuous" || f.name == "East_Baseboard_Continuous" || f.name.StartsWith("Lobby2_Architectural_Finish", StringComparison.Ordinal))).ToArray();
            foreach (var filter in filters)
            {
                build.CutEastOpening(filter, 2, 4, 0, 2.5f);
                build.CutEastOpening(filter, 4.8f, 8.2f, .75f, 2.5f);
            }
            build.Box("Shop_Floor_8x10m", new Vector3(14.3f, -.15f, 4), new Vector3(8, .3f, 10), floor, true, 1.2f);
            build.Box("Shop_Ceiling", new Vector3(14.3f, 3.25f, 4), new Vector3(8.6f, .3f, 10.6f), wall);
            build.Box("Shop_East_Wall", new Vector3(18.45f, 1.55f, 4), new Vector3(.3f, 3.1f, 10.6f), wall);
            build.Box("Shop_North_Wall", new Vector3(14.3f, 1.55f, 9.15f), new Vector3(8, 3.1f, .3f), wall);
            // South shopfront: glazing above a solid sill, inside the requested 8 x 10 m room.
            build.Box("Shop_South_Sill", new Vector3(14.3f, .4f, -1.15f), new Vector3(8, .8f, .3f), wall);
            build.Box("Shop_South_Header", new Vector3(14.3f, 2.85f, -1.15f), new Vector3(8, .5f, .3f), wall);
            foreach (float x in new[] { 10.45f, 14.3f, 18.15f })
                build.Box("Shop_Window_Post", new Vector3(x, 1.7f, -1.15f), new Vector3(.12f, 1.8f, .3f), steel);
            foreach (float x in new[] { 12.375f, 16.225f })
                build.Box("Shop_South_Glass", new Vector3(x, 1.7f, -1.15f), new Vector3(3.73f, 1.8f, .025f), glass);
            foreach (float z in new[] { 2.025f, 3.975f })
                build.Box("Shop_Door_Jamb", new Vector3(10.15f, 1.25f, z), new Vector3(.36f, 2.5f, .05f), steel);
            build.Box("Shop_Door_Lintel", new Vector3(10.15f, 2.475f, 3), new Vector3(.36f, .05f, 1.9f), steel);
            build.Box("Shop_Door_Threshold", new Vector3(10.15f, .012f, 3), new Vector3(.65f, .024f, 1.85f), steel);
            build.Box("Shop_Lobby_Window", new Vector3(10.15f, 1.615f, 6.5f), new Vector3(.024f, 1.67f, 3.28f), glass);
            foreach (float z in new[] { 4.83f, 8.17f })
                build.Box("Shop_Lobby_Window_Post", new Vector3(10.15f, 1.625f, z), new Vector3(.35f, 1.75f, .06f), steel);
            foreach (float y in new[] { .775f, 2.475f })
                build.Box("Shop_Lobby_Window_Rail", new Vector3(10.15f, y, 6.5f), new Vector3(.35f, .05f, 3.28f), steel);
            build.Box("Shop_North_Dado", new Vector3(14.3f, .65f, 8.975f), new Vector3(7.96f, 1.3f, .035f), tiles, false, .8f);
            build.Box("Shop_East_Dado", new Vector3(18.275f, .65f, 4), new Vector3(.035f, 1.3f, 9.96f), tiles, false, .8f);

            var counter = Model("ShopCounter", "Shop_Checkout_Counter", root, new Vector3(11.7f, 0, .5f), 90);
            Model("CashRegister", "Shop_Cash_Register", root, new Vector3(11.7f, ExpansionGeometry.BoundsOf(counter).max.y + .003f, .5f), 90, false);
            foreach (float x in new[] { 12.1f, 14.1f }) Model("IceFreezer", "Shop_Ice_Freezer", root, new Vector3(x, 0, 8.25f), 0);
            int shelfIndex = 0, stockCount = 0;
            foreach (float x in new[] { 13.3f, 16.3f }) foreach (float z in new[] { 3, 4.25f, 5.5f })
            {
                var shelf = Model("Shelf", "Shop_Double_Sided_Shelf_" + shelfIndex, root, new Vector3(x, 0, z), 90);
                // Heights measured from the imported shelf mesh, rather than estimated from its bounds.
                int tier = 0;
                foreach (float y in new[] { .224f, .624f, 1.024f, 1.424f })
                {
                    foreach (float side in new[] { -.22f, .22f }) for (int i = 0; i < 3; i++)
                    {
                        string product = new[] { "SodaCan", "FoodCan", "WaterBottle" }[(shelfIndex + tier + i) % 3];
                        var p = shelf.transform.TransformPoint(new Vector3((i - 1) * .35f, y, side));
                        Model(product, "Shop_Product_" + stockCount++, root, p, 90, false);
                    }
                    tier++;
                }
                shelfIndex++;
            }
            var fixtureSource = GameObject.Find("Lobby_Downloaded_Details").transform.Cast<Transform>()
                .First(t => t.name.StartsWith("Fluorescent_Asset_", StringComparison.Ordinal));
            foreach (float x in new[] { 12.8f, 16.5f }) foreach (float z in new[] { 2, 6.5f })
            {
                var fixture = UnityEngine.Object.Instantiate(fixtureSource.gameObject, root);
                fixture.name = "Shop_Fluorescent_Housing";
                Undo.RegisterCreatedObjectUndo(fixture, "Add shop light fixture");
                ExpansionGeometry.Place(fixture, new Vector3(x, 2.96f, z));
                build.Light("Shop_Ceiling_Light", new Vector3(x, 2.9f, z), new Color(.66f, .76f, .73f), 2.8f, 5.5f, z < 3);
            }
            build.Reflection("Shop_Reflection", new Vector3(14.3f, 1.5f, 4), new Vector3(8, 3.1f, 10));
            Physics.SyncTransforms(); AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene); Selection.activeGameObject = root.gameObject;
            Debug.Log("SCOTOMA: 8x10m shop connected through east wall; six double-sided shelves and " + stockCount + " static products.");
        }

        private static GameObject Model(string part, string name, Transform parent, Vector3 floor, float yaw, bool collision = true)
        {
            var obj = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Source + "/Prefabs/P_RSG_" + part + ".prefab"), parent);
            obj.name = name; Undo.RegisterCreatedObjectUndo(obj, "Place store furniture");
            obj.transform.rotation = Quaternion.Euler(0, yaw, 0);
            foreach (var r in obj.GetComponentsInChildren<Renderer>())
            {
                r.sharedMaterials = r.sharedMaterials.Select(Material).ToArray();
                r.reflectionProbeUsage = ReflectionProbeUsage.Simple;
            }
            foreach (var c in obj.GetComponentsInChildren<Collider>()) UnityEngine.Object.DestroyImmediate(c);
            ExpansionGeometry.Place(obj, floor);
            if (collision) ExpansionGeometry.AddBox(obj);
            foreach (var t in obj.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = true;
            return obj;
        }

        private static Material Material(Material source)
        {
            string path = Output + "/" + source.name + "_URP.mat";
            var result = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (result != null) return result;
            result = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = source.name + "_URP", enableInstancing = true };
            result.SetTexture("_BaseMap", source.GetTexture("_Base_Color_Map"));
            result.SetTexture("_BumpMap", source.GetTexture("_Normal_Map"));
            result.SetTexture("_MetallicGlossMap", source.GetTexture("_Metallic_AO_Smoothness_Map"));
            result.SetColor("_BaseColor", new Color(.84f, .86f, .84f));
            result.SetFloat("_Metallic", 1); result.SetFloat("_Smoothness", .45f); result.SetFloat("_BumpScale", .65f);
            ExpansionGeometry.Validate(result); AssetDatabase.CreateAsset(result, path); return result;
        }
    }

    /// <summary>Editor-only primitives and conservative cuboid cuts for lobby extensions.</summary>
    internal sealed class ExpansionGeometry
    {
        public readonly Transform Root;
        public readonly string Output;
        private int meshId;
        public ExpansionGeometry(Transform root, string output) { Root = root; Output = output; LobbyAssetMaterials.Folder(output + "/Meshes"); }
        public static void Backup(Scene scene, string tag)
        {
            File.Copy(scene.path, "Temp/" + tag + "_DiskBefore.unity", true);
            if (!EditorSceneManager.SaveScene(scene, "Temp/" + tag + "_LiveBefore.unity", true)) throw new IOException("Scene backup failed.");
            foreach (var obj in scene.GetRootGameObjects()) Undo.RegisterFullObjectHierarchyUndo(obj, tag);
        }
        public GameObject Box(string name, Vector3 p, Vector3 size, Material material, bool collision = true, float tile = 1)
        {
            if (material == null) throw new InvalidOperationException("Missing material for " + name);
            var obj = GameObject.CreatePrimitive(PrimitiveType.Cube); obj.name = name;
            Undo.RegisterCreatedObjectUndo(obj, "Build lobby extension"); obj.transform.SetParent(Root, false);
            obj.transform.position = p; obj.transform.localScale = size; obj.GetComponent<Renderer>().sharedMaterial = material; obj.isStatic = true;
            if (!collision) UnityEngine.Object.DestroyImmediate(obj.GetComponent<Collider>());
            var filter = obj.GetComponent<MeshFilter>(); var mesh = UnityEngine.Object.Instantiate(filter.sharedMesh);
            var v = mesh.vertices; var n = mesh.normals; var uv = mesh.uv;
            for (int i = 0; i < v.Length; i++) uv[i] = UV(obj.transform.TransformPoint(v[i]) / tile, obj.transform.TransformDirection(n[i]));
            mesh.uv = uv; mesh.RecalculateTangents(); SaveMesh(filter, mesh, name); return obj;
        }
        public void SaveMesh(MeshFilter filter, Mesh mesh, string name)
        {
            mesh.name = name; string path = AssetDatabase.GenerateUniqueAssetPath(Output + "/Meshes/" + meshId++ + "_" + name + ".asset");
            AssetDatabase.CreateAsset(mesh, path); filter.sharedMesh = mesh;
        }
        private static Vector2 UV(Vector3 p, Vector3 n) => Mathf.Abs(n.y) > .5f ? new Vector2(p.x, p.z) : Mathf.Abs(n.x) > .5f ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y);
        public void CutEastOpening(MeshFilter filter, float zMin, float zMax, float yMin, float yMax)
        {
            var source = filter.sharedMesh;
            if (source.subMeshCount != 1 || source.vertexCount % 24 != 0) throw new InvalidOperationException("Unexpected cuboid batch " + filter.name);
            var points = source.vertices; var normals = source.normals; var oldUV = source.uv; var indices = source.triangles;
            var vertices = new List<Vector3>(); var outputNormals = new List<Vector3>(); var uv = new List<Vector2>(); var triangles = new List<int>(); bool changed = false;
            for (int start = 0; start < points.Length; start += 24)
            {
                var b = new Bounds(filter.transform.TransformPoint(points[start]), Vector3.zero);
                for (int i = 1; i < 24; i++) b.Encapsulate(filter.transform.TransformPoint(points[start + i]));
                bool cut = b.min.x > 9.7f && b.max.x < 10.45f && b.max.z > zMin && b.min.z < zMax && b.max.y > yMin && b.min.y < yMax;
                var spans = new List<Bounds>();
                if (!cut) spans.Add(b);
                else
                {
                    changed = true;
                    Span(spans, b.min.x, b.max.x, b.min.y, b.max.y, b.min.z, Mathf.Min(zMin, b.max.z));
                    Span(spans, b.min.x, b.max.x, b.min.y, b.max.y, Mathf.Max(zMax, b.min.z), b.max.z);
                    Span(spans, b.min.x, b.max.x, b.min.y, Mathf.Min(yMin, b.max.y), Mathf.Max(zMin, b.min.z), Mathf.Min(zMax, b.max.z));
                    Span(spans, b.min.x, b.max.x, Mathf.Max(yMax, b.min.y), b.max.y, Mathf.Max(zMin, b.min.z), Mathf.Min(zMax, b.max.z));
                }
                foreach (var span in spans)
                {
                    int offset = vertices.Count;
                    for (int i = start; i < start + 24; i++)
                    {
                        var p = filter.transform.TransformPoint(points[i]);
                        if (cut) p = new Vector3(Mathf.Lerp(span.min.x, span.max.x, Mathf.InverseLerp(b.min.x, b.max.x, p.x)), Mathf.Lerp(span.min.y, span.max.y, Mathf.InverseLerp(b.min.y, b.max.y, p.y)), Mathf.Lerp(span.min.z, span.max.z, Mathf.InverseLerp(b.min.z, b.max.z, p.z)));
                        vertices.Add(filter.transform.InverseTransformPoint(p)); outputNormals.Add(normals[i]);
                        uv.Add(cut ? UV(p, filter.transform.TransformDirection(normals[i])) : oldUV[i]);
                    }
                    foreach (int index in indices) if (index >= start && index < start + 24) triangles.Add(offset + index - start);
                }
            }
            if (!changed) return;
            var mesh = new Mesh(); mesh.SetVertices(vertices); mesh.SetNormals(outputNormals); mesh.SetUVs(0, uv); mesh.SetTriangles(triangles, 0); mesh.RecalculateBounds(); mesh.RecalculateTangents();
            SaveMesh(filter, mesh, filter.name + "_ShopOpening");
            var box = filter.GetComponent<BoxCollider>(); var collider = filter.GetComponent<MeshCollider>();
            if (box != null) { box.enabled = false; if (collider == null) collider = filter.gameObject.AddComponent<MeshCollider>(); }
            if (collider != null) collider.sharedMesh = mesh;
        }
        private static void Span(List<Bounds> spans, float x0, float x1, float y0, float y1, float z0, float z1)
        {
            if (x1 - x0 > .0001f && y1 - y0 > .0001f && z1 - z0 > .0001f)
                spans.Add(new Bounds(new Vector3((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), new Vector3(x1 - x0, y1 - y0, z1 - z0)));
        }
        public void Light(string name, Vector3 p, Color color, float intensity, float range, bool shadows)
        {
            var light = new GameObject(name).AddComponent<Light>(); Undo.RegisterCreatedObjectUndo(light.gameObject, "Light lobby extension"); light.transform.SetParent(Root, false);
            light.transform.position = p; light.transform.rotation = Quaternion.Euler(90, 0, 0); light.type = LightType.Spot; light.spotAngle = 112; light.innerSpotAngle = 75;
            light.color = color; light.intensity = intensity; light.range = range; light.shadows = shadows ? LightShadows.Soft : LightShadows.None; light.shadowBias = .03f; light.shadowNormalBias = .15f;
        }
        public void Reflection(string name, Vector3 center, Vector3 size)
        {
            var probe = new GameObject(name).AddComponent<ReflectionProbe>(); probe.transform.SetParent(Root, false); probe.transform.position = center; probe.size = size;
            probe.mode = ReflectionProbeMode.Custom; probe.boxProjection = true; probe.blendDistance = .2f; probe.resolution = 128; probe.nearClipPlane = .05f;
            probe.clearFlags = ReflectionProbeClearFlags.SolidColor; probe.backgroundColor = new Color(.025f, .035f, .04f);
        }
        public static Bounds BoundsOf(GameObject obj) => LobbyDownloadedDetailsTools.BoundsOf(obj);
        public static void Place(GameObject obj, Vector3 floor) { var b = BoundsOf(obj); obj.transform.position += floor - new Vector3(b.center.x, b.min.y, b.center.z); }
        public static void AddBox(GameObject obj)
        {
            var b = BoundsOf(obj); var box = obj.AddComponent<BoxCollider>(); box.center = obj.transform.InverseTransformPoint(b.center);
            var local = obj.transform.InverseTransformVector(b.size); box.size = new Vector3(Mathf.Abs(local.x), Mathf.Abs(local.y), Mathf.Abs(local.z));
        }
        public static void Validate(Material material)
        {
            var type = TypeCache.GetTypesDerivedFrom<ShaderGUI>().First(t => t.FullName == "UnityEditor.Rendering.Universal.ShaderGUI.LitShader");
            ((ShaderGUI)Activator.CreateInstance(type, true)).ValidateMaterial(material);
        }
    }
}
