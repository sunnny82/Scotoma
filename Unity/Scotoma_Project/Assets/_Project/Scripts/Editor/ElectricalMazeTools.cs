using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Scotoma.EditorScripts
{
    /// <summary>One-time service basement expansion; preserves the built stair and its doorway.</summary>
    public static class ElectricalMazeTools
    {
        public const string Output = "Assets/_Project/Materials/EntranceLobby/ElectricalMaze";
        private const string PipeSource = "Assets/ThirdParty/PolyHaven/modular_industrial_pipes_01/modular_industrial_pipes_01_2k.fbx";
        private static ExpansionGeometry build;
        private static Material wall, baseboard, steel;
        private static Material[] pipeMaterials;
        private static GameObject pipes;

        [MenuItem("Scotoma/Map/Expand Electrical Basement Into Maze")]
        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != EntranceLobbyBuilder.ScenePath || scene.isDirty)
                throw new InvalidOperationException("Open the saved lobby in Edit mode.");
            if (GameObject.Find("Electrical_Maze_12x10m") != null) throw new InvalidOperationException("Maze already exists; preserve manual changes.");
            pipes = AssetDatabase.LoadAssetAtPath<GameObject>(PipeSource);
            if (pipes == null) throw new InvalidOperationException("The installed industrial pipe model is required.");
            var basement = GameObject.Find("Electrical_Basement").transform;
            var floor = GameObject.Find("Electrical_Floor");
            if (Mathf.Abs(floor.GetComponent<Renderer>().bounds.max.y + 3.3f) > .01f) throw new InvalidOperationException("Expected the existing underground room.");
            wall = GameObject.Find("Electrical_West_Wall").GetComponent<Renderer>().sharedMaterial;
            var tile = GameObject.Find("Electrical_West_Wainscot").GetComponent<Renderer>().sharedMaterial;
            baseboard = GameObject.Find("Electrical_West_Baseboard").GetComponent<Renderer>().sharedMaterial;
            steel = AssetDatabase.LoadAssetAtPath<Material>(LobbyBasementTools.Output + "/M_Stair_Rail_Steel.mat");
            ExpansionGeometry.Backup(scene, "ElectricalMaze");
            var root = new GameObject("Electrical_Maze_12x10m").transform;
            root.SetParent(basement, true); Undo.RegisterCreatedObjectUndo(root.gameObject, "Expand electrical basement");
            build = new ExpansionGeometry(root, Output);
            pipeMaterials = new[] { "01", "02" }.Select(index =>
            {
                string path = Output + "/M_Maze_Pipe_Group" + index + ".mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null)
                {
                    var source = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Map/EastWing/M_modular_industrial_pipes_01_group" + index + ".mat");
                    if (source == null) throw new InvalidOperationException("Missing converted industrial pipe material.");
                    material = new Material(source) { name = "M_Maze_Pipe_Group" + index, enableInstancing = true };
                    AssetDatabase.CreateAsset(material, path);
                }
                return material;
            }).ToArray();
            var floorMaterial = floor.GetComponent<Renderer>().sharedMaterial;
            var ceilingMaterial = GameObject.Find("Electrical_Ceiling").GetComponent<Renderer>().sharedMaterial;
            var original = new GameObject("Original_Electrical_Shell").transform; original.SetParent(basement, true);
            Undo.RegisterCreatedObjectUndo(original.gameObject, "Preserve original room shell");
            foreach (var child in basement.Cast<Transform>().Where(t => t != root && t != original).ToArray())
                if (new[] { "Electrical_Floor", "Electrical_Ceiling", "Electrical_West_Wall", "Electrical_South_Wall", "Electrical_North_Wall", "Electrical_Wainscot", "Electrical_Baseboard", "Electrical_West_Wainscot", "Electrical_West_Baseboard" }.Contains(child.name))
                    child.SetParent(original, true);
            original.gameObject.SetActive(false);

            // Interior X[-26.3,-14.3], Z[8,18]. The floor meets the existing stair floor at X=-14.3.
            build.Box("Electrical_Floor", new Vector3(-20.45f, -3.45f, 13), new Vector3(12.3f, .3f, 10.6f), floorMaterial, true, 1.2f);
            build.Box("Electrical_Ceiling", new Vector3(-20.3f, -.1f, 13), new Vector3(12.6f, .2f, 10.6f), ceilingMaterial);
            Wall("Maze_West_Wall", new Vector3(-26.45f, -1.75f, 13), new Vector3(.3f, 3.1f, 10.6f), tile, false);
            Wall("Maze_South_Wall", new Vector3(-20.3f, -1.75f, 7.85f), new Vector3(12, 3.1f, .3f), tile, false);
            Wall("Maze_North_Wall", new Vector3(-20.3f, -1.75f, 18.15f), new Vector3(12, 3.1f, .3f), tile, false);
            // Retain all shared stairwell pieces and the 1.12 m lower door clearance.
            Wall("Maze_East_Extension_South", new Vector3(-14.15f, -1.75f, 8.7f), new Vector3(.3f, 3.1f, 1.4f), tile, false);
            Wall("Maze_East_Extension_North", new Vector3(-14.15f, -1.75f, 16.85f), new Vector3(.3f, 3.1f, 2.3f), tile, false);
            Wall("Maze_Partition_01", new Vector3(-16.6f, -1.95f, 11.75f), new Vector3(.18f, 2.7f, 7.5f), tile, true);
            Wall("Maze_Partition_02_South", new Vector3(-19.9f, -1.95f, 11.55f), new Vector3(.18f, 2.7f, 2.3f), tile, true);
            Wall("Maze_Partition_02_North", new Vector3(-19.9f, -1.95f, 15.95f), new Vector3(.18f, 2.7f, 4.1f), tile, true);
            Wall("Maze_Partition_03", new Vector3(-23.2f, -1.95f, 11.75f), new Vector3(.18f, 2.7f, 7.5f), tile, true);
            Wall("Maze_Service_Bay_Return", new Vector3(-25.45f, -1.95f, 12.1f), new Vector3(1.7f, 2.7f, .18f), tile, true);
            build.Box("Maze_Cross_Passage_Header", new Vector3(-19.9f, -.85f, 13.3f), new Vector3(.18f, .5f, 1.2f), wall);

            foreach (string name in new[] { "Electrical_Main_Distribution", "Electrical_Panel_Conduit", "Electrical_Junction_Box" })
                foreach (var t in basement.Cast<Transform>().Where(t => t.name == name)) t.position += new Vector3(-9.6f, 0, -4);
            foreach (string name in new[] { "Electrical_Maintenance_Shelf", "Electrical_Shelf_Leg", "Electrical_Tool_Chest" })
                foreach (var t in basement.Cast<Transform>().Where(t => t.name == name)) t.position += new Vector3(-9.1f, 0, 2.3f);
            var oldPipe = GameObject.Find("Electrical_Ceiling_Pipe");
            oldPipe.transform.rotation = Quaternion.Euler(90, 0, 0); Center(oldPipe, new Vector3(-26.02f, -.5f, 10.2f));
            var fixture = GameObject.Find("Electrical_Fluorescent_Housing");
            Center(fixture, new Vector3(-24.9f, -.31f, 10));
            var light = GameObject.Find("Electrical_Ceiling_Light").GetComponent<Light>();
            light.transform.position = new Vector3(-24.9f, -.44f, 10);
            light.transform.LookAt(new Vector3(-26, -1.7f, 9.9f)); light.range = 5; light.intensity = 4;
            FixtureHangers(fixture);
            var fixturePositions = new[] { new Vector3(-15.45f, -.31f, 14.9f), new Vector3(-18.2f, -.31f, 16.5f), new Vector3(-19.9f, -.31f, 13.3f), new Vector3(-21.5f, -.31f, 9.8f), new Vector3(-24.8f, -.31f, 16.5f), new Vector3(-21.5f, -.31f, 14.7f) };
            for (int i = 0; i < fixturePositions.Length; i++)
            {
                var copy = UnityEngine.Object.Instantiate(fixture, root); copy.name = "Maze_Fluorescent_Fixture_" + i;
                Undo.RegisterCreatedObjectUndo(copy, "Add basement fixture"); Center(copy, fixturePositions[i]); FixtureHangers(copy);
                build.Light("Maze_Ceiling_Light_" + i, fixturePositions[i] - Vector3.up * .14f, i % 3 == 0 ? new Color(.75f, .74f, .62f) : new Color(.63f, .75f, .74f), i == 2 ? 2.8f : 3.3f, 4.8f, i == 0 || i == 4);
            }

            // Textured pipe modules already installed for the facility map. All crossing services clear the player.
            Run("Ceiling_North", new Vector3(-25.95f, -.49f, 17.35f), new Vector3(-15.2f, -.49f, 17.35f), .18f);
            Run("Ceiling_South", new Vector3(-25.95f, -.49f, 8.65f), new Vector3(-18.2f, -.49f, 8.65f), .18f);
            Run("Ceiling_Branch_East", new Vector3(-18.2f, -.49f, 8.9f), new Vector3(-18.2f, -.49f, 17.1f), .14f);
            Run("Ceiling_Branch_West", new Vector3(-21.5f, -.49f, 8.9f), new Vector3(-21.5f, -.49f, 17.1f), .14f);
            Run("Wall_Riser", new Vector3(-26.06f, -3.24f, 17.35f), new Vector3(-26.06f, -.49f, 17.35f), .16f);
            foreach (float y in new[] { -2.65f, -2.3f })
                Run("Wall_Service_Bank", new Vector3(-26.07f, y, 12.8f), new Vector3(-26.07f, y, 17.1f), .14f);
            foreach (float x in new[] { -18.2f, -21.5f })
            {
                var elbow = Module("Pipe_Elbow_" + x, "pipe04", 0);
                elbow.transform.localScale = new Vector3(.35f / .424f, .35f / .445f, .16f / .206f);
                elbow.transform.rotation = Quaternion.Euler(90, 0, 0); Center(elbow, new Vector3(x, -.49f, 8.8f));
            }
            var probe = GameObject.Find("Electrical_Reflection").GetComponent<ReflectionProbe>();
            probe.transform.position = new Vector3(-20.3f, -1.75f, 13); probe.size = new Vector3(12, 3.1f, 10); probe.blendDistance = .3f;
            build.Reflection("Maze_Entry_Reflection", new Vector3(-15.45f, -1.7f, 13.9f), new Vector3(2.3f, 3.1f, 10));
            build.Reflection("Maze_Service_Reflection", new Vector3(-24.8f, -1.7f, 10), new Vector3(3, 3.1f, 4.1f));
            Physics.SyncTransforms(); AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Selection.activeGameObject = root.gameObject;
        }

        private static void Wall(string name, Vector3 p, Vector3 size, Material tile, bool twoSides)
        {
            build.Box(name, p, size, wall);
            bool alongZ = size.z > size.x; float offset = (alongZ ? size.x : size.z) / 2 + .012f;
            foreach (int sign in twoSides ? new[] { -1, 1 } : new[] { name.Contains("West") ? 1 : name.Contains("East") || name.Contains("North") ? -1 : 1 })
            {
                var side = alongZ ? new Vector3(sign * offset, 0, 0) : new Vector3(0, 0, sign * offset);
                var trimSize = alongZ ? new Vector3(.024f, .96f, size.z) : new Vector3(size.x, .96f, .024f);
                build.Box(name + "_Wainscot", new Vector3(p.x, -2.54f, p.z) + side, trimSize, tile, false);
                var baseSize = alongZ ? new Vector3(.05f, .2f, size.z) : new Vector3(size.x, .2f, .05f);
                side *= (offset + .014f) / offset;
                build.Box(name + "_Baseboard", new Vector3(p.x, -3.2f, p.z) + side, baseSize, baseboard, false);
            }
        }
        private static void Center(GameObject obj, Vector3 center) => obj.transform.position += center - ExpansionGeometry.BoundsOf(obj).center;
        private static void FixtureHangers(GameObject fixture)
        {
            var b = ExpansionGeometry.BoundsOf(fixture);
            foreach (float x in new[] { b.center.x - .35f, b.center.x + .35f })
                build.Box("Maze_Fixture_Hanger", new Vector3(x, (b.max.y - .2f) / 2, b.center.z), new Vector3(.014f, -.2f - b.max.y, .014f), steel, false);
        }
        private static GameObject Module(string name, string suffix, int material)
        {
            var source = pipes.GetComponentsInChildren<MeshRenderer>().Single(r => r.name == "modular_industrial_pipes_01_" + suffix);
            var obj = new GameObject(name); obj.transform.SetParent(build.Root, false); Undo.RegisterCreatedObjectUndo(obj, "Place industrial pipe");
            var mesh = new GameObject("Industrial_Pipe_Module"); mesh.transform.SetParent(obj.transform, false);
            mesh.transform.localPosition = source.transform.position; mesh.transform.localRotation = source.transform.rotation; mesh.transform.localScale = source.transform.lossyScale;
            mesh.AddComponent<MeshFilter>().sharedMesh = source.GetComponent<MeshFilter>().sharedMesh;
            mesh.AddComponent<MeshRenderer>().sharedMaterial = pipeMaterials[material]; mesh.isStatic = true; obj.isStatic = true; return obj;
        }
        private static void Run(string name, Vector3 from, Vector3 to, float diameter)
        {
            float length = Vector3.Distance(from, to); int count = Mathf.CeilToInt(length / 1.85f);
            for (int i = 0; i < count; i++)
            {
                var obj = Module("Maze_Pipe_" + name + "_" + i, "pipe02", 0);
                obj.transform.localScale = new Vector3(diameter / .207f, length / count / 1.955f, diameter / .206f);
                obj.transform.rotation = Quaternion.FromToRotation(Vector3.up, to - from);
                Center(obj, Vector3.Lerp(from, to, (i + .5f) / count));
                var b = ExpansionGeometry.BoundsOf(obj);
                if (b.center.y > -.8f)
                    build.Box("Maze_Pipe_Hanger", new Vector3(b.center.x, (b.min.y - .2f) / 2, b.center.z), new Vector3(.018f, -.2f - b.min.y, .018f), steel, false);
                else
                    build.Box("Maze_Pipe_Wall_Bracket", new Vector3(-26.2f, b.center.y, b.center.z), new Vector3(.2f, .025f, .025f), steel, false);
            }
        }

        [MenuItem("Scotoma/Map/Join Maze Pipe Services")]
        public static void JoinPipeServices()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != EntranceLobbyBuilder.ScenePath || scene.isDirty)
                throw new InvalidOperationException("Open the saved lobby in Edit mode.");
            if (GameObject.Find("Maze_Connected_Pipe_Services") != null) throw new InvalidOperationException("Connected services already exist.");
            var maze = GameObject.Find("Electrical_Maze_12x10m").transform;
            ExpansionGeometry.Backup(scene, "MazePipeConnections");
            var preserved = new GameObject("Preserved_Initial_Pipe_Routing").transform; preserved.SetParent(maze, true);
            Undo.RegisterCreatedObjectUndo(preserved.gameObject, "Preserve first pipe layout");
            foreach (var t in maze.Cast<Transform>().Where(t => t.name.StartsWith("Maze_Pipe_", StringComparison.Ordinal) || t.name.StartsWith("Pipe_Elbow_", StringComparison.Ordinal)).ToArray())
                t.SetParent(preserved, true);
            GameObject.Find("Electrical_Ceiling_Pipe").transform.SetParent(preserved, true);
            preserved.gameObject.SetActive(false);
            var root = new GameObject("Maze_Connected_Pipe_Services").transform; root.SetParent(maze, true);
            Undo.RegisterCreatedObjectUndo(root.gameObject, "Join industrial pipe routing"); build = new ExpansionGeometry(root, Output);
            pipes = AssetDatabase.LoadAssetAtPath<GameObject>(PipeSource);
            steel = AssetDatabase.LoadAssetAtPath<Material>(LobbyBasementTools.Output + "/M_Stair_Rail_Steel.mat");
            pipeMaterials = new[] { "01", "02" }.Select(index => AssetDatabase.LoadAssetAtPath<Material>(Output + "/M_Maze_Pipe_Group" + index + ".mat")).ToArray();
            var north = new[] { Tee("North_Riser", new Vector3(-25.95f, -.49f, 17.35f), Vector3.down), Tee("North_West", new Vector3(-21.5f, -.49f, 17.35f), Vector3.back), Tee("North_East", new Vector3(-18.2f, -.49f, 17.35f), Vector3.back) };
            var south = new[] { Tee("South_West", new Vector3(-21.5f, -.49f, 8.65f), Vector3.forward), Tee("South_East", new Vector3(-18.2f, -.49f, 8.65f), Vector3.forward) };
            Trunk("North", north, 17.35f); Trunk("South", south, 8.65f);
            Run("Joined_West_Branch", south[0].branch, north[1].branch, .18f);
            Run("Joined_East_Branch", south[1].branch, north[2].branch, .18f);
            Run("Joined_Wall_Riser", new Vector3(-25.95f, -3.45f, 17.35f), north[0].branch, .18f);
            foreach (float y in new[] { -2.65f, -2.3f })
                Run("Joined_Wall_Service_Bank", new Vector3(-26.07f, y, 12.08f), new Vector3(-26.07f, y, 18.22f), .14f);
            Physics.SyncTransforms(); AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        }

        private static void Trunk(string name, (Vector3 left, Vector3 right, Vector3 branch)[] junctions, float z)
        {
            var previous = new Vector3(-26.45f, -.49f, z);
            for (int i = 0; i < junctions.Length; i++)
            {
                Run("Joined_" + name + "_Span_" + i, previous, junctions[i].left, .18f); previous = junctions[i].right;
            }
            Run("Joined_" + name + "_To_Wall", previous, new Vector3(-14.15f, -.49f, z), .18f);
        }

        private static (Vector3 left, Vector3 right, Vector3 branch) Tee(string name, Vector3 at, Vector3 branchDirection)
        {
            var source = pipes.GetComponentsInChildren<MeshFilter>().Single(f => f.name == "modular_industrial_pipes_01_pipe06");
            var points = source.sharedMesh.vertices.Select(source.transform.TransformPoint).ToArray();
            Vector3 Face(int axis, bool maximum)
            {
                float extreme = maximum ? points.Max(p => p[axis]) : points.Min(p => p[axis]);
                var face = points.Where(p => Mathf.Abs(p[axis] - extreme) < .0002f).ToArray();
                var b = new Bounds(face[0], Vector3.zero); foreach (var p in face) b.Encapsulate(p); return b.center;
            }
            var left = Face(1, false); var right = Face(1, true); var branch = Face(0, false);
            var pivot = new Vector3((left.x + right.x) / 2, branch.y, (left.z + right.z) / 2);
            var obj = Module("Maze_Pipe_Tee_" + name, "pipe06", 1);
            obj.transform.localScale = Vector3.one * (.18f / .206f);
            obj.transform.rotation = Quaternion.LookRotation(Vector3.Cross(-branchDirection, Vector3.right), Vector3.right);
            obj.transform.position += at - obj.transform.TransformPoint(pivot);
            return (obj.transform.TransformPoint(left), obj.transform.TransformPoint(right), obj.transform.TransformPoint(branch));
        }

        [MenuItem("Scotoma/Map/Refresh Electrical Maze Reflections")]
        public static void BakeReflections()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Expected Edit mode.");
            foreach (string name in new[] { "Electrical_Reflection", "Maze_Entry_Reflection", "Maze_Service_Reflection" })
            {
                var probe = GameObject.Find(name).GetComponent<ReflectionProbe>();
                probe.renderDynamicObjects = true;
                string path = Output + "/" + name + ".exr";
                if (!Lightmapping.BakeReflectionProbe(probe, path)) throw new InvalidOperationException("Reflection bake failed: " + name);
                AssetDatabase.ImportAsset(path); probe.customBakedTexture = AssetDatabase.LoadAssetAtPath<Cubemap>(path);
                if (probe.customBakedTexture == null) throw new InvalidOperationException("Missing reflection cubemap: " + name);
                probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Custom;
            }
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene()); EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        }
    }
}
