using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Cloudreach
{
    /// <summary>Opt-in end-to-end simulation. Runs the real pointer, physics, session and export paths.</summary>
    public sealed class CloudreachSmoke : MonoBehaviour
    {
        readonly List<string> failures=new List<string>();
        readonly List<string> editorWarnings=new List<string>();
        string output;
        Mouse mouse;
        Keyboard keyboard;
        InputSettings originalInputSettings;
        CloudreachGame game;
        bool completed;
        double beganAt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Activate()
        {
            bool requested=Array.Exists(Environment.GetCommandLineArgs(),a=>a=="--cloudreach-smoke");
            #if UNITY_EDITOR
            requested|=UnityEditor.SessionState.GetBool("CloudreachSmoke",false);
            #endif
            if(requested)new GameObject("Cloudreach / automated simulation").AddComponent<CloudreachSmoke>();
        }

        IEnumerator Start()
        {
            beganAt=Time.realtimeSinceStartupAsDouble;
            output=Path.Combine(Path.GetDirectoryName(Application.dataPath),"TestResults","Smoke");
            Directory.CreateDirectory(output);
            Application.logMessageReceived+=Log;
            yield return new WaitForSecondsRealtime(1.6f);
            game=FindFirstObjectByType<CloudreachGame>();
            if(!game){failures.Add("Main scene contains no CloudreachGame");Finish();yield break;}
            if(game.Input.IsXR){failures.Add("Smoke test requires --desktop to avoid synthetic input in a headset");Finish();yield break;}
            // Headless editor runs have no focused Game View. Clone settings so this opt-in
            // scenario receives virtual device events without changing the project's input policy.
            originalInputSettings=InputSystem.settings;
            InputSystem.settings=Instantiate(originalInputSettings);
            InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            mouse=InputSystem.AddDevice<Mouse>("Cloudreach verification mouse");
            keyboard=InputSystem.AddDevice<Keyboard>("Cloudreach verification keyboard");
            AimAway();yield return null;
            Capture("01-ready.png");
            game.SessionDuration=18;game.OverrideExercise=true;game.TargetLifetime=2.5f;game.SpawnDelay=0.3f;game.DwellDuration=0.5f;game.MaxActiveTargets=1;game.Mode=SelectionMode.Both;
            game.ReportFolder=Path.Combine(output,"Reports");
            game.BeginSession();
            yield return new WaitForSecondsRealtime(1.5f);
            if(game.ApproachingCount==0 || game.Engine.Stats.TotalSpawned!=0)failures.Add("Distant approaches were missing or counted as selectable targets");
            foreach(var arrival in FindObjectsByType<CloudTarget>(FindObjectsSortMode.None))
                if(arrival.GetComponentsInChildren<Collider>().Any(c=>c.enabled))failures.Add("An approaching cloud was selectable before reaching the exercise area");
            Capture("04-approaching.png");
            double timeout=Time.realtimeSinceStartupAsDouble+6;
            while(game.ActiveTargets.Count==0 && Time.realtimeSinceStartupAsDouble<timeout)yield return null;
            if(game.ActiveTargets.Count==0){failures.Add("No target spawned");Finish();yield break;}
            Capture("02-playing.png");
            var first=game.ActiveTargets.Values.First();
            Aim(first.transform.position,false);yield return null;yield return null;
            Aim(first.transform.position,true);yield return null;yield return null;
            AimAway();
            if(game.Engine.Stats.TriggerSelections!=1)failures.Add("Trigger path did not select exactly one target");
            timeout=Time.realtimeSinceStartupAsDouble+6;
            while((game.ActiveTargets.Count==0 || game.ActiveTargets.Values.Any(t=>t.Record.Outcome!=CloudOutcome.Active)) && Time.realtimeSinceStartupAsDouble<timeout)yield return null;
            if(game.ActiveTargets.Count>0)
            {
                var second=game.ActiveTargets.Values.First();
                double until=Time.realtimeSinceStartupAsDouble+0.7;
                while(Time.realtimeSinceStartupAsDouble<until){if(second)Aim(second.transform.position,false);yield return null;}
            }
            AimAway();
            if(game.Engine.Stats.DwellSelections!=1)failures.Add("Dwell path did not select exactly one target");
            Vector3 anchorPosition=game.SpawnAnchor.position;Quaternion anchorRotation=game.SpawnAnchor.rotation;
            Quaternion headBefore=game.Input.Head.transform.rotation;
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.D));yield return new WaitForSecondsRealtime(0.15f);
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return null;
            if(Quaternion.Angle(headBefore,game.Input.Head.transform.rotation)<1)failures.Add("Injected look input did not move the head; calibration stability test is inconclusive");
            if(Vector3.Distance(anchorPosition,game.SpawnAnchor.position)>0.00001f || Quaternion.Angle(anchorRotation,game.SpawnAnchor.rotation)>0.001f)failures.Add("Head motion changed calibrated anchor");
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.A));yield return new WaitForSecondsRealtime(0.15f);
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());AimAway();
            timeout=Time.realtimeSinceStartupAsDouble+15;
            bool checkedDeparture=false;
            while(game.IsRunning && Time.realtimeSinceStartupAsDouble<timeout)
            {
                var expired=game.Engine.Record.CloudResults.FirstOrDefault(c=>c.Outcome==CloudOutcome.Expired);
                if(!checkedDeparture && expired!=null)
                {
                    checkedDeparture=true;
                    var visual=FindObjectsByType<CloudTarget>(FindObjectsSortMode.None).FirstOrDefault(c=>c.Record.CloudId==expired.CloudId);
                    if(!visual)failures.Add("Expired cloud vanished instead of departing");
                    else
                    {
                        Vector3 before=visual.transform.position;
                        yield return new WaitForSecondsRealtime(0.6f);
                        if(!visual || Vector3.Distance(before,visual.transform.position)<0.03f)failures.Add("Expired cloud did not keep flying out");
                        else if(visual.GetComponentsInChildren<Collider>().Any(c=>c.enabled))failures.Add("Departing cloud remained selectable after expiry");
                        Capture("05-departing.png");
                    }
                }
                yield return null;
            }
            if(game.IsRunning){failures.Add("Timer did not end the session");game.EndSession("SmokeTimeout");}
            var stats=game.Engine.Stats;
            if(stats.ExpiredCount<1)failures.Add("No cloud expired during the simulation");
            if(stats.CancelledCount<1)failures.Add("No cloud was cancelled at the session cutoff");
            if(stats.TotalSpawned!=stats.SelectedCount+stats.ExpiredCount+stats.CancelledCount)failures.Add("Final outcome totals do not reconcile");
            double expected=stats.SelectedCount*100.0/(stats.SelectedCount+stats.ExpiredCount);
            if(!stats.AccuracyPercent.HasValue || Math.Abs(expected-stats.AccuracyPercent.Value)>0.000001)failures.Add("Accuracy included a cancelled cloud or used an incorrect denominator");
            string frozen=CloudreachSerialization.ToJson(game.Engine.Record);
            game.Engine.Tick(100);game.Engine.Log("LateInput",100);game.EndSession();yield return new WaitForSecondsRealtime(1);
            if(frozen!=CloudreachSerialization.ToJson(game.Engine.Record))failures.Add("Final data changed after the deadline");
            timeout=Time.realtimeSinceStartupAsDouble+15;
            while(string.IsNullOrWhiteSpace(game.LastReportPath) && Time.realtimeSinceStartupAsDouble<timeout)yield return null;
            if(string.IsNullOrWhiteSpace(game.LastReportPath) || !File.Exists(game.LastReportPath))failures.Add("HTML report was not exported");
            Capture("03-results.png");
            // Exercise all posture/difficulty combinations through the actual MonoBehaviour start/end path.
            game.OverrideExercise=false;
            for(int p=0;p<3;p++)
            {
                if((int)game.Posture!=p)game.CyclePosture();
                for(int d=0;d<3;d++)
                {
                    game.DifficultyIndex=d;game.BeginSession();yield return null;
                    if(!game.IsRunning)failures.Add("Profile combination failed: "+p+"/"+d);
                    else
                    {
                        if(Quaternion.Angle(game.Calibration.Rotation,game.Input.Head.transform.rotation)>0.1)failures.Add("Full orientation lost at calibration");
                        timeout=Time.realtimeSinceStartupAsDouble+6;
                        while(game.ActiveTargets.Count==0 && Time.realtimeSinceStartupAsDouble<timeout)yield return null;
                        if(game.ActiveTargets.Count==0)failures.Add("Profile did not spawn a target: "+p+"/"+d);
                        else
                        {
                            var moving=game.ActiveTargets.Values.First();Vector3 before=moving.transform.position;
                            timeout=Time.realtimeSinceStartupAsDouble+game.Engine.Record.ResolvedSettings.SpawnDelay+2;
                            while(game.ActiveTargets.Count<2 && Time.realtimeSinceStartupAsDouble<timeout){AimAway();yield return null;}
                            if(game.ActiveTargets.Count<2)failures.Add("Cloud stream waited for selection instead of admitting overlapping targets: "+p+"/"+d);
                            if(moving && Vector3.Distance(before,moving.transform.position)<0.02f)failures.Add("Cloud did not fly through the exercise area: "+p+"/"+d);
                            if(game.ActiveTargets.Count+game.ApproachingCount>game.Engine.Record.ResolvedSettings.MaxActiveTargets)failures.Add("Cloud stream exceeded reserved capacity");
                        }
                        if(Math.Abs(game.Engine.Record.ResolvedSettings.TargetLifetime-game.Difficulties[d].TargetLifetime*game.Postures[p].LifetimeMultiplier)>0.001)failures.Add("Profile resolved the wrong lifetime: "+p+"/"+d);
                        if(d==0)Capture("profile-"+game.Posture+".png");
                        game.EndSession("ProfileSmokeCheck");
                    }
                    timeout=Time.realtimeSinceStartupAsDouble+10;
                    while(string.IsNullOrWhiteSpace(game.LastReportPath) && Time.realtimeSinceStartupAsDouble<timeout)yield return null;
                }
            }
            Finish();
        }

        void Aim(Vector3 world,bool click)
        {
            var screen=game.Input.Head.WorldToScreenPoint(world);
            var state=new MouseState{position=new Vector2(screen.x,screen.y)};
            if(click)state=state.WithButton(MouseButton.Left);
            InputSystem.QueueStateEvent(mouse,state);
        }
        void Update()
        {
            if(!completed && output!=null && Time.realtimeSinceStartupAsDouble-beganAt>140)
            {failures.Add("Smoke watchdog timed out; inspect the runtime log");Finish();}
        }
        void AimAway(){InputSystem.QueueStateEvent(mouse,new MouseState{position=new Vector2(2,2)});}
        void Capture(string name)
        {
            var camera=game.Input.Head;
            var rt=new RenderTexture(1440,900,24);var oldTarget=camera.targetTexture;var oldActive=RenderTexture.active;
            try{camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;var tex=new Texture2D(1440,900,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1440,900),0,0);tex.Apply();File.WriteAllBytes(Path.Combine(output,name),tex.EncodeToPNG());Destroy(tex);}
            finally{camera.targetTexture=oldTarget;RenderTexture.active=oldActive;rt.Release();Destroy(rt);}
        }
        void Log(string condition,string stack,LogType type)
        {
            if(type!=LogType.Error && type!=LogType.Exception && type!=LogType.Assert)return;
            // Unity 6.3's editor search-index startup can throw independently of the player loop.
            // Retain this observed editor-only failure separately; every gameplay error still fails.
            if(stack.Contains("UnityEditor.Search.SearchDatabase") && !stack.Contains("Cloudreach.")){editorWarnings.Add(condition);return;}
            failures.Add(condition);
        }
        void Finish()
        {
            if(completed)return;completed=true;
            Application.logMessageReceived-=Log;
            try{if(game && game.Engine?.Record!=null)File.WriteAllText(Path.Combine(output,"last-session-debug.json"),CloudreachSerialization.ToJson(game.Engine.Record));}
            catch(Exception e){failures.Add("Diagnostic record export failed: "+e.Message);}
            if(mouse!=null)InputSystem.RemoveDevice(mouse);if(keyboard!=null)InputSystem.RemoveDevice(keyboard);
            if(originalInputSettings){var temporary=InputSystem.settings;InputSystem.settings=originalInputSettings;Destroy(temporary);}
            File.WriteAllText(Path.Combine(output,"smoke-result.json"),CloudreachSerialization.ToJson(new {Passed=failures.Count==0,Failures=failures,EditorWarnings=editorWarnings,InputSource="DesktopSimulation",CompletedUtc=DateTime.UtcNow,Checks="Synthetic mouse/keyboard through runtime input and physics; noninteractive distant approach; overlapping arrivals without clicks; moving targets in all nine profiles; trigger and dwell; noninteractive fly-out after expiry; deadline cancellation; frozen results; report export; stable calibration."}));
            Debug.Log("CLOUDREACH_SMOKE "+(failures.Count==0?"PASSED":"FAILED: "+string.Join("; ",failures)));
            #if UNITY_EDITOR
            UnityEditor.SessionState.SetBool("CloudreachSmoke",false);
            if(Application.isBatchMode)UnityEditor.EditorApplication.Exit(failures.Count==0?0:2);else UnityEditor.EditorApplication.isPlaying=false;
            #else
            Application.Quit(failures.Count==0?0:2);
            #endif
        }
    }
}
