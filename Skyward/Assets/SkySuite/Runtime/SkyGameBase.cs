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
using UnityEngine.SceneManagement;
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
        public GameObject[] CloudModels;
        public GameObject BirdModel, PlantModel;
        public float SessionDuration=180, DwellSeconds=1.5f;
        public bool RoundTimerEnabled = true;
        public bool ShowPlayerTimer { get; private set; }
        public string CloudBoxDirection { get; private set; } = "FromLeft";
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
        public virtual float PlatformSpeedMultiplierSetting { get => 1f; set { } }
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
        SkyRoundJournal roundJournal;
        SkyRoundQuality roundQuality;
        string reportFolder;
        double roundStartedRealtime, activeSeconds, pausedSeconds, nextTrackingSample;
        double RoundWallSeconds => Time.realtimeSinceStartupAsDouble - roundStartedRealtime;
        object environmentSnapshot;
        readonly Dictionary<string, Opportunity> opportunities = new Dictionary<string, Opportunity>();
        int nextOpportunityId;
        int openedOpportunities, selectedOpportunities, censoredOpportunities;
        int controllerAttempts, controllerSelections, dwellStarts, dwellSelections, dwellInterruptions;

        sealed class Opportunity
        {
            public int Id;
            public SkyTarget Target;
            public int Modes;
            public double StartedActiveSeconds;
        }
        LineRenderer controllerLine, dwellRing;
        GameObject headDot;
        bool finalizing;
        double menuRefresh;
        public float GazeProgress{get;private set;}
        public int InputChoice=>InputMode;
        public bool Finalizing=>finalizing;
        sealed class SceneResetState
        {
            public int BuildIndex;
            public JObject Settings;
            public string ReportPath;
        }

        static SceneResetState pendingSceneReset;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ClearPendingSceneReset() => pendingSceneReset = null;

        public bool MasterControlEnabled { get; private set; }
        public bool UseCloudSpawnBoxes { get; private set; }
        public bool SceneResetting { get; private set; }
        public bool CanResetScene => SettingsReady && gameObject.scene.buildIndex >= 0;
        bool RoundInProgress => IsPlaying || State == SkySessionState.Paused;
        bool SettingsReady => WorldReady && !SceneResetting && !finalizing && !ResultsTransitionInProgress;
        public bool CanConfigureBetweenRounds => SettingsReady && !RoundInProgress;
        public bool CanConfigure => SettingsReady && (!RoundInProgress || MasterControlEnabled);
        public bool CanStartSession => CanConfigureBetweenRounds && (!Input.IsXR || Input.HeadTracked);
        public bool LauncherControlled{get;private set;}

        protected abstract void CreateWorld();
        protected abstract void TickWorld(float delta);
        protected virtual void SessionStarted(){}
        protected virtual void SessionEnded(string reason){}
        protected virtual bool AllowTimerExpiry => true;
        protected virtual bool ResultsTransitionInProgress => false;
        protected virtual void PresentResults(string reason) => ShowResults();
        protected void ShowResults() => Menu.SetVisible(true);
        protected virtual void WorldRecalibrated(){}
        protected virtual void PrepareSessionTargets() { }
        protected virtual void GameSettingsChanged(bool initializing){}
        protected virtual bool CanSelect(SkyTarget target,bool gaze)=>true;
        protected virtual bool CanScoreTarget(SkyTarget target, bool gaze) => CanSelect(target, gaze);
        protected virtual object DescribeTarget(SkyTarget target) => null;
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
            var reset = pendingSceneReset;
            if (reset != null && reset.BuildIndex == gameObject.scene.buildIndex)
            {
                pendingSceneReset = null;
                SceneResetting = true;
                LastReportPath = reset.ReportPath;
            }
            else
            {
                reset = null;
            }
            SkyLauncherConnection.Bind(bridge);
            string configPath=SkyLauncherConnection.Argument("--skysuite-config");
            if (reset != null || !string.IsNullOrEmpty(configPath))
            {
                try
                {
                    var values = reset?.Settings ?? JObject.Parse(File.ReadAllText(configPath));
                    var settings = SkyLaunchSettings.Resolve(this, values);
                    MasterControlEnabled = SkyLaunchSettings.Boolean(values, "masterControlEnabled", false);
                    ApplySettings(settings, true);
                }
                catch(Exception exception)
                {
                    SceneResetting = false;
                    Notice = (reset != null ? "Scene reset failed: " : "Launch settings could not be loaded: ") + exception.Message;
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
            SkyPlayerTimer.Create(this);
            SubsystemManager.GetSubsystems(subsystems);
            foreach(var subsystem in subsystems)subsystem.trackingOriginUpdated+=OriginChanged;
            if (SceneResetting)
            {
                SceneResetting = false;
                Notice = "Scene reset. Ready for a new round.";
            }
            Debug.Log("SKYSUITE_WORLD_READY "+GameTitle+" | session has not started");
        }

        void Update()
        {
            if (!WorldReady || SceneResetting)
            {
                return;
            }
            float delta=Time.unscaledDeltaTime;
            if (IsPlaying)
            {
                activeSeconds += delta;
                SampleTrackingQuality(delta);
            }
            else if (State == SkySessionState.Paused)
            {
                pausedSeconds += delta;
            }
            WorldTime+=delta;TickWorld(delta);
            if(IsPlaying)
            {
                double updatedTime = SessionTime + delta;
                // Shortening a live round can end it immediately without rewriting time already played.
                SessionTime = RoundTimerEnabled ? Math.Max(SessionTime, Math.Min(SessionDuration, updatedTime)) : updatedTime;
                foreach(var target in targets)if(target && !exposureStarts.ContainsKey(target.Id) && (CanSelect(target,false) || CanSelect(target,true)))exposureStarts[target.Id]=SessionTime;
                RefreshOpportunities();
                if(Input.IsXR && !Input.HeadTracked)EndSession("HeadTrackingLost");
                else if (RoundTimerEnabled && SessionTime >= SessionDuration && AllowTimerExpiry)
                {
                    EndSession("TimerElapsed");
                }
            }
            if(Input.EndRequested && (IsPlaying || State==SkySessionState.Paused))EndSession("UserEnded");
            if(Input.StartRequested){if(State==SkySessionState.Paused)ResumeSession();else if(IsPlaying)PauseSession();else StartSession();}
            if(Input.CalibrateRequested && !IsPlaying && State!=SkySessionState.Paused)Calibrate();
            var keyboard=Keyboard.current;
            if(keyboard?.pKey.wasPressedThisFrame==true){if(IsPlaying)PauseSession();else if(State==SkySessionState.Paused)ResumeSession();}
            if(keyboard?.oKey.wasPressedThisFrame==true && !IsPlaying && !string.IsNullOrEmpty(LastReportPath))Application.OpenURL(new Uri(LastReportPath).AbsoluteUri);
            ProcessPointers();
            if (IsPlaying && CapturePoses && Time.realtimeSinceStartupAsDouble >= lastPose)
            {
                lastPose = Time.realtimeSinceStartupAsDouble + 0.05;
                CapturePoseSample(delta);
            }
            if(Time.realtimeSinceStartupAsDouble>=menuRefresh){Menu.Refresh();menuRefresh=Time.realtimeSinceStartupAsDouble+0.2;}
        }

        public void StartSession()
        {
            if(!CanStartSession)return;
            Notice = "Round in progress.";
            State=SkySessionState.Playing;Score=0;SuccessfulSelections=0;SessionTime=0;startedUtc=DateTime.UtcNow;sessionId=Guid.NewGuid().ToString("N");
            LastReportPath=null;observations.Clear();events.Clear();poses.Clear();exposureStarts.Clear();gazeTarget=null;GazeProgress=0;droppedPoses=droppedEvents=0;
            roundStartedRealtime = Time.realtimeSinceStartupAsDouble;
            activeSeconds = pausedSeconds = nextTrackingSample = lastPose = 0;
            roundQuality = new SkyRoundQuality();
            opportunities.Clear();
            nextOpportunityId = openedOpportunities = selectedOpportunities = censoredOpportunities = 0;
            controllerAttempts = controllerSelections = dwellStarts = dwellSelections = dwellInterruptions = 0;
            PrepareSessionTargets();
            foreach(var target in targets)if(target && (CanSelect(target,false) || CanSelect(target,true)))exposureStarts[target.Id]=0;
            calibrationSnapshot = new
            {
                Position = WorldFrame.position,
                Rotation = WorldFrame.rotation,
                HeadPosition = CapturePoses ? Input.Head.transform.position : (Vector3?)null,
                HeadRotation = CapturePoses ? Input.Head.transform.rotation : (Quaternion?)null,
                Coordinates = "Unity world meters; quaternion x,y,z,w; calibrated +Z forward, +X right, +Y up"
            };
            settingsSnapshot=new{Game=GameTitle,Posture=Posture.ToString(),Difficulty,SessionDuration,RoundTimerEnabled,ShowPlayerTimer,DwellSeconds,CapturePoses,InputMode=InputModeName,
                Controller=Input.ControllerSide,Audio=SoothingAudio.Labels[Audio.Choice],AudioVolume=Audio.Volume,ShowConfigurationDebug,MasterControlEnabled,UseCloudSpawnBoxes,Additional=AdditionalSettings()};
            environmentSnapshot = new
            {
                UnityVersion = Application.unityVersion,
                Scene = gameObject.scene.name,
                Platform = Application.platform,
                InputSource = Input.IsXR ? "OpenXR" : "DesktopSimulation",
                OpenXRRuntime = Input.IsXR ? OpenXRRuntime.name : null,
                GraphicsApi = SystemInfo.graphicsDeviceType,
                CameraVerticalFieldOfView = Input.Head.fieldOfView,
                CameraFarClipMetres = Input.Head.farClipPlane,
                StereoRendering = Input.Head.stereoEnabled,
                CapturePoses
            };
            reportFolder = SkyRoundQuality.CreateFolderPath(Application.persistentDataPath, startedUtc, sessionId);
            roundJournal = new SkyRoundJournal(reportFolder, sessionId);
            WriteRound("round_start", new
            {
                Game = GameTitle, GameVersion = Application.version, StartedUtc = startedUtc,
                ParticipantCode, CapturePoses, Settings = settingsSnapshot, Calibration = calibrationSnapshot,
                Environment = environmentSnapshot, InputSource = Input.IsXR ? "OpenXR" : "DesktopSimulation"
            });
            LogEvent("SessionStarted",new{ExistingWorldTargets=targets.Count,WorldSeconds=WorldTime});
            SessionStarted();
            RefreshOpportunities();
            Menu.SetVisible(false);
            Debug.Log("SKYSUITE_SESSION_STARTED "+GameTitle+" "+sessionId);
        }
        public void PauseSession()
        {
            if (!IsPlaying)
            {
                return;
            }
            EndHeadDwell("Paused");
            CloseAllOpportunities("Paused");
            LogEvent("SessionPaused");
            State = SkySessionState.Paused;
            Notice="Session paused. The world continues moving.";Menu.SetVisible(true);
        }
        public void ResumeSession()
        {
            if(State!=SkySessionState.Paused || (Input.IsXR && !Input.HeadTracked))return;
            State=SkySessionState.Playing;foreach(var target in targets)if(target)exposureStarts[target.Id]=SessionTime;
            gazeTarget=null;GazeProgress=0;LogEvent("SessionResumed");
            RefreshOpportunities();
            Menu.SetVisible(false);
        }
        public void EndSession(string reason="UserEnded")
        {
            if(!IsPlaying && State!=SkySessionState.Paused)return;
            EndHeadDwell(reason);
            CloseAllOpportunities("RoundEnded");
            LogEvent("SessionEnded",new{Reason=reason,Score,SuccessfulSelections});
            SessionEnded(reason);
            State=SkySessionState.Results;gazeTarget=null;GazeProgress=0;
            Notice="Session complete. The world keeps going.";
            Export(reason);
            PresentResults(reason);
            Debug.Log("SKYSUITE_SESSION_ENDED "+GameTitle+" / "+reason);
        }
        public void Calibrate()
        {
            if (IsPlaying || State == SkySessionState.Paused || ResultsTransitionInProgress ||
                !Input || !Input.Head || (Input.IsXR && !Input.HeadTracked))
            {
                return;
            }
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

        public void SetMasterControl(bool enabled)
        {
            if (!WorldReady)
            {
                throw new InvalidOperationException("Master control is available after the game is ready.");
            }
            if (MasterControlEnabled == enabled)
            {
                return;
            }
            MasterControlEnabled = enabled;
            LogEvent("MasterControlChanged", new { Enabled = enabled });
        }

        public void Configure(JObject values)
        {
            if (!CanConfigure)
            {
                throw new InvalidOperationException("Settings are available between rounds or during a round with Master control enabled.");
            }

            var settings = SkyLaunchSettings.Resolve(this, values);
            JObject previous = null;
            if (RoundInProgress)
            {
                if (!string.Equals(settings.ParticipantCode, ParticipantCode ?? string.Empty, StringComparison.Ordinal) ||
                    settings.CapturePoses != CapturePoses || settings.Posture != Posture)
                {
                    throw new InvalidOperationException("Participant code, motion recording and posture stay fixed during a round.");
                }
                previous = SkyLaunchSettings.Snapshot(this);
                if (settings.InputMode != InputMode || settings.DwellSeconds != DwellSeconds)
                {
                    EndHeadDwell("SettingsChanged");
                }
            }

            ApplySettings(settings, false);
            if (previous != null)
            {
                var applied = SkyLaunchSettings.Snapshot(this);
                if (!JToken.DeepEquals(previous, applied))
                {
                    LogEvent("SettingsChanged", new { Previous = previous, Applied = applied });
                }
            }
        }
        void ApplySettings(SkyLaunchSettings settings,bool initializing)
        {
            bool postureChanged=Posture!=settings.Posture;
            SessionDuration=settings.DurationSeconds;DwellSeconds=settings.DwellSeconds;
            RoundTimerEnabled = settings.RoundTimerEnabled;
            ShowPlayerTimer = settings.ShowPlayerTimer;
            UseCloudSpawnBoxes = settings.UseCloudSpawnBoxes;
            CloudBoxDirection = settings.CloudBoxDirection;
            CapturePoses = settings.CapturePoses;
            ParticipantCode = settings.ParticipantCode;
            Difficulty=settings.Difficulty;InputMode=settings.InputMode;Input.UseLeftController=settings.LeftController;
            Posture=settings.Posture;Audio.SetChoice(settings.AudioChoice);Audio.SetVolume(settings.AudioVolume);
            ShowConfigurationDebug=settings.ShowConfigurationDebug;
            if (SupportsAscent)
            {
                AscentSetting = settings.AscentEnabled;
                PlatformSpeedMultiplierSetting = settings.PlatformSpeedMultiplier;
            }
            if(CloudOptions!=null && settings.CloudOptions!=null)CloudOptions.CopyFrom(settings.CloudOptions);
            GameSettingsChanged(initializing);
            if(!initializing && postureChanged){Input.SetDesktopPosture(Posture);Calibrate();}
            Menu?.Refresh();
        }
        public void RequestSceneReset()
        {
            if (!CanResetScene)
            {
                throw new InvalidOperationException("Scene reset is available once the game is ready and any previous report is saved.");
            }

            SceneResetting = true;
            StartCoroutine(ResetSceneAfterExport());
        }

        IEnumerator ResetSceneAfterExport()
        {
            bool hadActiveRound = RoundInProgress;
            // Acknowledge the command before collecting or exporting a potentially large round.
            yield return null;
            if (hadActiveRound)
            {
                EndSession("SceneReset");
            }

            // Keep the old scene and operator connection available until its report finishes.
            while (finalizing)
            {
                yield return null;
            }
            if (hadActiveRound && string.IsNullOrEmpty(LastReportPath))
            {
                SceneResetting = false;
                Notice = "Scene reset canceled because the current round report could not be saved.";
                yield break;
            }

            var settings = SkyLaunchSettings.Snapshot(this);
            settings["masterControlEnabled"] = MasterControlEnabled;
            int buildIndex = gameObject.scene.buildIndex;
            pendingSceneReset = new SceneResetState { BuildIndex = buildIndex, Settings = settings, ReportPath = LastReportPath };

            try
            {
                if (SceneManager.LoadSceneAsync(buildIndex, LoadSceneMode.Single) == null)
                {
                    throw new InvalidOperationException("Unity could not load the current scene.");
                }
            }
            catch (Exception exception)
            {
                pendingSceneReset = null;
                SceneResetting = false;
                Notice = "Scene reset failed: " + exception.Message;
                Debug.LogException(exception);
            }
        }

        public void RequestQuit()
        {
            if(IsPlaying || State==SkySessionState.Paused)EndSession("GameClosed");
            var quit = QuitAfterExport();
            if (!SceneResetting || !SkyLauncherConnection.TryRunOnConnection(quit))
            {
                StartCoroutine(quit);
            }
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
            targets.Add(target);
            createdAt[target.Id] = WorldTime;
            if (IsPlaying)
            {
                exposureStarts[target.Id] = SessionTime;
            }
            LogEvent("TargetRegistered", new { TargetId = target.Id, TargetKind = target.Kind, TargetIndex = target.Index });
            return target;
        }
        protected void UnregisterTarget(SkyTarget target, string endReason = "Departed", bool censored = false)
        {
            if (!target)
            {
                return;
            }
            if (gazeTarget == target)
            {
                EndHeadDwell(censored ? endReason : "TargetDeparted");
            }
            CloseOpportunity(target.Id, endReason, censored);
            LogEvent("TargetUnregistered", new { TargetId = target.Id, TargetKind = target.Kind, TargetIndex = target.Index });
            targets.Remove(target);
            exposureStarts.Remove(target.Id);
            createdAt.Remove(target.Id);
        }
        protected void MakeAvailable(SkyTarget target){if(target && IsPlaying)exposureStarts[target.Id]=SessionTime;}
        protected void Award(SkyTarget target,int points,string method,object detail=null)
        {
            if(!IsPlaying || !target || target.Marked)return;
            target.Marked=true;Score+=points;SuccessfulSelections++;
            double available=exposureStarts.TryGetValue(target.Id,out var value)?value:SessionTime;
            bool hadOpportunity = opportunities.TryGetValue(target.Id, out var opportunity);
            var observation = new{TargetId=target.Id,Kind=target.Kind,Points=points,Method=method,SessionSeconds=SessionTime,WorldSeconds=WorldTime,
                OpportunityId = hadOpportunity ? (int?)opportunity.Id : null,
                TimeFromOpportunitySeconds = hadOpportunity ? Math.Max(0d, activeSeconds - opportunity.StartedActiveSeconds) : (double?)null,
                WorldCreatedSeconds=createdAt.TryGetValue(target.Id,out var born)?born:WorldTime,AvailableSessionSeconds=available,
                TimeToSelection=SessionTime-available,WorldPosition=target.transform.position,CalibratedPosition=WorldFrame.InverseTransformPoint(target.transform.position),Detail=detail};
            observations.Add(observation);
            WriteRound("selection", observation);
            CloseOpportunity(target.Id, "Selected", false);
            LogEvent("TargetSelected",new{TargetId=target.Id,Points=points,Method=method});
        }
        protected void LogEvent(string type,object data=null)
        {
            if (!IsPlaying && State != SkySessionState.Paused)
            {
                return;
            }
            var entry = new { Type = type, SessionSeconds = SessionTime, WorldSeconds = WorldTime, Data = data };
            WriteRound("event", entry);
            if (events.Count < 50000)
            {
                events.Add(entry);
            }
            else
            {
                droppedEvents++;
            }
        }

        void WriteRound(string kind, object data)
        {
            roundJournal?.Write(kind, activeSeconds, RoundWallSeconds, WorldTime, data);
        }

        void SampleTrackingQuality(float delta)
        {
            roundQuality.Observe(delta, Input.HeadTracked, Input.ControllerTracked, Input.PointerTracked);
            if (RoundWallSeconds < nextTrackingSample)
            {
                return;
            }

            nextTrackingSample = RoundWallSeconds + 1d;
            WriteRound("tracking", new
            {
                InputSource = Input.IsXR ? "OpenXR" : "DesktopSimulation",
                Input.ControllerSide, Input.HeadTracked, Input.HeadTrackingState, Input.ControllerConnected,
                Input.ControllerTracked, Input.ControllerTrackingState, Input.PointerTracked, Input.PointerPoseSource,
                UnscaledFrameSeconds = delta
            });
        }

        void CapturePoseSample(float delta)
        {
            var sample = new
            {
                SessionSeconds = SessionTime, WorldSeconds = WorldTime, ActiveSeconds = activeSeconds, WallSeconds = RoundWallSeconds,
                UnscaledFrameSeconds = delta, Input.HeadTracked, Input.HeadTrackingState, Input.ControllerTracked,
                Input.ControllerConnected, Input.ControllerTrackingState, Input.PointerTracked, Input.PointerPoseSource,
                InputSource = Input.IsXR ? "OpenXR" : "DesktopSimulation", Input.ControllerSide,
                HeadPosition = Input.HeadTracked ? Input.Head.transform.position : (Vector3?)null,
                HeadRotation = Input.HeadTracked ? Input.Head.transform.rotation : (Quaternion?)null,
                ControllerPosition = Input.ControllerTracked ? Input.ControllerPosition : (Vector3?)null,
                ControllerRotation = Input.ControllerTracked ? Input.ControllerRotation : (Quaternion?)null,
                PointerOrigin = Input.PointerTracked ? Input.PointerRay.origin : (Vector3?)null,
                PointerDirection = Input.PointerTracked ? Input.PointerRay.direction : (Vector3?)null,
                RigPosition = Input.transform.position, RigRotation = Input.transform.rotation,
                WorldFramePosition = WorldFrame.position, WorldFrameRotation = WorldFrame.rotation,
                GazeTarget = gazeTarget ? gazeTarget.Id : null, PointerTarget = pointerTarget ? pointerTarget.Id : null,
                GazeProgress, TriggerPressed = Input.TriggerDown,
                Targets = targets.Where(target => target).ToDictionary(target => target.Id, target => target.transform.position)
            };
            WriteRound("pose", sample);
            if (poses.Count < 20000)
            {
                poses.Add(sample);
            }
            else
            {
                droppedPoses++;
            }
        }

        void RefreshOpportunities()
        {
            foreach (var target in targets)
            {
                if (!target)
                {
                    continue;
                }
                int modes = 0;
                if (!target.Marked)
                {
                    if (InputMode != 1 && CanScoreTarget(target, false))
                    {
                        modes |= 1;
                    }
                    if (InputMode != 0 && CanScoreTarget(target, true))
                    {
                        modes |= 2;
                    }
                }
                if (opportunities.TryGetValue(target.Id, out var current))
                {
                    if (current.Modes == modes)
                    {
                        continue;
                    }
                    CloseOpportunity(target.Id, modes == 0 ? "Ineligible" : "InputModesChanged", modes != 0);
                }
                if (modes == 0)
                {
                    continue;
                }

                var opportunity = new Opportunity { Id = ++nextOpportunityId, Target = target, Modes = modes, StartedActiveSeconds = activeSeconds };
                opportunities.Add(target.Id, opportunity);
                openedOpportunities++;
                WriteRound("opportunity_open", new
                {
                    OpportunityId = opportunity.Id, TargetId = target.Id, TargetKind = target.Kind, TargetIndex = target.Index,
                    InputModes = OpportunityModes(modes), TargetPosition = target.transform.position,
                    CalibratedTargetPosition = WorldFrame.InverseTransformPoint(target.transform.position), Context = DescribeTarget(target)
                });
            }
        }

        static string OpportunityModes(int modes) => modes == 3 ? "Both" : modes == 1 ? "ControllerTrigger" : "HeadDwell";

        void CloseOpportunity(string targetId, string reason, bool censored)
        {
            if (!opportunities.TryGetValue(targetId, out var opportunity))
            {
                return;
            }
            ReportOpportunityEnd(targetId, opportunity, reason, censored);
            opportunities.Remove(targetId);
        }

        void CloseAllOpportunities(string reason)
        {
            foreach (var entry in opportunities)
            {
                ReportOpportunityEnd(entry.Key, entry.Value, reason, true);
            }
            opportunities.Clear();
        }

        void ReportOpportunityEnd(string targetId, Opportunity opportunity, string reason, bool censored)
        {
            if (reason == "Selected")
            {
                selectedOpportunities++;
            }
            if (censored)
            {
                censoredOpportunities++;
            }
            var target = opportunity.Target;
            WriteRound("opportunity_close", new
            {
                OpportunityId = opportunity.Id, TargetId = targetId,
                TargetKind = target ? target.Kind : null, TargetIndex = target ? (int?)target.Index : null,
                InputModes = OpportunityModes(opportunity.Modes), EndReason = reason,
                opportunity.StartedActiveSeconds, DurationSeconds = Math.Max(0d, activeSeconds - opportunity.StartedActiveSeconds),
                Censored = censored, Context = target ? DescribeTarget(target) : null
            });
        }

        void EndHeadDwell(string reason)
        {
            if (!gazeTarget)
            {
                return;
            }
            var target = gazeTarget;
            dwellInterruptions++;
            LogEvent("HeadDwellEnded", new
            {
                TargetId = target.Id, EndReason = reason,
                OpportunityId = opportunities.TryGetValue(target.Id, out var opportunity) ? (int?)opportunity.Id : null,
                HeldSeconds = Math.Max(0d, Time.realtimeSinceStartupAsDouble - gazeSince),
                Progress = GazeProgress
            });
            gazeTarget = null;
            GazeProgress = 0;
        }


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
            if (InputMode != 1 && Input.TriggerDown)
            {
                var attempted = pointerTarget;
                var offer = attempted && opportunities.TryGetValue(attempted.Id, out var offered) ? (int?)offered.Id : null;
                bool canInteract = attempted && !attempted.Marked && CanSelect(attempted, false);
                var context = attempted ? DescribeTarget(attempted) : null;
                int before = SuccessfulSelections;
                if (canInteract)
                {
                    SelectTarget(attempted, "ControllerTrigger");
                }
                bool selected = SuccessfulSelections > before;
                controllerAttempts++;
                if (selected)
                {
                    controllerSelections++;
                }
                string outcome = selected ? "Selected" : !hasPointer ? "PointerUnavailable" : !attempted ? "NoTarget" :
                    attempted.Marked ? "AlreadySelected" : canInteract ? "NoScore" : "Ineligible";
                LogEvent("ControllerTriggerAttempt", new
                {
                    TargetId = attempted ? attempted.Id : null, OpportunityId = offer, Outcome = outcome,
                    Input.ControllerTracked, Input.PointerTracked, Input.PointerPoseSource, Context = context
                });
            }

            var seen = headHit ? gazeHit.collider.GetComponentInParent<SkyTarget>() : null;
            if (InputMode == 0 || !seen || seen.Marked || !CanSelect(seen, true))
            {
                seen = null;
            }
            if (seen != gazeTarget)
            {
                if (gazeTarget)
                {
                    EndHeadDwell(gazeTarget.Marked ? "SelectedByAnotherInput" :
                        seen ? "TargetChanged" : Input.HeadTracked ? "LostEligibleTarget" : "HeadTrackingLost");
                }
                gazeTarget = seen;
                gazeSince = Time.realtimeSinceStartupAsDouble;
                GazeProgress = 0f;
                if (seen)
                {
                    dwellStarts++;
                    LogEvent("HeadDwellStarted", new
                    {
                        TargetId = seen.Id,
                        OpportunityId = opportunities.TryGetValue(seen.Id, out var offer) ? (int?)offer.Id : null
                    });
                }
            }
            if (gazeTarget)
            {
                double heldSeconds = Time.realtimeSinceStartupAsDouble - gazeSince;
                GazeProgress = Mathf.Clamp01((float)(heldSeconds / DwellSeconds));
                if (GazeProgress >= 1f)
                {
                    var selected = gazeTarget;
                    var offer = opportunities.TryGetValue(selected.Id, out var offered) ? (int?)offered.Id : null;
                    int before = SuccessfulSelections;
                    gazeTarget = null;
                    GazeProgress = 0f;
                    SelectTarget(selected, "HeadDwell");
                    bool scored = SuccessfulSelections > before;
                    if (scored)
                    {
                        dwellSelections++;
                    }
                    else
                    {
                        dwellInterruptions++;
                    }
                    LogEvent("HeadDwellEnded", new
                    {
                        TargetId = selected.Id, OpportunityId = offer, EndReason = scored ? "Selected" : "ThresholdWithoutScore",
                        HeldSeconds = heldSeconds, Progress = 1f
                    });
                }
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
            finalizing = true;
            try
            {
                double finishedWall = RoundWallSeconds;
                DateTime endedUtc = DateTime.UtcNow;
                var summary = new
                {
                    EndReason = reason, EndedUtc = endedUtc, ElapsedSeconds = SessionTime,
                    ActiveSeconds = activeSeconds, PausedSeconds = pausedSeconds, WallSeconds = finishedWall,
                    Score, SuccessfulSelections
                };
                var quality = roundQuality.Snapshot();
                var gameplay = new
                {
                    OpportunitiesOpened = openedOpportunities, OpportunitiesSelected = selectedOpportunities,
                    OpportunitiesCensored = censoredOpportunities,
                    ClosedWithoutSelection = openedOpportunities - selectedOpportunities - censoredOpportunities,
                    ControllerTriggerAttempts = controllerAttempts, ControllerTriggerSelections = controllerSelections,
                    HeadDwellsStarted = dwellStarts, HeadDwellSelections = dwellSelections, HeadDwellInterruptions = dwellInterruptions
                };
                var record = new Dictionary<string, object>
                {
                    ["SchemaVersion"] = "2.1", ["Game"] = GameTitle, ["Version"] = Application.version,
                    ["SessionId"] = sessionId, ["ParticipantCode"] = ParticipantCode, ["StartedUtc"] = startedUtc, ["EndedUtc"] = endedUtc,
                    ["EndReason"] = reason, ["ElapsedSeconds"] = SessionTime, ["Score"] = Score, ["SuccessfulSelections"] = SuccessfulSelections,
                    ["Settings"] = settingsSnapshot, ["Calibration"] = calibrationSnapshot, ["Environment"] = environmentSnapshot,
                    ["InputSource"] = Input.IsXR ? "OpenXR" : "DesktopSimulation",
                    ["OpenXRRuntime"] = Input.IsXR ? OpenXRRuntime.name : "Unavailable in desktop simulation",
                    ["Timing"] = new { ActiveSeconds = activeSeconds, PausedSeconds = pausedSeconds, WallSeconds = finishedWall },
                    ["TrackingQuality"] = quality, ["GameplayMetrics"] = gameplay,
                    ["Observations"] = observations.ToArray(), ["Events"] = events.ToArray(), ["Poses"] = poses.ToArray(),
                    ["Telemetry"] = new
                    {
                        CapturePoses, RequestedHz = 20, PoseLimit = 20000, StoredSamples = poses.Count,
                        DroppedPoseSamples = droppedPoses, DroppedEvents = droppedEvents,
                        Interpretation = "Head pointing, controller-device motion, and system eligibility describe the task. The headset ray is not eye tracking."
                    }
                };

                var journal = roundJournal;
                roundJournal = null;
                var journalWrite = journal.Complete(activeSeconds, finishedWall, WorldTime, summary);
                string folder = reportFolder;
                string gameTitle = GameTitle;
                string scoreSummary = $"Points: <b>{Score}</b> · Marked: {SuccessfulSelections} · Elapsed: {SessionTime.ToString("0.0", CultureInfo.InvariantCulture)} seconds";
                var htmlDetails = new { Settings = settingsSnapshot, GameplayMetrics = gameplay, TrackingQuality = quality, Observations = observations.ToArray() };
                bool journalComplete = false;

                // Export captures the finished pose and score before a game's results transition resets the world.
                exportWrite = Task.Run(async () =>
                {
                    var status = await journalWrite.ConfigureAwait(false);
                    string journalPath = Path.Combine(folder, SkyRoundJournal.FileName);
                    journalComplete = status.EndRecordWritten && journal.DroppedRecords == 0;
                    record["Journal"] = new
                    {
                        File = File.Exists(journalPath) ? SkyRoundJournal.FileName : null,
                        Complete = journalComplete, status.EndRecordWritten, status.WrittenRecords,
                        journal.DroppedRecords, status.Error
                    };
                    Directory.CreateDirectory(folder);
                    File.WriteAllText(Path.Combine(folder, "session.json"), CloudreachSerialization.ToJson(record));
                    string title = System.Net.WebUtility.HtmlEncode(gameTitle);
                    string journalLink = File.Exists(journalPath)
                        ? "<p><a href='round.jsonl'>Round event and telemetry log</a></p>"
                        : "";
                    string html = "<!doctype html><meta charset='utf-8'><title>" + title + " session</title>" +
                        "<style>body{font:17px system-ui;background:#eef4ef;color:#214541;max-width:900px;margin:50px auto;padding:30px}" +
                        "h1{font-weight:500}pre{white-space:pre-wrap;font-size:13px;background:white;padding:24px;border-radius:20px}" +
                        "a{color:#286d60}</style><h1>" + title + " session</h1><p>" + scoreSummary + "</p>" +
                        "<p><a href='session.json'>Full JSON report</a></p>" + journalLink +
                        "<p>System eligibility and device tracking describe task performance.</p><pre>" +
                        System.Net.WebUtility.HtmlEncode(CloudreachSerialization.ToJson(htmlDetails)) + "</pre>";
                    File.WriteAllText(Path.Combine(folder, "report.html"), html);
                });
                await exportWrite;
                LastReportPath = Path.Combine(folder, "report.html");
                Notice = journalComplete
                    ? "Report saved locally. Press O to open it."
                    : "Report saved. Some round log records could not be written.";
                Debug.Log("SKYSUITE_REPORT " + LastReportPath);
            }
            catch (Exception exception)
            {
                Notice = "Report could not be saved: " + exception.Message;
                Debug.LogException(exception);
            }
            finally
            {
                finalizing = false;
            }
        }
        void OriginChanged(XRInputSubsystem subsystem)
        {if(IsPlaying || State==SkySessionState.Paused)EndSession("TrackingOriginChanged");Notice="Tracking origin changed. Recalibrate before starting.";}
        void OnApplicationFocus(bool focus){if(!focus && !LauncherControlled && Input && Input.IsXR && IsPlaying)PauseSession();}
        void OnApplicationQuit(){if(IsPlaying || State==SkySessionState.Paused)EndSession("ApplicationQuit");if(exportWrite!=null)try{exportWrite.Wait(2000);}catch(Exception exception){Debug.LogWarning(exception.Message);}}
        void OnDestroy()
        {
            roundJournal?.Complete(activeSeconds, RoundWallSeconds, WorldTime);
            foreach (var subsystem in subsystems)
            {
                subsystem.trackingOriginUpdated -= OriginChanged;
            }
        }
    }
}
