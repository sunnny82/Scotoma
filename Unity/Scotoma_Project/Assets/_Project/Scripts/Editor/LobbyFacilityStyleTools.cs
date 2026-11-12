using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Scotoma.EditorScripts
{
    /// <summary>Matches the open lobby to the existing facility's finishes and lighting vocabulary.</summary>
    public static class LobbyFacilityStyleTools
    {
        private const string Output = "Assets/_Project/Materials/EntranceLobby/FacilityStyle";
        private const string Hall = "Assets/_Project/Materials/Map/Hall/";
        private static Transform root;
        private static Material floor, plaster, ceiling, steel, wainscot, fluorescent, amber, counter, dark;
        private static int meshId;
        private static readonly Color Cool = new Color(.71f, .86f, .94f);
        private static readonly Color Warm = new Color(1, .40f, .095f);

        [MenuItem("Scotoma/Map/Match Lobby To Facility Style")]
        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != EntranceLobbyBuilder.ScenePath || scene.isDirty)
                throw new InvalidOperationException("Open the saved lobby in Edit mode.");
            if (GameObject.Find("Lobby_Open_Hall") == null || AssetDatabase.IsValidFolder(Output))
                throw new InvalidOperationException("Expected the open hall; facility style is a one-time revision.");
            if (UniversalRenderPipeline.asset == null || !UniversalRenderPipeline.asset.supportsHDR)
                throw new InvalidOperationException("The existing HDR URP renderer is required.");
            LobbyAssetMaterials.Folder(Output + "/Meshes"); meshId = 0;
            foreach (var sceneRoot in scene.GetRootGameObjects()) Undo.RegisterFullObjectHierarchyUndo(sceneRoot, "Match lobby facility style");
            root = new GameObject("Lobby_Facility_Style").transform;
            Undo.RegisterCreatedObjectUndo(root.gameObject, "Match lobby facility style");
            floor = CopyHall("Floor"); plaster = CopyHall("Plaster"); ceiling = CopyHall("Ceiling");
            steel = CopyHall("Steel"); wainscot = CopyHall("Wainscot"); fluorescent = CopyHall("Fluorescent"); amber = CopyHall("Emergency");
            counter = Variant("Counter_Enamel", steel, new Color(.34f, .41f, .42f));
            dark = Variant("Dark_Enamel", steel, new Color(.22f, .29f, .30f));
            dark.SetTexture("_MetallicGlossMap", null); dark.DisableKeyword("_METALLICSPECGLOSSMAP"); dark.SetFloat("_Metallic", .1f);
            EditorUtility.SetDirty(dark); AssetDatabase.SaveAssetIfDirty(dark);
            Finishes(); Perimeter(); Fixtures(); Lighting(); Grade(); Wear();
            var probe = GameObject.Find("Lobby_Reflection").GetComponent<ReflectionProbe>();
            probe.backgroundColor = new Color(.025f, .047f, .065f); probe.intensity = .4f;
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            LobbyDecorationTools.BakeReflection();
            Selection.activeGameObject = GameObject.Find("Lobby_Explorer");
            Debug.Log("SCOTOMA: lobby matched to Map_Blockout_A: cool tiles, worn plaster, dark steel, fluorescent pools and amber wall lamps.");
        }

        private static Material CopyHall(string role)
        {
            var source = AssetDatabase.LoadAssetAtPath<Material>(Hall + "M_Hall_" + role + ".mat");
            if (source == null) throw new InvalidOperationException("Missing facility finish: " + role);
            var material = new Material(source) { name = "M_Lobby_Facility_" + role };
            if (role == "Floor" || role == "Plaster" || role == "Wainscot" || role == "Ceiling")
            {
                // The legacy pack's R map is not a metallic mask. Keep these finishes dielectric.
                material.SetTexture("_MetallicGlossMap", null); material.DisableKeyword("_METALLICSPECGLOSSMAP");
                material.SetFloat("_Metallic", 0); material.SetFloat("_Smoothness", role == "Floor" ? .28f : role == "Ceiling" ? .1f : .2f);
            }
            AssetDatabase.CreateAsset(material, Output + "/" + material.name + ".mat"); return material;
        }
        private static Material Variant(string name, Material source, Color color)
        {
            var material = new Material(source) { name = "M_Lobby_Facility_" + name };
            material.SetColor("_BaseColor", color); material.SetFloat("_Smoothness", .25f);
            AssetDatabase.CreateAsset(material, Output + "/" + material.name + ".mat"); return material;
        }

        private static void Finishes()
        {
            foreach (var renderer in UnityEngine.Object.FindObjectsByType<MeshRenderer>())
            {
                if (renderer.gameObject.scene != SceneManager.GetActiveScene()) continue;
                var old = renderer.sharedMaterial; if (old == null) continue;
                Material next = null; float meters = 0;
                switch (old.name)
                {
                    case "M_Lobby_Marble": next = renderer.name == "Reception_Counter_Top" ? counter : floor; meters = next == floor ? 1.2f : .7f; break;
                    case "M_Lobby_Plaster": next = plaster; break;
                    case "M_Lobby_CeilingPlaster": case "M_Lobby2_Acoustic_Panel": next = ceiling; break;
                    case "M_Lobby_Metal": next = steel; break;
                    case "M_Lobby_DarkPaint": next = dark; break;
                    case "M_Lobby_LightPanel": next = fluorescent; break;
                    case "M_Lobby2_Satin_Stone":
                        next = renderer.transform.parent.name == "Architectural_Finish" ? wainscot : renderer.transform.parent.name == "Reception_Fittings" ? counter : plaster;
                        meters = next == wainscot ? .8f : 2; break;
                }
                if (next == null) continue;
                renderer.sharedMaterial = next;
                if (meters > 0) Tile(renderer.GetComponent<MeshFilter>(), meters);
            }
            foreach (Transform t in GameObject.Find("Architecture_Trim").transform.Cast<Transform>().ToArray())
                if (t.name.StartsWith("Floor_Border_", StringComparison.Ordinal)) Undo.DestroyObjectImmediate(t.gameObject);
            foreach (var label in GameObject.Find("Reception_Detail").GetComponentsInChildren<TextMesh>())
            {
                if (label.name != "Text_01" && !label.name.StartsWith("Text_R E C", StringComparison.Ordinal)) continue;
                label.color = new Color(.38f, .48f, .47f);
                var filter = label.transform.Find("Depth_Tested_Lettering").GetComponent<MeshFilter>();
                var mesh = UnityEngine.Object.Instantiate(filter.sharedMesh);
                mesh.colors = Enumerable.Repeat(label.color, mesh.vertexCount).ToArray(); SaveMesh(filter, mesh);
            }
        }

        private static void Perimeter()
        {
            // Continue the existing 1.2m dado through the areas released by the removed rooms.
            foreach (float side in new[] { -1f, 1f })
            {
                Box("Rear_Side_Tile_Dado", new Vector3(side * 12.971f, .76f, 23.2f), new Vector3(.034f, .96f, 13.36f), wainscot, .8f);
                Box("Rear_Side_Dado_Cap", new Vector3(side * 12.933f, 1.27f, 23.2f), new Vector3(.07f, .04f, 13.36f), steel);
                Box("Rear_Tile_Dado", new Vector3(side * 8.75f, .76f, 29.971f), new Vector3(8.3f, .96f, .034f), wainscot, .8f);
                Box("Rear_Dado_Cap", new Vector3(side * 8.75f, 1.27f, 29.933f), new Vector3(8.3f, .04f, .07f), steel);
            }
        }

        private static void Fixtures()
        {
            var oldPanels = UnityEngine.Object.FindObjectsByType<MeshRenderer>().Where(r => r.sharedMaterial == fluorescent).ToArray();
            foreach (var panel in oldPanels)
            {
                var p = panel.transform.position;
                if (p.y > 6) { p.y = 7.31f; panel.transform.position = p; }
                var size = panel.bounds.size;
                Box("Fluorescent_Fixture_Housing", p + Vector3.up * .09f, new Vector3(size.x + .18f, .16f, size.z + .16f), steel);
            }
            foreach (float x in new[] { -9.3f, 9.3f })
            {
                Box("Waiting_Fluorescent_Housing", new Vector3(x, 7.40f, 10), new Vector3(1.78f, .16f, .81f), steel);
                Box("Waiting_Fluorescent_Lens", new Vector3(x, 7.31f, 10), new Vector3(1.6f, .08f, .65f), fluorescent);
                Pool("Waiting_Overhead_Pool", new Vector3(x, 7.15f, 10), 60, 12, 66);
            }
            foreach (var renderer in GameObject.Find("Accent_Lighting").GetComponentsInChildren<MeshRenderer>())
            {
                if (renderer.name == "Wall_Sconce_Diffuser") renderer.sharedMaterial = amber;
                else if (renderer.name == "Wall_Sconce_Housing") renderer.sharedMaterial = steel;
            }
        }

        private static void Lighting()
        {
            RenderSettings.skybox = null; RenderSettings.sun = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.28f, .34f, .40f);
            RenderSettings.ambientEquatorColor = new Color(.22f, .28f, .31f);
            RenderSettings.ambientGroundColor = new Color(.09f, .10f, .11f);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(.025f, .047f, .065f); RenderSettings.fogDensity = .018f;
            foreach (var light in UnityEngine.Object.FindObjectsByType<Light>())
            {
                string n = light.name;
                if (light.type == LightType.Directional) { light.intensity = .3f; light.color = Cool; continue; }
                if (n.StartsWith("Lobby_Fill_", StringComparison.Ordinal) || n.Contains("Reclaimed_Hall_Light") || n == "Reception_Light")
                {
                    var p = light.transform.position; p.y = 7.15f; light.transform.position = p;
                    ConfigurePool(light, 60, 12, 66);
                    light.shadows = n.StartsWith("Lobby_Fill_", StringComparison.Ordinal) && p.z < 7 ? LightShadows.Soft : LightShadows.None;
                }
                else if (n == "Reception_Front_Wash" || n == "Reception_Backdrop_Wash") { light.intensity = n == "Reception_Front_Wash" ? 2.5f : 1.8f; light.color = Cool; }
                else if (n == "Waiting_Wall_Light") { light.color = Warm; light.intensity = .9f; light.range = 4.5f; }
                else if (n == "Elevators_Light") ConfigurePool(light, 6.5f, 8.5f, 78);
            }
            foreach (float x in new[] { -7.5f, 7.5f }) foreach (float z in new[] { 6f, 17f, 26f })
            {
                var fill = new GameObject("Facility_Wall_Bounce").AddComponent<Light>(); fill.transform.SetParent(root, false);
                fill.transform.position = new Vector3(x, 3.2f, z); fill.type = LightType.Point;
                fill.color = new Color(.58f, .74f, .84f); fill.intensity = 7; fill.range = 10; fill.shadows = LightShadows.None;
            }
        }

        private static void Grade()
        {
            string path = Output + "/Lobby_Facility_Look.asset";
            if (!AssetDatabase.CopyAsset(Hall + "Hall_Corridor_Look.asset", path)) throw new InvalidOperationException("Could not copy facility grade.");
            var volume = new GameObject("Lobby_Facility_Grade").AddComponent<Volume>(); volume.transform.SetParent(root, false);
            volume.isGlobal = true; volume.priority = 10; volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            var camera = Camera.main; var data = camera.GetComponent<UniversalAdditionalCameraData>();
            if (data == null) data = camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true; data.volumeLayerMask |= 1; camera.allowHDR = true;
        }

        private static void Wear()
        {
            var source = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Map/Detail/M_Detail_LeakStain.mat");
            var wear = new Material(source) { name = "M_Lobby_Facility_Wall_Wear" };
            wear.SetColor("_BaseColor", new Color(.57f, .63f, .62f, .28f)); AssetDatabase.CreateAsset(wear, Output + "/" + wear.name + ".mat");
            foreach (var p in new[] { new Vector3(-12.99f, 2.0f, 21), new Vector3(-12.99f, 2.2f, 27), new Vector3(12.99f, 2.1f, 24) })
            {
                var quad = GameObject.CreatePrimitive(PrimitiveType.Quad); quad.name = "Facility_Wall_Wear"; quad.transform.SetParent(root, false);
                quad.transform.position = p; quad.transform.rotation = Quaternion.Euler(0, p.x < 0 ? -90 : 90, 0); quad.transform.localScale = new Vector3(.75f, 1.15f, 1);
                quad.GetComponent<MeshRenderer>().sharedMaterial = wear; UnityEngine.Object.DestroyImmediate(quad.GetComponent<Collider>());
            }
        }

        private static void Pool(string name, Vector3 position, float intensity, float range, float angle)
        {
            var light = new GameObject(name).AddComponent<Light>(); light.transform.SetParent(root, false); light.transform.position = position;
            ConfigurePool(light, intensity, range, angle); light.shadows = LightShadows.None;
        }
        private static void ConfigurePool(Light light, float intensity, float range, float angle)
        {
            light.type = LightType.Spot; light.transform.rotation = Quaternion.Euler(90, 0, 0); light.color = Cool;
            light.intensity = intensity; light.range = range; light.spotAngle = angle; light.innerSpotAngle = angle * .68f;
        }
        private static void Box(string name, Vector3 position, Vector3 size, Material material, float meters = 0)
        {
            var obj = GameObject.CreatePrimitive(PrimitiveType.Cube); obj.name = name; obj.transform.SetParent(root, false);
            obj.transform.position = position; obj.transform.localScale = size; obj.GetComponent<MeshRenderer>().sharedMaterial = material;
            UnityEngine.Object.DestroyImmediate(obj.GetComponent<Collider>());
            if (meters > 0) Tile(obj.GetComponent<MeshFilter>(), meters);
        }
        private static void Tile(MeshFilter filter, float meters)
        {
            if (filter == null || !filter.sharedMesh.isReadable) throw new InvalidOperationException("Expected readable architectural mesh.");
            var mesh = UnityEngine.Object.Instantiate(filter.sharedMesh); var vertices = mesh.vertices; var normals = mesh.normals; var uv = mesh.uv;
            for (int i = 0; i < uv.Length; i++)
            {
                var p = filter.transform.TransformPoint(vertices[i]) / meters; var n = filter.transform.TransformDirection(normals[i]);
                uv[i] = Mathf.Abs(n.y) > .5f ? new Vector2(p.x, p.z) : Mathf.Abs(n.x) > .5f ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y);
            }
            mesh.uv = uv; mesh.RecalculateTangents(); SaveMesh(filter, mesh);
        }
        private static void SaveMesh(MeshFilter filter, Mesh mesh)
        {
            mesh.name = filter.sharedMesh.name + "_Facility";
            AssetDatabase.CreateAsset(mesh, Output + "/Meshes/" + meshId++ + "_" + mesh.name + ".asset"); filter.sharedMesh = mesh;
        }
    }
}
