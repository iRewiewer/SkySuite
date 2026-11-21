using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Cloudreach
{
    [Serializable]
    public sealed class CalibrationSnapshot
    {
        public Vector3 Position;
        public Quaternion Rotation = Quaternion.identity;
        public Vector3 Offset;
        public CloudPosture Posture = CloudPosture.LyingDown;
        public DateTime CapturedAtUtc;
        public string CoordinateConvention = "Unity world meters; calibrated +Z forward, +X right, +Y up; positive horizontal right, positive vertical up; degrees; quaternion x,y,z,w.";
        [JsonIgnore] public Vector3 AnchorPosition => Position + Rotation * Offset;
        public Vector3 ToWorld(Vector3 local) => AnchorPosition + Rotation * local;
        public Vector3 ToLocal(Vector3 world) => Quaternion.Inverse(Rotation) * (world - AnchorPosition);

        public static CalibrationSnapshot Capture(Vector3 position, Quaternion rotation, Vector3 offset, CloudPosture posture, DateTime utc)
        {
            return new CalibrationSnapshot { Position = position, Rotation = rotation.normalized, Offset = offset, Posture = posture, CapturedAtUtc = utc.ToUniversalTime() };
        }
    }

    [Serializable]
    public sealed class CloudResult
    {
        public string CloudId;
        public CloudZone Zone;
        public double SpawnTimestamp;
        public double? FirstTargetTimestamp, SelectedTimestamp, EndTimestamp;
        public CloudOutcome Outcome = CloudOutcome.Active;
        public string CancellationReason;
        public SelectionMethod? SelectionMethod;
        public double? TimeToSelection, TimeToFirstTarget, FirstTargetToSelection;
        public double CumulativeTargetingTime;
        public int TargetingAttempts;
        public double? CurrentTargetingSince;
        public Vector3 SpawnWorldPosition, SpawnLocalPosition, RelativeDirection;
        public float Scale, Lifetime, DriftSpeed;
        public Vector3 FlightEndLocalPosition;
        public float FlightDuration, VisualEntranceDuration;
        public double VisualSpawnTimestamp;
        public Vector3 ApproachStartLocalPosition, DepartureEndLocalPosition;
        public float ApproachDuration, DepartureDuration;
        public Vector3 DriftDirection;
        [JsonIgnore] public bool IsTargeted => CurrentTargetingSince.HasValue;
    }

    [Serializable]
    public sealed class SessionEvent
    {
        public string Type, CloudId;
        public double Timestamp;
        public Dictionary<string, object> Metadata = new Dictionary<string, object>();
    }

    [Serializable]
    public sealed class PoseSample
    {
        public double Timestamp;
        public string InputSource, ControllerSide;
        public bool HeadTracked, ControllerTracked, ControllerConnected;
        public Vector3? HeadPosition, ControllerPosition, PointerOrigin, PointerDirection, HitPosition;
        public Quaternion? HeadRotation, ControllerRotation;
        public string HitCloudId;
        public float DwellProgress;
        public bool TriggerPressed;
        public int ActiveTargetCount;
        public Dictionary<string, Vector3> TargetPositions = new Dictionary<string, Vector3>();
    }

    [Serializable]
    public sealed class TelemetryMetadata
    {
        public double RequestedHz = 20;
        public int CapturedSamples, DroppedSamples;
        public int SampleLimit = 20000;
        public int DroppedEvents;
        public string CoordinateFrame = "UnityWorldMeters";
        public string PoseAvailability = "Not sampled";
        public string CaptureNote = "Raw task observations; no anatomical or clinical interpretation.";
    }

    [Serializable]
    public sealed class CloudreachSession
    {
        public string SchemaVersion = "1.1";
        public string SessionId, ParticipantId;
        public DateTime StartedAtUtc;
        public DateTime? EndedAtUtc;
        public string EndReason;
        public double ConfiguredDuration, ActualElapsedDuration;
        public string InputSource;
        public Dictionary<string, string> RuntimeAndBuildInfo = new Dictionary<string, string>();
        public CalibrationSnapshot Calibration;
        public ResolvedSettings ResolvedSettings;
        public RequestedSettingsSnapshot RequestedSettings;
        public List<CloudResult> CloudResults = new List<CloudResult>();
        public List<SessionEvent> SessionEvents = new List<SessionEvent>();
        public List<PoseSample> PoseSamples = new List<PoseSample>();
        public TelemetryMetadata Telemetry = new TelemetryMetadata();
        public bool IsFinalized;
    }

    [Serializable]
    public sealed class TimingSummary
    {
        public int Count;
        public double? Mean, Minimum, Maximum;
        public static TimingSummary From(IEnumerable<double> source)
        {
            double[] values = source.Where(ConfigurationResolver.Finite).ToArray();
            return new TimingSummary
            {
                Count = values.Length, Mean = values.Length == 0 ? (double?)null : values.Average(),
                Minimum = values.Length == 0 ? (double?)null : values.Min(), Maximum = values.Length == 0 ? (double?)null : values.Max()
            };
        }
    }

    [Serializable]
    public sealed class OutcomeSummary
    {
        public int SelectedCount, ExpiredCount, CancelledCount, ActiveCount, TotalSpawned;
        public double? AccuracyPercent;
        public static OutcomeSummary From(IEnumerable<CloudResult> results)
        {
            var list = results.ToArray();
            var s = new OutcomeSummary
            {
                SelectedCount = list.Count(c => c.Outcome == CloudOutcome.Selected),
                ExpiredCount = list.Count(c => c.Outcome == CloudOutcome.Expired),
                CancelledCount = list.Count(c => c.Outcome == CloudOutcome.Cancelled),
                ActiveCount = list.Count(c => c.Outcome == CloudOutcome.Active), TotalSpawned = list.Length
            };
            int resolved = s.SelectedCount + s.ExpiredCount;
            s.AccuracyPercent = resolved == 0 ? (double?)null : 100.0 * s.SelectedCount / resolved;
            return s;
        }
    }

    [Serializable]
    public sealed class SessionStats
    {
        public int SelectedCount, ExpiredCount, MissedCount, CancelledCount, ActiveCount, TotalSpawned, TriggerSelections, DwellSelections;
        public double? AccuracyPercent, AverageTimeToSelection, FastestTimeToSelection, SlowestTimeToSelection, AverageTimeToFirstTarget;
        public double ElapsedTime, RemainingTime, TotalTargetingTime;
        public TimingSummary SelectionTiming, TriggerTiming, DwellTiming, AcquisitionTiming;
        public Dictionary<CloudZone, OutcomeSummary> ByZone = new Dictionary<CloudZone, OutcomeSummary>();

        public static SessionStats From(CloudreachSession record)
        {
            if (record == null) return new SessionStats();
            var outcomes = OutcomeSummary.From(record.CloudResults);
            var selected = record.CloudResults.Where(c => c.Outcome == CloudOutcome.Selected).ToArray();
            var s = new SessionStats
            {
                SelectedCount = outcomes.SelectedCount, ExpiredCount = outcomes.ExpiredCount, MissedCount = outcomes.ExpiredCount,
                CancelledCount = outcomes.CancelledCount, ActiveCount = outcomes.ActiveCount, TotalSpawned = outcomes.TotalSpawned,
                AccuracyPercent = outcomes.AccuracyPercent,
                TriggerSelections = selected.Count(c => c.SelectionMethod == SelectionMethod.Trigger),
                DwellSelections = selected.Count(c => c.SelectionMethod == SelectionMethod.Dwell),
                ElapsedTime = record.ActualElapsedDuration, RemainingTime = Math.Max(0, record.ConfiguredDuration - record.ActualElapsedDuration),
                SelectionTiming = TimingSummary.From(selected.Where(c => c.TimeToSelection.HasValue).Select(c => c.TimeToSelection.Value)),
                TriggerTiming = TimingSummary.From(selected.Where(c => c.SelectionMethod == SelectionMethod.Trigger && c.TimeToSelection.HasValue).Select(c => c.TimeToSelection.Value)),
                DwellTiming = TimingSummary.From(selected.Where(c => c.SelectionMethod == SelectionMethod.Dwell && c.TimeToSelection.HasValue).Select(c => c.TimeToSelection.Value)),
                AcquisitionTiming = TimingSummary.From(record.CloudResults.Where(c => c.TimeToFirstTarget.HasValue).Select(c => c.TimeToFirstTarget.Value)),
                TotalTargetingTime = record.CloudResults.Sum(c => c.CumulativeTargetingTime +
                    (c.CurrentTargetingSince.HasValue ? Math.Max(0, record.ActualElapsedDuration - c.CurrentTargetingSince.Value) : 0))
            };
            s.AverageTimeToSelection = s.SelectionTiming.Mean; s.FastestTimeToSelection = s.SelectionTiming.Minimum;
            s.SlowestTimeToSelection = s.SelectionTiming.Maximum; s.AverageTimeToFirstTarget = s.AcquisitionTiming.Mean;
            foreach (CloudZone zone in Enum.GetValues(typeof(CloudZone)))
                s.ByZone[zone] = OutcomeSummary.From(record.CloudResults.Where(c => c.Zone == zone));
            return s;
        }
    }

    public static class CloudreachSerialization
    {
        public static JsonSerializerSettings Settings => new JsonSerializerSettings
        {
            Formatting = Formatting.Indented, Culture = System.Globalization.CultureInfo.InvariantCulture,
            NullValueHandling = NullValueHandling.Include, DateTimeZoneHandling = DateTimeZoneHandling.Utc,
            Converters = new List<JsonConverter> { new StringEnumConverter(), new UnityPoseJsonConverter() }
        };
        public static string ToJson(object value) => JsonConvert.SerializeObject(value, Settings);
        public static T Clone<T>(T value) => value == null ? default : JsonConvert.DeserializeObject<T>(ToJson(value), Settings);

        private sealed class UnityPoseJsonConverter : JsonConverter
        {
            public override bool CanConvert(Type type)
            {
                Type underlying = Nullable.GetUnderlyingType(type) ?? type;
                return underlying == typeof(Vector3) || underlying == typeof(Quaternion);
            }
            public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
            {
                // Nullable<T> is boxed as either T or null. Intercept its declared contract too,
                // otherwise Json.NET traverses Unity's recursive normalized properties.
                if (value == null) { writer.WriteNull(); return; }
                writer.WriteStartObject();
                Vector3 v = value is Vector3 vector ? vector : new Vector3(((Quaternion)value).x, ((Quaternion)value).y, ((Quaternion)value).z);
                writer.WritePropertyName("x"); writer.WriteValue(v.x);
                writer.WritePropertyName("y"); writer.WriteValue(v.y);
                writer.WritePropertyName("z"); writer.WriteValue(v.z);
                if (value is Quaternion q) { writer.WritePropertyName("w"); writer.WriteValue(q.w); }
                writer.WriteEndObject();
            }
            public override object ReadJson(JsonReader reader, Type type, object existingValue, JsonSerializer serializer)
            {
                Type underlying = Nullable.GetUnderlyingType(type) ?? type;
                if (reader.TokenType == JsonToken.Null)
                {
                    if (Nullable.GetUnderlyingType(type) != null) return null;
                    throw new JsonSerializationException("A non-nullable Unity pose value cannot be null.");
                }
                var obj = JObject.Load(reader);
                float x = (float)obj["x"], y = (float)obj["y"], z = (float)obj["z"];
                if (underlying == typeof(Vector3)) return new Vector3(x, y, z);
                return new Quaternion(x, y, z, (float)obj["w"]);
            }
        }
    }
}
