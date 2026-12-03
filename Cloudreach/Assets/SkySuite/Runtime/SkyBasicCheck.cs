using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cloudreach;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace SkySuite
{
    /// <summary>Opt-in short startup check; gameplay appearance and feel are reviewed manually.</summary>
    public sealed class SkyBasicCheck : MonoBehaviour
    {
        const string CloudLevelsArgument = "--cloudreach-levels-check";
        readonly List<string> failures=new List<string>();
        string folder;
        SkyGameBase game;
        bool finished;
        bool configurationDebugOnly;
        bool cloudControlsOnly,cloudPaceOnly,cloudHeadDwell,cloudControllerTrigger;
        bool cloudBoxesOnly;
        bool cloudLevelsOnly;
        SkyCloudSpawnBox[] probeBoxes;
        int openingPacedClouds;
        readonly List<float> pacedArrivalSeconds=new List<float>();
        double headMarkSeconds,triggerMarkSeconds,measuredCloudSpeed;
        float began;
        Mouse virtualMouse;
        InputSettings originalSettings;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Activate()
        {
            var arguments = Environment.GetCommandLineArgs();
            bool boxes = Array.Exists(arguments, argument => argument == "--cloudreach-box-check");
            if (!boxes && !Array.Exists(arguments, argument => argument == "--basic-check" || argument == "--configuration-debug-check" ||
                argument == "--cloudreach-controls-check" || argument == "--cloudreach-pace-check" || argument == CloudLevelsArgument))
            {
                return;
            }
            var check = new GameObject("Basic startup check").AddComponent<SkyBasicCheck>();
            if (boxes)
            {
                check.cloudBoxesOnly = true;
                foreach (var marker in SkyCloudSpawnBox.FindActive(check.gameObject.scene))
                {
                    marker.enabled = false;
                }
                check.probeBoxes = new[]
                {
                    CreateProbeBox("Spawn box check left", new Vector3(-6f, 9f, 4f), Quaternion.Euler(12f, 33f, 7f), 8),
                    CreateProbeBox("Spawn box check right", new Vector3(6f, 9f, 4f), Quaternion.Euler(-17f, -38f, -10f), 24)
                };
            }
        }
        static SkyCloudSpawnBox CreateProbeBox(string name, Vector3 position, Quaternion rotation, int weight)
        {
            var marker = new GameObject(name).AddComponent<SkyCloudSpawnBox>();
            marker.transform.SetPositionAndRotation(position, rotation);
            marker.transform.localScale = new Vector3(.8f, 1.3f, 1.2f);
            marker.Size = new Vector3(3.4f, 2f, 2.6f);
            marker.CloudCount = weight;
            return marker;
        }
        IEnumerator Start()
        {
            began=Time.realtimeSinceStartup;
            configurationDebugOnly=Array.Exists(Environment.GetCommandLineArgs(),a=>a=="--configuration-debug-check");
            cloudControlsOnly=Array.Exists(Environment.GetCommandLineArgs(),a=>a=="--cloudreach-controls-check");
            cloudPaceOnly=Array.Exists(Environment.GetCommandLineArgs(),a=>a=="--cloudreach-pace-check");
            cloudLevelsOnly=Environment.GetCommandLineArgs().Contains(CloudLevelsArgument);
            string scratch=Environment.GetEnvironmentVariable("SKYSUITE_SCRATCH");
            string suffix=cloudLevelsOnly?"-cloud-levels":cloudBoxesOnly?"-cloud-boxes":cloudControlsOnly?"-cloud-controls":cloudPaceOnly?"-cloud-pace":configurationDebugOnly?"-configuration-debug":"-basic";
            folder=Path.Combine(string.IsNullOrEmpty(scratch)?Application.temporaryCachePath:scratch,Application.productName+suffix);Directory.CreateDirectory(folder);
            Application.logMessageReceived+=Log;
            yield return new WaitForSecondsRealtime(2);
            game=FindFirstObjectByType<SkyGameBase>();
            if(!game || !game.WorldReady){failures.Add("Persistent world did not initialize");Finish();yield break;}
            if(cloudLevelsOnly){yield return CheckCloudreachLevels();Finish();yield break;}
            if(cloudBoxesOnly){yield return CheckCloudreachBoxes();Finish();yield break;}
            if(cloudControlsOnly){yield return CheckCloudreachControls();Finish();yield break;}
            if(cloudPaceOnly){yield return CheckCloudreachPace();Finish();yield break;}
            if(configurationDebugOnly){yield return CheckConfigurationDebug();Finish();yield break;}
            if(game.Targets.Count<2)failures.Add("World did not prewarm multiple targets before Start");
            var originalTargets=game.Targets.Where(t=>t).Select(t=>t.Id).ToArray();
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
                var candidates=game.Targets.Where(t=>t && !t.Marked &&
                    Vector3.Angle(game.Input.Head.transform.forward,t.transform.position-game.Input.Head.transform.position)<38 &&
                    (game.CloudOptions == null || t.transform.localScale.x >= game.CloudOptions.Size * .4f));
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
        void Update(){if(!finished && Time.realtimeSinceStartup-began>(cloudLevelsOnly?75:cloudPaceOnly?55:cloudControlsOnly?45:25)){failures.Add("Basic check timeout");Finish();}}
        void Capture(string name)
        {
            var camera=game.Input.Head;var texture=new RenderTexture(1440,900,24);var previous=camera.targetTexture;var active=RenderTexture.active;
            try{camera.targetTexture=texture;camera.Render();RenderTexture.active=texture;var png=new Texture2D(1440,900,TextureFormat.RGB24,false);png.ReadPixels(new Rect(0,0,1440,900),0,0);png.Apply();File.WriteAllBytes(Path.Combine(folder,name),png.EncodeToPNG());Destroy(png);}
            finally{camera.targetTexture=previous;RenderTexture.active=active;texture.Release();Destroy(texture);}
        }
        SkyTarget[] CloudTargets()=>game.Targets.Where(target=>target && target.Kind=="PassingCloud").ToArray();
        Dictionary<SkyTarget,(string Id,Vector3 Position)> CloudPoses()=>
            CloudTargets().ToDictionary(target=>target,target=>(target.Id,target.transform.position));
        void CheckSameClouds(Dictionary<SkyTarget,(string Id,Vector3 Position)> before,string transition)
        {
            var current=CloudTargets();
            if(current.Length!=before.Count || current.Any(target=>!before.TryGetValue(target,out var previous) ||
                target.Id!=previous.Id || Vector3.Distance(target.transform.position,previous.Position)>0.001f))
                failures.Add(transition+" replaced, recycled, or repositioned a cloud");
        }
        IEnumerator CheckCloudreachBoxes()
        {
            if (game.UseCloudSpawnBoxes && string.IsNullOrEmpty(SkyLauncherConnection.Argument("--skysuite-config")))
            {
                failures.Add("Cloudreach opted into spawn boxes at startup without launch settings.");
                yield break;
            }
            if (!game.UseCloudSpawnBoxes)
            {
                if (CloudTargets().Length == 0 || !Equals(game.AdditionalSettings()["CloudRouteMode"], "ProceduralSky"))
                {
                    failures.Add("Cloudreach did not start with moving clouds in its procedural sky.");
                    yield break;
                }
                if (!ApplyDebugSettings("{\"useCloudSpawnBoxes\":true}"))
                {
                    yield break;
                }
            }
            if (CloudTargets().Length != game.CloudOptions.Count ||
                CloudTargets().Any(target => !probeBoxes.Any(box => box.Contains(target.transform.position))))
            {
                failures.Add("Box mode did not replace the procedural sky with a prefilled Cloudreach stream.");
                yield break;
            }
            if (!ApplyDebugSettings("{\"cloudCount\":8,\"cloudSpeed\":0.3,\"cloudRandomSpeed\":false,\"cloudDirection\":\"FromLeft\",\"roundTimerEnabled\":false}"))
            {
                yield break;
            }
            var initial = CloudTargets();
            var owners = new Dictionary<SkyTarget, SkyCloudSpawnBox>();
            foreach (var target in initial)
            {
                var box = probeBoxes.FirstOrDefault(marker => marker.Contains(target.transform.position));
                if (!box)
                {
                    failures.Add("A moving cloud was outside the spawn boxes after a settings edit.");
                    yield break;
                }
                owners.Add(target, box);
            }
            if (initial.Length != 8 || owners.Values.Count(box => box == probeBoxes[0]) != 2)
            {
                failures.Add("Launcher cloud density did not distribute eight clouds according to the authored box weights.");
                yield break;
            }

            var before = CloudPoses();
            game.Input.SetDesktopLookDirection(game.WorldFrame.right);
            game.Calibrate();
            CheckSameClouds(before, "Recalibrating boxed clouds");
            game.SetMasterControl(true);
            game.StartSession();
            CheckSameClouds(before, "Starting a round with boxed clouds");
            yield return new WaitForSecondsRealtime(.25f);
            CheckBoxDirection(before, Vector3.right);

            before = CloudPoses();
            if (!ApplyDebugSettings("{\"cloudDirection\":\"FromRight\",\"cloudSpeed\":1}"))
            {
                game.EndSession("CloudreachBoxCheck");
                yield break;
            }
            CheckSameClouds(before, "Changing the launcher cloud direction while playing");
            yield return new WaitForSecondsRealtime(.25f);
            CheckBoxDirection(before, Vector3.left);

            var remaining = new HashSet<SkyTarget>(initial);
            float deadline = Time.realtimeSinceStartup + 6f;
            while (remaining.Count > 0 && Time.realtimeSinceStartup < deadline)
            {
                foreach (var target in initial)
                {
                    if (!owners[target].Contains(target.transform.position))
                    {
                        failures.Add("A moving cloud center escaped its rotated box.");
                        remaining.Clear();
                        break;
                    }
                    if (target.Id != before[target].Id)
                    {
                        remaining.Remove(target);
                    }
                }
                yield return new WaitForSecondsRealtime(.04f);
            }
            if (remaining.Count > 0)
            {
                failures.Add("Some boxed clouds did not recycle at their stream exit.");
            }
            yield return CheckBoxLayoutSwitch();
            before = CloudPoses();
            game.EndSession("CloudreachBoxCheck");
            CheckSameClouds(before, "Ending a round with boxed clouds");
            yield return new WaitForSecondsRealtime(.8f);
        }

        IEnumerator CheckBoxLayoutSwitch()
        {
            if (!ApplyDebugSettings("{\"cloudSpeed\":0.08,\"dwellSeconds\":0.5,\"inputMode\":1,\"staggeredCloudArrivals\":true}"))
            {
                yield break;
            }
            var target = CloudTargets().FirstOrDefault(cloud => cloud.transform.localScale.x >= game.CloudOptions.Size * .9f);
            if (!target)
            {
                failures.Add("No visible boxed cloud was available to mark before changing the layout.");
                yield break;
            }

            double deadline = Time.realtimeSinceStartupAsDouble + 3d;
            while (game.Score == 0 && Time.realtimeSinceStartupAsDouble < deadline)
            {
                game.Input.SetDesktopLookDirection(target.transform.position - game.Input.Head.transform.position);
                yield return null;
            }
            int score = game.Score;
            int selections = game.SuccessfulSelections;
            if (score == 0 || selections == 0)
            {
                failures.Add("No boxed cloud could be marked before changing the layout.");
                yield break;
            }

            var calibration = game.WorldFrame;
            var origin = calibration.position;
            var rotation = calibration.rotation;
            double elapsed = game.SessionTime;
            var retired = CloudTargets();
            if (!ApplyDebugSettings("{\"useCloudSpawnBoxes\":false}"))
            {
                yield break;
            }
            var fallback = CloudTargets();
            CheckRetiredClouds(retired, fallback);
            if (game.UseCloudSpawnBoxes || fallback.Length <= game.CloudOptions.Count ||
                game.AdditionalSettings()["CloudRouteMode"].ToString() != "ProceduralSky" ||
                probeBoxes.Any(box => !box.isActiveAndEnabled))
            {
                failures.Add("Unchecking the boxes did not restore the procedural sky and its staggered pool.");
            }

            yield return null;
            if (!ApplyDebugSettings("{\"useCloudSpawnBoxes\":true}"))
            {
                yield break;
            }
            var restored = CloudTargets();
            CheckRetiredClouds(fallback, restored);
            if (!game.UseCloudSpawnBoxes || restored.Length != game.CloudOptions.Count ||
                restored.Any(cloud => !probeBoxes.Any(box => box.Contains(cloud.transform.position))) ||
                game.AdditionalSettings()["CloudRouteMode"].ToString() != "AuthoredBoxes")
            {
                failures.Add("Rechecking the boxes did not restore their cloud streams.");
            }
            if (!game.IsPlaying || game.Score != score || game.SuccessfulSelections != selections ||
                game.SessionTime < elapsed || game.WorldFrame != calibration ||
                Vector3.Distance(calibration.position, origin) > .001f || Quaternion.Angle(calibration.rotation, rotation) > .001f)
            {
                failures.Add("Changing the cloud layout interrupted the round, score, clock or calibration.");
            }
        }

        void CheckRetiredClouds(SkyTarget[] retired, SkyTarget[] current)
        {
            var previousIds = retired.Select(target => target.Id).ToHashSet();
            if (retired.Any(target => target.gameObject.activeSelf ||
                    target.GetComponentsInChildren<Collider>(true).Any(hitbox => hitbox.enabled)) ||
                current.Any(target => previousIds.Contains(target.Id)))
            {
                failures.Add("Changing the cloud layout left a previous cloud or hitbox active.");
            }
        }

        const string CloudLevelCheckEnd = "CloudreachLevelsCheck";
        const string ReadinessRimName = "Cloud mark readiness rim";

        IEnumerator CheckCloudreachLevels()
        {
            if (game.Input.IsXR)
            {
                failures.Add("Cloudreach levels check requires --desktop.");
                yield break;
            }
            if (!ApplyDebugSettings("{\"useCloudSpawnBoxes\":false,\"staggeredCloudArrivals\":false,\"cloudCount\":4,\"cloudSpeed\":0.02," +
                "\"cloudRandomSpeed\":false,\"cloudDirection\":\"FromLeft\",\"cloudTint\":\"#F5F6E8\",\"capturePoses\":false," +
                "\"dwellSeconds\":0.5,\"inputMode\":0,\"roundTimerEnabled\":false}"))
            {
                yield break;
            }
            yield return null;

            var head = game.Input.Head;
            var target = CloudTargets().OrderBy(cloud => Vector3.Angle(head.transform.forward, cloud.transform.position - head.transform.position))
                .FirstOrDefault(cloud => Physics.RaycastAll(head.transform.position, cloud.transform.position - head.transform.position, 100f, 1 << 9)
                    .Select(hit => hit.collider.GetComponentInParent<SkyTarget>()).Distinct().SequenceEqual(new[] { cloud }));
            if (!target)
            {
                failures.Add("No unobstructed slow cloud was available for the level check.");
                yield break;
            }

            originalSettings = InputSystem.settings;
            InputSystem.settings = Instantiate(originalSettings);
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            virtualMouse = InputSystem.AddDevice<Mouse>("Cloudreach level check mouse");
            var targetId = target.Id;
            string unmarkedTint = EarnedCloudTint(target);
            game.StartSession();
            if (!game.IsPlaying)
            {
                failures.Add("The cloud level check could not start a round.");
                yield break;
            }
            game.SetMasterControl(true);
            yield return ExerciseCloudreachLevels(target, targetId);

            var beforeEnd = CloudPoses();
            game.EndSession(CloudLevelCheckEnd);
            CheckSameClouds(beforeEnd, "Ending a cloud level round");
            CheckCloudMarksCleared();
            if (EarnedCloudTint(target) != unmarkedTint || ReadinessRimVisible(target))
            {
                failures.Add("Ending the round did not restore the cloud's original tint and hide its readiness cue.");
            }
            float deadline = Time.realtimeSinceStartup + 5f;
            while (game.Finalizing && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }
            CheckCloudLevelsReport(targetId);
        }

        IEnumerator ExerciseCloudreachLevels(SkyTarget target, string targetId)
        {
            // Production time advances naturally for the first two levels. Moving only the
            // later deadlines lets real pointer input cover all remaining levels in this check.
            var flightsField = game.GetType().GetField("clouds", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var flight = (flightsField?.GetValue(game) as IEnumerable)?.Cast<object>()
                .FirstOrDefault(item => item.GetType().GetField("Target")?.GetValue(item) as SkyTarget == target);
            var levelField = flight?.GetType().GetField("MarkLevel");
            var readyField = flight?.GetType().GetField("MarkReady");
            var deadlineField = flight?.GetType().GetField("NextMarkAt");
            if (levelField == null || readyField == null || deadlineField == null)
            {
                failures.Add("Could not observe the tested cloud's mark state.");
                yield break;
            }

            var palette = new HashSet<string>(StringComparer.Ordinal);
            bool CheckLevel(int level)
            {
                if ((int)levelField.GetValue(flight) == level && game.Score == level * (level + 1) / 2 &&
                    game.SuccessfulSelections == level && target.Id == targetId && target.Marked && palette.Add(EarnedCloudTint(target)))
                {
                    return true;
                }
                failures.Add($"Level {level} did not retain the cloud pass, award its exact points and present a distinct pastel color.");
                return false;
            }

            yield return ClickCloud(target);
            if (!CheckLevel(1))
            {
                yield break;
            }
            cloudControllerTrigger = true;
            Vector3 firstMarkPosition = target.transform.position;
            Capture("cloud-first-mark.png");
            double readyAt = (double)deadlineField.GetValue(flight);
            if (readyAt - game.SessionTime < 4.5d || readyAt - game.SessionTime > 5.05d || (bool)readyField.GetValue(flight) || ReadinessRimVisible(target))
            {
                failures.Add("The first mark did not begin a five-second cooldown with the readiness rim hidden.");
            }
            yield return ClickCloud(target);
            if (game.Score != 1)
            {
                failures.Add("A trigger attempt during the cooldown awarded another mark.");
                yield break;
            }

            bool sawPulse = false;
            var rimProperties = new MaterialPropertyBlock();
            string firstTint = EarnedCloudTint(target);
            while (game.SessionTime < readyAt + 1.65d)
            {
                AimAtCloud(target);
                var rim = VisibleReadinessRim(target);
                bool visible = rim;
                if (game.SessionTime < readyAt && (visible || (bool)readyField.GetValue(flight)))
                {
                    failures.Add("Readiness started before the cooldown finished.");
                    yield break;
                }
                if (!sawPulse && visible)
                {
                    rim.GetPropertyBlock(rimProperties);
                    if (rimProperties.GetFloat("_Strength") > .3f)
                    {
                        sawPulse = true;
                        Capture("cloud-readiness-pulse.png");
                    }
                }
                yield return null;
            }
            if (!sawPulse || ReadinessRimVisible(target) || !(bool)readyField.GetValue(flight) || EarnedCloudTint(target) != firstTint)
            {
                failures.Add("Cooldown expiry did not produce one brief rim pulse while retaining the first earned color.");
            }
            if (Vector3.Distance(firstMarkPosition, target.transform.position) < .03f || target.Id != targetId)
            {
                failures.Add("The same cloud did not keep drifting during the cooldown.");
            }

            if (!ApplyDebugSettings("{\"inputMode\":1}"))
            {
                yield break;
            }
            game.Input.SetDesktopLookDirection(-DirectionToCloud(target));
            yield return new WaitForSecondsRealtime(.08f);
            var dwellDeadline = Time.realtimeSinceStartupAsDouble + 1.5d;
            while (game.Score == 1 && Time.realtimeSinceStartupAsDouble < dwellDeadline)
            {
                AimAtCloud(target);
                yield return null;
            }
            if (!CheckLevel(2))
            {
                yield break;
            }
            cloudHeadDwell = true;
            readyAt = (double)deadlineField.GetValue(flight);
            while (game.SessionTime < readyAt + .75d)
            {
                AimAtCloud(target);
                yield return null;
            }
            if (game.Score != 3 || !(bool)readyField.GetValue(flight))
            {
                failures.Add("Holding the same gaze through another cooldown did not wait for a new dwell.");
                yield break;
            }
            game.Input.SetDesktopLookDirection(-DirectionToCloud(target));
            yield return new WaitForSecondsRealtime(.08f);
            dwellDeadline = Time.realtimeSinceStartupAsDouble + 1.5d;
            while (game.Score == 3 && Time.realtimeSinceStartupAsDouble < dwellDeadline)
            {
                AimAtCloud(target);
                yield return null;
            }
            if (!CheckLevel(3) || !ApplyDebugSettings("{\"inputMode\":0}"))
            {
                yield break;
            }

            for (int level = 4; level <= 10; level++)
            {
                deadlineField.SetValue(flight, game.SessionTime);
                yield return null;
                yield return ClickCloud(target);
                if (!CheckLevel(level))
                {
                    yield break;
                }
            }
            string finalTint = EarnedCloudTint(target);
            Capture("cloud-final-mark.png");
            double terminalDeadline = game.SessionTime + 5.2d;
            while (game.SessionTime < terminalDeadline)
            {
                if (ReadinessRimVisible(target) || (bool)readyField.GetValue(flight))
                {
                    failures.Add("Level ten showed a readiness indicator or became eligible again.");
                    break;
                }
                AimAtCloud(target);
                yield return null;
            }
            yield return ClickCloud(target);
            if (game.Score != 55 || game.SuccessfulSelections != 10 || EarnedCloudTint(target) != finalTint ||
                (int)levelField.GetValue(flight) != 10 || target.Id != targetId)
            {
                failures.Add("A trigger at level ten changed its score, earned color, or cloud pass.");
            }
        }

        Vector3 DirectionToCloud(SkyTarget target) => target.transform.position - game.Input.Head.transform.position;
        void AimAtCloud(SkyTarget target) => game.Input.SetDesktopLookDirection(DirectionToCloud(target));

        IEnumerator ClickCloud(SkyTarget target)
        {
            AimAtCloud(target);
            yield return null;
            var screen = game.Input.Head.WorldToScreenPoint(target.transform.position);
            var position = new Vector2(screen.x, screen.y);
            InputSystem.QueueStateEvent(virtualMouse, new MouseState { position = position });
            yield return null;
            InputSystem.QueueStateEvent(virtualMouse, new MouseState { position = position }.WithButton(MouseButton.Left));
            yield return null;
            InputSystem.QueueStateEvent(virtualMouse, new MouseState { position = position });
        }

        static bool ReadinessRimVisible(SkyTarget target) => VisibleReadinessRim(target);

        static Renderer VisibleReadinessRim(SkyTarget target) => target.GetComponentsInChildren<Renderer>()
            .FirstOrDefault(renderer => renderer.name == ReadinessRimName && renderer.enabled);

        static string EarnedCloudTint(SkyTarget target)
        {
            var surface = target.GetComponentsInChildren<Renderer>().First(renderer => renderer.name != ReadinessRimName);
            var properties = new MaterialPropertyBlock();
            surface.GetPropertyBlock(properties);
            return ColorUtility.ToHtmlStringRGB(properties.GetColor("_BaseColor"));
        }

        void CheckCloudLevelsReport(string targetId)
        {
            if (string.IsNullOrEmpty(game.LastReportPath))
            {
                failures.Add("The cloud level round did not save its report.");
                return;
            }
            string reportFolder = Path.GetDirectoryName(game.LastReportPath);
            var report = JObject.Parse(File.ReadAllText(Path.Combine(reportFolder, "session.json")));
            var journalMarks = File.ReadLines(Path.Combine(reportFolder, SkyRoundJournal.FileName)).Select(JObject.Parse)
                .Where(record => (string)record["Kind"] == "selection").Select(record => record["Data"]).ToArray();
            var marks = (report["Observations"] as JArray)?.ToArray() ?? Array.Empty<JToken>();
            bool ValidProgression(JToken[] selections) => selections.Length == 10 && selections.Select((selection, index) =>
                (string)selection["TargetId"] == targetId && (int?)selection["Points"] == index + 1 &&
                (int?)selection["Detail"]?["MarkLevel"] == index + 1 && (int?)selection["Detail"]?["PreviousMarkLevel"] == index &&
                (bool?)selection["Detail"]?["RepeatMark"] == (index > 0) &&
                !string.IsNullOrEmpty(selection["Detail"]?["MarkColor"]?.ToString())).All(valid => valid);
            if ((string)report["EndReason"] != CloudLevelCheckEnd || (int?)report["Score"] != 55 ||
                (int?)report["SuccessfulSelections"] != 10 || !ValidProgression(marks) || !ValidProgression(journalMarks))
            {
                failures.Add("The report and event journal did not preserve all ten level awards on one cloud pass.");
            }
        }

        void CheckBoxDirection(Dictionary<SkyTarget, (string Id, Vector3 Position)> before, Vector3 direction)
        {
            int compared = 0;
            foreach (var target in CloudTargets())
            {
                var previous = before[target];
                if (target.Id != previous.Id)
                {
                    continue;
                }
                compared++;
                Vector3 movement = target.transform.position - previous.Position;
                if (Vector3.Dot(movement, direction) <= 0f || Vector3.Cross(movement, direction).magnitude > .001f)
                {
                    failures.Add("A boxed cloud did not move along the selected world direction.");
                    break;
                }
            }
            if (compared == 0)
            {
                failures.Add("No boxed clouds stayed on the same pass while measuring movement.");
            }
        }
        void CheckCloudMarksCleared()
        {
            if(CloudTargets().Any(target=>target.Marked || !target.GetComponentsInChildren<Collider>().Any(hitbox=>hitbox.enabled)))
                failures.Add("Round end did not clear cloud marks and restore their selection hitboxes");
        }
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
            // Fore/aft motion reads as top/bottom from the upward resting view.
            float component=direction switch
            {
                "FromTop"=>velocity.z,
                "FromBottom"=>-velocity.z,
                "FromRight"=>-velocity.x,
                "FromLeft"=>velocity.x,
                _=>Mathf.Abs(velocity.x)
            };
            if(Mathf.Abs(component-speed)>0.025f || Mathf.Abs(velocity.y)>0.005f || Mathf.Abs(velocity.magnitude-speed)>0.025f)
                failures.Add("Cloud absolute speed/source direction is wrong for "+direction+": "+velocity);
            if(direction=="Both")
            {
                var steps=CloudTargets().Where(item=>all.ContainsKey(item.Id)).Select(item=>item.transform.localPosition.x-all[item.Id].x).ToArray();
                if(!steps.Any(step=>step>0.005f) || !steps.Any(step=>step< -0.005f))failures.Add("Both directions did not include left and right motion");
            }
            measuredCloudSpeed=component;
        }
        IEnumerator CheckRandomCloudSpeeds()
        {
            if(!ApplyDebugSettings("{\"cloudRandomSpeed\":true,\"cloudMinSpeed\":0.1,\"cloudMaxSpeed\":0.31}"))yield break;
            var settings=SkyLaunchSettings.Snapshot(game);
            if((bool?)settings["cloudRandomSpeed"]!=true || !Mathf.Approximately((float?)settings["cloudMinSpeed"]??0,0.1f) ||
                !Mathf.Approximately((float?)settings["cloudMaxSpeed"]??0,0.31f))
                failures.Add("Random cloud speed settings did not round-trip");
            var positions=CloudTargets().ToDictionary(target=>target.Id,target=>target.transform.localPosition);
            float before=game.WorldTime;
            yield return new WaitForSecondsRealtime(0.35f);
            float elapsed=Mathf.Max(0.001f,game.WorldTime-before);
            var speeds=CloudTargets().Where(target=>positions.ContainsKey(target.Id))
                .Select(target=>Vector3.Distance(target.transform.localPosition,positions[target.Id])/elapsed).ToArray();
            if(speeds.Length<2 || speeds.Any(speed=>speed<0.09f || speed>0.32f) || speeds.Max()-speeds.Min()<0.02f)
                failures.Add("Clouds did not move at distinct speeds within the configured range");
            RejectCloudSettings("{\"cloudMinSpeed\":0.5,\"cloudCount\":4}");
            RejectCloudSettings("{\"cloudMaxSpeed\":16777217}");
            RejectCloudSettings("{\"cloudRandomSpeed\":\"true\"}");
            ApplyDebugSettings("{\"cloudRandomSpeed\":false}");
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
            if(!ApplyDebugSettings("{\"staggeredCloudArrivals\":false,\"useCloudSpawnBoxes\":false}"))yield break;
            yield return new WaitForSecondsRealtime(.75f);
            CheckCloudSnapshot(0.24f,1.3f,8,"#88AACC","FromLeft",true);
            if(Mathf.Abs(game.DwellSeconds-2.6f)>0.001f)failures.Add("Cloudreach mark time above two seconds was not applied");
            CheckPlayerScore(false);Capture("cloud-controls-ready.png");
            var initial=CloudTargets();if(initial.Length<2)yield break;
            var moving=initial.OrderBy(target=>target.transform.localPosition.sqrMagnitude).First();
            yield return SampleCloudMotion(moving,"FromLeft",0.24f);
            yield return CheckRandomCloudSpeeds();
            yield return SampleCloudMotion(moving,"FromLeft",0.24f);
            RejectCloudSettings("{\"cloudCount\":10,\"cloudSpeed\":0}");
            RejectCloudSettings("{\"cloudTint\":\"invalid\"}");
            RejectCloudSettings("{\"cloudCount\":3}");
            RejectCloudSettings("{\"cloudDirection\":\"Sideways\"}");
            RejectCloudSettings("{\"dwellSeconds\":0.49}");
            RejectCloudSettings("{\"dwellSeconds\":16777217}");
            if(!ApplyDebugSettings("{\"dwellSeconds\":0.5}"))yield break;
            if(Mathf.Abs(game.DwellSeconds-0.5f)>0.001f)failures.Add("Minimum Cloudreach mark time was not applied");
            if(!ApplyDebugSettings("{\"dwellSeconds\":6.5}"))yield break;
            if(Mathf.Abs(game.DwellSeconds-6.5f)>0.001f)failures.Add("Cloudreach mark time above the former ceiling was not applied");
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
            cloudHeadDwell=marked.Marked && game.Score==beforeScore+1;
            if(!cloudHeadDwell)failures.Add("Configured head mark time did not produce one cloud mark");
            CheckPlayerScore(true);Capture("cloud-controls-playing.png");
            RejectCloudSettings("{\"cloudSize\":0.8}");
            game.PauseSession();yield return null;CheckPlayerScore(true);
            if(!marked.Marked)failures.Add("Pausing the round cleared a cloud mark");
            RejectCloudSettings("{\"showPlayerScore\":false}");
            game.ResumeSession();
            var beforeEnd=CloudPoses();
            int completedScore=game.Score;
            game.EndSession("CloudreachControlsCheck");
            CheckSameClouds(beforeEnd,"Ending the round");CheckCloudMarksCleared();
            CheckCloudSnapshot(0.24f,1.3f,8,"#88AACC","FromLeft",true);
            if(game.Score!=completedScore)failures.Add("Ending the round changed its score");
            yield return SampleCloudMotion(marked,"FromLeft",0.24f);
            CheckPlayerScore(false);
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
            var beforeDensity=CloudPoses();
            if(!ApplyDebugSettings("{\"cloudCount\":4}"))yield break;
            if(CloudTargets().Any(target=>!beforeDensity.ContainsKey(target)))failures.Add("Density reduction replaced a surviving cloud");
            yield return null;
            CheckCloudSnapshot(0.18f,0.65f,4,"#E8A9B7","FromLeft",false);
            var beforeRestart=CloudPoses();
            // The launcher reapplies its current settings before sending Start.
            if(!ApplyDebugSettings(SkyLaunchSettings.Snapshot(game).ToString(Newtonsoft.Json.Formatting.None)))yield break;
            CheckSameClouds(beforeRestart,"Applying current settings");
            game.StartSession();
            CheckSameClouds(beforeRestart,"Starting another round");
            yield return null;CheckPlayerScore(false);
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
            cloudControllerTrigger=trigger.Marked && game.Score==beforeScore+1 && triggerMarkSeconds<game.DwellSeconds*0.5;
            if(!cloudControllerTrigger)failures.Add("Controller trigger did not mark immediately and independently of head dwell");
            yield return new WaitForSecondsRealtime(0.15f);
            if(game.Score!=beforeScore+1)failures.Add("Holding the trigger awarded the same cloud more than once");
            InputSystem.QueueStateEvent(virtualMouse,new MouseState{position=new Vector2(-1000,-1000)});
            game.PauseSession();yield return null;CheckPlayerScore(false);
            beforeEnd=CloudPoses();
            game.EndSession("CloudreachControlsCheck");
            CheckSameClouds(beforeEnd,"Ending from pause");CheckCloudMarksCleared();
            CheckCloudSnapshot(0.18f,0.65f,4,"#E8A9B7","FromLeft",false);
            yield return null;CheckPlayerScore(false);
            Capture("cloud-controls-results.png");
        }
        IEnumerator CheckCloudreachPace()
        {
            if (game.GameTitle != "Cloudreach" || game.Input.IsXR)
            {
                failures.Add("Cloudreach pace check requires Cloudreach with --desktop");
                yield break;
            }

            const int wideCount = 16;
            const int pacedCount = 10;
            if (!ApplyDebugSettings("{\"useCloudSpawnBoxes\":false,\"staggeredCloudArrivals\":false,\"cloudCount\":16,\"cloudSpeed\":0.12," +
                "\"cloudRandomSpeed\":false,\"cloudDirection\":\"Both\",\"cloudSize\":1,\"capturePoses\":false," +
                "\"inputMode\":0,\"roundTimerEnabled\":false}"))
            {
                yield break;
            }
            yield return new WaitForSecondsRealtime(.75f);
            var wideTargets = new HashSet<SkyTarget>(CloudTargets());
            if (wideTargets.Count != wideCount)
            {
                failures.Add("Staggering off did not restore the configured wide-sky population");
                yield break;
            }
            if (!ApplyDebugSettings("{\"staggeredCloudArrivals\":true}"))
            {
                yield break;
            }
            yield return new WaitForSecondsRealtime(.75f);
            var targets = CloudTargets();
            var pacedTargets = targets.Where(target => !wideTargets.Contains(target)).ToArray();
            if (targets.Length != wideCount + pacedCount || pacedTargets.Length != pacedCount)
            {
                failures.Add("Staggering did not add the extra passes while preserving the same wide-sky targets");
                yield break;
            }

            game.Input.SetDesktopLookDirection(game.WorldFrame.forward);
            var beforeStart = CloudPoses();
            game.StartSession();
            CheckSameClouds(beforeStart, "Starting with staggered arrivals");
            var observed = new HashSet<string>();
            foreach (var target in targets.Where(InRestView))
            {
                target.Marked = true;
                observed.Add(target.Id);
            }
            openingPacedClouds = pacedTargets.Count(target => target.Marked);
            if (openingPacedClouds < 3)
            {
                failures.Add("The opening view did not contain enough selectable clouds to test clearing them");
            }

            float origin = game.WorldTime;
            // Turning away must not influence which paths cross the calibrated view.
            game.Input.SetDesktopLookDirection(game.WorldFrame.right);
            while (game.WorldTime - origin < 37f && pacedArrivalSeconds.Count < 4)
            {
                foreach (var target in pacedTargets.Where(InRestView))
                {
                    if (!target.Marked && observed.Add(target.Id))
                    {
                        pacedArrivalSeconds.Add(game.WorldTime - origin);
                        target.Marked = true;
                    }
                }
                yield return new WaitForSecondsRealtime(.04f);
            }
            if (pacedArrivalSeconds.Count < 4 || pacedArrivalSeconds[0] > 10f ||
                pacedArrivalSeconds.Zip(pacedArrivalSeconds.Skip(1), (first, next) => next - first).Any(gap => gap < 6f || gap > 10f))
            {
                failures.Add("Expected a fresh unmarked arrival within ten seconds and then every six to ten seconds. Measured: " +
                    string.Join(", ", pacedArrivalSeconds));
            }
            var beforeEnd = CloudPoses();
            game.EndSession("CloudreachPaceCheck");
            CheckSameClouds(beforeEnd, "Ending with staggered arrivals");
            if (CloudTargets().Any(target => target.Marked) ||
                pacedTargets.Any(target => (target.transform.localScale.x >= .4f) != target.GetComponent<Collider>().enabled))
            {
                failures.Add("Ending a paced round did not clear marks and restore the visible hitboxes");
            }
            float deadline = Time.realtimeSinceStartup + 5f;
            while (game.Finalizing && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }
            if (string.IsNullOrEmpty(game.LastReportPath))
            {
                failures.Add("The paced round did not save its report");
            }
        }

        bool InRestView(SkyTarget target)
        {
            return target && target.transform.localScale.x >= .4f &&
                Vector3.Angle(game.WorldFrame.forward, target.transform.position - game.WorldFrame.position) <= 35f;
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
                Checks=cloudLevelsOnly?"Cloudreach mark levels: trigger and fresh dwell, full cooldown, readiness pulse, ten distinct tints, level points and no final indicator, same-cloud reset and report detail.":cloudBoxesOnly?"Cloudreach spawn boxes: rotated bounds, weighted density, prefill, live layout and direction switching, preserved round state and calibration, hitbox retirement, and recycling.":cloudControlsOnly?"Cloudreach controls: applied cloud count, size, tint, fixed and random speeds and all source directions; between-round survival; rejected invalid/locked changes; optional score visibility; head dwell and immediate trigger marking.":configurationDebugOnly?"Configuration debug: applied launch values; read-only Ready/Results panel; toggles between rounds; hidden while Playing/Paused; current applied values after configuration updates.":cloudPaceOnly?"Cloudreach pacing: supplemental population, four arrivals after clearing the opening view, fixed calibration, and round persistence.":"Gameplay targets initialize before Start; Start button hides menu without replacing world; pointer/gaze selection awards points; End restores menu.",CloudreachHeadDwell=cloudHeadDwell,CloudreachControllerTrigger=cloudControllerTrigger,HeadMarkSeconds=headMarkSeconds,TriggerMarkSeconds=triggerMarkSeconds,MeasuredCloudSpeed=measuredCloudSpeed,OpeningPacedClouds=openingPacedClouds,PacedArrivalSeconds=pacedArrivalSeconds,ReportPath=game?game.LastReportPath:null,CompletedUtc=DateTime.UtcNow}));
            Debug.Log("SKYSUITE_BASIC "+(failures.Count==0?"PASSED":"FAILED: "+string.Join("; ",failures)));
            Application.Quit(failures.Count==0?0:2);
        }
    }
}
