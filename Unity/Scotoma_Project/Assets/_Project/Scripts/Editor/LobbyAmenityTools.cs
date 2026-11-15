using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Scotoma.EditorScripts
{
    /// <summary>Prepares and places the downloaded lobby fixtures, keeping the main circulation clear.</summary>
    public static class LobbyAmenityTools
    {
        public const string Output = "Assets/_Project/Materials/EntranceLobby/Amenities";
        private static readonly string[] Groups = { "Water_Vending", "Snack_Vending", "Information_Stand", "Help_Point" };

        [MenuItem("Scotoma/Map/Prepare Lobby Amenities")]
        public static void Prepare()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Expected Edit mode.");
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport); LobbyAssetMaterials.Folder(Output + "/Meshes");
            foreach (string group in Groups)
            {
                string prefix = LobbyStaffGateTools.Source + "/MI_RSG_Subway_" + group + "_01_";
                var material = AssetDatabase.LoadAssetAtPath<Material>(Output + "/M_" + group + ".mat");
                if (material == null) { material = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(material, Output + "/M_" + group + ".mat"); }
                material.SetTexture("_BaseMap", Texture(prefix + "BaseColor.png"));
                material.SetColor("_BaseColor", new Color(.73f, .78f, .78f));
                material.SetTexture("_BumpMap", Texture(prefix + "Normal.png", true, true)); material.SetFloat("_BumpScale", .55f);
                if (File.Exists(prefix + "Occlusion.png")) material.SetTexture("_OcclusionMap", Texture(prefix + "Occlusion.png", true));
                var raw = Texture(prefix + "MetallicRoughness.png", true, false, true); var pixels = raw.GetPixels32();
                for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(pixels[i].b, 0, 0, (byte)(255 - pixels[i].g));
                var packed = new Texture2D(raw.width, raw.height, TextureFormat.RGBA32, false, true);
                packed.SetPixels32(pixels); packed.Apply(); string packedPath = LobbyStaffGateTools.Source + "/Derived/" + group + "_MetalSmooth.png";
                File.WriteAllBytes(packedPath, packed.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(packed); AssetDatabase.ImportAsset(packedPath);
                material.SetTexture("_MetallicGlossMap", Texture(packedPath, true)); material.SetFloat("_Metallic", 1); material.SetFloat("_Smoothness", .38f);
                material.SetTexture("_EmissionMap", Texture(prefix + "Emissive.png"));
                material.SetColor("_EmissionColor", new Color(.12f, .16f, .15f));
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
                Validate(material); material.EnableKeyword("_EMISSION"); EditorUtility.SetDirty(material);
                var ri = (TextureImporter)AssetImporter.GetAtPath(prefix + "MetallicRoughness.png"); ri.isReadable = false; ri.SaveAndReimport();
            }
            var importer = (ModelImporter)AssetImporter.GetAtPath(LobbyStaffGateTools.Model);
            var map = new Dictionary<string, string> {
                {"Vending_Machine_Water_01","Water_Vending"},{"Vending_Machine_Water_02","Water_Vending"},
                {"Vending_Machine_Snacks_01","Snack_Vending"},{"Vending_Machine_Snacks_02","Snack_Vending"},
                {"Information_Stand_01","Information_Stand"},{"Information_Stand_02","Information_Stand"},
                {"Help_Point","Help_Point"},{"Help_Point_Glass","Help_Point"}
            };
            string glassPath = Output + "/M_Amenity_Glass.mat";
            var glass = AssetDatabase.LoadAssetAtPath<Material>(glassPath);
            if (glass == null)
            {
                glass = new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/EntranceLobby/M_Lobby_Glass.mat"));
                glass.SetColor("_BaseColor", new Color(.62f, .72f, .73f, .025f)); glass.SetFloat("_Smoothness", .3f);
                glass.SetFloat("_SpecularHighlights", 0); Validate(glass); AssetDatabase.CreateAsset(glass, glassPath);
            }
            foreach (var pair in map)
            {
                bool clear = pair.Key == "Vending_Machine_Water_02" || pair.Key == "Vending_Machine_Snacks_02" || pair.Key == "Help_Point_Glass";
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), pair.Key),
                    clear ? glass : AssetDatabase.LoadAssetAtPath<Material>(Output + "/M_" + pair.Value + ".mat"));
            }
            importer.SaveAndReimport(); AssetDatabase.SaveAssets();
        }

        [MenuItem("Scotoma/Map/Place Lobby Amenities")]
        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != EntranceLobbyBuilder.ScenePath || scene.isDirty)
                throw new InvalidOperationException("Open the saved Entrance_Lobby in Edit mode.");
            if (GameObject.Find("Lobby_Amenities") != null || GameObject.Find("West_Opaque_Wall") == null)
                throw new InvalidOperationException("Expected the walled lobby before adding amenities; this runs once.");
            foreach (string group in Groups)
                if (AssetDatabase.LoadAssetAtPath<Material>(Output + "/M_" + group + ".mat") == null)
                    throw new InvalidOperationException("Prepare amenity materials first.");
            File.Copy(scene.path, "Temp/Lobby_Before_Amenities.unity", true);
            foreach (var obj in scene.GetRootGameObjects()) Undo.RegisterFullObjectHierarchyUndo(obj, "Add lobby amenity corners");
            var root = new GameObject("Lobby_Amenities").transform; Undo.RegisterCreatedObjectUndo(root.gameObject, "Add lobby amenities");

            foreach (var spec in new[] { (part: "Vending_Machine_Water", name: "Lobby_Drink_Vending", x: -9.5f),
                         (part: "Vending_Machine_Snacks", name: "Lobby_Snack_Vending", x: -8.05f) })
            {
                var obj = Part(spec.part, spec.name, root); obj.transform.rotation = Quaternion.Euler(0, 90, 0);
                ScaleToHeight(obj, 2.05f); Place(obj, new Vector3(spec.x, 0, 9.3f));
                obj.transform.position += Vector3.forward * (9.78f - BoundsOf(obj).max.z); AddBox(obj);
            }
            var directory = Part("Information_Stand", "Lobby_Building_Directory", root);
            directory.transform.rotation = Quaternion.Euler(0, 90, 0); ScaleToHeight(directory, 1.9f);
            Place(directory, new Vector3(4.7f, 0, 2.3f)); AddBox(directory); DirectoryLabels(directory);

            var help = Part("Help_Point", "Lobby_Help_Point", root); help.transform.rotation = Quaternion.Euler(0, 180, 0);
            Place(help, new Vector3(10.8f, .3f, 8.8f)); help.transform.position += Vector3.right * (10.985f - BoundsOf(help).max.x); AddBox(help);

            var plant = new GameObject("Vending_Corner_Plant"); plant.transform.SetParent(root, false);
            PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(LobbyAssetMaterials.Plant), plant.transform);
            plant.transform.rotation = Quaternion.Euler(0, -15, 0); ScaleToHeight(plant, 1.4f); Place(plant, new Vector3(-10.4f, 0, 8.25f));
            var pb = BoundsOf(plant); var pot = plant.AddComponent<BoxCollider>();
            pot.center = plant.transform.InverseTransformPoint(new Vector3(pb.center.x, .3f, pb.center.z));
            pot.size = new Vector3(.38f, .6f, .38f) / plant.transform.lossyScale.x;
            foreach (var t in plant.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = true;

            Physics.SyncTransforms(); AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save lobby amenities.");
            LobbyDecorationTools.BakeReflection(); Selection.activeGameObject = root.gameObject;
            Debug.Log("SCOTOMA: vending corner, building directory, help point and one reused plant added; main routes kept clear.");
        }

        private static GameObject Part(string part, string name, Transform parent)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(LobbyStaffGateTools.Model).GetComponentsInChildren<MeshRenderer>().First(r => r.name == part);
            var root = new GameObject(name); root.transform.SetParent(parent, false);
            var obj = new GameObject(part); obj.transform.SetParent(root.transform, false);
            obj.transform.localPosition = source.transform.position; obj.transform.localRotation = source.transform.rotation; obj.transform.localScale = source.transform.lossyScale;
            obj.AddComponent<MeshFilter>().sharedMesh = source.GetComponent<MeshFilter>().sharedMesh;
            obj.AddComponent<MeshRenderer>().sharedMaterials = source.sharedMaterials; root.isStatic = obj.isStatic = true; return root;
        }
        private static Bounds BoundsOf(GameObject obj) => LobbyDownloadedDetailsTools.BoundsOf(obj);
        private static void ScaleToHeight(GameObject obj, float height) => obj.transform.localScale *= height / BoundsOf(obj).size.y;
        private static void Place(GameObject obj, Vector3 floorCenter)
        {
            var b = BoundsOf(obj); obj.transform.position += floorCenter - new Vector3(b.center.x, b.min.y, b.center.z);
        }
        private static void AddBox(GameObject obj)
        {
            var b = BoundsOf(obj); var local = obj.transform.InverseTransformVector(b.size); var box = obj.AddComponent<BoxCollider>();
            box.center = obj.transform.InverseTransformPoint(b.center); box.size = new Vector3(Mathf.Abs(local.x), Mathf.Abs(local.y), Mathf.Abs(local.z));
        }

        private static void DirectoryLabels(GameObject directory)
        {
            var renderer = directory.GetComponentInChildren<MeshRenderer>(); var filter = renderer.GetComponent<MeshFilter>();
            var source = filter.sharedMesh; var points = source.vertices; var faces = source.GetTriangles(1);
            if (faces.Length != 36) throw new InvalidOperationException("Expected six directory display faces.");
            var paper = new Material(Shader.Find("Universal Render Pipeline/Lit")); paper.name = "M_Directory_Paper";
            paper.SetColor("_BaseColor", new Color(.52f, .58f, .55f)); paper.SetFloat("_Smoothness", .1f);
            AssetDatabase.CreateAsset(paper, Output + "/M_Directory_Paper.mat");
            var materials = renderer.sharedMaterials; materials[1] = paper; renderer.sharedMaterials = materials;

            var text = new[] {
                "BUILDING\nDIRECTORY\n\n01  RECEPTION\n\nVISITOR LOUNGE\n\nSTAFF ACCESS",
                "VISITOR\nNOTICE\n\nREPORT TO\nRECEPTION\n\nKEEP THE\nENTRY CLEAR",
                "STAFF\nACCESS\n\nUSE THE\nCHECKPOINT\n\nKEEP THIS\nAREA CLEAR"
            };
            const int size = 64; var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            font.RequestCharactersInTexture(string.Concat(text), size, FontStyle.Normal);
            var atlas = font.material.mainTexture; var target = RenderTexture.GetTemporary(atlas.width, atlas.height, 0, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active; var snapshot = new Texture2D(atlas.width, atlas.height, TextureFormat.RGBA32, false);
            try { Graphics.Blit(atlas, target); RenderTexture.active = target; snapshot.ReadPixels(new Rect(0, 0, atlas.width, atlas.height), 0, 0); snapshot.Apply(); }
            finally { RenderTexture.active = previous; RenderTexture.ReleaseTemporary(target); }
            string path = Output + "/Directory_Lettering.png"; File.WriteAllBytes(path, snapshot.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(snapshot);
            AssetDatabase.ImportAsset(path); var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.sRGBTexture = false; ti.mipmapEnabled = true; ti.wrapMode = TextureWrapMode.Clamp; ti.alphaSource = TextureImporterAlphaSource.FromInput; ti.SaveAndReimport();
            var material = new Material(Shader.Find("Scotoma/World Lettering")); material.name = "M_Directory_Lettering";
            material.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(path)); AssetDatabase.CreateAsset(material, Output + "/M_Directory_Lettering.mat");
            font.GetCharacterInfo('H', out var cap, size, FontStyle.Normal); float unit = .045f / (cap.maxY - cap.minY);
            var vertices = new List<Vector3>(); var uv = new List<Vector2>(); var triangles = new List<int>();
            for (int face = 0; face < faces.Length; face += 6)
            {
                var world = faces.Skip(face).Take(6).Select(i => filter.transform.TransformPoint(points[i])).ToArray();
                var b = new Bounds(world[0], Vector3.zero); foreach (var p in world) b.Encapsulate(p);
                var normal = Vector3.Cross(world[1] - world[0], world[2] - world[0]).normalized; var right = Vector3.Cross(normal, Vector3.up).normalized;
                var anchor = new Vector3(b.center.x, b.max.y - .125f, b.center.z) + normal * .003f;
                var lines = text[face / 6 % 3].Split('\n');
                for (int line = 0; line < lines.Length; line++)
                {
                    float width = 0; foreach (char c in lines[line]) if (font.GetCharacterInfo(c, out var glyph, size)) width += glyph.advance;
                    float x = -width / 2;
                    foreach (char c in lines[line])
                    {
                        if (!font.GetCharacterInfo(c, out var glyph, size)) continue;
                        if (glyph.maxX > glyph.minX && glyph.maxY > glyph.minY)
                        {
                            int k = vertices.Count;
                            foreach (var p in new[] { new Vector2(x + glyph.minX, glyph.minY), new Vector2(x + glyph.minX, glyph.maxY), new Vector2(x + glyph.maxX, glyph.maxY), new Vector2(x + glyph.maxX, glyph.minY) })
                                vertices.Add(directory.transform.InverseTransformPoint(anchor + right * (p.x * unit) + Vector3.up * (p.y * unit - line * .072f)));
                            uv.AddRange(new[] { glyph.uvBottomLeft, glyph.uvTopLeft, glyph.uvTopRight, glyph.uvBottomRight }); triangles.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
                        }
                        x += glyph.advance;
                    }
                }
            }
            var mesh = new Mesh { name = "Building_Directory_Lettering" }; mesh.SetVertices(vertices); mesh.SetUVs(0, uv); mesh.SetTriangles(triangles, 0);
            mesh.SetColors(Enumerable.Repeat(new Color(.018f, .025f, .023f), vertices.Count).ToList()); mesh.RecalculateBounds(); mesh.RecalculateNormals();
            AssetDatabase.CreateAsset(mesh, Output + "/Meshes/Directory_Lettering.asset");
            var obj = new GameObject("Building_Directory_Lettering"); obj.transform.SetParent(directory.transform, false);
            obj.AddComponent<MeshFilter>().sharedMesh = mesh; obj.AddComponent<MeshRenderer>().sharedMaterial = material; obj.isStatic = true;
        }

        private static Texture2D Texture(string path, bool linear = false, bool normal = false, bool readable = false)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer == null) throw new FileNotFoundException(path);
            importer.sRGBTexture = !linear; importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.maxTextureSize = 2048; importer.mipmapEnabled = true; importer.isReadable = readable;
            importer.textureCompression = TextureImporterCompression.Compressed; importer.anisoLevel = 4; importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
        private static void Validate(Material material)
        {
            var type = TypeCache.GetTypesDerivedFrom<ShaderGUI>().First(t => t.FullName == "UnityEditor.Rendering.Universal.ShaderGUI.LitShader");
            ((ShaderGUI)Activator.CreateInstance(type, true)).ValidateMaterial(material);
        }
    }
}
