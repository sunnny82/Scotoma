using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Scotoma.EditorScripts
{
    /// <summary>Prepares the four licensed props in isolation without editing existing shared materials.</summary>
    public static class Floor3RoomAssets
    {
        public const string Materials = "Assets/_Project/Materials/Floor3";
        public const string Prefabs = "Assets/_Project/Prefabs/Floor3";
        private const string Sketch = "Assets/ThirdParty/Sketchfab/";
        private const string Cart = "Assets/ThirdParty/CGTrader/MedicalTrolley/FBX/";

        [MenuItem("Scotoma/Floor3/Prepare Room Assets")]
        public static void Prepare()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Expected Edit mode.");
            Folder(Materials); Folder(Prefabs);
            Build("Syringe", Sketch + "Syringe/source/syringefinal.fbx", Vector3.zero, 1, .18f, (old) =>
            {
                string token = old == "syringe_barrel" ? "syringe_barrel" : old;
                string file = token == "syringe_barrel" ? "syringe_syringe_barrel_BaseColor.png" : "syringe_" + token + "_BaseColor.png";
                var mat = Pbr("Syringe_" + token, Sketch + "Syringe/textures/" + file, null, null, null, .25f);
                if (token == "syringe_barrel")
                {
                    mat.SetFloat("_Surface", 1); mat.SetFloat("_ZWrite", 0);
                    mat.SetColor("_BaseColor", new Color(.86f, .9f, .89f, .65f));
                    Validate(mat);
                }
                return mat;
            });
            Build("HospitalStretcher", Sketch + "HospitalStretcher/source/MacaTriangulate.fbx", Vector3.zero, 0, 2.1f,
                old => Pbr("Stretcher_" + old, Sketch + "HospitalStretcher/textures/Maca.png", null, null, null, .28f));
            Build("KitchenSink", Sketch + "KitchenSink/source/KitchenSink/KitchenSink.fbx", new Vector3(0, 90, 0), 0, 1.25f,
                old => Pbr("KitchenSink", Sketch + "KitchenSink/textures/KitchenSink_BaseColor.png", Sketch + "KitchenSink/textures/KitchenSink_NormalOGL8.png", Materials + "/Textures/KitchenSink_MetalSmooth.png", Sketch + "KitchenSink/textures/KitchenSink_AO.png", .45f));
            Build("MedicalTrolley", Cart + "MedicalTrolley_LODS.fbx", Vector3.zero, 1, .95f,
                old => Pbr("MedicalTrolley", Cart + "Material/TexSheet8_low_DefaultMaterial_BaseColor.png", Cart + "Material/TexSheet8_low_DefaultMaterial_Normal.png", Materials + "/Textures/MedicalTrolley_MetalSmooth.png", Cart + "Material/TexSheet8_low_DefaultMaterial_AO.png", .35f));
            AssetDatabase.SaveAssets();
        }

        private static void Build(string name, string path, Vector3 rotation, int axis, float extent, Func<string, Material> material)
        {
            string output = Prefabs + "/" + name + ".prefab";
            // Prepared prefabs may have been hand edited. Never rebuild them implicitly.
            if (AssetDatabase.LoadAssetAtPath<GameObject>(output) != null) return;
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null) throw new FileNotFoundException("Run Tools/prepare_floor3_sources.py first: " + path);
            importer.importAnimation = false; importer.importCameras = false; importer.importLights = false;
            importer.isReadable = false; importer.SaveAndReimport();
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Scene preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = new GameObject(name); SceneManager.MoveGameObjectToScene(root, preview);
                var model = (GameObject)PrefabUtility.InstantiatePrefab(source, preview);
                model.transform.SetParent(root.transform, false);
                model.transform.localRotation = Quaternion.Euler(rotation);
                foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) mats[i] = material(mats[i] != null ? mats[i].name : r.name);
                    r.sharedMaterials = mats;
                }
                Bounds b = BoundsOf(root);
                if (b.size[axis] < .0001f) throw new InvalidOperationException("Degenerate model: " + name);
                model.transform.localScale *= extent / b.size[axis];
                b = BoundsOf(root); model.transform.localPosition -= new Vector3(b.center.x, b.min.y, b.center.z);
                if (name == "MedicalTrolley") ConfigureCartLods(root);
                PrefabUtility.SaveAsPrefabAsset(root, output);
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }

        private static void ConfigureCartLods(GameObject root)
        {
            if (root.GetComponentInChildren<LODGroup>() != null) return;
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            var lods = new LOD[4]; float[] heights = { .28f, .15f, .065f, .012f };
            for (int i = 0; i < lods.Length; i++)
            {
                Renderer match = Array.Find(renderers, r => r.name.EndsWith("LOD" + i, StringComparison.OrdinalIgnoreCase));
                if (match == null) throw new InvalidOperationException("Missing cart LOD " + i);
                lods[i] = new LOD(heights[i], new[] { match });
            }
            var group = root.AddComponent<LODGroup>(); group.SetLODs(lods); group.RecalculateBounds();
        }

        private static Material Pbr(string name, string albedo, string normal, string mask, string ao, float smoothness)
        {
            string path = Materials + "/M_" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor", new Color(.83f, .86f, .85f));
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetTexture("_BaseMap", Texture(albedo, false, false));
            if (normal != null) { mat.SetTexture("_BumpMap", Texture(normal, true, true)); mat.SetFloat("_BumpScale", .65f); }
            if (mask != null) { mat.SetTexture("_MetallicGlossMap", Texture(mask, true, false)); mat.SetFloat("_Metallic", 1); mat.SetFloat("_Smoothness", .8f); }
            if (ao != null) { mat.SetTexture("_OcclusionMap", Texture(ao, true, false)); mat.SetFloat("_OcclusionStrength", .75f); }
            Validate(mat); AssetDatabase.CreateAsset(mat, path); return mat;
        }

        private static Texture2D Texture(string path, bool linear, bool normal)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new FileNotFoundException(path);
            TextureImporterType type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (importer.textureType != type || importer.sRGBTexture == linear || importer.maxTextureSize != 1024 || importer.isReadable)
            {
                importer.textureType = type; importer.sRGBTexture = !linear;
                importer.maxTextureSize = 1024; importer.isReadable = false; importer.mipmapEnabled = true;
                importer.anisoLevel = 2; importer.textureCompression = TextureImporterCompression.Compressed;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        public static Bounds BoundsOf(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) throw new InvalidOperationException("No mesh on " + root.name);
            Bounds result = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) result.Encapsulate(renderers[i].bounds);
            return result;
        }

        public static void Folder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            Folder(Path.GetDirectoryName(path).Replace('\\', '/'));
            AssetDatabase.CreateFolder(Path.GetDirectoryName(path).Replace('\\', '/'), Path.GetFileName(path));
        }

        private static void Validate(Material material)
        {
            var type = Type.GetType("UnityEditor.Rendering.Universal.ShaderGUI.LitShader, Unity.RenderPipelines.Universal.Editor");
            if (type == null) throw new InvalidOperationException("URP material validator unavailable.");
            ((ShaderGUI)Activator.CreateInstance(type, true)).ValidateMaterial(material);
            EditorUtility.SetDirty(material);
        }
    }
}
