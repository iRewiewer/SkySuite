using System.Collections.Generic;
using SkySuite;
using SkySuite.Editor;
using UnityEditor;
using UnityEngine;

namespace Cloudreach.Experience.Editor
{
    /// <summary>Creates missing world-building assets without replacing authored prefabs or scenes.</summary>
    public static class CloudreachWorldPrefabs
    {
        const string Game="Cloudreach";
        static string Root=>SkyWorldPrefabUtility.Root(Game);

        [MenuItem("Cloudreach/World building/Build prefab library")]
        public static void BuildLibrary()
        {
            var pieces=new List<GameObject>();
            var bed=Piece("CloudBed","CloudBed",2.4f);pieces.Add(bed);
            pieces.Add(Piece("CloudChair","CloudChair",0.64f));
            var island=Piece("FloatingIsland","FloatingIsland",11);pieces.Add(island);
            var trees=new GameObject[5];
            for(int i=0;i<trees.Length;i++)
            {
                string name="Tree"+(i+1).ToString("00");
                trees[i]=Piece(name,name,1.6f);pieces.Add(trees[i]);
            }
            for(int i=1;i<=5;i++)pieces.Add(Piece("DecorativeCloud"+i.ToString("00"),"Cloud"+i.ToString("00"),0.8f));
            pieces.Add(Piece("Plant","Plant01",0.46f));

            var home=SkyWorldPrefabUtility.Save(Root+"/Layouts/CloudBedGarden.prefab",()=>CreateHome(bed,island,trees));
            var scenery=SkyWorldPrefabUtility.Save(Root+"/Layouts/DistantIslands.prefab",()=>CreateScenery(island));
            var environment=SkyWorldPrefabUtility.Save(EnvironmentPath,()=>
            {
                var root=SkyWorldPrefabUtility.CreateLayout(Game);
                var layout=root.GetComponent<SkyEnvironmentLayout>();
                SkyWorldPrefabUtility.Add(home,layout.Home,Vector3.zero);
                SkyWorldPrefabUtility.Add(scenery,layout.Scenery,Vector3.zero);
                return root;
            });
            pieces.Add(home);pieces.Add(scenery);pieces.Add(environment);
            SkyWorldPrefabUtility.CreateGallery(Game,pieces);
            AssetDatabase.SaveAssets();
            SkyWorldPrefabUtility.ValidateLibrary(Game);
            Debug.Log("CLOUDREACH_WORLD_PREFABS_READY "+Root);
        }

        static string EnvironmentPath=>Root+"/Layouts/CloudreachEnvironment.prefab";
        static GameObject Piece(string name,string source,float width)=>SkyWorldPrefabUtility.Save(
            Root+"/Pieces/"+name+".prefab",()=>SkyWorldPrefabUtility.ModelPiece(name,source,width));

        static GameObject CreateHome(GameObject bed,GameObject island,GameObject[] trees)
        {
            var home=SkyWorldPrefabUtility.Node("Cloud bed garden");
            var homeIsland=SkyWorldPrefabUtility.Add(island,home.transform,new Vector3(0,-1.15f,0.4f));
            homeIsland.name="Home island beneath cloud bed";
            homeIsland.transform.localPosition-=Vector3.up*SkyArt.LocalBounds(homeIsland).max.y;
            SkyWorldPrefabUtility.Add(bed,home.transform,new Vector3(0,-0.12f,0.65f));
            // Match the current runtime garden, while keeping each tree as an editable prefab instance.
            for(int i=0;i<10;i++)
            {
                float angle=i/10f*Mathf.PI*2;
                var item=SkyWorldPrefabUtility.Add(trees[i%trees.Length],home.transform,Vector3.zero);
                item.name="Peripheral tree "+(i+1);
                var bounds=SkyArt.LocalBounds(item);
                float factor=(3.6f+(i%3)*0.5f)/Mathf.Max(0.1f,bounds.size.y);
                item.transform.localScale=Vector3.one*factor;
                item.transform.localPosition=new Vector3(Mathf.Sin(angle)*4.2f,-1.15f-bounds.min.y*factor,Mathf.Cos(angle)*4.2f);
                item.transform.localRotation=Quaternion.Euler(0,i*37,0);
            }
            return home;
        }

        static GameObject CreateScenery(GameObject island)
        {
            var scenery=SkyWorldPrefabUtility.Node("Distant floating islands");
            for(int i=0;i<8;i++)
            {
                float angle=i/8f*Mathf.PI*2;
                var item=SkyWorldPrefabUtility.Add(island,scenery.transform,
                    new Vector3(Mathf.Sin(angle)*25,-2.4f+(i%3),Mathf.Cos(angle)*25),
                    Quaternion.Euler(0,i*29,0),Vector3.one*((10+i%3*2)/11f));
                item.name="Distant floating mountain "+i;
            }
            return scenery;
        }

        [MenuItem("Cloudreach/World building/Add environment to current scene")]
        public static void AddEnvironment()
        {
            BuildLibrary();
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(EnvironmentPath);
            SkyWorldPrefabUtility.AddLayoutToCurrentScene(Game,prefab);
        }

        [MenuItem("Cloudreach/World building/Open prefab gallery")]
        public static void OpenGallery()
        {
            BuildLibrary();
            SkyWorldPrefabUtility.OpenGallery(Game);
        }
    }
}
