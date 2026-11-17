using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Scotoma.EditorScripts
{
    /// <summary>Imports the user's two static CC BY downloads without modifying any scene or package.</summary>
    public static class IndustrialEscapeAssets
    {
        public const string Materials = "Assets/_Project/Materials/IndustrialEscape";
        public const string Prefabs = "Assets/_Project/Prefabs/IndustrialEscape";
#pragma warning disable CS0649 // JsonUtility populates these import-only data transfer objects.
        [Serializable] private class Pack { public string name, baseColor, normal, metalRough; public Part[] parts; }
        [Serializable] private class Part { public string name; public string[] ancestry; public Vector3[] vertices, normals; public Vector2[] uv; public int[] triangles; }
#pragma warning restore CS0649

        [MenuItem("Scotoma/Map/Prepare Industrial Escape Assets")]
        public static void Prepare()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Expected Edit mode.");
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            foreach (string name in new[] { "ModularAirDuctKit", "LadderRailingFloodLight" })
            {
                string stage = Path.GetFullPath("../../Temp/IndustrialEscape/" + name + ".json");
                if (!File.Exists(stage)) throw new FileNotFoundException("Run Tools/prepare_escape_assets.py first.", stage);
                string output = Materials + "/" + name;
                string prefabOutput = Prefabs + "/" + name;
                // Never replace an existing prefab that may have been edited manually.
                if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabOutput + "/Source_Layout.prefab") != null) continue;
                var pack = JsonUtility.FromJson<Pack>(File.ReadAllText(stage));
                LobbyAssetMaterials.Folder(output + "/Meshes"); LobbyAssetMaterials.Folder(prefabOutput);
                var material = Material(pack, output, name == "ModularAirDuctKit" ? 2048 : 1024);
                var preview = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
                var root = new GameObject(name + "_Source_Layout");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, preview);
                try
                {
                    for (int i = 0; i < pack.parts.Length; i++)
                    {
                        var part = pack.parts[i];
                        string partName = name == "ModularAirDuctKit" ? part.ancestry[part.ancestry.Length - 2] : part.name;
                        var obj = new GameObject(partName); obj.transform.SetParent(root.transform, false);
                        var mesh = new Mesh { name = partName, indexFormat = part.vertices.Length > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
                        mesh.vertices = part.vertices; mesh.triangles = part.triangles; mesh.uv = part.uv;
                        if (part.normals.Length == part.vertices.Length) mesh.normals = part.normals; else mesh.RecalculateNormals();
                        mesh.RecalculateBounds(); mesh.RecalculateTangents();
                        AssetDatabase.CreateAsset(mesh, output + "/Meshes/" + i.ToString("D3") + "_" + partName + ".asset");
                        obj.AddComponent<MeshFilter>().sharedMesh = mesh; obj.AddComponent<MeshRenderer>().sharedMaterial = material;
                        if (name == "ModularAirDuctKit" || part.ancestry.Contains("Ladder_low"))
                            SavePiece(obj, prefabOutput + "/" + i.ToString("D3") + "_" + partName + ".prefab", preview);
                    }
                    PrefabUtility.SaveAsPrefabAsset(root, prefabOutput + "/Source_Layout.prefab");
                }
                finally { UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(preview); }
            }
            AssetDatabase.SaveAssets();
        }

        private static void SavePiece(GameObject source, string path, UnityEngine.SceneManagement.Scene preview)
        {
            var wrapper = new GameObject(source.name);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(wrapper, preview);
            try
            {
                var copy = UnityEngine.Object.Instantiate(source, wrapper.transform);
                var b = copy.GetComponent<Renderer>().bounds;
                copy.transform.position -= new Vector3(b.center.x, b.min.y, b.center.z);
                PrefabUtility.SaveAsPrefabAsset(wrapper, path);
            }
            finally { UnityEngine.Object.DestroyImmediate(wrapper); }
        }

        private static Texture2D Texture(string path, bool linear, bool normal, int size, bool readable = false)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new FileNotFoundException(path);
            importer.sRGBTexture = !linear;
            importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.isReadable = readable; importer.maxTextureSize = size;
            importer.mipmapEnabled = true; importer.anisoLevel = 4; importer.textureCompression = TextureImporterCompression.Compressed;
            importer.SaveAndReimport(); return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Material Material(Pack pack, string output, int size)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "M_" + pack.name, enableInstancing = true };
            material.SetTexture("_BaseMap", Texture(pack.baseColor, false, false, size));
            material.SetTexture("_BumpMap", Texture(pack.normal, true, true, size));
            material.SetFloat("_BumpScale", .7f);
            var mask = Texture(pack.metalRough, true, false, size, true);
            try
            {
                var pixels = mask.GetPixels32();
                for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(pixels[i].b, 0, 0, (byte)(255 - pixels[i].g));
                var texture = new Texture2D(mask.width, mask.height, TextureFormat.RGBA32, false, true);
                try
                {
                    texture.SetPixels32(pixels); texture.Apply();
                    string path = output + "/MetalSmooth.png";
                    File.WriteAllBytes(path, texture.EncodeToPNG()); AssetDatabase.ImportAsset(path);
                    material.SetTexture("_MetallicGlossMap", Texture(path, true, false, size));
                }
                finally { UnityEngine.Object.DestroyImmediate(texture); }
            }
            finally { Texture(pack.metalRough, true, false, size); }
            material.SetFloat("_Metallic", 1); material.SetFloat("_Smoothness", 1);
            material.SetFloat("_Cull", 0); material.SetFloat("_AlphaClip", 1); material.SetFloat("_Cutoff", .2f);
            ExpansionGeometry.Validate(material);
            AssetDatabase.CreateAsset(material, output + "/" + material.name + ".mat");
            return material;
        }
    }
}
