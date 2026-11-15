using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Scotoma.EditorScripts
{
    /// <summary>Relocates the service room below grade and adds a two-flight industrial stair.</summary>
    public static class LobbyBasementTools
    {
        public const string Output = "Assets/_Project/Materials/EntranceLobby/Basement";
        public const string Source = "Assets/ThirdParty/PolyHaven/modular_fire_escape";
        private const float Depth = -3.3f;

        [MenuItem("Scotoma/Map/Prepare Basement Stair Materials")]
        public static void Prepare()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Expected Edit mode.");
            LobbyAssetMaterials.Folder(Output + "/Meshes");
            foreach (string index in new[] { "01", "02" })
            {
                string materialPath = Output + "/M_Stair_" + index + ".mat";
                if (AssetDatabase.LoadAssetAtPath<Material>(materialPath) != null) continue;
                string prefix = Source + "/textures/modular_fire_escape_" + index;
                var diffuse = Texture(prefix + "_diff_1k.png", false, false);
                var normal = Texture(prefix + "_nor_gl_1k.png", true, true);
                var rough = Texture(prefix + "_rough_1k.png", true, false, true);
                var metal = Texture(prefix + "_metal_1k.png", true, false, true);
                try
                {
                    var r = rough.GetPixels32(); var m = metal.GetPixels32();
                    if (r.Length != m.Length) throw new InvalidOperationException("Mismatched stair maps.");
                    var colors = new Color32[r.Length];
                    for (int i = 0; i < colors.Length; i++) colors[i] = new Color32((byte)Mathf.Min(m[i].r, 115), 0, 0, (byte)(255 - r[i].r));
                    var texture = new Texture2D(rough.width, rough.height, TextureFormat.RGBA32, false, true);
                    texture.SetPixels32(colors); texture.Apply();
                    string maskPath = Output + "/Stair_" + index + "_MetalSmooth.png";
                    File.WriteAllBytes(maskPath, texture.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(texture); AssetDatabase.ImportAsset(maskPath);
                    var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "M_Stair_" + index, enableInstancing = true };
                    material.SetTexture("_BaseMap", diffuse); material.SetTexture("_BumpMap", normal); material.SetTexture("_MetallicGlossMap", Texture(maskPath, true, false));
                    material.SetColor("_BaseColor", new Color(.8f, .84f, .84f)); material.SetFloat("_Metallic", 1); material.SetFloat("_Smoothness", .35f);
                    material.SetFloat("_BumpScale", .7f); material.SetFloat("_AlphaClip", 1); material.SetFloat("_Cutoff", .4f); material.SetFloat("_Cull", 0);
                    ExpansionGeometry.Validate(material); AssetDatabase.CreateAsset(material, materialPath);
                }
                finally
                {
                    Texture(prefix + "_rough_1k.png", true, false);
                    Texture(prefix + "_metal_1k.png", true, false);
                }
            }
            var importer = (ModelImporter)AssetImporter.GetAtPath(Source + "/modular_fire_escape_1k.fbx");
            importer.importAnimation = false; importer.importCameras = false; importer.importLights = false; importer.SaveAndReimport();
            AssetDatabase.SaveAssets();
        }

        private static Texture2D Texture(string path, bool linear, bool normal, bool readable = false)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new FileNotFoundException(path);
            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (importer.sRGBTexture == linear || importer.textureType != type || importer.isReadable != readable || importer.maxTextureSize != 1024)
            {
                importer.sRGBTexture = !linear; importer.textureType = type; importer.isReadable = readable; importer.maxTextureSize = 1024;
                importer.mipmapEnabled = true; importer.textureCompression = TextureImporterCompression.Compressed; importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        [MenuItem("Scotoma/Map/Move Electrical Room Below Ground")]
        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != EntranceLobbyBuilder.ScenePath || scene.isDirty)
                throw new InvalidOperationException("Open the saved lobby in Edit mode.");
            if (GameObject.Find("Lobby_Basement_Stairs") != null || Mathf.Abs(GameObject.Find("Electrical_Floor").transform.position.y + .15f) > .01f)
                throw new InvalidOperationException("Expected the original ground-level electrical room.");
            var material = AssetDatabase.LoadAssetAtPath<Material>(Output + "/M_Stair_01.mat");
            if (material == null) throw new InvalidOperationException("Prepare the 1K stair materials first.");
            ExpansionGeometry.Backup(scene, "Basement");
            var oldRoom = GameObject.Find("Lobby_Electrical_Room").transform;
            var basement = new GameObject("Electrical_Basement").transform;
            Undo.RegisterCreatedObjectUndo(basement.gameObject, "Move electrical room underground"); basement.SetParent(oldRoom, true);
            foreach (var t in oldRoom.Cast<Transform>().Where(t => t != basement && !t.name.StartsWith("West_Wall_", StringComparison.Ordinal) && !t.name.StartsWith("West_Baseboard_", StringComparison.Ordinal)).ToArray())
                t.SetParent(basement, true);
            basement.position += new Vector3(-4, Depth, 0);
            var stairs = new GameObject("Lobby_Basement_Stairs").transform;
            Undo.RegisterCreatedObjectUndo(stairs.gameObject, "Add basement metal stairs");
            var build = new ExpansionGeometry(stairs, Output);
            var plaster = GameObject.Find("West_Wall_South").GetComponent<Renderer>().sharedMaterial;
            var steel = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/EntranceLobby/FacilityStyle/M_Lobby_Facility_Steel.mat");
            var floor = GameObject.Find("Lobby_Floor").GetComponent<Renderer>().sharedMaterial;
            var tread = AssetDatabase.LoadAssetAtPath<Material>(Output + "/M_Stair_02.mat");

            build.Box("Stairwell_Basement_Floor", new Vector3(-12.3f, Depth - .15f, 12.5f), new Vector3(4, .3f, 6.2f), floor, true, 1.2f);
            build.Box("Stairwell_Roof", new Vector3(-12.3f, 3.25f, 12.5f), new Vector3(4.3f, .3f, 6.5f), plaster);
            build.Box("Stairwell_South_Wall", new Vector3(-12.3f, -.1f, 9.25f), new Vector3(4.3f, 6.4f, .3f), plaster);
            build.Box("Stairwell_North_Wall", new Vector3(-12.3f, -.1f, 15.75f), new Vector3(4.3f, 6.4f, .3f), plaster);
            build.Box("Stairwell_East_Below_Grade", new Vector3(-10.4f, (Depth - .3f) / 2, 12.5f), new Vector3(.2f, -Depth - .3f, 6.2f), plaster);
            build.Box("Stairwell_West_Upper", new Vector3(-14.15f, 1.45f, 12.5f), new Vector3(.3f, 3.3f, 6.2f), plaster);
            build.Box("Stairwell_West_Lower_South", new Vector3(-14.15f, -1.75f, 10.85f), new Vector3(.3f, 3.1f, 2.9f), plaster);
            // Shared wall between the lower landing and the relocated room; leave the original 1.12 m doorway.
            build.Box("Basement_Room_East_South", new Vector3(-14.15f, -1.75f, 12.8f), new Vector3(.3f, 3.1f, 1), plaster);
            build.Box("Basement_Room_East_North", new Vector3(-14.15f, -1.75f, 15.1f), new Vector3(.3f, 3.1f, 1.2f), plaster);
            build.Box("Basement_Room_Door_Header", new Vector3(-14.15f, -.6f, 13.9f), new Vector3(.3f, .8f, 1.2f), plaster);
            build.Box("Stairs_Upper_Landing", new Vector3(-12.3f, -.10f, 14.55f), new Vector3(4, .2f, 2.3f), tread);
            build.Box("Stairs_Middle_Landing", new Vector3(-12.3f, -1.75f, 10.05f), new Vector3(4, .2f, 1.3f), tread);
            Flight(build, -11.35f, -1.65f, false, material, steel);
            Flight(build, -13.25f, Depth, true, material, steel);
            Beam(build, "Upper_Landing_Guard", new Vector3(-14.0f, 1.05f, 13.43f), new Vector3(-12.08f, 1.05f, 13.43f), .045f, steel);
            Beam(build, "Upper_Landing_Midrail", new Vector3(-14.0f, .55f, 13.43f), new Vector3(-12.08f, .55f, 13.43f), .035f, steel);
            foreach (float x in new[] { -13.9f, -12.8f, -12.1f })
                build.Box("Landing_Guard_Post", new Vector3(x, .525f, 13.43f), new Vector3(.045f, 1.05f, .045f), steel);
            // Heavy support legs and cross-members keep the open steel stair visually grounded.
            foreach (float x in new[] { -13.9f, -10.7f })
                build.Box("Landing_Steel_Support", new Vector3(x, (Depth - 1.85f) / 2, 10.1f), new Vector3(.12f, 1.45f, .12f), steel);
            build.Box("Landing_Steel_Crossbeam", new Vector3(-12.3f, -1.9f, 10.1f), new Vector3(3.3f, .18f, .12f), steel);
            foreach (string name in new[] { "Electrical_Room_Plaque", "Electrical_Room_Sign" })
            {
                var source = GameObject.Find(name);
                if (source == null) continue;
                var copy = UnityEngine.Object.Instantiate(source, stairs); copy.name = "Basement_Entrance_" + name;
                copy.transform.position += new Vector3(4, -Depth, 0);
                Undo.RegisterCreatedObjectUndo(copy, "Keep electrical entrance label");
            }
            build.Light("Stair_Entry_Light", new Vector3(-11.3f, 2.8f, 14.25f), new Color(.68f, .76f, .78f), 2.5f, 6.5f, true);
            build.Light("Stair_Turn_Light", new Vector3(-12.3f, .85f, 10.15f), new Color(.67f, .74f, .72f), 2.5f, 4.4f, false);
            build.Light("Stair_Bottom_Light", new Vector3(-13.1f, -.75f, 14.4f), new Color(.74f, .70f, .58f), 2, 4, false);
            var fixture = GameObject.Find("Electrical_Fluorescent_Housing");
            foreach (var p in new[] { new Vector3(-11.3f, 2.95f, 14.25f), new Vector3(-12.3f, 1.05f, 10.15f), new Vector3(-13.1f, -.45f, 14.4f) })
            {
                var copy = UnityEngine.Object.Instantiate(fixture, stairs); copy.name = "Stair_Fluorescent_Housing";
                ExpansionGeometry.Place(copy, p); Undo.RegisterCreatedObjectUndo(copy, "Add stair light fixture");
            }
            build.Reflection("Stairwell_Reflection", new Vector3(-12.3f, -.7f, 12.5f), new Vector3(4, 6.4f, 6.2f));
            FinishFixtures();
            Physics.SyncTransforms(); AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Selection.activeGameObject = stairs.gameObject;
        }

        public static void FinishFixtures()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Expected Edit mode.");
            var root = GameObject.Find("Lobby_Basement_Stairs").transform;
            var originalSteel = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/EntranceLobby/FacilityStyle/M_Lobby_Facility_Steel.mat");
            string railPath = Output + "/M_Stair_Rail_Steel.mat";
            var rail = AssetDatabase.LoadAssetAtPath<Material>(railPath);
            if (rail == null)
            {
                rail = new Material(originalSteel) { name = "M_Stair_Rail_Steel" };
                rail.SetTexture("_MetallicGlossMap", null); rail.SetFloat("_Metallic", .25f);
                rail.SetColor("_BaseColor", new Color(.55f, .60f, .62f)); rail.SetFloat("_Smoothness", .3f);
                ExpansionGeometry.Validate(rail); AssetDatabase.CreateAsset(rail, railPath);
            }
            if (root.Find("Stair_Fixture_Hanger") == null)
            {
                var build = new ExpansionGeometry(root, Output);
                var steel = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/EntranceLobby/FacilityStyle/M_Lobby_Facility_Steel.mat");
                foreach (Transform fixture in root.Cast<Transform>().Where(t => t.name == "Stair_Fluorescent_Housing").ToArray())
                {
                    var bounds = ExpansionGeometry.BoundsOf(fixture.gameObject);
                    float anchor = bounds.center.y > 0 ? 3.1f : -.2f;
                    foreach (float side in new[] { -.35f, .35f })
                        build.Box("Stair_Fixture_Hanger", new Vector3(bounds.center.x + side, (bounds.max.y + anchor) / 2, bounds.center.z), new Vector3(.014f, anchor - bounds.max.y, .014f), steel, false);
                }
            }
            foreach (var renderer in root.GetComponentsInChildren<Renderer>())
                renderer.sharedMaterials = renderer.sharedMaterials.Select(m => m == originalSteel ? rail : m).ToArray();
            // Weathered construction steel retains a diffuse component under the dim stairwell lights.
            foreach (string index in new[] { "01", "02" })
            {
                string path = Output + "/Stair_" + index + "_MetalSmooth.png";
                var mask = Texture(path, true, false, true); var pixels = mask.GetPixels32(); bool changed = false;
                for (int i = 0; i < pixels.Length; i++) if (pixels[i].r > 115) { pixels[i].r = 115; changed = true; }
                if (changed)
                {
                    var encoded = new Texture2D(mask.width, mask.height, TextureFormat.RGBA32, false, true);
                    encoded.SetPixels32(pixels); encoded.Apply(); File.WriteAllBytes(path, encoded.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(encoded);
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                }
                Texture(path, true, false);
            }
            AssetDatabase.SaveAssets();
            foreach (string name in new[] { "Shop_Reflection", "Stairwell_Reflection", "Electrical_Reflection" })
            {
                var probe = GameObject.Find(name).GetComponent<ReflectionProbe>();
                if (probe.customBakedTexture != null) probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Custom;
            }
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        }

        private static void Flight(ExpansionGeometry build, float centerX, float lowY, bool reverse, Material material, Material steel)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(Source + "/modular_fire_escape_1k.fbx");
            var original = source.GetComponentsInChildren<MeshFilter>().Single(f => f.name == "modular_fire_escape_stairs");
            var input = original.sharedMesh; var points = input.vertices; var indices = input.triangles; var uv = input.uv;
            var vertices = new List<Vector3>(); var outputUV = new List<Vector2>(); var triangles = new List<int>();
            for (int i = 0; i < indices.Length; i += 3)
            {
                var p = new[] { original.transform.TransformPoint(points[indices[i]]), original.transform.TransformPoint(points[indices[i + 1]]), original.transform.TransformPoint(points[indices[i + 2]]) };
                // Discard wall-mounting outriggers; the stairwell has its own support structure.
                if (p.Any(v => v.z < -.18f || v.z > .62f)) continue;
                foreach (int k in new[] { 0, 1, 2 })
                {
                    float u = (1.42f - p[k].x) / 2.77f;
                    float z = reverse ? 13.4f - 2.7f * u : 10.7f + 2.7f * u;
                    vertices.Add(new Vector3(centerX + (p[k].z - .225f) * (1.2f / .662f) * (reverse ? -1 : 1), lowY + (p[k].y + .873f) * (1.65f / 3.867f), z));
                    outputUV.Add(uv[indices[i + k]]); triangles.Add(triangles.Count);
                }
            }
            var obj = new GameObject(reverse ? "Steel_Stair_Lower_Flight" : "Steel_Stair_Upper_Flight"); obj.transform.SetParent(build.Root, false);
            Undo.RegisterCreatedObjectUndo(obj, "Add stair flight"); obj.AddComponent<MeshRenderer>().sharedMaterial = material;
            var filter = obj.AddComponent<MeshFilter>(); var mesh = new Mesh(); mesh.SetVertices(vertices); mesh.SetUVs(0, outputUV); mesh.SetTriangles(triangles, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds(); mesh.RecalculateTangents();
            build.SaveMesh(filter, mesh, obj.name); obj.isStatic = true;
            var bottom = new Vector3(centerX, lowY, reverse ? 13.4f : 10.7f);
            var top = new Vector3(centerX, lowY + 1.65f, reverse ? 10.7f : 13.4f);
            var ramp = new GameObject(reverse ? "Stair_Lower_Walk_Ramp" : "Stair_Upper_Walk_Ramp"); ramp.transform.SetParent(build.Root, false);
            ramp.transform.position = (top + bottom) / 2 - Vector3.up * .065f;
            ramp.transform.rotation = Quaternion.LookRotation((top - bottom).normalized, Vector3.up);
            ramp.AddComponent<BoxCollider>().size = new Vector3(1.2f, .15f, Vector3.Distance(top, bottom) + .12f);
            Undo.RegisterCreatedObjectUndo(ramp, "Add smooth stair collision");
            foreach (float side in new[] { -.69f, .69f })
            {
                foreach (float height in new[] { .12f, .55f, 1.05f })
                    Beam(build, "Stair_Steel_Rail", bottom + new Vector3(side, height, 0), top + new Vector3(side, height, 0), height < .2f ? .07f : .04f, steel);
                foreach (float t in new[] { 0, .33f, .67f, 1 })
                    build.Box("Stair_Railing_Post", Vector3.Lerp(bottom, top, t) + new Vector3(side, .525f, 0), new Vector3(.04f, 1.05f, .04f), steel);
            }
        }
        private static void Beam(ExpansionGeometry build, string name, Vector3 from, Vector3 to, float width, Material material)
        {
            var obj = build.Box(name, (from + to) / 2, new Vector3(width, Vector3.Distance(from, to), width), material);
            obj.transform.rotation = Quaternion.FromToRotation(Vector3.up, to - from);
        }
    }
}
