using System;
using UnityEngine;

namespace Cloudreach
{
    [CreateAssetMenu(menuName = "Cloudreach/Difficulty profile")]
    public sealed class CloudreachDifficultyProfile : ScriptableObject
    {
        public string DisplayName = "Easy";
        [Header("Requested placement; always constrained by posture")]
        public float HorizontalMin = -18f;
        public float HorizontalMax = 18f;
        public float VerticalMin = -12f;
        public float VerticalMax = 12f;
        [Min(0.3f)] public float DistanceMin = 1.8f;
        [Min(0.3f)] public float DistanceMax = 2.2f;
        public CloudZone[] Zones = (CloudZone[])Enum.GetValues(typeof(CloudZone));
        [Header("Exercise")]
        [Min(0.05f)] public float TargetScale = 0.38f;
        [Min(0.1f)] public float TargetLifetime = 12f;
        [Tooltip("Seconds between arrivals, independent of selections.")]
        [Min(0f)] public float SpawnDelay = 4f;
        [Min(0.05f)] public float DwellDuration = 1.1f;
        [Min(1)] public int MaxActiveTargets = 4;
        [Min(0f)] public float DriftSpeed = 0.08f;
        public SelectionMode SelectionMode = SelectionMode.Both;

        public void ApplyPreset(string name)
        {
            if (name != "Easy" && name != "Medium" && name != "Hard")
                throw new ArgumentException("Difficulty must be Easy, Medium or Hard.", nameof(name));
            DisplayName = name;
            int level = name == "Easy" ? 0 : name == "Medium" ? 1 : 2;
            HorizontalMin = level == 0 ? -18f : level == 1 ? -25f : -38f;
            HorizontalMax = -HorizontalMin;
            VerticalMin = level == 0 ? -12f : level == 1 ? -18f : -25f;
            VerticalMax = -VerticalMin;
            DistanceMin = 1.8f; DistanceMax = level == 0 ? 2.2f : 2.4f;
            TargetScale = level == 0 ? 0.38f : level == 1 ? 0.33f : 0.29f;
            TargetLifetime = level == 0 ? 12f : level == 1 ? 10f : 8f;
            SpawnDelay = level == 0 ? 4f : level == 1 ? 3.2f : 2.4f;
            DwellDuration = 1.1f; MaxActiveTargets = 4 + level;
            DriftSpeed = level == 0 ? 0.08f : level == 1 ? 0.10f : 0.13f;
            SelectionMode = SelectionMode.Both;
            Zones = (CloudZone[])Enum.GetValues(typeof(CloudZone));
        }
    }
}
