using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SkySuite.Prefabs.Editor
{
    /// <summary>Explicit batch-only wind checks in an unsaved empty scene.</summary>
    [InitializeOnLoad]
    public static class PrefabWindCheck
    {
        const string Key="SkySuite.PrefabWindCheck.";
        static readonly Vector3 Origin=new Vector3(1.25f,0.8f,-0.6f),Scale=new Vector3(0.8f,1.2f,0.9f);
        static readonly Quaternion Rotation=Quaternion.Euler(7,67,-3);
        static readonly List<Behaviour> fixtures=new List<Behaviour>();
        static readonly List<Transform> zero=new List<Transform>();
        static readonly List<string> checks=new List<string>();
        static PrefabTreeSway tree,controlTree;
        static PrefabPlantSway plant,controlPlant;
        static Quaternion frozenTree,frozenPlant;
        static float treePeak,plantPeak;
        static double stageBegan;
        static int lastFrame=-1;
        static bool firstSample;

        static PrefabWindCheck(){if(Application.isBatchMode && SessionState.GetBool(Key+"Active",false))Register();}
        static void Register()
        {
            EditorApplication.update-=Tick;EditorApplication.update+=Tick;
            Application.logMessageReceived-=Log;Application.logMessageReceived+=Log;
        }
        public static void Run()
        {
            if(!Application.isBatchMode)throw new InvalidOperationException("PrefabWindCheck.Run is batch-only.");
            string game=Path.GetFileName(Path.GetDirectoryName(Application.dataPath));
            string scratch=Environment.GetEnvironmentVariable("SKYSUITE_SCRATCH");if(string.IsNullOrEmpty(scratch))scratch="Logs";
            SessionState.SetString(Key+"Game",game);SessionState.SetString(Key+"Errors","");
            SessionState.SetString(Key+"Output",Path.GetFullPath(Path.Combine(scratch,game+"-prefab-wind.json")));
            SessionState.SetString(Key+"Began",DateTime.UtcNow.Ticks.ToString());SessionState.SetFloat(Key+"TimeScale",Time.timeScale);
            SessionState.SetInt(Key+"SearchErrors",0);SessionState.SetInt(Key+"Phase",0);SessionState.SetBool(Key+"Active",true);Register();
            try
            {
                Require(!EditorApplication.isPlayingOrWillChangePlaymode,"Start this check outside Play mode.");
                CheckUnattached(game);EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);EditorApplication.EnterPlaymode();
            }
            catch(Exception exception){Finish(false,exception.ToString());}
        }
        static void CheckUnattached(string game)
        {
            var guids=new[]{AssetDatabase.AssetPathToGUID("Assets/"+game+"/Prefabs/scripts/PrefabTreeSway.cs"),
                AssetDatabase.AssetPathToGUID("Assets/"+game+"/Prefabs/scripts/PrefabPlantSway.cs")};
            Require(!string.IsNullOrEmpty(guids[0]) && !string.IsNullOrEmpty(guids[1]),"Wind scripts were not imported.");
            int count=0;
            foreach(string pattern in new[]{"*.prefab","*.unity"})
                foreach(string path in Directory.EnumerateFiles(Application.dataPath,pattern,SearchOption.AllDirectories))
                {
                    string text=File.ReadAllText(path);count++;
                    foreach(string guid in guids)Require(text.IndexOf("guid: "+guid,StringComparison.Ordinal)<0,"Wind script is attached in "+path);
                }
            SessionState.SetInt(Key+"Assets",count);
        }
        static T Fixture<T>(string name,Transform parent) where T:Behaviour
        {
            var item=new GameObject(name);item.SetActive(false);item.transform.SetParent(parent,false);
            item.transform.localPosition=Origin;item.transform.localRotation=Rotation;item.transform.localScale=Scale;
            var value=item.AddComponent<T>();fixtures.Add(value);return value;
        }
        static PrefabTreeSway Tree(string name,Transform parent,float angle,Vector2 direction,float period)
        {
            var value=Fixture<PrefabTreeSway>(name,parent);value.MaxAngle=angle;value.WindDirection=direction;value.Period=period;
            value.PhaseDegrees=90;value.RandomizePhase=false;value.FadeInSeconds=0.6f;value.UseUnscaledTime=true;return value;
        }
        static PrefabPlantSway Plant(string name,Transform parent,float angle,Vector2 direction,float period)
        {
            var value=Fixture<PrefabPlantSway>(name,parent);value.MaxAngle=angle;value.WindDirection=direction;value.Period=period;
            value.PhaseDegrees=135;value.RandomizePhase=false;value.FadeInSeconds=0.6f;value.UseUnscaledTime=true;return value;
        }
        static void Setup()
        {
            Time.timeScale=0;fixtures.Clear();zero.Clear();checks.Clear();checks.Add("No prefab or scene asset attachments");
            var moving=new GameObject("Moving wind parent").transform;var control=new GameObject("Control wind parent").transform;
            var direction=new Vector2(1,0.4f);
            tree=Tree("Tree",moving,6,direction,1.1f);controlTree=Tree("Control tree",control,6,direction,1.1f);
            plant=Plant("Plant",moving,10,direction,0.85f);controlPlant=Plant("Control plant",control,10,direction,0.85f);
            zero.Add(Tree("Zero-angle tree",control,0,direction,0).transform);zero.Add(Plant("Zero-angle plant",control,0,direction,0).transform);
            zero.Add(Tree("Zero-direction tree",control,6,Vector2.zero,0).transform);zero.Add(Plant("Zero-direction plant",control,10,Vector2.zero,0).transform);
            Tree("Zero-period tree",control,6,direction,0);Plant("Zero-period plant",control,10,direction,0);
            foreach(var value in fixtures)
            {
                value.gameObject.SetActive(true);
                Require(Quaternion.Angle(value.transform.localRotation,Rotation)<0.02f,"A nonzero phase popped on enable.");
                Require(value.GetComponents<MonoBehaviour>().Length==1,"Wind fixtures must carry one motion script each.");
            }
            checks.Add("Nonzero initial phases enable without popping");treePeak=plantPeak=0;firstSample=true;Stage(1);
        }
        static void Stage(int phase){SessionState.SetInt(Key+"Phase",phase);stageBegan=Time.realtimeSinceStartupAsDouble;}
        static void Tick()
        {
            if(!SessionState.GetBool(Key+"Active",false))return;
            try
            {
                int phase=SessionState.GetInt(Key+"Phase",0);
                if(phase==100){if(!EditorApplication.isPlayingOrWillChangePlaymode)Exit();return;}
                long began=long.Parse(SessionState.GetString(Key+"Began","0"));
                Require((DateTime.UtcNow-new DateTime(began,DateTimeKind.Utc)).TotalSeconds<60,"Wind check timed out.");
                if(!EditorApplication.isPlaying || Time.frameCount==lastFrame)return;
                lastFrame=Time.frameCount;if(phase==0){Setup();return;}
                CheckTransforms(phase!=6);double elapsed=Time.realtimeSinceStartupAsDouble-stageBegan;
                if(phase==1)
                {
                    float a=Quaternion.Angle(tree.transform.localRotation,Rotation),b=Quaternion.Angle(plant.transform.localRotation,Rotation);
                    treePeak=Mathf.Max(treePeak,a);plantPeak=Mathf.Max(plantPeak,b);
                    if(firstSample && Time.unscaledDeltaTime<0.1f)Require(a<tree.MaxAngle*0.5f && b<plant.MaxAngle*0.5f,"Startup fade jumped to full phase strength.");
                    firstSample=false;if(elapsed<0.45)return;
                    Require(treePeak>0.1f && plantPeak>0.1f,"Unscaled wind did not advance at timeScale zero.");Twins();
                    checks.Add("Unscaled Update motion, smooth startup and bounded angles");
                    var adopted=new GameObject("Adopted wind ancestor").transform;
                    adopted.SetPositionAndRotation(new Vector3(13,-4,8),Quaternion.Euler(19,71,-11));adopted.localScale=new Vector3(1.2f,0.85f,1.1f);
                    tree.transform.SetParent(adopted,false);plant.transform.SetParent(adopted,false);Stage(2);
                }
                else if(phase==2)
                {
                    Twins();if(elapsed<0.25)return;
                    checks.Add("Local rotation remains coherent under reparented/moving ancestors");SetUnscaled(false);
                    frozenTree=tree.transform.localRotation;frozenPlant=plant.transform.localRotation;Stage(3);
                }
                else if(phase==3)
                {
                    Frozen();Twins();if(elapsed<0.25)return;
                    checks.Add("Scaled timing pauses at timeScale zero");tree.enabled=false;plant.enabled=false;Stage(4);
                }
                else if(phase==4)
                {
                    Frozen();Twins();if(elapsed<0.20)return;
                    checks.Add("Disabled wind freezes its current pose");
                    for(int i=0;i<4;i++){tree.enabled=true;plant.enabled=true;tree.enabled=false;plant.enabled=false;}
                    tree.enabled=plant.enabled=true;SetUnscaled(true);Stage(5);
                }
                else if(phase==5)
                {
                    Twins();if(elapsed<0.25)return;
                    checks.Add("Repeated re-enable resumes without recapturing the tilted anchor");
                    tree.MaxAngle=controlTree.MaxAngle=0;plant.WindDirection=controlPlant.WindDirection=Vector2.zero;Stage(6);
                }
                else if(phase==6 && elapsed>=0.1)
                {
                    Twins();Require(Quaternion.Angle(tree.transform.localRotation,Rotation)<0.02f && Quaternion.Angle(plant.transform.localRotation,Rotation)<0.02f,"Live zero settings did not return to the authored rotation.");
                    checks.Add("Zero angle/direction/period stay finite; live zeroing stops sway");
                    Require(string.IsNullOrEmpty(SessionState.GetString(Key+"Errors","")),SessionState.GetString(Key+"Errors",""));Finish(true,null);
                }
            }
            catch(Exception exception){Finish(false,exception.ToString());}
        }
        static void SetUnscaled(bool value){tree.UseUnscaledTime=controlTree.UseUnscaledTime=plant.UseUnscaledTime=controlPlant.UseUnscaledTime=value;}
        static void Twins()=>Require(Quaternion.Angle(tree.transform.localRotation,controlTree.transform.localRotation)<0.05f && Quaternion.Angle(plant.transform.localRotation,controlPlant.transform.localRotation)<0.05f,"A parent change or re-enable changed the local wind anchor/phase.");
        static void Frozen()=>Require(Quaternion.Angle(tree.transform.localRotation,frozenTree)<0.02f && Quaternion.Angle(plant.transform.localRotation,frozenPlant)<0.02f,"Paused/disabled wind changed rotation.");
        static void CheckTransforms(bool checkBounds)
        {
            foreach(var value in fixtures)
            {
                var t=value.transform;var q=t.localRotation;
                Require(Finite(q.x)&&Finite(q.y)&&Finite(q.z)&&Finite(q.w),"Wind produced a non-finite rotation.");
                Require(Vector3.Distance(t.localPosition,Origin)<0.0001f && Vector3.Distance(t.localScale,Scale)<0.0001f,"Rotational wind changed position or scale.");
                float angle=value is PrefabTreeSway treeValue?treeValue.MaxAngle:((PrefabPlantSway)value).MaxAngle;
                if(checkBounds)Require(Quaternion.Angle(t.localRotation,Rotation)<=Mathf.Max(0,angle)+0.1f,"Wind exceeded MaxAngle.");
            }
            foreach(var value in zero)Require(Quaternion.Angle(value.localRotation,Rotation)<0.02f,"Zero wind changed the authored rotation.");
        }
        static bool Finite(float value)=>!float.IsNaN(value)&&!float.IsInfinity(value);
        static void Require(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
        static void Log(string message,string trace,LogType type)
        {
            if(message.StartsWith("ArgumentOutOfRangeException",StringComparison.Ordinal) && trace.IndexOf("UnityEditor.Search.SearchDatabase",StringComparison.Ordinal)>=0)
            {SessionState.SetInt(Key+"SearchErrors",SessionState.GetInt(Key+"SearchErrors",0)+1);return;}
            if(type==LogType.Error || type==LogType.Exception || type==LogType.Assert)SessionState.SetString(Key+"Errors",SessionState.GetString(Key+"Errors","")+message+"\n");
        }
        static void Finish(bool passed,string error)
        {
            if(SessionState.GetInt(Key+"Phase",0)==100)return;
            Time.timeScale=SessionState.GetFloat(Key+"TimeScale",1);
            try
            {
                string output=SessionState.GetString(Key+"Output",Path.GetFullPath("Logs/prefab-wind.json"));Directory.CreateDirectory(Path.GetDirectoryName(output));
                File.WriteAllText(output,JsonUtility.ToJson(new Evidence{Game=SessionState.GetString(Key+"Game",""),Passed=passed,Error=error,Checks=checks.ToArray(),
                    TreePeakAngle=treePeak,PlantPeakAngle=plantPeak,UnattachedAssetsScanned=SessionState.GetInt(Key+"Assets",0),EditorSearchErrors=SessionState.GetInt(Key+"SearchErrors",0)},true));
            }
            catch(Exception exception){passed=false;Debug.LogError("Could not write wind evidence: "+exception.Message);}
            finally{SessionState.SetBool(Key+"Passed",passed);SessionState.SetInt(Key+"Phase",100);if(EditorApplication.isPlaying)EditorApplication.ExitPlaymode();else Exit();}
        }
        static void Exit()
        {
            bool passed=SessionState.GetBool(Key+"Passed",false);SessionState.SetBool(Key+"Active",false);
            foreach(string name in new[]{"Game","Errors","Output","Began"})SessionState.EraseString(Key+name);
            foreach(string name in new[]{"Phase","Assets","SearchErrors"})SessionState.EraseInt(Key+name);
            SessionState.EraseFloat(Key+"TimeScale");SessionState.EraseBool(Key+"Passed");
            EditorApplication.update-=Tick;Application.logMessageReceived-=Log;EditorApplication.Exit(passed?0:1);
        }
        [Serializable]sealed class Evidence{public string Game,Error;public bool Passed;public string[] Checks;public float TreePeakAngle,PlantPeakAngle;public int UnattachedAssetsScanned,EditorSearchErrors;}
    }
}
