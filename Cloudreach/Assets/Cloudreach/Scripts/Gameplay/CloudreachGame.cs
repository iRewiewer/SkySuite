using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.OpenXR;

namespace Cloudreach
{
    [DefaultExecutionOrder(100)]
    public sealed class CloudreachGame : MonoBehaviour
    {
        [Header("Wired scene references")]
        public CloudreachInput Input;
        public CloudreachHUD HUD;
        public CloudTarget TargetPrefab;
        public GameObject FlightIslandPrefab;
        public Transform SpawnAnchor;
        public GameObject LyingEnvironment, SeatedEnvironment, StandingEnvironment;
        public CloudreachPostureProfile[] Postures;
        public CloudreachDifficultyProfile[] Difficulties;
        [Header("Session configuration")]
        public CloudPosture Posture = CloudPosture.LyingDown;
        [Range(0,2)] public int DifficultyIndex;
        public SelectionMode Mode = SelectionMode.Both;
        [Min(1)] public float SessionDuration = 180;
        public bool AutoStart;
        [Tooltip("Optional anonymous code only, such as P001.")] public string ParticipantId = "";
        [Header("Telemetry and reports")]
        public bool RecordPoses = true;
        [Range(1,90)] public float PoseSamplingHz = 20;
        [Min(100)] public int MaxPoseSamples = 20000;
        public string ReportFolder = "";
        [Header("Gentle ambience")]
        public AudioClip AmbientClip;
        [Range(0,1)] public float AmbientVolume = 0.08f;
        [Header("Optional manual exercise overrides")]
        public bool OverrideExercise;
        [Min(0.1f)] public float TargetLifetime = 12, TargetWidth = 0.38f;
        [Tooltip("Seconds between scheduled cloud arrivals, independent of selections.")]
        [Min(0)] public float SpawnDelay = 4f;
        [Tooltip("Maximum flight speed in meters per second. Zero allows stationary targets.")]
        [Min(0)] public float DriftSpeed = 0.08f;
        [Min(0.1f)] public float DwellDuration = 1.1f;
        [Range(1,6)] public int MaxActiveTargets = 4;

        public SessionEngine Engine { get; private set; }
        public string LastReportPath { get; private set; }
        public bool IsRunning => Engine != null && Engine.IsRunning;
        public CalibrationSnapshot Calibration { get; private set; }
        public IReadOnlyDictionary<string,CloudTarget> ActiveTargets => targets;
        readonly Dictionary<string,CloudTarget> targets = new Dictionary<string,CloudTarget>();
        readonly List<CloudTarget> approaching = new List<CloudTarget>();
        Transform flightScenery;
        public int ApproachingCount => approaching.Count;
        readonly List<string> removal = new List<string>();
        ResolvedSettings resolved;
        double startTime, nextSpawn, nextPose, nextHud;
        CloudTarget hovered;
        CloudreachButton hoveredButton;
        double buttonSince;
        float dwellProgress;
        bool finalized, previousTracked, wasXR;
        Vector3 lastHit;
        LineRenderer pointer, dwellRing;
        Task<string> exportTask;
        CloudreachSession lastFinalizedRecord;
        AudioSource sound;
        AudioClip chime;
        readonly List<XRInputSubsystem> inputSubsystems = new List<XRInputSubsystem>();

        IEnumerator Start()
        {
            CreatePointer(); CreateAudio();
            HUD.Build(BeginSession,()=>EndSession("UserEnded"),CyclePosture,CycleDifficulty,CycleMode,CycleHand);
            ApplyPosture();
            yield return null;
            Calibrate();
            // Let initial XR startup settle before auto-starting an exercise.
            yield return new WaitForSecondsRealtime(1);
            wasXR=Input.IsXR;
            Calibrate();
            SubsystemManager.GetSubsystems(inputSubsystems);
            foreach(var subsystem in inputSubsystems)subsystem.trackingOriginUpdated+=TrackingOriginChanged;
            if(AutoStart)BeginSession();
        }

        void Update()
        {
            if (!Input || !Input.Head || !HUD || !HUD.Panel) return;
            if (Input.IsXR != wasXR)
            {
                if(IsRunning)EndSession("XRModeChanged");
                wasXR=Input.IsXR; Calibrate();
            }
            if(Input.EndRequested && IsRunning)EndSession("UserEnded");
            if(Input.CalibrateRequested && !IsRunning)Calibrate();
            if(Input.StartRequested && !IsRunning)BeginSession();
            double now=Time.realtimeSinceStartupAsDouble;
            double elapsed=now-startTime;
            if(IsRunning)
            {
                if(Input.IsXR && !Input.HeadTracked)EndSession("HeadTrackingInterrupted");
                else Engine.Tick(elapsed);
            }
            SyncResolvedTargets();
            if(Engine!=null && !Engine.IsRunning && !finalized)FinalizeSession();
            UpdatePointer(now,elapsed);
            elapsed=Time.realtimeSinceStartupAsDouble-startTime;
            if(IsRunning)
            {
                if(now>=nextSpawn)
                {
                    nextSpawn=now+Math.Max(0.05,resolved.SpawnDelay);
                    if(targets.Count+approaching.Count<resolved.MaxActiveTargets)SpawnCloud(elapsed,now);
                    else Engine.Log("SpawnSkippedCapacity",elapsed);
                }
                MoveTargets(elapsed);
                MoveApproaching(elapsed);
                bool tracked=Input.ControllerTracked && Input.HeadTracked && Input.PointerTracked;
                if(tracked!=previousTracked)
                {
                    Engine.Log("TrackingValidityChanged",elapsed,new Dictionary<string,object>{{"Valid",tracked},{"Controller",Input.ControllerSide}});
                    previousTracked=tracked;
                }
                if(RecordPoses && now>=nextPose)
                {
                    var targetPositions=targets.ToDictionary(p=>p.Key,p=>p.Value.transform.position);
                    Engine.AddPoseSample(new PoseSample{Timestamp=elapsed,InputSource=Input.IsXR?"XR":"DesktopSimulation",ControllerSide=Input.ControllerSide,
                        HeadTracked=Input.HeadTracked,ControllerTracked=Input.ControllerTracked,ControllerConnected=Input.ControllerConnected,
                        HeadPosition=Input.HeadTracked?Input.Head.transform.position:(Vector3?)null,HeadRotation=Input.HeadTracked?Input.Head.transform.rotation:(Quaternion?)null,
                        ControllerPosition=Input.ControllerTracked?Input.ControllerPosition:(Vector3?)null,ControllerRotation=Input.ControllerTracked?Input.ControllerRotation:(Quaternion?)null,
                        PointerOrigin=tracked?Input.PointerRay.origin:(Vector3?)null,PointerDirection=tracked?Input.PointerRay.direction:(Vector3?)null,
                        HitPosition=tracked && hovered?lastHit:(Vector3?)null,HitCloudId=hovered?hovered.Record.CloudId:null,DwellProgress=dwellProgress,
                        TriggerPressed=Input.TriggerDown,ActiveTargetCount=targets.Count,TargetPositions=targetPositions},MaxPoseSamples);
                    nextPose=now+1.0/Math.Max(1,PoseSamplingHz);
                }
            }
            if(exportTask!=null && exportTask.IsCompleted)
            {
                if(exportTask.IsFaulted){HUD.Notice="Report export failed. Results retained; press R to retry.";Debug.LogException(exportTask.Exception);}
                else {LastReportPath=exportTask.Result;HUD.Notice="Report saved locally. Press O to open it.";Debug.Log("CLOUDREACH_REPORT "+LastReportPath);}
                exportTask=null;
            }
            if(UnityEngine.InputSystem.Keyboard.current?.rKey.wasPressedThisFrame==true && !IsRunning && lastFinalizedRecord!=null && exportTask==null)Export();
            if(UnityEngine.InputSystem.Keyboard.current?.oKey.wasPressedThisFrame==true && !IsRunning && !string.IsNullOrEmpty(LastReportPath))Application.OpenURL(new Uri(LastReportPath).AbsoluteUri);
            if(now>=nextHud){UpdateHUD();nextHud=now+0.1;}
        }

        public void Calibrate()
        {
            if(IsRunning || !Input.Head)return;
            if(Input.IsXR && !Input.HeadTracked){HUD.Notice="Waiting for headset tracking before calibration.";return;}
            Calibration=CalibrationSnapshot.Capture(Input.Head.transform.position,Input.Head.transform.rotation,Vector3.zero,Posture,DateTime.UtcNow);
            SpawnAnchor.SetPositionAndRotation(Calibration.Position,Calibration.Rotation);
            PlaceFlightScenery();
            HUD.Place(Calibration.Position,Calibration.Rotation,false);
            HUD.Notice=Input.IsXR?"A/X: begin · B/Y: calibrate · grip + B/Y: finish":"Mouse: point & select · right-drag: look · C: calibrate · Space: begin";
        }

        public void BeginSession()
        {
            if(IsRunning || exportTask!=null)return;
            try
            {
                var overrides=new SettingsOverrides{SessionDuration=SessionDuration,SelectionMode=Mode,ParticipantId=ParticipantId};
                if(OverrideExercise){overrides.TargetLifetime=TargetLifetime;overrides.TargetScale=TargetWidth;overrides.SpawnDelay=SpawnDelay;overrides.DwellDuration=DwellDuration;overrides.MaxActiveTargets=MaxActiveTargets;overrides.DriftSpeed=DriftSpeed;}
                resolved=ConfigurationResolver.Resolve(Postures[(int)Posture],Difficulties[Mathf.Clamp(DifficultyIndex,0,Difficulties.Length-1)],overrides);
                Calibrate();
                if(Calibration==null || (Input.IsXR && !Input.HeadTracked))return;
                Calibration.Offset=resolved.LocalOffset;
                SpawnAnchor.SetPositionAndRotation(Calibration.AnchorPosition,Calibration.Rotation);
                foreach(var target in targets.Values)if(target)Destroy(target.gameObject);
                foreach(var target in approaching)if(target)Destroy(target.gameObject);
                approaching.Clear();
                targets.Clear();hovered=null;dwellProgress=0;
                Engine=new SessionEngine();Engine.Start(resolved,Calibration,DateTime.UtcNow,Input.IsXR?"XR":"DesktopSimulation");
                Engine.Record.RuntimeAndBuildInfo["Unity"]=Application.unityVersion;
                Engine.Record.RuntimeAndBuildInfo["ApplicationVersion"]=Application.version;
                Engine.Record.RuntimeAndBuildInfo["GraphicsDevice"]=SystemInfo.graphicsDeviceName;
                Engine.Record.RuntimeAndBuildInfo["Runtime"]=Input.IsXR?OpenXRRuntime.name:"DesktopSimulation";
                Engine.Record.RuntimeAndBuildInfo["Controller"]=Input.ControllerSide;
                Engine.Record.Telemetry.RequestedHz=PoseSamplingHz;Engine.Record.Telemetry.SampleLimit=MaxPoseSamples;
                Engine.Record.Telemetry.PoseAvailability=RecordPoses?"Head and active controller; validity recorded":"Disabled by configuration";
                startTime=Time.realtimeSinceStartupAsDouble;nextSpawn=startTime+0.5;nextPose=startTime;finalized=false;LastReportPath=null;
                HUD.Place(Calibration.Position,Calibration.Rotation,true);
                Debug.Log("CLOUDREACH_SESSION_STARTED "+Engine.Record.SessionId);
            }
            catch(Exception exception){HUD.Notice=exception.Message;Debug.LogException(exception);}
        }

        public void EndSession(string reason="UserEnded")
        {
            if(!IsRunning)return;
            Engine.End(Time.realtimeSinceStartupAsDouble-startTime,reason);
            SyncResolvedTargets();FinalizeSession();
        }

        void FinalizeSession()
        {
            if(finalized || Engine==null)return;
            finalized=true;hovered=null;dwellProgress=0;
            lastFinalizedRecord=Engine.Record;
            foreach(var target in targets.Values)if(target)target.Resolve(CloudOutcome.Cancelled);
            foreach(var target in approaching)if(target)target.Resolve(CloudOutcome.Cancelled);
            approaching.Clear();
            targets.Clear();HUD.Place(Calibration.Position,Calibration.Rotation,false);
            HUD.Notice="Saving your session report…";Export();
            Debug.Log("CLOUDREACH_SESSION_ENDED "+Engine.Record.SessionId+" "+Engine.Record.EndReason);
        }

        void Export()
        {
            var record=lastFinalizedRecord;
            if(record==null)return;
            try
            {
                string folder=string.IsNullOrWhiteSpace(ReportFolder)?Path.Combine(Application.persistentDataPath,"Sessions"):Path.GetFullPath(ReportFolder);
                exportTask=Task.Run(()=>CloudreachReportGenerator.Export(record,folder));
            }
            catch(Exception exception)
            {
                HUD.Notice="Invalid report folder. Results retained; correct the folder and press R to retry.";
                Debug.LogException(exception);
            }
        }

        void SpawnCloud(double elapsed,double now)
        {
            string lastBlocker="";Vector3 candidate=Vector3.zero;
            for(int attempt=0;attempt<20;attempt++)
            {
                var zone=resolved.Zones[UnityEngine.Random.Range(0,resolved.Zones.Length)];
                float side=UnityEngine.Random.value<0.5f?0f:1f, height=UnityEngine.Random.value;
                Vector3 local=ZoneSampler.SampleLocal(resolved,zone,resolved.DriftSpeed>0?side:UnityEngine.Random.value,height,resolved.DriftSpeed>0?1f:UnityEngine.Random.value);
                Vector3 destination=resolved.DriftSpeed>0?ZoneSampler.SampleLocal(resolved,zone,1f-side,height,0f):local;
                Vector3 world=Calibration.ToWorld(local);
                candidate=world;
                float radius=resolved.TargetScale*0.55f;
                if(Vector3.Distance(world,Input.Head.transform.position)<0.65f+radius){lastBlocker="Too close to head";continue;}
                var blockers=Physics.OverlapSphere(world,radius,(1<<9)|(1<<10));
                if(blockers.Length>0){lastBlocker=string.Join(",",blockers.Select(b=>b.name));continue;}
                var record=new CloudResult{CloudId=Guid.NewGuid().ToString("N"),Zone=zone,SpawnWorldPosition=world,SpawnLocalPosition=local,RelativeDirection=local.normalized,
                    Scale=resolved.TargetScale,Lifetime=resolved.TargetLifetime,DriftSpeed=resolved.DriftSpeed,DriftDirection=Calibration.Rotation*(destination-local).normalized,
                    FlightEndLocalPosition=destination,FlightDuration=CloudFlight.Duration(local,destination,resolved.TargetLifetime,resolved.DriftSpeed),VisualEntranceDuration=0,
                    VisualSpawnTimestamp=elapsed,ApproachDuration=3f,DepartureDuration=3.5f,
                    ApproachStartLocalPosition=new Vector3(side<0.5f?-23f:23f,height*10f-5f,10f),
                    DepartureEndLocalPosition=new Vector3(side<0.5f?23f:-23f,height*10f-5f,10f)};
                var target=Instantiate(TargetPrefab,Calibration.ToWorld(record.ApproachStartLocalPosition),Calibration.Rotation);
                target.name="Cloud / "+zone+" / "+record.CloudId.Substring(0,6);
                target.transform.localScale=Vector3.one*resolved.TargetScale;target.Initialize(record);target.SetInteractive(false);
                target.ConfigureDeparture(Calibration.ToWorld(record.DepartureEndLocalPosition),record.DepartureDuration,Calibration);
                approaching.Add(target);
                Engine.Log("CloudApproachStarted",elapsed,new Dictionary<string,object>{{"StartLocal",record.ApproachStartLocalPosition},{"EntryLocal",local},{"Duration",record.ApproachDuration}},record.CloudId);
                return;
            }
            Engine.Log("SpawnSkipped",elapsed,new Dictionary<string,object>{{"Reason","No clear position within the calibrated envelope"},{"LastBlocker",lastBlocker},{"CandidateWorld",candidate},{"HeadWorld",Input.Head.transform.position}});
            Debug.Log("CLOUDREACH_SPAWN_SKIPPED "+lastBlocker+" candidate="+candidate+" head="+Input.Head.transform.position);
        }

        void MoveTargets(double elapsed)
        {
            foreach(var target in targets.Values)
            {
                target.transform.position=Calibration.ToWorld(CloudFlight.Position(target.Record,elapsed-target.Record.SpawnTimestamp));
            }
        }

        void MoveApproaching(double elapsed)
        {
            for(int i=approaching.Count-1;i>=0;i--)
            {
                var target=approaching[i];var record=target.Record;
                float t=Mathf.Clamp01((float)((elapsed-record.VisualSpawnTimestamp)/record.ApproachDuration));
                target.transform.position=Calibration.ToWorld(CloudFlight.Interpolate(record.ApproachStartLocalPosition,record.SpawnLocalPosition,Mathf.SmoothStep(0,1,t)));
                if(t<1)continue;
                // Lifetime and selection timing begin only when the cloud reaches the exercise area.
                if(Engine.Spawn(record,elapsed))
                {
                    target.BindRecord(Engine.Find(record.CloudId));target.SetInteractive(true);
                    targets.Add(record.CloudId,target);
                }
                else target.Resolve(CloudOutcome.Cancelled);
                approaching.RemoveAt(i);
            }
        }

        void PlaceFlightScenery()
        {
            if(!FlightIslandPrefab)return;
            if(!flightScenery)
            {
                flightScenery=new GameObject("Cloudreach / distant mountain gateways").transform;
                for(int side=-1;side<=1;side+=2)
                for(int i=0;i<3;i++)
                {
                    var island=Instantiate(FlightIslandPrefab,flightScenery);
                    island.name="Floating mountain / "+side+" / "+i;
                    island.transform.localPosition=new Vector3(side*(15f+i*4f),-4f+i*2.5f,14f+i*3f);
                    island.transform.localRotation=Quaternion.Euler(0,i*37+side*20,0);
                    island.transform.localScale=Vector3.one*(0.8f+i*0.15f);
                    foreach(var collider in island.GetComponentsInChildren<Collider>())collider.enabled=false;
                }
            }
            flightScenery.SetPositionAndRotation(Calibration.Position,Calibration.Rotation);
        }

        void SyncResolvedTargets()
        {
            removal.Clear();
            foreach(var item in targets)
            {
                if(!item.Value){removal.Add(item.Key);continue;}
                if(item.Value.Record.Outcome==CloudOutcome.Active)continue;
                if(hovered==item.Value){hovered=null;dwellProgress=0;}
                if(item.Value.Record.Outcome==CloudOutcome.Selected && sound)sound.PlayOneShot(chime,0.18f);
                item.Value.Resolve(item.Value.Record.Outcome);removal.Add(item.Key);
            }
            foreach(var id in removal)targets.Remove(id);
        }

        void UpdatePointer(double now,double elapsed)
        {
            var ray=Input.PointerRay;
            bool valid=Input.HeadTracked && Input.ControllerTracked && Input.PointerTracked;
            RaycastHit info=default;
            bool hit=valid && Physics.Raycast(ray,out info,20,(1<<8)|(1<<9));
            Vector3 endpoint=hit?info.point:ray.GetPoint(5);
            pointer.enabled=Input.IsXR && valid;pointer.SetPosition(0,ray.origin);pointer.SetPosition(1,endpoint);
            var button=hit?info.collider.GetComponent<CloudreachButton>():null;
            if(button!=hoveredButton){if(hoveredButton)hoveredButton.Hover(false);hoveredButton=button;buttonSince=now;if(button)button.Hover(true);}
            if(button && (Input.TriggerDown || (Mode!=SelectionMode.Trigger && now-buttonSince>=1.6)))
            {buttonSince=now+100;button.Press();}
            elapsed=Time.realtimeSinceStartupAsDouble-startTime;
            var cloud=IsRunning && hit?info.collider.GetComponentInParent<CloudTarget>():null;
            if(cloud && cloud.Record.Outcome!=CloudOutcome.Active)cloud=null;
            if(cloud!=hovered)
            {
                if(hovered){Engine.TargetExit(hovered.Record.CloudId,elapsed);hovered.SetTargeted(false);}
                hovered=cloud;dwellProgress=0;
                if(cloud){Engine.TargetEnter(cloud.Record.CloudId,elapsed);cloud.SetTargeted(true);}
            }
            if(IsRunning && Input.TriggerDown)
                Engine.Log("TriggerPressed",elapsed,new Dictionary<string,object>{{"HitCloudId",hovered?hovered.Record.CloudId:null},{"HitUI",button!=null}});
            if(hovered && IsRunning)
            {
                lastHit=info.point;
                dwellProgress=hovered.Record.CurrentTargetingSince.HasValue?Mathf.Clamp01((float)(elapsed-hovered.Record.CurrentTargetingSince.Value)/resolved.DwellDuration):0;
                if(Input.TriggerDown && resolved.SelectionMode!=SelectionMode.Dwell)Engine.TrySelect(hovered.Record.CloudId,SelectionMethod.Trigger,elapsed);
                else if(resolved.SelectionMode!=SelectionMode.Trigger && dwellProgress>=1)Engine.TrySelect(hovered.Record.CloudId,SelectionMethod.Dwell,elapsed);
            }
            DrawDwell(endpoint,hovered && IsRunning && resolved.SelectionMode!=SelectionMode.Trigger?dwellProgress:0,valid);
        }

        void CreatePointer()
        {
            pointer=Line("Controller ray",new Color(0.43f,0.79f,0.75f,0.6f),0.003f);pointer.positionCount=2;
            dwellRing=Line("Dwell progress",new Color(0.1f,0.48f,0.43f),0.008f);dwellRing.positionCount=48;
        }
        LineRenderer Line(string name,Color color,float width)
        {
            var go=new GameObject(name);go.transform.SetParent(transform);var line=go.AddComponent<LineRenderer>();line.material=new Material(Shader.Find("Sprites/Default"));line.startColor=line.endColor=color;line.startWidth=line.endWidth=width;line.useWorldSpace=true;return line;
        }
        void DrawDwell(Vector3 point,float progress,bool valid)
        {
            dwellRing.enabled=valid && progress>0;
            if(!dwellRing.enabled)return;
            Vector3 right=Input.Head.transform.right,up=Input.Head.transform.up;
            for(int i=0;i<48;i++){float a=(i/47f)*progress*Mathf.PI*2;dwellRing.SetPosition(i,point-Input.PointerRay.direction*0.02f+(right*Mathf.Sin(a)+up*Mathf.Cos(a))*0.04f);}
        }
        void CreateAudio()
        {
            sound=gameObject.AddComponent<AudioSource>();sound.spatialBlend=0;
            int n=22050;var data=new float[n];for(int i=0;i<n;i++){float t=i/44100f;data[i]=(Mathf.Sin(t*2*Mathf.PI*660)+Mathf.Sin(t*2*Mathf.PI*990)*0.3f)*Mathf.Exp(-t*10)*Mathf.Min(1,t*50)*0.2f;}
            chime=AudioClip.Create("Cloudreach soft selection",n,1,44100,false);chime.SetData(data,0);
            var ambient=AmbientClip?AmbientClip:Resources.Load<AudioClip>("CloudreachWind");
            if(ambient)
            {
                var source=gameObject.AddComponent<AudioSource>();source.clip=ambient;source.loop=true;source.spatialBlend=0;source.volume=AmbientVolume;source.Play();
            }
        }
        void UpdateHUD()
        {
            var stats=Engine==null?null:Engine.Stats;
            string selection=Mode==SelectionMode.Both?"Trigger + dwell":Mode.ToString();
            HUD.Show(IsRunning,Engine?.Record.IsFinalized==true,Postures[(int)Posture].DisplayName,Difficulties[DifficultyIndex].DisplayName,selection,Input.ControllerSide,
                stats?.RemainingTime??SessionDuration,stats?.SelectedCount??0,stats?.ExpiredCount??0,stats?.CancelledCount??0,stats?.AccuracyPercent,stats?.AverageTimeToSelection);
        }
        public void CyclePosture(){if(IsRunning)return;Posture=(CloudPosture)(((int)Posture+1)%Postures.Length);ApplyPosture();Engine=null;Calibrate();}
        public void CycleDifficulty(){if(!IsRunning){DifficultyIndex=(DifficultyIndex+1)%Difficulties.Length;Engine=null;}}
        public void CycleMode(){if(!IsRunning){Mode=(SelectionMode)(((int)Mode+1)%3);Engine=null;}}
        public void CycleHand(){if(!IsRunning){Input.UseLeftController=!Input.UseLeftController;Engine=null;}}
        void ApplyPosture()
        {
            if(LyingEnvironment)LyingEnvironment.SetActive(Posture==CloudPosture.LyingDown);
            if(SeatedEnvironment)SeatedEnvironment.SetActive(Posture==CloudPosture.Seated);
            if(StandingEnvironment)StandingEnvironment.SetActive(Posture==CloudPosture.Standing);
            Input.SetDesktopPosture(Posture);
        }
        void TrackingOriginChanged(XRInputSubsystem subsystem){if(IsRunning)EndSession("TrackingOriginChanged");HUD.Notice="Tracking origin changed. Calibrate before your next session.";Calibration=null;}
        void OnApplicationFocus(bool focus){if(!focus && Input && Input.IsXR && IsRunning)EndSession("ApplicationFocusLost");}
        void OnApplicationQuit(){if(IsRunning)EndSession("ApplicationQuit");if(exportTask!=null)try{exportTask.Wait(3000);}catch(Exception e){Debug.LogException(e);}}
        void OnDestroy(){foreach(var subsystem in inputSubsystems)subsystem.trackingOriginUpdated-=TrackingOriginChanged;}
    }
}
