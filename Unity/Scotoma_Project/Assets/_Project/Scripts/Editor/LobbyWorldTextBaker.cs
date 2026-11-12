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
    /// <summary>Freezes environmental lettering into depth-tested meshes so other rooms' labels cannot show through walls.</summary>
    public static class LobbyWorldTextBaker
    {
        private const string Output="Assets/_Project/Materials/EntranceLobby/SideRooms";
        [MenuItem("Scotoma/Map/Refresh Lobby World Lettering")]
        public static void Bake()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().path!=EntranceLobbyBuilder.ScenePath)
                throw new InvalidOperationException("Expected lobby Edit mode.");
            var labels=UnityEngine.Object.FindObjectsByType<TextMesh>().Where(t=>t.gameObject.scene==SceneManager.GetActiveScene()).ToArray();
            const string characters=" !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~";
            foreach(var label in labels)label.font.RequestCharactersInTexture(characters,label.fontSize,label.fontStyle);
            var font=labels[0].font;var atlas=font.material.mainTexture;
            var target=RenderTexture.GetTemporary(atlas.width,atlas.height,0,RenderTextureFormat.ARGB32);
            var previous=RenderTexture.active;Texture2D texture;
            try
            {
                Graphics.Blit(atlas,target);RenderTexture.active=target;texture=new Texture2D(atlas.width,atlas.height,TextureFormat.RGBA32,false);
                texture.ReadPixels(new Rect(0,0,atlas.width,atlas.height),0,0);texture.Apply();
            }
            finally { RenderTexture.active=previous;RenderTexture.ReleaseTemporary(target); }
            string path=Output+"/WorldLettering.png";System.IO.File.WriteAllBytes(path,texture.EncodeToPNG());UnityEngine.Object.DestroyImmediate(texture);AssetDatabase.ImportAsset(path);
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.sRGBTexture=false;importer.mipmapEnabled=true;importer.alphaSource=TextureImporterAlphaSource.FromInput;importer.wrapMode=TextureWrapMode.Clamp;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.SaveAndReimport();
            string materialPath=Output+"/M_WorldLettering.mat";var material=AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if(material==null){material=new Material(Shader.Find("Scotoma/World Lettering"));AssetDatabase.CreateAsset(material,materialPath);}
            material.SetTexture("_MainTex",AssetDatabase.LoadAssetAtPath<Texture2D>(path));EditorUtility.SetDirty(material);AssetDatabase.SaveAssetIfDirty(material);
            int count=0;
            foreach(var label in labels)
            {
                var sourceRenderer=label.GetComponent<MeshRenderer>();var bounds=sourceRenderer.localBounds;
                var vertices=new List<Vector3>();var uv=new List<Vector2>();var indices=new List<int>();var colors=new List<Color>();
                string[] lines=label.text.Split('\n');float lineHeight=font.lineHeight*(float)label.fontSize/Mathf.Max(1,font.fontSize)*label.lineSpacing;
                for(int line=0;line<lines.Length;line++)
                {
                    float width=0;foreach(char c in lines[line])if(font.GetCharacterInfo(c,out var info,label.fontSize,label.fontStyle))width+=info.advance;
                    float x=label.alignment==TextAlignment.Center?-width*.5f:label.alignment==TextAlignment.Right?-width:0;
                    foreach(char c in lines[line])
                    {
                        if(!font.GetCharacterInfo(c,out var glyph,label.fontSize,label.fontStyle))continue;
                        if(glyph.maxX>glyph.minX&&glyph.maxY>glyph.minY)
                        {
                            int k=vertices.Count;float y=-line*lineHeight;
                            vertices.AddRange(new[]{new Vector3(x+glyph.minX,y+glyph.minY,0),new Vector3(x+glyph.minX,y+glyph.maxY,0),new Vector3(x+glyph.maxX,y+glyph.maxY,0),new Vector3(x+glyph.maxX,y+glyph.minY,0)});
                            uv.AddRange(new[]{glyph.uvBottomLeft,glyph.uvTopLeft,glyph.uvTopRight,glyph.uvBottomRight});indices.AddRange(new[]{k,k+1,k+2,k,k+2,k+3});colors.AddRange(Enumerable.Repeat(label.color,4));
                        }
                        x+=glyph.advance;
                    }
                }
                if(vertices.Count==0)continue;
                var glyphBounds=new Bounds(vertices[0],Vector3.zero);foreach(var v in vertices)glyphBounds.Encapsulate(v);
                for(int i=0;i<vertices.Count;i++)vertices[i]=new Vector3((vertices[i].x-glyphBounds.center.x)*bounds.size.x/Mathf.Max(.001f,glyphBounds.size.x)+bounds.center.x,(vertices[i].y-glyphBounds.center.y)*bounds.size.y/Mathf.Max(.001f,glyphBounds.size.y)+bounds.center.y,bounds.center.z);
                var mesh=new Mesh{name="WorldLabel_"+count};mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetColors(colors);mesh.SetTriangles(indices,0);mesh.RecalculateBounds();mesh.RecalculateNormals();
                string meshPath=Output+"/Meshes/WorldLabel_"+count+".asset";var saved=AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                if(saved==null){AssetDatabase.CreateAsset(mesh,meshPath);saved=mesh;}else{EditorUtility.CopySerialized(mesh,saved);EditorUtility.SetDirty(saved);AssetDatabase.SaveAssetIfDirty(saved);UnityEngine.Object.DestroyImmediate(mesh);}
                var child=label.transform.Find("Depth_Tested_Lettering");if(child==null){child=new GameObject("Depth_Tested_Lettering").transform;child.SetParent(label.transform,false);child.gameObject.AddComponent<MeshFilter>();child.gameObject.AddComponent<MeshRenderer>();}
                child.GetComponent<MeshFilter>().sharedMesh=saved;var renderer=child.GetComponent<MeshRenderer>();renderer.sharedMaterial=material;renderer.shadowCastingMode=ShadowCastingMode.Off;sourceRenderer.enabled=false;count++;
            }
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            Debug.Log("SCOTOMA: depth-tested lobby lettering baked: "+count+" labels.");
        }
    }
}
