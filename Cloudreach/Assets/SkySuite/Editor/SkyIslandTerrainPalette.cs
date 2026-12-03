using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace SkySuite.Editor
{
    /// <summary>Missing-only floating islands and editable ground, independent of gameplay.</summary>
    public static class SkyIslandTerrainPalette
    {
        public static List<GameObject> Build(string game)
        {
            string folder=SkyWorldPrefabUtility.Root(game);
            string support=folder+"/Support/Expanded";
            SkyWorldPrefabUtility.EnsureFolder(folder+"/Islands");
            SkyWorldPrefabUtility.EnsureFolder(folder+"/Terrains");
            var texture=GrassTexture(support+"/Textures");
            var grass=GrassMaterial(support+"/Materials",texture);
            var rock=SkyWorldPrefabUtility.ColorMaterial(support+"/Materials","Island stone",new Color(0.46f,0.53f,0.55f));
            var shadow=SkyWorldPrefabUtility.ColorMaterial(support+"/Materials","Island lower stone",new Color(0.32f,0.40f,0.44f));
            var materials=new[]{grass,rock,shadow};
            var pieces=new List<GameObject>();
            pieces.Add(Island(folder,"Round small",Ellipse(9,2.8f,2.6f),1.3f,materials));
            pieces.Add(Island(folder,"Round medium",Ellipse(12,5,4.7f),2.3f,materials));
            pieces.Add(Island(folder,"Round large",Ellipse(15,8.5f,7.6f),3.4f,materials));
            pieces.Add(Island(folder,"Wide oval",Ellipse(14,8,4),2.2f,materials));
            pieces.Add(Island(folder,"Long ridge",Shape(new[]{
                new Vector2(-1,-0.2f),new Vector2(-0.7f,-0.8f),new Vector2(0.3f,-1),
                new Vector2(1,-0.25f),new Vector2(0.85f,0.65f),new Vector2(-0.4f,1)},10,2.9f),2.6f,materials));
            pieces.Add(Island(folder,"Crescent",Crescent(),2.4f,materials));
            pieces.Add(Island(folder,"L shaped",Shape(new[]{
                new Vector2(-1,-1),new Vector2(1,-1),new Vector2(1,-0.25f),
                new Vector2(-0.25f,-0.25f),new Vector2(-0.25f,1),new Vector2(-1,1)},7,6),2.5f,materials));
            pieces.Add(Island(folder,"Twin linked",Shape(new[]{
                new Vector2(-3.4f,0),new Vector2(-3,-1),new Vector2(-2,-1.4f),new Vector2(-1.1f,-1),
                new Vector2(-0.8f,-0.32f),new Vector2(0.8f,-0.32f),new Vector2(1.1f,-1),new Vector2(2,-1.4f),
                new Vector2(3,-1),new Vector2(3.4f,0),new Vector2(3,1),new Vector2(2,1.4f),
                new Vector2(1.1f,1),new Vector2(0.8f,0.32f),new Vector2(-0.8f,0.32f),
                new Vector2(-1.1f,1),new Vector2(-2,1.4f),new Vector2(-3,1)},8.5f,4.2f),2.1f,materials));
            pieces.Add(SteppingStones(folder,materials));
            pieces.Add(Island(folder,"Triangular",Shape(new[]{
                new Vector2(-1,-0.7f),new Vector2(1,-0.7f),new Vector2(0.15f,1)},6,5),2.8f,materials));
            pieces.Add(Island(folder,"Bean",Bean(),2.3f,materials));
            pieces.Add(Island(folder,"Cliff shelf",Shape(new[]{
                new Vector2(-1,-0.6f),new Vector2(0.5f,-1),new Vector2(1,-0.4f),
                new Vector2(0.9f,0.6f),new Vector2(-0.3f,1),new Vector2(-1,0.4f)},7.5f,5),4.8f,materials));
            var layer=GrassLayer(support+"/TerrainData",texture);
            pieces.Add(TerrainPiece(folder,"Meadow 40x40",40,40,4,0,layer));
            pieces.Add(TerrainPiece(folder,"Rolling hills 64x48",64,48,8,1,layer));
            pieces.Add(TerrainPiece(folder,"Broad field 96x64",96,64,6,2,layer));
            AssetDatabase.SaveAssets();
            return pieces;
        }

        static GameObject Island(string folder,string name,List<Vector2> outline,float height,Material[] materials)
        {
            return SkyWorldPrefabUtility.Save(folder+"/Islands/"+name+".prefab",()=>
            {
                var root=SkyWorldPrefabUtility.Node(name);
                AddIslandMesh(root.transform,folder+"/Support/Expanded/Meshes",name,outline,height,materials,Vector3.zero);
                return root;
            });
        }

        static GameObject SteppingStones(string folder,Material[] materials)
        {
            return SkyWorldPrefabUtility.Save(folder+"/Islands/Stepping stones.prefab",()=>
            {
                var root=SkyWorldPrefabUtility.Node("Stepping stones");
                for(int index=0;index<5;index++)
                {
                    float width=1.4f+index%3*0.18f;
                    AddIslandMesh(root.transform,folder+"/Support/Expanded/Meshes","Stepping stone "+(index+1),
                        Ellipse(7+index%3,width,1.35f+index%2*0.2f),0.85f+index%3*0.18f,materials,
                        new Vector3((index-2)*1.85f,0,Mathf.Sin((index-2)*0.8f)*0.9f));
                }
                return root;
            });
        }

        static void AddIslandMesh(Transform parent,string folder,string name,List<Vector2> outline,float height,
            Material[] materials,Vector3 position)
        {
            var visual=SkyWorldPrefabUtility.Node(name+" mesh",parent);
            visual.transform.localPosition=position;
            visual.AddComponent<MeshFilter>().sharedMesh=MeshAsset(folder,name,outline,height);
            visual.AddComponent<MeshRenderer>().sharedMaterials=materials;
        }

        static Mesh MeshAsset(string folder,string name,List<Vector2> outline,float height)
        {
            SkyWorldPrefabUtility.EnsureFolder(folder);
            string path=folder+"/"+name+".asset";
            var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(existing)return existing;
            if(File.Exists(path))throw new InvalidOperationException("Existing mesh was left untouched: "+path);
            var vertices=new List<Vector3>();
            var uv=new List<Vector2>();
            var triangles=new[]{new List<int>(),new List<int>(),new List<int>()};
            var cap=Triangulate(outline);
            for(int index=0;index<cap.Count;index+=3)
            {
                // X/Z counter-clockwise polygons need reversed winding for an upward grass normal.
                Triangle(vertices,uv,triangles[0],Point(outline[cap[index]],0,1),
                    Point(outline[cap[index+2]],0,1),Point(outline[cap[index+1]],0,1));
                Triangle(vertices,uv,triangles[2],Point(outline[cap[index]],-height,0.36f),
                    Point(outline[cap[index+1]],-height,0.36f),Point(outline[cap[index+2]],-height,0.36f));
            }
            for(int index=0;index<outline.Count;index++)
            {
                int next=(index+1)%outline.Count;
                var top=Point(outline[index],0,1);var topNext=Point(outline[next],0,1);
                var shoulder=Point(outline[index],-height*0.30f,0.90f);
                var shoulderNext=Point(outline[next],-height*0.30f,0.90f);
                var bottom=Point(outline[index],-height,0.36f);var bottomNext=Point(outline[next],-height,0.36f);
                Triangle(vertices,uv,triangles[1],top,topNext,shoulderNext);
                Triangle(vertices,uv,triangles[1],top,shoulderNext,shoulder);
                Triangle(vertices,uv,triangles[2],shoulder,shoulderNext,bottomNext);
                Triangle(vertices,uv,triangles[2],shoulder,bottomNext,bottom);
            }
            var mesh=new Mesh{name=name};
            mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.subMeshCount=triangles.Length;
            for(int index=0;index<triangles.Length;index++)mesh.SetTriangles(triangles[index],index);
            mesh.RecalculateNormals();mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh,path);
            return mesh;
        }

        static Vector3 Point(Vector2 point,float y,float scale)=>new Vector3(point.x*scale,y,point.y*scale);

        static void Triangle(List<Vector3> vertices,List<Vector2> uv,List<int> triangles,Vector3 a,Vector3 b,Vector3 c)
        {
            int first=vertices.Count;
            vertices.Add(a);vertices.Add(b);vertices.Add(c);
            uv.Add(new Vector2(a.x/3,a.z/3));uv.Add(new Vector2(b.x/3,b.z/3));uv.Add(new Vector2(c.x/3,c.z/3));
            triangles.Add(first);triangles.Add(first+1);triangles.Add(first+2);
        }

        static List<int> Triangulate(List<Vector2> outline)
        {
            var remaining=new List<int>();var result=new List<int>();
            for(int index=0;index<outline.Count;index++)remaining.Add(index);
            while(remaining.Count>3)
            {
                bool found=false;
                for(int index=0;index<remaining.Count;index++)
                {
                    int a=remaining[(index+remaining.Count-1)%remaining.Count],b=remaining[index],c=remaining[(index+1)%remaining.Count];
                    if(Cross(outline[a],outline[b],outline[c])<=0.00001f)continue;
                    bool occupied=false;
                    foreach(int other in remaining)
                    {
                        if(other==a || other==b || other==c)continue;
                        if(Inside(outline[other],outline[a],outline[b],outline[c])){occupied=true;break;}
                    }
                    if(occupied)continue;
                    result.Add(a);result.Add(b);result.Add(c);remaining.RemoveAt(index);found=true;break;
                }
                if(!found)throw new InvalidOperationException("Island outline is not a simple triangulatable polygon.");
            }
            result.Add(remaining[0]);result.Add(remaining[1]);result.Add(remaining[2]);return result;
        }

        static float Cross(Vector2 a,Vector2 b,Vector2 c)=>(b.x-a.x)*(c.y-a.y)-(b.y-a.y)*(c.x-a.x);
        static bool Inside(Vector2 point,Vector2 a,Vector2 b,Vector2 c)=>
            Cross(a,b,point)>=-0.00001f && Cross(b,c,point)>=-0.00001f && Cross(c,a,point)>=-0.00001f;

        static List<Vector2> Ellipse(int sides,float width,float depth)
        {
            var points=new Vector2[sides];
            for(int index=0;index<sides;index++)
            {
                float angle=index*Mathf.PI*2/sides;
                points[index]=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
            }
            return Shape(points,width,depth);
        }

        static List<Vector2> Crescent()
        {
            var points=new List<Vector2>();
            for(int index=0;index<=14;index++)
            {
                float angle=Mathf.Lerp(50,310,index/14f)*Mathf.Deg2Rad;
                points.Add(new Vector2(Mathf.Cos(angle),Mathf.Sin(angle)));
            }
            for(int index=0;index<=10;index++)
            {
                float angle=Mathf.Lerp(-90,-270,index/10f)*Mathf.Deg2Rad;
                points.Add(new Vector2(0.55f+Mathf.Cos(angle)*0.78f,Mathf.Sin(angle)*0.77f));
            }
            return Shape(points.ToArray(),7,6);
        }

        static List<Vector2> Bean()
        {
            var points=new Vector2[14];
            for(int index=0;index<points.Length;index++)
            {
                float angle=index*Mathf.PI*2/points.Length;
                float radius=1+Mathf.Sin(angle)*0.2f+Mathf.Cos(angle*2)*0.16f;
                points[index]=new Vector2(Mathf.Cos(angle)*radius,Mathf.Sin(angle)*radius);
            }
            return Shape(points,6.4f,4.8f);
        }

        static List<Vector2> Shape(Vector2[] points,float width,float depth)
        {
            var minimum=points[0];var maximum=points[0];
            foreach(var point in points){minimum=Vector2.Min(minimum,point);maximum=Vector2.Max(maximum,point);}
            var centre=(minimum+maximum)*0.5f;var extent=maximum-minimum;
            var result=new List<Vector2>();float area=0;
            for(int index=0;index<points.Length;index++)
            {
                var point=points[index]-centre;
                result.Add(new Vector2(point.x/extent.x*width,point.y/extent.y*depth));
                var next=points[(index+1)%points.Length];area+=points[index].x*next.y-next.x*points[index].y;
            }
            if(area<0)result.Reverse();return result;
        }

        static Texture2D GrassTexture(string folder)
        {
            SkyWorldPrefabUtility.EnsureFolder(folder);string path=folder+"/Grass grain.asset";
            var existing=AssetDatabase.LoadAssetAtPath<Texture2D>(path);if(existing)return existing;
            if(File.Exists(path))throw new InvalidOperationException("Existing grass texture was left untouched: "+path);
            const int size=64;
            var texture=new Texture2D(size,size,TextureFormat.RGBA32,false){name="Grass grain",wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Bilinear};
            var pixels=new Color[size*size];
            for(int z=0;z<size;z++)for(int x=0;x<size;x++)
            {
                float grain=((x*73+z*151+x*z*17)%101)/100f;
                float shade=0.90f+grain*0.16f+Mathf.Sin(x*0.38f+z*0.23f)*0.025f;
                pixels[z*size+x]=new Color(0.52f*shade,0.69f*shade,0.35f*shade,1);
            }
            texture.SetPixels(pixels);texture.Apply();AssetDatabase.CreateAsset(texture,path);return texture;
        }

        static Material GrassMaterial(string folder,Texture2D texture)
        {
            string path=folder+"/Island grass.mat";
            var existing=AssetDatabase.LoadAssetAtPath<Material>(path);if(existing)return existing;
            var material=SkyWorldPrefabUtility.ColorMaterial(folder,"Island grass",Color.white);
            material.mainTexture=texture;EditorUtility.SetDirty(material);return material;
        }

        static TerrainLayer GrassLayer(string folder,Texture2D texture)
        {
            SkyWorldPrefabUtility.EnsureFolder(folder);string path=folder+"/Field grass.terrainlayer";
            var existing=AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);if(existing)return existing;
            if(File.Exists(path))throw new InvalidOperationException("Existing terrain layer was left untouched: "+path);
            var layer=new TerrainLayer{name="Field grass",diffuseTexture=texture,tileSize=new Vector2(8,8),metallic=0,smoothness=0.06f};
            AssetDatabase.CreateAsset(layer,path);return layer;
        }

        static GameObject TerrainPiece(string folder,string name,float width,float depth,float height,int profile,TerrainLayer layer)
        {
            return SkyWorldPrefabUtility.Save(folder+"/Terrains/"+name+".prefab",()=>
            {
                var data=TerrainAsset(folder+"/Support/Expanded/TerrainData",name,width,depth,height,profile,layer);
                var root=SkyWorldPrefabUtility.Node(name);
                var ground=Terrain.CreateTerrainGameObject(data);ground.name="Editable grass terrain";
                ground.transform.SetParent(root.transform,false);
                ground.transform.localPosition=new Vector3(-data.size.x*0.5f,-data.GetInterpolatedHeight(0.5f,0.5f),-data.size.z*0.5f);
                var terrain=ground.GetComponent<Terrain>();terrain.drawInstanced=true;terrain.heightmapPixelError=5;terrain.basemapDistance=1000;
                return root;
            });
        }

        static TerrainData TerrainAsset(string folder,string name,float width,float depth,float height,int profile,TerrainLayer layer)
        {
            SkyWorldPrefabUtility.EnsureFolder(folder);string path=folder+"/"+name+".asset";
            var existing=AssetDatabase.LoadAssetAtPath<TerrainData>(path);if(existing)return existing;
            if(File.Exists(path))throw new InvalidOperationException("Existing terrain data was left untouched: "+path);
            const int resolution=129,paintResolution=128;
            var data=new TerrainData{name=name,heightmapResolution=resolution,alphamapResolution=paintResolution,baseMapResolution=paintResolution,
                size=new Vector3(width,height,depth),terrainLayers=new[]{layer}};
            var heights=new float[resolution,resolution];
            for(int z=0;z<resolution;z++)for(int x=0;x<resolution;x++)
            {
                float px=(x/(float)(resolution-1)-0.5f)*width,pz=(z/(float)(resolution-1)-0.5f)*depth;
                heights[z,x]=Mathf.Clamp01(FieldHeight(px,pz,profile)/height);
            }
            data.SetHeights(0,0,heights);
            var paint=new float[paintResolution,paintResolution,1];
            for(int z=0;z<paintResolution;z++)for(int x=0;x<paintResolution;x++)paint[z,x,0]=1;
            data.SetAlphamaps(0,0,paint);AssetDatabase.CreateAsset(data,path);return data;
        }

        static float FieldHeight(float x,float z,int profile)
        {
            if(profile==0)
            {
                float edge=Mathf.Max(Mathf.Abs(x)/20,Mathf.Abs(z)/20);
                float blend=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0.35f,0.95f,edge));
                return 1+blend*(Mathf.Sin(x*0.25f)*Mathf.Cos(z*0.22f)*0.13f+
                    (Mathf.PerlinNoise(x*0.09f+7,z*0.09f+11)-0.5f)*0.10f);
            }
            if(profile==1)
            {
                float radius=Mathf.Sqrt(x*x/(14*14)+z*z/(10*10));
                float blend=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1,2.3f,radius));
                return 2.5f+blend*(Mathf.Sin(x*0.09f)*Mathf.Cos(z*0.13f)*1.35f+
                    Mathf.Sin(z*0.15f+1.7f)*0.55f+(Mathf.PerlinNoise(x*0.045f+13,z*0.045f+17)-0.5f)*0.35f);
            }
            float outside=Mathf.Max(Mathf.Abs(x)/22,Mathf.Abs(z)/15);
            float broadBlend=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1,2.2f,outside));
            return 1.5f+broadBlend*(Mathf.Sin(x*0.06f)*0.55f+Mathf.Cos(z*0.09f)*0.35f+
                (Mathf.PerlinNoise(x*0.04f+23,z*0.04f+29)-0.5f)*0.20f);
        }
    }
}
