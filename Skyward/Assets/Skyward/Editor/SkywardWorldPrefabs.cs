using System.Collections.Generic;
using SkySuite;
using SkySuite.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Skyward.Editor
{
    /// <summary>Creates editable decoration assets without replacing an existing prefab or scene.</summary>
    public static class SkywardWorldPrefabs
    {
        static string Library=>SkyWorldPrefabUtility.Root("Skyward");
        static string LayoutPath=>Library+"/Environments/Skyward Environment.prefab";

        [MenuItem("Skyward/World building/Build prefab library")]
        public static void BuildLibrary()
        {
            SkyWorldPrefabUtility.EnsureFolder(Library+"/Pieces");
            SkyWorldPrefabUtility.EnsureFolder(Library+"/Environments");
            var pieces=new List<GameObject>();
            var island=Model("Bare island","GardenIsland",3,SkyPrefabPivot.Top);pieces.Add(island);
            var trees=new GameObject[5];
            var clouds=new GameObject[5];
            for(int index=0;index<5;index++)
            {
                string number=(index+1).ToString("00");
                trees[index]=Model("Tree "+number,"Tree"+number,1.5f,SkyPrefabPivot.Bottom);pieces.Add(trees[index]);
                clouds[index]=Model("Cloud "+number,"Cloud"+number,3,SkyPrefabPivot.Centre);pieces.Add(clouds[index]);
            }
            var plant=Model("Plant","Plant01",0.4f,SkyPrefabPivot.Bottom);pieces.Add(plant);
            var bird=Model("Bird decoration","Bird",0.4f,SkyPrefabPivot.Bottom);pieces.Add(bird);
            var wood=SkyWorldPrefabUtility.ColorMaterial(Library+"/Materials","Perch wood",new Color(0.55f,0.41f,0.29f));
            var perch=SkyWorldPrefabUtility.Save(Library+"/Pieces/Bird perch.prefab",()=>
            {
                var root=SkyWorldPrefabUtility.Node("Bird perch (decoration)");
                SkyWorldPrefabUtility.Primitive("Stem",PrimitiveType.Cylinder,root.transform,
                    new Vector3(0,0.15f,0),new Vector3(0.07f,0.15f,0.07f),wood);
                SkyWorldPrefabUtility.Primitive("Perch top",PrimitiveType.Cylinder,root.transform,
                    new Vector3(0,0.30f,0),new Vector3(0.17f,0.015f,0.15f),wood);
                return root;
            });
            pieces.Add(perch);
            var home=SkyWorldPrefabUtility.Save(Library+"/Environments/Skyward Home.prefab",()=>Home(island,trees,plant));
            var scenery=SkyWorldPrefabUtility.Save(Library+"/Environments/Skyward Scenery.prefab",()=>Scenery(island,trees,clouds));
            SkyWorldPrefabUtility.Save(LayoutPath,()=>
            {
                var root=SkyWorldPrefabUtility.CreateLayout("Skyward");
                var layout=root.GetComponent<SkyEnvironmentLayout>();
                SkyWorldPrefabUtility.Add(home,layout.Home,Vector3.zero);
                SkyWorldPrefabUtility.Add(scenery,layout.Scenery,Vector3.zero);
                return root;
            });
            SkyWorldPrefabUtility.CreateGallery("Skyward",pieces);
            AssetDatabase.SaveAssets();
            SkyWorldPrefabUtility.ValidateLibrary("Skyward");
        }

        static GameObject Model(string name,string source,float width,SkyPrefabPivot pivot)
        {
            return SkyWorldPrefabUtility.Save(Library+"/Pieces/"+name+".prefab",
                ()=>SkyWorldPrefabUtility.ModelPiece(name,source,width,pivot));
        }

        static GameObject Home(GameObject island,GameObject[] trees,GameObject plant)
        {
            var root=SkyWorldPrefabUtility.Node("Skyward Home");
            var platform=SkyWorldPrefabUtility.Node("Travelling garden",root.transform);
            platform.transform.localPosition=new Vector3(0,-1.4f,-0.35f);
            SkyWorldPrefabUtility.Add(island,platform.transform,Vector3.zero,Quaternion.identity,Vector3.one*1.8f);
            AddByHeight(trees[0],platform.transform,new Vector3(-1.72f,0,-0.65f),1.75f,0);
            AddByHeight(trees[2],platform.transform,new Vector3(1.8f,0,-0.8f),1.65f,37);
            AddByHeight(trees[4],platform.transform,new Vector3(-0.25f,0,-1.55f),1.35f,74);
            for(int index=0;index<12;index++)
            {
                float angle=index/12f*Mathf.PI*2+0.2f;
                AddByHeight(plant,platform.transform,new Vector3(Mathf.Sin(angle)*1.68f,0,Mathf.Cos(angle)*1.37f),
                    0.17f+index%3*0.03f,index*29);
            }
            return root;
        }

        static GameObject Scenery(GameObject island,GameObject[] trees,GameObject[] clouds)
        {
            var root=SkyWorldPrefabUtility.Node("Skyward Scenery");
            for(int index=0;index<14;index++)
            {
                int band=index/2;float side=index%2==0?-1:1;
                var group=SkyWorldPrefabUtility.Node("Scenic island "+(index+1),root.transform);
                group.transform.localPosition=new Vector3(side*(10.5f+band*2.1f),-2.3f+index%4*1.5f,17+band*3.3f);
                group.transform.localRotation=Quaternion.Euler(0,index*31%60-30,0);
                float width=3.1f+index%4*0.45f;
                SkyWorldPrefabUtility.Add(island,group.transform,Vector3.zero,Quaternion.identity,Vector3.one*(width/3));
                AddByHeight(trees[index%trees.Length],group.transform,new Vector3(-width*0.17f,0,0.04f),1.2f+index%3*0.2f,index*37);
                if(index%3!=0)
                    AddByHeight(trees[(index+2)%trees.Length],group.transform,new Vector3(width*0.18f,0,width*0.1f),1.05f,index*17);
            }
            AddCloudLayer(root.transform,clouds,12,37,7.5f,4,0);
            AddCloudLayer(root.transform,clouds,10,24,5.4f,2.9f,1);
            AddCloudLayer(root.transform,clouds,9,14,-3.8f,1.8f,2);
            return root;
        }

        static void AddCloudLayer(Transform parent,GameObject[] clouds,int count,float depth,float height,float width,int layer)
        {
            var group=SkyWorldPrefabUtility.Node("Cloud layer "+(layer+1),parent);
            float edge=depth*1.8f;
            for(int index=0;index<count;index++)
            {
                var position=new Vector3(Mathf.Lerp(-edge,edge,(index+0.4f)/count),
                    height+Mathf.Sin(index*1.37f+layer)*1.1f,depth+Mathf.Cos(index*1.71f)*depth*0.08f);
                float scale=width*(0.85f+index%3*0.13f)/3;
                SkyWorldPrefabUtility.Add(clouds[(index+layer)%clouds.Length],group.transform,position,Quaternion.identity,Vector3.one*scale);
            }
        }

        static void AddByHeight(GameObject prefab,Transform parent,Vector3 position,float height,float yaw)
        {
            var instance=SkyWorldPrefabUtility.Add(prefab,parent,position);
            float modelHeight=Mathf.Max(0.01f,SkyArt.LocalBounds(instance).size.y);
            instance.transform.localScale=Vector3.one*(height/modelHeight);
            instance.transform.localRotation=Quaternion.Euler(0,yaw,0);
        }

        [MenuItem("Skyward/World building/Add environment to current scene")]
        public static void AddEnvironmentToCurrentScene()
        {
            var scene=SceneManager.GetActiveScene();
            BuildLibrary();
            if(scene.IsValid() && scene.isLoaded)SceneManager.SetActiveScene(scene);
            SkyWorldPrefabUtility.AddLayoutToCurrentScene("Skyward",AssetDatabase.LoadAssetAtPath<GameObject>(LayoutPath));
        }

        [MenuItem("Skyward/World building/Open prefab gallery")]
        public static void OpenGallery()
        {
            BuildLibrary();
            SkyWorldPrefabUtility.OpenGallery("Skyward");
        }
    }
}
