using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SkySuite.Editor
{
    /// <summary>Batch-only, unsaved-scene integration check; creates no session records.</summary>
    [InitializeOnLoad]
    public static class SkyEnvironmentPlayCheck
    {
        const string Key = "SkySuite.EnvironmentPlayCheck.";
        static readonly Vector3 HomePosition = new Vector3(0.13f, 0.17f, 0.19f);
        static readonly Vector3 SceneryPosition = new Vector3(-0.21f, 0.09f, 0.31f);
        static readonly Vector3 MarkerPosition = new Vector3(1.23f, 2.34f, 3.45f);
        static readonly Quaternion HomeRotation = Quaternion.Euler(0, 7, 0);
        static readonly Quaternion SceneryRotation = Quaternion.Euler(0, -11, 0);
        static readonly Vector3 HomeScale = Vector3.one * 1.05f, SceneryScale = Vector3.one * 0.93f;

        static SkyEnvironmentPlayCheck()
        {
            if (SessionState.GetBool(Key + "Active", false)) Register();
        }
        static void Register()
        {
            EditorApplication.update -= Tick; EditorApplication.update += Tick;
            Application.logMessageReceived -= Log; Application.logMessageReceived += Log;
        }
        public static void Run()
        {
            string game = Argument("--environment-game");
            string scratch = Environment.GetEnvironmentVariable("SKYSUITE_SCRATCH");
            if (string.IsNullOrEmpty(scratch)) scratch = "Logs";
            SessionState.SetString(Key + "Game", game ?? "Unknown");
            SessionState.SetString(Key + "Output", Path.GetFullPath(Path.Combine(scratch, (game ?? "Unknown") + "-environment-play.json")));
            SessionState.SetString(Key + "Errors", "");
            SessionState.SetInt(Key + "EditorSearchErrors", 0);
            SessionState.SetString(Key + "Began", DateTime.UtcNow.Ticks.ToString());
            SessionState.SetInt(Key + "Phase", 0);
            SessionState.SetBool(Key + "Active", true);
            try
            {
                if (!Application.isBatchMode || !new[] { "Cloudreach", "Rainkeeper", "Skyward" }.Contains(game))
                    throw new InvalidOperationException("Run in Unity batch mode with --environment-game and --desktop.");
                EditorSceneManager.OpenScene(SkyProjectBuilder.ScenePath(game));
                var instance = Object.FindObjectsByType<SkyGameBase>(FindObjectsSortMode.None).Single(item => item.GameTitle == game);
                var guids = AssetDatabase.FindAssets("t:Prefab", new[] { SkyWorldPrefabUtility.Root(game) });
                var candidates = guids.Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<GameObject>)
                    .Where(prefab => prefab && prefab.GetComponent<SkyEnvironmentLayout>()).ToArray();
                if (candidates.Length != 1) throw new InvalidOperationException("Expected one complete environment prefab.");
                var root = (GameObject)PrefabUtility.InstantiatePrefab(candidates[0]);
                var layout = root.GetComponent<SkyEnvironmentLayout>();
                if (!layout.HasHome || !layout.HasScenery) throw new InvalidOperationException("Both layout parts are required for this check.");
                layout.Home.localPosition = HomePosition; layout.Home.localRotation = HomeRotation; layout.Home.localScale = HomeScale;
                layout.Scenery.localPosition = SceneryPosition; layout.Scenery.localRotation = SceneryRotation; layout.Scenery.localScale = SceneryScale;
                SkyWorldPrefabUtility.Node("Authoring check marker", layout.Home).transform.localPosition = MarkerPosition;
                SkyWorldPrefabUtility.Node("Authoring check marker", layout.Scenery).transform.localPosition = MarkerPosition;
                instance.EnvironmentLayout = layout;
                // Deliberately do not save: the normal playable scene stays untouched.
                Register(); EditorApplication.EnterPlaymode();
            }
            catch (Exception exception) { Finish(false, exception.ToString()); }
        }

        static void Tick()
        {
            if (!SessionState.GetBool(Key + "Active", false)) return;
            try
            {
                if ((DateTime.UtcNow - new DateTime(long.Parse(SessionState.GetString(Key + "Began", "0")), DateTimeKind.Utc)).TotalSeconds > 120)
                    throw new TimeoutException("Authored environment did not initialize in time.");
                if (SessionState.GetInt(Key + "Phase", 0) == 2)
                {
                    if (!EditorApplication.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode)
                        Exit(SessionState.GetBool(Key + "Passed", false) ? 0 : 1);
                    return;
                }
                if (!EditorApplication.isPlaying) return;
                var game = Object.FindObjectsByType<SkyGameBase>(FindObjectsSortMode.None)
                    .FirstOrDefault(item => item.GameTitle == SessionState.GetString(Key + "Game", ""));
                if (!game || !game.WorldReady) return;
                // Let native startup, target registration and ambient scripts run.
                int frames = SessionState.GetInt(Key + "Frames", 0) + 1;
                SessionState.SetInt(Key + "Frames", frames);
                if (frames < 12) return;
                var layout = game.EnvironmentLayout;
                Require(layout && layout.HasHome && layout.HasScenery, "Authored layout was not resolved.");
                Require(layout.Home.IsChildOf(game.WorldFrame) && layout.Scenery.IsChildOf(game.WorldFrame), "Layout parts did not join the calibrated world.");
                Require(game.Targets.Count >= 2 && game.Score == 0 && game.State == SkySessionState.Ready, "Default gameplay targets or ready state changed.");
                CheckParts(layout);
                game.Calibrate();
                CheckParts(layout);
                if (game.GameTitle == "Skyward")
                {
                    Require(layout.Home.parent == game.WorldFrame && layout.Scenery.parent != game.WorldFrame, "Skyward home/scenery ascent roots are mixed.");
                    var parent = layout.Scenery.parent;
                    var before = parent.localPosition;
                    var home = layout.Home.position; var scenery = layout.Scenery.position;
                    parent.localPosition += Vector3.down * 2;
                    Require(Vector3.Distance(layout.Home.position, home) < 0.0001f && Vector3.Distance(layout.Scenery.position, scenery) > 1.9f,
                        "Skyward scenery movement also moved the home.");
                    parent.localPosition = before;
                }
                string errors = SessionState.GetString(Key + "Errors", "");
                Require(string.IsNullOrEmpty(errors), errors);
                Finish(true, null, game.Targets.Count, layout.Home.GetComponentsInChildren<Renderer>(true).Length,
                    layout.Scenery.GetComponentsInChildren<Renderer>(true).Length);
            }
            catch (Exception exception) { Finish(false, exception.ToString()); }
        }
        static void CheckParts(SkyEnvironmentLayout layout)
        {
            CheckPart(layout.Home, HomePosition, HomeRotation, HomeScale);
            CheckPart(layout.Scenery, SceneryPosition, SceneryRotation, SceneryScale);
        }
        static void CheckPart(Transform part, Vector3 position, Quaternion rotation, Vector3 scale)
        {
            Require(Vector3.Distance(part.localPosition, position) < 0.0001f && Quaternion.Angle(part.localRotation, rotation) < 0.01f &&
                Vector3.Distance(part.localScale, scale) < 0.0001f, "An authored part transform was normalized or reset.");
            var marker = part.Find("Authoring check marker");
            Require(marker && Vector3.Distance(marker.localPosition, MarkerPosition) < 0.0001f, "A child placement changed.");
            Require(part.GetComponentsInChildren<Renderer>(true).Length > 0, "Authored decoration is empty.");
        }
        static void Log(string message, string trace, LogType type)
        {
            // Unity 6000's batch-only asset search index can throw while entering
            // Play mode. Keep that diagnostic separate from game/runtime errors.
            if (message.StartsWith("ArgumentOutOfRangeException", StringComparison.Ordinal) &&
                trace.IndexOf("UnityEditor.Search.SearchDatabase", StringComparison.Ordinal) >= 0)
            {
                SessionState.SetInt(Key + "EditorSearchErrors", SessionState.GetInt(Key + "EditorSearchErrors", 0) + 1);
                return;
            }
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                SessionState.SetString(Key + "Errors", SessionState.GetString(Key + "Errors", "") + message + "\n");
        }
        static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
        static void Finish(bool passed, string error, int targets = 0, int homeRenderers = 0, int sceneryRenderers = 0)
        {
            string output = SessionState.GetString(Key + "Output", "Logs/environment-play.json");
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            File.WriteAllText(output, JsonUtility.ToJson(new Evidence { Game = SessionState.GetString(Key + "Game", ""), Passed = passed,
                Error = error, Targets = targets, HomeRenderers = homeRenderers, SceneryRenderers = sceneryRenderers,
                EditorSearchErrors = SessionState.GetInt(Key + "EditorSearchErrors", 0) }, true));
            SessionState.SetBool(Key + "Passed", passed); SessionState.SetInt(Key + "Phase", 2);
            if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
            else Exit(passed ? 0 : 1);
        }
        static void Exit(int code)
        {
            SessionState.SetBool(Key + "Active", false); SessionState.EraseInt(Key + "Frames");
            EditorApplication.update -= Tick; Application.logMessageReceived -= Log;
            EditorApplication.Exit(code);
        }
        static string Argument(string key)
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, key); return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
        }
        [Serializable] class Evidence { public string Game, Error; public bool Passed; public int Targets, HomeRenderers, SceneryRenderers, EditorSearchErrors; }
    }
}
