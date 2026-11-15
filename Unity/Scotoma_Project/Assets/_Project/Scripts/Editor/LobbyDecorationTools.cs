using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Scotoma.EditorScripts
{
    /// <summary>One-time lobby dressing; preserves the shell, explorer and traversal openings.</summary>
    public static class LobbyDecorationTools
    {
        private const string RootName = "Lobby_Decor";
        private const string Meshes = LobbyAssetMaterials.Output + "/Meshes";
        private static Transform root;
        private static Material marble, plaster, metal, dark, paper, ink, screen;
        private static Font font;

        [MenuItem("Scotoma/Map/Dress Entrance Lobby")]
        public static void Dress()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != EntranceLobbyBuilder.ScenePath || scene.isDirty)
                throw new InvalidOperationException("Open the saved Entrance_Lobby in Edit mode.");
            if (GameObject.Find(RootName) != null)
                throw new InvalidOperationException("Lobby decor already exists. Edit the existing objects; this tool never replaces them.");
            marble = LobbyAssetMaterials.Get("Marble"); plaster = LobbyAssetMaterials.Get("Plaster"); metal = LobbyAssetMaterials.Get("Metal");
            if (marble == null || plaster == null || metal == null) throw new InvalidOperationException("Prepare lobby materials first.");
            LobbyAssetMaterials.Folder(Meshes);
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            dark = ColorMaterial("DarkPaint", new Color(.09f, .12f, .12f), .22f);
            paper = ColorMaterial("Paper", new Color(.67f, .65f, .56f), .06f);
            ink = ColorMaterial("Ink", new Color(.12f, .14f, .14f), .1f);
            screen = ColorMaterial("Screen", new Color(.035f, .075f, .07f), .2f);
            root = new GameObject(RootName).transform;
            TextureArchitecture();
            ArchitectureDetails();
            Reception();
            WaitingArea();
            RoomsAndElevators();
            EntryAndSecurity();
            TuneLighting();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save lobby decoration.");
            BakeReflection();
            Selection.activeGameObject = GameObject.Find("Lobby_Explorer");
            Debug.Log("SCOTOMA: lobby dressing complete: PBR finishes, reception, 8 lounge chairs, 4 tables, 2 plants, clock, CCTV and room props.");
        }

        private static void TextureArchitecture()
        {
            foreach (var renderer in GameObject.Find("Entrance_Lobby_Blockout").GetComponentsInChildren<MeshRenderer>(true))
            {
                string n = renderer.sharedMaterial == null ? "" : renderer.sharedMaterial.name;
                if (renderer.name == "Lobby_Floor" || renderer.name == "Transition_Stub_Floor") { renderer.sharedMaterial = marble; Tile(renderer, 1.5f); }
                else if (n == "M_Lobby_Wall") { renderer.sharedMaterial = plaster; Tile(renderer, 2); }
                else if (n == "M_Lobby_Ceiling")
                {
                    var tinted = Clone("CeilingPlaster", plaster, new Color(.65f, .69f, .66f));
                    renderer.sharedMaterial = tinted; Tile(renderer, 2);
                }
                else if (n == "M_Lobby_Metal") { renderer.sharedMaterial = metal; Tile(renderer, .7f); }
            }
            GameObject.Find("Reception_Counter_Top").GetComponent<MeshRenderer>().sharedMaterial = marble;
            Tile(GameObject.Find("Reception_Counter_Top").GetComponent<MeshRenderer>(), 1.5f);
            GameObject.Find("Reception_Desk_Block").GetComponent<MeshRenderer>().sharedMaterial = dark;
            GameObject.Find("Reception_Backdrop").GetComponent<MeshRenderer>().sharedMaterial = dark;
            // Use plaster's subtle relief, with a muted indoor tint rather than a sterile white wash.
            plaster.SetColor("_BaseColor", new Color(.83f, .85f, .80f));
            EditorUtility.SetDirty(plaster); AssetDatabase.SaveAssetIfDirty(plaster);
        }

        private static void ArchitectureDetails()
        {
            var group = Group("Architecture_Trim");
            foreach (float x in new[] { -17.96f, 17.96f })
            {
                if (x < 0) Box("West_Baseboard", group, new Vector3(x, .12f, 15), new Vector3(.07f, .24f, 29.8f), dark, false);
                else
                {
                    Box("East_Baseboard_A", group, new Vector3(x, .12f, 12.6f), new Vector3(.07f, .24f, 25.2f), dark, false);
                    Box("East_Baseboard_B", group, new Vector3(x, .12f, 29), new Vector3(.07f, .24f, 1.8f), dark, false);
                }
            }
            Box("North_Baseboard", group, new Vector3(0, .12f, 29.96f), new Vector3(35.9f, .24f, .07f), dark, false);
            foreach (float x in new[] { -9f, 9f }) foreach (float z in new[] { 10f, 22f })
            {
                Box("Column_Plinth", group, new Vector3(x, .11f, z), new Vector3(1.02f, .22f, 1.02f), dark);
                Box("Column_Collar", group, new Vector3(x, 3.5f, z), new Vector3(.94f, .045f, .94f), metal, false);
            }
            var inlay = Clone("MarbleBorder", marble, new Color(.23f, .29f, .28f));
            foreach (float x in new[] { -16.9f, 16.9f })
                Box("Floor_Border_Long", group, new Vector3(x, .004f, 13.5f), new Vector3(.22f, .008f, 25), inlay, false);
            foreach (float z in new[] { 1f, 26f })
                Box("Floor_Border_Cross", group, new Vector3(0, .004f, z), new Vector3(33.58f, .008f, .22f), inlay, false);
            // Covers the tall room fronts with a deliberate metal edge, without bridging door openings.
            foreach (var spec in new[] { new Vector3(-10, 3.82f, 23.5f), new Vector3(10, 3.82f, 26.5f) })
                Box("Low_Room_Coping", group, spec, new Vector3(.32f, .07f, spec.x < 0 ? 13 : 7), dark, false);
        }

        private static void Reception()
        {
            var group = Group("Reception_Detail");
            for (int i = 0; i < 29; i++)
                Box("Counter_Front_Batten", group, new Vector3(-4.76f + i * .34f, .5f, 13.46f), new Vector3(.035f, .86f, .06f), metal, false);
            Box("Counter_Kickplate", group, new Vector3(0, .12f, 13.44f), new Vector3(10, .16f, .08f), metal, false);
            Box("Counter_Shadowline", group, new Vector3(0, .93f, 13.42f), new Vector3(10, .04f, .08f), metal, false);
            foreach (float x in new[] { -3.2f, 3.2f })
            {
                Box("Terminal_Stand", group, new Vector3(x, 1.16f, 14.8f), new Vector3(.32f, .12f, .25f), dark, false);
                Box("Terminal_Pedestal", group, new Vector3(x, 1.34f, 14.8f), new Vector3(.06f, .3f, .06f), metal, false);
                Box("Terminal_Housing", group, new Vector3(x, 1.56f, 14.8f), new Vector3(.7f, .43f, .09f), dark, false);
                Box("Terminal_Screen", group, new Vector3(x, 1.56f, 14.748f), new Vector3(.63f, .35f, .012f), screen, false);
                Text("OFFLINE", group, new Vector3(x, 1.56f, 14.738f), .045f, new Color(.39f, .49f, .43f));
            }
            Text("01", group, new Vector3(0, 2.65f, 17.855f), .92f, new Color(.68f, .71f, .66f));
            Text("R E C E P T I O N", group, new Vector3(0, 1.65f, 17.855f), .22f, new Color(.56f, .61f, .57f));
            var clock = Model(LobbyAssetMaterials.Clock, "Wall_Clock", group, new Vector3(2.65f, 2.57f, 17.77f), .46f, 180, false);
            // The stopped hands are environmental dressing; no clock behaviour is added.
            var clockBounds = BoundsOf(clock);
            clock.transform.position += new Vector3(0, 0, 17.81f - clockBounds.max.z);
            foreach (float x in new[] { -1.7f, 1.5f })
                Model("Assets/ThirdParty/PolyHaven/binder_notebook/binder_notebook_2k.fbx", "Reception_Binder", group, new Vector3(x, 1.115f, 14.7f), .31f, x < 0 ? 15 : -12, false, true);
            PaperStack(group, new Vector3(.1f, 1.115f, 14.1f));
            Board("Visitor_Notice", group, new Vector3(2.45f, 1.15f, 17.825f), 0, "VISITOR NOTICE", "REPORT TO RECEPTION\n\nVISITING HOURS\n08:00 - 18:00\n\nACCESS BY APPOINTMENT");
        }

        private static void WaitingArea()
        {
            var group = Group("Waiting_Area");
            var placeholders = GameObject.Find("05_Waiting_Placeholders");
            foreach (Transform child in placeholders.transform) child.gameObject.SetActive(false);
            foreach (float x in new[] { -14.3f, 14.3f }) foreach (float z in new[] { 7f, 13f })
            {
                Model("Assets/ThirdParty/PolyHaven/mid_century_lounge_chair/mid_century_lounge_chair_2k.fbx", "Lounge_Chair", group, new Vector3(x, 0, z - 1.05f), .85f, 0, true);
                Model("Assets/ThirdParty/PolyHaven/mid_century_lounge_chair/mid_century_lounge_chair_2k.fbx", "Lounge_Chair", group, new Vector3(x, 0, z + 1.05f), .85f, 180, true);
                var table = Model("Assets/ThirdParty/PolyHaven/industrial_coffee_table/industrial_coffee_table_2k.fbx", "Waiting_Table", group, new Vector3(x, 0, z), .43f, 0, true);
                PaperStack(group, new Vector3(x, BoundsOf(table).max.y + .009f, z));
            }
            Board("Wall_Notice", group, new Vector3(-17.91f, 1.65f, 11), -90, "BUILDING NOTICE", "MAINTENANCE INSPECTION\n\nSTAFF ACCESS ONLY\nAFTER VISITING HOURS\n\nPLEASE KEEP THIS AREA CLEAR");
        }

        private static void RoomsAndElevators()
        {
            var group = Group("Rooms_And_Elevators");
            foreach (float x in new[] { -4f, 0f, 4f })
            {
                foreach (float side in new[] { -1f, 1f })
                    Box("Elevator_Jamb", group, new Vector3(x + side * 1.05f, 1.35f, 29.65f), new Vector3(.16f, 2.7f, .24f), metal);
                Box("Elevator_Lintel", group, new Vector3(x, 2.78f, 29.65f), new Vector3(2.26f, .16f, .24f), metal);
                Box("Elevator_Display", group, new Vector3(x, 3.05f, 29.55f), new Vector3(.45f, .22f, .03f), dark, false);
                Text("01", group, new Vector3(x, 3.05f, 29.528f), .11f, new Color(.58f, .65f, .56f));
                Box("Elevator_Call_Plate", group, new Vector3(x + 1.35f, 1.25f, 29.78f), new Vector3(.16f, .3f, .06f), metal, false);
                Box("Elevator_Call_Button", group, new Vector3(x + 1.35f, 1.25f, 29.738f), new Vector3(.045f, .045f, .025f), dark, false);
            }
            Model("Assets/ThirdParty/PolyHaven/metal_office_desk/metal_office_desk_2k.fbx", "Management_Desk", group, new Vector3(-14.5f, 0, 28.3f), .76f, 0, true);
            Model("Assets/ThirdParty/PolyHaven/SchoolChair_01/SchoolChair_01_2k.fbx", "Management_Chair", group, new Vector3(-14.5f, 0, 26.8f), .83f, 180, true);
            Box("Management_Cabinet", group, new Vector3(-17.2f, .9f, 27.5f), new Vector3(1.1f, 1.8f, .55f), dark);
            Box("Management_Cabinet_Split", group, new Vector3(-17.2f, .9f, 27.215f), new Vector3(.018f, 1.7f, .018f), metal, false);
            Board("Staff_Notice", group, new Vector3(-14.1f, 1.7f, 29.94f), 0, "STAFF NOTICE", "SHIFT REGISTER\n\nCHECK ACCESS LOGS\nBEFORE LEAVING\n\nKEEP SERVICE DOORS CLOSED");
            // Restroom fixtures are visual placeholders; the doorway and standing area remain clear.
            Box("Restroom_Vanity", group, new Vector3(-16.7f, .85f, 21.9f), new Vector3(1.8f, .14f, .65f), marble);
            Box("Restroom_Vanity_Base", group, new Vector3(-16.7f, .4f, 21.9f), new Vector3(1.6f, .8f, .55f), dark);
            Box("Restroom_Mirror_Frame", group, new Vector3(-16.7f, 1.6f, 22.84f), new Vector3(1.9f, .95f, .045f), metal, false);
            Box("Restroom_Mirror_Glass", group, new Vector3(-16.7f, 1.6f, 22.808f), new Vector3(1.78f, .83f, .018f), screen, false);
            RoomPlate(group, "MANAGEMENT", new Vector3(-9.85f, 2.93f, 26), -90);
            RoomPlate(group, "RESTROOM", new Vector3(-9.85f, 2.93f, 20), -90);
            RoomPlate(group, "STAFF ONLY", new Vector3(9.85f, 3.12f, 26.5f), 90);
            Model("Assets/ThirdParty/PolyHaven/metal_office_desk/metal_office_desk_2k.fbx", "Security_Desk", group, new Vector3(15.3f, 0, 28.7f), .76f, 0, true);
            Model("Assets/ThirdParty/PolyHaven/television_02/television_02_2k.fbx", "Security_Monitor", group, new Vector3(15.3f, .78f, 28.7f), .42f, 180, false);
        }

        private static void EntryAndSecurity()
        {
            var group = Group("Entry_And_Security");
            foreach (float x in new[] { -15.8f, 15.8f })
                Model(LobbyAssetMaterials.Plant, "Potted_Plant_1K", group, new Vector3(x, 0, 2.5f), 1.4f, x < 0 ? 25 : -40, true);
            Model("Assets/ThirdParty/PolyHaven/security_camera_01/security_camera_01_2k.fbx", "Entry_CCTV", group, new Vector3(8, 3.5f, .42f), .32f, 180, false);
            Model("Assets/ThirdParty/PolyHaven/security_camera_01/security_camera_01_2k.fbx", "Security_CCTV", group, new Vector3(11, 3.0f, 23.42f), .32f, -55, false);
            Box("Entry_CCTV_Mount", group, new Vector3(8, 3.64f, .14f), new Vector3(.15f, .18f, .1f), metal, false);
            Box("Security_CCTV_Mount", group, new Vector3(11, 3.18f, 23.18f), new Vector3(.12f, .16f, .12f), metal, false);
            var reader = new GameObject("Card_Reader_Placeholder").transform;
            reader.SetParent(group, false); reader.position = new Vector3(9.82f, 1.35f, 25.12f); reader.rotation = Quaternion.Euler(0, 90, 0);
            LocalBox("Reader_Body", reader, Vector3.zero, new Vector3(.14f, .24f, .07f), dark);
            LocalBox("Reader_Lamp", reader, new Vector3(0, .06f, -.04f), new Vector3(.04f, .015f, .012f), paper);
            RoomPlate(group, "SERVICE ACCESS", new Vector3(22.12f, 2.2f, 26.5f), 90);
            foreach (float x in new[] { -15f, 15f })
            {
                Box("Entry_Bin", group, new Vector3(x, .32f, 4.1f), new Vector3(.38f, .64f, .38f), metal);
                Box("Entry_Bin_Lid", group, new Vector3(x, .65f, 4.1f), new Vector3(.4f, .04f, .4f), dark, false);
            }
        }

        private static void TuneLighting()
        {
            var group = Group("Lighting_Detail");
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.30f, .36f, .42f);
            RenderSettings.ambientEquatorColor = new Color(.25f, .29f, .29f);
            RenderSettings.ambientGroundColor = new Color(.14f, .13f, .11f);
            foreach (var light in GameObject.Find("10_Blockout_Lighting").GetComponentsInChildren<Light>())
            {
                if (light.name.StartsWith("Lobby_Fill", StringComparison.Ordinal)) { light.intensity = 3.8f; light.color = new Color(.76f, .84f, .83f); }
                if (light.name == "Reception_Light") { light.intensity = 5; light.color = new Color(.98f, .83f, .63f); }
                if (light.name == "Exterior_Dusk_Light") { light.intensity = .6f; light.color = new Color(.62f, .73f, .85f); }
            }
            var reception = new GameObject("Reception_Backdrop_Wash").AddComponent<Light>();
            reception.transform.SetParent(group, false); reception.transform.position = new Vector3(0, 3.3f, 16.3f);
            reception.type = LightType.Spot; reception.range = 7; reception.intensity = 5; reception.spotAngle = 100;
            reception.color = new Color(.98f, .84f, .66f); reception.transform.LookAt(new Vector3(0, 1.7f, 18)); reception.shadows = LightShadows.None;
            var probe = new GameObject("Lobby_Reflection").AddComponent<ReflectionProbe>();
            probe.transform.SetParent(group, false); probe.transform.position = new Vector3(0, 3, 15);
            probe.size = new Vector3(36, 8, 30); probe.boxProjection = true; probe.resolution = 128;
            probe.mode = ReflectionProbeMode.Baked; probe.clearFlags = ReflectionProbeClearFlags.SolidColor;
            probe.backgroundColor = new Color(.075f, .095f, .12f); probe.intensity = .6f;
        }

        [MenuItem("Scotoma/Map/Refresh Lobby Reflection")]
        public static void BakeReflection()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != EntranceLobbyBuilder.ScenePath)
                throw new InvalidOperationException("Expected lobby Edit mode.");
            var probe = GameObject.Find("Lobby_Reflection").GetComponent<ReflectionProbe>();
            string path = LobbyAssetMaterials.Output + "/Lobby_Reflection.exr";
            // Lobby props use native Mesh LODs and are not marked Batching Static. Include them in this one-time capture.
            probe.renderDynamicObjects = true;
            if (!Lightmapping.BakeReflectionProbe(probe, path)) throw new InvalidOperationException("Lobby reflection bake failed.");
            AssetDatabase.ImportAsset(path);
            probe.mode = ReflectionProbeMode.Custom;
            probe.customBakedTexture = AssetDatabase.LoadAssetAtPath<Cubemap>(path);
            if (probe.customBakedTexture == null) throw new InvalidOperationException("Missing lobby reflection cubemap.");
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        }

        private static GameObject Model(string path, string name, Transform parent, Vector3 position, float height, float yaw, bool collision, bool longestDimension = false)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (source == null) throw new InvalidOperationException("Missing source model: " + path);
            var wrapper = new GameObject(name);
            wrapper.transform.SetParent(parent, false);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(source, wrapper.transform);
            var bounds = BoundsOf(wrapper);
            float sourceSize = longestDimension ? Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z) : bounds.size.y;
            wrapper.transform.localScale = Vector3.one * (height / Mathf.Max(.001f, sourceSize));
            wrapper.transform.rotation = Quaternion.Euler(0, yaw, 0);
            bounds = BoundsOf(wrapper);
            wrapper.transform.position += position - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            foreach (var renderer in wrapper.GetComponentsInChildren<MeshRenderer>())
            {
                var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                if (mesh.lodCount > 1) renderer.meshLodSelectionBias = 1;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
            if (collision)
            {
                var collider = wrapper.AddComponent<BoxCollider>();
                bounds = BoundsOf(wrapper);
                collider.center = wrapper.transform.InverseTransformPoint(bounds.center);
                // Recompute local bounds to keep rotated prop colliders tight.
                var local = new Bounds(); bool first = true;
                foreach (var filter in wrapper.GetComponentsInChildren<MeshFilter>())
                {
                    var b = filter.sharedMesh.bounds;
                    for (int i = 0; i < 8; i++)
                    {
                        var p = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                        p = wrapper.transform.InverseTransformPoint(filter.transform.TransformPoint(p));
                        if (first) { local = new Bounds(p, Vector3.zero); first = false; } else local.Encapsulate(p);
                    }
                }
                collider.center = local.center; collider.size = local.size;
            }
            return wrapper;
        }

        private static Bounds BoundsOf(GameObject obj)
        {
            var renderers = obj.GetComponentsInChildren<Renderer>(true);
            var bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            return bounds;
        }

        private static void PaperStack(Transform parent, Vector3 position)
        {
            for (int i = 0; i < 3; i++)
            {
                var sheet = Box("Paper_Sheet", parent, position + Vector3.up * (i * .003f), new Vector3(.21f, .002f, .297f), paper, false);
                sheet.transform.rotation = Quaternion.Euler(0, i * 7 - 4, 0);
            }
        }

        private static void Board(string name, Transform parent, Vector3 position, float yaw, string title, string body)
        {
            var board = new GameObject(name).transform;
            board.SetParent(parent, false); board.position = position; board.rotation = Quaternion.Euler(0, yaw, 0);
            LocalBox("Frame", board, Vector3.zero, new Vector3(1.3f, 1.45f, .06f), dark);
            LocalBox("Backing", board, new Vector3(0, 0, -.04f), new Vector3(1.16f, 1.3f, .02f), paper);
            Text(title, board, new Vector3(0, .45f, -.056f), .095f, new Color(.13f, .17f, .16f));
            Text(body, board, new Vector3(0, -.04f, -.056f), .054f, new Color(.22f, .25f, .22f));
        }

        private static void RoomPlate(Transform parent, string title, Vector3 position, float yaw)
        {
            var plate = new GameObject(title + "_Plate").transform;
            plate.SetParent(parent, false); plate.position = position; plate.rotation = Quaternion.Euler(0, yaw, 0);
            LocalBox("Plate", plate, Vector3.zero, new Vector3(.85f, .18f, .025f), dark);
            Text(title, plate, new Vector3(0, 0, -.017f), .062f, new Color(.63f, .66f, .59f));
        }

        private static void Text(string value, Transform parent, Vector3 position, float height, Color color)
        {
            var text = new GameObject("Text_" + value.Split('\n')[0]).AddComponent<TextMesh>();
            text.transform.SetParent(parent, false); text.transform.localPosition = position;
            text.text = value; text.font = font; text.fontSize = 90; text.characterSize = height * .11f;
            text.anchor = TextAnchor.MiddleCenter; text.alignment = TextAlignment.Center;
            text.color = color; text.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            text.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        private static Transform Group(string name)
        {
            var group = new GameObject(name).transform; group.SetParent(root, false); return group;
        }

        private static GameObject LocalBox(string name, Transform parent, Vector3 position, Vector3 size, Material material)
        {
            var box = Box(name, parent, Vector3.zero, size, material, false);
            box.transform.localPosition = position; box.transform.localRotation = Quaternion.identity; return box;
        }

        private static GameObject Box(string name, Transform parent, Vector3 position, Vector3 size, Material material, bool collision = true)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube); box.name = name;
            box.transform.SetParent(parent, false); box.transform.position = position; box.transform.localScale = size;
            box.GetComponent<MeshRenderer>().sharedMaterial = material;
            if (!collision) UnityEngine.Object.DestroyImmediate(box.GetComponent<Collider>());
            if (material == marble || material == plaster || material == metal) Tile(box.GetComponent<MeshRenderer>(), material == marble ? 1.5f : material == plaster ? 2 : .7f);
            return box;
        }

        private static void Tile(MeshRenderer renderer, float meters)
        {
            var filter = renderer.GetComponent<MeshFilter>();
            var mesh = UnityEngine.Object.Instantiate(filter.sharedMesh);
            var vertices = mesh.vertices; var normals = mesh.normals; var uv = mesh.uv;
            var scale = renderer.transform.lossyScale;
            for (int i = 0; i < uv.Length; i++)
            {
                var v = Vector3.Scale(vertices[i], scale) / meters;
                uv[i] = Mathf.Abs(normals[i].y) > .5f ? new Vector2(v.x, v.z) :
                    Mathf.Abs(normals[i].x) > .5f ? new Vector2(v.z, v.y) : new Vector2(v.x, v.y);
            }
            mesh.uv = uv; mesh.RecalculateTangents();
            string name = renderer.name.Replace(" ", "_").Replace("/", "_") + "_" + scale.x.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + "_" + scale.y.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + "_" + scale.z.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
            string path = Meshes + "/" + name + "_T" + meters.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + ".asset";
            var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (saved == null) { mesh.name = name; AssetDatabase.CreateAsset(mesh, path); saved = mesh; }
            else { UnityEngine.Object.DestroyImmediate(mesh); }
            filter.sharedMesh = saved;
        }

        private static Material ColorMaterial(string name, Color color, float smoothness)
        {
            string path = LobbyAssetMaterials.Output + "/M_Lobby_" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.name = "M_Lobby_" + name; material.SetColor("_BaseColor", color); material.SetFloat("_Smoothness", smoothness);
            AssetDatabase.CreateAsset(material, path); return material;
        }

        private static Material Clone(string name, Material source, Color tint)
        {
            string path = LobbyAssetMaterials.Output + "/M_Lobby_" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = new Material(source); material.name = "M_Lobby_" + name; material.SetColor("_BaseColor", tint);
            AssetDatabase.CreateAsset(material, path); return material;
        }
    }
}
