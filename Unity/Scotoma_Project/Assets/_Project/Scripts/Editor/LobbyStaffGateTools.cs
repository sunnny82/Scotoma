using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Scotoma.EditorScripts
{
    /// <summary>Prepares the licensed gate subset and builds the east-side staff checkpoint.</summary>
    public static class LobbyStaffGateTools
    {
        public const string Source = "Assets/ThirdParty/RetroStyleGames/StaffGate";
        public const string Model = Source + "/Gates_And_Vending.fbx";
        public const string Output = "Assets/_Project/Materials/EntranceLobby/StaffGate";
        private const string Prefix = Source + "/MI_RSG_Subway_Turnstile_01_";

        [MenuItem("Scotoma/Map/Prepare Lobby Staff Gate")]
        public static void Prepare()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Expected Edit mode.");
            LobbyAssetMaterials.Folder(Output); LobbyAssetMaterials.Folder(Source + "/Derived");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(Output + "/M_Staff_Gate.mat");
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, Output + "/M_Staff_Gate.mat"); }
            mat.SetTexture("_BaseMap", Texture(Prefix + "BaseColor.png"));
            mat.SetColor("_BaseColor", new Color(.70f, .76f, .77f));
            mat.SetTexture("_BumpMap", Texture(Prefix + "Normal.png", true, true)); mat.SetFloat("_BumpScale", .65f);
            mat.SetTexture("_OcclusionMap", Texture(Prefix + "Occlusion.png", true)); mat.SetFloat("_OcclusionStrength", .6f);
            var original = Texture(Prefix + "MetallicRoughness.png", true, false, true);
            var pixels = original.GetPixels32();
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(pixels[i].b, 0, 0, (byte)(255 - pixels[i].g));
            var packed = new Texture2D(original.width, original.height, TextureFormat.RGBA32, false, true);
            packed.SetPixels32(pixels); packed.Apply(); string maskPath = Source + "/Derived/Gate_MetalSmooth.png";
            File.WriteAllBytes(maskPath, packed.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(packed); AssetDatabase.ImportAsset(maskPath);
            mat.SetTexture("_MetallicGlossMap", Texture(maskPath, true)); mat.SetFloat("_Metallic", 1); mat.SetFloat("_Smoothness", .45f);
            mat.SetTexture("_EmissionMap", Texture(Prefix + "Emissive.png")); mat.SetColor("_EmissionColor", new Color(.12f, .16f, .14f));
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive; Validate(mat); mat.EnableKeyword("_EMISSION");
            var importer = (ModelImporter)AssetImporter.GetAtPath(Model);
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Turnstile"), mat);
            importer.importAnimation = false; importer.importCameras = false; importer.importLights = false;
            importer.isReadable = false; importer.SaveAndReimport();
            var maskImporter = (TextureImporter)AssetImporter.GetAtPath(Prefix + "MetallicRoughness.png");
            maskImporter.isReadable = false; maskImporter.SaveAndReimport();
            EditorUtility.SetDirty(mat); AssetDatabase.SaveAssets();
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

        private static void Validate(Material mat)
        {
            var type = TypeCache.GetTypesDerivedFrom<ShaderGUI>().First(t => t.FullName == "UnityEditor.Rendering.Universal.ShaderGUI.LitShader");
            ((ShaderGUI)Activator.CreateInstance(type, true)).ValidateMaterial(mat);
        }

        [MenuItem("Scotoma/Map/Build East Lobby Staff Gate")]
        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != EntranceLobbyBuilder.ScenePath || scene.isDirty)
                throw new InvalidOperationException("Open the saved Entrance_Lobby in Edit mode.");
            if (GameObject.Find("Lobby_Staff_Checkpoint") != null) throw new InvalidOperationException("Checkpoint already exists; edit it in place.");
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(Model);
            var gateMaterial = AssetDatabase.LoadAssetAtPath<Material>(Output + "/M_Staff_Gate.mat");
            if (source == null || gateMaterial == null) throw new InvalidOperationException("Prepare gate sources first.");
            File.Copy(scene.path, "Temp/Lobby_Before_Staff_Checkpoint.unity", true);
            foreach (var obj in scene.GetRootGameObjects()) Undo.RegisterFullObjectHierarchyUndo(obj, "Build east staff checkpoint");
            var root = new GameObject("Lobby_Staff_Checkpoint").transform;
            Undo.RegisterCreatedObjectUndo(root.gameObject, "Create staff checkpoint");
            var frames = new GameObject("Partition_Frames").transform; frames.SetParent(root, false);
            var panes = new GameObject("Partition_Glass").transform; panes.SetParent(root, false);
            var metal = AssetDatabase.LoadAssetAtPath<Material>(Output + "/M_Partition_Steel.mat");
            if (metal == null)
            {
                metal = new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/EntranceLobby/FacilityStyle/M_Lobby_Facility_Steel.mat"));
                metal.name = "M_Partition_Steel"; metal.SetFloat("_Smoothness", .22f); AssetDatabase.CreateAsset(metal, Output + "/M_Partition_Steel.mat");
            }
            var glass = AssetDatabase.LoadAssetAtPath<Material>(Output + "/M_Partition_Glass.mat");
            if (glass == null)
            {
                glass = new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/EntranceLobby/M_Lobby_Glass.mat"));
                glass.name = "M_Partition_Glass"; glass.SetColor("_BaseColor", new Color(.23f, .34f, .36f, .16f));
                glass.SetFloat("_Smoothness", .18f); glass.SetFloat("_SpecularHighlights", 0); glass.SetFloat("_Cull", 2);
                Validate(glass); AssetDatabase.CreateAsset(glass, Output + "/M_Partition_Glass.mat");
            }
            var left = Part(source, "Turnstile_Entrance_A", "Gate_Left_Reader_Unit", root, gateMaterial);
            var right = Part(source, "Turnstile_Entrance_A", "Gate_Right_Reader_Unit", root, gateMaterial);
            left.transform.rotation = right.transform.rotation = Quaternion.Euler(0, 90, 0);
            float thickness = BoundsOf(left).size.x;
            Place(left, new Vector3(5.6f - (1.2f + thickness) / 2, 0, 10));
            Place(right, new Vector3(5.6f + (1.2f + thickness) / 2, 0, 10));
            AddBox(left); AddBox(right);
            var lb = BoundsOf(left); var rb = BoundsOf(right);
            // Keep the native pedestrian door open on the staff side while this is an exploration map.
            var leaf = Part(source, "Turnstile_Door", "Gate_Leaf_Open", root, gateMaterial);
            var leafSize = BoundsOf(leaf).size; var leafScale = leaf.transform.localScale;
            leafScale.z *= 1.15f / leafSize.z; leaf.transform.localScale = leafScale;
            Place(leaf, new Vector3(lb.max.x - .035f, .06f, lb.max.z + .575f)); AddBox(leaf);

            Partition(-11, -4.45f, 10, true, "West_Closed");
            Partition(-3.57f, -2.98f, 9.55f, false, "West_Counter_Infill");
            Partition(2.98f, 3.57f, 9.55f, false, "East_Counter_Infill");
            Partition(4.45f, lb.min.x, 10, false, "East_Column_Infill");
            Partition(rb.max.x, 11, 10, true, "East_Closed");
            CombineFrames(frames, metal);
            AssetDatabase.SaveAssets(); Physics.SyncTransforms(); EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save checkpoint.");
            LobbyDecorationTools.BakeReflection(); Selection.activeGameObject = root.gameObject;
            Debug.Log("SCOTOMA: east staff gate at X5.6/Z10 with 1.2m clear lane; closed side partitions and open pedestrian leaf.");

            void Partition(float minX, float maxX, float z, bool transparent, string name)
            {
                float width = maxX - minX;
                if (width <= 0) throw new InvalidOperationException("Invalid partition segment " + name);
                var collision = new GameObject(name + "_Collision"); collision.transform.SetParent(root, false);
                collision.transform.position = new Vector3((minX + maxX) / 2, .63f, z);
                collision.AddComponent<BoxCollider>().size = new Vector3(width, 1.26f, .12f);
                if (!transparent)
                {
                    Box(name, frames, collision.transform.position, new Vector3(width, 1.26f, .07f), metal); return;
                }
                int count = Mathf.CeilToInt(width / 2.2f); float step = width / count;
                for (int i = 0; i <= count; i++)
                    Box(name + "_Post", frames, new Vector3(minX + step * i, .63f, z), new Vector3(.06f, 1.26f, .075f), metal);
                Box(name + "_Top_Rail", frames, new Vector3((minX + maxX) / 2, 1.245f, z), new Vector3(width, .045f, .075f), metal);
                Box(name + "_Kick_Rail", frames, new Vector3((minX + maxX) / 2, .095f, z), new Vector3(width, .13f, .075f), metal);
                for (int i = 0; i < count; i++)
                    Box(name + "_Pane_" + i, panes, new Vector3(minX + step * (i + .5f), .695f, z), new Vector3(step - .07f, 1.03f, .018f), glass);
            }
        }

        [MenuItem("Scotoma/Map/Add West Lobby Staff Gate (Plan 2)")]
        public static void AddWestGate()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != EntranceLobbyBuilder.ScenePath || scene.isDirty)
                throw new InvalidOperationException("Open the saved Entrance_Lobby in Edit mode.");
            var checkpoint = GameObject.Find("Lobby_Staff_Checkpoint");
            if (checkpoint == null || checkpoint.transform.Find("West_Staff_Gate") != null)
                throw new InvalidOperationException("Expected the existing single east gate; this conversion runs once.");
            var originalFrame = checkpoint.transform.Find("Partition_Frames/Combined_Partition_Frames").GetComponent<MeshFilter>();
            if (originalFrame.sharedMesh.vertexCount % 24 != 0 || originalFrame.sharedMesh.subMeshCount != 1)
                throw new InvalidOperationException("Unexpected partition frame mesh.");
            var originals = new[] { "Gate_Left_Reader_Unit", "Gate_Right_Reader_Unit", "Gate_Leaf_Open" }
                .Select(n => checkpoint.transform.Find(n).gameObject).ToArray();
            var eastLeft = BoundsOf(originals[0]); var eastRight = BoundsOf(originals[1]);
            float shift = -(eastLeft.center.x + eastRight.center.x);
            var metal = AssetDatabase.LoadAssetAtPath<Material>(Output + "/M_Partition_Steel.mat");
            var glass = AssetDatabase.LoadAssetAtPath<Material>(Output + "/M_Partition_Glass.mat");
            if (metal == null || glass == null) throw new InvalidOperationException("Missing existing checkpoint materials.");
            File.Copy(scene.path, "Temp/Lobby_Before_Two_Staff_Gates.unity", true);
            Undo.RegisterFullObjectHierarchyUndo(checkpoint, "Add west staff gate");
            var west = new GameObject("West_Staff_Gate").transform; west.SetParent(checkpoint.transform, false);
            Undo.RegisterCreatedObjectUndo(west.gameObject, "Create west staff gate");
            var copies = originals.Select(obj =>
            {
                var copy = UnityEngine.Object.Instantiate(obj, west, true);
                copy.name = "West_" + obj.name; copy.transform.position += new Vector3(shift, 0, 0); return copy;
            }).ToArray();
            var left = BoundsOf(copies[0]); var right = BoundsOf(copies[1]);
            checkpoint.transform.Find("West_Closed_Collision").gameObject.SetActive(false);
            foreach (Transform pane in checkpoint.transform.Find("Partition_Glass"))
                if (pane.name.StartsWith("West_Closed_Pane_", StringComparison.Ordinal)) pane.gameObject.SetActive(false);

            // Remove only the old west boxes from the shared batch; preserve the east gate and counter infills.
            var source = originalFrame.sharedMesh; var vertices = source.vertices;
            var keep = new bool[vertices.Length];
            for (int start = 0; start < vertices.Length; start += 24)
            {
                var b = new Bounds(vertices[start], Vector3.zero);
                for (int i = 1; i < 24; i++) b.Encapsulate(vertices[start + i]);
                var world = originalFrame.transform.TransformPoint(b.center);
                bool remove = world.x <= -4.44f && Mathf.Abs(world.z - 10) < .1f;
                for (int i = start; i < start + 24; i++) keep[i] = !remove;
            }
            var remap = new int[vertices.Length]; int count = 0;
            for (int i = 0; i < remap.Length; i++) remap[i] = keep[i] ? count++ : -1;
            var indices = source.triangles.Where(i => keep[i]).Select(i => remap[i]).ToArray();
            var fixedMesh = new Mesh { name = "Checkpoint_Fixed_Frames_TwoGates",
                vertices = vertices.Where((v, i) => keep[i]).ToArray(),
                normals = source.normals.Where((v, i) => keep[i]).ToArray(),
                uv = source.uv.Where((v, i) => keep[i]).ToArray(), triangles = indices };
            fixedMesh.RecalculateBounds(); fixedMesh.RecalculateTangents();
            AssetDatabase.CreateAsset(fixedMesh, Output + "/Meshes/Checkpoint_Fixed_Frames_TwoGates.asset");
            originalFrame.sharedMesh = fixedMesh;

            var frames = new GameObject("West_Partition_Frames").transform; frames.SetParent(west, false);
            float width = left.min.x + 11; int panels = Mathf.CeilToInt(width / 2.2f); float step = width / panels;
            Segment(-11, left.min.x, "West_Outer_Partition");
            for (int i = 0; i <= panels; i++)
                Box("West_Post", frames, new Vector3(-11 + step * i, .63f, 10), new Vector3(.06f, 1.26f, .075f), metal);
            Box("West_Top_Rail", frames, new Vector3(-11 + width / 2, 1.245f, 10), new Vector3(width, .045f, .075f), metal);
            Box("West_Kick_Rail", frames, new Vector3(-11 + width / 2, .095f, 10), new Vector3(width, .13f, .075f), metal);
            var panes = new GameObject("West_Partition_Glass").transform; panes.SetParent(west, false);
            for (int i = 0; i < panels; i++)
                Box("West_New_Pane_" + i, panes, new Vector3(-11 + step * (i + .5f), .695f, 10), new Vector3(step - .07f, 1.03f, .018f), glass);
            Segment(right.max.x, -4.45f, "West_Column_Infill");
            Box("West_Column_Infill", frames, new Vector3((right.max.x - 4.45f) / 2, .63f, 10), new Vector3(-4.45f - right.max.x, 1.26f, .07f), metal);
            CombineFrames(frames, metal, "West_Gate_Partition_Frames");
            AssetDatabase.SaveAssets(); Physics.SyncTransforms(); EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save two-gate layout.");
            LobbyDecorationTools.BakeReflection(); Selection.activeGameObject = checkpoint;
            Debug.Log("SCOTOMA: plan 2 saved, matching 1.2m staff gates at X +/-5.6/Z10.");

            void Segment(float min, float max, string name)
            {
                if (max <= min) throw new InvalidOperationException("Invalid west partition segment.");
                var obj = new GameObject(name + "_Collision"); obj.transform.SetParent(west, false);
                obj.transform.position = new Vector3((min + max) / 2, .63f, 10);
                obj.AddComponent<BoxCollider>().size = new Vector3(max - min, 1.26f, .12f);
            }
        }

        private static GameObject Part(GameObject source, string partName, string name, Transform parent, Material material)
        {
            var original = source.GetComponentsInChildren<MeshRenderer>().First(r => r.name == partName);
            var wrapper = new GameObject(name); wrapper.transform.SetParent(parent, false);
            var obj = new GameObject(partName); obj.transform.SetParent(wrapper.transform, false);
            obj.transform.localPosition = original.transform.position; obj.transform.localRotation = original.transform.rotation;
            obj.transform.localScale = original.transform.lossyScale;
            obj.AddComponent<MeshFilter>().sharedMesh = original.GetComponent<MeshFilter>().sharedMesh;
            obj.AddComponent<MeshRenderer>().sharedMaterial = material;
            obj.isStatic = wrapper.isStatic = true; return wrapper;
        }

        private static Bounds BoundsOf(GameObject obj) => LobbyDownloadedDetailsTools.BoundsOf(obj);
        private static void Place(GameObject obj, Vector3 floorCenter)
        {
            var b = BoundsOf(obj); obj.transform.position += floorCenter - new Vector3(b.center.x, b.min.y, b.center.z);
        }
        private static void AddBox(GameObject obj)
        {
            var b = BoundsOf(obj); var box = obj.AddComponent<BoxCollider>();
            box.center = obj.transform.InverseTransformPoint(b.center);
            var size = obj.transform.InverseTransformVector(b.size);
            box.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
        }
        private static void Box(string name, Transform parent, Vector3 center, Vector3 size, Material material)
        {
            var obj = GameObject.CreatePrimitive(PrimitiveType.Cube); obj.name = name; obj.transform.SetParent(parent, false);
            obj.transform.position = center; obj.transform.localScale = size; obj.GetComponent<MeshRenderer>().sharedMaterial = material;
            obj.isStatic = true; UnityEngine.Object.DestroyImmediate(obj.GetComponent<Collider>());
        }
        private static void CombineFrames(Transform parent, Material material, string meshName = "Checkpoint_Frames")
        {
            var filters = parent.GetComponentsInChildren<MeshFilter>();
            var mesh = new Mesh { name = "Staff_Checkpoint_Frames" };
            mesh.CombineMeshes(filters.Select(f => new CombineInstance { mesh = f.sharedMesh, transform = f.transform.localToWorldMatrix }).ToArray(), true, true);
            mesh.RecalculateBounds(); LobbyAssetMaterials.Folder(Output + "/Meshes");
            AssetDatabase.CreateAsset(mesh, Output + "/Meshes/" + meshName + ".asset");
            foreach (var f in filters) UnityEngine.Object.DestroyImmediate(f.gameObject);
            var obj = new GameObject("Combined_Partition_Frames"); obj.transform.SetParent(parent, false);
            obj.AddComponent<MeshFilter>().sharedMesh = mesh; obj.AddComponent<MeshRenderer>().sharedMaterial = material; obj.isStatic = true;
        }

        public static void Preview(string part, string output)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            var obj = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Model));
            SceneManager.MoveGameObjectToScene(obj, scene);
            foreach (var r in obj.GetComponentsInChildren<MeshRenderer>()) if (r.name != part) r.gameObject.SetActive(false);
            var bounds = LobbyDownloadedDetailsTools.BoundsOf(obj); obj.transform.position -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            var light = new GameObject("PreviewLight").AddComponent<Light>(); SceneManager.MoveGameObjectToScene(light.gameObject, scene);
            light.type = LightType.Directional; light.intensity = 2; light.transform.rotation = Quaternion.Euler(45, -25, 0);
            var camera = new GameObject("PreviewCamera").AddComponent<Camera>(); SceneManager.MoveGameObjectToScene(camera.gameObject, scene);
            camera.scene = scene; camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.12f, .15f, .17f);
            camera.transform.position = new Vector3(3, 2.5f, -4); camera.transform.LookAt(new Vector3(0, .9f, 0));
            var target = new RenderTexture(1000, 800, 24); var image = new Texture2D(1000, 800, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            try
            {
                camera.targetTexture = target; camera.Render(); RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, 1000, 800), 0, 0); image.Apply(); File.WriteAllBytes(output, image.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous; camera.targetTexture = null;
                UnityEngine.Object.DestroyImmediate(image); UnityEngine.Object.DestroyImmediate(target); EditorSceneManager.ClosePreviewScene(scene);
            }
        }
    }
}
