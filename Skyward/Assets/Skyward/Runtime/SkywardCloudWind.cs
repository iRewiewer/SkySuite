using System.Collections.Generic;
using UnityEngine;

namespace Skyward
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Skyward/Cloud wind")]
    public sealed class SkywardCloudWind : MonoBehaviour
    {
        internal const float DefaultSpeed = 0.34f;

        [Tooltip("Each group's direct children are the editable cloud placements.")]
        public Transform[] CloudGroups;

        [Tooltip("Wind direction in this object's local X/Z plane. Set this before Play.")]
        public Vector2 WindDirection = new Vector2(1f, 0.22f);

        [Min(0f)]
        [Tooltip("Shared wind speed in metres per second.")]
        public float Speed = DefaultSpeed;

        [Min(60f)]
        [Tooltip("Distance along the wind before clouds recycle. Each cloud's bounds extend this distance.")]
        public float WrapDistance = 112f;

        const float EdgeFadeDistance = 14f;

        sealed class Cloud
        {
            public Transform Placement;
            public Vector3 Lane;
            public Vector3 OriginalScale;
            public float StartingOffset;
            public float Offset;
            public float HalfRoute;
        }

        readonly List<Cloud> clouds = new List<Cloud>();
        readonly List<Renderer> suppressedRenderers = new List<Renderer>();
        readonly List<Collider> suppressedColliders = new List<Collider>();
        Vector3 wind;

        void Awake()
        {
            wind = new Vector3(WindDirection.x, 0f, WindDirection.y).normalized;
            if (CloudGroups == null || wind == Vector3.zero) return;

            Vector3 worldWind = transform.TransformVector(wind);
            float worldUnitsPerLocalUnit = worldWind.magnitude;
            if (worldUnitsPerLocalUnit < 0.0001f) return;
            Vector3 worldAxis = worldWind / worldUnitsPerLocalUnit;
            Vector3 absoluteAxis = new Vector3(Mathf.Abs(worldAxis.x), Mathf.Abs(worldAxis.y), Mathf.Abs(worldAxis.z));

            foreach (var group in CloudGroups)
            {
                if (!group) continue;
                foreach (Transform placement in group)
                {
                    float extent = 0f;
                    foreach (var renderer in placement.GetComponentsInChildren<Renderer>())
                    {
                        var bounds = renderer.bounds;
                        float centerOffset = Mathf.Abs(Vector3.Dot(bounds.center - placement.position, worldAxis));
                        extent = Mathf.Max(extent, centerOffset + Vector3.Dot(bounds.extents, absoluteAxis));
                    }

                    Vector3 position = transform.InverseTransformPoint(placement.position);
                    float offset = Vector3.Dot(position, wind);
                    float end = Mathf.Max(60f, WrapDistance) + extent / worldUnitsPerLocalUnit;
                    float startingOffset = offset >= -end && offset < end ? offset : Mathf.Repeat(offset + end, 2f * end) - end;
                    clouds.Add(new Cloud {
                        Placement = placement,
                        Lane = position - wind * offset,
                        OriginalScale = placement.localScale,
                        StartingOffset = startingOffset,
                        Offset = startingOffset,
                        HalfRoute = end
                    });
                }
            }
        }

        public void ResetPositions()
        {
            foreach (var cloud in clouds)
            {
                if (cloud.Placement)
                {
                    cloud.Offset = cloud.StartingOffset;
                    ApplyPlacement(cloud);
                }
            }
        }

        internal void SuppressForSpawnBoxes()
        {
            foreach (var cloud in clouds)
            {
                if (!cloud.Placement)
                {
                    continue;
                }
                // A spawn-box marker in the same hierarchy must remain active.
                foreach (var renderer in cloud.Placement.GetComponentsInChildren<Renderer>(true))
                {
                    if (renderer.enabled)
                    {
                        suppressedRenderers.Add(renderer);
                        renderer.enabled = false;
                    }
                }
                foreach (var collider in cloud.Placement.GetComponentsInChildren<Collider>(true))
                {
                    if (collider.enabled)
                    {
                        suppressedColliders.Add(collider);
                        collider.enabled = false;
                    }
                }
            }
            enabled = false;
        }

        internal void ResumeFromSpawnBoxes()
        {
            foreach (var renderer in suppressedRenderers)
            {
                if (renderer)
                {
                    renderer.enabled = true;
                }
            }
            foreach (var collider in suppressedColliders)
            {
                if (collider)
                {
                    collider.enabled = true;
                }
            }
            suppressedRenderers.Clear();
            suppressedColliders.Clear();
            enabled = true;
        }

        void Update()
        {
            float step = Mathf.Max(0f, Speed) * Time.unscaledDeltaTime;
            foreach (var cloud in clouds)
            {
                if (!cloud.Placement)
                {
                    continue;
                }
                float end = cloud.HalfRoute;
                cloud.Offset += step;
                if (cloud.Offset >= end)
                {
                    cloud.Offset = Mathf.Repeat(cloud.Offset + end, 2f * end) - end;
                }
                ApplyPlacement(cloud);
            }
        }

        void ApplyPlacement(Cloud cloud)
        {
            cloud.Placement.position = transform.TransformPoint(cloud.Lane + wind * cloud.Offset);

            // The entire mesh is already in the distant fog as it shrinks toward the wrap.
            float scale = Mathf.SmoothStep(0f, 1f, (cloud.HalfRoute - Mathf.Abs(cloud.Offset)) / EdgeFadeDistance);
            cloud.Placement.localScale = cloud.OriginalScale * scale;
        }
    }
}
