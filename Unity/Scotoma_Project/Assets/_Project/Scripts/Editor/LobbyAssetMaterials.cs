using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Scotoma.EditorScripts
{
    /// <summary>URP derivatives of the user's CC0 lobby downloads; originals remain untouched.</summary>
    public static class LobbyAssetMaterials
    {
        public const string Output = "Assets/_Project/Materials/EntranceLobby/Decor";
        public const string Plant = "Assets/ThirdParty/PolyHaven/potted_plant_01/potted_plant_01_1k.fbx";
        public const string Clock = "Assets/ThirdParty/PolyHaven/wall_clock/wall_clock_1k.fbx";
        private static readonly HashSet<string> Readable = new HashSet<string>();

        [MenuItem("Scotoma/Map/Prepare Lobby Materials")]
        public static void Prepare()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Expected Edit mode.");
            Folder(Output);
            string marble = "Assets/ThirdParty/PolyHaven/marble_01/textures/marble_01_";
            Pbr("Marble", marble + "diff_2k.jpg", marble + "nor_gl_2k.exr", marble + "rough_2k.exr", null, .65f);
            string plaster = "Assets/ThirdParty/AmbientCG/PaintedPlaster017/PaintedPlaster017_2K-JPG_";
            Pbr("Plaster", plaster + "Color.jpg", plaster + "NormalGL.jpg", plaster + "Roughness.jpg", null, .25f);
            string metal = "Assets/ThirdParty/AmbientCG/Metal032/Metal032_2K-JPG_";
            Pbr("Metal", metal + "Color.jpg", metal + "NormalGL.jpg", metal + "Roughness.jpg", metal + "Metalness.jpg", .7f);
            string plant = "Assets/ThirdParty/PolyHaven/potted_plant_01/textures/potted_plant_01_";
            var pot = Pbr("Plant_Pot", plant + "pot_diff_1k.png", plant + "pot_nor_gl_1k.png", plant + "pot_rough_1k.png", null, .35f);
            var leaves = Pbr("Plant_Leaves", plant + "leaves_diff_1k.png", plant + "leaves_nor_gl_1k.png", plant + "leaves_rough_1k.png", null, .35f);
            var color = Texture(plant + "leaves_diff_1k.png", false, false, true);
            var alpha = Texture(plant + "leaves_alpha_1k.png", true, false, true);
            var pixels = color.GetPixels32(); var mask = alpha.GetPixels32();
            if (pixels.Length != mask.Length) throw new InvalidOperationException("Plant alpha dimensions differ.");
            for (int i = 0; i < pixels.Length; i++) pixels[i].a = mask[i].r;
            var rgba = new Texture2D(color.width, color.height, TextureFormat.RGBA32, false);
            rgba.SetPixels32(pixels); rgba.Apply();
            string rgbaPath = Output + "/Plant_Leaves_RGBA.png";
            File.WriteAllBytes(rgbaPath, rgba.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(rgba);
            AssetDatabase.ImportAsset(rgbaPath);
            leaves.SetTexture("_BaseMap", Texture(rgbaPath));
            leaves.SetFloat("_AlphaClip", 1); leaves.SetFloat("_Cutoff", .45f); leaves.SetFloat("_Cull", 0);
            Validate(leaves); Save(leaves);

            string clock = "Assets/ThirdParty/PolyHaven/wall_clock/textures/wall_clock_";
            var clockBody = Pbr("Clock", clock + "diff_1k.jpg", clock + "nor_gl_1k.exr", clock + "rough_1k.exr", clock + "metal_1k.exr", .65f);
            var clockGlass = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            clockGlass.name = "M_Lobby_Clock_Glass";
            clockGlass.SetColor("_BaseColor", new Color(.68f, .76f, .78f, .035f));
            clockGlass.SetFloat("_Surface", 1); clockGlass.SetFloat("_Blend", 0);
            clockGlass.SetFloat("_Smoothness", .5f); clockGlass.SetFloat("_SpecularHighlights", 0);
            Validate(clockGlass);
            var savedGlass = AssetDatabase.LoadAssetAtPath<Material>(Output + "/" + clockGlass.name + ".mat");
            if (savedGlass == null) { AssetDatabase.CreateAsset(clockGlass, Output + "/" + clockGlass.name + ".mat"); savedGlass = clockGlass; }
            else { EditorUtility.CopySerialized(clockGlass, savedGlass); UnityEngine.Object.DestroyImmediate(clockGlass); Save(savedGlass); }
            Remap(Plant, old => old.ToLowerInvariant().Contains("leave") ? leaves : pot, true);
            Remap(Clock, old => old.ToLowerInvariant().Contains("glass") ? savedGlass : clockBody, false);
            foreach (var path in Readable)
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.isReadable = false; importer.SaveAndReimport();
            }
            Readable.Clear();
            Debug.Log("SCOTOMA: lobby PBR materials, alpha-cutout leaves, clock glass and plant Mesh LODs prepared.");
        }

        public static Material Get(string name) => AssetDatabase.LoadAssetAtPath<Material>(Output + "/M_Lobby_" + name + ".mat");

        private static Material Pbr(string name, string albedo, string normal, string rough, string metal, float smoothness)
        {
            string path = Output + "/M_Lobby_" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) { material = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(material, path); }
            material.name = "M_Lobby_" + name;
            material.SetTexture("_BaseMap", Texture(albedo));
            material.SetColor("_BaseColor", Color.white);
            material.SetTexture("_BumpMap", Texture(normal, true, true));
            material.SetFloat("_BumpScale", .45f);
            var roughness = Texture(rough, true, false, true);
            var metallic = metal == null ? null : Texture(metal, true, false, true);
            var r = roughness.GetPixels32(); var m = metallic == null ? null : metallic.GetPixels32();
            if (m != null && m.Length != r.Length) throw new InvalidOperationException("PBR mask dimensions differ: " + name);
            var packed = new Color32[r.Length];
            for (int i = 0; i < r.Length; i++) packed[i] = new Color32(m == null ? (byte)0 : m[i].r, 0, 0, (byte)(255 - r[i].r));
            var texture = new Texture2D(roughness.width, roughness.height, TextureFormat.RGBA32, false, true);
            texture.SetPixels32(packed); texture.Apply();
            string packedPath = Output + "/" + name + "_MetalSmooth.png";
            File.WriteAllBytes(packedPath, texture.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(packedPath);
            material.SetTexture("_MetallicGlossMap", Texture(packedPath, true));
            material.SetFloat("_Metallic", 1); material.SetFloat("_Smoothness", smoothness);
            Validate(material); Save(material); return material;
        }

        private static Texture2D Texture(string path, bool linear = false, bool normal = false, bool readable = false)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new FileNotFoundException("Missing lobby texture", path);
            bool change = importer.sRGBTexture == linear || importer.isReadable != readable ||
                importer.textureType != (normal ? TextureImporterType.NormalMap : TextureImporterType.Default) ||
                importer.maxTextureSize != (path.Contains("1k") || path.Contains("Plant_") ? 1024 : 2048);
            if (change)
            {
                importer.sRGBTexture = !linear;
                importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                importer.isReadable = readable; importer.mipmapEnabled = true;
                importer.maxTextureSize = path.Contains("1k") || path.Contains("Plant_") ? 1024 : 2048;
                importer.wrapMode = TextureWrapMode.Repeat; importer.anisoLevel = 4;
                importer.SaveAndReimport();
            }
            if (readable) Readable.Add(path);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static void Remap(string path, Func<string, Material> choose, bool lods)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            foreach (var original in model.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct())
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), original.name), choose(original.name));
            importer.importAnimation = false; importer.importLights = false; importer.importCameras = false;
            importer.isReadable = false;
            if (lods) { importer.generateMeshLods = true; importer.maximumMeshLod = 4; importer.meshLodGenerationFlags = 0; }
            importer.SaveAndReimport();
        }

        private static void Validate(Material material)
        {
            var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("UnityEditor.Rendering.Universal.ShaderGUI.LitShader")).First(t => t != null);
            ((ShaderGUI)Activator.CreateInstance(type, true)).ValidateMaterial(material);
        }

        private static void Save(Material material) { EditorUtility.SetDirty(material); AssetDatabase.SaveAssetIfDirty(material); }

        public static void Folder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int split = path.LastIndexOf('/'); Folder(path.Substring(0, split));
            AssetDatabase.CreateFolder(path.Substring(0, split), path.Substring(split + 1));
        }
    }
}
