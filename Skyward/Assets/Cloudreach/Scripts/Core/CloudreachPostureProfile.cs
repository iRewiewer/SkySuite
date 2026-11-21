using System;
using UnityEngine;

namespace Cloudreach
{
    public enum CloudPosture { LyingDown, Seated, Standing }
    public enum CloudZone { LeftLow, CenterLow, RightLow, LeftMid, CenterMid, RightMid, LeftHigh, CenterHigh, RightHigh }
    public enum SelectionMode { Trigger, Dwell, Both }
    public enum SelectionMethod { Trigger, Dwell }
    public enum CloudOutcome { Active, Selected, Expired, Cancelled }

    [CreateAssetMenu(menuName = "Cloudreach/Posture profile")]
    public sealed class CloudreachPostureProfile : ScriptableObject
    {
        public CloudPosture Posture = CloudPosture.LyingDown;
        public string DisplayName = "Lying down";
        [Header("Permitted placement envelope, relative to calibrated head pose")]
        [Tooltip("Degrees; positive horizontal is to the captured right.")]
        public float HorizontalMin = -25f;
        public float HorizontalMax = 25f;
        [Tooltip("Degrees; positive vertical is toward the captured up direction.")]
        public float VerticalMin = -18f;
        public float VerticalMax = 18f;
        [Min(0.3f)] public float DistanceMin = 1.6f;
        [Min(0.3f)] public float DistanceMax = 2.6f;
        public Vector3 LocalOffset = Vector3.zero;
        public CloudZone[] Zones = (CloudZone[])Enum.GetValues(typeof(CloudZone));
        [Header("Target defaults")]
        [Min(0.05f)] public float TargetScaleMultiplier = 1f;
        [Min(0.05f)] public float LifetimeMultiplier = 1f;
        [Min(0f)] public float SpeedMultiplier = 1f;

        public void ApplyPreset(CloudPosture posture)
        {
            Posture = posture;
            DisplayName = posture == CloudPosture.LyingDown ? "Lying down" : posture.ToString();
            DistanceMin = 1.6f; DistanceMax = 2.6f; LocalOffset = Vector3.zero;
            Zones = (CloudZone[])Enum.GetValues(typeof(CloudZone));
            HorizontalMin = posture == CloudPosture.LyingDown ? -25f : posture == CloudPosture.Seated ? -35f : -45f;
            HorizontalMax = -HorizontalMin;
            VerticalMin = posture == CloudPosture.LyingDown ? -18f : -20f;
            VerticalMax = posture == CloudPosture.LyingDown ? 18f : posture == CloudPosture.Seated ? 28f : 35f;
            TargetScaleMultiplier = posture == CloudPosture.LyingDown ? 1f : 0.95f;
            LifetimeMultiplier = 1f; SpeedMultiplier = 1f;
        }
    }
}
