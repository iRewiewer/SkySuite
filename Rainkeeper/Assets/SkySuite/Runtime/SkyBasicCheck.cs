using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cloudreach;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace SkySuite
{
    /// <summary>Opt-in short startup check; gameplay appearance and feel are reviewed manually.</summary>
    public sealed class SkyBasicCheck : MonoBehaviour
    {
        readonly List<string> failures=new List<string>();
        string folder;
        SkyGameBase game;
        bool finished;
        bool configurationDebugOnly;
        float began;
        Mouse virtualMouse;
        InputSettings originalSettings;
        bool rainkeeperHeadDwell, rainkeeperControllerTrigger;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Activate()
        {if(Array.Exists(Environment.GetCommandLineArgs(),a=>a=="--basic-check" || a=="--configuration-debug-check"))new GameObject("Basic startup check").AddComponent<SkyBasicCheck>();}
        IEnumerator Start()
        {
            began=Time.realtimeSinceStartup;
            configurationDebugOnly=Array.Exists(Environment.GetCommandLineArgs(),a=>a=="--configuration-debug-check");
            string scratch=Environment.GetEnvironmentVariable("SKYSUITE_SCRATCH");
            folder=Path.Combine(string.IsNullOrEmpty(scratch)?Application.temporaryCachePath:scratch,Application.productName+(configurationDebugOnly?"-configuration-debug":"-basic"));Directory.CreateDirectory(folder);
            Application.logMessageReceived+=Log;
            yield return new WaitForSecondsRealtime(2);
            game=FindFirstObjectByType<SkyGameBase>();
            if(!game || !game.WorldReady){failures.Add("Persistent world did not initialize");Finish();yield break;}
            if(configurationDebugOnly){yield return CheckConfigurationDebug();Finish();yield break;}
            if(game.Targets.Count<2)failures.Add("World did not prewarm multiple targets before Start");
            var originalTargets=game.Targets.Where(t=>t).Select(t=>t.Id).ToArray();
            var worldTransforms=game.WorldFrame.GetComponentsInChildren<Transform>();
            var positions=worldTransforms.ToDictionary(t=>t.GetInstanceID(),t=>t.position);
            yield return new WaitForSecondsRealtime(0.75f);
            if(!worldTransforms.Any(t=>t && positions.TryGetValue(t.GetInstanceID(),out var before) && Vector3.Distance(t.position,before)>0.005f))failures.Add("World scenery and targets were static behind the menu");
            if(game.Score!=0 || game.IsPlaying)failures.Add("A session started before pressing Start");
            CheckMinimalMenu("Ready","START",false);
            Capture("ready.png");
            var start=FindObjectsByType<CloudreachButton>(FindObjectsSortMode.None).FirstOrDefault(b=>b.Label && b.Label.text=="START");
            if(!start){failures.Add("Start button missing");Finish();yield break;}
            Vector3 framePosition=game.WorldFrame.position;Quaternion frameRotation=game.WorldFrame.rotation;
            start.Press();yield return null;
            if(!game.IsPlaying || game.Menu.Visible)failures.Add("Start button did not begin play and hide the menu");
            if(Vector3.Distance(framePosition,game.WorldFrame.position)>0.0001f || Quaternion.Angle(frameRotation,game.WorldFrame.rotation)>0.001f)failures.Add("Start repositioned the world");
            if(!originalTargets.Any(id=>game.Targets.Any(t=>t && t.Id==id)))failures.Add("Start replaced the persistent targets");
            game.PauseSession();
            CheckMinimalMenu("Paused","RESUME",true);
            Capture("paused.png");
            game.ResumeSession();
            if(!game.IsPlaying || game.Menu.Visible)failures.Add("Resume did not restore play and hide the minimal menu");
            if(game.GameTitle=="Cloudreach")game.InputMode=1; // Specifically exercise head dwell, independent of mouse aim.
            // Drive a real pointer ray through the existing InputSystem adapter.
            originalSettings=InputSystem.settings;InputSystem.settings=Instantiate(originalSettings);
            InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            virtualMouse=InputSystem.AddDevice<Mouse>("Basic check mouse");
            if(game.GameTitle=="Rainkeeper")yield return ExerciseRainkeeperSelections();
            else
            {
                double until=Time.realtimeSinceStartupAsDouble+7;
                while(game.Score==0 && Time.realtimeSinceStartupAsDouble<until)
                {
                    var candidates=game.Targets.Where(t=>t && !t.Marked && Vector3.Angle(game.Input.Head.transform.forward,t.transform.position-game.Input.Head.transform.position)<38);
                    var target=candidates.OrderBy(t=>Mathf.Abs(game.WorldFrame.InverseTransformPoint(t.transform.position).x)).FirstOrDefault();
                    if(target)
                    {
                        if(game.GameTitle=="Cloudreach")game.Input.SetDesktopLookDirection(target.transform.position-game.Input.Head.transform.position);
                        var screen=game.Input.Head.WorldToScreenPoint(target.transform.position);
                        InputSystem.QueueStateEvent(virtualMouse,new MouseState{position=new Vector2(screen.x,screen.y)});
                        yield return null;
                        InputSystem.QueueStateEvent(virtualMouse,new MouseState{position=new Vector2(screen.x,screen.y)}.WithButton(MouseButton.Left));
                    }
                    yield return new WaitForSecondsRealtime(0.12f);
                }
                if(game.Score==0)failures.Add("No target responded to trigger or dwell during the brief check");
            }
            Capture("playing.png");
            game.EndSession("BasicCheckComplete");yield return new WaitForSecondsRealtime(0.8f);
            if(game.IsPlaying || !game.Menu.Visible)failures.Add("End did not return to the menu");
            CheckMinimalMenu("Session complete","START",false);
            Capture("results.png");Finish();
        }
        void Update(){if(!finished && Time.realtimeSinceStartup-began>(game && game.GameTitle=="Rainkeeper"?35:25)){failures.Add("Basic check timeout");Finish();}}
        IEnumerator ExerciseRainkeeperSelections()
        {
            var timing=game.GetType().GetMethod("IsTimingWindow");
            var remaining=game.GetType().GetMethod("TimingWindowSecondsRemaining");
            if(timing==null || remaining==null)
            {failures.Add("Rainkeeper timing availability helper missing");yield break;}
            double deadline=Time.realtimeSinceStartupAsDouble+20;
            double dwellDeadline=Math.Min(deadline,Time.realtimeSinceStartupAsDouble+13);
            int beforeDwell=game.Score;
            game.InputMode=1;
            ReleaseMouse();yield return null;
            SkyTarget tracked=null;
            while(game.Score==beforeDwell && Time.realtimeSinceStartupAsDouble<dwellDeadline)
            {
                if(!tracked || tracked.Marked || !(bool)timing.Invoke(game,new object[]{tracked}))
                    tracked=FindRainkeeperTarget(timing,remaining,game.DwellSeconds+0.35f);
                if(tracked)
                    game.Input.SetDesktopLookDirection(tracked.transform.position-game.Input.Head.transform.position);
                // Keep the controller released: any award in this phase must come from the head reticle.
                ReleaseMouse();
                yield return null;
            }
            rainkeeperHeadDwell=game.Score>beforeDwell;
            if(!rainkeeperHeadDwell)failures.Add("Rainkeeper head-reticle dwell did not water a garden in a valid gold window");

            int beforeTrigger=game.Score;
            game.InputMode=0;
            ReleaseMouse();yield return null;
            while(game.Score==beforeTrigger && Time.realtimeSinceStartupAsDouble<deadline)
            {
                var target=FindRainkeeperTarget(timing,remaining,0.30f);
                if(!target){yield return null;continue;}
                // Offset the centre reticle while preserving a clear view of the cloud for mouse pointing.
                Vector3 direction=target.transform.position-game.Input.Head.transform.position;
                game.Input.SetDesktopLookDirection(Quaternion.AngleAxis(15f,Vector3.up)*direction);
                ReleaseMouse();yield return null;
                if(!target || target.Marked || !(bool)timing.Invoke(game,new object[]{target}))continue;
                var screen=game.Input.Head.WorldToScreenPoint(target.transform.position);
                var mousePosition=new Vector2(screen.x,screen.y);
                InputSystem.QueueStateEvent(virtualMouse,new MouseState{position=mousePosition});
                yield return null;
                if(!target || target.Marked || !(bool)timing.Invoke(game,new object[]{target}))continue;
                InputSystem.QueueStateEvent(virtualMouse,new MouseState{position=mousePosition}.WithButton(MouseButton.Left));
                yield return null;
                ReleaseMouse(mousePosition);yield return null;
            }
            rainkeeperControllerTrigger=game.Score>beforeTrigger;
            if(!rainkeeperControllerTrigger)failures.Add("Rainkeeper controller trigger did not water a garden in a valid gold window");
            ReleaseMouse();yield return null;
            Debug.Log("SKYSUITE_RAINKEEPER_INPUTS headDwell="+rainkeeperHeadDwell+" controllerTrigger="+rainkeeperControllerTrigger);
        }
        SkyTarget FindRainkeeperTarget(System.Reflection.MethodInfo timing,System.Reflection.MethodInfo remaining,float minimumSeconds)
        {
            var head=game.Input.Head.transform;
            return game.Targets.Where(target=>target && !target.Marked && (bool)timing.Invoke(game,new object[]{target}) &&
                Convert.ToSingle(remaining.Invoke(game,new object[]{target}))>=minimumSeconds && HasClearRay(target))
                .OrderBy(target=>Vector3.Angle(head.forward,target.transform.position-head.position)).FirstOrDefault();
        }
        bool HasClearRay(SkyTarget target)
        {
            var head=game.Input.Head.transform;Vector3 direction=target.transform.position-head.position;
            return Physics.Raycast(head.position,direction.normalized,out var hit,direction.magnitude+1f,1<<9) &&
                hit.collider.GetComponentInParent<SkyTarget>()==target;
        }
        void ReleaseMouse(Vector2 position=default)
        {InputSystem.QueueStateEvent(virtualMouse,new MouseState{position=position});}
        void Capture(string name)
        {
            var camera=game.Input.Head;var texture=new RenderTexture(1440,900,24);var previous=camera.targetTexture;var active=RenderTexture.active;
            try{camera.targetTexture=texture;camera.Render();RenderTexture.active=texture;var png=new Texture2D(1440,900,TextureFormat.RGB24,false);png.ReadPixels(new Rect(0,0,1440,900),0,0);png.Apply();File.WriteAllBytes(Path.Combine(folder,name),png.EncodeToPNG());Destroy(png);}
            finally{camera.targetTexture=previous;RenderTexture.active=active;texture.Release();Destroy(texture);}
        }
        IEnumerator CheckConfigurationDebug()
        {
            if(game.State!=SkySessionState.Ready || game.IsPlaying)failures.Add("Configuration check did not start Ready");
            CheckDebugPanel(true,true,"73","1.7");
            CheckMinimalMenu("Ready","START",false);
            Capture("debug-ready.png");
            if(!ApplyDebugSettings("{\"showConfigurationDebug\":false}"))yield break;
            yield return null;
            CheckDebugPanel(false,false);
            if(!ApplyDebugSettings("{\"showConfigurationDebug\":true,\"durationSeconds\":91,\"dwellSeconds\":1.2,\"difficulty\":0}"))yield break;
            yield return null;
            CheckDebugPanel(true,true,"91","1.2");
            if(Mathf.Abs(game.SessionDuration-91)>0.001f || Mathf.Abs(game.DwellSeconds-1.2f)>0.001f)failures.Add("Debug configuration did not apply the new values");
            game.StartSession();yield return null;
            if(!game.IsPlaying || game.Menu.Visible)failures.Add("Debug check did not enter Playing");
            CheckDebugPanel(false,true);
            CheckDebugConfigureLocked();
            game.PauseSession();yield return null;
            if(game.State!=SkySessionState.Paused)failures.Add("Debug check did not enter Paused");
            CheckDebugPanel(false,true);
            CheckMinimalMenu("Paused","RESUME",true);
            CheckDebugConfigureLocked();
            Capture("debug-paused.png");
            game.ResumeSession();yield return null;
            CheckDebugPanel(false,true);
            game.EndSession("ConfigurationDebugCheck");yield return null;
            CheckDebugPanel(true,true,"91","1.2");
            float until=Time.realtimeSinceStartup+10;
            while(!game.CanConfigure && Time.realtimeSinceStartup<until)yield return null;
            if(!game.CanConfigure){failures.Add("Configuration debug check export did not finish");yield break;}
            if(!ApplyDebugSettings("{\"showConfigurationDebug\":false}"))yield break;
            yield return null;
            CheckDebugPanel(false,false);
            if(!ApplyDebugSettings("{\"showConfigurationDebug\":true,\"durationSeconds\":73,\"dwellSeconds\":1.7}"))yield break;
            yield return null;
            CheckDebugPanel(true,true,"73","1.7");
            CheckMinimalMenu("Session complete","START",false);
            Capture("debug-results.png");
        }
        bool ApplyDebugSettings(string json)
        {
            try{game.Configure(Newtonsoft.Json.Linq.JObject.Parse(json));return true;}
            catch(Exception exception){failures.Add("Debug settings update failed: "+exception.Message);return false;}
        }
        void CheckDebugConfigureLocked()
        {
            try{game.Configure(Newtonsoft.Json.Linq.JObject.Parse("{\"showConfigurationDebug\":false}"));failures.Add("Debug setting changed during "+game.State);}
            catch(InvalidOperationException){}
            catch(Exception exception){failures.Add("Unexpected debug lock error: "+exception.Message);}
            if(!game.ShowConfigurationDebug)failures.Add("Rejected debug change mutated the enabled flag");
        }
        void CheckDebugPanel(bool visible,bool enabled,params string[] fragments)
        {
            if(game.ShowConfigurationDebug!=enabled)failures.Add("Applied debug flag differs from the expected value");
            var value=SkyLaunchSettings.Snapshot(game)["showConfigurationDebug"];
            if(value==null || value.Type!=Newtonsoft.Json.Linq.JTokenType.Boolean || (bool)value!=enabled)failures.Add("State settings lost the debug flag");
            if(!game.Menu || !game.Menu.DebugPanel){failures.Add("Configuration debug panel is missing");return;}
            var panel=game.Menu.DebugPanel;
            if(panel.gameObject.activeInHierarchy!=visible)failures.Add("Configuration debug visibility is wrong in "+game.State);
            if(panel.GetComponentsInChildren<Collider>(true).Length!=0 || panel.GetComponentsInChildren<CloudreachButton>(true).Length!=0 ||
                panel.GetComponentsInChildren<UnityEngine.UI.Selectable>(true).Length!=0)failures.Add("Configuration debug panel contains interactive controls");
            if(!visible)return;
            string readout=game.Menu.DebugConfigurationText??"";
            string rendered=string.Join("\n",panel.GetComponentsInChildren<TMPro.TMP_Text>(false).Select(text=>text.text));
            if(string.IsNullOrWhiteSpace(readout) || string.IsNullOrWhiteSpace(rendered))failures.Add("Visible configuration debug panel has no text");
            foreach(string fragment in fragments)
                if(readout.IndexOf(fragment,StringComparison.OrdinalIgnoreCase)<0 || rendered.IndexOf(fragment,StringComparison.OrdinalIgnoreCase)<0)
                    failures.Add("Configuration debug readout is stale or missing applied value "+fragment);
        }
        void CheckMinimalMenu(string stateLabel,string primaryLabel,bool paused)
        {
            if(!game.Menu || !game.Menu.Panel || !game.Menu.Visible){failures.Add("Minimal menu is missing for "+stateLabel);return;}
            var expected=paused?new[]{stateLabel,primaryLabel,"END SESSION","EXIT GAME"}:new[]{stateLabel,primaryLabel,"EXIT GAME"};
            var labels=game.Menu.Panel.GetComponentsInChildren<TMPro.TMP_Text>(false).Where(text=>!game.Menu.DebugPanel || !text.transform.IsChildOf(game.Menu.DebugPanel)).Select(text=>text.text.Trim()).Where(text=>text.Length>0).ToArray();
            if(labels.Length!=expected.Length || expected.Any(label=>labels.Count(actual=>string.Equals(actual,label,StringComparison.OrdinalIgnoreCase))!=1))
                failures.Add("Unexpected minimal menu labels for "+stateLabel+": "+string.Join(" | ",labels));
            int buttons=game.Menu.Panel.GetComponentsInChildren<CloudreachButton>(false).Length;
            if(buttons!=(paused?3:2))failures.Add("Unexpected minimal menu button count for "+stateLabel+": "+buttons);
        }
        void Log(string message,string stack,LogType type)
        {if(type==LogType.Exception || type==LogType.Error || type==LogType.Assert)failures.Add(message);}
        void Finish()
        {
            if(finished)return;finished=true;Application.logMessageReceived-=Log;
            if(virtualMouse!=null)InputSystem.RemoveDevice(virtualMouse);
            if(originalSettings){var temporary=InputSystem.settings;InputSystem.settings=originalSettings;Destroy(temporary);}
            if(folder!=null)File.WriteAllText(Path.Combine(folder,"result.json"),CloudreachSerialization.ToJson(new{Passed=failures.Count==0,Failures=failures,Game=Application.productName,Score=game?game.Score:0,RainkeeperHeadDwell=rainkeeperHeadDwell,RainkeeperControllerTrigger=rainkeeperControllerTrigger,
                Checks=configurationDebugOnly?"Configuration debug: applied launch values; read-only Ready/Results panel; toggles between rounds; hidden while Playing/Paused; current applied values after configuration updates.":"World initializes and moves before Start; Start button hides menu without replacing world; pointer/gaze selection awards points; End restores menu.",CompletedUtc=DateTime.UtcNow}));
            Debug.Log("SKYSUITE_BASIC "+(failures.Count==0?"PASSED":"FAILED: "+string.Join("; ",failures)));
            Application.Quit(failures.Count==0?0:2);
        }
    }
}
