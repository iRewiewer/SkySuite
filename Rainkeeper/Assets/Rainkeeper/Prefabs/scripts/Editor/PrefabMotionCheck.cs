using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SkySuite.Prefabs.Editor
{
    /// <summary>Explicit batch-only checks in an unsaved empty scene; no prefab is changed.</summary>
    [InitializeOnLoad]
    public static class PrefabMotionCheck
    {
        const string Key="SkySuite.PrefabMotionCheck.";
        static readonly Vector3 Origin=new Vector3(1.25f,0.8f,-0.6f);
        static readonly Quaternion Rotation=Quaternion.Euler(7,23,-3);
        static readonly List<string> checks=new List<string>();
        static PrefabBirdFlight bird,controlBird,zeroBird,hoverBird;
        static PrefabCloudDrift cloud,controlCloud,zeroCloud;
        static Vector3 birdPose,cloudPose,changedCloudPose;
        static Quaternion birdRotation,cloudRotation;
        static double stageBegan;
        static int lastFrame=-1;

        static PrefabMotionCheck(){if(Application.isBatchMode && SessionState.GetBool(Key+"Active",false))Register();}
        static void Register()
        {
            EditorApplication.update-=Tick;EditorApplication.update+=Tick;
            Application.logMessageReceived-=Log;Application.logMessageReceived+=Log;
        }
        public static void Run()
        {
            if(!Application.isBatchMode)throw new InvalidOperationException("PrefabMotionCheck.Run is batch-only.");
            string game=Path.GetFileName(Path.GetDirectoryName(Application.dataPath));
            string scratch=Environment.GetEnvironmentVariable("SKYSUITE_SCRATCH");
            if(string.IsNullOrEmpty(scratch))scratch="Logs";
            SessionState.SetString(Key+"Game",game);SessionState.SetString(Key+"Errors","");
            SessionState.SetString(Key+"Output",Path.GetFullPath(Path.Combine(scratch,game+"-prefab-motion.json")));
            SessionState.SetString(Key+"Began",DateTime.UtcNow.Ticks.ToString());
            SessionState.SetFloat(Key+"TimeScale",Time.timeScale);SessionState.SetInt(Key+"SearchErrors",0);
            SessionState.SetInt(Key+"Phase",0);SessionState.SetBool(Key+"Active",true);
            Register();
            try
            {
                Require(!EditorApplication.isPlayingOrWillChangePlaymode,"Start this check outside Play mode.");
                CheckUnattached(game);
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                EditorApplication.EnterPlaymode();
            }
            catch(Exception exception){Finish(false,exception.ToString());}
        }
        static void CheckUnattached(string game)
        {
            var guids=new[]{AssetDatabase.AssetPathToGUID("Assets/"+game+"/Prefabs/scripts/PrefabBirdFlight.cs"),
                AssetDatabase.AssetPathToGUID("Assets/"+game+"/Prefabs/scripts/PrefabCloudDrift.cs")};
            Require(!string.IsNullOrEmpty(guids[0]) && !string.IsNullOrEmpty(guids[1]),"Motion scripts were not imported.");
            int count=0;
            foreach(string pattern in new[]{"*.prefab","*.unity"})
                foreach(string path in Directory.EnumerateFiles(Application.dataPath,pattern,SearchOption.AllDirectories))
                {
                    string text=File.ReadAllText(path);count++;
                    foreach(string guid in guids)Require(text.IndexOf("guid: "+guid,StringComparison.Ordinal)<0,"Motion script is attached in "+path);
                }
            SessionState.SetInt(Key+"Assets",count);
        }
        static T Fixture<T>(string name,Transform parent) where T:Component
        {
            var item=new GameObject(name);item.SetActive(false);item.transform.SetParent(parent,false);
            item.transform.localPosition=Origin;item.transform.localRotation=Rotation;return item.AddComponent<T>();
        }
        static void Setup()
        {
            Time.timeScale=0;checks.Clear();checks.Add("No prefab or scene asset attachments");
            var parent=new GameObject("Moving parent").transform;var control=new GameObject("Control parent").transform;
            bird=Fixture<PrefabBirdFlight>("Bird under moving parent",parent);controlBird=Fixture<PrefabBirdFlight>("Control bird",control);
            cloud=Fixture<PrefabCloudDrift>("Cloud under moving parent",parent);controlCloud=Fixture<PrefabCloudDrift>("Control cloud",control);
            foreach(var value in new[]{bird,controlBird})
            {value.Radius=0.4f;value.Altitude=0.2f;value.Speed=90;value.TakeoffSeconds=0.1f;value.BobAmplitude=0.02f;value.RandomizePhase=false;value.UseUnscaledTime=true;}
            foreach(var value in new[]{cloud,controlCloud})
            {value.Speed=0.4f;value.Distance=0.5f;value.BobHeight=0.02f;value.UseUnscaledTime=true;}
            zeroBird=Fixture<PrefabBirdFlight>("Zero-motion bird",control);
            zeroBird.Radius=zeroBird.Altitude=zeroBird.Speed=zeroBird.BobAmplitude=zeroBird.BobFrequency=zeroBird.TurnResponse=zeroBird.BankDegrees=0;
            zeroBird.OvalAspect=zeroBird.TakeoffSeconds=0;zeroBird.RandomizePhase=false;
            hoverBird=Fixture<PrefabBirdFlight>("Zero-radius bird with default angular speed",control);
            hoverBird.Radius=hoverBird.Altitude=hoverBird.BobAmplitude=0;hoverBird.RandomizePhase=false;
            zeroCloud=Fixture<PrefabCloudDrift>("Zero-motion cloud",control);
            zeroCloud.Direction=Vector2.zero;zeroCloud.Speed=zeroCloud.Distance=zeroCloud.BobHeight=zeroCloud.SwayAngle=zeroCloud.BobPeriod=zeroCloud.SwayPeriod=0;
            foreach(var value in new Behaviour[]{bird,controlBird,cloud,controlCloud,zeroBird,zeroCloud,hoverBird})value.gameObject.SetActive(true);
            Stage(1);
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
                Require((DateTime.UtcNow-new DateTime(began,DateTimeKind.Utc)).TotalSeconds<60,"Motion check timed out.");
                if(!EditorApplication.isPlaying || Time.frameCount==lastFrame)return;
                lastFrame=Time.frameCount;if(phase==0){Setup();return;}
                CheckFiniteAndZero();
                double elapsed=Time.realtimeSinceStartupAsDouble-stageBegan;
                if(phase==1 && elapsed>=0.45)
                {
                    Require(Vector3.Distance(bird.transform.localPosition,Origin)>0.05f && Vector3.Distance(cloud.transform.localPosition,Origin)>0.05f,"Unscaled motion did not advance at timeScale zero.");
                    Twins();checks.Add("Unscaled Update motion with timeScale zero");
                    var adopted=new GameObject("Adopted moving ancestor").transform;
                    adopted.SetPositionAndRotation(new Vector3(13,-4,8),Quaternion.Euler(19,71,-11));adopted.localScale=new Vector3(1.2f,0.85f,1.1f);
                    bird.transform.SetParent(adopted,false);cloud.transform.SetParent(adopted,false);Stage(2);
                }
                else if(phase==2)
                {
                    Twins();if(elapsed<0.25)return;
                    checks.Add("Local anchors survive reparenting and moved/rotated/scaled ancestors");
                    changedCloudPose=cloud.transform.localPosition;
                    foreach(var value in new[]{bird,controlBird}){value.Speed=180;value.Radius=0.65f;value.Altitude=0.3f;}
                    foreach(var value in new[]{cloud,controlCloud}){value.Speed=0.8f;value.Distance=0.9f;value.BobHeight=0.08f;}
                    Stage(3);
                }
                else if(phase==3 && elapsed>=0.3)
                {
                    Twins();Require(Vector3.Distance(bird.transform.localPosition,Origin)>0.45f && Vector3.Distance(cloud.transform.localPosition,changedCloudPose)>0.03f,"Live motion settings did not affect Update.");
                    checks.Add("Live settings update the original anchored paths");
                    foreach(var value in new[]{bird,controlBird})value.UseUnscaledTime=false;
                    foreach(var value in new[]{cloud,controlCloud})value.UseUnscaledTime=false;
                    RememberPose();Stage(4);
                }
                else if(phase==4)
                {
                    Frozen();Twins();if(elapsed<0.25)return;
                    checks.Add("Scaled timing freezes at timeScale zero");bird.enabled=false;cloud.enabled=false;Stage(5);
                }
                else if(phase==5)
                {
                    Frozen();Twins();if(elapsed<0.25)return;
                    checks.Add("Disabled components retain their current pose");
                    bird.UseUnscaledTime=cloud.UseUnscaledTime=true;
                    for(int index=0;index<4;index++){bird.enabled=true;cloud.enabled=true;bird.enabled=false;cloud.enabled=false;}
                    bird.enabled=cloud.enabled=true;controlBird.UseUnscaledTime=controlCloud.UseUnscaledTime=true;Stage(6);
                }
                else if(phase==6)
                {
                    Twins();if(elapsed<0.25)return;
                    checks.Add("Repeated enable/disable resumes without recentering");checks.Add("Zero settings stay finite and stationary");
                    Require(string.IsNullOrEmpty(SessionState.GetString(Key+"Errors","")),SessionState.GetString(Key+"Errors",""));Finish(true,null);
                }
            }
            catch(Exception exception){Finish(false,exception.ToString());}
        }
        static void Twins()
        {
            foreach(var pair in new[]{new[]{bird.transform,controlBird.transform},new[]{cloud.transform,controlCloud.transform}})
                Require(Vector3.Distance(pair[0].localPosition,pair[1].localPosition)<0.002f && Quaternion.Angle(pair[0].localRotation,pair[1].localRotation)<0.05f,"Moving parent or re-enable changed a local anchor/phase.");
        }
        static void CheckFiniteAndZero()
        {
            foreach(var value in new Transform[]{bird.transform,controlBird.transform,cloud.transform,controlCloud.transform,zeroBird.transform,zeroCloud.transform,hoverBird.transform})
            {var p=value.localPosition;var q=value.localRotation;Require(Finite(p.x)&&Finite(p.y)&&Finite(p.z)&&Finite(q.x)&&Finite(q.y)&&Finite(q.z)&&Finite(q.w),"Motion produced a non-finite pose.");}
            foreach(var value in new[]{zeroBird.transform,zeroCloud.transform,hoverBird.transform})
                Require(Vector3.Distance(value.localPosition,Origin)<0.0001f && Quaternion.Angle(value.localRotation,Rotation)<0.01f,"Zero settings changed the authored pose.");
        }
        static bool Finite(float value)=>!float.IsNaN(value) && !float.IsInfinity(value);
        static void RememberPose(){birdPose=bird.transform.localPosition;cloudPose=cloud.transform.localPosition;birdRotation=bird.transform.localRotation;cloudRotation=cloud.transform.localRotation;}
        static void Frozen()=>Require(Vector3.Distance(bird.transform.localPosition,birdPose)<0.0001f && Vector3.Distance(cloud.transform.localPosition,cloudPose)<0.0001f && Quaternion.Angle(bird.transform.localRotation,birdRotation)<0.01f && Quaternion.Angle(cloud.transform.localRotation,cloudRotation)<0.01f,"Frozen motion changed pose.");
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
                string output=SessionState.GetString(Key+"Output",Path.GetFullPath("Logs/prefab-motion.json"));Directory.CreateDirectory(Path.GetDirectoryName(output));
                File.WriteAllText(output,JsonUtility.ToJson(new Evidence{Game=SessionState.GetString(Key+"Game",""),Passed=passed,Error=error,Checks=checks.ToArray(),
                    UnattachedAssetsScanned=SessionState.GetInt(Key+"Assets",0),EditorSearchErrors=SessionState.GetInt(Key+"SearchErrors",0)},true));
            }
            catch(Exception exception){passed=false;Debug.LogError("Could not write motion evidence: "+exception.Message);}
            finally
            {SessionState.SetBool(Key+"Passed",passed);SessionState.SetInt(Key+"Phase",100);if(EditorApplication.isPlaying)EditorApplication.ExitPlaymode();else Exit();}
        }
        static void Exit()
        {
            bool passed=SessionState.GetBool(Key+"Passed",false);SessionState.SetBool(Key+"Active",false);
            foreach(string name in new[]{"Game","Errors","Output","Began"})SessionState.EraseString(Key+name);
            foreach(string name in new[]{"Phase","Assets","SearchErrors"})SessionState.EraseInt(Key+name);
            SessionState.EraseFloat(Key+"TimeScale");SessionState.EraseBool(Key+"Passed");
            EditorApplication.update-=Tick;Application.logMessageReceived-=Log;EditorApplication.Exit(passed?0:1);
        }
        [Serializable]sealed class Evidence{public string Game,Error;public bool Passed;public string[] Checks;public int UnattachedAssetsScanned,EditorSearchErrors;}
    }
}
