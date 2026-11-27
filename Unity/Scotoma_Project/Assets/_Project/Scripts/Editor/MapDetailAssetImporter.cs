using System.Linq;
using UnityEngine;

namespace Scotoma.EditorScripts
{
    /// <summary>Prepare licensed local source downloads while preserving the checked-in asset GUIDs.</summary>
    public static class MapDetailAssetImporter
    {
        [UnityEditor.MenuItem("Scotoma/Map/Prepare Detail Materials")]
        public static void PrepareMaterials()
        {
            if(UnityEditor.EditorApplication.isPlaying)throw new System.Exception("Expected stopped editor");
            const string output="Assets/_Project/Materials/Map/Detail";
            if(!UnityEditor.AssetDatabase.IsValidFolder(output))UnityEditor.AssetDatabase.CreateFolder("Assets/_Project/Materials/Map","Detail");
            const string litter="Assets/ThirdParty/AssetsFactory/FreeStreetLitterSampler";
            const string decals="Assets/ThirdParty/Taproot/FreeSurfaceDecals5Pack";
            if(!UnityEditor.AssetDatabase.IsValidFolder(litter+"/Derived"))UnityEditor.AssetDatabase.CreateFolder(litter,"Derived");
            var type=UnityEditor.TypeCache.GetTypesDerivedFrom<UnityEditor.ShaderGUI>().First(t=>t.FullName=="UnityEditor.Rendering.Universal.ShaderGUI.LitShader");var validator=(UnityEditor.ShaderGUI)System.Activator.CreateInstance(type,true);
            var readable=new System.Collections.Generic.HashSet<string>();
            UnityEngine.Texture2D Tex(string path,bool linear=false,bool normal=false,bool read=false){var ti=(UnityEditor.TextureImporter)UnityEditor.AssetImporter.GetAtPath(path);if(ti==null)throw new System.Exception("Missing texture "+path);ti.sRGBTexture=!linear;ti.textureType=normal?UnityEditor.TextureImporterType.NormalMap:UnityEditor.TextureImporterType.Default;ti.isReadable=read;ti.maxTextureSize=1024;ti.wrapMode=UnityEngine.TextureWrapMode.Clamp;ti.mipmapEnabled=true;ti.SaveAndReimport();if(read)readable.Add(path);return UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Texture2D>(path);}
            var inventory=new System.Collections.Generic.List<object>();
            foreach(var f in System.IO.Directory.GetFiles(litter+"/fbx","*.fbx")){
             var modelPath=f.Replace('\\','/');var name=System.IO.Path.GetFileNameWithoutExtension(f);string prefix=litter+"/textures/T_"+name;
             var albedoPath=System.IO.File.Exists(prefix+"_BaseColor.png")?prefix+"_BaseColor.png":prefix+"_BaseColor.jpg";
             var albedo=Tex(albedoPath);var normal=Tex(prefix+"_Normal.png",true,true);var rough=Tex(prefix+"_Roughness.jpg",true,false,true);var metal=Tex(prefix+"_Metallic.jpg",true,false,true);
             var rp=rough.GetPixels32();var mp=metal.GetPixels32();if(rp.Length!=mp.Length)throw new System.Exception("Mask size mismatch");var pixels=new UnityEngine.Color32[rp.Length];for(int i=0;i<pixels.Length;i++)pixels[i]=new UnityEngine.Color32(mp[i].r,0,0,(byte)(255-rp[i].r));
             var texture=new UnityEngine.Texture2D(rough.width,rough.height,UnityEngine.TextureFormat.RGBA32,false,true);texture.SetPixels32(pixels);texture.Apply();var packedPath=litter+"/Derived/"+name+"_MetalSmooth.png";System.IO.File.WriteAllBytes(packedPath,texture.EncodeToPNG());UnityEngine.Object.DestroyImmediate(texture);UnityEditor.AssetDatabase.ImportAsset(packedPath);var packed=Tex(packedPath,true);
             var mat=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Material>(output+"/M_"+name+".mat");if(mat==null)mat=new UnityEngine.Material(UnityEngine.Shader.Find("Universal Render Pipeline/Lit"));mat.name="M_"+name;mat.SetTexture("_BaseMap",albedo);mat.SetTexture("_BumpMap",normal);mat.SetTexture("_MetallicGlossMap",packed);mat.SetFloat("_Metallic",1);mat.SetFloat("_Smoothness",.7f);mat.SetFloat("_BumpScale",.6f);if(name.Contains("Bottles")){mat.SetFloat("_Surface",1);mat.SetFloat("_Blend",0);mat.SetFloat("_Cull",0);}validator.ValidateMaterial(mat);if(string.IsNullOrEmpty(UnityEditor.AssetDatabase.GetAssetPath(mat)))UnityEditor.AssetDatabase.CreateAsset(mat,output+"/"+mat.name+".mat");else UnityEditor.EditorUtility.SetDirty(mat);
             var model=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(modelPath);var imp=(UnityEditor.ModelImporter)UnityEditor.AssetImporter.GetAtPath(modelPath);foreach(var old in model.GetComponentsInChildren<UnityEngine.Renderer>(true).SelectMany(r=>r.sharedMaterials).Where(m=>m!=null).Distinct())imp.AddRemap(new UnityEditor.AssetImporter.SourceAssetIdentifier(typeof(UnityEngine.Material),old.name),mat);imp.importAnimation=false;imp.importCameras=false;imp.importLights=false;imp.isReadable=false;imp.SaveAndReimport();
             model=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(modelPath);var rs=model.GetComponentsInChildren<UnityEngine.Renderer>(true);var b=rs[0].bounds;foreach(var r in rs.Skip(1))b.Encapsulate(r.bounds);inventory.Add(new{name,size=new[]{b.size.x,b.size.y,b.size.z},triangles=model.GetComponentsInChildren<UnityEngine.MeshFilter>().Sum(m=>m.sharedMesh.triangles.Length/3)});
            }
            foreach(var name in new[]{"LeakStain","ConcreteCrack","ScorchMark","BulletHole","PaintSplatter"}){
             var m=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Material>(output+"/M_Detail_"+name+".mat");if(m==null)m=new UnityEngine.Material(UnityEngine.Shader.Find("Universal Render Pipeline/Lit"));m.name="M_Detail_"+name;m.SetTexture("_BaseMap",Tex(decals+"/Textures/T_Decal_"+name+"_Albedo.png"));m.SetTexture("_BumpMap",Tex(decals+"/Textures/T_Decal_"+name+"_Normal.png",true,true));m.SetTexture("_MetallicGlossMap",Tex(decals+"/Textures/T_Decal_"+name+"_MetallicSmoothness.png",true));m.SetFloat("_Surface",1);m.SetFloat("_Blend",0);m.SetFloat("_Cull",0);m.SetFloat("_BlendModePreserveSpecular",0);m.SetFloat("_SpecularHighlights",0);m.SetFloat("_EnvironmentReflections",0);m.SetFloat("_BumpScale",.5f);m.SetFloat("_Smoothness",.25f);validator.ValidateMaterial(m);if(string.IsNullOrEmpty(UnityEditor.AssetDatabase.GetAssetPath(m)))UnityEditor.AssetDatabase.CreateAsset(m,output+"/"+m.name+".mat");else UnityEditor.EditorUtility.SetDirty(m);
            }
            foreach(var p in readable){var ti=(UnityEditor.TextureImporter)UnityEditor.AssetImporter.GetAtPath(p);ti.isReadable=false;ti.SaveAndReimport();}
            UnityEditor.AssetDatabase.SaveAssets(); UnityEngine.Debug.Log("SCOTOMA: local detail source materials prepared.");
        }
    }
}
