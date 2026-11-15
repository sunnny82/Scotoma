using System;
using Scotoma.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Scotoma.EditorScripts
{
    /// <summary>Creates the entrance blockout once, without overwriting an existing scene.</summary>
    public static class EntranceLobbyBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/Entrance_Lobby.unity";
        private const string MaterialFolder = "Assets/_Project/Materials/EntranceLobby";
        private static Material floor, wall, ceiling, metal, furniture, glass, mat, exterior, lightFace;

        [MenuItem("Scotoma/Map/Create Entrance Lobby Blockout")]
        public static void Create()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Leave Play mode before creating the lobby.");
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
                throw new InvalidOperationException("Entrance_Lobby already exists. Open it to edit; creation never overwrites it.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Save the open scenes before creating the lobby.");

            EnsureFolder(MaterialFolder);
            floor = Material("M_Lobby_Floor", new Color(.36f, .38f, .39f), .3f);
            wall = Material("M_Lobby_Wall", new Color(.56f, .57f, .54f), .1f);
            ceiling = Material("M_Lobby_Ceiling", new Color(.42f, .44f, .43f), .08f);
            metal = Material("M_Lobby_Metal", new Color(.12f, .15f, .16f), .45f);
            furniture = Material("M_Lobby_Furniture", new Color(.27f, .29f, .26f), .12f);
            mat = Material("M_Lobby_EntryMat", new Color(.075f, .085f, .08f), .02f);
            exterior = Material("M_Lobby_Exterior", new Color(.09f, .12f, .15f), .05f);
            lightFace = Material("M_Lobby_LightPanel", new Color(.72f, .77f, .71f), .1f);
            lightFace.EnableKeyword("_EMISSION");
            lightFace.SetColor("_EmissionColor", new Color(.72f, .77f, .71f) * 1.2f);
            EditorUtility.SetDirty(lightFace);
            AssetDatabase.SaveAssetIfDirty(lightFace);
            glass = Material("M_Lobby_Glass", new Color(.24f, .39f, .43f, .19f), .8f);
            glass.SetFloat("_Surface", 1);
            glass.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            glass.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            glass.SetFloat("_ZWrite", 0);
            glass.SetOverrideTag("RenderType", "Transparent");
            glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            glass.renderQueue = (int)RenderQueue.Transparent;
            glass.SetShaderPassEnabled("ShadowCaster", false);
            EditorUtility.SetDirty(glass);
            AssetDatabase.SaveAssetIfDirty(glass);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Entrance_Lobby_Blockout").transform;
            var shell = Group("01_Shell_36x30m", root);
            var front = Group("02_Glass_Entrance", root);
            var columns = Group("03_Columns_And_Beams", root);
            var reception = Group("04_Reception_Placeholder", root);
            var waiting = Group("05_Waiting_Placeholders", root);
            var rooms = Group("06_Side_Rooms", root);
            var elevators = Group("07_Elevator_Recess", root);
            var security = Group("08_Security_Passage", root);
            var outside = Group("09_Exterior_Context", root);
            var lighting = Group("10_Blockout_Lighting", root);

            Box("Lobby_Floor", shell, new Vector3(0, -.15f, 15), new Vector3(36.6f, .3f, 30.6f), floor);
            Box("West_Outer_Wall", shell, new Vector3(-18.15f, 3.75f, 15), new Vector3(.3f, 7.5f, 30), wall);
            // Opening on the east wall leads into the short transition stub.
            WallZ("East_Outer_Wall", shell, 18.15f, 0, 30, 7.5f, 26.5f, 2.4f, 2.8f);
            Box("North_Outer_Wall", shell, new Vector3(0, 3.75f, 30.15f), new Vector3(36.6f, 7.5f, .3f), wall);
            Box("Roof_7_5m", shell, new Vector3(0, 7.65f, 15), new Vector3(36.6f, .3f, 30.6f), ceiling);
            Box("Entry_Mat", front, new Vector3(0, .012f, 2.25f), new Vector3(6, .024f, 3.6f), mat);
            BuildEntrance(front);

            foreach (float x in new[] { -9f, 9f })
            {
                foreach (float z in new[] { 10f, 22f })
                    Box($"Column_{x}_{z}", columns, new Vector3(x, 3.75f, z), new Vector3(.9f, 7.5f, .9f), wall);
                Box($"Long_Beam_{x}", columns, new Vector3(x, 7.18f, 15), new Vector3(.9f, .64f, 30), ceiling);
            }
            foreach (float z in new[] { 10f, 22f })
                Box($"Cross_Beam_{z}", columns, new Vector3(0, 7.18f, z), new Vector3(36, .64f, .9f), ceiling);

            Box("Reception_Desk_Block", reception, new Vector3(0, .5f, 15), new Vector3(10, 1, 3), furniture);
            Box("Reception_Counter_Top", reception, new Vector3(0, 1.055f, 15), new Vector3(10.2f, .11f, 3.2f), metal);
            Box("Reception_Backdrop", reception, new Vector3(0, 1.8f, 18), new Vector3(7, 3.6f, .25f), wall);

            foreach (float x in new[] { -14.2f, 14.2f })
                foreach (float z in new[] { 6f, 10f, 14f })
                {
                    Box($"Bench_Seat_{x}_{z}", waiting, new Vector3(x, .38f, z), new Vector3(4.2f, .16f, 1.1f), furniture);
                    Box($"Bench_Base_{x}_{z}", waiting, new Vector3(x, .15f, z), new Vector3(3.6f, .3f, .75f), metal);
                    Box($"Bench_Back_{x}_{z}", waiting, new Vector3(x, .7f, z + .48f), new Vector3(4.2f, .5f, .14f), furniture);
                }

            // West-side room footprints: x=-18..-10. The doors stay open for circulation checks.
            Box("West_Rooms_South", rooms, new Vector3(-14, 1.8f, 17), new Vector3(8, 3.6f, .25f), wall);
            Box("West_Rooms_Divider", rooms, new Vector3(-14, 1.8f, 23), new Vector3(8, 3.6f, .25f), wall);
            WallZ("Restroom_East_Doorway", rooms, -10, 17.125f, 22.875f, 3.6f, 20, 1.8f, 2.6f);
            WallZ("Management_East_Doorway", rooms, -10, 23.125f, 30, 3.6f, 26, 1.8f, 2.6f);
            Box("Restroom_Low_Ceiling", rooms, new Vector3(-14, 3.7f, 20), new Vector3(8, .2f, 6), ceiling);
            Box("Management_Low_Ceiling", rooms, new Vector3(-14, 3.7f, 26.5f), new Vector3(8, .2f, 7), ceiling);

            // The rear recess is open toward the lobby; three doors are placeholders only.
            Box("Elevator_Recess_Left", elevators, new Vector3(-6, 1.8f, 28), new Vector3(.25f, 3.6f, 4), wall);
            Box("Elevator_Recess_Right", elevators, new Vector3(6, 1.8f, 28), new Vector3(.25f, 3.6f, 4), wall);
            Box("Elevator_Recess_Ceiling", elevators, new Vector3(0, 3.7f, 28), new Vector3(12, .2f, 4), ceiling);
            foreach (float x in new[] { -4f, 0f, 4f })
            {
                Box($"Elevator_Door_L_{x}", elevators, new Vector3(x - .46f, 1.3f, 29.76f), new Vector3(.9f, 2.6f, .16f), metal);
                Box($"Elevator_Door_R_{x}", elevators, new Vector3(x + .46f, 1.3f, 29.76f), new Vector3(.9f, 2.6f, .16f), metal);
                Box($"Elevator_Header_{x}", elevators, new Vector3(x, 2.85f, 29.7f), new Vector3(2.2f, .2f, .24f), furniture);
            }

            Box("Security_South", security, new Vector3(14, 1.8f, 23), new Vector3(8, 3.6f, .25f), wall);
            WallZ("Security_Entry_Open", security, 10, 23.125f, 30, 3.6f, 26.5f, 2.4f, 2.8f);
            Box("Security_Ceiling", security, new Vector3(14, 3.7f, 26.5f), new Vector3(8, .2f, 7), ceiling);
            Box("Transition_Stub_Floor", security, new Vector3(20.15f, -.15f, 26.5f), new Vector3(4, .3f, 3), floor);
            Box("Transition_Stub_South", security, new Vector3(20.15f, 1.6f, 24.9f), new Vector3(4, 3.2f, .2f), wall);
            Box("Transition_Stub_North", security, new Vector3(20.15f, 1.6f, 28.1f), new Vector3(4, 3.2f, .2f), wall);
            Box("Transition_Stub_Ceiling", security, new Vector3(20.15f, 3.3f, 26.5f), new Vector3(4, .2f, 3.4f), ceiling);
            Box("Future_Facility_Connection_Closed", security, new Vector3(22.25f, 1.6f, 26.5f), new Vector3(.2f, 3.2f, 3.4f), metal);

            Box("Outside_Sidewalk", outside, new Vector3(0, -.18f, -2), new Vector3(48, .3f, 4), floor);
            Box("Outside_Road", outside, new Vector3(0, -.4f, -10), new Vector3(64, .2f, 12), exterior);
            foreach (float x in new[] { -21f, -7f, 10f, 25f })
                Box($"Outside_Building_Mass_{x}", outside, new Vector3(x, 8, -23), new Vector3(10, 16, 10), exterior);

            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.42f, .44f, .46f);
            RenderSettings.ambientIntensity = 1;
            RenderSettings.fog = false;
            var sun = new GameObject("Exterior_Dusk_Light").AddComponent<Light>();
            sun.transform.SetParent(lighting, false);
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(28, -20, 0);
            sun.color = new Color(.67f, .76f, .86f);
            sun.intensity = .8f;
            sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun;
            foreach (float x in new[] { -7f, 7f })
                foreach (float z in new[] { 6f, 17f, 25f })
                    Lamp($"Lobby_Fill_{x}_{z}", lighting, new Vector3(x, 5.8f, z), 2.4f, 15, false);
            Lamp("Reception_Light", lighting, new Vector3(0, 4.5f, 14), 2, 10, true);
            Lamp("Management_Light", lighting, new Vector3(-14, 3, 26.5f), 1.3f, 8, false);
            Lamp("Restroom_Light", lighting, new Vector3(-14, 3, 20), 1.3f, 7, false);
            Lamp("Elevators_Light", lighting, new Vector3(0, 3, 28), 1.5f, 8, false);
            Lamp("Security_Light", lighting, new Vector3(14, 3, 26.5f), 1.5f, 9, true);
            Lamp("Transition_Light", lighting, new Vector3(20, 2.8f, 26.5f), 1, 6, false);

            var player = new GameObject("Lobby_Explorer");
            player.transform.position = new Vector3(0, .05f, 3);
            var controller = player.AddComponent<CharacterController>();
            controller.height = 1.8f;
            controller.radius = .3f;
            controller.center = new Vector3(0, .9f, 0);
            controller.skinWidth = .035f;
            controller.stepOffset = .25f;
            var cameraObject = new GameObject("Player_Camera");
            cameraObject.tag = "MainCamera";
            cameraObject.transform.SetParent(player.transform, false);
            cameraObject.transform.localPosition = new Vector3(0, 1.65f, 0);
            var camera = cameraObject.AddComponent<Camera>();
            camera.fieldOfView = 75;
            camera.nearClipPlane = .08f;
            camera.farClipPlane = 150;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.065f, .085f, .11f);
            cameraObject.AddComponent<AudioListener>();
            var movement = player.AddComponent<PlayerController>();
            var serializedMovement = new SerializedObject(movement);
            serializedMovement.FindProperty("moveSpeed").floatValue = 3;
            serializedMovement.FindProperty("cameraTransform").objectReferenceValue = camera.transform;
            serializedMovement.FindProperty("playerCamera").objectReferenceValue = camera;
            serializedMovement.ApplyModifiedPropertiesWithoutUndo();
            player.AddComponent<MapWalkthroughControls>();

            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException("Could not save Entrance_Lobby.");
            Selection.activeGameObject = player;
            if (SceneView.lastActiveSceneView != null)
                SceneView.lastActiveSceneView.LookAt(new Vector3(0, 2, 12), Quaternion.Euler(8, 0, 0), 12, false, true);
            Debug.Log("SCOTOMA: Entrance_Lobby created: 36x30m, 7.5m ceiling, spawn 3m inside entrance. Puzzle and scene transition are placeholders.");
        }

        private static Transform Group(string name, Transform parent)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            return group;
        }

        private static GameObject Box(string name, Transform parent, Vector3 position, Vector3 size, Material material)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = position;
            box.transform.localScale = size;
            box.GetComponent<MeshRenderer>().sharedMaterial = material;
            return box;
        }

        private static void WallZ(string name, Transform parent, float x, float start, float end,
            float height, float doorCenter, float doorWidth, float doorHeight)
        {
            float a = doorCenter - doorWidth * .5f, b = doorCenter + doorWidth * .5f;
            Box(name + "_A", parent, new Vector3(x, height * .5f, (start + a) * .5f), new Vector3(.25f, height, a - start), wall);
            Box(name + "_B", parent, new Vector3(x, height * .5f, (b + end) * .5f), new Vector3(.25f, height, end - b), wall);
            Box(name + "_Lintel", parent, new Vector3(x, (height + doorHeight) * .5f, doorCenter), new Vector3(.25f, height - doorHeight, doorWidth), wall);
        }

        private static void BuildEntrance(Transform front)
        {
            // Glass is between the frame members, avoiding coplanar surfaces at the doors.
            foreach (float side in new[] { -1f, 1f })
            {
                float x = side * 10.5f;
                Box($"Facade_Glass_{side}", front, new Vector3(x, 3.75f, 0), new Vector3(14.82f, 7.3f, .08f), glass);
                foreach (float offset in new[] { 3f, 8f, 13f, 18f })
                    Box($"Facade_Mullion_{side}_{offset}", front, new Vector3(side * offset, 3.75f, 0), new Vector3(.14f, 7.5f, .2f), metal);
                Box($"Door_Glass_{side}", front, new Vector3(side * 1.5f, 1.55f, 0), new Vector3(2.78f, 2.94f, .08f), glass);
                Box($"Door_Handle_{side}", front, new Vector3(side * .28f, 1.35f, .14f), new Vector3(.055f, .8f, .055f), metal);
                Box($"Door_Sill_{side}", front, new Vector3(side * 1.5f, .06f, 0), new Vector3(2.86f, .12f, .22f), metal);
            }
            Box("Door_Center_Mullion", front, new Vector3(0, 1.55f, 0), new Vector3(.12f, 3.1f, .2f), metal);
            Box("Door_Transom", front, new Vector3(0, 3.1f, 0), new Vector3(6, .14f, .22f), metal);
            Box("Entry_Upper_Glass", front, new Vector3(0, 5.33f, 0), new Vector3(5.82f, 4.26f, .08f), glass);
            Box("Facade_Transom", front, new Vector3(0, 6.1f, .02f), new Vector3(36, .16f, .24f), metal);
            Box("Facade_Top", front, new Vector3(0, 7.44f, 0), new Vector3(36, .12f, .24f), metal);
        }

        private static void Lamp(string name, Transform parent, Vector3 position, float intensity, float range, bool shadows)
        {
            var light = new GameObject(name).AddComponent<Light>();
            light.transform.SetParent(parent, false);
            light.transform.localPosition = position;
            light.type = LightType.Point;
            light.color = new Color(.87f, .92f, .86f);
            light.intensity = intensity;
            light.range = range;
            light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            float panelHeight = name.StartsWith("Lobby_Fill", StringComparison.Ordinal) ||
                name.StartsWith("Reception", StringComparison.Ordinal) ? 7.43f :
                name.StartsWith("Transition", StringComparison.Ordinal) ? 3.14f : 3.54f;
            var panelPosition = new Vector3(position.x, panelHeight, position.z);
            var panel = Box(name + "_Panel", parent, panelPosition, new Vector3(1.6f, .08f, .65f), lightFace);
            panel.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            UnityEngine.Object.DestroyImmediate(panel.GetComponent<Collider>());
        }

        private static Material Material(string name, Color color, float smoothness)
        {
            string path = MaterialFolder + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            string parent = path.Substring(0, slash);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
        }
    }
}
