using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Scotoma.EditorScripts
{
    /// <summary>Builds the west-side service room without changing the public east approach or gameplay.</summary>
    public static class LobbyElectricalRoomTools
    {
        public const string Source = "Assets/ThirdParty/FactoryProps/ElectricalShield";
        public const string Output = "Assets/_Project/Materials/EntranceLobby/ElectricalRoom";
        private const string Shield = Source + "/Prefabs/Shield Metall rust.prefab";
        private const float DoorMin = 13.3f, DoorMax = 14.5f, DoorHeight = 2.3f;
        private static Transform room;
        private static int meshId;

        [MenuItem("Scotoma/Map/Prepare Lobby Electrical Room")]
        public static void Prepare()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Expected Edit mode.");
            var manifest = Path.GetFullPath("../../Temp/ElectricalShieldPaths.txt");
            if (!File.Exists(manifest)) throw new FileNotFoundException("Run Tools/install_electrical_shield.py --manifest-only first.");
            foreach (var original in File.ReadAllLines(manifest).OrderBy(p => p.Length))
            {
                if (!original.StartsWith("Assets/", StringComparison.Ordinal) || original.Contains("..")) throw new InvalidOperationException("Unsafe import manifest.");
                if (original == "Assets/Materials" || original == "Assets/Prefabs") continue;
                string target = Source + original.Substring(6);
                if (AssetDatabase.IsValidFolder(original)) continue;
                if (!File.Exists(original) || File.Exists(target)) continue;
                LobbyAssetMaterials.Folder(Path.GetDirectoryName(target).Replace('\\', '/'));
                string error = AssetDatabase.MoveAsset(original, target);
                if (!string.IsNullOrEmpty(error)) throw new IOException(error);
            }
            LobbyAssetMaterials.Folder(Output + "/Meshes");
            LobbyAssetMaterials.Folder(Output + "/Shield");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Shield);
            if (prefab == null) throw new FileNotFoundException(Shield);
            foreach (var original in prefab.GetComponentsInChildren<MeshRenderer>(true).SelectMany(r => r.sharedMaterials).Distinct())
                ConvertMaterial(original);
            foreach (var texture in prefab.GetComponentsInChildren<MeshRenderer>(true).SelectMany(r => r.sharedMaterials)
                         .SelectMany(m => m.GetTexturePropertyNames().Select(m.GetTexture)).Where(t => t != null).Distinct())
            {
                string path = AssetDatabase.GetAssetPath(texture);
                if (!path.StartsWith(Source, StringComparison.Ordinal)) continue;
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;
                importer.maxTextureSize = path.Contains("Box_") || path.Contains("box_") || path.Contains("Cup_") || path.Contains("Panel_") ? 2048 : 1024;
                importer.mipmapEnabled = true; importer.isReadable = false; importer.textureCompression = TextureImporterCompression.Compressed; importer.SaveAndReimport();
            }
            AssetDatabase.SaveAssets();
        }

        private static string MaterialPath(Material original) => Output + "/Shield/M_" + original.name.Replace('/', '_') + ".mat";
        private static Material ConvertMaterial(Material source)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath(source));
            if (material != null) return material;
            if (source.shader.name == "Universal Render Pipeline/Lit") material = new Material(source);
            else
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                material.SetColor("_BaseColor", source.HasProperty("_Color") ? source.GetColor("_Color") : Color.white);
                foreach (var mapping in new[] { ("_MainTex", "_BaseMap"), ("_BumpMap", "_BumpMap"), ("_MetallicGlossMap", "_MetallicGlossMap"), ("_OcclusionMap", "_OcclusionMap"), ("_EmissionMap", "_EmissionMap") })
                    if (source.HasProperty(mapping.Item1)) material.SetTexture(mapping.Item2, source.GetTexture(mapping.Item1));
                foreach (string property in new[] { "_Metallic", "_BumpScale", "_OcclusionStrength" })
                    if (source.HasProperty(property)) material.SetFloat(property, source.GetFloat(property));
                material.SetFloat("_Smoothness", source.HasProperty("_Glossiness") ? Mathf.Min(source.GetFloat("_Glossiness"), .5f) : .35f);
                if (source.HasProperty("_EmissionColor")) material.SetColor("_EmissionColor", source.GetColor("_EmissionColor"));
            }
            var guiType = TypeCache.GetTypesDerivedFrom<ShaderGUI>().First(t => t.FullName == "UnityEditor.Rendering.Universal.ShaderGUI.LitShader");
            ((ShaderGUI)Activator.CreateInstance(guiType, true)).ValidateMaterial(material);
            AssetDatabase.CreateAsset(material, MaterialPath(source)); return material;
        }

        private static GameObject ShieldInstance(Transform parent)
        {
            var wrapper = new GameObject("Electrical_Main_Distribution"); wrapper.transform.SetParent(parent, false);
            var source = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Shield), wrapper.transform);
            source.transform.localPosition = Vector3.zero;
            foreach (var renderer in source.GetComponentsInChildren<MeshRenderer>(true))
            {
                renderer.sharedMaterials = renderer.sharedMaterials.Select(ConvertMaterial).ToArray();
                renderer.gameObject.isStatic = true;
            }
            return wrapper;
        }

        public static void PreviewShield()
        {
            var preview = EditorSceneManager.NewPreviewScene();
            var holder = new GameObject("Preview"); SceneManager.MoveGameObjectToScene(holder, preview);
            var obj = ShieldInstance(holder.transform); var b = BoundsOf(obj);
            obj.transform.position -= b.center; b = BoundsOf(obj);
            var camera = new GameObject("PreviewCamera").AddComponent<Camera>(); SceneManager.MoveGameObjectToScene(camera.gameObject, preview);
            camera.scene = preview; camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.12f, .15f, .17f);
            camera.transform.position = new Vector3(2.8f, 1.0f, 2.2f); camera.transform.LookAt(Vector3.zero); camera.fieldOfView = 35;
            var light = new GameObject("PreviewLight").AddComponent<Light>(); SceneManager.MoveGameObjectToScene(light.gameObject, preview);
            light.type = LightType.Directional; light.intensity = 2; light.transform.rotation = Quaternion.Euler(35, -100, 0);
            var target = new RenderTexture(1000, 800, 24); var image = new Texture2D(1000, 800, TextureFormat.RGB24, false); var previous = RenderTexture.active;
            try { camera.targetTexture = target; camera.Render(); RenderTexture.active = target; image.ReadPixels(new Rect(0, 0, 1000, 800), 0, 0); image.Apply(); File.WriteAllBytes("Temp/Electrical_Shield_Preview.png", image.EncodeToPNG()); }
            finally { RenderTexture.active = previous; camera.targetTexture = null; UnityEngine.Object.DestroyImmediate(target); UnityEngine.Object.DestroyImmediate(image); EditorSceneManager.ClosePreviewScene(preview); }
        }

        [MenuItem("Scotoma/Map/Build West Lobby Electrical Room")]
        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != EntranceLobbyBuilder.ScenePath)
                throw new InvalidOperationException("Expected Entrance_Lobby in Edit mode.");
            if (GameObject.Find("Lobby_Electrical_Room") != null || AssetDatabase.LoadAssetAtPath<GameObject>(Shield) == null)
                throw new InvalidOperationException("Prepare the shield first; the room is built once.");
            var batches = UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None)
                .Where(f => f.name.StartsWith("Lobby2_Architectural_Finish", StringComparison.Ordinal)).ToArray();
            if (batches.Any(f => f.sharedMesh.vertexCount % 24 != 0 || f.sharedMesh.subMeshCount != 1))
                throw new InvalidOperationException("Unexpected lobby finishing batch structure.");
            File.Copy(scene.path, "Temp/ElectricalRoom_DiskBefore.unity", true);
            if (!EditorSceneManager.SaveScene(scene, "Temp/ElectricalRoom_LiveBefore.unity", true)) throw new IOException("Could not back up current scene.");
            foreach (var root in scene.GetRootGameObjects()) Undo.RegisterFullObjectHierarchyUndo(root, "Build west electrical room");
            LobbyAssetMaterials.Folder(Output + "/Meshes"); meshId = 0;
            room = new GameObject("Lobby_Electrical_Room").transform; Undo.RegisterCreatedObjectUndo(room.gameObject, "Create west electrical room");
            var plaster = GameObject.Find("West_Outer_Wall").GetComponent<MeshRenderer>().sharedMaterial;
            var floor = GameObject.Find("Lobby_Floor").GetComponent<MeshRenderer>().sharedMaterial;
            var steel = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/EntranceLobby/FacilityStyle/M_Lobby_Facility_Steel.mat");
            var tiles = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/EntranceLobby/FacilityStyle/M_Lobby_Facility_Wainscot.mat");

            GameObject.Find("West_Outer_Wall").SetActive(false);
            Box("West_Wall_South", new Vector3(-11.15f, 3.75f, DoorMin / 2), new Vector3(.3f, 7.5f, DoorMin), plaster);
            Box("West_Wall_North", new Vector3(-11.15f, 3.75f, (DoorMax + 22) / 2), new Vector3(.3f, 7.5f, 22 - DoorMax), plaster);
            Box("West_Wall_Door_Header", new Vector3(-11.15f, (DoorHeight + 7.5f) / 2, (DoorMin + DoorMax) / 2), new Vector3(.3f, 7.5f - DoorHeight, DoorMax - DoorMin), plaster);
            foreach (var batch in batches) CutFinish(batch);
            var baseboard = GameObject.Find("West_Baseboard"); var bb = baseboard.GetComponent<MeshRenderer>().bounds; var bm = baseboard.GetComponent<MeshRenderer>().sharedMaterial;
            baseboard.SetActive(false);
            Box("West_Baseboard_South", new Vector3(bb.center.x, bb.center.y, (bb.min.z + DoorMin) / 2), new Vector3(bb.size.x, bb.size.y, DoorMin - bb.min.z), bm, false);
            Box("West_Baseboard_North", new Vector3(bb.center.x, bb.center.y, (DoorMax + bb.max.z) / 2), new Vector3(bb.size.x, bb.size.y, bb.max.z - DoorMax), bm, false);
            foreach (var wear in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                if (wear.name == "Wall_Wear" && wear.bounds.center.x < -10.8f && wear.bounds.min.z < DoorMax && wear.bounds.max.z > DoorMin)
                    wear.transform.position += Vector3.forward * 1.1f;

            // Existing floor ends at X=-11.3; the new slab meets it without coplanar overlap.
            Box("Electrical_Floor", new Vector3(-12.6f, -.15f, 14), new Vector3(2.6f, .3f, 3.4f), floor, true, 1.5f);
            Box("Electrical_Ceiling", new Vector3(-12.6f, 3.2f, 14), new Vector3(2.6f, .2f, 3.4f), plaster);
            Box("Electrical_West_Wall", new Vector3(-13.8f, 1.55f, 14), new Vector3(.2f, 3.1f, 3.4f), plaster);
            foreach (float z in new[] { 12.4f, 15.6f })
            {
                Box(z < 14 ? "Electrical_South_Wall" : "Electrical_North_Wall", new Vector3(-12.5f, 1.55f, z), new Vector3(2.4f, 3.1f, .2f), plaster);
                Box("Electrical_Wainscot", new Vector3(-12.5f, .76f, z < 14 ? 12.513f : 15.487f), new Vector3(2.4f, .96f, .024f), tiles, false, .8f);
                Box("Electrical_Baseboard", new Vector3(-12.5f, .1f, z < 14 ? 12.53f : 15.47f), new Vector3(2.4f, .2f, .05f), steel, false);
            }
            Box("Electrical_West_Wainscot", new Vector3(-13.687f, .76f, 14), new Vector3(.024f, .96f, 3), tiles, false, .8f);
            Box("Electrical_West_Baseboard", new Vector3(-13.67f, .1f, 14), new Vector3(.05f, .2f, 3), steel, false);
            foreach (float z in new[] { DoorMin + .02f, DoorMax - .02f })
                Box("Electrical_Door_Jamb", new Vector3(-11.15f, 1.15f, z), new Vector3(.36f, 2.3f, .04f), steel);
            Box("Electrical_Door_Lintel", new Vector3(-11.15f, 2.27f, 13.9f), new Vector3(.36f, .06f, 1.2f), steel);
            Box("Electrical_Threshold", new Vector3(-11.15f, .012f, 13.9f), new Vector3(.6f, .024f, 1.12f), steel);
            Box("Electrical_Door_Open", new Vector3(-11.72f, 1.1f, 13.29f), new Vector3(1.08f, 2.2f, .045f), steel);
            Box("Electrical_Door_Handle", new Vector3(-12.13f, 1.05f, 13.335f), new Vector3(.16f, .035f, .04f), steel, false);

            var panel = ShieldInstance(room); panel.transform.GetChild(0).localRotation = Quaternion.Euler(90, 270, 180);
            panel.transform.localScale *= 1.6f / BoundsOf(panel).size.y;
            PlaceFloor(panel, new Vector3(-13.3f, .65f, 14.15f)); panel.transform.position += Vector3.right * (-13.66f - BoundsOf(panel).min.x);
            var body = panel.GetComponentsInChildren<MeshRenderer>().Single(r => r.name == "Box").bounds;
            var bodyBox = panel.AddComponent<BoxCollider>(); bodyBox.center = panel.transform.InverseTransformPoint(body.center); bodyBox.size = body.size / panel.transform.lossyScale.x;
            var lid = panel.GetComponentsInChildren<Transform>().Single(t => t.name == "Cup");
            var lidBounds = lid.GetComponent<MeshRenderer>().bounds; var hinge = new Vector3(lidBounds.center.x, lidBounds.center.y, lidBounds.min.z);
            foreach (var t in panel.GetComponentsInChildren<Transform>().Where(t => t.name == "Cup" || t.name == "lock").ToArray())
                if (t == lid || !t.IsChildOf(lid)) t.RotateAround(hinge, Vector3.up, 105);
            var lidBox = lid.gameObject.AddComponent<BoxCollider>(); var lb = lid.GetComponent<MeshFilter>().sharedMesh.bounds; lidBox.center = lb.center; lidBox.size = lb.size;

            const string pipe = "Assets/ThirdParty/PolyHaven/modular_industrial_pipes_01/modular_industrial_pipes_01_2k.fbx";
            var pipeObj = Part(pipe, "modular_industrial_pipes_01_pipe02", "Electrical_Ceiling_Pipe"); pipeObj.transform.rotation = Quaternion.Euler(0, 0, 90);
            pipeObj.transform.localScale *= 1.9f / BoundsOf(pipeObj).size.x; Center(pipeObj, new Vector3(-12.5f, 2.72f, 15.34f));
            const string cable = "Assets/ThirdParty/PolyHaven/modular_electric_cables/modular_electric_cables_2k.fbx";
            foreach (float z in new[] { 14.0f, 14.2f })
            {
                var obj = Part(cable, "cable_straight_long", "Electrical_Panel_Conduit"); obj.transform.rotation = Quaternion.Euler(0, 90, 0);
                Center(obj, new Vector3(-13.63f, 2.65f, z));
            }
            var junction = Part(cable, "cable_box_4way", "Electrical_Junction_Box"); junction.transform.rotation = Quaternion.Euler(0, 90, 0); Center(junction, new Vector3(-13.61f, 2.72f, 14.1f));
            Box("Electrical_Maintenance_Shelf", new Vector3(-12.7f, .76f, 15.23f), new Vector3(.9f, .06f, .4f), steel);
            foreach (float x in new[] { -13.05f, -12.35f }) Box("Electrical_Shelf_Leg", new Vector3(x, .36f, 15.34f), new Vector3(.04f, .72f, .04f), steel);
            var tools = new GameObject("Electrical_Tool_Chest"); tools.transform.SetParent(room, false);
            PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/PolyHaven/metal_tool_chest/metal_tool_chest_2k.fbx"), tools.transform);
            tools.transform.localScale *= .65f / BoundsOf(tools).size.x; PlaceFloor(tools, new Vector3(-12.7f, .795f, 15.23f));
            var tb = BoundsOf(tools); var tc = tools.AddComponent<BoxCollider>(); tc.center = tools.transform.InverseTransformPoint(tb.center); tc.size = tb.size / tools.transform.lossyScale.x;
            foreach (Transform t in tools.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = true;

            var fixture = Part(LobbyDownloadedAssets.Lamp, "mounted_fluorescent_lights_b", "Electrical_Fluorescent_Housing");
            Center(fixture, new Vector3(-12.4f, 3.02f, 14.2f));
            var light = new GameObject("Electrical_Ceiling_Light").AddComponent<Light>(); light.transform.SetParent(room, false);
            light.transform.position = new Vector3(-12.35f, 2.86f, 14.1f); light.transform.LookAt(new Vector3(-13.3f, 1.4f, 14.2f));
            light.type = LightType.Spot; light.spotAngle = 108; light.innerSpotAngle = 68; light.range = 4.4f; light.intensity = 5;
            light.color = new Color(.67f, .78f, .82f); light.shadows = LightShadows.Soft; light.shadowBias = .03f; light.shadowNormalBias = .2f;
            Box("Electrical_Room_Plaque", new Vector3(-10.972f, 2.5f, 13.9f), new Vector3(.025f, .19f, .92f), steel, false);
            Lettering();
            Physics.SyncTransforms(); AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Room save failed.");
            var probe = new GameObject("Electrical_Reflection").AddComponent<ReflectionProbe>(); probe.transform.SetParent(room, false);
            probe.transform.position = new Vector3(-12.5f, 1.5f, 14); probe.size = new Vector3(2.8f, 3.4f, 3.4f); probe.resolution = 128;
            probe.mode = ReflectionProbeMode.Baked; probe.boxProjection = true; probe.blendDistance = .15f; probe.nearClipPlane = .05f;
            probe.clearFlags = ReflectionProbeClearFlags.SolidColor; probe.backgroundColor = new Color(.025f, .035f, .04f);
            string reflection = Output + "/Electrical_Reflection.exr";
            if (!Lightmapping.BakeReflectionProbe(probe, reflection)) throw new IOException("Electrical reflection bake failed.");
            AssetDatabase.ImportAsset(reflection); probe.customBakedTexture = AssetDatabase.LoadAssetAtPath<Cubemap>(reflection);
            LobbyDecorationTools.BakeReflection(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Selection.activeGameObject = room.gameObject;
        }

        private static void CutFinish(MeshFilter filter)
        {
            var source = filter.sharedMesh; var points = source.vertices; var normals = source.normals; var oldUV = source.uv; var indices = source.triangles;
            var vertices = new List<Vector3>(); var outputNormals = new List<Vector3>(); var uv = new List<Vector2>(); var triangles = new List<int>(); bool changed = false;
            for (int start = 0; start < points.Length; start += 24)
            {
                var b = new Bounds(filter.transform.TransformPoint(points[start]), Vector3.zero);
                for (int i = 1; i < 24; i++) b.Encapsulate(filter.transform.TransformPoint(points[start + i]));
                bool cut = b.center.x < -10.8f && b.size.x < .3f && b.min.y < DoorHeight && b.max.z > DoorMin && b.min.z < DoorMax;
                var spans = cut ? new[] { (b.min.z, Mathf.Min(DoorMin, b.max.z)), (Mathf.Max(DoorMax, b.min.z), b.max.z) } : new[] { (b.min.z, b.max.z) };
                changed |= cut;
                foreach (var span in spans)
                {
                    if (span.Item2 - span.Item1 < .001f) continue;
                    int offset = vertices.Count;
                    for (int i = start; i < start + 24; i++)
                    {
                        var p = filter.transform.TransformPoint(points[i]);
                        if (cut) p.z = Mathf.Lerp(span.Item1, span.Item2, Mathf.InverseLerp(b.min.z, b.max.z, p.z));
                        vertices.Add(filter.transform.InverseTransformPoint(p)); outputNormals.Add(normals[i]);
                        var n = filter.transform.TransformDirection(normals[i]);
                        uv.Add(!cut ? oldUV[i] : Mathf.Abs(n.y) > .5f ? new Vector2(p.x, p.z) : Mathf.Abs(n.x) > .5f ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y));
                    }
                    foreach (int index in indices) if (index >= start && index < start + 24) triangles.Add(offset + index - start);
                }
            }
            if (!changed) return;
            var mesh = new Mesh { name = source.name + "_ElectricalDoor" }; mesh.SetVertices(vertices); mesh.SetNormals(outputNormals); mesh.SetUVs(0, uv); mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds(); mesh.RecalculateTangents(); AssetDatabase.CreateAsset(mesh, Output + "/Meshes/" + meshId++ + "_DoorFinish.asset"); filter.sharedMesh = mesh;
        }

        private static GameObject Box(string name, Vector3 p, Vector3 size, Material material, bool collision = true, float tile = 2)
        {
            if (material == null) throw new InvalidOperationException("Missing finish for " + name);
            var obj = GameObject.CreatePrimitive(PrimitiveType.Cube); obj.name = name; obj.transform.SetParent(room, false);
            obj.transform.position = p; obj.transform.localScale = size; obj.GetComponent<MeshRenderer>().sharedMaterial = material; obj.isStatic = true;
            if (!collision) UnityEngine.Object.DestroyImmediate(obj.GetComponent<Collider>());
            var filter = obj.GetComponent<MeshFilter>(); var mesh = UnityEngine.Object.Instantiate(filter.sharedMesh); var vertices = mesh.vertices; var uv = mesh.uv; var normals = mesh.normals;
            for (int i = 0; i < vertices.Length; i++) { var v = obj.transform.TransformPoint(vertices[i]) / tile; var n = normals[i]; uv[i] = Mathf.Abs(n.y) > .5f ? new Vector2(v.x, v.z) : Mathf.Abs(n.x) > .5f ? new Vector2(v.z, v.y) : new Vector2(v.x, v.y); }
            mesh.uv = uv; mesh.name = name; mesh.RecalculateTangents(); AssetDatabase.CreateAsset(mesh, Output + "/Meshes/" + meshId++ + "_" + name + ".asset"); filter.sharedMesh = mesh; return obj;
        }
        private static GameObject Part(string asset, string part, string name)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(asset).GetComponentsInChildren<MeshRenderer>().Single(r => r.name == part);
            var root = new GameObject(name); root.transform.SetParent(room, false);
            var child = new GameObject(part); child.transform.SetParent(root.transform, false); child.transform.localPosition = source.transform.position; child.transform.localRotation = source.transform.rotation; child.transform.localScale = source.transform.lossyScale;
            child.AddComponent<MeshFilter>().sharedMesh = source.GetComponent<MeshFilter>().sharedMesh; child.AddComponent<MeshRenderer>().sharedMaterials = source.sharedMaterials;
            root.isStatic = child.isStatic = true; return root;
        }
        private static void Center(GameObject obj, Vector3 center) => obj.transform.position += center - BoundsOf(obj).center;
        private static void PlaceFloor(GameObject obj, Vector3 p) { var b = BoundsOf(obj); obj.transform.position += p - new Vector3(b.center.x, b.min.y, b.center.z); }

        private static void Lettering()
        {
            const string words = "ELECTRICAL"; const int size = 64;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); font.RequestCharactersInTexture(words, size);
            var atlas = font.material.mainTexture; var target = RenderTexture.GetTemporary(atlas.width, atlas.height); var previous = RenderTexture.active; var texture = new Texture2D(atlas.width, atlas.height, TextureFormat.RGBA32, false);
            try { Graphics.Blit(atlas, target); RenderTexture.active = target; texture.ReadPixels(new Rect(0, 0, atlas.width, atlas.height), 0, 0); texture.Apply(); }
            finally { RenderTexture.active = previous; RenderTexture.ReleaseTemporary(target); }
            string path = Output + "/Electrical_Lettering.png"; File.WriteAllBytes(path, texture.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(texture); AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path); importer.sRGBTexture = false; importer.mipmapEnabled = true; importer.wrapMode = TextureWrapMode.Clamp; importer.SaveAndReimport();
            var material = new Material(Shader.Find("Scotoma/World Lettering")); material.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(path)); AssetDatabase.CreateAsset(material, Output + "/M_Electrical_Lettering.mat");
            font.GetCharacterInfo('H', out var cap, size); float unit = .07f / (cap.maxY - cap.minY); float width = 0;
            foreach (char c in words) if (font.GetCharacterInfo(c, out var glyph, size)) width += glyph.advance;
            float x = -width / 2; var vertices = new List<Vector3>(); var uv = new List<Vector2>(); var indices = new List<int>();
            foreach (char c in words)
            {
                if (!font.GetCharacterInfo(c, out var glyph, size)) continue;
                int k = vertices.Count;
                foreach (var point in new[] { new Vector2(x + glyph.minX, glyph.minY), new Vector2(x + glyph.minX, glyph.maxY), new Vector2(x + glyph.maxX, glyph.maxY), new Vector2(x + glyph.maxX, glyph.minY) })
                    vertices.Add(new Vector3(-10.955f, 2.465f + point.y * unit, 13.9f + point.x * unit));
                uv.AddRange(new[] { glyph.uvBottomLeft, glyph.uvTopLeft, glyph.uvTopRight, glyph.uvBottomRight }); indices.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 }); x += glyph.advance;
            }
            var mesh = new Mesh { name = "Electrical_Room_Sign" }; mesh.SetVertices(vertices); mesh.SetUVs(0, uv); mesh.SetTriangles(indices, 0); mesh.SetColors(Enumerable.Repeat(new Color(.38f, .43f, .41f), vertices.Count).ToList()); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, Output + "/Meshes/Electrical_Room_Sign.asset"); var obj = new GameObject(mesh.name); obj.transform.SetParent(room, false); obj.AddComponent<MeshFilter>().sharedMesh = mesh; obj.AddComponent<MeshRenderer>().sharedMaterial = material; obj.isStatic = true;
        }

        private static Bounds BoundsOf(GameObject obj) => LobbyDownloadedDetailsTools.BoundsOf(obj);
    }
}
