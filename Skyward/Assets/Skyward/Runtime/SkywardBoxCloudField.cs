using System.Collections.Generic;
using SkySuite;
using UnityEngine;

namespace Skyward
{
    /// <summary>Runs the decorative cloud pool inside the scene's authored spawn boxes.</summary>
    sealed class SkywardBoxCloudField
    {
        sealed class Cloud
        {
            public Transform Placement;
            public Vector3 Seed, Entry, Exit;
            public float InitialPhase, Distance;
            public SkyCloudBoxRoute Route;
            public bool HasRoute;

            public Vector3 LocalPosition => Vector3.Lerp(Entry, Exit, Distance / Route.Length);
        }

        sealed class BoxClouds
        {
            public SkyCloudSpawnBox Box;
            public readonly List<Cloud> Clouds = new List<Cloud>();
            public Matrix4x4 Orientation;
            public Vector3 Direction, Size;
        }

        readonly List<BoxClouds> boxes = new List<BoxClouds>();
        readonly GameObject cloudRoot;
        readonly float speed;
        Vector3 direction;

        public int BoxCount => boxes.Count;
        public bool HasActiveBoxes => boxes.Exists(group => group.Box && group.Box.isActiveAndEnabled);

        public SkywardBoxCloudField(SkyCloudSpawnBox[] markers, Transform parent, GameObject[] models, float speed, string entryDirection)
        {
            this.speed = Mathf.Max(0f, speed);
            SetDirection(entryDirection);
            cloudRoot = new GameObject("Skyward / boxed clouds");
            cloudRoot.transform.SetParent(parent, false);
            int serial = 0;
            foreach (var marker in markers)
            {
                var group = new BoxClouds { Box = marker };
                int count = Mathf.Clamp(marker.CloudCount, 1, 48);
                for (int index = 0; index < count; index++)
                {
                    var model = models != null && models.Length > 0 ? models[serial % models.Length] : null;
                    var placement = SkyArt.Instantiate(model, cloudRoot.transform, Vector3.zero,
                        Mathf.Lerp(2.6f, 5.6f, Fraction(serial, .618034f)));
                    placement.name = "Box cloud / " + marker.name + " / " + (index + 1);
                    group.Clouds.Add(new Cloud
                    {
                        Placement = placement.transform,
                        Seed = new Vector3(Fraction(serial, .754877f), Fraction(serial, .569840f), Fraction(serial, .438447f)),
                        InitialPhase = (index + .5f) / count
                    });
                    serial++;
                }
                boxes.Add(group);
            }
            ResetPositions();
        }

        static float Fraction(int index, float stride) => Mathf.Lerp(.14f, .86f, Mathf.Repeat((index + 1) * stride, 1f));

        public void Remove()
        {
            cloudRoot.SetActive(false);
            Object.Destroy(cloudRoot);
        }

        public void SetDirection(string entryDirection)
        {
            direction = SkyCloudSpawnBox.TravelDirection(entryDirection);
        }

        public void ResetPositions()
        {
            foreach (var group in boxes)
            {
                if (group.Box)
                {
                    RefreshRoutes(group, false);
                    Apply(group, 0f);
                }
            }
        }

        public void Tick(float delta)
        {
            foreach (var group in boxes)
            {
                if (group.Box && group.Box.isActiveAndEnabled &&
                    (group.Direction != direction || group.Size != group.Box.Size || group.Orientation != OrientationOf(group.Box)))
                {
                    RefreshRoutes(group, true);
                }
                Apply(group, speed * delta);
            }
        }

        static Matrix4x4 OrientationOf(SkyCloudSpawnBox box)
        {
            // The routes are stored in box-local space, so translations need no recalculation.
            var matrix = box.transform.localToWorldMatrix;
            matrix.SetColumn(3, new Vector4(0f, 0f, 0f, 1f));
            return matrix;
        }

        void RefreshRoutes(BoxClouds group, bool preservePosition)
        {
            group.Direction = direction;
            group.Size = group.Box.Size;
            group.Orientation = OrientationOf(group.Box);
            foreach (var cloud in group.Clouds)
            {
                bool keepPosition = preservePosition && cloud.HasRoute;
                Vector3 point = keepPosition ? group.Box.transform.TransformPoint(cloud.LocalPosition) : group.Box.SamplePoint(cloud.Seed);
                if (keepPosition && !group.Box.Contains(point))
                {
                    point = group.Box.SamplePoint(cloud.Seed);
                    keepPosition = false;
                }
                cloud.HasRoute = group.Box.TryGetRoute(point, direction, out cloud.Route);
                if (!cloud.HasRoute)
                {
                    continue;
                }
                cloud.Entry = group.Box.transform.InverseTransformPoint(cloud.Route.Start);
                cloud.Exit = group.Box.transform.InverseTransformPoint(cloud.Route.End);
                cloud.Distance = keepPosition ? Mathf.Clamp(Vector3.Dot(point - cloud.Route.Start, cloud.Route.Direction), 0f, cloud.Route.Length) :
                    cloud.Route.Length * cloud.InitialPhase;
            }
        }

        static void Apply(BoxClouds group, float step)
        {
            foreach (var cloud in group.Clouds)
            {
                if (!cloud.Placement)
                {
                    continue;
                }
                bool visible = group.Box && group.Box.isActiveAndEnabled && cloud.HasRoute;
                if (cloud.Placement.gameObject.activeSelf != visible)
                {
                    cloud.Placement.gameObject.SetActive(visible);
                }
                if (!visible)
                {
                    continue;
                }

                cloud.Distance += step;
                if (cloud.Distance >= cloud.Route.Length)
                {
                    cloud.Distance = Mathf.Repeat(cloud.Distance, cloud.Route.Length);
                }
                cloud.Placement.position = group.Box.transform.TransformPoint(cloud.LocalPosition);
                cloud.Placement.localScale = Vector3.one * cloud.Route.EdgeScale(cloud.Distance);
            }
        }
    }
}
