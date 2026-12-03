using SkySuite;
using UnityEngine;

namespace Rainkeeper
{
    /// <summary>A directed cloud route, with a signed offset from its garden crossing when applicable.</summary>
    sealed class RainkeeperCloudRoute
    {
        const float EdgeFadeDistance = 10f;
        const float ZoneBlendDistance = .9f;
        public const float MinimumSelectionScale = .4f;
        readonly Vector3 lane;
        readonly SkyCloudBoxRoute? boxRoute;
        readonly float visibleLeftOffset, visibleRightOffset;
        public float StartOffset { get; private set; }
        public float EndOffset { get; private set; }
        public float Length => EndOffset - StartOffset;
        public string BoxName { get; }
        public bool IsWorldSpace => boxRoute.HasValue;
        public Vector3 WorldDirection => boxRoute?.Direction ?? Vector3.right;
        public float VisibleApproachDistance { get; } = float.PositiveInfinity;

        public RainkeeperCloudRoute(Vector3 lane, float visibleLeft, float visibleRight,
            float upstreamClearance = 0f, float downstreamClearance = 0f)
        {
            this.lane = lane;
            visibleLeftOffset = visibleLeft - lane.x;
            visibleRightOffset = visibleRight - lane.x;
            SetCrossingClearance(upstreamClearance, downstreamClearance);
        }

        public bool SetCrossingClearance(float upstreamClearance, float downstreamClearance)
        {
            float start = Mathf.Min(visibleLeftOffset, -upstreamClearance) - EdgeFadeDistance;
            float end = Mathf.Max(visibleRightOffset, downstreamClearance) + EdgeFadeDistance;
            bool changed = start != StartOffset || end != EndOffset;
            StartOffset = start;
            EndOffset = end;
            return changed;
        }

        public RainkeeperCloudRoute(SkyCloudBoxRoute route, float crossingDistance, string boxName)
        {
            boxRoute = route;
            StartOffset = -crossingDistance;
            EndOffset = route.Length - crossingDistance;
            BoxName = boxName;
            VisibleApproachDistance = route.EdgeScale(crossingDistance) >= MinimumSelectionScale
                ? Mathf.Max(0f, crossingDistance - EdgeVisibilityMargin(route))
                : 0f;
        }

        static float EdgeVisibilityMargin(SkyCloudBoxRoute route)
        {
            float hidden = 0f;
            float visible = route.Length * .5f;
            // Keep the complete scoring window inside the visible part of the clipped route.
            for (int step = 0; step < 12; step++)
            {
                float distance = (hidden + visible) * .5f;
                if (route.EdgeScale(distance) < MinimumSelectionScale)
                {
                    hidden = distance;
                }
                else
                {
                    visible = distance;
                }
            }
            return visible;
        }

        public float Wrap(float offset) => StartOffset + Mathf.Repeat(offset - StartOffset, Length);

        public float Advance(float offset, float delta, float sharedSpeed, float zoneSpeed, float approachDistance)
        {
            if (sharedSpeed == zoneSpeed) return offset + sharedSpeed * delta;

            // Take short steps near the blend so a dropped frame does not skip the speed change.
            while (delta > 0)
            {
                float step = Mathf.Min(delta, .05f);
                float midpoint = offset + SpeedAt(offset, sharedSpeed, zoneSpeed, approachDistance) * step * .5f;
                offset += SpeedAt(midpoint, sharedSpeed, zoneSpeed, approachDistance) * step;
                delta -= step;
            }
            return offset;
        }

        static float SpeedAt(float offset, float sharedSpeed, float zoneSpeed, float approachDistance)
        {
            float distanceOutsideZone = Mathf.Max(-approachDistance - offset, offset);
            float blend = distanceOutsideZone / ZoneBlendDistance;
            return Mathf.SmoothStep(zoneSpeed, sharedSpeed, blend);
        }

        public Vector3 Sample(float offset, out float edgeScale)
        {
            if (boxRoute is SkyCloudBoxRoute route)
            {
                float distance = offset - StartOffset;
                edgeScale = route.EdgeScale(distance);
                return route.Sample(distance);
            }
            float edgeDistance = Mathf.Min(offset - StartOffset, EndOffset - offset);
            edgeScale = Mathf.SmoothStep(.001f, 1f, Mathf.Clamp01(edgeDistance / EdgeFadeDistance));
            return lane + Vector3.right * offset;
        }

    }
}
