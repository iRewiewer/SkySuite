using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Cloudreach
{
    [Serializable]
    public sealed class SettingsOverrides
    {
        public double? SessionDuration;
        public float? HorizontalMin, HorizontalMax, VerticalMin, VerticalMax, DistanceMin, DistanceMax;
        public float? TargetScale, TargetLifetime, SpawnDelay, DwellDuration, DriftSpeed;
        public int? MaxActiveTargets;
        public SelectionMode? SelectionMode;
        public CloudZone[] Zones;
        public string ParticipantId;
    }

    [Serializable]
    public sealed class RequestedSettingsSnapshot
    {
        public string PostureProfile, DifficultyProfile;
        public float PostureHorizontalMin, PostureHorizontalMax, PostureVerticalMin, PostureVerticalMax;
        public float PostureDistanceMin, PostureDistanceMax;
        public Vector3 PostureLocalOffset;
        public CloudZone[] PostureZones;
        public float PostureTargetScaleMultiplier, PostureLifetimeMultiplier, PostureSpeedMultiplier;
        public float DifficultyHorizontalMin, DifficultyHorizontalMax, DifficultyVerticalMin, DifficultyVerticalMax;
        public float DifficultyDistanceMin, DifficultyDistanceMax;
        public CloudZone[] DifficultyZones;
        public float DifficultyTargetScale, DifficultyTargetLifetime, DifficultySpawnDelay, DifficultyDwellDuration, DifficultyDriftSpeed;
        public int DifficultyMaxActiveTargets;
        public SelectionMode DifficultySelectionMode;
        public SettingsOverrides Overrides;
    }

    [Serializable]
    public sealed class ResolvedSettings
    {
        public CloudPosture Posture = CloudPosture.LyingDown;
        public string PostureName = "Lying down", DifficultyName = "Easy", ParticipantId = "";
        public double SessionDuration = 180;
        public float HorizontalMin = -18, HorizontalMax = 18, VerticalMin = -12, VerticalMax = 12;
        public float DistanceMin = 1.8f, DistanceMax = 2.2f;
        public Vector3 LocalOffset;
        public CloudZone[] Zones = (CloudZone[])Enum.GetValues(typeof(CloudZone));
        public float TargetScale = 0.38f, TargetLifetime = 12f, SpawnDelay = 0.65f, DwellDuration = 1.1f, DriftSpeed;
        public int MaxActiveTargets = 1;
        public SelectionMode SelectionMode = SelectionMode.Both;
        public RequestedSettingsSnapshot RequestedSettings;
        public List<string> Adjustments = new List<string>();

        public ResolvedSettings Clone() => CloudreachSerialization.Clone(this);
    }

    public static class ConfigurationResolver
    {
        public static ResolvedSettings Resolve(CloudreachPostureProfile posture, CloudreachDifficultyProfile difficulty,
            SettingsOverrides overrides = null)
        {
            if (posture == null || difficulty == null)
                throw new ArgumentException("A posture and difficulty profile are required.");
            var o = overrides ?? new SettingsOverrides();
            var s = new ResolvedSettings
            {
                Posture = posture.Posture, PostureName = posture.DisplayName, DifficultyName = difficulty.DisplayName,
                ParticipantId = o.ParticipantId ?? "", SessionDuration = o.SessionDuration ?? 180,
                HorizontalMin = o.HorizontalMin ?? difficulty.HorizontalMin,
                HorizontalMax = o.HorizontalMax ?? difficulty.HorizontalMax,
                VerticalMin = o.VerticalMin ?? difficulty.VerticalMin,
                VerticalMax = o.VerticalMax ?? difficulty.VerticalMax,
                DistanceMin = o.DistanceMin ?? difficulty.DistanceMin,
                DistanceMax = o.DistanceMax ?? difficulty.DistanceMax,
                LocalOffset = posture.LocalOffset,
                TargetScale = o.TargetScale ?? difficulty.TargetScale * posture.TargetScaleMultiplier,
                TargetLifetime = o.TargetLifetime ?? difficulty.TargetLifetime * posture.LifetimeMultiplier,
                SpawnDelay = o.SpawnDelay ?? difficulty.SpawnDelay,
                DwellDuration = o.DwellDuration ?? difficulty.DwellDuration,
                DriftSpeed = o.DriftSpeed ?? difficulty.DriftSpeed * posture.SpeedMultiplier,
                MaxActiveTargets = o.MaxActiveTargets ?? difficulty.MaxActiveTargets,
                SelectionMode = o.SelectionMode ?? difficulty.SelectionMode,
                RequestedSettings = new RequestedSettingsSnapshot
                {
                    PostureProfile = posture.DisplayName, DifficultyProfile = difficulty.DisplayName,
                    PostureHorizontalMin = posture.HorizontalMin, PostureHorizontalMax = posture.HorizontalMax,
                    PostureVerticalMin = posture.VerticalMin, PostureVerticalMax = posture.VerticalMax,
                    PostureDistanceMin = posture.DistanceMin, PostureDistanceMax = posture.DistanceMax,
                    PostureLocalOffset = posture.LocalOffset, PostureZones = CopyZones(posture.Zones),
                    PostureTargetScaleMultiplier = posture.TargetScaleMultiplier,
                    PostureLifetimeMultiplier = posture.LifetimeMultiplier, PostureSpeedMultiplier = posture.SpeedMultiplier,
                    DifficultyHorizontalMin = difficulty.HorizontalMin, DifficultyHorizontalMax = difficulty.HorizontalMax,
                    DifficultyVerticalMin = difficulty.VerticalMin, DifficultyVerticalMax = difficulty.VerticalMax,
                    DifficultyDistanceMin = difficulty.DistanceMin, DifficultyDistanceMax = difficulty.DistanceMax,
                    DifficultyZones = CopyZones(difficulty.Zones), DifficultyTargetScale = difficulty.TargetScale,
                    DifficultyTargetLifetime = difficulty.TargetLifetime, DifficultySpawnDelay = difficulty.SpawnDelay,
                    DifficultyDwellDuration = difficulty.DwellDuration, DifficultyDriftSpeed = difficulty.DriftSpeed,
                    DifficultyMaxActiveTargets = difficulty.MaxActiveTargets, DifficultySelectionMode = difficulty.SelectionMode,
                    Overrides = CloudreachSerialization.Clone(o)
                }
            };
            Intersect(ref s.HorizontalMin, ref s.HorizontalMax, posture.HorizontalMin, posture.HorizontalMax, "horizontal", s.Adjustments);
            Intersect(ref s.VerticalMin, ref s.VerticalMax, posture.VerticalMin, posture.VerticalMax, "vertical", s.Adjustments);
            Intersect(ref s.DistanceMin, ref s.DistanceMax, posture.DistanceMin, posture.DistanceMax, "distance", s.Adjustments);
            CloudZone[] requestedZones = o.Zones ?? difficulty.Zones;
            s.Zones = CopyZones(requestedZones).Intersect(CopyZones(posture.Zones)).Distinct().ToArray();
            if (s.Zones.Length != CopyZones(requestedZones).Distinct().Count())
                s.Adjustments.Add("Requested zones were restricted to the posture envelope.");
            Validate(s);
            return s;
        }

        public static void Validate(ResolvedSettings s)
        {
            if (s == null) throw new ArgumentNullException(nameof(s));
            ValidateRange(s.HorizontalMin, s.HorizontalMax, "horizontal");
            ValidateRange(s.VerticalMin, s.VerticalMax, "vertical");
            ValidateRange(s.DistanceMin, s.DistanceMax, "distance");
            if (s.HorizontalMin <= -180 || s.HorizontalMax >= 180 || s.VerticalMin <= -90 || s.VerticalMax >= 90)
                throw new ArgumentException("Angular ranges must remain within horizontal (-180,180), vertical (-90,90) degrees.");
            if (!Finite(s.SessionDuration) || s.SessionDuration <= 0 || s.DistanceMin <= 0 ||
                !Finite(s.TargetScale) || s.TargetScale <= 0 || !Finite(s.TargetLifetime) || s.TargetLifetime <= 0 ||
                !Finite(s.SpawnDelay) || s.SpawnDelay < 0 || !Finite(s.DwellDuration) || s.DwellDuration <= 0 ||
                !Finite(s.DriftSpeed) || s.DriftSpeed < 0 || s.MaxActiveTargets < 1)
                throw new ArgumentException("Duration, distance, scale, lifetime, dwell and target count must be positive; delay/speed cannot be negative.");
            if (s.Zones == null || s.Zones.Length == 0 || s.Zones.Any(z => !Enum.IsDefined(typeof(CloudZone), z)))
                throw new ArgumentException("At least one valid zone must remain inside the posture envelope.");
            if (!Enum.IsDefined(typeof(SelectionMode), s.SelectionMode)) throw new ArgumentException("Invalid selection mode.");
            if (!Finite(s.LocalOffset.x) || !Finite(s.LocalOffset.y) || !Finite(s.LocalOffset.z))
                throw new ArgumentException("The anchor offset must be finite.");
        }

        private static CloudZone[] CopyZones(CloudZone[] zones) => zones == null ? Array.Empty<CloudZone>() : (CloudZone[])zones.Clone();
        internal static bool Finite(double v) => !double.IsNaN(v) && !double.IsInfinity(v);
        private static void ValidateRange(float min, float max, string name)
        {
            if (!Finite(min) || !Finite(max) || min > max) throw new ArgumentException("Invalid " + name + " range.");
        }
        private static void Intersect(ref float min, ref float max, float permittedMin, float permittedMax, string name, List<string> adjustments)
        {
            ValidateRange(min, max, name + " requested"); ValidateRange(permittedMin, permittedMax, name + " permitted");
            float lo = Mathf.Max(min, permittedMin), hi = Mathf.Min(max, permittedMax);
            if (lo > hi) throw new ArgumentException("The requested " + name + " range does not overlap the posture envelope.");
            if (lo != min || hi != max) adjustments.Add("Clamped " + name + " range to the posture envelope.");
            min = lo; max = hi;
        }
    }

    public static class ZoneSampler
    {
        public static Vector3 SampleLocal(ResolvedSettings settings, CloudZone zone, float horizontal01, float vertical01, float distance01)
        {
            if (settings == null || settings.Zones == null || !Array.Exists(settings.Zones, z => z == zone))
                throw new ArgumentException("Zone is not enabled.");
            int index = (int)zone, column = index % 3, row = index / 3;
            float h = Mathf.Lerp(settings.HorizontalMin, settings.HorizontalMax, (column + Mathf.Clamp01(horizontal01)) / 3f) * Mathf.Deg2Rad;
            float v = Mathf.Lerp(settings.VerticalMin, settings.VerticalMax, (row + Mathf.Clamp01(vertical01)) / 3f) * Mathf.Deg2Rad;
            float distance = Mathf.Lerp(settings.DistanceMin, settings.DistanceMax, Mathf.Clamp01(distance01));
            // Positive horizontal points right; positive vertical points up. No Euler sign ambiguity.
            return new Vector3(Mathf.Sin(h) * Mathf.Cos(v), Mathf.Sin(v), Mathf.Cos(h) * Mathf.Cos(v)) * distance;
        }
    }
}
