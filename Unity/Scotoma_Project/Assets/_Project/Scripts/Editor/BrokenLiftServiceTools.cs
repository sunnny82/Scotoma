using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Scotoma.EditorScripts
{
    public static class BrokenLiftServiceTools
    {
        private const string Output = "Assets/_Project/Materials/EntranceLobby/BrokenLift";
        private const string LadderPrefab = "Assets/_Project/Prefabs/IndustrialEscape/LadderRailingFloodLight/078_Ladder_low_Ladder_Railing_FLight_Mat_0_0.prefab";
        private static ExpansionGeometry build;
        private static Transform root;
        private static Material steel, plaster, ceiling;

        [MenuItem("Scotoma/Map/Build Broken Lift Rear Escape Ladder")]
        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != EntranceLobbyBuilder.ScenePath || scene.isDirty)
                throw new InvalidOperationException("Open the saved lobby in Edit mode.");
            if (GameObject.Find("Broken_Left_Lift_Service") != null) throw new InvalidOperationException("Rear service ladder already exists; preserve manual edits.");
            var route = GameObject.Find("Basement_Lift_And_Return").transform;
            ExpansionGeometry.Backup(scene, "BrokenLiftRearService");
            root = new GameObject("Broken_Left_Lift_Service").transform; root.SetParent(route, false);
            Undo.RegisterCreatedObjectUndo(root.gameObject, "Build rear escape ladder"); build = new ExpansionGeometry(root, Output);
            steel = BasementHubTools.PaintedSteel(); plaster = GameObject.Find("North_Outer_Wall").GetComponent<Renderer>().sharedMaterial;
            ceiling = GameObject.Find("Roof_5m").GetComponent<Renderer>().sharedMaterial;
            var floor = GameObject.Find("Electrical_Floor").GetComponent<Renderer>().sharedMaterial;
            var car = route.Find("Map_Lift_Car"); Undo.RecordObject(car, "Park failed elevator at lobby level"); car.position = new Vector3(-2.9f, -.35f, 19.3f);
            PreserveInactive(route.Find("Lift_Shaft_Back_Wall")); PreserveInactive(car.Find("Lift_Internal_Ladder"));
            PreserveInactive(route.Find("Ceiling_Return_Plenum/Lift_Upper_Service_Ladder"));

            build.Box("Abandoned_Lift_Pit_Walkway", new Vector3(-2.9f, -3.45f, 19.325f), new Vector3(2.5f, .3f, 2.85f), floor);
            build.Box("Rear_Service_Floor", new Vector3(-2.9f, -3.45f, 22.1f), new Vector3(3.1f, .3f, 2.7f), floor);
            build.Box("Rear_Service_Door_Left", new Vector3(-3.95f, -2.1f, 20.85f), new Vector3(.8f, 2.4f, .2f), plaster);
            build.Box("Rear_Service_Door_Right", new Vector3(-1.85f, -2.1f, 20.85f), new Vector3(.8f, 2.4f, .2f), plaster);
            build.Box("Rear_Service_Front_Header", new Vector3(-2.9f, 2.875f, 20.85f), new Vector3(2.9f, 7.55f, .2f), plaster);
            build.Box("Rear_Service_East_Wall", new Vector3(-1.45f, 1.675f, 22.1f), new Vector3(.2f, 9.95f, 2.7f), plaster);
            build.Box("Rear_Service_Back_Wall", new Vector3(-2.9f, 1.675f, 23.35f), new Vector3(2.7f, 9.95f, .2f), plaster);
            build.Box("Rear_Service_West_Lower", new Vector3(-4.35f, 1.025f, 22.1f), new Vector3(.2f, 8.65f, 2.7f), plaster);
            build.Box("Rear_Service_West_Header", new Vector3(-4.35f, 6.5f, 22.1f), new Vector3(.2f, .3f, 2.7f), plaster);
            build.Box("Rear_Service_West_Front", new Vector3(-4.35f, 5.85f, 20.975f), new Vector3(.2f, 1, .45f), plaster);
            build.Box("Rear_Service_West_Back", new Vector3(-4.35f, 5.85f, 23.325f), new Vector3(.2f, 1, .25f), plaster);
            build.Box("Rear_Service_Roof", new Vector3(-2.9f, 6.6f, 22.1f), new Vector3(2.7f, .1f, 2.7f), ceiling);
            build.Box("Rear_Ladder_Backplate", new Vector3(-3.4f, 1.025f, 22.65f), new Vector3(1.05f, 8.65f, .1f), steel);
            foreach (float y in new[] { -2.6f, -.1f, 2.4f, 4.9f })
                foreach (float x in new[] { -3.8f, -3f }) build.Box("Rear_Ladder_Standoff", new Vector3(x, y, 22.95f), new Vector3(.06f, .06f, .6f), steel);
            LadderRun(new Vector3(-3.4f, -3.25f, 22.38f), 8.6f, 5);
            var bottom = Point("Rear_Service_Ladder_Bottom", new Vector3(-3.4f, -3.28f, 22.2f));
            var top = Point("Rear_Service_Ladder_Top", new Vector3(-4.45f, 5.35f, 22.2f));

            // Shift the original east-facing duct mouth and elbow behind the elevator; extend its southern run.
            const float shift = 22.2f - 19.56528f;
            var elbow = route.Find("Return_Duct_90_Corner"); Undo.RecordObject(elbow, "Move duct inlet behind lift"); elbow.position += Vector3.forward * shift;
            var east = route.Cast<Transform>().First(t => t.name == "Return_Duct_Straight" && Mathf.Abs(t.forward.x) > .9f);
            Undo.RecordObject(east, "Move rear duct entrance"); east.position += Vector3.forward * shift;
            var threshold = route.Find("Lift_To_Duct_Threshold"); Undo.RecordObject(threshold, "Move duct threshold behind elevator"); threshold.position += Vector3.forward * shift;
            var prototype = route.Cast<Transform>().First(t => t.name == "Return_Duct_Straight" && Mathf.Abs(t.forward.z) > .9f);
            for (int i = 0; i < 2; i++)
            {
                var obj = UnityEngine.Object.Instantiate(prototype.gameObject, root); obj.name = "Rear_Duct_Extension"; Undo.RegisterCreatedObjectUndo(obj, "Extend ceiling duct");
                obj.transform.rotation = Quaternion.Euler(0, 180, 0); obj.transform.localScale = new Vector3(.8f, .8f, shift / 2 / 2.9444f);
                obj.transform.position = new Vector3(-7.6f, 5.35f, 17.2f + shift * (i + .5f) / 2);
            }
            foreach (string name in new[] { "Return_Corner_Reflection", "Return_Duct_Corner_Light", "Return_Fixture_7" })
            { var t = route.Find(name); if (t != null) { Undo.RecordObject(t, "Move rear duct detail"); t.position += Vector3.forward * shift; } }
            var casing = route.Find("Ceiling_Return_Plenum");
            foreach (var t in casing.Cast<Transform>().Where(t => t.name.StartsWith("Ceiling_Void_", StringComparison.Ordinal) || t.name.StartsWith("Ceiling_Lift_", StringComparison.Ordinal)).ToArray()) PreserveInactive(t);
            build.Box("Rear_Duct_West_Wall", new Vector3(-8.71f, 5.95f, 14.775f), new Vector3(.08f, 1.4f, 17.15f), ceiling);
            build.Box("Rear_Duct_East_Wall", new Vector3(-6.49f, 5.95f, 13.4f), new Vector3(.08f, 1.4f, 14.4f), ceiling);
            build.Box("Rear_Duct_South_Wall", new Vector3(-7.6f, 5.95f, 6.24f), new Vector3(2.3f, 1.4f, .08f), ceiling);
            build.Box("Rear_Duct_Rear_Front", new Vector3(-5.375f, 5.95f, 20.64f), new Vector3(2.15f, 1.4f, .08f), ceiling);
            build.Box("Rear_Duct_Rear_Back", new Vector3(-6.525f, 5.95f, 23.31f), new Vector3(4.45f, 1.4f, .08f), ceiling);
            build.Box("Rear_Duct_Long_Roof", new Vector3(-7.6f, 6.6f, 13.4f), new Vector3(2.3f, .1f, 14.4f), ceiling);
            build.Box("Rear_Duct_Rear_Roof", new Vector3(-6.525f, 6.6f, 21.975f), new Vector3(4.45f, .1f, 2.75f), ceiling);
            build.Light("Rear_Ladder_Lower_Light", new Vector3(-2.6f, -.8f, 22.6f), new Color(.64f, .72f, .65f), 1.3f, 4.8f, false);
            build.Light("Rear_Ladder_Upper_Light", new Vector3(-2.6f, 5.9f, 22.6f), new Color(.68f, .72f, .61f), .8f, 4.5f, false);
            var ductLight = new GameObject("Rear_Duct_Extension_Light").AddComponent<Light>(); ductLight.transform.SetParent(root, false); ductLight.transform.position = new Vector3(-7.6f, 6.15f, 18.5f); ductLight.type = LightType.Point; ductLight.range = 2.8f; ductLight.intensity = .12f; ductLight.color = new Color(.6f, .72f, .72f); ductLight.shadows = LightShadows.None;
            build.Reflection("Rear_Service_Reflection", new Vector3(-2.9f, 1.3f, 22.1f), new Vector3(2.7f, 9.3f, 2.5f));
            var fault = DamageLeftLift();
            var traversal = GameObject.Find("Lobby_Explorer").GetComponent<Scotoma.Player.BasementMapTraversal>(); Undo.RecordObject(traversal, "Use rear ladder instead of lift ride"); traversal.ConfigureRearServiceRoute(bottom, top, fault);
            Physics.SyncTransforms(); AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        }

        private static void PreserveInactive(Transform t) { if (t == null) return; Undo.RecordObject(t.gameObject, "Preserve superseded lift geometry"); t.gameObject.SetActive(false); }
        private static Transform Point(string name, Vector3 p) { var t = new GameObject(name).transform; t.SetParent(root, false); t.position = p; return t; }
        private static void LadderRun(Vector3 bottom, float height, int count)
        {
            var holder = new GameObject("Rear_Service_Escape_Ladder").transform; holder.SetParent(root, false);
            for (int i = 0; i < count; i++)
            {
                var obj = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(LadderPrefab), holder);
                Undo.RegisterCreatedObjectUndo(obj, "Add rear ladder section"); obj.transform.rotation = Quaternion.Euler(0, 180, 0);
                obj.transform.localScale *= height / count / ExpansionGeometry.BoundsOf(obj).size.y;
                ExpansionGeometry.Place(obj, bottom + Vector3.up * (height * i / count));
            }
        }
        private static Material Plain(string name, Color color, float metallic)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name }; m.SetColor("_BaseColor", color); m.SetFloat("_Metallic", metallic); m.SetFloat("_Smoothness", .2f); ExpansionGeometry.Validate(m); AssetDatabase.CreateAsset(m, Output + "/" + name + ".mat"); return m;
        }
        private static Scotoma.Utils.BrokenLiftFaultEffect DamageLeftLift()
        {
            var lift = GameObject.Find("Elevator_Exterior_-2.9");
            var left = lift.GetComponentsInChildren<MeshRenderer>().First(r => r.name == "LeftOutsideDoor_0").transform;
            var right = lift.GetComponentsInChildren<MeshRenderer>().First(r => r.name == "RightOutsideDoor_0").transform;
            Undo.RecordObject(left, "Jam broken elevator door"); left.position += new Vector3(-.065f, -.055f, -.035f); left.rotation = Quaternion.Euler(0, -2.5f, 1.8f) * left.rotation;
            Undo.RecordObject(right, "Misalign right elevator leaf"); right.position += new Vector3(.025f, -.015f, -.025f); right.rotation = Quaternion.Euler(0, 1.1f, -.6f) * right.rotation;
            var metal = Plain("M_Fault_Aged_Metal", new Color(.20f, .24f, .21f), .35f);
            var black = Plain("M_Fault_Cavity", new Color(.014f, .021f, .018f), .05f);
            var red = Plain("M_Fault_Wire_Red", new Color(.3f, .075f, .035f), .05f);
            var caseRoot = new GameObject("Broken_Lift_Junction").transform; caseRoot.SetParent(root, false);
            var box = new ExpansionGeometry(caseRoot, Output);
            box.Box("Fault_Box_Back", new Vector3(-4.16f, 1.10f, 17.55f), new Vector3(.28f, .38f, .04f), metal, false);
            box.Box("Fault_Box_Interior", new Vector3(-4.16f, 1.10f, 17.515f), new Vector3(.22f, .3f, .018f), black, false);
            foreach (float x in new[] { -4.2875f, -4.0325f }) box.Box("Fault_Box_Side", new Vector3(x, 1.1f, 17.49f), new Vector3(.025f, .38f, .08f), metal, false);
            foreach (float y in new[] { .9225f, 1.2775f }) box.Box("Fault_Box_Edge", new Vector3(-4.16f, y, 17.49f), new Vector3(.23f, .025f, .08f), metal, false);
            var cover = box.Box("Fault_Hanging_Cover", new Vector3(-4.13f, .80f, 17.43f), new Vector3(.27f, .32f, .018f), metal, false); cover.transform.rotation = Quaternion.Euler(13, -12, 18);
            for (int i = 0; i < 3; i++)
            {
                var wire = new GameObject("Exposed_Lift_Wire").AddComponent<LineRenderer>(); wire.transform.SetParent(caseRoot, false); wire.sharedMaterial = i == 0 ? red : black; wire.useWorldSpace = true; wire.positionCount = 4; wire.widthMultiplier = .007f;
                float x = -4.23f + i * .065f; wire.SetPositions(new[] { new Vector3(x, 1.23f, 17.49f), new Vector3(x + .03f, 1.12f, 17.44f), new Vector3(x - .02f, 1.01f, 17.43f), new Vector3(x + .015f, .96f, 17.47f) });
            }
            for (int i = 0; i < 3; i++) { var shard = box.Box("Lift_Trim_Debris", new Vector3(-3.9f + i * .16f, .018f, 17.05f + i * .04f), new Vector3(.14f, .009f, .045f), metal, false); shard.transform.rotation = Quaternion.Euler(2, 17 + i * 43, 2); }
            var scorch = box.Box("Fault_Soot_Patch", new Vector3(-4.16f, 1.1f, 17.59f), new Vector3(.36f, .45f, .012f), black, false);
            var effectObj = new GameObject("Left_Lift_Electrical_Fault"); effectObj.transform.SetParent(caseRoot, false); effectObj.transform.position = new Vector3(-4.16f, 1.1f, 17.42f);
            var template = new GameObject("Lift_Sparks_Template").AddComponent<ParticleSystem>(); template.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); template.transform.SetParent(effectObj.transform, false); template.transform.rotation = Quaternion.Euler(-18, 180, 0);
            var main = template.main; main.loop = false; main.playOnAwake = false; main.duration = .6f; main.startLifetime = new ParticleSystem.MinMaxCurve(.25f, .55f); main.startSpeed = new ParticleSystem.MinMaxCurve(1.3f, 3.2f); main.startSize = new ParticleSystem.MinMaxCurve(.012f, .028f); main.startColor = new Color(1, .64f, .22f); main.gravityModifier = 1; main.maxParticles = 24; main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = template.emission; emission.enabled = false; var shape = template.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 22; shape.radius = .018f;
            var size = template.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, 0));
            var particles = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = "M_Lift_Sparks" };
            particles.SetFloat("_Surface", 1); particles.SetFloat("_Blend", 2); particles.SetFloat("_SrcBlend", (float)BlendMode.One); particles.SetFloat("_DstBlend", (float)BlendMode.One); particles.SetFloat("_ZWrite", 0); particles.SetFloat("_Cull", 0); particles.SetColor("_BaseColor", new Color(1, .7f, .3f)); particles.SetOverrideTag("RenderType", "Transparent"); particles.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); particles.renderQueue = 3000; AssetDatabase.CreateAsset(particles, Output + "/M_Lift_Sparks.mat");
            var renderer = template.GetComponent<ParticleSystemRenderer>(); renderer.sharedMaterial = particles; renderer.renderMode = ParticleSystemRenderMode.Stretch; renderer.lengthScale = .22f; renderer.velocityScale = .05f; renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
            template.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); template.gameObject.SetActive(false);
            var light = new GameObject("Lift_Fault_Flash").AddComponent<Light>(); light.transform.SetParent(effectObj.transform, false); light.type = LightType.Point; light.color = new Color(1, .65f, .25f); light.intensity = 1.2f; light.range = 1.5f; light.shadows = LightShadows.None; light.enabled = false;
            var effect = Undo.AddComponent<Scotoma.Utils.BrokenLiftFaultEffect>(effectObj); effect.Configure(template, light);
            foreach (var t in caseRoot.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
            MoveFaultToVisibleJamb(caseRoot, lift);
            return effect;
        }

        private static void MoveFaultToVisibleJamb(Transform caseRoot, GameObject lift)
        {
            // The left pier hides the old position; the right call-button housing is visible from the lobby.
            if (caseRoot.Find("Fault_Box_Back").position.x < -3)
                foreach (Transform t in caseRoot)
                {
                    var wire = t.GetComponent<LineRenderer>();
                    if (wire != null) for (int i = 0; i < wire.positionCount; i++) wire.SetPosition(i, wire.GetPosition(i) + Vector3.right * 2.62f);
                    else if (t.name != "Lift_Trim_Debris") t.position += Vector3.right * 2.62f;
                }
            foreach (var renderer in lift.GetComponentsInChildren<MeshRenderer>().Where(r => r.name.StartsWith("ElevatorCallingButtons", StringComparison.Ordinal)))
            { Undo.RecordObject(renderer, "Expose broken call-button wiring"); renderer.enabled = false; }
        }

        public static void SeparateRearPortalSurface()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != EntranceLobbyBuilder.ScenePath || scene.isDirty) throw new InvalidOperationException("Saved Edit lobby required.");
            var filter = GameObject.Find("Rear_Service_West_Lower").GetComponent<MeshFilter>();
            if (filter.sharedMesh.name.EndsWith("_PortalSeparated", StringComparison.Ordinal)) return;
            ExpansionGeometry.Backup(scene, "RearPortalSurface");
            var mesh = UnityEngine.Object.Instantiate(filter.sharedMesh);
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            // Only recess the upward render face under the duct; preserve its supporting collider.
            for (int i = 0; i < vertices.Length; i++)
            {
                var normal = filter.transform.localToWorldMatrix.inverse.transpose.MultiplyVector(normals[i]).normalized;
                if (normal.y < .999f) continue;
                var point = filter.transform.TransformPoint(vertices[i]); point.y -= .006f;
                vertices[i] = filter.transform.InverseTransformPoint(point);
            }
            mesh.vertices = vertices; mesh.RecalculateBounds(); mesh.RecalculateTangents();
            Undo.RecordObject(filter, "Separate rear portal render surface");
            new ExpansionGeometry(GameObject.Find("Broken_Left_Lift_Service").transform, Output).SaveMesh(filter, mesh, "Rear_Service_West_Lower_PortalSeparated");
            AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        }

        public static void FinishWalkwayAndFaultVisibility()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != EntranceLobbyBuilder.ScenePath || scene.isDirty) throw new InvalidOperationException("Saved Edit lobby required.");
            ExpansionGeometry.Backup(scene, "BrokenLiftWalkway");
            var holder = GameObject.Find("Broken_Left_Lift_Service").transform;
            if (GameObject.Find("Abandoned_Lift_Pit_Walkway") == null)
            {
                var geometry = new ExpansionGeometry(holder, Output);
                geometry.Box("Abandoned_Lift_Pit_Walkway", new Vector3(-2.9f, -3.45f, 19.325f), new Vector3(2.5f, .3f, 2.85f), GameObject.Find("Electrical_Floor").GetComponent<Renderer>().sharedMaterial);
            }
            MoveFaultToVisibleJamb(holder.Find("Broken_Lift_Junction"), GameObject.Find("Elevator_Exterior_-2.9"));
            Physics.SyncTransforms(); AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        }
    }
}
