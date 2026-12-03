using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cloudreach;
using Newtonsoft.Json.Linq;
using SkySuite;
using UnityEngine;

namespace Skyward
{
    /// <summary>Opt-in boxed-cloud smoke check with transient scene fixtures.</summary>
    sealed class SkywardCloudBoxCheck : MonoBehaviour
    {
        readonly List<string> failures = new List<string>();
        SkywardGame game;
        SkyCloudSpawnBox wide, shortBox;
        Renderer staticScenery;
        SkywardCloudWind[] legacyWinds;
        Transform legacyPlacement;
        Dictionary<Renderer, bool> legacyRenderers;
        Dictionary<Collider, bool> legacyColliders;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Activate()
        {
            if (!Array.Exists(Environment.GetCommandLineArgs(), arg => arg == "--skyward-cloud-box-check"))
            {
                return;
            }
            var check = new GameObject("Skyward cloud box check").AddComponent<SkywardCloudBoxCheck>();
            check.game = FindFirstObjectByType<SkywardGame>();
            var layout = FindObjectsByType<SkyEnvironmentLayout>(FindObjectsSortMode.None)
                .FirstOrDefault(candidate => candidate.Game == "Skyward" && candidate.Scenery);
            Transform scenery = layout ? layout.Scenery : null;
            check.wide = MakeBox("QA world box", null, new Vector3(8f, 30f, 14f),
                Quaternion.Euler(7f, 28f, 0f), new Vector3(8f, 4f, 8f), 3);
            check.wide.transform.localScale = new Vector3(1.5f, .75f, 1.2f);
            check.shortBox = MakeBox("QA scenery box", scenery, new Vector3(15f, 35f, -15f),
                Quaternion.Euler(8f, -14f, 0f), new Vector3(.5f, 2f, 2f), 2);
            var sentinel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sentinel.name = "QA static scenery";
            sentinel.transform.SetParent(scenery, false);
            sentinel.transform.localPosition = new Vector3(12f, 38f, -16f);
            check.staticScenery = sentinel.GetComponent<Renderer>();
            check.CaptureLegacyWind();
        }

        void CaptureLegacyWind()
        {
            legacyWinds = FindObjectsByType<SkywardCloudWind>(FindObjectsSortMode.None)
                .Where(wind => wind.isActiveAndEnabled && wind.CloudGroups != null).ToArray();
            var placements = legacyWinds.SelectMany(wind => wind.CloudGroups.Where(group => group)
                .SelectMany(group => group.Cast<Transform>())).Distinct().ToArray();
            legacyPlacement = placements.FirstOrDefault();
            if (legacyPlacement)
            {
                var disabled = GameObject.CreatePrimitive(PrimitiveType.Cube);
                disabled.transform.SetParent(legacyPlacement, false);
                disabled.GetComponent<Renderer>().enabled = false;
                disabled.GetComponent<Collider>().enabled = false;
            }
            legacyRenderers = placements.SelectMany(placement => placement.GetComponentsInChildren<Renderer>(true))
                .Distinct().ToDictionary(renderer => renderer, renderer => renderer.enabled);
            legacyColliders = placements.SelectMany(placement => placement.GetComponentsInChildren<Collider>(true))
                .Distinct().ToDictionary(collider => collider, collider => collider.enabled);
        }

        static SkyCloudSpawnBox MakeBox(string name, Transform parent, Vector3 position, Quaternion rotation, Vector3 size, int count)
        {
            var box = new GameObject(name).AddComponent<SkyCloudSpawnBox>();
            box.transform.SetParent(parent, false);
            box.transform.SetLocalPositionAndRotation(position, rotation);
            box.Size = size;
            box.CloudCount = count;
            return box;
        }

        IEnumerator Start()
        {
            float deadline = Time.realtimeSinceStartup + 8f;
            while (game && !game.WorldReady && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }
            if (!game || !game.WorldReady || game.Input.IsXR)
            {
                failures.Add("The boxed cloud check requires a ready game with --desktop.");
                Finish();
                yield break;
            }
            if (game.UseCloudSpawnBoxes && string.IsNullOrEmpty(SkyLauncherConnection.Argument("--skysuite-config")))
            {
                failures.Add("Skyward opted into spawn boxes at startup without launch settings.");
                Finish();
                yield break;
            }
            if (!game.UseCloudSpawnBoxes)
            {
                Require(!GameObject.Find("Skyward / boxed clouds") && LegacyWindRestored(),
                    "Skyward did not start with its original cloud wind while boxes were disabled.");
                game.Configure(new JObject { ["useCloudSpawnBoxes"] = true });
            }
            var field = GameObject.Find("Skyward / boxed clouds");
            if (!field)
            {
                failures.Add("The boxed cloud field did not start.");
                Finish();
                yield break;
            }
            var wideClouds = CloudsFor(field, wide);
            var shortClouds = CloudsFor(field, shortBox);
            Require(wideClouds.Length == 3 && shortClouds.Length == 2, "The boxes did not prefill with the configured counts.");
            Require(wideClouds.All(cloud => wide.Contains(cloud.position)) &&
                shortClouds.All(cloud => shortBox.Contains(cloud.position)), "A prefilled cloud centre was outside its box.");
            Require(LegacyWindSuppressed(), "Legacy wind clouds stayed visible or active.");
            Require(staticScenery.enabled, "The box field hid unrelated scenery.");
            if (failures.Count > 0)
            {
                Finish();
                yield break;
            }

            game.Configure(new JObject { ["cloudBoxDirection"] = "FromLeft", ["roundTimerEnabled"] = false,
                ["audioChoice"] = 4, ["capturePoses"] = false, ["inputMode"] = 1, ["dwellSeconds"] = 1f });
            yield return null;
            var first = wideClouds[0];
            var initial = first.position;
            var beforeWrap = shortClouds[0].position;
            bool wrapped = false;
            deadline = Time.realtimeSinceStartup + 2.4f;
            while (Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                var position = shortClouds[0].position;
                wrapped |= position.x < beforeWrap.x - .05f;
                beforeWrap = position;
                if (shortClouds.Any(cloud => !shortBox.Contains(cloud.position)))
                {
                    failures.Add("A cloud left the narrow box while recycling.");
                    break;
                }
            }
            var displacement = first.position - initial;
            Require(wrapped, "The short route never recycled from exit to entry.");
            Require(displacement.x > .1f && Mathf.Abs(displacement.y) < .001f && Mathf.Abs(displacement.z) < .001f,
                "The left-entry route did not travel in world +X.");

            game.StartSession();
            game.SetMasterControl(true);
            game.Configure(new JObject { ["cloudBoxDirection"] = "FromBottom" });
            var beforeTurn = first.position;
            yield return new WaitForSecondsRealtime(.2f);
            displacement = first.position - beforeTurn;
            Require(displacement.z < -.01f && Mathf.Abs(displacement.x) < .001f && Mathf.Abs(displacement.y) < .001f &&
                wide.Contains(first.position), "The live direction change moved the cloud off route or failed to travel in world -Z.");
            shortBox.transform.position += Vector3.up * 7f;
            yield return null;
            Require(shortClouds.All(cloud => shortBox.Contains(cloud.position)), "Moving the scenery box detached its clouds.");

            var bird = game.Targets.FirstOrDefault(game.IsBirdAvailable);
            deadline = Time.realtimeSinceStartup + 4f;
            while (bird && !bird.Marked && Time.realtimeSinceStartup < deadline)
            {
                var collider = bird.GetComponent<SphereCollider>();
                Vector3 aim = collider ? collider.bounds.center : bird.transform.position;
                game.Input.SetDesktopLookDirection(aim - game.Input.Head.transform.position);
                yield return null;
            }
            Require(bird && bird.Marked && game.Score > 0, "The check did not select a bird before switching cloud routes.");
            game.Input.SetDesktopLookDirection(new Vector3(0f, 1f, 0.1f));

            int score = game.Score;
            double elapsed = game.SessionTime;
            int tier = game.CurrentTier;
            Vector3 worldOrigin = game.WorldFrame.position;
            Vector3 legacyPosition = legacyPlacement.position;
            game.Configure(new JObject { ["useCloudSpawnBoxes"] = false });
            Require((!field || !field.activeInHierarchy) && !GameObject.Find("Skyward / boxed clouds") && LegacyWindRestored() &&
                legacyPlacement.position == legacyPosition,
                "Turning boxes off did not immediately hide the pool and restore the original wind state and phase.");
            Require(game.IsPlaying && game.Score == score && game.SessionTime == elapsed && game.CurrentTier == tier &&
                game.WorldFrame.position == worldOrigin && bird && bird.Marked && staticScenery.enabled,
                "Turning boxes off changed the active round, bird progress, or scenery.");
            yield return new WaitForSecondsRealtime(.2f);
            Require(!field && Vector3.Distance(legacyPlacement.position, legacyPosition) > .01f,
                "The old box pool survived the switch or the original wind did not resume moving.");

            elapsed = game.SessionTime;
            tier = game.CurrentTier;
            worldOrigin = game.WorldFrame.position;
            game.Configure(new JObject { ["useCloudSpawnBoxes"] = true, ["cloudBoxDirection"] = "FromLeft" });
            var newField = GameObject.Find("Skyward / boxed clouds");
            Require(newField && LegacyWindSuppressed(), "Turning boxes back on did not restore the box pool and suppress the wind.");
            Require(game.IsPlaying && game.Score == score && game.SessionTime == elapsed && game.CurrentTier == tier &&
                game.WorldFrame.position == worldOrigin && bird && bird.Marked && staticScenery.enabled,
                "Turning boxes on changed the active round, bird progress, or scenery.");
            wideClouds = newField ? CloudsFor(newField, wide) : Array.Empty<Transform>();
            shortClouds = newField ? CloudsFor(newField, shortBox) : Array.Empty<Transform>();
            Require(wideClouds.Length == 3 && shortClouds.Length == 2 &&
                wideClouds.All(cloud => wide.Contains(cloud.position)) && shortClouds.All(cloud => shortBox.Contains(cloud.position)),
                "Turning boxes back on did not prefill both boxes with the expected counts.");
            first = wideClouds.FirstOrDefault();
            initial = first ? first.position : Vector3.zero;
            yield return new WaitForSecondsRealtime(1.4f);

            game.EndSession("SkywardCloudBoxCheck");
            deadline = Time.realtimeSinceStartup + 8f;
            while (!game.CanConfigureBetweenRounds && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }
            // Clouds advance during the fade back in, when a rendering device is present.
            Require(game.CanConfigureBetweenRounds && first && Vector3.Distance(first.position, initial) < .3f &&
                wideClouds.All(cloud => wide.Contains(cloud.position)), "Round reset did not restore the boxed cloud's prefilling phase.");
            if (game.CanConfigureBetweenRounds)
            {
                foreach (var box in SkyCloudSpawnBox.FindActive(game.gameObject.scene))
                {
                    box.enabled = false;
                }
                game.Configure(new JObject { ["useCloudSpawnBoxes"] = true });
                Require(!GameObject.Find("Skyward / boxed clouds") && LegacyWindRestored(),
                    "No active spawn boxes did not fall back to the original wind.");
            }
            Finish();
        }

        bool LegacyWindSuppressed() => legacyPlacement && legacyWinds.All(wind => !wind.enabled) &&
            legacyRenderers.Keys.All(renderer => !renderer.enabled) && legacyColliders.Keys.All(collider => !collider.enabled);

        bool LegacyWindRestored() => legacyPlacement && legacyWinds.All(wind => wind.enabled) &&
            legacyRenderers.All(state => state.Key.enabled == state.Value) &&
            legacyColliders.All(state => state.Key.enabled == state.Value);

        static Transform[] CloudsFor(GameObject field, SkyCloudSpawnBox box) =>
            field.transform.Cast<Transform>().Where(cloud => cloud.name.StartsWith("Box cloud / " + box.name + " / ", StringComparison.Ordinal)).ToArray();

        void Require(bool condition, string failure)
        {
            if (!condition)
            {
                failures.Add(failure);
            }
        }

        void Finish()
        {
            string scratch = Environment.GetEnvironmentVariable("SKYSUITE_SCRATCH");
            string folder = Path.Combine(string.IsNullOrEmpty(scratch) ? Application.temporaryCachePath : scratch, "Skyward-cloud-box-check");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "result.json"), CloudreachSerialization.ToJson(new
            {
                Passed = failures.Count == 0, Failures = failures,
                ReportPath = game ? game.LastReportPath : null
            }));
            Application.Quit(failures.Count == 0 ? 0 : 1);
        }
    }
}
