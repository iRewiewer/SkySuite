using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Cloudreach;
using Newtonsoft.Json.Linq;
using TMPro;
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
        bool cloudBoxOnly;
        bool rainkeeperResultsOnly;
        bool rainkeeperHoverOnly;
        float began;
        Mouse virtualMouse;
        InputSettings originalSettings;
        bool rainkeeperHeadDwell, rainkeeperControllerTrigger;
        readonly List<string> rainkeeperResultsReports = new List<string>();
        const string RainkeeperResultsArgument = "--rainkeeper-results-check";
        const string RainkeeperHoverArgument = "--rainkeeper-hover-check";
        const string EnabledDriftFixture = "QA initially enabled cloud drift";
        const string DisabledDriftFixture = "QA initially disabled cloud drift";
        static Type CloudDriftType => Type.GetType("SkySuite.Prefabs.PrefabCloudDrift, SkySuite.PrefabMotion");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Activate()
        {
            string[] arguments = Environment.GetCommandLineArgs();
            bool boxCheck = arguments.Contains("--rainkeeper-cloud-box-check");
            bool hoverCheck = arguments.Contains(RainkeeperHoverArgument);
            if (boxCheck || hoverCheck)
            {
                AddCloudBoxFixtures();
            }
            if (boxCheck || arguments.Contains("--basic-check") || arguments.Contains("--configuration-debug-check") ||
                arguments.Contains(RainkeeperResultsArgument) || hoverCheck)
            {
                new GameObject("Basic startup check").AddComponent<SkyBasicCheck>();
            }
        }

        static void AddCloudBoxFixtures()
        {
            var owner = FindFirstObjectByType<SkyGameBase>();
            var locations = owner ? owner.GetType().GetField("GardenLocations")?.GetValue(owner) as Array : null;
            if (locations == null || locations.Length < 2)
            {
                return;
            }
            var garden = locations.GetValue(0);
            var gardenType = garden?.GetType();
            var centre = gardenType?.GetField("Centre")?.GetValue(garden) as Transform;
            if (!centre || !(gardenType.GetField("CloudHeight")?.GetValue(garden) is float height))
            {
                return;
            }

            Vector3 crossing = centre.position + owner.transform.TransformVector(Vector3.up * height);
            AddCloudBox("QA garden route box", crossing, new Vector3(11f, 4f, 3.9f), 17f);
            AddCloudBox("QA overlapping box", crossing, new Vector3(9f, 3f, 3f), -12f);
            AddCloudBox("QA separate sky box", crossing + new Vector3(18f, 6f, -15f), new Vector3(6f, 3f, 5f), 31f);
            if (CloudDriftType is Type driftType)
            {
                new GameObject(EnabledDriftFixture).AddComponent(driftType);
                var disabledDrift = (Behaviour)new GameObject(DisabledDriftFixture).AddComponent(driftType);
                disabledDrift.enabled = false;
            }
        }

        static void AddCloudBox(string name, Vector3 centre, Vector3 size, float yaw)
        {
            var box = new GameObject(name).AddComponent<SkyCloudSpawnBox>();
            box.transform.SetPositionAndRotation(centre, Quaternion.Euler(0f, yaw, 0f));
            box.Size = size;
        }

        IEnumerator Start()
        {
            began=Time.realtimeSinceStartup;
            configurationDebugOnly=Array.Exists(Environment.GetCommandLineArgs(),a=>a=="--configuration-debug-check");
            cloudBoxOnly = Environment.GetCommandLineArgs().Contains("--rainkeeper-cloud-box-check");
            rainkeeperResultsOnly = Environment.GetCommandLineArgs().Contains(RainkeeperResultsArgument);
            rainkeeperHoverOnly = Environment.GetCommandLineArgs().Contains(RainkeeperHoverArgument);
            string scratch=Environment.GetEnvironmentVariable("SKYSUITE_SCRATCH");
            string suffix = cloudBoxOnly ? "-cloud-boxes" : configurationDebugOnly ? "-configuration-debug" : "-basic";
            if (rainkeeperResultsOnly)
            {
                suffix = "-round-results";
            }
            if (rainkeeperHoverOnly)
            {
                suffix = "-rain-hover";
            }
            folder=Path.Combine(string.IsNullOrEmpty(scratch)?Application.temporaryCachePath:scratch,Application.productName+suffix);Directory.CreateDirectory(folder);
            Application.logMessageReceived+=Log;
            yield return new WaitForSecondsRealtime(2);
            game=FindFirstObjectByType<SkyGameBase>();
            if(!game || !game.WorldReady){failures.Add("Persistent world did not initialize");Finish();yield break;}
            if (rainkeeperHoverOnly)
            {
                yield return CheckRainkeeperCloudHover();
                Finish();
                yield break;
            }
            if (cloudBoxOnly)
            {
                yield return CheckRainkeeperCloudBoxes();
                Finish();
                yield break;
            }
            if(configurationDebugOnly){yield return CheckConfigurationDebug();Finish();yield break;}
            if(game.GameTitle=="Rainkeeper")
            {
                // The sky is populated before Start, while staggered arrivals may put just one cloud in a garden approach.
                var world=game.AdditionalSettings();
                if(game.Targets.Count==0 || !world.TryGetValue("cloudPopulation",out var population) ||
                    !(population is int count) || count<2)
                    failures.Add("Rainkeeper did not prewarm its moving clouds and a garden target before Start");
            }
            else if(game.Targets.Count<2)failures.Add("World did not prewarm multiple targets before Start");
            var originalTargets=game.Targets.Where(t=>t).Select(t=>t.Id).ToArray();
            if(game.Score!=0 || game.IsPlaying)failures.Add("A session started before pressing Start");
            CheckMinimalMenu("Ready","START",false);
            Capture("ready.png");
            var start=FindObjectsByType<CloudreachButton>(FindObjectsSortMode.None).FirstOrDefault(b=>b.Label && b.Label.text=="START");
            if(!start){failures.Add("Start button missing");Finish();yield break;}
            if (rainkeeperResultsOnly)
            {
                game.Configure(new JObject { ["roundTimerEnabled"] = false, ["capturePoses"] = false });
            }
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
            SetUpVirtualMouse();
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
            if (rainkeeperResultsOnly)
            {
                yield return CheckRainkeeperRoundResults();
                Finish();
                yield break;
            }
            game.EndSession("BasicCheckComplete");yield return new WaitForSecondsRealtime(0.8f);
            if(game.IsPlaying || !game.Menu.Visible)failures.Add("End did not return to the menu");
            CheckMinimalMenu("Session complete","START",false);
            Capture("results.png");Finish();
        }
        void Update(){if(!finished && Time.realtimeSinceStartup-began>(rainkeeperHoverOnly?85:rainkeeperResultsOnly?60:game && game.GameTitle=="Rainkeeper"?35:25)){failures.Add("Basic check timeout");Finish();}}

        void SetUpVirtualMouse()
        {
            originalSettings = InputSystem.settings;
            InputSystem.settings = Instantiate(originalSettings);
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            virtualMouse = InputSystem.AddDevice<Mouse>("Basic check mouse");
        }

        IEnumerator CheckRainkeeperCloudHover()
        {
            SetUpVirtualMouse();
            game.Configure(new JObject
            {
                ["useCloudSpawnBoxes"] = false, ["rainCloudSpeed"] = .8f, ["rainUseZoneCloudSpeed"] = false,
                ["rainGardenCloudSpacing"] = 4f, ["roundTimerEnabled"] = false, ["capturePoses"] = false,
                ["inputMode"] = 0, ["dwellSeconds"] = 8f
            });
            game.StartSession();
            game.SetMasterControl(true);

            yield return CheckRainkeeperWateringFlight("legacy", Vector3.right, .8f, true);
            game.Configure(new JObject
            {
                ["useCloudSpawnBoxes"] = true, ["cloudBoxDirection"] = "FromTop",
                ["rainUseZoneCloudSpeed"] = true, ["rainZoneCloudSpeed"] = .65f, ["dwellSeconds"] = 1.15f
            });
            if (!Equals(game.AdditionalSettings()["cloudSpawnBoxes"], 3))
            {
                failures.Add("The Rainkeeper hover check could not activate the three fixture boxes.");
            }
            else
            {
                yield return CheckRainkeeperWateringFlight("spawn boxes", Vector3.forward, .65f, false);
            }

            game.EndSession("RainkeeperHoverCheck");
            double reportDeadline = Time.realtimeSinceStartupAsDouble + 5d;
            while (game.Finalizing && Time.realtimeSinceStartupAsDouble < reportDeadline)
            {
                yield return null;
            }
            if (string.IsNullOrEmpty(game.LastReportPath))
            {
                failures.Add("The Rainkeeper watering check has no saved round report.");
                yield break;
            }
            string reportFolder = Path.GetDirectoryName(game.LastReportPath);
            rainkeeperResultsReports.Add(Path.Combine(reportFolder, "session.json"));
            string journal = Path.Combine(reportFolder, "round.jsonl");
            if (!File.Exists(journal) || !File.ReadLines(journal).Select(JObject.Parse).Any(entry =>
                (string)entry["Kind"] == "opportunity_close" && (string)entry["Data"]?["EndReason"] == "GardenBusy" &&
                (bool?)entry["Data"]?["Censored"] == true))
            {
                failures.Add("Rainkeeper did not record the interrupted peer cloud's opportunity as censored GardenBusy.");
            }
        }

        IEnumerator CheckRainkeeperWateringFlight(string layout, Vector3 wind, float zoneSpeed, bool requirePeer)
        {
            var timing = game.GetType().GetMethod("IsTimingWindow");
            var remaining = game.GetType().GetMethod("TimingWindowSecondsRemaining");
            var gardenWorld = game.transform.Find("Rainkeeper gameplay");
            if (timing == null || remaining == null || !gardenWorld)
            {
                failures.Add($"{layout}: the Rainkeeper watering routes are unavailable.");
                yield break;
            }

            var crossings = RainkeeperGardens().Select(garden =>
            {
                var centre = garden["centreInGardenWorld"];
                return gardenWorld.TransformPoint(new Vector3((float)centre["x"],
                    (float)garden["cloudHeightInGardenWorldMetres"], (float)centre["z"]));
            }).ToArray();
            bool CanClick(SkyTarget cloud, float minOffset) =>
                cloud && cloud.Index >= 0 && !cloud.Marked &&
                Vector3.Dot(cloud.transform.position - crossings[cloud.Index], wind) <= -minOffset &&
                (bool)timing.Invoke(game, new object[] { cloud }) &&
                (!requirePeer || game.Targets.Any(peer => peer && peer != cloud && peer.Index == cloud.Index &&
                    (bool)timing.Invoke(game, new object[] { peer })));

            int priorScore = game.Score;
            var settings = game.AdditionalSettings();
            float approachSpeed = Convert.ToSingle(settings["wateringApproachSpeedMetresPerSecond"]);
            float expectedRainSeconds = Convert.ToSingle(settings["rainDurationSeconds"]);
            float sharedSpeed = Convert.ToSingle(settings["cloudSpeedMetresPerSecond"]);
            string layoutKey = layout == "legacy" ? "legacy" : "box";
            SkyTarget selected = null;
            float initialDistance = 0f;
            float selectedAt = 0f;
            double clickDeadline = Time.realtimeSinceStartupAsDouble + 12d;
            while (Time.realtimeSinceStartupAsDouble < clickDeadline)
            {
                var target = game.Targets.FirstOrDefault(cloud => CanClick(cloud, .32f) && HasClearRay(cloud));
                if (!target)
                {
                    yield return null;
                    continue;
                }
                var head = game.Input.Head;
                game.Input.SetDesktopLookDirection(target.transform.position - head.transform.position);
                ReleaseMouse();
                yield return null;
                if (!CanClick(target, .27f))
                {
                    continue;
                }
                var screen = head.WorldToScreenPoint(target.transform.position);
                var pointer = new Vector2(screen.x, screen.y);
                ReleaseMouse(pointer);
                yield return null;
                if (!CanClick(target, .23f))
                {
                    continue;
                }
                if (!HasWateringOutline(target))
                {
                    failures.Add($"{layout}: the gray cloud in the watering window had no outline.");
                    yield break;
                }
                float secondsToCrossing = -Vector3.Dot(target.transform.position - crossings[target.Index], wind) / zoneSpeed;
                if (Mathf.Abs(Convert.ToSingle(remaining.Invoke(game, new object[] { target })) - secondsToCrossing) > .05f)
                {
                    failures.Add($"{layout}: the dwell timer did not end at the garden centre.");
                    yield break;
                }
                Capture($"outline-{layoutKey}.png");
                initialDistance = Vector3.Distance(target.transform.position, crossings[target.Index]);
                selectedAt = game.WorldTime;
                InputSystem.QueueStateEvent(virtualMouse, new MouseState { position = pointer }.WithButton(MouseButton.Left));
                yield return null;
                ReleaseMouse(pointer);
                if (target.Marked)
                {
                    selected = target;
                    break;
                }
                yield return null;
            }
            if (!selected || game.Score != priorScore + 10)
            {
                failures.Add($"{layout}: a real trigger did not select exactly one off-centre outlined cloud.");
                yield break;
            }
            rainkeeperControllerTrigger = true;
            if (HasWateringOutline(selected))
            {
                failures.Add($"{layout}: the cloud kept its outline after selection.");
                yield break;
            }

            var neighbours = BoxClouds().Where(cloud => cloud != selected.transform).ToArray();
            var neighbourPositions = neighbours.Select(cloud => cloud.position).ToArray();
            Vector3 crossing = crossings[selected.Index];
            string selectedId = selected.Id;
            float rainStarted = -1f;
            bool glided = false;
            float expectedApproachSeconds = initialDistance / approachSpeed;
            double rainDeadline = Time.realtimeSinceStartupAsDouble + expectedApproachSeconds + expectedRainSeconds + 2d;
            while (selected && Time.realtimeSinceStartupAsDouble < rainDeadline)
            {
                float distance = Vector3.Distance(selected.transform.position, crossing);
                if (!(bool)RainkeeperGardens()[selected.Index]["raining"])
                {
                    if (rainStarted >= 0f)
                    {
                        break;
                    }
                    glided |= distance > .04f && distance < initialDistance - .06f;
                }
                else
                {
                    if (distance > .025f)
                    {
                        failures.Add($"{layout}: rain was active while its cloud was {distance:F3} m off centre.");
                        yield break;
                    }
                    if (rainStarted < 0f)
                    {
                        rainStarted = game.WorldTime;
                        Capture($"hover-{layoutKey}.png");
                    }
                }
                yield return null;
            }

            float approachSeconds = rainStarted - selectedAt;
            float rainSeconds = game.WorldTime - rainStarted;
            if (!selected || !glided || rainStarted < 0f || Mathf.Abs(approachSeconds - expectedApproachSeconds) > .15f ||
                Mathf.Abs(rainSeconds - expectedRainSeconds) > .12f)
            {
                failures.Add($"{layout}: expected a {expectedApproachSeconds:F2}s glide and {expectedRainSeconds:F2}s rain (got {approachSeconds:F2}s and {rainSeconds:F2}s).");
                yield break;
            }
            if (!neighbours.Where((cloud, index) => cloud && Vector3.Distance(cloud.position, neighbourPositions[index]) > .10f).Any())
            {
                failures.Add($"{layout}: the other clouds did not continue drifting during the rain.");
            }

            Vector3 releasedAt = selected.transform.position;
            float releaseTime = game.WorldTime;
            yield return new WaitForSecondsRealtime(.35f);
            if (!selected || selected.Id != selectedId || game.Score != priorScore + 10)
            {
                failures.Add($"{layout}: the watering flight was replaced or scored again.");
                yield break;
            }
            Vector3 travelled = selected.transform.position - releasedAt;
            float elapsed = game.WorldTime - releaseTime;
            float alongWind = Vector3.Dot(travelled, wind);
            // The cloud blends back to shared speed once it leaves the upstream zone.
            if (Vector3.Distance(travelled, wind * alongWind) > .03f ||
                alongWind < Mathf.Min(zoneSpeed, sharedSpeed) * elapsed - .03f ||
                alongWind > Mathf.Max(zoneSpeed, sharedSpeed) * elapsed + .03f ||
                alongWind <= .05f)
            {
                failures.Add($"{layout}: the selected cloud did not resume its route between {zoneSpeed:F2} and {sharedSpeed:F2} m/s (moved {travelled}).");
            }
            Debug.Log($"SKYSUITE_RAINKEEPER_HOVER {layout} approachSeconds={approachSeconds:F2} expectedApproachSeconds={expectedApproachSeconds:F2} rainSeconds={rainSeconds:F2} travel={travelled}");
            yield return CheckRainkeeperPassedCloud(layout, wind, crossings, timing);
        }

        static bool HasWateringOutline(SkyTarget target) => target.GetComponentsInChildren<MeshRenderer>()
            .Any(renderer => renderer.gameObject.name == "Watering window outline");

        IEnumerator CheckRainkeeperPassedCloud(string layout, Vector3 wind, Vector3[] crossings, MethodInfo timing)
        {
            var feedback = game.GetType().GetProperty("LastFeedback");
            float Offset(SkyTarget cloud) => Vector3.Dot(cloud.transform.position - crossings[cloud.Index], wind);
            double deadline = Time.realtimeSinceStartupAsDouble + 12d;
            while (Time.realtimeSinceStartupAsDouble < deadline)
            {
                var target = game.Targets.FirstOrDefault(cloud => cloud && cloud.Index >= 0 && !cloud.Marked &&
                    Offset(cloud) > -.5f && Offset(cloud) < -.06f &&
                    (bool)timing.Invoke(game, new object[] { cloud }) && HasWateringOutline(cloud) && HasClearRay(cloud));
                if (!target)
                {
                    yield return null;
                    continue;
                }

                string id = target.Id;
                while (target && target.Id == id && Offset(target) < .02f && Time.realtimeSinceStartupAsDouble < deadline)
                {
                    yield return null;
                }
                if (!target || target.Id != id || Offset(target) < .02f)
                {
                    continue;
                }
                if ((bool)timing.Invoke(game, new object[] { target }) || HasWateringOutline(target))
                {
                    failures.Add($"{layout}: the cloud stayed eligible or outlined after passing the garden centre.");
                    yield break;
                }

                var head = game.Input.Head;
                game.Input.SetDesktopLookDirection(target.transform.position - head.transform.position);
                ReleaseMouse();
                yield return null;
                if (!target || target.Id != id || !HasClearRay(target))
                {
                    continue;
                }
                var screen = head.WorldToScreenPoint(target.transform.position);
                var pointer = new Vector2(screen.x, screen.y);
                ReleaseMouse(pointer);
                yield return null;
                if (!target || target.Id != id || !HasClearRay(target))
                {
                    continue;
                }
                int score = game.Score;
                float passedOffset = Offset(target);
                InputSystem.QueueStateEvent(virtualMouse, new MouseState { position = pointer }.WithButton(MouseButton.Left));
                yield return null;
                ReleaseMouse(pointer);
                yield return new WaitForSecondsRealtime(.18f);
                if (!target || target.Id != id || target.Marked || game.Score != score || Offset(target) <= passedOffset ||
                    feedback?.GetValue(game) is not string message || !message.Contains("has passed"))
                {
                    failures.Add($"{layout}: a late trigger did not produce passed-cloud feedback with no score or change in drift.");
                    yield break;
                }
                Debug.Log($"SKYSUITE_RAINKEEPER_PASSED {layout} before={passedOffset:F3}m after={Offset(target):F3}m");
                yield break;
            }
            failures.Add($"{layout}: no visible, outlined cloud could be tracked and clicked just after crossing the centre.");
        }

        IEnumerator CheckRainkeeperRoundResults()
        {
            var bridge = game.GetComponent<SkyOperatorBridge>();
            var grown = RainkeeperGardens();
            var clouds = BoxClouds();
            if (!grown.Any(garden => (int)garden["growthStage"] > 0 && (int)garden["waterings"] > 0))
            {
                failures.Add("No garden grew before stopping the Rainkeeper round.");
            }
            var stopped = JObject.Parse(bridge.ApplyCommand("{\"command\":\"end\"}"));
            if (!(bool)stopped["ok"])
            {
                failures.Add("The launcher Stop command did not end the Rainkeeper round.");
                yield break;
            }
            yield return CheckRainkeeperResults(bridge, "OperatorEnded", grown, clouds);
            if (!game.CanStartSession)
            {
                yield break;
            }

            game.Configure(new JObject { ["durationSeconds"] = 10, ["roundTimerEnabled"] = true, ["inputMode"] = 0 });
            var fresh = RainkeeperGardens();
            var replayed = JObject.Parse(bridge.ApplyCommand("{\"command\":\"start\"}"));
            if (!(bool)replayed["ok"] || !game.IsPlaying || game.Score != 0 || game.SessionTime != 0f ||
                !JToken.DeepEquals(fresh, RainkeeperGardens()) || !clouds.SequenceEqual(BoxClouds()))
            {
                failures.Add("The next Rainkeeper round failed to start with fresh gardens and the same moving clouds.");
                yield break;
            }
            double timerDeadline = Time.realtimeSinceStartupAsDouble + 13d;
            while (game.IsPlaying && Time.realtimeSinceStartupAsDouble < timerDeadline)
            {
                yield return null;
            }
            if (game.IsPlaying)
            {
                failures.Add("The Rainkeeper round timer did not expire.");
                yield break;
            }
            yield return CheckRainkeeperResults(bridge, "TimerElapsed", fresh, clouds);
            yield return CheckRainkeeperBloom();
        }

        IEnumerator CheckRainkeeperResults(SkyOperatorBridge bridge, string reason, JArray finishedGardens, Transform[] clouds)
        {
            double endedAt = Time.realtimeSinceStartupAsDouble;
            var cloudPositions = clouds.Select(cloud => cloud.position).ToArray();
            string phase = reason == "OperatorEnded" ? "stop" : "timer";
            var immediateState = JObject.Parse(bridge.GetStateJson());
            if ((string)immediateState["state"] != "Results" || (bool)immediateState["canStart"] ||
                (bool)immediateState["canConfigure"] || (bool)immediateState["canStop"])
            {
                failures.Add($"{reason}: launcher controls were available during the results presentation.");
            }
            yield return new WaitForSecondsRealtime(0.55f);
            var banner = RainkeeperCongratsLabel();
            var bannerGroup = banner ? banner.GetComponentInParent<CanvasGroup>() : null;
            if (!bannerGroup || bannerGroup.alpha < 0.95f || game.Menu.Visible)
            {
                failures.Add($"{reason}: the Congrats cloud was not fully visible on its own.");
            }
            if (!SameRainkeeperGrowth(finishedGardens, RainkeeperGardens()))
            {
                failures.Add($"{reason}: gardens reset before the Congrats cloud finished.");
            }
            Capture($"congrats-{phase}.png");
            double bannerDeadline = endedAt + 9d;
            while (RainkeeperCongratsLabel() && Time.realtimeSinceStartupAsDouble < bannerDeadline)
            {
                yield return null;
            }
            double bannerSeconds = Time.realtimeSinceStartupAsDouble - endedAt;
            if (RainkeeperCongratsLabel() || bannerSeconds < 5d || bannerSeconds > 8d)
            {
                failures.Add($"{reason}: the Congrats cloud disappeared at {bannerSeconds:F2}s instead of after about six seconds.");
            }
            while (game.Finalizing && Time.realtimeSinceStartupAsDouble < bannerDeadline)
            {
                yield return null;
            }
            if (!game.CanStartSession || !game.CanConfigure || !game.Menu.Visible)
            {
                failures.Add($"{reason}: the usual Results controls did not return after the Congrats cloud.");
            }
            CheckMinimalMenu("Session complete", "START", false);
            if (RainkeeperGardens().Any(garden => (int)garden["growthStage"] != 0 || (int)garden["waterings"] != 0 || (bool)garden["raining"]) ||
                !Equals(game.GetType().GetProperty("WateredCount")?.GetValue(game), 0))
            {
                failures.Add($"{reason}: a garden kept its round growth, watering count, or rain after Results.");
            }
            if (!clouds.SequenceEqual(BoxClouds()) || !clouds.Where((cloud, index) =>
                (cloud.position - cloudPositions[index]).sqrMagnitude > 0.01f).Any())
            {
                failures.Add($"{reason}: the moving clouds were replaced or stopped moving during Results.");
            }
            CheckRainkeeperResultsReport(reason, finishedGardens);
            Capture($"results-{phase}.png");
            Debug.Log($"SKYSUITE_RAINKEEPER_RESULTS {reason} cloudSeconds={bannerSeconds:F2} movingClouds={clouds.Length}");
        }

        void CheckRainkeeperResultsReport(string reason, JArray gardens)
        {
            if (string.IsNullOrEmpty(game.LastReportPath))
            {
                failures.Add($"{reason}: no Rainkeeper report was saved.");
                return;
            }
            string path = Path.Combine(Path.GetDirectoryName(game.LastReportPath), "session.json");
            rainkeeperResultsReports.Add(path);
            if (!File.Exists(path))
            {
                failures.Add($"{reason}: no session JSON was saved alongside the Rainkeeper report.");
                return;
            }
            var report = JObject.Parse(File.ReadAllText(path));
            var end = report["Events"]?.Children<JObject>().SingleOrDefault(entry => (string)entry["Type"] == "garden_state_at_end");
            if ((string)report["EndReason"] != reason || (string)end?["Data"]?["reason"] != reason ||
                !(end?["Data"]?["gardens"] is JArray savedGardens) || !SameRainkeeperGrowth(gardens, savedGardens))
            {
                failures.Add($"{reason}: the saved report did not preserve the garden growth from before reset.");
            }
        }

        JArray RainkeeperGardens() => JArray.Parse(CloudreachSerialization.ToJson(game.AdditionalSettings()["gardenState"]));

        static bool SameRainkeeperGrowth(JArray left, JArray right) => left.Count == right.Count && left.Zip(right,
            (before, after) => (int)before["growthStage"] == (int)after["growthStage"] &&
                (int)before["waterings"] == (int)after["waterings"]).All(matches => matches);

        TMP_Text RainkeeperCongratsLabel() => game.Input.Head.GetComponentsInChildren<TMP_Text>()
            .FirstOrDefault(label => label.isActiveAndEnabled && label.text == "Congrats");

        IEnumerator CheckRainkeeperBloom()
        {
            var gameType = game.GetType();
            var gardens = gameType.GetField("gardens", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(game) as IList;
            var updatePlantStages = gameType.GetMethod("UpdatePlantStages", BindingFlags.Static | BindingFlags.NonPublic);
            if (gardens == null || gardens.Count == 0 || updatePlantStages == null)
            {
                failures.Add("The Rainkeeper bloom diagnostic could not locate the scene's garden plants.");
                yield break;
            }

            // Stage three directly for rendering after both gameplay tests and their exports are complete.
            var head = game.Input.Head;
            Vector3? focus = null;
            foreach (var garden in gardens)
            {
                var gardenType = garden.GetType();
                gardenType.GetField("Growth").SetValue(garden, 3);
                updatePlantStages.Invoke(null, new[] { garden });
                var plantStages = (GameObject[][])gardenType.GetField("PlantStages").GetValue(garden);
                foreach (var stages in plantStages)
                {
                    var renderers = stages[3].GetComponentsInChildren<Renderer>();
                    if (renderers.Count(renderer => renderer.name == "Plant01_Blossom" && !renderer.enabled) != 1 ||
                        renderers.Count(renderer => renderer.name == "Flower petal" && renderer.enabled) != 5 ||
                        renderers.Count(renderer => renderer.name == "Flower centre" && renderer.enabled) != 1)
                    {
                        failures.Add("A fully grown Rainkeeper flower showed an unexpected bloom renderer.");
                    }
                }

                Vector3 centre = plantStages[1][3].transform.position + Vector3.up * 0.4f;
                if (!focus.HasValue || (centre - head.transform.position).sqrMagnitude <
                    (focus.Value - head.transform.position).sqrMagnitude)
                {
                    focus = centre;
                }
            }
            game.Menu.SetVisible(false);
            game.Input.SetDesktopLookDirection(focus.Value - head.transform.position);
            yield return null;
            float fieldOfView = head.fieldOfView;
            head.fieldOfView = 16f;
            Capture("fully-grown-flowers.png");
            head.fieldOfView = fieldOfView;
        }

        IEnumerator CheckRainkeeperCloudBoxes()
        {
            if (game.UseCloudSpawnBoxes && string.IsNullOrEmpty(SkyLauncherConnection.Argument("--skysuite-config")))
            {
                failures.Add("Rainkeeper opted into spawn boxes at startup without launch settings.");
                yield break;
            }
            if (!game.UseCloudSpawnBoxes)
            {
                var legacy = game.AdditionalSettings();
                if (!Equals(legacy["cloudSpawnBoxes"], 0) || !Equals(legacy["gardensWithWateringRoutes"], legacy["gardenCount"]) ||
                    BoxClouds().Length == 0)
                {
                    failures.Add("Rainkeeper did not start with its original moving clouds and garden routes.");
                    yield break;
                }
                game.Configure(new JObject { ["useCloudSpawnBoxes"] = true });
            }
            var boxes = SkyCloudSpawnBox.FindActive(game.gameObject.scene);
            var initial = BoxClouds();
            var settings = game.AdditionalSettings();
            if (boxes.Length != 3 || !Equals(settings["cloudSpawnBoxes"], 3) ||
                !Equals(settings["gardensWithWateringRoutes"], 1) || initial.Length == 0 ||
                !boxes.All(box => initial.Any(cloud => box.Contains(cloud.position))))
            {
                failures.Add("Rainkeeper did not prefill each box and resolve one watering lane across the overlap.");
                yield break;
            }
            AssertBoxPositions(boxes, initial);

            game.Configure(JObject.Parse("{\"capturePoses\":false}"));
            var posesBefore = initial.Select(cloud => cloud.position).ToArray();
            game.StartSession();
            if (!game.IsPlaying || !initial.SequenceEqual(BoxClouds()) ||
                initial.Where((cloud, index) => cloud.position != posesBefore[index]).Any())
            {
                failures.Add("Starting a round reset the authored cloud flights.");
                yield break;
            }
            game.SetMasterControl(true);
            game.Configure(JObject.Parse("{\"cloudBoxDirection\":\"FromTop\"}"));
            yield return null;
            var changed = BoxClouds();
            var changedPoses = changed.Select(cloud => cloud.position).ToArray();
            double deadline = Time.realtimeSinceStartupAsDouble + 10d;
            bool sawMovement = false;
            var timing = game.GetType().GetMethod("IsTimingWindow");
            var select = game.GetType().GetMethod("SelectTarget", BindingFlags.Instance | BindingFlags.NonPublic);
            if (timing == null || select == null || changed.Length == 0)
            {
                failures.Add("Rainkeeper box watering helpers or live-direction flights are missing.");
                yield break;
            }
            while (Time.realtimeSinceStartupAsDouble < deadline && (game.Score == 0 || !sawMovement))
            {
                foreach (Transform cloud in BoxClouds())
                {
                    if (!boxes.Any(box => box.Contains(cloud.position)))
                    {
                        failures.Add("A moving cloud escaped the authored boxes.");
                        game.EndSession("RainkeeperCloudBoxCheck");
                        yield break;
                    }
                }
                for (int index = 0; index < changed.Length; index++)
                {
                    Vector3 delta = changed[index].position - changedPoses[index];
                    if (delta.z > .02f && Mathf.Abs(delta.x) < .001f && Mathf.Abs(delta.y) < .001f)
                    {
                        sawMovement = true;
                    }
                }
                var target = game.Targets.FirstOrDefault(item => item && item.Index == 0 &&
                    (bool)timing.Invoke(game, new object[] { item }));
                if (target && game.Score == 0)
                {
                    select.Invoke(game, new object[] { target, "ControllerTrigger" });
                }
                yield return null;
            }
            if (game.Score != 10 || !sawMovement)
            {
                failures.Add("Rainkeeper did not preserve watering and movement on the new world axis.");
            }
            else
            {
                CheckLiveCloudLayoutSwitch(boxes, changed);
            }
            var beforeEnd = BoxClouds();
            game.EndSession("RainkeeperCloudBoxCheck");
            if (!beforeEnd.SequenceEqual(BoxClouds()))
            {
                failures.Add("Ending a round reset the authored cloud flights.");
            }
            yield return new WaitForSecondsRealtime(.8f);
        }

        void CheckLiveCloudLayoutSwitch(SkyCloudSpawnBox[] boxes, Transform[] boxedClouds)
        {
            if (CloudDriftType is not Type driftType)
            {
                failures.Add("Rainkeeper authored cloud drift fixture type is missing.");
                return;
            }
            var enabledDrift = GameObject.Find(EnabledDriftFixture)?.GetComponent(driftType) as Behaviour;
            var disabledDrift = GameObject.Find(DisabledDriftFixture)?.GetComponent(driftType) as Behaviour;
            if (!enabledDrift || !disabledDrift || enabledDrift.enabled || disabledDrift.enabled)
            {
                failures.Add("The box layout did not suspend the authored cloud drift fixture.");
                return;
            }

            Transform frame = game.WorldFrame;
            Vector3 position = frame.position;
            Quaternion rotation = frame.rotation;
            double sessionTime = game.SessionTime;
            float worldTime = game.WorldTime;
            string gardenState = CloudreachSerialization.ToJson(game.AdditionalSettings()["gardenState"]);
            game.Configure(new JObject
            {
                ["useCloudSpawnBoxes"] = false, ["cloudBoxDirection"] = "FromRight", ["rainSkyCloudsPerAltitude"] = 13
            });
            var legacyClouds = BoxClouds();
            var legacySettings = game.AdditionalSettings();
            if (game.UseCloudSpawnBoxes || !Equals(legacySettings["cloudSpawnBoxes"], 0) ||
                !Equals(legacySettings["gardensWithWateringRoutes"], legacySettings["gardenCount"]) ||
                legacyClouds.Count(cloud => cloud.GetComponent<SkyTarget>().Index < 0) != 6 * 13 ||
                legacyClouds.Intersect(boxedClouds).Any() || !enabledDrift.enabled || disabledDrift.enabled)
            {
                failures.Add("Switching boxes off did not restore the legacy flights, updated density, and original drift state.");
            }

            game.Configure(new JObject { ["useCloudSpawnBoxes"] = true });
            var restoredClouds = BoxClouds();
            var restoredSettings = game.AdditionalSettings();
            if (!game.UseCloudSpawnBoxes || !Equals(restoredSettings["cloudSpawnBoxes"], boxes.Length) ||
                !Equals(restoredSettings["gardensWithWateringRoutes"], 1) ||
                !Equals(restoredSettings["cloudBoxDirection"], "FromRight") ||
                restoredClouds.Count(cloud => cloud.GetComponent<SkyTarget>().Index < 0) != boxes.Length * 13 ||
                restoredClouds.Intersect(legacyClouds).Any() || enabledDrift.enabled || disabledDrift.enabled)
            {
                failures.Add("Switching boxes on did not restore boxed flights, desired direction, and suspended drift.");
            }
            AssertBoxPositions(boxes, restoredClouds);
            if (!game.IsPlaying || game.Score != 10 || game.SessionTime != sessionTime || game.WorldTime != worldTime ||
                game.WorldFrame != frame || frame.position != position || frame.rotation != rotation ||
                CloudreachSerialization.ToJson(restoredSettings["gardenState"]) != gardenState)
            {
                failures.Add("Switching cloud layouts reset Rainkeeper's round, garden state, or calibration.");
            }
        }

        Transform[] BoxClouds() => FindObjectsByType<SkyTarget>(FindObjectsSortMode.InstanceID)
            .Where(target => target.Kind == "rain_cloud").Select(target => target.transform).ToArray();

        void AssertBoxPositions(SkyCloudSpawnBox[] boxes, Transform[] clouds)
        {
            if (clouds.Any(cloud => !boxes.Any(box => box.Contains(cloud.position))))
            {
                failures.Add("A prefilling cloud was outside every authored box.");
            }
        }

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
            if(folder!=null)File.WriteAllText(Path.Combine(folder,"result.json"),CloudreachSerialization.ToJson(new{Passed=failures.Count==0,Failures=failures,Game=Application.productName,Score=game?game.Score:0,RainkeeperHeadDwell=rainkeeperHeadDwell,RainkeeperControllerTrigger=rainkeeperControllerTrigger,RainkeeperResultsReports=rainkeeperResultsReports,
                Checks=rainkeeperHoverOnly?"Rainkeeper watering flights in both layouts: upstream outline and dwell timing, trigger selection, steady glide, stationary rain, continued drifting, and passed-cloud rejection.":rainkeeperResultsOnly?"Rainkeeper round results: growth survives the Congrats cloud and is saved in the report; Stop and timer expiry return to Results with reset gardens and continuous cloud motion. Fully grown flowers use a single blossom.":cloudBoxOnly?"Cloud spawn boxes: prefill, containment, overlap deduplication, live direction, watering, and round continuity.":configurationDebugOnly?"Configuration debug: applied launch values; read-only Ready/Results panel; toggles between rounds; hidden while Playing/Paused; current applied values after configuration updates.":"Gameplay targets initialize before Start; Start button hides menu without replacing world; pointer/gaze selection awards points; End restores menu.",CompletedUtc=DateTime.UtcNow}));
            Debug.Log("SKYSUITE_BASIC "+(failures.Count==0?"PASSED":"FAILED: "+string.Join("; ",failures)));
            Application.Quit(failures.Count==0?0:2);
        }
    }
}
