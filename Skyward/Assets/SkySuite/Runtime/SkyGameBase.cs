using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Cloudreach;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using UnityEngine.XR.OpenXR;

namespace SkySuite
{
    public enum SkySessionState { Ready, Playing, Paused, Results }

    /// <summary>The world has its own lifetime; a session only gates interaction and records observations.</summary>
    [DefaultExecutionOrder(100)]
    public abstract class SkyGameBase : MonoBehaviour
    {
        public CloudreachInput Input;
        [Tooltip("Optional editor-authored environment. A matching layout in this scene is also detected automatically.")]
        public SkyEnvironmentLayout EnvironmentLayout;
        public GameObject[] CloudModels, TreeModels;
        public GameObject BedModel, IslandModel, BirdModel, PlantModel;
        public float SessionDuration=180, DwellSeconds=1.5f;
        public int Difficulty;
        public int InputMode=2;
        public bool CapturePoses=true;
        public bool ShowConfigurationDebug;
        public string ParticipantCode="";
        public abstract string GameTitle{get;}
        public virtual string GameDescription=>"Take a comfortable position and follow your own pace.";
        public virtual bool LyingOnly=>false;
        public virtual CloudPosture DefaultPosture=>CloudPosture.Seated;
        public virtual int DefaultInputMode=>2;
        public virtual string ExtraOptionLabel=>null;
        public virtual void CycleExtraOption(){}
        public virtual bool SupportsAscent=>false;
        public virtual bool AscentSetting{get=>false;set{}}
        public virtual CloudreachOptions CloudOptions=>null;
        public virtual float MinimumDwellSeconds=>1;
        public virtual float MaximumDwellSeconds=>2;
        public Transform WorldFrame{get;private set;}
        public float WorldTime{get;private set;}
        public bool WorldReady{get;private set;}
        public bool IsPlaying=>State==SkySessionState.Playing;
        public SkySessionState State{get;private set;}=SkySessionState.Ready;
        public int Score{get;private set;}
        public int SuccessfulSelections{get;private set;}
        public double SessionTime{get;private set;}
        public CloudPosture Posture{get;private set;}
        public string Notice{get;protected set;}="The world is already moving. Start whenever you are ready.";
        public string LastReportPath{get;private set;}
        public SkySessionMenu Menu{get;private set;}
        public SoothingAudio Audio{get;private set;}
        public IReadOnlyList<SkyTarget> Targets=>targets;
        readonly List<SkyTarget> targets=new List<SkyTarget>();
        readonly Dictionary<string,double> exposureStarts=new Dictionary<string,double>();
        readonly Dictionary<string,float> createdAt=new Dictionary<string,float>();
        readonly List<object> observations=new List<object>(), events=new List<object>(), poses=new List<object>();
        readonly List<XRInputSubsystem> subsystems=new List<XRInputSubsystem>();
        SkyTarget gazeTarget, pointerTarget;
        CloudreachButton menuHover;
        double gazeSince, menuSince, lastPose;
        string sessionId;
        DateTime startedUtc;
        object calibrationSnapshot, settingsSnapshot;
        Task exportWrite;
        int droppedPoses,droppedEvents;
        LineRenderer controllerLine, dwellRing;
        GameObject headDot;
        bool finalizing;
        double menuRefresh;
        public float GazeProgress{get;private set;}
        public int InputChoice=>InputMode;
        public bool Finalizing=>finalizing;
        public bool CanConfigure=>WorldReady && !IsPlaying && State!=SkySessionState.Paused && !finalizing;
        public bool CanStartSession=>CanConfigure && (!Input.IsXR || Input.HeadTracked);
        public bool LauncherControlled{get;private set;}

        protected abstract void CreateWorld();
        protected abstract void TickWorld(float delta);
        protected virtual void SessionStarted(){}
        protected virtual void SessionEnded(string reason){}
        protected virtual void WorldRecalibrated(){}
        protected virtual void GameSettingsChanged(bool initializing){}
        protected virtual bool CanSelect(SkyTarget target,bool gaze)=>true;
        protected abstract void SelectTarget(SkyTarget target,string method);
        public virtual Dictionary<string,object> AdditionalSettings()=>new Dictionary<string,object>();

        IEnumerator Start()
        {
            if(!Input)Input=FindFirstObjectByType<CloudreachInput>();
            if(!Input || !Input.Head){Debug.LogError(GameTitle+": input rig is missing");yield break;}
            Posture=DefaultPosture;InputMode=DefaultInputMode;
            Audio=gameObject.AddComponent<SoothingAudio>();Audio.Initialize();
            var bridge=GetComponent<SkyOperatorBridge>();
            if(!bridge)bridge=gameObject.AddComponent<SkyOperatorBridge>();
            bridge.Game=this;
            LauncherControlled=!string.IsNullOrWhiteSpace(SkyLauncherConnection.Argument("--skysuite-pipe"));
            gameObject.AddComponent<SkyLauncherConnection>().Initialize(bridge);
            string configPath=SkyLauncherConnection.Argument("--skysuite-config");
            if(!string.IsNullOrEmpty(configPath))
            {
                try{ApplySettings(SkyLaunchSettings.Resolve(this,JObject.Parse(File.ReadAllText(configPath))),true);}
                catch(Exception exception)
                {
                    Notice="Launch settings could not be loaded: "+exception.Message;
                    Debug.LogError(Notice);yield break;
                }
            }
            Input.SetDesktopPosture(Posture);
            Menu=gameObject.AddComponent<SkySessionMenu>();Menu.Build(this);
            CreatePointers();
            yield return null;
            while(Input.IsXR && !Input.HeadTracked){Notice="Waiting for headset tracking…";yield return null;}
            WorldFrame=new GameObject(GameTitle+" / persistent world").transform;
            Calibrate();EnvironmentLayout=SkyEnvironmentLayout.Resolve(this,EnvironmentLayout);CreateWorld();WorldReady=true;
            Menu.Refresh();
            SubsystemManager.GetSubsystems(subsystems);
            foreach(var subsystem in subsystems)subsystem.trackingOriginUpdated+=OriginChanged;
            Debug.Log("SKYSUITE_WORLD_READY "+GameTitle+" | session has not started");
        }

        void Update()
        {
            if(!WorldReady)return;
            float delta=Time.unscaledDeltaTime;
            WorldTime+=delta;TickWorld(delta);
            if(IsPlaying)
            {
                SessionTime=Math.Min(SessionDuration,SessionTime+delta);
                foreach(var target in targets)if(target && !exposureStarts.ContainsKey(target.Id) && (CanSelect(target,false) || CanSelect(target,true)))exposureStarts[target.Id]=SessionTime;
                if(Input.IsXR && !Input.HeadTracked)EndSession("HeadTrackingLost");
                else if(SessionTime>=SessionDuration)EndSession("TimerElapsed");
            }
            if(Input.EndRequested && (IsPlaying || State==SkySessionState.Paused))EndSession("UserEnded");
            if(Input.StartRequested){if(State==SkySessionState.Paused)ResumeSession();else if(IsPlaying)PauseSession();else StartSession();}
            if(Input.CalibrateRequested && !IsPlaying && State!=SkySessionState.Paused)Calibrate();
            var keyboard=Keyboard.current;
            if(keyboard?.pKey.wasPressedThisFrame==true){if(IsPlaying)PauseSession();else if(State==SkySessionState.Paused)ResumeSession();}
            if(keyboard?.oKey.wasPressedThisFrame==true && !IsPlaying && !string.IsNullOrEmpty(LastReportPath))Application.OpenURL(new Uri(LastReportPath).AbsoluteUri);
            ProcessPointers();
            if(IsPlaying && CapturePoses && Time.realtimeSinceStartupAsDouble>=lastPose)
            {
                lastPose=Time.realtimeSinceStartupAsDouble+0.05;
                if(poses.Count<20000)
                    poses.Add(new{SessionSeconds=SessionTime,WorldSeconds=WorldTime,HeadTracked=Input.HeadTracked,HeadTrackingState=Input.HeadTrackingState,
                        ControllerTracked=Input.ControllerTracked,ControllerConnected=Input.ControllerConnected,ControllerTrackingState=Input.ControllerTrackingState,
                        PointerTracked=Input.PointerTracked,PointerPoseSource=Input.PointerPoseSource,
                        InputSource=Input.IsXR?"OpenXR":"DesktopSimulation",ControllerSide=Input.ControllerSide,
                        HeadPosition=Input.HeadTracked?Input.Head.transform.position:(Vector3?)null,HeadRotation=Input.HeadTracked?Input.Head.transform.rotation:(Quaternion?)null,
                        ControllerPosition=Input.ControllerTracked?Input.ControllerPosition:(Vector3?)null,ControllerRotation=Input.ControllerTracked?Input.ControllerRotation:(Quaternion?)null,
                        PointerOrigin=Input.PointerTracked?Input.PointerRay.origin:(Vector3?)null,PointerDirection=Input.PointerTracked?Input.PointerRay.direction:(Vector3?)null,
                        GazeTarget=gazeTarget?gazeTarget.Id:null,PointerTarget=pointerTarget?pointerTarget.Id:null,GazeProgress,TriggerPressed=Input.TriggerDown,
                        Targets=targets.Where(t=>t).ToDictionary(t=>t.Id,t=>t.transform.position)});
                else droppedPoses++;
            }
            if(Time.realtimeSinceStartupAsDouble>=menuRefresh){Menu.Refresh();menuRefresh=Time.realtimeSinceStartupAsDouble+0.2;}
        }

        public void StartSession()
        {
            if(!CanStartSession)return;
            State=SkySessionState.Playing;Score=0;SuccessfulSelections=0;SessionTime=0;startedUtc=DateTime.UtcNow;sessionId=Guid.NewGuid().ToString("N");
            LastReportPath=null;observations.Clear();events.Clear();poses.Clear();exposureStarts.Clear();gazeTarget=null;GazeProgress=0;droppedPoses=droppedEvents=0;
            foreach(var target in targets)if(target && (CanSelect(target,false) || CanSelect(target,true)))exposureStarts[target.Id]=0;
            calibrationSnapshot=new{Position=WorldFrame.position,Rotation=WorldFrame.rotation,HeadPosition=Input.Head.transform.position,HeadRotation=Input.Head.transform.rotation,
                Coordinates="Unity world meters; quaternion x,y,z,w; calibrated +Z forward, +X right, +Y up"};
            settingsSnapshot=new{Game=GameTitle,Posture=Posture.ToString(),Difficulty,SessionDuration,DwellSeconds,InputMode=InputModeName,
                Controller=Input.ControllerSide,Audio=SoothingAudio.Labels[Audio.Choice],AudioVolume=Audio.Volume,ShowConfigurationDebug,Additional=AdditionalSettings()};
            LogEvent("SessionStarted",new{ExistingWorldTargets=targets.Count,WorldSeconds=WorldTime});
            SessionStarted();Menu.SetVisible(false);
            Debug.Log("SKYSUITE_SESSION_STARTED "+GameTitle+" "+sessionId);
        }
        public void PauseSession()
        {
            if(!IsPlaying)return;LogEvent("SessionPaused");State=SkySessionState.Paused;gazeTarget=null;GazeProgress=0;
            Notice="Session paused. The world continues moving.";Menu.SetVisible(true);
        }
        public void ResumeSession()
        {
            if(State!=SkySessionState.Paused || (Input.IsXR && !Input.HeadTracked))return;
            State=SkySessionState.Playing;foreach(var target in targets)if(target)exposureStarts[target.Id]=SessionTime;
            gazeTarget=null;GazeProgress=0;LogEvent("SessionResumed");Menu.SetVisible(false);
        }
        public void EndSession(string reason="UserEnded")
        {
            if(!IsPlaying && State!=SkySessionState.Paused)return;
            LogEvent("SessionEnded",new{Reason=reason,Score,SuccessfulSelections});
            SessionEnded(reason);
            State=SkySessionState.Results;gazeTarget=null;GazeProgress=0;
            Notice="Session complete. The world keeps going.";Menu.SetVisible(true);Menu.Place();
            Export(reason);
            Debug.Log("SKYSUITE_SESSION_ENDED "+GameTitle+" / "+reason);
        }
        public void Calibrate()
        {
            if(IsPlaying || State==SkySessionState.Paused || !Input || !Input.Head || (Input.IsXR && !Input.HeadTracked))return;
            if(WorldFrame)
            {
                Quaternion rotation=LyingOnly?Input.Head.transform.rotation:Quaternion.Euler(0,Input.Head.transform.eulerAngles.y,0);
                WorldFrame.SetPositionAndRotation(Input.Head.transform.position,rotation);
            }
            gazeTarget=null;GazeProgress=0;Menu?.Place();
            if(WorldReady)WorldRecalibrated();
            Notice="Resting view captured. Start keeps the world exactly where it is.";
        }
        public void TranslateExperience(Vector3 worldDelta)
        {
            if(!Input || !WorldFrame)return;
            Input.transform.position+=worldDelta;WorldFrame.position+=worldDelta;
            if(Menu && Menu.Panel)Menu.Panel.position+=worldDelta;
            LogEvent("ExperienceTranslated",new{WorldDelta=worldDelta,FramePosition=WorldFrame.position});
        }
        public void CyclePosture()
        {
            if(LyingOnly || IsPlaying || State==SkySessionState.Paused)return;
            Posture=Posture==CloudPosture.Seated?CloudPosture.Standing:CloudPosture.Seated;
            Input.SetDesktopPosture(Posture);Calibrate();
        }
        public void CycleDifficulty(){if(!IsPlaying && State!=SkySessionState.Paused)Difficulty=(Difficulty+1)%3;}
        public void CycleInput(){if(!IsPlaying && State!=SkySessionState.Paused)InputMode=(InputMode+1)%3;}
        public void CycleHand(){if(!IsPlaying)Input.UseLeftController=!Input.UseLeftController;}
        public void CycleDuration(){if(!IsPlaying && State!=SkySessionState.Paused)SessionDuration=SessionDuration<90?180:SessionDuration<200?300:60;}
        public void CycleDwell(){if(!IsPlaying && State!=SkySessionState.Paused)DwellSeconds=DwellSeconds<1.25f?1.5f:DwellSeconds<1.75f?2:1;}
        public string InputModeName=>InputMode==0?"Controller trigger":InputMode==1?"Head-reticle dwell":"Head dwell + trigger";

        public void Configure(JObject values)
        {
            if(!CanConfigure)throw new InvalidOperationException("Settings are available only between sessions, after the game is ready.");
            ApplySettings(SkyLaunchSettings.Resolve(this,values),false);
        }
        void ApplySettings(SkyLaunchSettings settings,bool initializing)
        {
            bool postureChanged=Posture!=settings.Posture;
            SessionDuration=settings.DurationSeconds;DwellSeconds=settings.DwellSeconds;
            Difficulty=settings.Difficulty;InputMode=settings.InputMode;Input.UseLeftController=settings.LeftController;
            Posture=settings.Posture;Audio.SetChoice(settings.AudioChoice);Audio.SetVolume(settings.AudioVolume);
            ShowConfigurationDebug=settings.ShowConfigurationDebug;
            if(SupportsAscent)AscentSetting=settings.AscentEnabled;
            if(CloudOptions!=null && settings.CloudOptions!=null)CloudOptions.CopyFrom(settings.CloudOptions);
            GameSettingsChanged(initializing);
            if(!initializing && postureChanged){Input.SetDesktopPosture(Posture);Calibrate();}
            Menu?.Refresh();
        }
        public void RequestQuit()
        {
            if(IsPlaying || State==SkySessionState.Paused)EndSession("GameClosed");
            StartCoroutine(QuitAfterExport());
        }
        IEnumerator QuitAfterExport()
        {
            double deadline=Time.realtimeSinceStartupAsDouble+3;
            while(finalizing && Time.realtimeSinceStartupAsDouble<deadline)yield return null;
            yield return new WaitForSecondsRealtime(0.15f);
            Application.Quit();
        }

        protected SkyTarget RegisterTarget(GameObject instance,string kind,int index=0)
        {
            var target=instance.GetComponent<SkyTarget>();if(!target)target=instance.AddComponent<SkyTarget>();
            target.Kind=kind;target.Index=index;target.Visual=instance.transform;
            var existing=instance.GetComponentsInChildren<Collider>().Where(c=>c.enabled).ToArray();
            if(existing.Length==0){var bounds=SkyArt.LocalBounds(instance);var collider=instance.AddComponent<BoxCollider>();collider.center=bounds.center;collider.size=Vector3.Max(bounds.size,Vector3.one*0.03f);}
            foreach(var item in instance.GetComponentsInChildren<Transform>())item.gameObject.layer=9;
            targets.Add(target);createdAt[target.Id]=WorldTime;if(IsPlaying)exposureStarts[target.Id]=SessionTime;return target;
        }
        protected void UnregisterTarget(SkyTarget target)
        {if(!target)return;targets.Remove(target);exposureStarts.Remove(target.Id);createdAt.Remove(target.Id);if(gazeTarget==target){gazeTarget=null;GazeProgress=0;}}
        protected void MakeAvailable(SkyTarget target){if(target && IsPlaying)exposureStarts[target.Id]=SessionTime;}
        protected void Award(SkyTarget target,int points,string method,object detail=null)
        {
            if(!IsPlaying || !target || target.Marked)return;
            target.Marked=true;Score+=points;SuccessfulSelections++;
            double available=exposureStarts.TryGetValue(target.Id,out var value)?value:SessionTime;
            observations.Add(new{TargetId=target.Id,Kind=target.Kind,Points=points,Method=method,SessionSeconds=SessionTime,WorldSeconds=WorldTime,
                WorldCreatedSeconds=createdAt.TryGetValue(target.Id,out var born)?born:WorldTime,AvailableSessionSeconds=available,
                TimeToSelection=SessionTime-available,WorldPosition=target.transform.position,CalibratedPosition=WorldFrame.InverseTransformPoint(target.transform.position),Detail=detail});
            LogEvent("TargetSelected",new{TargetId=target.Id,Points=points,Method=method});
        }
        protected void LogEvent(string type,object data=null)
        {if(IsPlaying || State==SkySessionState.Paused){if(events.Count<50000)events.Add(new{Type=type,SessionSeconds=SessionTime,WorldSeconds=WorldTime,Data=data});else droppedEvents++;}}

        void ProcessPointers()
        {
            Physics.SyncTransforms(); // Keep bird hitboxes aligned with the animated world before aiming.
            var head=Input.Head.transform;
            Ray headRay=new Ray(head.position,head.forward);
            RaycastHit gazeHit=default;
            bool headHit=Input.HeadTracked && Physics.Raycast(headRay,out gazeHit,100,(1<<8)|(1<<9));
            RaycastHit pointerHit=default;
            bool hasPointer=Input.ControllerTracked && Input.PointerTracked;
            bool pointerHitAny=hasPointer && Physics.Raycast(Input.PointerRay,out pointerHit,100,(1<<8)|(1<<9));
            pointerTarget=pointerHitAny?pointerHit.collider.GetComponentInParent<SkyTarget>():null;
            controllerLine.enabled=Input.IsXR && hasPointer && (Menu.Visible || InputMode!=1);
            if(controllerLine.enabled){controllerLine.SetPosition(0,Input.PointerRay.origin);controllerLine.SetPosition(1,pointerHitAny?pointerHit.point:Input.PointerRay.GetPoint(8));}
            if(Menu.Visible)
            {
                gazeTarget=null;GazeProgress=0;
                var pointed=pointerHitAny?pointerHit.collider.GetComponent<CloudreachButton>():null;
                var looked=headHit?gazeHit.collider.GetComponent<CloudreachButton>():null;
                var chosen=pointed?pointed:looked;
                double now=Time.realtimeSinceStartupAsDouble;
                if(chosen!=menuHover){if(menuHover)menuHover.Hover(false);menuHover=chosen;menuSince=now;if(chosen)chosen.Hover(true);}
                bool headIsChosen=chosen && chosen==looked;
                float progress=headIsChosen?Mathf.Clamp01((float)(now-menuSince)/1.5f):0;
                if(chosen && ((pointed && Input.TriggerDown) || progress>=1))
                {menuSince=now+100;chosen.Press();}
                DrawReticle(progress,looked!=null);return;
            }
            if(menuHover){menuHover.Hover(false);menuHover=null;}
            if(!IsPlaying){gazeTarget=null;GazeProgress=0;DrawReticle(0,false);return;}
            if(InputMode!=1 && Input.TriggerDown && pointerTarget && !pointerTarget.Marked && CanSelect(pointerTarget,false))
                SelectTarget(pointerTarget,"ControllerTrigger");
            var seen=headHit?gazeHit.collider.GetComponentInParent<SkyTarget>():null;
            if(InputMode==0 || !seen || seen.Marked || !CanSelect(seen,true))seen=null;
            if(seen!=gazeTarget){gazeTarget=seen;gazeSince=Time.realtimeSinceStartupAsDouble;GazeProgress=0;}
            if(gazeTarget)
            {
                GazeProgress=Mathf.Clamp01((float)((Time.realtimeSinceStartupAsDouble-gazeSince)/DwellSeconds));
                if(GazeProgress>=1){var selected=gazeTarget;gazeTarget=null;GazeProgress=0;SelectTarget(selected,"HeadDwell");}
            }
            DrawReticle(GazeProgress,gazeTarget);
        }
        void CreatePointers()
        {
            controllerLine=NewLine("Controller pointing ray",0.003f,new Color(0.42f,0.85f,0.77f,0.7f));controllerLine.positionCount=2;
            dwellRing=NewLine("Head dwell reticle",0.0018f,new Color(0.96f,0.89f,0.62f));dwellRing.positionCount=49;
            headDot=SkyArt.Primitive("Head direction reticle",PrimitiveType.Sphere,Input.Head.transform,new Vector3(0,0,0.8f),Vector3.one*0.0035f,new Color(0.94f,0.94f,0.8f));
        }
        LineRenderer NewLine(string title,float width,Color color)
        {var item=new GameObject(title);item.transform.SetParent(transform);var line=item.AddComponent<LineRenderer>();line.material=new Material(Shader.Find("Sprites/Default"));line.startWidth=line.endWidth=width;line.startColor=line.endColor=color;return line;}
        void DrawReticle(float progress,bool target)
        {
            if(!dwellRing)return;
            bool show=Input.HeadTracked && (Menu.Visible || InputMode!=0);
            dwellRing.enabled=show;headDot.SetActive(show);
            if(!show)return;
            var head=Input.Head.transform;float portion=progress>0?progress:1;
            for(int i=0;i<49;i++){float angle=i/48f*Mathf.PI*2*portion;dwellRing.SetPosition(i,head.TransformPoint(new Vector3(Mathf.Cos(angle)*0.008f,Mathf.Sin(angle)*0.008f,0.8f)));}
            var color=progress>0?new Color(0.95f,0.76f,0.34f):target?new Color(0.45f,0.9f,0.77f):new Color(0.9f,0.94f,0.92f,0.65f);
            dwellRing.startColor=dwellRing.endColor=color;headDot.SetActive(Input.HeadTracked);
        }
        async void Export(string reason)
        {
            finalizing=true;
            try
            {
                var record=new{SchemaVersion="2.0",Game=GameTitle,Version=Application.version,SessionId=sessionId,ParticipantCode,StartedUtc=startedUtc,EndedUtc=DateTime.UtcNow,
                    EndReason=reason,ElapsedSeconds=SessionTime,Score,SuccessfulSelections,Settings=settingsSnapshot,Calibration=calibrationSnapshot,
                    InputSource=Input.IsXR?"OpenXR":"DesktopSimulation",OpenXRRuntime=Input.IsXR?OpenXRRuntime.name:"Unavailable in desktop simulation",
                    Observations=observations.ToArray(),Events=events.ToArray(),Poses=poses.ToArray(),Telemetry=new{RequestedHz=20,PoseLimit=20000,StoredSamples=poses.Count,DroppedPoseSamples=droppedPoses,DroppedEvents=droppedEvents,
                        Interpretation="Raw task observations. Head direction is not eye tracking; controller pose is not anatomical arm motion. Unmarked scenic departures carry no score penalty."}};
                string json=CloudreachSerialization.ToJson(record);
                string folder=Path.Combine(Application.persistentDataPath,"Sessions",startedUtc.ToString("yyyyMMdd_HHmmss",CultureInfo.InvariantCulture)+"_"+sessionId);
                string html="<!doctype html><meta charset='utf-8'><title>"+GameTitle+" session</title><style>body{font:17px system-ui;background:#eef4ef;color:#214541;max-width:900px;margin:50px auto;padding:30px}h1{font-weight:500}pre{white-space:pre-wrap;font-size:13px;background:white;padding:24px;border-radius:20px}a{color:#286d60}</style><h1>"+GameTitle+" session</h1><p>Points: <b>"+Score+"</b> · Marked: "+SuccessfulSelections+" · Elapsed: "+SessionTime.ToString("0.0",CultureInfo.InvariantCulture)+" seconds</p><p><a href='session.json'>Full JSON with raw telemetry</a></p><p>Head dwell and controller-trigger selections are labelled separately. This is a descriptive task record.</p><pre>"+System.Net.WebUtility.HtmlEncode(CloudreachSerialization.ToJson(new{Settings=settingsSnapshot,Observations=observations.ToArray()}))+"</pre>";
                exportWrite=Task.Run(()=>{Directory.CreateDirectory(folder);File.WriteAllText(Path.Combine(folder,"session.json"),json);File.WriteAllText(Path.Combine(folder,"report.html"),html);});
                await exportWrite;
                LastReportPath=Path.Combine(folder,"report.html");Notice="Report saved locally. Press O to open it.";Debug.Log("SKYSUITE_REPORT "+LastReportPath);
            }
            catch(Exception exception){Notice="Report could not be saved: "+exception.Message;Debug.LogException(exception);}
            finally{finalizing=false;}
        }
        void OriginChanged(XRInputSubsystem subsystem)
        {if(IsPlaying || State==SkySessionState.Paused)EndSession("TrackingOriginChanged");Notice="Tracking origin changed. Recalibrate before starting.";}
        void OnApplicationFocus(bool focus){if(!focus && !LauncherControlled && Input && Input.IsXR && IsPlaying)PauseSession();}
        void OnApplicationQuit(){if(IsPlaying || State==SkySessionState.Paused)EndSession("ApplicationQuit");if(exportWrite!=null)try{exportWrite.Wait(2000);}catch(Exception exception){Debug.LogWarning(exception.Message);}}
        void OnDestroy(){foreach(var subsystem in subsystems)subsystem.trackingOriginUpdated-=OriginChanged;}
    }
}
