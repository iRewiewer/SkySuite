using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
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
        float timeoutSeconds = 25f;
        Mouse virtualMouse;
        InputSettings originalSettings;
        MethodInfo birdAvailable;
        PropertyInfo currentTier, ascending;
        bool skyward;
        float levelGap, ascentDuration;
        int birdIndexStride, initialTier, secondTier, initialAvailable, nextAvailable;
        Vector3[] levelOffsets;
        bool headDwell, controllerTrigger, tierProgression, initialIsolation, nextIsolation, resetRestored;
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
            if(game.Score!=0 || game.IsPlaying)failures.Add("A session started before pressing Start");
            skyward = game.GameTitle == "Skyward";
            if (skyward)
            {
                // The shared runtime assembly is referenced by the Skyward gameplay assembly.
                // Observe the packaged game through its public contract instead of adding a reverse dependency.
                var type = game.GetType();
                birdAvailable = type.GetMethod("IsBirdAvailable", new[] { typeof(SkyTarget) });
                currentTier = type.GetProperty("CurrentTier");
                ascending = type.GetProperty("IsAscending");
                var settings = game.AdditionalSettings();
                if (birdAvailable == null || currentTier == null || ascending == null)
                {
                    failures.Add("Skyward availability/tier API is missing");
                }
                else
                {
                    levelOffsets = (Vector3[])settings["levelDestinationOffsetsMetres"];
                    levelGap = (float)settings["resolvedTierGapMetres"];
                    ascentDuration = (float)settings["ascentDurationSeconds"];
                    birdIndexStride = Mathf.Max(10, (int)settings["birdsPerTier"]);
                    var occupiedTiers = game.Targets.Where(IsBird).Select(BirdTier).Distinct().OrderBy(tier => tier).ToArray();
                    if (occupiedTiers.Length < 2)
                    {
                        failures.Add("Skyward needs two occupied tiers to check ascent");
                    }
                    else
                    {
                        initialTier = occupiedTiers[0];
                        secondTier = occupiedTiers[1];
                        initialIsolation = CheckBirdIsolation("Initial tier", initialTier, out initialAvailable);
                    }
                }
            }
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
            if (skyward)
            {
                yield return CheckSkyward();
            }
            else
            {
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
            }
            if(game.Score==0)failures.Add("No target responded to trigger or dwell during the brief check");
            Capture("playing.png");
            int scoreBeforeEnd = game.Score;
            game.EndSession("BasicCheckComplete");
            yield return WaitForResults();
            if (skyward && initialTier != 0)
            {
                resetRestored = CheckSkywardReset(framePosition, scoreBeforeEnd, originalTargets);
            }
            if(game.IsPlaying || !game.Menu.Visible)failures.Add("End did not return to the menu");
            CheckMinimalMenu("Session complete","START",false);
            Capture("results.png");Finish();
        }
        void Update()
        {
            if (!finished && Time.realtimeSinceStartup - began > timeoutSeconds)
            {
                failures.Add("Basic check timeout");
                Finish();
            }
        }
        static bool IsBird(SkyTarget target) => target && target.Kind == "bird";
        int BirdTier(SkyTarget target) => target.Index / birdIndexStride + 1;
        bool BirdAvailable(SkyTarget target) => target && (bool)birdAvailable.Invoke(game, new object[] { target });
        int Tier => (int)currentTier.GetValue(game);
        bool Ascending => (bool)ascending.GetValue(game);
        Transform GetSkywardTransform(string name) => game.GetType().GetField(name)?.GetValue(game) as Transform;
        bool CheckBirdIsolation(string label,int expectedTier,out int availableCount)
        {
            int before=failures.Count;
            var birds=game.Targets.Where(IsBird).ToArray();
            var available=birds.Where(BirdAvailable).ToArray();availableCount=available.Length;
            int expectedBirds = birds.Count(t => BirdTier(t) == expectedTier);
            if(Tier!=expectedTier)failures.Add(label+": unexpected current tier "+Tier);
            if(availableCount!=expectedBirds)failures.Add(label+": expected "+expectedBirds+" available birds, found "+availableCount);
            foreach(var bird in available)
            {
                if(BirdTier(bird)!=expectedTier)failures.Add(label+": a bird from another tier is available");
                if(!bird.Visual || !bird.Visual.gameObject.activeSelf || !bird.Visual.GetComponentsInChildren<Renderer>(true).Any(r=>r.enabled && r.gameObject.activeInHierarchy))
                    failures.Add(label+": an available bird has no visible model");
                if(!bird.GetComponentsInChildren<Collider>(true).Any(c=>c.enabled && c.gameObject.activeInHierarchy))
                    failures.Add(label+": an available bird has no active collider");
            }
            foreach(var bird in birds.Where(t=>BirdTier(t)>expectedTier))
            {
                if(BirdAvailable(bird))failures.Add(label+": future bird is selectable");
                if(bird.GetComponentsInChildren<Collider>(true).Any(c=>c.enabled))failures.Add(label+": future bird collider is enabled");
                if(bird.Visual && (bird.Visual.gameObject.activeSelf || bird.Visual.GetComponentsInChildren<Renderer>(true).Any(r=>r.enabled && r.gameObject.activeInHierarchy)))
                    failures.Add(label+": future bird visual is visible");
            }
            return before==failures.Count;
        }
        Vector3 BirdAim(SkyTarget target)
        {
            var collider=target.GetComponentsInChildren<Collider>(true).FirstOrDefault(c=>c.enabled && c.gameObject.activeInHierarchy);
            if(collider)return collider.bounds.center;
            return target.transform.position;
        }
        void ReleaseMouse()
        {
            if(virtualMouse!=null)InputSystem.QueueStateEvent(virtualMouse,new MouseState{position=new Vector2(-10000,-10000)});
        }
        IEnumerator ClickBird(SkyTarget target)
        {
            if(!target)yield break;
            int before=game.SuccessfulSelections;
            // Each attempted click has its own press and release through the real adapter.
            for(int attempt=0;attempt<3 && target && !target.Marked;attempt++)
            {
                ReleaseMouse();
                game.Input.SetDesktopLookDirection(BirdAim(target)-game.Input.Head.transform.position);
                yield return null;
                var screen=game.Input.Head.WorldToScreenPoint(BirdAim(target));
                var position=new Vector2(screen.x,screen.y);
                InputSystem.QueueStateEvent(virtualMouse,new MouseState{position=position});
                yield return null;
                InputSystem.QueueStateEvent(virtualMouse,new MouseState{position=position}.WithButton(MouseButton.Left));
                yield return null;
                InputSystem.QueueStateEvent(virtualMouse,new MouseState{position=position});
                yield return null;
            }
            ReleaseMouse();
            if(game.SuccessfulSelections<=before)failures.Add("Controller trigger did not select bird "+(target?target.Index.ToString():"destroyed"));
            else controllerTrigger=true;
        }
        IEnumerator CheckSkyward()
        {
            if(game.Input.IsXR){failures.Add("Skyward automatic input check requires --desktop");yield break;}
            if(!initialIsolation)yield break;
            if (!CheckBirdIsolation("Started tier", initialTier, out _))
            {
                yield break;
            }
            var first=game.Targets.FirstOrDefault(BirdAvailable);
            if(!first){failures.Add("No current bird for head dwell");yield break;}
            game.InputMode=1;
            ReleaseMouse();
            int before=game.SuccessfulSelections;
            double dwellUntil=Time.realtimeSinceStartupAsDouble+Math.Max(4,game.DwellSeconds+2);
            while(first && !first.Marked && Time.realtimeSinceStartupAsDouble<dwellUntil)
            {
                // Head aiming is independent of the virtual controller pointer, held off screen.
                game.Input.SetDesktopLookDirection(BirdAim(first)-game.Input.Head.transform.position);
                yield return null;
            }
            headDwell=first && first.Marked && game.SuccessfulSelections==before+1;
            if(!headDwell){failures.Add("Head-reticle dwell did not select a current-tier bird");yield break;}
            game.InputMode=0;
            ReleaseMouse();
            var scenery = first.transform.parent;
            var startingRigPosition = game.WorldFrame.position;
            var startingSceneryPosition = scenery.position;
            var expectedPresentationTravel = levelOffsets[secondTier - 1] - levelOffsets[initialTier - 1];
            var expectedRigTravel = Vector3.zero;
            if (game.AscentSetting)
            {
                var lookout = GetSkywardTransform("LookoutAnchor");
                if (!lookout)
                {
                    lookout = game.Input.transform;
                }
                var destinationRoot = GetSkywardTransform("LevelDestinations");
                var markerType = game.GetType().Assembly.GetType("Skyward.SkywardLevelDestination");
                var markerTier = markerType?.GetField("Tier");
                var nextMarker = destinationRoot && markerTier != null
                    ? destinationRoot.GetComponentsInChildren(markerType).OfType<Behaviour>()
                        .FirstOrDefault(marker => marker.isActiveAndEnabled && (int)markerTier.GetValue(marker) == secondTier)
                    : null;
                expectedRigTravel = nextMarker ? nextMarker.transform.position - lookout.position : expectedPresentationTravel;
            }
            var expectedSceneryTravel = expectedRigTravel - expectedPresentationTravel;
            float distance = Mathf.Max(expectedPresentationTravel.magnitude, expectedRigTravel.magnitude);
            float speed = Mathf.Clamp(game.PlatformSpeedMultiplierSetting, SkyLaunchSettings.MinimumPlatformSpeedMultiplier,
                SkyLaunchSettings.MaximumPlatformSpeedMultiplier);
            float travelSeconds = Mathf.Max(4f, ascentDuration * distance / Mathf.Max(0.1f, levelGap)) / speed;
            timeoutSeconds = Mathf.Max(35f, travelSeconds + 20f);
            foreach(var bird in game.Targets.Where(BirdAvailable).ToArray())yield return ClickBird(bird);
            ReleaseMouse();
            game.Input.SetDesktopLookDirection(game.WorldFrame.TransformDirection(new Vector3(0,0.8f,1)));
            if (game.SuccessfulSelections < initialAvailable)
            {
                failures.Add("Not all initial-tier birds were selected");
                yield break;
            }
            double ascendingUntil=Time.realtimeSinceStartupAsDouble+1.5;
            while (!Ascending && Tier == initialTier && Time.realtimeSinceStartupAsDouble < ascendingUntil)
            {
                yield return null;
            }
            if (!Ascending)
            {
                failures.Add("Completing the tier did not begin a smooth ascent");
                yield break;
            }
            if(game.Targets.Any(BirdAvailable))failures.Add("A bird stayed available during ascent");
            bool useRigForProgress = expectedRigTravel.sqrMagnitude >= expectedSceneryTravel.sqrMagnitude;
            var progressVector = useRigForProgress ? expectedRigTravel : expectedSceneryTravel;
            bool intermediate = progressVector.sqrMagnitude < 0.0001f;
            double ascentBegan = Time.realtimeSinceStartupAsDouble;
            double ascentUntil = ascentBegan + travelSeconds + 3;
            while (Ascending && Time.realtimeSinceStartupAsDouble < ascentUntil)
            {
                if (!intermediate)
                {
                    var displacement = useRigForProgress
                        ? game.WorldFrame.position - startingRigPosition
                        : scenery.position - startingSceneryPosition;
                    float progress = Vector3.Dot(displacement, progressVector) / progressVector.sqrMagnitude;
                    intermediate = progress > 0.05f && progress < 0.95f;
                }
                yield return null;
            }
            if (Ascending)
            {
                failures.Add("Smooth ascent did not finish in its configured duration");
                yield break;
            }
            double elapsed = Time.realtimeSinceStartupAsDouble - ascentBegan;
            bool matchedSpeed = Math.Abs(elapsed - travelSeconds) <= Math.Max(0.5, travelSeconds * 0.08);
            if (!matchedSpeed)
            {
                failures.Add($"Ascent took {elapsed:F2}s instead of {travelSeconds:F2}s at {speed:F2}×");
            }
            if (!intermediate)
            {
                failures.Add("Ascent had no intermediate position");
            }
            bool reachedDestination = Vector3.Distance(game.WorldFrame.position, startingRigPosition + expectedRigTravel) <= 0.12f &&
                Vector3.Distance(scenery.position, startingSceneryPosition + expectedSceneryTravel) <= 0.12f;
            if (!reachedDestination)
            {
                failures.Add("Ascent did not reach the next tier's rig and scenery positions");
            }
            // Availability/collider visibility updates on the next world frame.
            yield return null;
            nextIsolation = CheckBirdIsolation("Next tier", secondTier, out nextAvailable);
            tierProgression = nextIsolation && intermediate && matchedSpeed && reachedDestination;
            Capture("tier-two.png");
            var next=game.Targets.FirstOrDefault(BirdAvailable);
            if(next)yield return ClickBird(next);
            ReleaseMouse();
        }

        IEnumerator WaitForResults()
        {
            double until = Time.realtimeSinceStartupAsDouble + 10;
            while ((!game.CanConfigure || !game.CanStartSession) && Time.realtimeSinceStartupAsDouble < until)
            {
                yield return null;
            }
            if (!game.CanConfigure || !game.CanStartSession)
            {
                failures.Add("Results did not unlock after finishing the round and report");
            }
            yield return null;
        }

        bool CheckSkywardReset(Vector3 startingRigPosition, int scoreBeforeEnd, string[] originalTargets)
        {
            int before = failures.Count;
            CheckBirdIsolation("Reset tier", initialTier, out _);
            if (Ascending || Vector3.Distance(game.WorldFrame.position, startingRigPosition) > 0.12f)
            {
                failures.Add("Round reset did not restore the original position");
            }
            if (game.Score != scoreBeforeEnd)
            {
                failures.Add("Round reset changed the recorded score");
            }
            if (!originalTargets.SequenceEqual(game.Targets.Where(target => target).Select(target => target.Id)))
            {
                failures.Add("Round reset replaced the original bird targets");
            }
            if (game.Targets.Any(target => target && target.Marked))
            {
                failures.Add("Round reset left a bird marked");
            }
            var collectionSpots = GetSkywardTransform("BirdCollectionSpots");
            if (collectionSpots && collectionSpots.Cast<Transform>().Any(spot => spot.childCount != 0))
            {
                failures.Add("Round reset left collected birds beside the player");
            }
            return before == failures.Count;
        }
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
            game.EndSession("ConfigurationDebugCheck");
            yield return WaitForResults();
            if (!game.CanConfigure)
            {
                yield break;
            }
            CheckDebugPanel(true,true,"91","1.2");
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
            if(virtualMouse!=null)
            {
                InputSystem.ResetDevice(virtualMouse); // Release all controls before removing the synthetic device.
                InputSystem.RemoveDevice(virtualMouse);
            }
            if(originalSettings){var temporary=InputSystem.settings;InputSystem.settings=originalSettings;Destroy(temporary);}
            if(folder!=null)File.WriteAllText(Path.Combine(folder,"result.json"),CloudreachSerialization.ToJson(new{Passed=failures.Count==0,Failures=failures,Game=Application.productName,Score=game?game.Score:0,
                Checks=configurationDebugOnly?"Configuration debug: applied launch values; read-only Ready/Results panel; toggles between rounds; hidden while Playing/Paused; current applied values after configuration updates.":"Gameplay targets initialize before Start; Start button hides menu without replacing world; pointer/gaze selection awards points; End restores menu.",CompletedUtc=DateTime.UtcNow,Skyward=game && game.GameTitle=="Skyward"?new{headDwell,controllerTrigger,tierProgression,initialAvailable,nextAvailable,initialIsolation,nextIsolation,resetRestored}:null}));
            Debug.Log("SKYSUITE_BASIC "+(failures.Count==0?"PASSED":"FAILED: "+string.Join("; ",failures)));
            Application.Quit(failures.Count==0?0:2);
        }
    }
}




