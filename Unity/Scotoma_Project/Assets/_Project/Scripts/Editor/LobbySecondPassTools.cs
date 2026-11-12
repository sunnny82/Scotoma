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
    /// <summary>Second environmental pass. Authoring only: no runtime behaviour or puzzle state.</summary>
    public static class LobbySecondPassTools
    {
        private const string RootName = "Lobby_Second_Pass";
        private const string Output = "Assets/_Project/Materials/EntranceLobby/SecondPass";
        private static Material metal, dark, cladding, ceiling, paper, diffuser;
        private static Transform root;

        [MenuItem("Scotoma/Map/Apply Lobby Second Pass")]
        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != EntranceLobbyBuilder.ScenePath || scene.isDirty)
                throw new InvalidOperationException("Open the saved lobby in Edit mode.");
            if (GameObject.Find("Lobby_Decor") == null || GameObject.Find(RootName) != null)
                throw new InvalidOperationException("The first pass must exist and the second pass must not already exist.");
            LobbyAssetMaterials.Folder(Output + "/Meshes");
            metal = LobbyAssetMaterials.Get("Metal");
            dark = LobbyAssetMaterials.Get("DarkPaint");
            paper = LobbyAssetMaterials.Get("Paper");
            cladding = Variant("Satin_Stone", LobbyAssetMaterials.Get("Marble"), new Color(.39f, .43f, .40f));
            cladding.SetFloat("_Smoothness", .28f); Save(cladding);
            ceiling = Variant("Acoustic_Panel", LobbyAssetMaterials.Get("Plaster"), new Color(.61f, .65f, .61f));
            ceiling.SetFloat("_BumpScale", .18f); ceiling.SetFloat("_Smoothness", .12f); Save(ceiling);
            diffuser = Variant("Frosted_Light", paper, new Color(.73f, .69f, .56f));
            diffuser.EnableKeyword("_EMISSION"); diffuser.SetColor("_EmissionColor", new Color(.73f, .64f, .43f) * .55f); Save(diffuser);
            root = new GameObject(RootName).transform;
            Architecture();
            Reception();
            ElevatorsAndDoors();
            UseTraces();
            LightingAndDust();
            // These groups contain only static trim without colliders. Combine per material to limit draw overhead.
            foreach (string name in new[] { "Architectural_Finish", "Ceiling_Panels", "Reception_Fittings", "Door_And_Elevator_Trim" })
                Combine(root.Find(name));
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save lobby second pass.");
            LobbyDecorationTools.BakeReflection();
            Selection.activeGameObject = GameObject.Find("Lobby_Explorer");
            Debug.Log("SCOTOMA: lobby second pass saved: architectural finish, desk fittings, restrained wear, two dust emitters, three accent lights.");
        }

        private static void Architecture()
        {
            var group = Group("Architectural_Finish");
            foreach (float side in new[] { -1f, 1f })
            {
                foreach (float z in new[] { 3f, 6f, 9f, 12f, 15f })
                {
                    Box("Wall_Lower_Panel", group, new Vector3(side * 17.971f, .76f, z), new Vector3(.034f, .96f, 2.96f), cladding);
                    Box("Wall_Panel_Joint", group, new Vector3(side * 17.945f, .76f, z + 1.48f), new Vector3(.012f, .96f, .018f), dark);
                }
                Box("Wall_Chair_Rail", group, new Vector3(side * 17.933f, 1.27f, 9), new Vector3(.07f, .04f, 14.96f), metal);
                Box("Wall_Upper_Rail", group, new Vector3(side * 17.956f, 3.31f, 9), new Vector3(.06f, .075f, 14.96f), dark);
            }
            foreach (float x in new[] { -9f, 9f }) foreach (float z in new[] { 10f, 22f })
            {
                foreach (float side in new[] { -1f, 1f })
                {
                    Box("Column_Cladding_Front", group, new Vector3(x, .74f, z + side * .466f), new Vector3(.95f, .96f, .024f), cladding);
                    Box("Column_Cladding_Side", group, new Vector3(x + side * .466f, .74f, z), new Vector3(.024f, .96f, .9f), cladding);
                }
                Box("Column_Cladding_Cap", group, new Vector3(x, 1.26f, z), new Vector3(.98f, .032f, .98f), metal);
            }
            var panels = Group("Ceiling_Panels");
            foreach (float x in new[] { -6f, 0f, 6f }) foreach (float z in new[] { 4f, 7f, 13f, 16f, 19f, 25f, 28f })
            {
                Box("Acoustic_Ceiling_Panel", panels, new Vector3(x, 7.47f, z), new Vector3(4.8f, .035f, 2.4f), ceiling);
                foreach (float side in new[] { -1f, 1f })
                {
                    Box("Ceiling_Reveal_Long", panels, new Vector3(x + side * 2.42f, 7.452f, z), new Vector3(.035f, .025f, 2.47f), dark);
                    Box("Ceiling_Reveal_Short", panels, new Vector3(x, 7.452f, z + side * 1.22f), new Vector3(4.8f, .025f, .035f), dark);
                }
            }
        }

        private static void Reception()
        {
            var group = Group("Reception_Fittings");
            foreach (float x in new[] { -3.2f, 3.2f })
            {
                Box("Keyboard_Base", group, new Vector3(x, 1.128f, 14.35f), new Vector3(.43f, .023f, .16f), dark);
                for (int row = 0; row < 3; row++) for (int col = 0; col < 9; col++)
                    Box("Keyboard_Key", group, new Vector3(x - .175f + col * .044f, 1.145f, 14.3f + row * .048f), new Vector3(.033f, .01f, .034f), ceiling);
                Box("Mouse_Mat", group, new Vector3(x + .42f, 1.119f, 14.35f), new Vector3(.22f, .009f, .22f), dark);
                var mouse = Box("Mouse", group, new Vector3(x + .42f, 1.143f, 14.35f), new Vector3(.06f, .04f, .1f), metal);
                mouse.transform.rotation = Quaternion.Euler(0, 7, 0);
            }
            foreach (float y in new[] { 1.13f, 1.23f })
            {
                Box("Document_Tray_Base", group, new Vector3(-4.25f, y, 15.3f), new Vector3(.32f, .012f, .38f), metal);
                foreach (float side in new[] { -1f, 1f })
                    Box("Document_Tray_Side", group, new Vector3(-4.25f + side * .155f, y + .03f, 15.3f), new Vector3(.012f, .05f, .38f), dark);
                Box("Document_Tray_Back", group, new Vector3(-4.25f, y + .03f, 15.485f), new Vector3(.3f, .05f, .012f), dark);
            }
            foreach (float x in new[] { -3.7f, 3.7f })
            {
                Box("Back_Counter_Cabinet", group, new Vector3(x, .39f, 17.1f), new Vector3(.9f, .78f, .48f), dark);
                for (int drawer = 0; drawer < 3; drawer++)
                {
                    Box("Drawer_Front", group, new Vector3(x, .14f + drawer * .25f, 16.847f), new Vector3(.85f, .22f, .025f), cladding);
                    Box("Drawer_Handle", group, new Vector3(x, .17f + drawer * .25f, 16.82f), new Vector3(.18f, .025f, .025f), metal);
                }
            }
            // Cabinet bodies are deliberately given simple collision; handles and trim are visual only.
            foreach (float x in new[] { -3.7f, 3.7f })
            {
                var collision = new GameObject("Back_Counter_Cabinet_Collision"); collision.transform.SetParent(root, false);
                collision.transform.position = new Vector3(x, .39f, 17.1f);
                collision.AddComponent<BoxCollider>().size = new Vector3(.9f, .78f, .48f);
            }
            var papers = Group("Additional_Documents");
            Document(papers, new Vector3(-4.25f, 1.145f, 15.3f), 4);
            Document(papers, new Vector3(-4.25f, 1.245f, 15.3f), -6);
            Document(papers, new Vector3(2.05f, 1.122f, 15.35f), 17);
            Document(papers, new Vector3(-14.5f, .775f, 28.3f), -11);
        }

        private static void ElevatorsAndDoors()
        {
            var group = Group("Door_And_Elevator_Trim");
            foreach (float x in new[] { -4f, 0f, 4f })
            {
                Box("Lift_Stone_Surround", group, new Vector3(x, 1.7f, 29.925f), new Vector3(2.8f, 3.4f, .05f), cladding);
                Box("Lift_Threshold", group, new Vector3(x, .013f, 29.45f), new Vector3(2.18f, .026f, .24f), metal);
                foreach (float z in new[] { 29.37f, 29.42f, 29.47f, 29.52f })
                    Box("Lift_Threshold_Groove", group, new Vector3(x, .028f, z), new Vector3(2.15f, .004f, .01f), dark);
                foreach (float side in new[] { -1f, 1f })
                    Box("Lift_Surround_Reveal", group, new Vector3(x + side * 1.425f, 1.7f, 29.91f), new Vector3(.025f, 3.4f, .025f), dark);
            }
            foreach (var d in new[] { new Vector4(-10,20,1.8f,2.6f), new Vector4(-10,26,1.8f,2.6f), new Vector4(10,26.5f,2.4f,2.8f) })
            {
                foreach (float side in new[] { -1f, 1f })
                    Box("Open_Door_Jamb", group, new Vector3(d.x, d.w * .5f, d.y + side * (d.z * .5f + .055f)), new Vector3(.32f, d.w, .1f), metal);
                Box("Open_Door_Header", group, new Vector3(d.x, d.w + .07f, d.y), new Vector3(.32f, .1f, d.z + .21f), metal);
            }
            foreach (float side in new[] { -1f, 1f })
            {
                Box("Entrance_Door_Push_Bar", group, new Vector3(side * 1.5f, 1.05f, .17f), new Vector3(2.3f, .055f, .055f), metal);
                Box("Entrance_Door_Kickplate", group, new Vector3(side * 1.5f, .18f, .063f), new Vector3(2.72f, .25f, .02f), metal);
            }
        }

        private static void UseTraces()
        {
            var group = Group("Restrained_Use_Traces");
            var leak = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Map/Detail/M_Detail_LeakStain.mat");
            var wallWear = Variant("Light_Wall_Wear", leak, new Color(.62f, .64f, .56f, .16f));
            var floorWear = Variant("Light_Floor_Wear", leak, new Color(.38f, .40f, .34f, .13f));
            foreach (var p in new[] { new Vector3(-17.993f, 1.85f, 5), new Vector3(-17.993f, 1.7f, 14.5f), new Vector3(17.993f,1.8f,11) })
                Quad("Wall_Wear", group, p, Quaternion.Euler(0,p.x < 0 ? -90 : 90,0), new Vector2(.7f,.9f), wallWear);
            foreach (var p in new[] { new Vector3(-15.1f,.012f,4.05f), new Vector3(15.1f,.012f,4.05f), new Vector3(-15.9f,.012f,14.8f), new Vector3(16.8f,.012f,27.5f) })
                Quad("Floor_Wear", group, p, Quaternion.Euler(90,0,p.x * 9), new Vector2(.8f,.6f), floorWear);
            Document(group, new Vector3(-16,.018f,13.7f), -25);
            Document(group, new Vector3(15.7f,.018f,14.9f), 32);
            Document(group, new Vector3(16.8f,.018f,28.8f), 11);
            const string litter = "Assets/ThirdParty/AssetsFactory/FreeStreetLitterSampler/fbx/";
            Prop(litter + "SM_PL_Takeout_CoffeeCup_dirty.fbx", "Left_Table_Cup", group, new Vector3(-14.17f,.44f,7), .12f, 15, false);
            Prop(litter + "SM_PL_Takeout_CoffeeCup_clean.fbx", "Right_Table_Cup", group, new Vector3(14.17f,.44f,13), .12f, -18, false);
            Prop(litter + "SM_PL_Paper_BallMedium_crushed.fbx", "Paper_Ball", group, new Vector3(15.3f,.005f,4.5f), .085f, 37, true);
            Prop(litter + "SM_PL_Bottles_Water500_crushed.fbx", "Discarded_Bottle", group, new Vector3(-15.6f,.005f,4.3f), .23f, 27, true);
        }

        private static void LightingAndDust()
        {
            var group = Group("Accent_Lighting");
            foreach (var light in GameObject.Find("10_Blockout_Lighting").GetComponentsInChildren<Light>())
            {
                if (light.name.StartsWith("Lobby_Fill", StringComparison.Ordinal))
                    light.intensity = light.transform.position.z > 23 ? 2.15f : light.transform.position.z > 10 ? 3.05f : 3.5f;
                if (light.name == "Security_Light") { light.intensity = 1.05f; light.color = new Color(.65f,.76f,.77f); }
            }
            var key = new GameObject("Reception_Front_Wash").AddComponent<Light>();
            key.transform.SetParent(group, false); key.transform.position = new Vector3(0,6.69f,9.94f);
            key.type = LightType.Spot; key.intensity = 10; key.range = 12; key.spotAngle = 70;
            key.color = new Color(.96f,.82f,.66f); key.shadows = LightShadows.None;
            key.transform.LookAt(new Vector3(0,.7f,14));
            Box("Reception_Spot_Housing", group, new Vector3(0,6.81f,9.94f), new Vector3(.28f,.1f,.3f), dark);
            Box("Reception_Spot_Lens", group, new Vector3(0,6.75f,9.94f), new Vector3(.18f,.018f,.2f), diffuser);
            foreach (float side in new[] { -1f,1f })
            {
                Box("Wall_Sconce_Housing", group, new Vector3(side*17.85f,2.6f,10), new Vector3(.22f,.5f,.2f), dark);
                Box("Wall_Sconce_Diffuser", group, new Vector3(side*17.725f,2.6f,10), new Vector3(.025f,.38f,.14f), diffuser);
                var fill = new GameObject("Waiting_Wall_Light").AddComponent<Light>();
                fill.transform.SetParent(group,false); fill.transform.position = new Vector3(side*17.35f,2.55f,10);
                fill.type=LightType.Point; fill.range=5; fill.intensity=.24f; fill.color=new Color(.90f,.84f,.70f); fill.shadows=LightShadows.None;
            }
            Dust(group, new Vector3(-5.5f,2.1f,4.8f), 17);
            Dust(group, new Vector3(3.3f,2.3f,13), 31);
        }

        private static void Dust(Transform parent, Vector3 position, uint seed)
        {
            var particles=new GameObject("Soft_Ambient_Dust").AddComponent<ParticleSystem>();
            particles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            particles.transform.SetParent(parent,false); particles.transform.position=position;
            particles.useAutoRandomSeed=false; particles.randomSeed=seed;
            var main=particles.main; main.loop=true; main.duration=16; main.prewarm=true;
            main.startLifetime=new ParticleSystem.MinMaxCurve(10,16); main.startSpeed=new ParticleSystem.MinMaxCurve(.005f,.025f);
            main.startSize=new ParticleSystem.MinMaxCurve(.012f,.026f); main.maxParticles=16;
            main.startColor=new Color(.64f,.66f,.58f,.15f); main.simulationSpace=ParticleSystemSimulationSpace.World;
            var emission=particles.emission; emission.rateOverTime=.65f;
            var shape=particles.shape; shape.shapeType=ParticleSystemShapeType.Box; shape.scale=new Vector3(4,2.5f,4);
            var velocity=particles.velocityOverLifetime; velocity.enabled=true; velocity.y=-.015f;
            var color=particles.colorOverLifetime; color.enabled=true;
            var gradient=new Gradient(); gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,.2f),new GradientAlphaKey(1,.7f),new GradientAlphaKey(0,1)});
            color.color=gradient;
            var renderer=particles.GetComponent<ParticleSystemRenderer>(); renderer.sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Map/Detail/M_Detail_Dust_Mote.mat");
            renderer.renderMode=ParticleSystemRenderMode.Billboard; renderer.shadowCastingMode=ShadowCastingMode.Off; renderer.receiveShadows=false;
            renderer.maxParticleSize=.01f;
            particles.Play();
        }

        private static void Prop(string path,string name,Transform parent,Vector3 position,float dimension,float yaw,bool longest)
        {
            var source=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if(source==null)throw new InvalidOperationException("Missing local prop: "+path);
            var wrapper=new GameObject(name); wrapper.transform.SetParent(parent,false);
            PrefabUtility.InstantiatePrefab(source,wrapper.transform);
            Bounds B(){var rs=wrapper.GetComponentsInChildren<Renderer>();var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);return b;}
            var bounds=B();float size=longest?Mathf.Max(bounds.size.x,bounds.size.y,bounds.size.z):bounds.size.y;
            wrapper.transform.localScale=Vector3.one*(dimension/size);wrapper.transform.rotation=Quaternion.Euler(0,yaw,0);
            bounds=B();wrapper.transform.position+=position-new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
            foreach(var renderer in wrapper.GetComponentsInChildren<MeshRenderer>())renderer.shadowCastingMode=ShadowCastingMode.Off;
        }

        private static void Document(Transform parent,Vector3 position,float yaw)
        {
            Quad("Loose_Document",parent,position,Quaternion.Euler(90,0,yaw),new Vector2(.21f,.297f),AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Map/Detail/M_Detail_Document.mat"));
        }

        private static void Quad(string name,Transform parent,Vector3 position,Quaternion rotation,Vector2 size,Material material)
        {
            var obj=GameObject.CreatePrimitive(PrimitiveType.Quad);obj.name=name;obj.transform.SetParent(parent,false);
            obj.transform.position=position;obj.transform.rotation=rotation;obj.transform.localScale=new Vector3(size.x,size.y,1);
            var renderer=obj.GetComponent<MeshRenderer>();renderer.sharedMaterial=material;renderer.shadowCastingMode=ShadowCastingMode.Off;
            UnityEngine.Object.DestroyImmediate(obj.GetComponent<Collider>());
        }

        private static Transform Group(string name){var group=new GameObject(name).transform;group.SetParent(root,false);return group;}

        private static GameObject Box(string name,Transform parent,Vector3 position,Vector3 size,Material material)
        {
            var obj=GameObject.CreatePrimitive(PrimitiveType.Cube);obj.name=name;obj.transform.SetParent(parent,false);
            obj.transform.position=position;obj.transform.localScale=size;obj.GetComponent<MeshRenderer>().sharedMaterial=material;
            UnityEngine.Object.DestroyImmediate(obj.GetComponent<Collider>());return obj;
        }

        private static Material Variant(string name,Material source,Color tint)
        {
            if(source==null)throw new InvalidOperationException("Missing source material: "+name);
            string path=Output+"/M_Lobby2_"+name+".mat";
            var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(material!=null)return material;
            material=new Material(source){name="M_Lobby2_"+name};material.SetColor("_BaseColor",tint);AssetDatabase.CreateAsset(material,path);return material;
        }

        private static void Save(Material material){EditorUtility.SetDirty(material);AssetDatabase.SaveAssetIfDirty(material);}

        private static void Combine(Transform group)
        {
            var filters=group.GetComponentsInChildren<MeshFilter>();
            foreach(var materialGroup in filters.GroupBy(f=>f.GetComponent<MeshRenderer>().sharedMaterial))
            {
                var combine=materialGroup.Select(f=>new CombineInstance{mesh=f.sharedMesh,transform=f.transform.localToWorldMatrix}).ToArray();
                var mesh=new Mesh{name="Lobby2_"+group.name+"_"+materialGroup.Key.name};
                mesh.CombineMeshes(combine,true,true);mesh.RecalculateBounds();
                // World-space UVs keep the stone and metal grain consistent across differently sized trim.
                if(materialGroup.Key.HasProperty("_BaseMap") && materialGroup.Key.GetTexture("_BaseMap")!=null)
                {
                    float meters=materialGroup.Key==metal?.7f:materialGroup.Key==ceiling?2:1.5f;
                    var vertices=mesh.vertices;var normals=mesh.normals;var uv=mesh.uv;
                    for(int i=0;i<vertices.Length;i++)
                    {
                        var p=vertices[i]/meters;var n=normals[i];
                        uv[i]=Mathf.Abs(n.y)>.5f?new Vector2(p.x,p.z):Mathf.Abs(n.x)>.5f?new Vector2(p.z,p.y):new Vector2(p.x,p.y);
                    }
                    mesh.uv=uv;mesh.RecalculateTangents();
                }
                string path=Output+"/Meshes/"+mesh.name+".asset";
                if(AssetDatabase.LoadAssetAtPath<Mesh>(path)!=null)throw new InvalidOperationException("Existing combined mesh: "+path);
                AssetDatabase.CreateAsset(mesh,path);
                var obj=new GameObject(mesh.name);obj.transform.SetParent(group,false);obj.AddComponent<MeshFilter>().sharedMesh=mesh;
                obj.AddComponent<MeshRenderer>().sharedMaterial=materialGroup.Key;
            }
            foreach(var filter in filters)UnityEngine.Object.DestroyImmediate(filter.gameObject);
        }
    }
}
