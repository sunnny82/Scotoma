using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Scotoma.EditorScripts
{
    /// <summary>Prepares the six licensed downloads without changing the lobby layout.</summary>
    public static class LobbyDownloadedAssets
    {
        public const string Output = "Assets/_Project/Materials/EntranceLobby/DownloadedDetails";
        public const string Computer = "Assets/ThirdParty/Sketchfab/DesktopComputer/model.dae";
        public const string Cabinet = "Assets/ThirdParty/Sketchfab/OldFilingCabinet/Cabinet_lp.fbx";
        public const string Lamp = "Assets/ThirdParty/PolyHaven/mounted_fluorescent_lights/mounted_fluorescent_lights_2k.fbx";
        public const string Notepads = "Assets/ThirdParty/PolyHaven/office_notepads/office_notepads_2k.fbx";
        public const string Stationery = "Assets/ThirdParty/PolyHaven/stationery_supplies/stationery_supplies_2k.fbx";
        public const string Elevator = "Assets/_Project/Prefabs/EntranceLobby/Elevator_Exterior.prefab";
        private static readonly HashSet<string> Readable = new HashSet<string>();
        private static string Stage => Path.GetFullPath("../../Temp/LobbyAssetRefresh/Staged");

        [MenuItem("Scotoma/Map/Prepare Downloaded Lobby Details")]
        public static void Prepare()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Expected Edit mode.");
            if (!File.Exists(Stage + "/ElevatorExterior.json")) throw new FileNotFoundException("Run Tools/prepare_lobby_downloads.py first.");
            CopyTree(Stage + "/Sketchfab/desktop-computer/source/model/model", Path.GetDirectoryName(Computer));
            CopyTree(Stage + "/Sketchfab/old-filing-cabinet/source/Sketchfab", Path.GetDirectoryName(Cabinet));
            foreach (string name in new[] { "mounted_fluorescent_lights", "office_notepads", "stationery_supplies" })
                CopyTree(Stage + "/PolyHaven/" + name, "Assets/ThirdParty/PolyHaven/" + name);
            CopyTree(Stage + "/Sketchfab/simple-elevator-with-animation/embedded", "Assets/ThirdParty/Sketchfab/SimpleElevator/Textures");
            string glb = "Assets/ThirdParty/Sketchfab/SimpleElevator/ElevatorAnimation.glb";
            if (!File.Exists(glb)) File.Copy(Stage + "/Sketchfab/simple-elevator-with-animation/source/ElevatorAnimation.glb", glb);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            LobbyAssetMaterials.Folder(Output + "/Meshes");

            string pc = "Assets/ThirdParty/Sketchfab/DesktopComputer/textures/01 - Default_";
            var computer = Pbr("Computer", pc + "albedo.jpg", pc + "normal.png", pc + "roughness.jpg", pc + "metallic.jpg", .55f, 1024);
            computer.SetTexture("_EmissionMap", Tex(pc + "emissive.jpg", false, false, false, 1024));
            computer.SetColor("_EmissionColor", new Color(.10f, .14f, .13f)); Validate(computer);
            computer.SetTexture("_OcclusionMap", Tex(pc + "AO.jpg", true, false, false, 1024));
            Remap(Computer, computer, false);

            string cabinet = "Assets/ThirdParty/Sketchfab/OldFilingCabinet/textures/Cabinet_1_";
            var filing = Pbr("Cabinet", cabinet + "BaseColor.jpg", cabinet + "Normal2.png", cabinet + "Roughness.png", null, .4f, 2048);
            filing.SetTexture("_OcclusionMap", Tex(cabinet + "AO.png", true));
            Remap(Cabinet, filing, false);

            foreach (var name in new[] { "mounted_fluorescent_lights", "office_notepads", "stationery_supplies" })
            {
                string prefix = "Assets/ThirdParty/PolyHaven/" + name + "/textures/" + name + "_";
                string metal = prefix + "metal_2k.exr";
                var material = Pbr(name, prefix + "diff_2k.jpg", prefix + "nor_gl_2k.exr", prefix + "rough_2k.exr", File.Exists(metal) ? metal : null, .45f, 1024);
                if (name == "mounted_fluorescent_lights")
                {
                    material.SetTexture("_EmissionMap", Tex(prefix + "emission_2k.png"));
                    material.SetColor("_EmissionColor", new Color(.71f, .86f, .94f) * 2.2f); Validate(material);
                }
                Remap("Assets/ThirdParty/PolyHaven/" + name + "/" + name + "_2k.fbx", material, name == "mounted_fluorescent_lights");
            }
            ConfigureLamp(); BuildElevator();
            foreach (var path in Readable)
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(path); importer.isReadable = false; importer.SaveAndReimport();
            }
            Readable.Clear(); AssetDatabase.SaveAssets();
            Debug.Log("SCOTOMA: six lobby downloads prepared with URP materials; source credits retained.");
        }

        private static void CopyTree(string source, string destination)
        {
            if (!Directory.Exists(source)) throw new DirectoryNotFoundException(source);
            Directory.CreateDirectory(destination);
            foreach (string file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
            {
                string target = Path.Combine(destination, file.Substring(source.Length + 1));
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                if (!File.Exists(target)) File.Copy(file, target);
            }
        }

        private static Material Pbr(string name, string albedo, string normal, string rough, string metal, float smoothness, int size)
        {
            var material = Material(name, Color.white, 0, smoothness);
            material.SetTexture("_BaseMap", Tex(albedo, false, false, false, size));
            material.SetTexture("_BumpMap", Tex(normal, true, true, false, size)); material.SetFloat("_BumpScale", .6f);
            var rt = Tex(rough, true, false, true, size); var rp = rt.GetPixels32();
            var mp = metal == null ? null : Tex(metal, true, false, true, size).GetPixels32();
            if (mp != null && mp.Length != rp.Length) throw new InvalidOperationException("Mask dimensions differ: " + name);
            var pixels = new Color32[rp.Length];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(mp == null ? (byte)0 : mp[i].r, 0, 0, (byte)(255 - rp[i].r));
            var packed = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false, true);
            packed.SetPixels32(pixels); packed.Apply();
            string path = Output + "/" + name + "_MetalSmooth.png";
            File.WriteAllBytes(path, packed.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(packed);
            AssetDatabase.ImportAsset(path);
            material.SetTexture("_MetallicGlossMap", Tex(path, true, false, false, size));
            material.SetFloat("_Metallic", 1); Validate(material); EditorUtility.SetDirty(material); return material;
        }

        private static Texture2D Tex(string path, bool linear = false, bool normal = false, bool readable = false, int size = 1024)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new FileNotFoundException(path);
            importer.sRGBTexture = !linear; importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.isReadable = readable; importer.maxTextureSize = size; importer.mipmapEnabled = true;
            importer.anisoLevel = 4; importer.textureCompression = TextureImporterCompression.Compressed;
            importer.SaveAndReimport(); if (readable) Readable.Add(path);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Material Material(string name, Color color, float metallic, float smoothness)
        {
            string path = Output + "/M_" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, path); }
            mat.SetColor("_BaseColor", color); mat.SetFloat("_Metallic", metallic); mat.SetFloat("_Smoothness", smoothness);
            Validate(mat); EditorUtility.SetDirty(mat); return mat;
        }

        private static void Remap(string path, Material material, bool lod)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (model == null) throw new InvalidOperationException("Model failed to import: " + path);
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            foreach (var old in model.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct())
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), old.name), material);
            importer.importAnimation = false; importer.importLights = false; importer.importCameras = false; importer.isReadable = false;
            if (lod) { importer.generateMeshLods = true; importer.maximumMeshLod = 4; importer.meshLodGenerationFlags = 0; }
            importer.SaveAndReimport();
        }

        private static void Validate(Material material)
        {
            var type = TypeCache.GetTypesDerivedFrom<ShaderGUI>().First(t => t.FullName == "UnityEditor.Rendering.Universal.ShaderGUI.LitShader");
            ((ShaderGUI)Activator.CreateInstance(type, true)).ValidateMaterial(material);
        }

        public static void ConfigureLamp()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Expected Edit mode.");
            var body = AssetDatabase.LoadAssetAtPath<Material>(Output + "/M_mounted_fluorescent_lights.mat");
            body.SetTexture("_EmissionMap", null); body.SetColor("_EmissionColor", Color.black);
            body.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack; Validate(body); EditorUtility.SetDirty(body);
            var glass = Material("Fluorescent_Tube", new Color(.65f, .75f, .8f), 0, .25f);
            glass.SetColor("_EmissionColor", new Color(.71f, .86f, .94f) * 1.6f);
            glass.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            Validate(glass); glass.EnableKeyword("_EMISSION"); EditorUtility.SetDirty(glass);
            var importer = (ModelImporter)AssetImporter.GetAtPath(Lamp);
            var key = new AssetImporter.SourceAssetIdentifier(typeof(Material), "mounted_fluorescent_lights_glass");
            var remaps = importer.GetExternalObjectMap();
            if (!remaps.TryGetValue(key, out var mapped) || mapped != glass) { importer.AddRemap(key, glass); importer.SaveAndReimport(); }
            AssetDatabase.SaveAssets();
        }

        [Serializable] private class Exterior { public Part[] parts; }
        [Serializable] private class Part { public string name; public int material; public Vector3[] vertices, normals; public Vector2[] uv; public int[] triangles; }

        private static void BuildElevator()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(Elevator) != null) return;
            var metal = Material("Elevator_Metal", new Color(.45f, .49f, .5f), .7f, .32f);
            var rough = Tex("Assets/ThirdParty/Sketchfab/SimpleElevator/Textures/0.jpg", true, false, true);
            var pixels = rough.GetPixels32();
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(pixels[i].b, 0, 0, (byte)(255 - pixels[i].g));
            var packed = new Texture2D(rough.width, rough.height, TextureFormat.RGBA32, false, true);
            packed.SetPixels32(pixels); packed.Apply(); string maskPath = Output + "/Elevator_MetalSmooth.png";
            File.WriteAllBytes(maskPath, packed.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(packed); AssetDatabase.ImportAsset(maskPath);
            metal.SetTexture("_MetallicGlossMap", Tex(maskPath, true)); metal.SetTextureScale("_MetallicGlossMap", new Vector2(4, 4)); Validate(metal);
            var dark = Material("Elevator_Dark", new Color(.06f, .08f, .09f), .5f, .3f);
            var emission = Material("Elevator_Indicator", new Color(.16f, .23f, .22f), .1f, .3f);
            emission.SetColor("_EmissionColor", new Color(.12f, .2f, .18f)); Validate(emission);
            var data = JsonUtility.FromJson<Exterior>(File.ReadAllText(Stage + "/ElevatorExterior.json"));
            var root = new GameObject("Elevator_Exterior");
            try
            {
                foreach (var part in data.parts)
                {
                    var mesh = new Mesh { name = part.name, vertices = part.vertices, normals = part.normals, uv = part.uv, triangles = part.triangles };
                    mesh.RecalculateBounds(); mesh.RecalculateTangents();
                    AssetDatabase.CreateAsset(mesh, Output + "/Meshes/" + part.name + ".asset");
                    var obj = new GameObject(part.name); obj.transform.SetParent(root.transform, false);
                    obj.AddComponent<MeshFilter>().sharedMesh = mesh;
                    obj.AddComponent<MeshRenderer>().sharedMaterial = part.material == 0 ? metal : part.material == 3 ? dark : emission;
                }
                LobbyAssetMaterials.Folder(Path.GetDirectoryName(Elevator).Replace('\\', '/'));
                PrefabUtility.SaveAsPrefabAsset(root, Elevator);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
    }
}
