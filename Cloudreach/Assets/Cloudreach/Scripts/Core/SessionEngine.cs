using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Cloudreach
{
    /// <summary>
    /// Authoritative single-threaded session state. The caller supplies elapsed monotonic seconds,
    /// calls Tick before interaction, and treats Record/Find results as read-only observations.
    /// Source settings and spawn DTOs are copied; all mutations after finalization are rejected.
    /// </summary>
    public sealed class SessionEngine
    {
        public CloudreachSession Record { get; private set; }
        public bool IsRunning => Record != null && !Record.IsFinalized;
        public SessionStats Stats => SessionStats.From(Record);
        private readonly Dictionary<string, CloudResult> clouds = new Dictionary<string, CloudResult>();
        private const int EventLimit = 100000;
        private double elapsed;
        private double deadline;
        private SelectionMode selectionMode;
        private float dwellDuration;

        public CloudreachSession Start(ResolvedSettings settings, CalibrationSnapshot calibration, DateTime utc, string inputSource)
        {
            if (IsRunning) throw new InvalidOperationException("End the current session before starting another.");
            ConfigurationResolver.Validate(settings);
            if (calibration == null) throw new ArgumentNullException(nameof(calibration));
            ValidatePose(calibration.Position, calibration.Rotation);
            clouds.Clear(); elapsed = 0;
            ResolvedSettings snapshot = settings.Clone();
            CalibrationSnapshot captured = CloudreachSerialization.Clone(calibration);
            captured.Rotation = captured.Rotation.normalized;
            captured.Offset = snapshot.LocalOffset; captured.Posture = snapshot.Posture;
            deadline = snapshot.SessionDuration; selectionMode = snapshot.SelectionMode; dwellDuration = snapshot.DwellDuration;
            Record = new CloudreachSession
            {
                SessionId = Guid.NewGuid().ToString("N"), ParticipantId = snapshot.ParticipantId,
                StartedAtUtc = utc.ToUniversalTime(), ConfiguredDuration = deadline, ActualElapsedDuration = 0,
                InputSource = string.IsNullOrWhiteSpace(inputSource) ? "Unknown" : inputSource,
                Calibration = captured, ResolvedSettings = snapshot,
                RequestedSettings = snapshot.RequestedSettings
            };
            Append("SessionStarted", 0, null, new Dictionary<string, object> { ["InputSource"] = Record.InputSource });
            Append("Calibration", 0, null, new Dictionary<string, object> { ["Pose"] = CloudreachSerialization.Clone(captured) });
            Append("SettingsSnapshot", 0, null, new Dictionary<string, object> { ["Resolved"] = snapshot.Clone() });
            return Record;
        }

        public CloudResult Find(string id) => id != null && clouds.TryGetValue(id, out CloudResult cloud) ? cloud : null;

        public bool Spawn(CloudResult record, double timestamp)
        {
            if (!Advance(timestamp)) return false;
            if (record == null) throw new ArgumentNullException(nameof(record));
            if (string.IsNullOrWhiteSpace(record.CloudId)) throw new ArgumentException("A unique cloud ID is required.");
            if (clouds.ContainsKey(record.CloudId)) throw new ArgumentException("Cloud ID already exists in this session.");
            if (!Record.ResolvedSettings.Zones.Contains(record.Zone)) throw new ArgumentException("Cloud zone is not enabled.");
            if (clouds.Values.Count(c => c.Outcome == CloudOutcome.Active) >= Record.ResolvedSettings.MaxActiveTargets) return false;
            var cloud = new CloudResult
            {
                CloudId = record.CloudId, Zone = record.Zone, SpawnTimestamp = elapsed,
                SpawnWorldPosition = record.SpawnWorldPosition, SpawnLocalPosition = record.SpawnLocalPosition,
                FlightEndLocalPosition = record.FlightEndLocalPosition, FlightDuration = record.FlightDuration,
                VisualEntranceDuration = record.VisualEntranceDuration, VisualSpawnTimestamp = record.VisualSpawnTimestamp,
                ApproachStartLocalPosition = record.ApproachStartLocalPosition, ApproachDuration = record.ApproachDuration,
                DepartureEndLocalPosition = record.DepartureEndLocalPosition, DepartureDuration = record.DepartureDuration,
                RelativeDirection = record.RelativeDirection, Scale = record.Scale > 0 ? record.Scale : Record.ResolvedSettings.TargetScale,
                Lifetime = record.Lifetime > 0 ? record.Lifetime : Record.ResolvedSettings.TargetLifetime,
                DriftSpeed = record.DriftSpeed, DriftDirection = record.DriftDirection
            };
            if (!ConfigurationResolver.Finite(cloud.Scale) || !ConfigurationResolver.Finite(cloud.Lifetime) ||
                !ConfigurationResolver.Finite(cloud.DriftSpeed) || cloud.DriftSpeed < 0)
                throw new ArgumentException("Cloud scale, lifetime and speed must be finite and valid.");
            ValidateVector(cloud.SpawnWorldPosition); ValidateVector(cloud.SpawnLocalPosition); ValidateVector(cloud.RelativeDirection);
            clouds.Add(cloud.CloudId, cloud); Record.CloudResults.Add(cloud);
            Append("CloudSpawned", elapsed, cloud.CloudId, new Dictionary<string, object>
            {
                ["Zone"] = cloud.Zone.ToString(), ["WorldPosition"] = cloud.SpawnWorldPosition,
                ["LocalPosition"] = cloud.SpawnLocalPosition, ["Scale"] = cloud.Scale, ["Lifetime"] = cloud.Lifetime,
                ["ActiveTargetCount"] = clouds.Values.Count(c => c.Outcome == CloudOutcome.Active)
            });
            return true;
        }

        public bool TargetEnter(string id, double timestamp)
        {
            if (!Advance(timestamp)) return false;
            CloudResult cloud = Find(id);
            if (cloud == null || cloud.Outcome != CloudOutcome.Active || cloud.IsTargeted) return false;
            // The MVP has one configured ray: moving to another target ends the previous interval.
            foreach (CloudResult other in clouds.Values.Where(c => c.IsTargeted).ToArray()) CloseHover(other, elapsed);
            cloud.CurrentTargetingSince = elapsed; cloud.TargetingAttempts++;
            if (!cloud.FirstTargetTimestamp.HasValue)
            {
                cloud.FirstTargetTimestamp = elapsed;
                cloud.TimeToFirstTarget = elapsed - cloud.SpawnTimestamp;
            }
            Append("CloudTargeted", elapsed, id);
            return true;
        }

        public bool TargetExit(string id, double timestamp)
        {
            if (!Advance(timestamp)) return false;
            CloudResult cloud = Find(id);
            if (cloud == null || !cloud.IsTargeted) return false;
            CloseHover(cloud, elapsed); return true;
        }

        public bool TrySelect(string id, SelectionMethod method, double timestamp)
        {
            if (!Advance(timestamp)) return false;
            CloudResult cloud = Find(id);
            if (cloud == null || cloud.Outcome != CloudOutcome.Active || !cloud.IsTargeted) return false;
            if (!Enum.IsDefined(typeof(SelectionMethod), method)) return false;
            if (selectionMode == SelectionMode.Trigger && method != SelectionMethod.Trigger ||
                selectionMode == SelectionMode.Dwell && method != SelectionMethod.Dwell) return false;
            if (method == SelectionMethod.Dwell && elapsed - cloud.CurrentTargetingSince.Value + 0.0000001 < dwellDuration) return false;
            CloseHover(cloud, elapsed);
            cloud.Outcome = CloudOutcome.Selected; cloud.SelectedTimestamp = elapsed; cloud.EndTimestamp = elapsed;
            cloud.SelectionMethod = method; cloud.TimeToSelection = elapsed - cloud.SpawnTimestamp;
            cloud.FirstTargetToSelection = cloud.FirstTargetTimestamp.HasValue ? elapsed - cloud.FirstTargetTimestamp.Value : (double?)null;
            Append("CloudSelected", elapsed, id, new Dictionary<string, object> { ["SelectionMethod"] = method.ToString() });
            return true;
        }

        public void Tick(double timestamp) => Advance(timestamp);

        public bool End(double timestamp, string reason = "ManualStop")
        {
            if (!IsRunning) return false;
            CheckTime(timestamp);
            if (timestamp >= deadline) Finish(deadline, "SessionTimeElapsed");
            else Finish(timestamp, string.IsNullOrWhiteSpace(reason) ? "ManualStop" : reason);
            return true;
        }

        public bool Log(string type, double timestamp, Dictionary<string, object> metadata = null, string cloudId = null)
        {
            if (!Advance(timestamp)) return false;
            Append(type, elapsed, cloudId, metadata); return true;
        }

        public bool AddPoseSample(PoseSample sample, int maxSamples = 20000)
        {
            if (sample == null) throw new ArgumentNullException(nameof(sample));
            if (!Advance(sample.Timestamp)) return false;
            Record.Telemetry.SampleLimit = Math.Max(0, maxSamples);
            if (Record.PoseSamples.Count >= maxSamples)
            {
                Record.Telemetry.DroppedSamples++;
                return false;
            }
            // These fields are values/strings only; copying avoids later recorder mutation.
            var copy = new PoseSample
            {
                Timestamp = elapsed, InputSource = sample.InputSource ?? Record.InputSource, ControllerSide = sample.ControllerSide,
                HeadTracked = sample.HeadTracked, ControllerTracked = sample.ControllerTracked, ControllerConnected = sample.ControllerConnected,
                HeadPosition = sample.HeadTracked ? sample.HeadPosition : null, HeadRotation = sample.HeadTracked ? sample.HeadRotation : null,
                ControllerPosition = sample.ControllerTracked ? sample.ControllerPosition : null,
                ControllerRotation = sample.ControllerTracked ? sample.ControllerRotation : null,
                PointerOrigin = sample.ControllerTracked ? sample.PointerOrigin : null,
                PointerDirection = sample.ControllerTracked ? sample.PointerDirection : null,
                HitPosition = sample.ControllerTracked ? sample.HitPosition : null,
                HitCloudId = sample.ControllerTracked ? sample.HitCloudId : null,
                DwellProgress = sample.ControllerTracked ? sample.DwellProgress : 0,
                TriggerPressed = sample.TriggerPressed, ActiveTargetCount = clouds.Values.Count(c => c.Outcome == CloudOutcome.Active),
                TargetPositions = sample.TargetPositions == null ? new Dictionary<string, Vector3>() : new Dictionary<string, Vector3>(sample.TargetPositions)
            };
            Record.PoseSamples.Add(copy); Record.Telemetry.CapturedSamples = Record.PoseSamples.Count;
            Record.Telemetry.PoseAvailability = "Captured; inspect per-sample validity flags";
            return true;
        }

        private bool Advance(double timestamp)
        {
            if (!IsRunning) return false;
            CheckTime(timestamp);
            // Deadline is checked before any target expiry: late callbacks cannot backdate outcomes.
            if (timestamp >= deadline) { Finish(deadline, "SessionTimeElapsed"); return false; }
            elapsed = timestamp; Record.ActualElapsedDuration = elapsed;
            foreach (CloudResult cloud in clouds.Values.Where(c => c.Outcome == CloudOutcome.Active && elapsed - c.SpawnTimestamp >= c.Lifetime).ToArray())
            {
                CloseHover(cloud, elapsed); cloud.Outcome = CloudOutcome.Expired; cloud.EndTimestamp = elapsed;
                Append("CloudExpired", elapsed, cloud.CloudId);
            }
            return true;
        }

        private void Finish(double cutoff, string reason)
        {
            elapsed = cutoff; Record.ActualElapsedDuration = cutoff;
            foreach (CloudResult cloud in clouds.Values.Where(c => c.Outcome == CloudOutcome.Active).ToArray())
            {
                CloseHover(cloud, cutoff); cloud.Outcome = CloudOutcome.Cancelled; cloud.EndTimestamp = cutoff; cloud.CancellationReason = reason;
                Append("CloudCancelled", cutoff, cloud.CloudId, new Dictionary<string, object> { ["Reason"] = reason });
            }
            Record.EndReason = reason;
            // Wall-clock metadata is anchored at start; all measured durations use only elapsed seconds.
            Record.EndedAtUtc = Record.StartedAtUtc.AddSeconds(cutoff);
            Append("SessionEnded", cutoff, null, new Dictionary<string, object> { ["Reason"] = reason });
            Record.IsFinalized = true;
        }

        private void CloseHover(CloudResult cloud, double timestamp)
        {
            if (!cloud.CurrentTargetingSince.HasValue) return;
            double duration = Math.Max(0, timestamp - cloud.CurrentTargetingSince.Value);
            cloud.CumulativeTargetingTime += duration; cloud.CurrentTargetingSince = null;
            Append("CloudUntargeted", timestamp, cloud.CloudId, new Dictionary<string, object> { ["IntervalDuration"] = duration });
        }

        private void Append(string type, double timestamp, string id = null, Dictionary<string, object> metadata = null)
        {
            if (Record.SessionEvents.Count >= EventLimit) { Record.Telemetry.DroppedEvents++; return; }
            Record.SessionEvents.Add(new SessionEvent
            {
                Type = type, Timestamp = timestamp, CloudId = id,
                Metadata = metadata == null ? new Dictionary<string, object>() : new Dictionary<string, object>(metadata)
            });
        }

        private void CheckTime(double timestamp)
        {
            if (!ConfigurationResolver.Finite(timestamp) || timestamp < 0 || timestamp < elapsed)
                throw new ArgumentOutOfRangeException(nameof(timestamp), "Session time must be finite, nonnegative and monotonic.");
        }
        private static void ValidateVector(Vector3 position)
        {
            if (!ConfigurationResolver.Finite(position.x) || !ConfigurationResolver.Finite(position.y) || !ConfigurationResolver.Finite(position.z))
                throw new ArgumentException("Position/direction must be finite.");
        }
        private static void ValidatePose(Vector3 position, Quaternion rotation)
        {
            ValidateVector(position);
            if (!ConfigurationResolver.Finite(rotation.x) || !ConfigurationResolver.Finite(rotation.y) ||
                !ConfigurationResolver.Finite(rotation.z) || !ConfigurationResolver.Finite(rotation.w) ||
                rotation.x * rotation.x + rotation.y * rotation.y + rotation.z * rotation.z + rotation.w * rotation.w < 0.0001f)
                throw new ArgumentException("Calibration requires a valid full-pose rotation.");
        }
    }
}
