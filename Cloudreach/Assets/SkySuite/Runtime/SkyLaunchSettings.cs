using System;
using System.Text.RegularExpressions;
using Cloudreach;
using Newtonsoft.Json.Linq;

namespace SkySuite
{
    public sealed class CloudreachOptions
    {
        public static readonly string[] Directions = { "Both", "FromLeft", "FromRight", "FromTop", "FromBottom" };
        public float Speed = 0.12f, Size = 1;
        public bool RandomSpeed = true;
        public float MinSpeed = 0.5f, MaxSpeed = 1.0f;
        public int Count = 64;
        public string Tint = "#F5F6E8", Direction = "Both";
        public bool ShowPlayerScore = true;
        public bool CloudRotation;
        public bool StaggeredCloudArrivals = true;

        public CloudreachOptions Copy() => (CloudreachOptions)MemberwiseClone();
        public void CopyFrom(CloudreachOptions source)
        {
            Speed = source.Speed; Size = source.Size; Count = source.Count;
            RandomSpeed = source.RandomSpeed; MinSpeed = source.MinSpeed; MaxSpeed = source.MaxSpeed;
            Tint = source.Tint; Direction = source.Direction; ShowPlayerScore = source.ShowPlayerScore;
            CloudRotation = source.CloudRotation;
            StaggeredCloudArrivals = source.StaggeredCloudArrivals;
        }
    }

    /// <summary>Validated settings shared by launch files and between-session commands.</summary>
    public sealed class SkyLaunchSettings
    {
        // Unity cannot represent every whole unit above this value in a float.
        public const float MaximumScalarTuning = 1 << 24;
        public const int MaximumCloudreachCloudCount = 512;
        public float DurationSeconds, DwellSeconds, AudioVolume;
        public int Difficulty, InputMode, AudioChoice;
        public bool LeftController, AscentEnabled, ShowConfigurationDebug, RoundTimerEnabled, CapturePoses;
        public bool ShowPlayerTimer;
        public string ParticipantCode;
        public bool UseCloudSpawnBoxes;
        public CloudPosture Posture;
        public CloudreachOptions CloudOptions;

        public static SkyLaunchSettings Resolve(SkyGameBase game, JObject values)
        {
            var settings = new SkyLaunchSettings
            {
                DurationSeconds = game.SessionDuration,
                RoundTimerEnabled = game.RoundTimerEnabled,
                ShowPlayerTimer = game.ShowPlayerTimer,
                UseCloudSpawnBoxes = game.UseCloudSpawnBoxes,
                CapturePoses = game.CapturePoses,
                ParticipantCode = game.ParticipantCode ?? string.Empty,
                DwellSeconds = game.DwellSeconds,
                Difficulty = game.Difficulty,
                InputMode = game.InputMode,
                LeftController = game.Input.UseLeftController,
                Posture = game.Posture,
                AudioChoice = game.Audio.Choice,
                AudioVolume = game.Audio.Volume,
                AscentEnabled = game.AscentSetting,
                ShowConfigurationDebug = game.ShowConfigurationDebug,
                CloudOptions = game.CloudOptions?.Copy()
            };
            settings.DurationSeconds = Number(values, "durationSeconds", settings.DurationSeconds, 10, MaximumScalarTuning);
            settings.RoundTimerEnabled = Boolean(values, "roundTimerEnabled", settings.RoundTimerEnabled);
            settings.ShowPlayerTimer = Boolean(values, "showPlayerTimer", settings.ShowPlayerTimer);
            settings.UseCloudSpawnBoxes = Boolean(values, "useCloudSpawnBoxes", settings.UseCloudSpawnBoxes);
            settings.CapturePoses = Boolean(values, "capturePoses", settings.CapturePoses);
            settings.ParticipantCode = ReadParticipantCode(values, settings.ParticipantCode);
            settings.DwellSeconds = Number(values, "dwellSeconds", settings.DwellSeconds, game.MinimumDwellSeconds, MaximumScalarTuning);
            settings.Difficulty = Integer(values, "difficulty", settings.Difficulty, 0, 2);
            settings.InputMode = Integer(values, "inputMode", settings.InputMode, 0, 2);
            settings.LeftController = Boolean(values, "leftController", settings.LeftController);
            settings.AudioChoice = Integer(values, "audioChoice", settings.AudioChoice, 0, SoothingAudio.Labels.Length - 1);
            settings.AudioVolume = Number(values, "audioVolume", settings.AudioVolume, 0, 1);
            settings.ShowConfigurationDebug = Boolean(values, "showConfigurationDebug", settings.ShowConfigurationDebug);
            if (values["posture"] != null)
            {
                var token = values["posture"];
                if (token.Type != JTokenType.String ||
                    !Enum.TryParse((string)token, false, out CloudPosture posture) ||
                    !Enum.IsDefined(typeof(CloudPosture), posture))
                    throw new ArgumentException("Unknown posture.");
                if (game.LyingOnly ? posture != CloudPosture.LyingDown : posture == CloudPosture.LyingDown)
                    throw new ArgumentException("This posture is not supported by " + game.GameTitle + ".");
                settings.Posture = posture;
            }
            if (values["ascentEnabled"] != null)
            {
                if (!game.SupportsAscent) throw new ArgumentException("This game does not have an ascent setting.");
                settings.AscentEnabled = Boolean(values, "ascentEnabled", settings.AscentEnabled);
            }
            string[] cloudKeys = { "cloudSpeed", "cloudRandomSpeed", "cloudMinSpeed", "cloudMaxSpeed",
                "cloudSize", "cloudCount", "cloudTint", "cloudDirection", "showPlayerScore", "cloudRotation", "staggeredCloudArrivals" };
            if (settings.CloudOptions == null)
            {
                foreach (string key in cloudKeys)
                    if (values[key] != null) throw new ArgumentException(key + " is only supported by Cloudreach.");
            }
            else
            {
                var clouds = settings.CloudOptions;
                clouds.Speed = Number(values, "cloudSpeed", clouds.Speed, 0.02f, MaximumScalarTuning);
                clouds.RandomSpeed = Boolean(values, "cloudRandomSpeed", clouds.RandomSpeed);
                clouds.MinSpeed = Number(values, "cloudMinSpeed", clouds.MinSpeed, 0.02f, MaximumScalarTuning);
                clouds.MaxSpeed = Number(values, "cloudMaxSpeed", clouds.MaxSpeed, 0.02f, MaximumScalarTuning);
                if (clouds.MinSpeed > clouds.MaxSpeed)
                    throw new ArgumentException("Minimum cloud speed must be at or below the maximum cloud speed.");
                clouds.Size = Number(values, "cloudSize", clouds.Size, 0.4f, MaximumScalarTuning);
                clouds.Count = Integer(values, "cloudCount", clouds.Count, 4, MaximumCloudreachCloudCount);
                clouds.ShowPlayerScore = Boolean(values, "showPlayerScore", clouds.ShowPlayerScore);
                clouds.CloudRotation = Boolean(values, "cloudRotation", clouds.CloudRotation);
                clouds.StaggeredCloudArrivals = Boolean(values, "staggeredCloudArrivals", clouds.StaggeredCloudArrivals);
                if (values["cloudTint"] != null)
                {
                    var token = values["cloudTint"];
                    string tint = token.Type == JTokenType.String ? (string)token : null;
                    if (tint == null || tint.Length != 7 || tint[0] != '#')
                        throw new ArgumentException("cloudTint must use #RRGGBB format.");
                    for (int i = 1; i < tint.Length; i++)
                        if (!Uri.IsHexDigit(tint[i])) throw new ArgumentException("cloudTint must use #RRGGBB format.");
                    clouds.Tint = tint.ToUpperInvariant();
                }
                if (values["cloudDirection"] != null)
                {
                    var token = values["cloudDirection"];
                    string direction = token.Type == JTokenType.String ? (string)token : null;
                    if (Array.IndexOf(CloudreachOptions.Directions, direction) < 0)
                        throw new ArgumentException("Unknown cloud entry direction.");
                    clouds.Direction = direction;
                }
                // Cloudreach now has an explicit speed instead of a difficulty speed preset.
                settings.Difficulty = 0;
            }
            return settings;
        }

        static float Number(JObject values, string name, float fallback, float minimum, float maximum)
        {
            var token = values[name];
            if (token == null) return fallback;
            if (token.Type != JTokenType.Integer && token.Type != JTokenType.Float)
                throw new ArgumentException(name + " must be a number.");
            double value = (double)token;
            if (double.IsNaN(value) || double.IsInfinity(value) || value < minimum || value > maximum)
                throw new ArgumentException(name + " must be between " + minimum + " and " + maximum + ".");
            return (float)value;
        }

        static int Integer(JObject values, string name, int fallback, int minimum, int maximum)
        {
            var token = values[name];
            if (token == null) return fallback;
            if (token.Type != JTokenType.Integer) throw new ArgumentException(name + " must be an integer.");
            long value = (long)token;
            if (value < minimum || value > maximum)
                throw new ArgumentException(name + " is outside its supported range.");
            return (int)value;
        }

        internal static bool Boolean(JObject values, string name, bool fallback)
        {
            var token = values[name];
            if (token == null) return fallback;
            if (token.Type != JTokenType.Boolean) throw new ArgumentException(name + " must be true or false.");
            return (bool)token;
        }

        static string ReadParticipantCode(JObject values, string fallback)
        {
            var token = values["participantCode"];
            if (token == null)
            {
                return fallback;
            }

            var code = token.Type == JTokenType.String ? (string)token : null;
            if (code == null || !Regex.IsMatch(code, @"\A[A-Za-z0-9_-]{0,32}\z"))
            {
                throw new ArgumentException("participantCode must be blank or contain up to 32 letters, numbers, hyphens or underscores.");
            }
            return code;
        }

        public static JObject Snapshot(SkyGameBase game)
        {
            var settings = new JObject
            {
                ["durationSeconds"] = game.SessionDuration,
                ["roundTimerEnabled"] = game.RoundTimerEnabled,
                ["showPlayerTimer"] = game.ShowPlayerTimer,
                ["useCloudSpawnBoxes"] = game.UseCloudSpawnBoxes,
                ["capturePoses"] = game.CapturePoses,
                ["participantCode"] = game.ParticipantCode ?? string.Empty,
                ["dwellSeconds"] = game.DwellSeconds,
                ["difficulty"] = game.Difficulty,
                ["inputMode"] = game.InputMode,
                ["leftController"] = game.Input.UseLeftController,
                ["posture"] = game.Posture.ToString(),
                ["audioChoice"] = game.Audio.Choice,
                ["audioVolume"] = game.Audio.Volume,
                ["showConfigurationDebug"] = game.ShowConfigurationDebug
            };
            if (game.SupportsAscent) settings["ascentEnabled"] = game.AscentSetting;
            if (game.CloudOptions != null)
            {
                var clouds = game.CloudOptions;
                settings["cloudSpeed"] = clouds.Speed;
                settings["cloudRandomSpeed"] = clouds.RandomSpeed;
                settings["cloudMinSpeed"] = clouds.MinSpeed;
                settings["cloudMaxSpeed"] = clouds.MaxSpeed;
                settings["cloudSize"] = clouds.Size;
                settings["cloudCount"] = clouds.Count;
                settings["cloudTint"] = clouds.Tint;
                settings["cloudDirection"] = clouds.Direction;
                settings["showPlayerScore"] = clouds.ShowPlayerScore;
                settings["cloudRotation"] = clouds.CloudRotation;
                settings["staggeredCloudArrivals"] = clouds.StaggeredCloudArrivals;
            }
            return settings;
        }
    }
}
