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
    /// <summary>Finishes the lobby's three side spaces using existing sources and project-owned geometry.</summary>
    public static class LobbySideRoomsTools
    {
        private const string Output = "Assets/_Project/Materials/EntranceLobby/SideRooms";
        private const string RootName = "Lobby_Side_Rooms_Finish";
        private static Material ceramic, metal, dark, partition, tile, mirror, paper, screen, diffuser;
        private static Transform root;
        private static readonly List<ReflectionProbe> Probes = new List<ReflectionProbe>();

        [MenuItem("Scotoma/Map/Finish Lobby Side Rooms")]
        public static void Finish()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != EntranceLobbyBuilder.ScenePath || scene.isDirty)
                throw new InvalidOperationException("Open the saved lobby in Edit mode.");
            if (GameObject.Find("Lobby_Second_Pass") == null || GameObject.Find(RootName) != null)
                throw new InvalidOperationException("Second pass required; existing side-room work is never overwritten.");
            if (GameObject.Find("Lobby_Floor") == null || Mathf.Abs(GameObject.Find("Lobby_Floor").transform.localScale.x - 36.6f) > .01f)
                throw new InvalidOperationException("This generator targets the original 36m layout; do not rebuild interior rooms in the open hall.");
            LobbyAssetMaterials.Folder(Output + "/Meshes");
            ceramic = Material("Ceramic", new Color(.72f,.75f,.70f), .68f);
            partition = Material("Stall_Paint", new Color(.27f,.34f,.30f), .2f);
            metal = LobbyAssetMaterials.Get("Metal"); dark = LobbyAssetMaterials.Get("DarkPaint"); paper = LobbyAssetMaterials.Get("Paper");
            screen = Material("Standby_Screen",new Color(.035f,.065f,.06f),.3f);
            mirror = Material("Mirror",new Color(.62f,.66f,.65f),.94f); mirror.SetFloat("_Metallic",1); Save(mirror);
            diffuser = Material("Diffuser",new Color(.58f,.66f,.61f),.15f);
            diffuser.EnableKeyword("_EMISSION"); diffuser.SetColor("_EmissionColor",new Color(.32f,.39f,.34f)); Save(diffuser);
            tile = Material("Restroom_Tile",new Color(.73f,.76f,.72f),.24f); CreateTileTexture();
            root = new GameObject(RootName).transform; Probes.Clear();
            TrimPublicInlay();
            Management(); Restroom(); Security();
            foreach(string name in new[]{"Management_Geometry","Restroom_Geometry","Security_Geometry"}) Combine(root.Find(name));
            LobbyWorldTextBaker.Bake();
            foreach(var probe in Probes) Bake(probe);
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            LobbyDecorationTools.BakeReflection();
            Selection.activeGameObject=GameObject.Find("Lobby_Explorer");
            Debug.Log("SCOTOMA: lobby side rooms finished: administration office, two-stall restroom and security/service passage.");
        }

        private static void Management()
        {
            var geo=Group("Management_Geometry"); var props=Group("Management_Props");
            var chair=GameObject.Find("Management_Chair");chair.transform.rotation=Quaternion.identity;
            var chairBounds=BoundsOf(chair);chair.transform.position+=new Vector3(-15.25f,0,26.8f)-new Vector3(chairBounds.center.x,chairBounds.min.y,chairBounds.center.z);
            Workstation(geo,new Vector3(-14.5f,.76f,28.3f),true);
            Box("Filing_Cabinet",geo,new Vector3(-17.2f,.83f,25),new Vector3(1.05f,1.66f,.62f),partition,true);
            for(int row=0;row<4;row++)
            {
                Box("File_Drawer",geo,new Vector3(-17.2f,.24f+row*.4f,24.675f),new Vector3(.98f,.36f,.025f),metal);
                Box("File_Drawer_Handle",geo,new Vector3(-17.2f,.29f+row*.4f,24.645f),new Vector3(.2f,.025f,.035f),dark);
                Box("File_Label",geo,new Vector3(-17.2f,.17f+row*.4f,24.653f),new Vector3(.2f,.055f,.01f),paper);
            }
            foreach(float x in new[]{-17.34f,-17.06f})
                Box("Old_Cabinet_Handle",geo,new Vector3(x,.98f,27.18f),new Vector3(.025f,.16f,.035f),metal);
            Prop("binder_notebook","binder_notebook_2k.fbx","Desk_File",props,new Vector3(-15.1f,.78f,28.45f),.31f,Quaternion.Euler(0,14,0));
            Prop("binder_notebook","binder_notebook_2k.fbx","Cabinet_File",props,new Vector3(-17.2f,1.68f,25),.31f,Quaternion.Euler(0,-8,0));
            Prop("medical_box","medical_box_2k.fbx","Office_FirstAid",props,new Vector3(-13.8f,.78f,28.6f),.24f,Quaternion.identity);
            var power=Prop("power_box_01","power_box_01_2k.fbx","Office_Distribution_Box",props,new Vector3(-10.35f,.9f,28.65f),.9f,Quaternion.Euler(0,-90,0));
            var bounds=BoundsOf(power); power.transform.position+=Vector3.right*(-10.145f-bounds.max.x);
            Box("Power_Box_Mount",geo,new Vector3(-10.15f,1.37f,28.65f),new Vector3(.04f,1.05f,.7f),dark);
            Box("Waste_Basket",geo,new Vector3(-16.15f,.25f,28.85f),new Vector3(.32f,.5f,.32f),metal,true);
            Box("Waste_Basket_Opening",geo,new Vector3(-16.15f,.506f,28.85f),new Vector3(.25f,.012f,.25f),dark);
            Document(props,new Vector3(-14.9f,.778f,28.05f),-12);
            Document(props,new Vector3(-16.5f,.015f,25.8f),24);
            SetLight("Management_Light",new Color(.88f,.82f,.69f),2.1f);
            RoomProbe("Office_Reflection",new Vector3(-14,1.8f,26.5f),new Vector3(7.7f,3.5f,6.7f));
        }

        private static void TrimPublicInlay()
        {
            foreach(var renderer in GameObject.Find("Architecture_Trim").GetComponentsInChildren<MeshRenderer>())
            {
                if(renderer.name=="Floor_Border_Long")
                {
                    var p=renderer.transform.position;p.z=8.93f;renderer.transform.position=p;
                    renderer.transform.localScale=new Vector3(.22f,.008f,15.86f);
                }
                if(renderer.name=="Floor_Border_Cross" && renderer.transform.position.z>20)
                    renderer.transform.localScale=new Vector3(19.5f,.008f,.22f);
            }
        }

        private static void Restroom()
        {
            var geo=Group("Restroom_Geometry"); var props=Group("Restroom_Props");
            Box("Restroom_Tiled_Floor",geo,new Vector3(-14,.006f,20),new Vector3(7.7f,.012f,5.7f),tile,true);
            foreach(float x in new[]{-17.965f,-10.155f})
                Box("Restroom_Tiled_Skirting",geo,new Vector3(x,.3f,x < -14 ? 20 : 18.1f),new Vector3(.04f,.6f,x < -14 ? 5.7f:1.7f),tile);
            Box("South_Tiled_Band",geo,new Vector3(-14,.72f,17.16f),new Vector3(7.7f,1.42f,.04f),tile);
            Move("Restroom_Vanity",new Vector3(-14,.78f,17.65f),new Vector3(2.4f,.12f,.7f));
            Move("Restroom_Vanity_Base",new Vector3(-14,.36f,17.65f),new Vector3(2.25f,.72f,.62f));
            Move("Restroom_Mirror_Frame",new Vector3(-14,1.65f,17.185f),new Vector3(2.55f,1.12f,.045f));
            Move("Restroom_Mirror_Glass",new Vector3(-14,1.65f,17.222f),new Vector3(2.43f,1.0f,.018f));
            GameObject.Find("Restroom_Mirror_Glass").GetComponent<MeshRenderer>().sharedMaterial=mirror;
            var sink=Lathe("Vessel_Basin",new[]{new Vector2(.13f,0),new Vector2(.20f,.03f),new Vector2(.24f,.10f),new Vector2(.25f,.15f),new Vector2(.235f,.16f),new Vector2(.22f,.14f),new Vector2(.18f,.06f),new Vector2(.08f,.04f),new Vector2(0,.04f)},.8f);
            foreach(float x in new[]{-14.55f,-13.45f})
            {
                MeshObject("Wash_Basin",geo,sink,new Vector3(x,.84f,17.72f),ceramic);
                Cylinder("Basin_Drain",geo,new Vector3(x,.884f,17.72f),new Vector3(.045f,.002f,.045f),metal);
                Cylinder("Tap_Stem",geo,new Vector3(x,.96f,17.43f),new Vector3(.045f,.12f,.045f),metal);
                var spout=Cylinder("Tap_Spout",geo,new Vector3(x,1.075f,17.565f),new Vector3(.042f,.135f,.042f),metal);
                spout.transform.rotation=Quaternion.Euler(90,0,0);
                Cylinder("Tap_Nozzle",geo,new Vector3(x,1.055f,17.70f),new Vector3(.045f,.025f,.045f),metal);
                Box("Tap_Lever",geo,new Vector3(x,1.095f,17.43f),new Vector3(.105f,.022f,.035f),metal);
            }
            Box("Soap_Dispenser",geo,new Vector3(-12.48f,1.18f,17.255f),new Vector3(.18f,.28f,.14f),ceramic);
            Box("Soap_Pump",geo,new Vector3(-12.48f,1.04f,17.30f),new Vector3(.08f,.04f,.09f),metal);
            Box("Mirror_Light_Housing",geo,new Vector3(-14,2.28f,17.25f),new Vector3(2.45f,.08f,.12f),dark);
            Box("Mirror_Light_Diffuser",geo,new Vector3(-14,2.26f,17.32f),new Vector3(2.32f,.045f,.025f),diffuser);
            Box("Hand_Dryer",geo,new Vector3(-10.28f,1.15f,18.35f),new Vector3(.22f,.31f,.29f),ceramic);
            Box("Dryer_Outlet",geo,new Vector3(-10.401f,1.07f,18.35f),new Vector3(.015f,.065f,.20f),dark);
            Box("Restroom_Bin",geo,new Vector3(-10.65f,.29f,18.4f),new Vector3(.36f,.58f,.36f),metal,true);
            Box("Restroom_Bin_Opening",geo,new Vector3(-10.65f,.586f,18.4f),new Vector3(.28f,.012f,.28f),dark);

            foreach(float x in new[]{-15.9f,-13.9f})
            {
                Box("Stall_Partition",geo,new Vector3(x,1.15f,22),new Vector3(.06f,2,1.8f),partition,true);
                Cylinder("Partition_Foot",geo,new Vector3(x,.075f,21.3f),new Vector3(.06f,.075f,.06f),metal);
                Cylinder("Partition_Foot",geo,new Vector3(x,.075f,22.7f),new Vector3(.06f,.075f,.06f),metal);
            }
            var bowl=Lathe("WC_Bowl",new[]{new Vector2(.12f,.02f),new Vector2(.135f,.16f),new Vector2(.19f,.25f),new Vector2(.23f,.36f),new Vector2(.235f,.405f),new Vector2(.22f,.435f),new Vector2(.195f,.435f),new Vector2(.185f,.405f),new Vector2(.17f,.36f),new Vector2(.12f,.30f),new Vector2(.06f,.285f),new Vector2(0,.28f)},1.28f);
            var seat=Torus("WC_Seat",.212f,.276f,.018f);
            foreach(float x in new[]{-16.9f,-14.9f})
            {
                MeshObject("Toilet_Bowl",geo,bowl,new Vector3(x,.015f,22.23f),ceramic);
                MeshObject("Toilet_Seat",geo,seat,new Vector3(x,.456f,22.23f),dark);
                Box("Toilet_Tank",geo,new Vector3(x,.64f,22.65f),new Vector3(.42f,.38f,.19f),ceramic,true);
                Box("Toilet_Tank_Lid",geo,new Vector3(x,.847f,22.65f),new Vector3(.44f,.035f,.21f),ceramic);
                Cylinder("Cistern_Connector",geo,new Vector3(x,.46f,22.53f),new Vector3(.12f,.04f,.12f),ceramic);
                Cylinder("Flush_Button",geo,new Vector3(x+.11f,.871f,22.65f),new Vector3(.045f,.006f,.045f),metal);
                var water=Cylinder("Bowl_Interior",geo,new Vector3(x,.308f,22.23f),new Vector3(.19f,.003f,.25f),screen);
                Collision("Toilet_Collision",new Vector3(x,.25f,22.24f),new Vector3(.48f,.47f,.66f));
                var roll=Cylinder("Toilet_Paper",geo,new Vector3(x+.87f,.72f,22.1f),new Vector3(.11f,.055f,.11f),paper);
                roll.transform.rotation=Quaternion.Euler(0,0,90);
                Box("Roll_Mount",geo,new Vector3(x+.94f,.72f,22.1f),new Vector3(.05f,.12f,.13f),metal);
            }
            Box("Closed_Stall_Door",geo,new Vector3(-16.9f,1.125f,21),new Vector3(1.88f,1.95f,.045f),partition,true);
            Box("Closed_Stall_Latch",geo,new Vector3(-16.15f,1.1f,20.966f),new Vector3(.09f,.12f,.025f),metal);
            var pivot=new GameObject("Open_Stall_Door_Pivot").transform;pivot.SetParent(geo,false);pivot.position=new Vector3(-15.80f,0,21);pivot.rotation=Quaternion.Euler(0,90,0);
            var door=Box("Open_Stall_Door",pivot,Vector3.zero,new Vector3(1.75f,1.95f,.045f),partition,true);
            door.transform.localPosition=new Vector3(.875f,1.125f,0);door.transform.localRotation=Quaternion.identity;
            var handle=Box("Open_Stall_Latch",pivot,Vector3.zero,new Vector3(.09f,.12f,.025f),metal);
            handle.transform.localPosition=new Vector3(1.57f,1.1f,-.035f);handle.transform.localRotation=Quaternion.identity;
            Box("Vent_Frame",geo,new Vector3(-11.6f,2.78f,22.82f),new Vector3(.72f,.34f,.055f),dark);
            for(int i=0;i<6;i++)Box("Vent_Louvre",geo,new Vector3(-11.6f,2.66f+i*.048f,22.78f),new Vector3(.66f,.015f,.035f),metal);
            Box("Floor_Drain",geo,new Vector3(-12,.019f,21.8f),new Vector3(.18f,.008f,.18f),metal);
            for(int i=0;i<5;i++)Box("Drain_Slot",geo,new Vector3(-12.06f+i*.03f,.027f,21.8f),new Vector3(.012f,.002f,.14f),dark);
            Document(props,new Vector3(-10.7f,.025f,18.9f),18);
            SetLight("Restroom_Light",new Color(.72f,.83f,.82f),2.1f);
            Point("Mirror_Fill",new Vector3(-14,2.12f,18.25f),new Color(.77f,.86f,.81f),.55f,3.2f);
            RoomProbe("Restroom_Reflection",new Vector3(-13,1.8f,20),new Vector3(7.7f,3.5f,5.7f));
        }

        private static void Security()
        {
            var geo=Group("Security_Geometry");var props=Group("Security_Props");
            Workstation(geo,new Vector3(14.85f,.76f,28.65f),false);
            // Keep the original CRT on the right side of the 1.93m desk.
            GameObject.Find("Security_Monitor").transform.position+=Vector3.right*.24f;
            Prop("vintage_radio_transceiver","vintage_radio_transceiver_2k.fbx","Security_Radio",props,new Vector3(14.65f,.78f,28.95f),.28f,Quaternion.Euler(0,180,0));
            Box("Equipment_Rack",geo,new Vector3(17.30f,.79f,29.15f),new Vector3(.5f,1.58f,.72f),dark,true);
            for(int i=0;i<5;i++)
            {
                Box("Rack_Module",geo,new Vector3(17.3f,.26f+i*.245f,28.775f),new Vector3(.44f,.19f,.025f),metal);
                Box("Rack_Vent",geo,new Vector3(17.25f,.26f+i*.245f,28.755f),new Vector3(.23f,.08f,.012f),dark);
                Box("Rack_Led",geo,new Vector3(17.47f,.26f+i*.245f,28.747f),new Vector3(.015f,.025f,.012f),diffuser);
            }
            Pipe(geo,new Vector3(17.75f,3.15f,29.65f),new Vector3(12,3.15f,29.65f),.027f);
            Pipe(geo,new Vector3(17.75f,3.15f,29.65f),new Vector3(17.75f,1.2f,29.65f),.027f);
            Box("Cable_Junction",geo,new Vector3(17.75f,3.15f,29.65f),new Vector3(.16f,.16f,.16f),metal);
            Box("Access_Log_Board",geo,new Vector3(12.2f,1.6f,29.92f),new Vector3(1.0f,1.15f,.04f),dark);
            Box("Access_Log_Paper",geo,new Vector3(12.2f,1.6f,29.89f),new Vector3(.83f,.96f,.016f),paper);
            Text("ACCESS LOG\n\nSHIFT CHECK\n\nSERVICE DOORS\nREMAIN LOCKED",props,new Vector3(12.2f,1.6f,29.875f),.065f);
            Prop("old_military_crate","old_military_crate_2k.fbx","Service_Storage_Case",props,new Vector3(17.2f,0,24.15f),.6f,Quaternion.Euler(0,90,0),true);
            Document(props,new Vector3(15.15f,.78f,28.35f),-17);
            foreach(float side in new[]{-1f,1f})
                Box("Service_Door_Jamb",geo,new Vector3(22.11f,1.45f,26.5f+side*1.35f),new Vector3(.16f,2.9f,.14f),metal);
            Box("Service_Door_Header",geo,new Vector3(22.11f,2.97f,26.5f),new Vector3(.16f,.14f,2.84f),metal);
            Box("Service_Door_Handle",geo,new Vector3(22.075f,1.25f,25.75f),new Vector3(.12f,.3f,.055f),metal);
            foreach(float z in new[]{25.55f,27.45f})foreach(float y in new[]{.55f,2.35f})
                Box("Service_Door_Bolt",geo,new Vector3(22.065f,y,z),new Vector3(.05f,.09f,.12f),dark);
            SetLight("Security_Light",new Color(.69f,.78f,.76f),1.6f);
            RoomProbe("Security_Reflection",new Vector3(14,1.8f,26.5f),new Vector3(7.7f,3.5f,6.7f));
        }

        private static void Workstation(Transform geo,Vector3 desk,bool telephone)
        {
            var x=desk.x;var y=desk.y;var z=desk.z;
            Box("Monitor_Stand",geo,new Vector3(x,y+.018f,z+.13f),new Vector3(.28f,.036f,.19f),dark);
            Box("Monitor_Neck",geo,new Vector3(x,y+.13f,z+.13f),new Vector3(.045f,.20f,.045f),metal);
            Box("Monitor_Housing",geo,new Vector3(x,y+.38f,z+.13f),new Vector3(.58f,.37f,.075f),dark);
            Box("Monitor_Screen",geo,new Vector3(x,y+.38f,z+.085f),new Vector3(.52f,.31f,.012f),screen);
            Box("Keyboard",geo,new Vector3(x,y+.025f,z-.21f),new Vector3(.4f,.025f,.14f),dark);
            for(int row=0;row<3;row++)for(int col=0;col<9;col++)
                Box("Keyboard_Key",geo,new Vector3(x-.16f+col*.04f,y+.042f,z-.255f+row*.045f),new Vector3(.03f,.009f,.029f),partition);
            if(telephone)
            {
                Box("Desk_Phone_Base",geo,new Vector3(x+.66f,y+.035f,z-.20f),new Vector3(.23f,.07f,.16f),dark);
                Box("Desk_Phone_Handset",geo,new Vector3(x+.66f,y+.10f,z-.17f),new Vector3(.25f,.05f,.065f),partition);
                Box("Phone_Handset_End",geo,new Vector3(x+.56f,y+.082f,z-.17f),new Vector3(.06f,.07f,.09f),partition);
                Box("Phone_Handset_End",geo,new Vector3(x+.76f,y+.082f,z-.17f),new Vector3(.06f,.07f,.09f),partition);
            }
        }

        // Helpers are deliberately Editor-only. All generated room geometry is saved as regular Unity assets.
        private static Material Material(string name,Color color,float smoothness)
        {
            var m=new Material(Shader.Find("Universal Render Pipeline/Lit")){name="M_Room_"+name};
            m.SetColor("_BaseColor",color);m.SetFloat("_Smoothness",smoothness);AssetDatabase.CreateAsset(m,Output+"/"+m.name+".mat");return m;
        }
        private static void Save(Material material){EditorUtility.SetDirty(material);AssetDatabase.SaveAssetIfDirty(material);}
        private static Transform Group(string name){var t=new GameObject(name).transform;t.SetParent(root,false);return t;}
        private static void Move(string name,Vector3 position,Vector3 scale){var t=GameObject.Find(name).transform;t.position=position;t.localScale=scale;}
        private static void SetLight(string name,Color color,float intensity){var light=GameObject.Find(name).GetComponent<Light>();light.color=color;light.intensity=intensity;}
        private static void Point(string name,Vector3 position,Color color,float intensity,float range){var l=new GameObject(name).AddComponent<Light>();l.transform.SetParent(root,false);l.transform.position=position;l.color=color;l.type=LightType.Point;l.intensity=intensity;l.range=range;l.shadows=LightShadows.None;}
        private static GameObject Box(string name,Transform parent,Vector3 position,Vector3 size,Material material,bool collision=false)
        {
            var obj=GameObject.CreatePrimitive(PrimitiveType.Cube);obj.name=name;obj.transform.SetParent(parent,false);obj.transform.position=position;obj.transform.localScale=size;
            obj.GetComponent<MeshRenderer>().sharedMaterial=material;if(!collision)UnityEngine.Object.DestroyImmediate(obj.GetComponent<Collider>());return obj;
        }
        private static GameObject Cylinder(string name,Transform parent,Vector3 position,Vector3 size,Material material)
        {
            var obj=GameObject.CreatePrimitive(PrimitiveType.Cylinder);obj.name=name;obj.transform.SetParent(parent,false);obj.transform.position=position;obj.transform.localScale=size;
            obj.GetComponent<MeshRenderer>().sharedMaterial=material;UnityEngine.Object.DestroyImmediate(obj.GetComponent<Collider>());return obj;
        }
        private static void Collision(string name,Vector3 center,Vector3 size){var obj=new GameObject(name);obj.transform.SetParent(root,false);obj.transform.position=center;obj.AddComponent<BoxCollider>().size=size;}
        private static void Pipe(Transform parent,Vector3 a,Vector3 b,float radius){var obj=Cylinder("Service_Conduit",parent,(a+b)*.5f,new Vector3(radius*2,(b-a).magnitude*.5f,radius*2),metal);obj.transform.rotation=Quaternion.FromToRotation(Vector3.up,b-a);}
        private static Bounds BoundsOf(GameObject obj){var rs=obj.GetComponentsInChildren<Renderer>();var bounds=rs[0].bounds;foreach(var r in rs)bounds.Encapsulate(r.bounds);return bounds;}
        private static GameObject Prop(string folder,string file,string name,Transform parent,Vector3 position,float size,Quaternion rotation,bool collision=false)
        {
            var source=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/PolyHaven/"+folder+"/"+file);if(source==null)throw new InvalidOperationException("Missing source "+folder);
            var wrapper=new GameObject(name);wrapper.transform.SetParent(parent,false);PrefabUtility.InstantiatePrefab(source,wrapper.transform);wrapper.transform.rotation=rotation;
            var bounds=BoundsOf(wrapper);wrapper.transform.localScale=Vector3.one*(size/Mathf.Max(bounds.size.x,bounds.size.y,bounds.size.z));
            bounds=BoundsOf(wrapper);wrapper.transform.position+=position-new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
            foreach(var r in wrapper.GetComponentsInChildren<MeshRenderer>())r.shadowCastingMode=ShadowCastingMode.Off;
            if(collision){bounds=BoundsOf(wrapper);Collision(name+"_Collision",bounds.center,bounds.size);}return wrapper;
        }
        private static void Document(Transform parent,Vector3 position,float yaw)
        {
            var obj=GameObject.CreatePrimitive(PrimitiveType.Quad);obj.name="Room_Document";obj.transform.SetParent(parent,false);obj.transform.position=position;obj.transform.rotation=Quaternion.Euler(90,0,yaw);obj.transform.localScale=new Vector3(.21f,.297f,1);
            obj.GetComponent<MeshRenderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Map/Detail/M_Detail_Document.mat");UnityEngine.Object.DestroyImmediate(obj.GetComponent<Collider>());
        }
        private static void Text(string value,Transform parent,Vector3 position,float height)
        {
            var t=new GameObject("Room_Label").AddComponent<TextMesh>();t.transform.SetParent(parent,false);t.transform.position=position;t.text=value;t.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");t.fontSize=90;t.characterSize=height*.11f;t.anchor=TextAnchor.MiddleCenter;t.alignment=TextAlignment.Center;t.color=new Color(.21f,.25f,.22f);t.GetComponent<MeshRenderer>().sharedMaterial=t.font.material;
        }
        private static void CreateTileTexture()
        {
            var texture=new Texture2D(128,128,TextureFormat.RGB24,true);texture.name="Restroom_Tile";
            for(int y=0;y<128;y++)for(int x=0;x<128;x++){float shade=((x*17+y*31)%11)*.0012f;texture.SetPixel(x,y,x<3||y<3?new Color(.27f,.31f,.29f):new Color(.70f+shade,.73f+shade,.70f+shade));}
            texture.Apply();AssetDatabase.CreateAsset(texture,Output+"/Restroom_Tile.asset");tile.SetTexture("_BaseMap",texture);Save(tile);
        }
        private static void MeshObject(string name,Transform parent,Mesh mesh,Vector3 position,Material material){var obj=new GameObject(name);obj.transform.SetParent(parent,false);obj.transform.position=position;obj.AddComponent<MeshFilter>().sharedMesh=mesh;obj.AddComponent<MeshRenderer>().sharedMaterial=material;}
        private static Mesh Lathe(string name,Vector2[] profile,float ellipse)
        {
            const int count=48;var vertices=new List<Vector3>();var normals=new List<Vector3>();var uv=new List<Vector2>();var triangles=new List<int>();
            for(int j=0;j<profile.Length;j++)for(int i=0;i<=count;i++)
            {
                float angle=i*Mathf.PI*2/count,c=Mathf.Cos(angle),s=Mathf.Sin(angle);var p=profile[j];var d=profile[Mathf.Min(j+1,profile.Length-1)]-profile[Mathf.Max(0,j-1)];
                vertices.Add(new Vector3(p.x*c,p.y,p.x*s*ellipse));normals.Add(new Vector3(d.y*c,-d.x,d.y*s/ellipse).normalized);uv.Add(new Vector2((float)i/count,(float)j/(profile.Length-1)));
                if(j<profile.Length-1 && i<count){int a=j*(count+1)+i,b=a+count+1;triangles.AddRange(new[]{a,b,b+1,a,b+1,a+1});}
            }
            var mesh=new Mesh{name=name};mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);mesh.RecalculateBounds();mesh.RecalculateTangents();AssetDatabase.CreateAsset(mesh,Output+"/Meshes/"+name+".asset");return mesh;
        }
        private static Mesh Torus(string name,float rx,float rz,float tube)
        {
            const int rings=48,sides=8;var vertices=new List<Vector3>();var uv=new List<Vector2>();var triangles=new List<int>();
            for(int i=0;i<=rings;i++)for(int j=0;j<=sides;j++)
            {
                float a=i*Mathf.PI*2/rings,b=j*Mathf.PI*2/sides;
                vertices.Add(new Vector3((rx+tube*Mathf.Cos(b))*Mathf.Cos(a),tube*Mathf.Sin(b),(rz+tube*Mathf.Cos(b))*Mathf.Sin(a)));uv.Add(new Vector2((float)i/rings,(float)j/sides));
                if(i<rings&&j<sides){int p=i*(sides+1)+j,q=p+sides+1;triangles.AddRange(new[]{p,p+1,q+1,p,q+1,q});}
            }
            var mesh=new Mesh{name=name};mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();mesh.RecalculateTangents();AssetDatabase.CreateAsset(mesh,Output+"/Meshes/"+name+".asset");return mesh;
        }
        private static void Combine(Transform parent)
        {
            var filters=parent.GetComponentsInChildren<MeshFilter>();
            foreach(var group in filters.GroupBy(f=>f.GetComponent<MeshRenderer>().sharedMaterial))
            {
                var mesh=new Mesh{name=parent.name+"_"+group.Key.name};mesh.CombineMeshes(group.Select(f=>new CombineInstance{mesh=f.sharedMesh,transform=f.transform.localToWorldMatrix}).ToArray(),true,true);
                if(group.Key.GetTexture("_BaseMap")!=null)
                {
                    float meters=group.Key==tile?.3f:.7f;var vs=mesh.vertices;var ns=mesh.normals;var uv=mesh.uv;
                    for(int i=0;i<vs.Length;i++){var p=vs[i]/meters;uv[i]=Mathf.Abs(ns[i].y)>.5f?new Vector2(p.x,p.z):Mathf.Abs(ns[i].x)>.5f?new Vector2(p.z,p.y):new Vector2(p.x,p.y);}
                    mesh.uv=uv;mesh.RecalculateTangents();
                }
                mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,Output+"/Meshes/"+mesh.name+".asset");MeshObject(mesh.name,parent,mesh,Vector3.zero,group.Key);
            }
            foreach(var filter in filters)
            {
                if(filter.GetComponent<Collider>()!=null){UnityEngine.Object.DestroyImmediate(filter.GetComponent<MeshRenderer>());UnityEngine.Object.DestroyImmediate(filter);}
                else UnityEngine.Object.DestroyImmediate(filter.gameObject);
            }
        }
        private static void RoomProbe(string name,Vector3 position,Vector3 size)
        {
            var p=new GameObject(name).AddComponent<ReflectionProbe>();p.transform.SetParent(root,false);p.transform.position=position;p.size=size;p.resolution=128;p.mode=ReflectionProbeMode.Custom;p.renderDynamicObjects=true;p.boxProjection=true;p.blendDistance=.4f;p.importance=2;p.intensity=.55f;p.clearFlags=ReflectionProbeClearFlags.SolidColor;p.backgroundColor=new Color(.08f,.10f,.10f);Probes.Add(p);
        }
        private static void Bake(ReflectionProbe probe)
        {
            string path=Output+"/"+probe.name+".exr";if(!Lightmapping.BakeReflectionProbe(probe,path))throw new InvalidOperationException("Room reflection capture failed");AssetDatabase.ImportAsset(path);probe.customBakedTexture=AssetDatabase.LoadAssetAtPath<Cubemap>(path);
        }
    }
}
