using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SkySuite
{
    [DisallowMultipleComponent]
    [AddComponentMenu("SkySuite/Cloud Spawn Box")]
    public sealed class SkyCloudSpawnBox : MonoBehaviour
    {
        [Tooltip("Size in local metres. Transform scale also changes the volume.")]
        public Vector3 Size = new Vector3(32f, 8f, 16f);

        [Range(1, 48)]
        [Tooltip("Cloudreach uses this as a relative density weight. Skyward uses it as the number of clouds in this box.")]
        public int CloudCount = 8;

        Vector3 HalfSize => new Vector3(Mathf.Max(0.05f, Size.x), Mathf.Max(0.05f, Size.y), Mathf.Max(0.05f, Size.z)) * 0.5f;

        public static SkyCloudSpawnBox[] FindActive(Scene scene)
        {
            var boxes = new List<SkyCloudSpawnBox>();
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var box in root.GetComponentsInChildren<SkyCloudSpawnBox>())
                {
                    if (box.isActiveAndEnabled)
                    {
                        boxes.Add(box);
                    }
                }
            }
            return boxes.ToArray();
        }

        public static bool IsDirection(string direction, bool allowBoth = false) =>
            direction is "FromLeft" or "FromRight" or "FromTop" or "FromBottom" ||
            allowBoth && direction == "Both";

        public static Vector3 TravelDirection(string direction, int slot = 0) => direction switch
        {
            "FromRight" => Vector3.left,
            "FromTop" => Vector3.forward,
            "FromBottom" => Vector3.back,
            "Both" when slot % 2 != 0 => Vector3.left,
            _ => Vector3.right
        };

        public Vector3 SamplePoint(Vector3 normalizedPoint)
        {
            var relative = new Vector3(
                Mathf.Clamp01(normalizedPoint.x) * 2f - 1f,
                Mathf.Clamp01(normalizedPoint.y) * 2f - 1f,
                Mathf.Clamp01(normalizedPoint.z) * 2f - 1f);
            return transform.TransformPoint(Vector3.Scale(relative, HalfSize));
        }

        public bool Contains(Vector3 worldPoint)
        {
            var point = transform.InverseTransformPoint(worldPoint);
            var half = HalfSize;
            const float tolerance = 0.0001f;
            return Mathf.Abs(point.x) <= half.x + tolerance &&
                Mathf.Abs(point.y) <= half.y + tolerance &&
                Mathf.Abs(point.z) <= half.z + tolerance;
        }

        public bool TryGetRoute(Vector3 worldPoint, Vector3 worldDirection, out SkyCloudBoxRoute route)
        {
            route = default;
            Vector3 direction = worldDirection.normalized;
            Vector3 scale = transform.lossyScale;
            if (direction == Vector3.zero || Mathf.Min(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)) < 0.00001f)
            {
                return false;
            }

            Vector3 localPoint = transform.InverseTransformPoint(worldPoint);
            Vector3 localDirection = transform.InverseTransformVector(direction);
            Vector3 half = HalfSize;
            float entry = float.NegativeInfinity;
            float exit = float.PositiveInfinity;
            // Intersect the same directed line with the three pairs of box faces.
            for (int axis = 0; axis < 3; axis++)
            {
                if (Mathf.Abs(localDirection[axis]) < 0.000001f)
                {
                    if (Mathf.Abs(localPoint[axis]) > half[axis] + 0.0001f)
                    {
                        return false;
                    }
                    continue;
                }
                float first = (-half[axis] - localPoint[axis]) / localDirection[axis];
                float last = (half[axis] - localPoint[axis]) / localDirection[axis];
                entry = Mathf.Max(entry, Mathf.Min(first, last));
                exit = Mathf.Min(exit, Mathf.Max(first, last));
            }
            if (float.IsInfinity(entry) || float.IsInfinity(exit) || !(exit - entry > 0.001f))
            {
                return false;
            }

            route = new SkyCloudBoxRoute(worldPoint + direction * entry, direction, exit - entry);
            return true;
        }

        void OnDrawGizmos()
        {
            if (Application.isPlaying)
            {
                return;
            }
            Matrix4x4 originalMatrix = Gizmos.matrix;
            Color originalColor = Gizmos.color;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(0.25f, 0.82f, 0.96f);
            Gizmos.DrawWireCube(Vector3.zero, HalfSize * 2f);
            Gizmos.matrix = originalMatrix;
            Gizmos.color = originalColor;
        }
    }

    public readonly struct SkyCloudBoxRoute
    {
        public Vector3 Start { get; }
        public Vector3 Direction { get; }
        public float Length { get; }
        public Vector3 End => Start + Direction * Length;

        public SkyCloudBoxRoute(Vector3 start, Vector3 direction, float length)
        {
            Start = start;
            Direction = direction;
            Length = length;
        }

        public Vector3 Sample(float distance) => Start + Direction * Mathf.Clamp(distance, 0f, Length);

        public float EdgeScale(float distance)
        {
            float edge = Mathf.Min(distance, Length - distance);
            float fadeDistance = Mathf.Max(0.001f, Mathf.Min(3f, Length * 0.15f));
            return Mathf.SmoothStep(0.001f, 1f, edge / fadeDistance);
        }
    }
}
