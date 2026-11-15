using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Scotoma.EditorScripts
{
    /// <summary>Replaces the saved maze shell with the approved 16 x 14 m machinery hub.</summary>
    public static class BasementHubTools
    {
        public const string Output = "Assets/_Project/Materials/EntranceLobby/BasementHub";
        internal const float FloorY = -3.3f;
        private static ExpansionGeometry build;
        private static Material plaster, tile, trim, floor, steel;
        private static Transform root;

        [MenuItem("Scotoma/Map/Build Basement Machinery Hub")]
        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != EntranceLobbyBuilder.ScenePath || scene.isDirty)
                throw new InvalidOperationException("Open the saved lobby in Edit mode.");
            if (GameObject.Find("Electrical_Hub_16x14m") != null) throw new InvalidOperationException("Hub already exists; preserve manual changes.");
            var old = GameObject.Find("Electrical_Maze_12x10m");
            if (old == null) throw new InvalidOperationException("Expected the current basement maze.");
            var oldShell = GameObject.Find("Electrical_Basement").transform.Find("Original_Electrical_Shell");
            plaster = oldShell.Find("Electrical_West_Wall").GetComponent<Renderer>().sharedMaterial;
            tile = oldShell.Find("Electrical_West_Wainscot").GetComponent<Renderer>().sharedMaterial;
            trim = oldShell.Find("Electrical_West_Baseboard").GetComponent<Renderer>().sharedMaterial;
            floor = GameObject.Find("Electrical_Floor").GetComponent<Renderer>().sharedMaterial;
            steel = PaintedSteel();
            var fixture = GameObject.Find("Electrical_Fluorescent_Housing");
            var panel = GameObject.Find("Electrical_Main_Distribution");
            ExpansionGeometry.Backup(scene, "BasementHub");
            root = new GameObject("Electrical_Hub_16x14m").transform; root.SetParent(old.transform.parent, true);
            Undo.RegisterCreatedObjectUndo(root.gameObject, "Build machinery hub"); build = new ExpansionGeometry(root, Output);
            var spare = new GameObject("Preserved_PreHub_Decor").transform; spare.SetParent(old.transform, true);
            Undo.RegisterCreatedObjectUndo(spare.gameObject, "Preserve original room decor");
            var lightPrototype = UnityEngine.Object.Instantiate(fixture, root); lightPrototype.name = "Hub_Fixture_Prototype";
            Undo.RegisterCreatedObjectUndo(lightPrototype, "Keep fixture source");

            // A clone supplies the secondary room while the original distribution board moves into the core.
            var secondary = UnityEngine.Object.Instantiate(panel, root); secondary.name = "Hub_Auxiliary_Breaker";
            Undo.RegisterCreatedObjectUndo(secondary, "Add auxiliary breaker room"); secondary.transform.localScale *= .68f;
            secondary.transform.rotation = Quaternion.Euler(0, 180, 0) * secondary.transform.rotation;
            Center(secondary, new Vector3(-14.8f, -1.9f, 8.4f));
            var secondaryBounds = ExpansionGeometry.BoundsOf(secondary); secondary.transform.position += Vector3.left * (secondaryBounds.max.x + 14.36f);
            foreach (var collider in secondary.GetComponentsInChildren<Collider>()) UnityEngine.Object.DestroyImmediate(collider);
            ExpansionGeometry.AddBox(secondary);
            var basement = old.transform.parent;
            foreach (string name in new[] { "Electrical_Main_Distribution", "Electrical_Panel_Conduit", "Electrical_Junction_Box" })
                foreach (var t in basement.Cast<Transform>().Where(t => t.name == name).ToArray()) { t.SetParent(root, true); t.position += new Vector3(1.1f, 0, 4.9f); }
            foreach (string name in new[] { "Electrical_Maintenance_Shelf", "Electrical_Shelf_Leg", "Electrical_Tool_Chest" })
                foreach (var t in basement.Cast<Transform>().Where(t => t.name == name).ToArray()) { t.SetParent(root, true); t.position += new Vector3(2.5f, 0, -6.9f); }
            foreach (string name in new[] { "Electrical_Fluorescent_Housing", "Electrical_Ceiling_Light", "Electrical_Reflection" })
            {
                var obj = GameObject.Find(name); if (obj != null) obj.transform.SetParent(spare, true);
            }
            old.SetActive(false);

            build.Box("Electrical_Floor", new Vector3(-22.45f, -3.45f, 13), new Vector3(16.3f, .3f, 14.6f), floor, true, 1.2f);
            build.Box("Electrical_Ceiling", new Vector3(-22.3f, -.1f, 13), new Vector3(16.6f, .2f, 14.6f), plaster);
            Wall("Hub_West_Wall", new Vector3(-30.45f, -1.75f, 13), new Vector3(.3f, 3.1f, 14.6f), 1);
            Wall("Hub_North_Wall", new Vector3(-22.3f, -1.75f, 20.15f), new Vector3(16, 3.1f, .3f), -1);
            Wall("Hub_South_Wall", new Vector3(-22.3f, -1.75f, 5.85f), new Vector3(16, 3.1f, .3f), 1);
            // Existing stair shared wall and entry remain in use. North opening is reserved for the lift link.
            Wall("Hub_East_Extension_South", new Vector3(-14.15f, -1.75f, 7.7f), new Vector3(.3f, 3.1f, 3.4f), -1);
            Wall("Hub_East_Extension_NorthA", new Vector3(-14.15f, -1.75f, 16.45f), new Vector3(.3f, 3.1f, 1.5f), -1);
            Wall("Hub_East_Extension_NorthB", new Vector3(-14.15f, -1.75f, 19.5f), new Vector3(.3f, 3.1f, 1), -1);
            build.Box("Hub_Lift_Link_Header", new Vector3(-14.15f, -.55f, 18.1f), new Vector3(.3f, .7f, 1.8f), plaster);

            // Six metre central machinery room, with two opposing two metre doorways.
            Wall("Hub_Core_North", new Vector3(-22.3f, -1.75f, 16), new Vector3(6.2f, 3.1f, .2f), 0);
            Wall("Hub_Core_South", new Vector3(-22.3f, -1.75f, 10), new Vector3(6.2f, 3.1f, .2f), 0);
            foreach (float x in new[] { -25.3f, -19.3f })
            {
                Wall("Hub_Core_Side_North", new Vector3(x, -1.75f, 15), new Vector3(.2f, 3.1f, 2), 0);
                Wall("Hub_Core_Side_South", new Vector3(x, -1.75f, 11), new Vector3(.2f, 3.1f, 2), 0);
                build.Box("Hub_Core_Door_Header", new Vector3(x, -.55f, 13), new Vector3(.2f, .7f, 2), plaster);
            }
            // Side rooms: west fuse store and east auxiliary breaker, both reached from the southern gallery.
            foreach (bool west in new[] { true, false })
            {
                float centerX = west ? -28.3f : -16.3f, innerX = west ? -26.3f : -18.3f;
                string prefix = west ? "Hub_Fuse_Store" : "Hub_Breaker_Room";
                Wall(prefix + "_North", new Vector3(centerX, -1.75f, 11), new Vector3(4, 3.1f, .2f), 0);
                Wall(prefix + "_Side_North", new Vector3(innerX, -1.75f, 10.1f), new Vector3(.2f, 3.1f, 1.8f), 0);
                Wall(prefix + "_Side_South", new Vector3(innerX, -1.75f, 6.85f), new Vector3(.2f, 3.1f, 1.7f), 0);
                build.Box(prefix + "_Door_Header", new Vector3(innerX, -.55f, 8.45f), new Vector3(.2f, .7f, 1.5f), plaster);
            }
            foreach (float x in new[] { -23.5f, -21.1f })
            {
                build.Box("Hub_Machinery_Concrete_Pad", new Vector3(x, -3.225f, 14.65f), new Vector3(1.9f, .15f, 1.5f), floor);
                Prop("portable_generator", "Hub_Generator", new Vector3(x, -3.15f, 14.65f), 1.25f, 180);
            }
            Prop("worn_metal_rack", "Hub_Fuse_Store_Rack", new Vector3(-29.65f, FloorY, 8.55f), 1.95f, 90);
            Prop("old_military_crate", "Hub_Spare_Crate", new Vector3(-27.3f, FloorY, 6.8f), .65f, 8);
            Prop("power_box_01", "Hub_Cable_Control_Box", new Vector3(-20.2f, -2.65f, 15.6f), .85f, 180);
            build.Box("Hub_Fuse_Worktop", new Vector3(-28.3f, -2.38f, 6.43f), new Vector3(1.35f, .08f, .55f), steel);
            foreach (float x in new[] { -28.85f, -27.75f }) build.Box("Hub_Fuse_Bench_Leg", new Vector3(x, -2.85f, 6.4f), new Vector3(.045f, .85f, .045f), steel);
            var fuseMaterial = new Material(steel) { name = "M_Hub_Fuse_Ceramic" }; fuseMaterial.SetTexture("_BaseMap", null); fuseMaterial.SetColor("_BaseColor", new Color(.69f, .66f, .54f)); fuseMaterial.SetFloat("_Metallic", .1f); ExpansionGeometry.Validate(fuseMaterial); AssetDatabase.CreateAsset(fuseMaterial, Output + "/M_Hub_Fuse_Ceramic.mat");
            for (int i = 0; i < 4; i++)
            {
                var obj = GameObject.CreatePrimitive(PrimitiveType.Cylinder); obj.name = "Hub_Spare_Fuse_" + i; obj.transform.SetParent(root, false);
                obj.transform.position = new Vector3(-28.7f + i * .25f, -2.3f, 6.45f); obj.transform.rotation = Quaternion.Euler(90, 0, i % 2 == 0 ? -4 : 6); obj.transform.localScale = new Vector3(.07f, .1f, .07f);
                obj.GetComponent<Renderer>().sharedMaterial = fuseMaterial; UnityEngine.Object.DestroyImmediate(obj.GetComponent<Collider>()); Undo.RegisterCreatedObjectUndo(obj, "Place spare fuse");
            }
            PipeServices();
            var positions = new[] { new Vector3(-16, -.31f, 14.3f), new Vector3(-17.6f, -.31f, 18.4f), new Vector3(-23, -.31f, 18.4f), new Vector3(-28.5f, -.31f, 17.8f), new Vector3(-28.4f, -.31f, 8.6f), new Vector3(-16.2f, -.31f, 8.5f), new Vector3(-22.2f, -.31f, 8), new Vector3(-22.3f, -.31f, 12.8f), new Vector3(-27.4f, -.31f, 13.4f) };
            for (int i = 0; i < positions.Length; i++)
            {
                var copy = UnityEngine.Object.Instantiate(lightPrototype, root); copy.name = "Hub_Fluorescent_" + i; Center(copy, positions[i]); Undo.RegisterCreatedObjectUndo(copy, "Light machinery hub");
                var b = ExpansionGeometry.BoundsOf(copy);
                foreach (float x in new[] { b.center.x - .35f, b.center.x + .35f }) build.Box("Hub_Fixture_Hanger", new Vector3(x, (b.max.y - .2f) / 2, b.center.z), new Vector3(.014f, -.2f - b.max.y, .014f), steel, false);
                build.Light("Hub_Light_" + i, positions[i] - Vector3.up * .15f, i == 4 || i == 6 ? new Color(.75f, .72f, .59f) : new Color(.65f, .76f, .75f), 3.5f, 5.5f, i == 0 || i == 4 || i == 7);
            }
            lightPrototype.SetActive(false); lightPrototype.transform.SetParent(spare, true);
            build.Reflection("Hub_Hall_Reflection", new Vector3(-22.3f, -1.75f, 13), new Vector3(16, 3.1f, 14));
            build.Reflection("Hub_Core_Reflection", new Vector3(-22.3f, -1.75f, 13), new Vector3(5.8f, 3.1f, 5.8f));
            build.Reflection("Hub_Fuse_Reflection", new Vector3(-28.3f, -1.75f, 8.5f), new Vector3(3.8f, 3.1f, 4.8f));
            build.Reflection("Hub_Breaker_Reflection", new Vector3(-16.3f, -1.75f, 8.5f), new Vector3(3.8f, 3.1f, 4.8f));
            foreach (var p in root.GetComponentsInChildren<ReflectionProbe>()) p.importance = p.name == "Hub_Hall_Reflection" ? 0 : 2;
            AssetDatabase.SaveAssets(); Physics.SyncTransforms(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); Selection.activeGameObject = root.gameObject;
        }

        private static void Wall(string name, Vector3 p, Vector3 size, int side)
        {
            build.Box(name, p, size, plaster);
            bool alongZ = size.z > size.x;
            foreach (int sign in side == 0 ? new[] { -1, 1 } : new[] { side })
            {
                float offset = (alongZ ? size.x : size.z) / 2;
                var normal = alongZ ? Vector3.right : Vector3.forward;
                build.Box(name + "_Tile", new Vector3(p.x, -2.54f, p.z) + normal * sign * (offset + .012f), alongZ ? new Vector3(.024f, .96f, size.z) : new Vector3(size.x, .96f, .024f), tile, false);
                build.Box(name + "_Trim", new Vector3(p.x, -3.2f, p.z) + normal * sign * (offset + .026f), alongZ ? new Vector3(.05f, .2f, size.z) : new Vector3(size.x, .2f, .05f), trim, false);
            }
        }
        private static GameObject Prop(string source, string name, Vector3 bottom, float height, float yaw)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/PolyHaven/" + source + "/" + source + "_2k.fbx");
            if (model == null) throw new InvalidOperationException("Missing source " + source);
            var wrapper = new GameObject(name); wrapper.transform.SetParent(root, false); Undo.RegisterCreatedObjectUndo(wrapper, "Place machinery hub asset");
            var obj = (GameObject)PrefabUtility.InstantiatePrefab(model, wrapper.transform);
            obj.transform.localPosition = Vector3.zero; var b = ExpansionGeometry.BoundsOf(wrapper); wrapper.transform.localScale *= height / b.size.y;
            wrapper.transform.rotation = Quaternion.Euler(0, yaw, 0);
            if (source == "old_military_crate") { b = ExpansionGeometry.BoundsOf(wrapper); wrapper.transform.localScale *= Mathf.Min(1, 1.2f / Mathf.Max(b.size.x, b.size.z)); }
            ExpansionGeometry.Place(wrapper, bottom);
            ExpansionGeometry.AddBox(wrapper); return wrapper;
        }
        private static void PipeServices()
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/PolyHaven/modular_industrial_pipes_01/modular_industrial_pipes_01_2k.fbx");
            var source = asset.GetComponentsInChildren<MeshRenderer>().Single(r => r.name == "modular_industrial_pipes_01_pipe02");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(ElectricalMazeTools.Output + "/M_Maze_Pipe_Group01.mat");
            void Run(Vector3 from, Vector3 to, float diameter)
            {
                float length = Vector3.Distance(from, to); int count = Mathf.CeilToInt(length / 1.85f);
                for (int i = 0; i < count; i++)
                {
                    var obj = new GameObject("Hub_Industrial_Pipe"); obj.transform.SetParent(root, false); Undo.RegisterCreatedObjectUndo(obj, "Place machinery pipe");
                    var child = new GameObject("Pipe_Module"); child.transform.SetParent(obj.transform, false);
                    child.transform.localPosition = source.transform.position; child.transform.localRotation = source.transform.rotation; child.transform.localScale = source.transform.lossyScale;
                    child.AddComponent<MeshFilter>().sharedMesh = source.GetComponent<MeshFilter>().sharedMesh; child.AddComponent<MeshRenderer>().sharedMaterial = mat;
                    obj.transform.localScale = new Vector3(diameter / .207f, length / count / 1.955f, diameter / .206f); obj.transform.rotation = Quaternion.FromToRotation(Vector3.up, to - from);
                    Center(obj, Vector3.Lerp(from, to, (i + .5f) / count)); child.isStatic = true;
                    var b = ExpansionGeometry.BoundsOf(obj);
                    if (b.center.y > -.8f) build.Box("Hub_Pipe_Hanger", new Vector3(b.center.x, (b.min.y - .2f) / 2, b.center.z), new Vector3(.018f, -.2f - b.min.y, .018f), steel, false);
                }
            }
            foreach (float z in new[] { 18.6f, 7.2f }) Run(new Vector3(-30.45f, -.5f, z), new Vector3(-14.15f, -.5f, z), .18f);
            foreach (float x in new[] { -23.7f, -21 }) Run(new Vector3(x, -.5f, 9.9f), new Vector3(x, -.5f, 16.1f), .16f);
            Run(new Vector3(-30.07f, -3.45f, 16.2f), new Vector3(-30.07f, -.15f, 16.2f), .17f);
            Run(new Vector3(-30.07f, -2.4f, 11.2f), new Vector3(-30.07f, -2.4f, 20.15f), .14f);
        }
        internal static void Center(GameObject obj, Vector3 target) => obj.transform.position += target - ExpansionGeometry.BoundsOf(obj).center;
        internal static Material PaintedSteel()
        {
            LobbyAssetMaterials.Folder(Output);
            string path = Output + "/M_Hub_Painted_Steel.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "M_Hub_Painted_Steel", enableInstancing = true };
            material.SetColor("_BaseColor", new Color(.29f, .34f, .32f)); material.SetFloat("_Metallic", .22f); material.SetFloat("_Smoothness", .28f);
            ExpansionGeometry.Validate(material); AssetDatabase.CreateAsset(material, path); return material;
        }
        public static void BakeReflections()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Expected Edit mode.");
            foreach (var probe in GameObject.Find("Electrical_Hub_16x14m").GetComponentsInChildren<ReflectionProbe>())
            {
                string path = Output + "/" + probe.name + ".exr"; probe.renderDynamicObjects = true;
                if (!Lightmapping.BakeReflectionProbe(probe, path)) throw new InvalidOperationException("Reflection bake failed");
                AssetDatabase.ImportAsset(path); probe.customBakedTexture = AssetDatabase.LoadAssetAtPath<Cubemap>(path); probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Custom;
            }
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene()); EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        }
    }
}
