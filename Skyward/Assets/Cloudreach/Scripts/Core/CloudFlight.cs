using UnityEngine;

namespace Cloudreach
{
    /// <summary>Interpolate angles and distance so the entire flight remains in its enabled zone.</summary>
    public static class CloudFlight
    {
        public static Vector3 Position(CloudResult cloud, double age)
        {
            if (cloud.DriftSpeed <= 0 || cloud.FlightDuration <= 0) return cloud.SpawnLocalPosition;
            float t = Mathf.Clamp01((float)(age / cloud.FlightDuration));
            return Interpolate(cloud.SpawnLocalPosition, cloud.FlightEndLocalPosition, t);
        }

        public static Vector3 Interpolate(Vector3 a, Vector3 b, float t)
        {
            t=Mathf.Clamp01(t);
            float h = Mathf.Lerp(Mathf.Atan2(a.x, a.z), Mathf.Atan2(b.x, b.z), t);
            float v = Mathf.Lerp(Mathf.Asin(a.normalized.y), Mathf.Asin(b.normalized.y), t);
            float distance = Mathf.Lerp(a.magnitude, b.magnitude, t);
            return new Vector3(Mathf.Sin(h) * Mathf.Cos(v), Mathf.Sin(v), Mathf.Cos(h) * Mathf.Cos(v)) * distance;
        }

        public static float Duration(Vector3 start, Vector3 end, float lifetime, float speed)
        {
            if (speed <= 0) return lifetime;
            // Conservative upper bound on radial + angular travel; never finish before expiry.
            float angle = Vector3.Angle(start, end) * Mathf.Deg2Rad;
            float travel = Mathf.Abs(start.magnitude - end.magnitude) + Mathf.Max(start.magnitude, end.magnitude) * angle;
            return Mathf.Max(lifetime, travel / speed);
        }
    }
}
