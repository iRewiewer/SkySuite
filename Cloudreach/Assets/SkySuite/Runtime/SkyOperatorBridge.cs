using System;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace SkySuite
{
    /// <summary>Session commands used by the local launcher. Call on Unity's main thread.</summary>
    public sealed class SkyOperatorBridge : MonoBehaviour
    {
        public SkyGameBase Game;

        public string ApplyCommand(string json)
        {
            try
            {
                var command = JObject.Parse(json);
                string name = (string)command["command"];
                switch (name)
                {
                    case "state": break;
                    case "start":
                        if (!Game.CanStartSession) throw new InvalidOperationException("The game is not ready to start a session.");
                        Game.StartSession(); break;
                    case "pause":
                        if (!Game.IsPlaying) throw new InvalidOperationException("There is no playing session to pause.");
                        Game.PauseSession(); break;
                    case "resume":
                        if (Game.State != SkySessionState.Paused) throw new InvalidOperationException("There is no paused session to resume.");
                        if (Game.Input.IsXR && !Game.Input.HeadTracked) throw new InvalidOperationException("Wait for headset tracking before resuming.");
                        Game.ResumeSession(); break;
                    case "end":
                        if (!Game.IsPlaying && Game.State != SkySessionState.Paused)
                            throw new InvalidOperationException("There is no session to stop.");
                        Game.EndSession("OperatorEnded"); break;
                    case "calibrate":
                        if (!Game.CanConfigure || (Game.Input.IsXR && !Game.Input.HeadTracked))
                            throw new InvalidOperationException("Capture the resting view between sessions, with valid head tracking.");
                        Game.Calibrate(); break;
                    case "configure": Game.Configure(command); break;
                    case "audio":
                        var audio = new JObject();
                        if (command["choice"] != null) audio["audioChoice"] = command["choice"];
                        if (command["volume"] != null) audio["audioVolume"] = command["volume"];
                        Game.Configure(audio); break;
                    case "quit": Game.RequestQuit(); break;
                    default: throw new ArgumentException("Unknown command: " + name);
                }
                return GetStateJson();
            }
            catch (Exception exception)
            {
                return new JObject { ["ok"] = false, ["error"] = exception.Message }.ToString(Newtonsoft.Json.Formatting.None);
            }
        }

        public string GetStateJson()
        {
            return new JObject
            {
                ["ok"] = true,
                ["game"] = Game.GameTitle,
                ["state"] = Game.State.ToString(),
                ["score"] = Game.Score,
                ["elapsedSeconds"] = Game.SessionTime,
                ["worldSeconds"] = Game.WorldTime,
                ["worldTargets"] = Game.Targets.Count,
                ["worldReady"] = Game.WorldReady,
                ["finalizing"] = Game.Finalizing,
                ["canConfigure"] = Game.CanConfigure,
                ["canStart"] = Game.CanStartSession,
                ["canStop"] = Game.IsPlaying || Game.State == SkySessionState.Paused,
                ["headTracked"] = Game.Input && Game.Input.HeadTracked,
                ["isXR"] = Game.Input && Game.Input.IsXR,
                ["notice"] = Game.Notice,
                ["reportPath"] = Game.LastReportPath,
                ["settings"] = Game.Audio && Game.Input ? SkyLaunchSettings.Snapshot(Game) : null
            }.ToString(Newtonsoft.Json.Formatting.None);
        }
    }
}
