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
        bool cloudControlsOnly,cloudHeadDwell,cloudControllerTrigger;
        double headMarkSeconds,triggerMarkSeconds,measuredCloudSpeed;
        float began;
        Mouse virtualMouse;
        InputSettings originalSettings;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Activate()
        {if(Array.Exists(Environment.GetCommandLineArgs(),a=>a=="--basic-check" || a=="--configuration-debug-check" || a=="--cloudreach-controls-check"))new GameObject("Basic startup check").AddComponent<SkyBasicCheck>();}
        IEnumerator Start()
        {
            began=Time.realtimeSinceStartup;
            configurationDebugOnly=Array.Exists(Environment.GetCommandLineArgs(),a=>a=="--configuration-debug-check");
            cloudControlsOnly=Array.Exists(Environment.GetCommandLineArgs(),a=>a=="--cloudreach-controls-check");
            string scratch=Environment.GetEnvironmentVariable("SKYSUITE_SCRATCH");
            folder=Path.Combine(string.IsNullOrEmpty(scratch)?Application.temporaryCachePath:scratch,Application.productName+(cloudControlsOnly?"-cloud-controls":configurationDebugOnly?"-configuration-debug":"-basic"));Directory.CreateDirectory(folder);
            Application.logMessageReceived+=Log;
            yield return new WaitForSecondsRealtime(2);
            game=FindFirstObjectByType<SkyGameBase>();
            if(!game || !game.WorldReady){failures.Add("Persistent world did not initialize");Finish();yield break;}
            if(cloudControlsOnly){yield return CheckCloudreachControls();Finish();yield break;}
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
            double until=Time.realtimeSinceStartupAsDouble+7;
            while(game.Score==0 && Time.realtimeSinceStartupAsDouble<until)
            {
                var candidates=game.Targets.Where(t=>t && !t.Marked && Vector3.Angle(game.Input.Head.transform.forward,t.transform.position-game.Input.Head.transform.position)<38);
                var target=candidates.OrderBy(t=>Mathf.Abs(game.WorldFrame.InverseTransformPoint(t.transform.position).x)).FirstOrDefault();
                if(game.GameTitle=="Rainkeeper")
                {
                    var timing=game.GetType().GetMethod("IsTimingWindow");
                    target=candidates.FirstOrDefault(t=>timing!=null && (bool)timing.Invoke(game,new object[]{t}));
                }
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
            Capture("playing.png");
            game.EndSession("BasicCheckComplete");yield return new WaitForSecondsRealtime(0.8f);
            if(game.IsPlaying || !game.Menu.Visible)failures.Add("End did not return to the menu");
            CheckMinimalMenu("Session complete","START",false);
            Capture("results.png");Finish();
        }
        void Update(){if(!finished && Time.realtimeSinceStartup-began>(cloudControlsOnly?45:25)){failures.Add("Basic check timeout");Finish();}}
        void Capture(string name)
        {
            var camera=game.Input.Head;var texture=new RenderTexture(1440,900,24);var previous=camera.targetTexture;var active=RenderTexture.active;
            try{camera.targetTexture=texture;camera.Render();RenderTexture.active=texture;var png=new Texture2D(1440,900,TextureFormat.RGB24,false);png.ReadPixels(new Rect(0,0,1440,900),0,0);png.Apply();File.WriteAllBytes(Path.Combine(folder,name),png.EncodeToPNG());Destroy(png);}
            finally{camera.targetTexture=previous;RenderTexture.active=active;texture.Release();Destroy(texture);}
        }
        SkyTarget[] CloudTargets()=>game.Targets.Where(target=>target && target.Kind=="PassingCloud").ToArray();
        void CheckCloudSnapshot(float speed,float size,int count,string tint,string direction,bool score)
        {
            var settings=SkyLaunchSettings.Snapshot(game);
            if(!Mathf.Approximately((float?)settings["cloudSpeed"]??float.NaN,speed) ||
                !Mathf.Approximately((float?)settings["cloudSize"]??float.NaN,size) || (int?)settings["cloudCount"]!=count ||
                !string.Equals((string)settings["cloudTint"],tint,StringComparison.OrdinalIgnoreCase) ||
                (string)settings["cloudDirection"]!=direction || (bool?)settings["showPlayerScore"]!=score)
                failures.Add("Applied Cloudreach settings differ from the requested values: "+settings);
            var targets=CloudTargets();
            if(targets.Length!=count || targets.Select(target=>target.Id).Distinct().Count()!=count)failures.Add("Cloud density/count or target IDs are wrong");
            foreach(var target in targets)
                if(Vector3.Distance(target.transform.localScale,Vector3.one*size)>0.001f)failures.Add("Cloud size did not reach the real target transform");
            Color expected;ColorUtility.TryParseHtmlString(tint,out expected);
            foreach(var target in targets.Where(target=>!target.Marked))
            {
                var renderer=target.GetComponentInChildren<Renderer>();
                if(!renderer){failures.Add("Cloud has no rendered geometry");continue;}
                var block=new MaterialPropertyBlock();renderer.GetPropertyBlock(block);var actual=block.GetColor("_Color");
                if(Mathf.Abs(actual.r-expected.r)>0.01f || Mathf.Abs(actual.g-expected.g)>0.01f || Mathf.Abs(actual.b-expected.b)>0.01f)
                    failures.Add("Cloud tint did not reach the rendered material");
            }
        }
        void CheckPlayerScore(bool visible)
        {
            var property=game.GetType().GetProperty("PlayerScorePanel");
            var panel=property?.GetValue(game) as Transform;
            if(!panel){failures.Add("Cloudreach player score panel is missing");return;}
            if(panel.gameObject.activeInHierarchy!=visible)failures.Add("Player score visibility is wrong in "+game.State);
            if(panel.GetComponentsInChildren<Collider>(true).Length!=0)failures.Add("Player score obstructs pointing with a collider");
            if(visible && !panel.GetComponentsInChildren<TMPro.TMP_Text>(false).Any(text=>text.text=="Score: "+game.Score))
                failures.Add("Player score text does not match the recorded score");
        }
        IEnumerator SampleCloudMotion(SkyTarget target,string direction,float speed)
        {
            Vector3 before=target.transform.localPosition;float worldBefore=game.WorldTime;
            var all=CloudTargets().ToDictionary(item=>item.Id,item=>item.transform.localPosition);
            yield return new WaitForSecondsRealtime(0.25f);
            float seconds=game.WorldTime-worldBefore;Vector3 velocity=(target.transform.localPosition-before)/Mathf.Max(0.001f,seconds);
            float component=direction=="FromTop"?-velocity.y:direction=="FromBottom"?velocity.y:direction=="FromRight"?-velocity.x:Mathf.Abs(velocity.x);
            if(Mathf.Abs(component-speed)>0.025f)failures.Add("Cloud absolute speed/source direction is wrong for "+direction+": "+velocity);
            if(direction=="FromLeft" && velocity.x<=0)failures.Add("FromLeft clouds did not travel right");
            if(direction=="Both")
            {
                var steps=CloudTargets().Where(item=>all.ContainsKey(item.Id)).Select(item=>item.transform.localPosition.x-all[item.Id].x).ToArray();
                if(!steps.Any(step=>step>0.005f) || !steps.Any(step=>step< -0.005f))failures.Add("Both directions did not include left and right motion");
            }
            measuredCloudSpeed=component;
        }
        void RejectCloudSettings(string json)
        {
            string before=SkyLaunchSettings.Snapshot(game).ToString(Newtonsoft.Json.Formatting.None);
            try{game.Configure(Newtonsoft.Json.Linq.JObject.Parse(json));failures.Add("Invalid or locked cloud settings were accepted: "+json);}
            catch(ArgumentException){}
            catch(InvalidOperationException){}
            if(before!=SkyLaunchSettings.Snapshot(game).ToString(Newtonsoft.Json.Formatting.None))failures.Add("Rejected cloud settings partially mutated applied values");
        }
        IEnumerator CheckCloudreachControls()
        {
            if(game.Input.IsXR){failures.Add("Cloudreach controls check requires --desktop");yield break;}
            CheckCloudSnapshot(0.24f,1.3f,8,"#88AACC","FromLeft",true);
            if(Mathf.Abs(game.DwellSeconds-2.6f)>0.001f)failures.Add("Cloudreach mark time above two seconds was not applied");
            CheckPlayerScore(false);Capture("cloud-controls-ready.png");
            var initial=CloudTargets();if(initial.Length<2)yield break;
            var moving=initial.OrderBy(target=>target.transform.localPosition.sqrMagnitude).First();
            yield return SampleCloudMotion(moving,"FromLeft",0.24f);
            RejectCloudSettings("{\"cloudCount\":10,\"cloudSpeed\":0}");
            RejectCloudSettings("{\"cloudTint\":\"invalid\"}");
            RejectCloudSettings("{\"cloudCount\":3}");
            RejectCloudSettings("{\"cloudDirection\":\"Sideways\"}");
            RejectCloudSettings("{\"dwellSeconds\":0.49}");
            RejectCloudSettings("{\"dwellSeconds\":5.01}");
            if(!ApplyDebugSettings("{\"dwellSeconds\":0.5}"))yield break;
            if(Mathf.Abs(game.DwellSeconds-0.5f)>0.001f)failures.Add("Minimum Cloudreach mark time was not applied");
            if(!ApplyDebugSettings("{\"dwellSeconds\":5}"))yield break;
            if(Mathf.Abs(game.DwellSeconds-5)>0.001f)failures.Add("Maximum Cloudreach mark time was not applied");
            if(!ApplyDebugSettings("{\"dwellSeconds\":2.6}"))yield break;
            originalSettings=InputSystem.settings;InputSystem.settings=Instantiate(originalSettings);
            InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            virtualMouse=InputSystem.AddDevice<Mouse>("Cloudreach controls check mouse");
            InputSystem.QueueStateEvent(virtualMouse,new MouseState{position=new Vector2(-1000,-1000)});
            game.StartSession();yield return null;CheckPlayerScore(true);
            var marked=CloudTargets().Where(target=>!target.Marked).OrderBy(target=>Vector3.Angle(game.Input.Head.transform.forward,target.transform.position-game.Input.Head.transform.position)).First();
            int beforeScore=game.Score;double aimedSince=Time.realtimeSinceStartupAsDouble;double markDeadline=aimedSince+game.DwellSeconds+2;
            while(!marked.Marked && Time.realtimeSinceStartupAsDouble<markDeadline)
            {
                game.Input.SetDesktopLookDirection(marked.transform.position-game.Input.Head.transform.position);
                yield return null;
                if(marked.Marked && Time.realtimeSinceStartupAsDouble-aimedSince<game.DwellSeconds*0.85f)failures.Add("Head marking completed before the configured dwell threshold");
            }
            headMarkSeconds=Time.realtimeSinceStartupAsDouble-aimedSince;
            cloudHeadDwell=marked.Marked && game.Score==beforeScore+10;
            if(!cloudHeadDwell)failures.Add("Configured head mark time did not produce one cloud mark");
            CheckPlayerScore(true);Capture("cloud-controls-playing.png");
            RejectCloudSettings("{\"cloudSize\":0.8}");
            game.PauseSession();yield return null;CheckPlayerScore(true);
            RejectCloudSettings("{\"showPlayerScore\":false}");
            game.ResumeSession();game.EndSession("CloudreachControlsCheck");yield return null;CheckPlayerScore(false);
            float until=Time.realtimeSinceStartup+10;
            while(!game.CanConfigure && Time.realtimeSinceStartup<until)yield return null;
            if(!game.CanConfigure){failures.Add("Cloud controls export did not finish");yield break;}
            var survivors=CloudTargets().ToDictionary(target=>target.Id,target=>target.transform.position);
            var framePosition=game.WorldFrame.position;var frameRotation=game.WorldFrame.rotation;
            var sized=CloudTargets().First(target=>!target.Marked);float oldExtent=SkyArt.Bounds(sized.gameObject).size.magnitude;
            if(!ApplyDebugSettings("{\"cloudSpeed\":0.18,\"cloudSize\":0.65,\"cloudCount\":12,\"cloudTint\":\"#E8A9B7\",\"cloudDirection\":\"FromLeft\",\"showPlayerScore\":false,\"dwellSeconds\":4.2,\"inputMode\":0}"))yield break;
            foreach(var pair in survivors)
            {
                var target=CloudTargets().FirstOrDefault(item=>item.Id==pair.Key);
                if(!target || Vector3.Distance(target.transform.position,pair.Value)>0.001f)failures.Add("Between-round configuration replaced or teleported a surviving cloud");
            }
            if(!marked || !marked.Marked)failures.Add("Between-round configuration lost an existing cloud mark");
            if(Vector3.Distance(game.WorldFrame.position,framePosition)>0.001f || Quaternion.Angle(game.WorldFrame.rotation,frameRotation)>0.001f)failures.Add("Cloud settings reset the calibrated world frame");
            if(Mathf.Abs(SkyArt.Bounds(sized.gameObject).size.magnitude/oldExtent-0.5f)>0.02f)failures.Add("Cloud size change did not scale the rendered geometry");
            CheckCloudSnapshot(0.18f,0.65f,12,"#E8A9B7","FromLeft",false);
            moving=marked; // The currently viewed cloud must stay in place when its source direction changes.
            foreach(string direction in new[]{"FromTop","FromBottom","FromRight","Both","FromLeft"})
            {
                var before=moving.transform.position;
                if(!ApplyDebugSettings("{\"cloudDirection\":\""+direction+"\"}"))yield break;
                if(Vector3.Distance(before,moving.transform.position)>0.001f)failures.Add("Direction change teleported an existing cloud");
                yield return SampleCloudMotion(moving,direction,0.18f);
            }
            if(!ApplyDebugSettings("{\"cloudCount\":4}"))yield break;
            yield return null;
            CheckCloudSnapshot(0.18f,0.65f,4,"#E8A9B7","FromLeft",false);
            if(!marked || !marked.Marked || !CloudTargets().Any(target=>target.Id==marked.Id))failures.Add("Density reduction discarded a marked surviving cloud");
            game.StartSession();yield return null;CheckPlayerScore(false);
            var trigger=CloudTargets().Where(target=>!target.Marked).OrderBy(target=>Vector3.Angle(game.Input.Head.transform.forward,target.transform.position-game.Input.Head.transform.position)).First();
            game.Input.SetDesktopLookDirection(trigger.transform.position-game.Input.Head.transform.position);yield return null;
            game.Input.SetDesktopLookDirection(Quaternion.AngleAxis(12,Vector3.up)*(trigger.transform.position-game.Input.Head.transform.position));yield return null;
            var screen=game.Input.Head.WorldToScreenPoint(trigger.transform.position);var mousePosition=new Vector2(screen.x,screen.y);
            InputSystem.QueueStateEvent(virtualMouse,new MouseState{position=mousePosition});yield return null;
            beforeScore=game.Score;double clickedAt=Time.realtimeSinceStartupAsDouble;
            InputSystem.QueueStateEvent(virtualMouse,new MouseState{position=mousePosition}.WithButton(MouseButton.Left));
            double clickDeadline=clickedAt+0.6;
            while(!trigger.Marked && Time.realtimeSinceStartupAsDouble<clickDeadline)yield return null;
            triggerMarkSeconds=Time.realtimeSinceStartupAsDouble-clickedAt;
            cloudControllerTrigger=trigger.Marked && game.Score==beforeScore+10 && triggerMarkSeconds<game.DwellSeconds*0.5;
            if(!cloudControllerTrigger)failures.Add("Controller trigger did not mark immediately and independently of head dwell");
            yield return new WaitForSecondsRealtime(0.15f);
            if(game.Score!=beforeScore+10)failures.Add("Holding the trigger awarded the same cloud more than once");
            InputSystem.QueueStateEvent(virtualMouse,new MouseState{position=new Vector2(-1000,-1000)});
            game.PauseSession();yield return null;CheckPlayerScore(false);
            game.EndSession("CloudreachControlsCheck");yield return null;CheckPlayerScore(false);
            Capture("cloud-controls-results.png");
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
            if(folder!=null)File.WriteAllText(Path.Combine(folder,"result.json"),CloudreachSerialization.ToJson(new{Passed=failures.Count==0,Failures=failures,Game=Application.productName,Score=game?game.Score:0,
                Checks=cloudControlsOnly?"Cloudreach controls: applied cloud count, size, tint, absolute speed and all source directions; between-round survival; rejected invalid/locked changes; optional score visibility; head dwell and immediate trigger marking.":configurationDebugOnly?"Configuration debug: applied launch values; read-only Ready/Results panel; toggles between rounds; hidden while Playing/Paused; current applied values after configuration updates.":"World initializes and moves before Start; Start button hides menu without replacing world; pointer/gaze selection awards points; End restores menu.",CloudreachHeadDwell=cloudHeadDwell,CloudreachControllerTrigger=cloudControllerTrigger,HeadMarkSeconds=headMarkSeconds,TriggerMarkSeconds=triggerMarkSeconds,MeasuredCloudSpeed=measuredCloudSpeed,CompletedUtc=DateTime.UtcNow}));
            Debug.Log("SKYSUITE_BASIC "+(failures.Count==0?"PASSED":"FAILED: "+string.Join("; ",failures)));
            Application.Quit(failures.Count==0?0:2);
        }
    }
}
