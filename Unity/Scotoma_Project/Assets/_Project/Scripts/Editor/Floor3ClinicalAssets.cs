using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Scotoma.EditorScripts
{
    /// <summary>Prepares the two approved clinical props; existing prepared assets are preserved.</summary>
    public static class Floor3ClinicalAssets
    {
        private const string Source = "Assets/ThirdParty/Sketchfab/";
        private const string Output = "Assets/_Project/Materials/Floor3/Clinical";
        private const string Prefabs = "Assets/_Project/Prefabs/Floor3/Clinical";

        [MenuItem("Scotoma/Floor3/Prepare Clinical Assets")]
        public static void Prepare()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit mode required.");
            Floor3RoomAssets.Folder(Output); Floor3RoomAssets.Folder(Prefabs);
            Build("Microscope", Source + "Microscope/source/microscope.fbx", .48f, _ => Microscope());
            Build("LaboratoryCabinet", Source + "LaboratoryCabinet/source/Laboratory_cabinet_NakedSingularity.fbx", 1.8f,
                name => Cabinet(name.IndexOf("glass", StringComparison.OrdinalIgnoreCase) >= 0));
            AssetDatabase.SaveAssets();
        }

        private static void Build(string name, string source, float height, Func<string, Material> convert)
        {
            string target = Prefabs + "/" + name + ".prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(target) != null) return;
            var importer = AssetImporter.GetAtPath(source) as ModelImporter;
            if (importer == null) throw new FileNotFoundException("Run Tools/prepare_floor3_clinical_sources.py first.", source);
            importer.importAnimation = false; importer.importCameras = false; importer.importLights = false;
            importer.isReadable = false; importer.SaveAndReimport();
            Scene preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = new GameObject(name); SceneManager.MoveGameObjectToScene(root, preview);
                var child = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(source), preview);
                child.transform.SetParent(root.transform, false);
                if (name == "LaboratoryCabinet")
                    foreach (var part in child.GetComponentsInChildren<Transform>(true))
                        if (part.name == "lab_cabinet_r_door_NakedSingularity") part.localRotation = Quaternion.identity;
                foreach (var renderer in child.GetComponentsInChildren<Renderer>(true))
                {
                    var mats = renderer.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) mats[i] = convert(mats[i] == null ? "" : mats[i].name);
                    renderer.sharedMaterials = mats;
                }
                Bounds bounds = Floor3RoomAssets.BoundsOf(root);
                if (bounds.size.y < .0001f) throw new InvalidOperationException("Invalid source dimensions.");
                child.transform.localScale *= height / bounds.size.y;
                bounds = Floor3RoomAssets.BoundsOf(root);
                child.transform.localPosition -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                PrefabUtility.SaveAsPrefabAsset(root, target);
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }

        private static Material Microscope()
        {
            string path = Output + "/M_Microscope.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path); if (existing != null) return existing;
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            string textures = Source + "Microscope/textures/microscope_";
            mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_BaseMap", Texture(textures + "diffuse.tga", false, false));
            mat.SetTexture("_BumpMap", Texture(textures + "normal_map.tga", true, true)); mat.SetFloat("_BumpScale", .6f);
            mat.SetFloat("_WorkflowMode", 0);
            mat.SetTexture("_SpecGlossMap", Texture(Output + "/Textures/Microscope_SpecSmooth.png", true, false));
            mat.SetFloat("_Smoothness", .65f);
            mat.SetTexture("_EmissionMap", Texture(textures + "emissive.tga", false, false));
            mat.SetColor("_EmissionColor", new Color(.25f, .3f, .34f));
            Save(mat, path); return mat;
        }

        private static Material Cabinet(bool glass)
        {
            string path = Output + (glass ? "/M_Cabinet_Glass.mat" : "/M_Cabinet_Enamel.mat");
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path); if (existing != null) return existing;
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            string textures = Source + "LaboratoryCabinet/textures/T_Laboratory_cabinet_";
            if (glass)
            {
                mat.SetColor("_BaseColor", new Color(.83f, .94f, 1f, .16f));
                mat.SetFloat("_Surface", 1); mat.SetFloat("_Blend", 0); mat.SetFloat("_ZWrite", 0);
                mat.SetFloat("_Smoothness", .72f); mat.SetFloat("_Metallic", 0);
            }
            else
            {
                mat.SetColor("_BaseColor", new Color(.94f, .97f, 1f));
                mat.SetTexture("_BaseMap", Texture(textures + "metal_Diffuse.jpeg", false, false));
                mat.SetTexture("_BumpMap", Texture(textures + "metal_Normal.jpeg", true, true)); mat.SetFloat("_BumpScale", .4f);
                mat.SetTexture("_MetallicGlossMap", Texture(Output + "/Textures/Cabinet_MetalSmooth.png", true, false));
                mat.SetFloat("_Metallic", 1); mat.SetFloat("_Smoothness", .6f);
                mat.SetTexture("_OcclusionMap", Texture(textures + "metal_AmbientOcclusion.jpeg", true, false));
                mat.SetFloat("_OcclusionStrength", .6f);
            }
            Save(mat, path); return mat;
        }

        private static Texture2D Texture(string path, bool linear, bool normal)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new FileNotFoundException(path);
            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (importer.textureType != type || importer.sRGBTexture == linear || importer.maxTextureSize != 1024 || importer.isReadable)
            {
                importer.textureType = type; importer.sRGBTexture = !linear; importer.maxTextureSize = 1024;
                importer.isReadable = false; importer.mipmapEnabled = true; importer.anisoLevel = 2;
                importer.textureCompression = TextureImporterCompression.Compressed; importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static void Save(Material material, string path)
        {
            if (material.GetColor("_EmissionColor").maxColorComponent > 0)
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            var type = Type.GetType("UnityEditor.Rendering.Universal.ShaderGUI.LitShader, Unity.RenderPipelines.Universal.Editor");
            if (type == null) throw new InvalidOperationException("URP Lit validator unavailable.");
            ((ShaderGUI)Activator.CreateInstance(type, true)).ValidateMaterial(material);
            AssetDatabase.CreateAsset(material, path);
        }
    }
}
