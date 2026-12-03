using System.Collections.Generic;
using System.Linq;
using Cloudreach;
using SkySuite;
using TMPro;
using UnityEngine;

namespace Cloudreach.Experience
{
    /// <summary>Clouds belong to the world, not the scoring session.</summary>
    public sealed class CloudreachExperience : SkyGameBase
    {
        public override string GameTitle=>"Cloudreach";
        public override string GameDescription=>"Mark passing clouds with your head reticle or controller trigger. A soft pulse means a cloud is ready for another mark.";
        public override bool LyingOnly=>true;
        public override CloudPosture DefaultPosture=>CloudPosture.LyingDown;
        public override CloudreachOptions CloudOptions=>cloudOptions;
        public override float MinimumDwellSeconds=>0.5f;
        public override float MaximumDwellSeconds=>5f;
        public int CloudCount=>clouds.Count + boxedByTarget.Count;
        public int PacedCloudCount=>pacedClouds.Count;
        public Transform PlayerScorePanel{get;private set;}
        [Header("Persistent sky coverage")]
        [Tooltip("Half the width of the cloud field around the resting position, in metres.")]
        [Min(15)] public float SkyHalfExtent=28f;
        readonly CloudreachOptions cloudOptions=new CloudreachOptions();
        readonly List<PassingCloud> clouds=new List<PassingCloud>();
        readonly Dictionary<SkyTarget, PassingCloud> cloudsByTarget = new Dictionary<SkyTarget, PassingCloud>();
        readonly List<PacedCloud> pacedClouds=new List<PacedCloud>();
        readonly Dictionary<SkyTarget, PacedCloud> pacedByTarget=new Dictionary<SkyTarget, PacedCloud>();
        readonly List<BoxStream> boxStreams = new List<BoxStream>();
        readonly Dictionary<SkyTarget, BoxCloud> boxedByTarget = new Dictionary<SkyTarget, BoxCloud>();
        readonly System.Random speedRandom=new System.Random();
        readonly System.Random pacedSpeedRandom=new System.Random();
        const float ScoreDepth = 1.35f;
        const float ScoreScale = .001f;
        const int PacedPopulation = 10;
        const float PacedDepth = 4.8f;
        const float PacedHalfSpan = 4.5f;
        const float PacedEdgeFade = 0.85f;
        const float PacedTransitionSeconds = 0.6f;
        const float SelectableVisibility = 0.4f;
        const float RestViewHalfAngle = 35f;
        const double MarkCooldownSeconds = 5d;
        const float MarkPulseSeconds = 1.4f;
        static readonly Color32[] MarkColors =
        {
            new(153, 224, 186, 255), // Mint
            new(255, 193, 159, 255), // Peach
            new(180, 191, 252, 255), // Periwinkle
            new(255, 224, 145, 255), // Butter yellow
            new(221, 178, 237, 255), // Lilac
            new(145, 220, 230, 255), // Aqua
            new(244, 167, 193, 255), // Rose
            new(184, 217, 157, 255), // Sage
            new(169, 207, 245, 255), // Sky blue
            new(245, 166, 155, 255)  // Soft coral
        };
        static readonly float RestViewDot = Mathf.Cos(RestViewHalfAngle * Mathf.Deg2Rad);
        static readonly Vector2 ScoreSize = new Vector2(320, 142);
        Transform environmentAnchor,sky;
        TMP_Text scoreText;
        int nextCloudIndex,nextTargetIndex,lastDisplayedScore=-1;
        Vector3 restForward;
        string pacedDirection;
        float pacedVisibility;
        float? lastRestViewEntry, lastPacedEntry;
        bool appliedBoxPreference;
        string CloudRouteMode => boxStreams.Count > 0 ? "AuthoredBoxes" : "ProceduralSky";
        sealed class PassingCloud
        {
            public SkyTarget Target;
            public BoxCollider Hitbox;
            public string ModelName;
            public int ModelIndex, Slot;
            public Vector3 Position,Direction;
            public float HalfSpan,BaseWidth,SpeedFraction,Speed;
            public float WidthAtUnitScale;
            public bool InsideRestView;
            public int MarkLevel;
            public double NextMarkAt;
            public bool MarkReady, AwaitingLookAway;
            public CloudMarkRim Rim;
            public bool CanMark => MarkLevel == 0 ? !Target.Marked : MarkReady;
        }
        sealed class PacedCloud
        {
            public PassingCloud Cloud;
            public Collider Hitbox;
            public bool HitboxEnabled;
            public float Progress, Visibility;
            public float Depth;
            public Vector3 Centre;
        }
        sealed class BoxStream
        {
            public readonly SkyCloudSpawnBox Box;
            public readonly List<BoxCloud> Clouds = new List<BoxCloud>();
            public Matrix4x4 LocalToWorld;
            public string Direction;
            public int NextLane;

            public BoxStream(SkyCloudSpawnBox box, string direction)
            {
                Box = box;
                LocalToWorld = box.transform.localToWorldMatrix;
                Direction = direction;
            }
        }
        sealed class BoxCloud
        {
            public BoxStream Stream;
            public PassingCloud Cloud;
            public Collider[] Hitboxes;
            public bool HitboxesEnabled;
            public bool Selectable;
            public bool HasRoute;
            public Vector3 LocalLanePoint;
            public SkyCloudBoxRoute Route;
            public float Distance;
        }
        protected override void CreateWorld()
        {
            sky=new GameObject("Passing sky").transform;sky.SetParent(WorldFrame,false);
            WorldRecalibrated();
            AttachAuthoredEnvironment();
            appliedBoxPreference = UseCloudSpawnBoxes;
            PopulateMovingClouds(SelectedSpawnBoxes());
            CreatePlayerScore();
        }

        SkyCloudSpawnBox[] SelectedSpawnBoxes() => UseCloudSpawnBoxes
            ? SkyCloudSpawnBox.FindActive(gameObject.scene)
            : System.Array.Empty<SkyCloudSpawnBox>();

        void PopulateMovingClouds(SkyCloudSpawnBox[] boxes)
        {
            foreach (var box in boxes)
            {
                boxStreams.Add(new BoxStream(box, cloudOptions.Direction));
            }
            if (boxStreams.Count > 0)
            {
                ResizeBoxClouds();
            }
            else
            {
                for (int i = 0; i < cloudOptions.Count; i++)
                {
                    CreateCloud();
                }
                if (cloudOptions.StaggeredCloudArrivals)
                {
                    CreatePacedClouds(1f);
                }
            }
        }

        void ReplaceMovingClouds(SkyCloudSpawnBox[] boxes)
        {
            string previousMode = CloudRouteMode;
            foreach (var cloud in clouds)
            {
                RemoveCloud(cloud, layoutChanged: true);
            }
            foreach (var pass in pacedClouds)
            {
                RemoveCloud(pass.Cloud, layoutChanged: true);
            }
            foreach (var pass in boxedByTarget.Values)
            {
                RemoveCloud(pass.Cloud, layoutChanged: true);
            }
            clouds.Clear();
            pacedClouds.Clear();
            pacedByTarget.Clear();
            boxStreams.Clear();
            boxedByTarget.Clear();

            // Start each new layout at its authored positions while retaining distinct
            // target indices and all prior score and exposure records for this round.
            nextCloudIndex = 0;
            lastRestViewEntry = lastPacedEntry = null;
            PopulateMovingClouds(boxes);
            Physics.SyncTransforms();
            LogEvent("CloudreachCloudLayoutChanged", new
            {
                Previous = previousMode,
                Current = CloudRouteMode,
                SpawnBoxes = boxStreams.Count
            });
        }
        void CreateCloud()
        {
            int index=nextCloudIndex++;
            // Spread real targets in all directions, at different heights and distances.
            int band=index%4;
            float halfSpan=SkyHalfExtent*(band==0?.34f:band==1?.62f:1f);
            float radius=halfSpan*Mathf.Lerp(band==0?.25f:.54f,.95f,Mathf.Repeat(index*.754878f+.19f,1));
            float elevation=Mathf.Lerp(32f,56f,Mathf.Repeat(index*.381966f+.42f,1));
            float height=band==0?Mathf.Lerp(5.8f,8.4f,Mathf.Repeat(index*.618034f+.14f,1)):
                radius*Mathf.Tan(elevation*Mathf.Deg2Rad);
            float azimuth=index*2.399963f+.32f;
            var position=new Vector3(radius*Mathf.Sin(azimuth),height,radius*Mathf.Cos(azimuth));
            float width=position.magnitude*Mathf.Lerp(.105f,.155f,Mathf.Repeat(index*.569840f+.37f,1));
            var cloud = CreateCloudObject(index, position, width, halfSpan, speedRandom);
            ApplyCloudSettings(cloud);
            PresentCloud(cloud);
            clouds.Add(cloud);
        }
        PassingCloud CreateCloudObject(int slot, Vector3 position, float width, float halfSpan, System.Random random)
        {
            int modelIndex = CloudModels != null && CloudModels.Length > 0 ? slot % CloudModels.Length : -1;
            var model = modelIndex >= 0 ? CloudModels[modelIndex] : null;
            var item=SkyArt.Instantiate(model,sky,position,width);
            int targetIndex = nextTargetIndex++;
            item.name="Passing cloud "+(targetIndex+1);
            var target=RegisterTarget(item,"PassingCloud",targetIndex);
            var cloud = new PassingCloud{Target=target,Slot=slot,Position=position,BaseWidth=width,HalfSpan=halfSpan,
                Hitbox = item.GetComponent<BoxCollider>(),
                ModelIndex = model ? modelIndex : -1, ModelName = model ? model.name : "Soft cloud",
                WidthAtUnitScale = SkyArt.LocalBounds(item).size.x,
                SpeedFraction=(float)random.NextDouble()};
            cloudsByTarget.Add(target, cloud);
            return cloud;
        }
        void CreatePacedClouds(float initialVisibility)
        {
            pacedVisibility = initialVisibility;
            for (int slot = 0; slot < PacedPopulation; slot++)
            {
                float depth = PacedDepth + (slot / 2 % 3 - 1) * .12f;
                float width = depth * Mathf.Lerp(.105f, .155f, Mathf.Repeat(slot * .569840f + .37f, 1f));
                var cloud = CreateCloudObject(slot, restForward * depth, width, PacedHalfSpan, pacedSpeedRandom);
                var pass = new PacedCloud
                {
                    Cloud = cloud,
                    // RegisterTarget puts a box on the root of the normalized model.
                    Hitbox = cloud.Hitbox,
                    HitboxEnabled = true,
                    Depth = depth,
                    Progress = Mathf.Lerp(-PacedHalfSpan, PacedHalfSpan, (slot + .5f) / PacedPopulation)
                };
                pacedClouds.Add(pass);
                pacedByTarget.Add(cloud.Target, pass);
                ApplyCloudSettings(cloud, true);
            }
            PlacePacedRoutes();
        }
        void PlacePacedRoutes()
        {
            pacedDirection = cloudOptions.Direction;
            Vector3 right = sky.InverseTransformDirection(WorldFrame.right);
            Vector3 up = sky.InverseTransformDirection(WorldFrame.up);
            bool vertical = pacedDirection == "FromTop" || pacedDirection == "FromBottom";
            foreach (var pass in pacedClouds)
            {
                var cloud = pass.Cloud;
                // Alternate lanes to keep oncoming passes from covering each other near the reticle.
                float lane = (cloud.Slot % 2 == 0 ? -.65f : .65f) +
                    Mathf.Lerp(-.16f, .16f, Mathf.Repeat(cloud.Slot * .381966f, 1f));
                pass.Centre = restForward * pass.Depth + (vertical ? right : up) * lane;
                cloud.Direction = pacedDirection == "FromTop" ? -up : pacedDirection == "FromBottom" ? up :
                    right * DirectionFor(cloud.Slot).x;
                PresentPacedCloud(pass);
            }
        }
        void AttachAuthoredEnvironment()
        {
            if(!EnvironmentLayout || (!EnvironmentLayout.HasHome && !EnvironmentLayout.HasScenery))return;
            // An explicitly prepared layout can follow recalibration while staying upright.
            environmentAnchor=new GameObject("Calibrated environment anchor").transform;
            environmentAnchor.SetParent(WorldFrame,false);
            WorldRecalibrated();
            EnvironmentLayout.AdoptHome(environmentAnchor);
            EnvironmentLayout.AdoptScenery(environmentAnchor);
        }
        protected override void WorldRecalibrated()
        {
            Quaternion yaw=Quaternion.Euler(0,Input.Head.transform.eulerAngles.y,0);
            sky.rotation=yaw;
            restForward = sky.InverseTransformDirection(WorldFrame.forward);
            if (pacedClouds.Count > 0)
            {
                PlacePacedRoutes();
            }
            if (environmentAnchor)
            {
                environmentAnchor.rotation = yaw;
                environmentAnchor.position = Input.Head.transform.position - new Vector3(0, 0.68f, 0);
            }
            TickBoxClouds(0f);
        }
        protected override void TickWorld(float delta)
        {
            foreach(var cloud in clouds)
            {
                cloud.Position+=cloud.Direction*cloud.Speed*delta;
                int axis=cloud.Direction.x!=0?0:2;
                float travel=cloud.Position[axis]*cloud.Direction[axis];
                float edge=cloud.HalfSpan+cloud.BaseWidth*cloudOptions.Size;
                if(travel>edge)
                {
                    cloud.Position[axis]=cloud.Direction[axis]*(Mathf.Repeat(travel-edge,2*edge)-edge);
                    RecycleCloud(cloud, false);
                }
                PresentCloud(cloud);
                TrackRestView(cloud, false, true);
            }
            TickPacedClouds(delta);
            TickBoxClouds(delta);
            Physics.SyncTransforms(); // Aim rays use the cloud positions and sizes presented this frame.
            UpdatePlayerScore();
        }
        void ResizeBoxClouds()
        {
            // Every authored box receives a stream. The extra launcher density is apportioned by box weight.
            long totalWeight = 0;
            int activeCount = 0;
            foreach (var stream in boxStreams)
            {
                if (stream.Box && stream.Box.isActiveAndEnabled)
                {
                    totalWeight += Mathf.Max(1, stream.Box.CloudCount);
                    activeCount++;
                }
            }
            int extra = Mathf.Max(0, cloudOptions.Count - activeCount);
            long runningWeight = 0;
            int assignedExtra = 0;
            foreach (var stream in boxStreams)
            {
                if (!stream.Box || !stream.Box.isActiveAndEnabled)
                {
                    continue;
                }
                runningWeight += Mathf.Max(1, stream.Box.CloudCount);
                int nextExtra = (int)(extra * runningWeight / totalWeight);
                int desired = 1 + nextExtra - assignedExtra;
                assignedExtra = nextExtra;
                while (stream.Clouds.Count > desired)
                {
                    int last = stream.Clouds.Count - 1;
                    var pass = stream.Clouds[last];
                    RemoveCloud(pass.Cloud);
                    boxedByTarget.Remove(pass.Cloud.Target);
                    stream.Clouds.RemoveAt(last);
                }
                bool prewarm = stream.Clouds.Count == 0;
                for (int slot = stream.Clouds.Count; slot < desired; slot++)
                {
                    CreateBoxCloud(stream, prewarm ? (slot + .5f) / desired : 0f);
                }
            }
        }
        void CreateBoxCloud(BoxStream stream, float phase)
        {
            int lane = stream.NextLane++;
            int slot = nextCloudIndex++;
            // Independent low-discrepancy spacing across all three axes keeps the lanes apart.
            var sample = new Vector3(
                Mathf.Lerp(.12f, .88f, Mathf.Repeat(lane * .618034f + .21f, 1f)),
                Mathf.Lerp(.12f, .88f, Mathf.Repeat(lane * .414214f + .39f, 1f)),
                Mathf.Lerp(.12f, .88f, Mathf.Repeat(lane * .732051f + .57f, 1f)));
            Vector3 point = stream.Box.SamplePoint(sample);
            Vector3 direction = SkyCloudSpawnBox.TravelDirection(cloudOptions.Direction, slot);
            if (!stream.Box.TryGetRoute(point, direction, out var route))
            {
                return;
            }
            float distance = route.Length * phase;
            Vector3 position = sky.InverseTransformPoint(route.Sample(distance));
            float angularWidth = position.magnitude * Mathf.Lerp(.105f, .155f, Mathf.Repeat(slot * .569840f + .37f, 1f));
            float width = Mathf.Min(Mathf.Max(.35f, angularWidth), route.Length * .28f);
            var cloud = CreateCloudObject(slot, position, width, route.Length / 2f, speedRandom);
            var pass = new BoxCloud
            {
                Stream = stream,
                Cloud = cloud,
                Hitboxes = cloud.Target.GetComponentsInChildren<Collider>(),
                HitboxesEnabled = true,
                HasRoute = true,
                LocalLanePoint = stream.Box.transform.InverseTransformPoint(point),
                Route = route,
                Distance = distance
            };
            stream.Clouds.Add(pass);
            boxedByTarget.Add(cloud.Target, pass);
            ApplyCloudSettings(cloud, true);
            PresentBoxCloud(pass);
        }
        void TickBoxClouds(float delta)
        {
            foreach (var stream in boxStreams)
            {
                var box = stream.Box;
                bool active = box && box.isActiveAndEnabled;
                var matrix = active ? box.transform.localToWorldMatrix : stream.LocalToWorld;
                bool moved = matrix != stream.LocalToWorld;
                bool directionChanged = stream.Direction != cloudOptions.Direction;
                foreach (var pass in stream.Clouds)
                {
                    var cloud = pass.Cloud;
                    if (active && (moved || directionChanged || !pass.HasRoute))
                    {
                        float phase = pass.HasRoute ? pass.Distance / pass.Route.Length : .5f;
                        // A launcher direction edit takes effect through the cloud's current position.
                        Vector3 lanePoint = moved || !pass.HasRoute
                            ? matrix.MultiplyPoint3x4(pass.LocalLanePoint)
                            : pass.Route.Sample(pass.Distance);
                        Vector3 direction = SkyCloudSpawnBox.TravelDirection(cloudOptions.Direction, cloud.Slot);
                        pass.HasRoute = box.TryGetRoute(lanePoint, direction, out var route);
                        if (pass.HasRoute)
                        {
                            pass.Route = route;
                            pass.LocalLanePoint = box.transform.InverseTransformPoint(lanePoint);
                            pass.Distance = moved ? route.Length * phase : Mathf.Clamp(Vector3.Dot(lanePoint - route.Start, route.Direction), 0f, route.Length);
                        }
                    }
                    bool visible = active && pass.HasRoute;
                    if (cloud.Target.gameObject.activeSelf != visible)
                    {
                        cloud.Target.gameObject.SetActive(visible);
                    }
                    if (!visible)
                    {
                        pass.Selectable = false;
                        SetBoxHitboxes(pass, false);
                        cloud.Rim?.Hide();
                        continue;
                    }
                    pass.Distance += cloud.Speed * delta;
                    if (pass.Distance >= pass.Route.Length && delta > 0f)
                    {
                        pass.Distance = Mathf.Repeat(pass.Distance, pass.Route.Length);
                        RecycleCloud(cloud, false, true);
                    }
                    PresentBoxCloud(pass);
                    TrackRestView(cloud, false, pass.Selectable, box.name);
                }
                if (active)
                {
                    stream.LocalToWorld = matrix;
                    stream.Direction = cloudOptions.Direction;
                }
            }
        }
        void PresentBoxCloud(BoxCloud pass)
        {
            float edgeScale = pass.Route.EdgeScale(pass.Distance);
            var cloud = pass.Cloud;
            cloud.Position = sky.InverseTransformPoint(pass.Route.Sample(pass.Distance));
            cloud.Target.transform.localScale = Vector3.one * (cloudOptions.Size * Mathf.Max(.0001f, edgeScale));
            pass.Selectable = edgeScale >= SelectableVisibility;
            SetBoxHitboxes(pass, pass.Selectable && cloud.CanMark);
            PresentCloud(cloud, pass.Selectable);
        }
        static void SetBoxHitboxes(BoxCloud pass, bool enabled)
        {
            if (pass.HitboxesEnabled == enabled)
            {
                return;
            }
            pass.HitboxesEnabled = enabled;
            foreach (var hitbox in pass.Hitboxes)
            {
                if (hitbox)
                {
                    hitbox.enabled = enabled;
                }
            }
        }
        void TickPacedClouds(float delta)
        {
            if (pacedClouds.Count == 0)
            {
                return;
            }

            bool changingDirection = pacedDirection != cloudOptions.Direction;
            bool visible = cloudOptions.StaggeredCloudArrivals && !changingDirection;
            pacedVisibility = Mathf.MoveTowards(pacedVisibility, visible ? 1f : 0f, delta / PacedTransitionSeconds);
            if (pacedVisibility == 0f)
            {
                if (!cloudOptions.StaggeredCloudArrivals)
                {
                    foreach (var pass in pacedClouds)
                    {
                        RemoveCloud(pass.Cloud);
                    }
                    pacedClouds.Clear();
                    pacedByTarget.Clear();
                    return;
                }
                if (changingDirection)
                {
                    // Reorient while hidden without moving or resetting the rest of the sky.
                    PlacePacedRoutes();
                }
            }
            foreach (var pass in pacedClouds)
            {
                pass.Progress += pass.Cloud.Speed * delta;
                if (pass.Progress > PacedHalfSpan)
                {
                    pass.Progress = Mathf.Repeat(pass.Progress + PacedHalfSpan, 2f * PacedHalfSpan) - PacedHalfSpan;
                    RecycleCloud(pass.Cloud, true);
                }
                PresentPacedCloud(pass);
                TrackRestView(pass.Cloud, true, IsPacedPassSelectable(pass));
            }
        }
        void PresentPacedCloud(PacedCloud pass)
        {
            float edgeProgress = Mathf.Clamp01((PacedHalfSpan - Mathf.Abs(pass.Progress)) / PacedEdgeFade);
            pass.Visibility = Mathf.SmoothStep(0f, 1f, edgeProgress) * Mathf.SmoothStep(0f, 1f, pacedVisibility);
            pass.Cloud.Position = pass.Centre + pass.Cloud.Direction * pass.Progress;
            // Cloud materials are opaque. Shrink smoothly to a sub-pixel size before wrapping.
            pass.Cloud.Target.transform.localScale = Vector3.one * (cloudOptions.Size * Mathf.Max(.0001f, pass.Visibility));
            bool selectable = IsPacedPassSelectable(pass);
            SetPacedHitbox(pass, pass.Cloud.CanMark && selectable);
            PresentCloud(pass.Cloud, selectable);
        }
        void TrackRestView(PassingCloud cloud, bool paced, bool visible, string spawnBox = null)
        {
            // The calibrated direction stays fixed while the player looks around.
            bool inside = visible && Vector3.Dot(cloud.Position.normalized, restForward) >= RestViewDot;
            if (inside && !cloud.InsideRestView && !cloud.Target.Marked && IsPlaying)
            {
                LogEvent("CloudreachRestViewEntered", new
                {
                    TargetId = cloud.Target.Id, StaggeredPass = paced, SpawnBox = spawnBox, RestViewHalfAngle,
                    SecondsSincePreviousEntry = WorldTime - lastRestViewEntry,
                    SecondsSincePreviousPacedEntry = paced ? WorldTime - lastPacedEntry : null
                });
                lastRestViewEntry = WorldTime;
                if (paced)
                {
                    lastPacedEntry = WorldTime;
                }
            }
            cloud.InsideRestView = inside;
        }
        void RecycleCloud(PassingCloud cloud, bool paced, bool boxed = false)
        {
            var target=cloud.Target;
            UnregisterTarget(target);
            target.Id=System.Guid.NewGuid().ToString("N");
            RestoreCloudSelection(cloud);
            // Registration needs an enabled collider. The route presents its fade again this frame.
            if (paced && pacedByTarget.TryGetValue(target, out var pacedPass))
            {
                SetPacedHitbox(pacedPass, true);
            }
            else if (boxed && boxedByTarget.TryGetValue(target, out var pass))
            {
                SetBoxHitboxes(pass, true);
            }
            cloud.Target=RegisterTarget(target.gameObject,"PassingCloud",target.Index);
            cloud.InsideRestView = false;
            cloud.SpeedFraction=(float)(paced ? pacedSpeedRandom : speedRandom).NextDouble();
            ApplyCloudSettings(cloud, paced || boxed);
        }
        void RemoveCloud(PassingCloud cloud, bool layoutChanged = false)
        {
            UnregisterTarget(cloud.Target, layoutChanged ? "CloudLayoutChanged" : "Departed", layoutChanged);
            cloudsByTarget.Remove(cloud.Target);
            foreach (var collider in cloud.Target.GetComponentsInChildren<Collider>(true))
            {
                collider.enabled = false;
            }
            cloud.Target.gameObject.SetActive(false);
            Destroy(cloud.Target.gameObject);
        }
        protected override void GameSettingsChanged(bool initializing)
        {
            if(!sky)return;
            if (appliedBoxPreference != UseCloudSpawnBoxes)
            {
                var boxes = SelectedSpawnBoxes();
                appliedBoxPreference = UseCloudSpawnBoxes;
                if ((boxStreams.Count > 0) != (boxes.Length > 0))
                {
                    ReplaceMovingClouds(boxes);
                    UpdatePlayerScore();
                    return;
                }
            }
            if (boxStreams.Count > 0)
            {
                ResizeBoxClouds();
                foreach (var pass in boxedByTarget.Values)
                {
                    ApplyCloudSettings(pass.Cloud, true);
                }
                TickBoxClouds(0f);
                UpdatePlayerScore();
                return;
            }
            while(clouds.Count>cloudOptions.Count)
            {
                // Keep more of the clouds closest to the resting position.
                PassingCloud remove=null;
                foreach(var cloud in clouds)
                    if(remove==null || cloud.Position.sqrMagnitude>remove.Position.sqrMagnitude)remove=cloud;
                RemoveCloud(remove);
                clouds.Remove(remove);
            }
            while(clouds.Count<cloudOptions.Count)CreateCloud();
            foreach(var cloud in clouds)ApplyCloudSettings(cloud);
            if (cloudOptions.StaggeredCloudArrivals && pacedClouds.Count == 0)
            {
                CreatePacedClouds(0f);
            }
            foreach (var pass in pacedClouds)
            {
                ApplyCloudSettings(pass.Cloud, true);
            }
            UpdatePlayerScore();
        }
        void ApplyCloudSettings(PassingCloud cloud, bool paced = false)
        {
            if (!paced)
            {
                cloud.Direction = DirectionFor(cloud.Slot);
                cloud.Target.transform.localScale = Vector3.one * cloudOptions.Size;
            }
            cloud.Speed=cloudOptions.RandomSpeed?Mathf.Lerp(cloudOptions.MinSpeed,cloudOptions.MaxSpeed,cloud.SpeedFraction):cloudOptions.Speed;
            if(!cloud.Target.Marked)TintUnmarkedCloud(cloud.Target);
        }
        void TintUnmarkedCloud(SkyTarget target)
        {
            if(!ColorUtility.TryParseHtmlString(cloudOptions.Tint,out var tint))tint=new Color(0.96f,0.965f,0.91f);
            target.Tint(tint);
        }
        void RestoreCloudSelection(PassingCloud cloud)
        {
            cloud.MarkLevel = 0;
            cloud.NextMarkAt = 0d;
            cloud.MarkReady = cloud.AwaitingLookAway = false;
            cloud.Rim?.Hide();
            cloud.Target.Marked = false;
            SetCloudHitboxes(cloud.Target, true);
        }
        void SetCloudHitboxes(SkyTarget target, bool enabled)
        {
            if (boxedByTarget.TryGetValue(target, out var boxed))
            {
                SetBoxHitboxes(boxed, enabled && boxed.Selectable);
                return;
            }
            if (pacedByTarget.TryGetValue(target, out var pass))
            {
                SetPacedHitbox(pass, enabled && IsPacedPassSelectable(pass));
                return;
            }
            if (cloudsByTarget.TryGetValue(target, out var cloud))
            {
                cloud.Hitbox.enabled = enabled;
            }
        }
        static void SetPacedHitbox(PacedCloud pass, bool enabled)
        {
            if (pass.HitboxEnabled != enabled)
            {
                pass.HitboxEnabled = enabled;
                pass.Hitbox.enabled = enabled;
            }
        }
        Vector3 DirectionFor(int index)
        {
            switch(cloudOptions.Direction)
            {
                case "FromLeft":return Vector3.right;
                case "FromRight":return Vector3.left;
                // From the resting view, far-to-near screen motion follows the level sky depth axis.
                case "FromTop":return Vector3.forward;
                case "FromBottom":return Vector3.back;
                default:return index%2==0?Vector3.right:Vector3.left;
            }
        }
        void PresentCloud(PassingCloud cloud, bool selectable = true)
        {
            var target=cloud.Target.transform;
            target.localPosition=cloud.Position;

            if(!cloudOptions.CloudRotation)
            {
                // The model keeps its imported rotation under this upright world-space root.
                target.rotation=Quaternion.identity;
            }
            else
            {
                // The models are viewed from local -Z. Use the resting frame's up to keep roll steady.
                Vector3 awayFromHead=target.position-Input.Head.transform.position;
                if(awayFromHead.sqrMagnitude>0.0001f)
                {
                    target.rotation=Quaternion.LookRotation(awayFromHead,WorldFrame.up);
                }
            }
            UpdateMarkReadiness(cloud, selectable);
        }

        void UpdateMarkReadiness(PassingCloud cloud, bool selectable)
        {
            if (!IsPlaying || cloud.MarkLevel == 0 || cloud.MarkLevel >= MarkColors.Length)
            {
                cloud.Rim?.Hide();
                return;
            }

            // Cooldown hitboxes are disabled so the cloud does not intercept aims at clouds behind it.
            if (cloud.AwaitingLookAway && Input.HeadTracked && !IsHeadOnCloud(cloud))
            {
                cloud.AwaitingLookAway = false;
            }

            double timeSinceReady = SessionTime - cloud.NextMarkAt;
            if (timeSinceReady < 0d)
            {
                return;
            }
            if (!cloud.MarkReady)
            {
                cloud.MarkReady = true;
                SetCloudHitboxes(cloud.Target, true);
                MakeAvailable(cloud.Target);
                LogEvent("CloudreachMarkReady", new { TargetId = cloud.Target.Id, NextMarkLevel = cloud.MarkLevel + 1 });
            }

            if (selectable && timeSinceReady < MarkPulseSeconds)
            {
                float strength = Mathf.Sin(Mathf.PI * (float)timeSinceReady / MarkPulseSeconds);
                cloud.Rim ??= CloudMarkRim.Create(cloud.Target.transform);
                cloud.Rim?.Set(MarkColors[cloud.MarkLevel], strength);
            }
            else
            {
                cloud.Rim?.Hide();
            }
        }

        bool IsHeadOnCloud(PassingCloud cloud)
        {
            var head = Input.Head.transform;
            var hitbox = cloud.Hitbox;
            var cloudTransform = hitbox.transform;
            var localRay = new Ray(cloudTransform.InverseTransformPoint(head.position),
                cloudTransform.InverseTransformVector(head.forward));
            return new Bounds(hitbox.center, hitbox.size).IntersectRay(localRay);
        }
        void CreatePlayerScore()
        {
            var panel=new GameObject("Cloudreach player score",typeof(RectTransform),typeof(Canvas));
            PlayerScorePanel=panel.transform;PlayerScorePanel.SetParent(Input.Head.transform,false);
            panel.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;
            ((RectTransform)PlayerScorePanel).sizeDelta=ScoreSize;
            panel.AddComponent<CloudreachScoreCloud>().raycastTarget=false;
            var label=new GameObject("Score",typeof(RectTransform),typeof(TextMeshProUGUI));
            label.transform.SetParent(PlayerScorePanel,false);
            var rect=(RectTransform)label.transform;
            rect.anchorMin=new Vector2(.13f,.18f);
            rect.anchorMax=new Vector2(.87f,.58f);
            rect.offsetMin=rect.offsetMax=Vector2.zero;
            scoreText=label.GetComponent<TextMeshProUGUI>();scoreText.font=TMP_Settings.defaultFontAsset;
            scoreText.fontSize=32;scoreText.fontStyle=FontStyles.Bold;scoreText.alignment=TextAlignmentOptions.Center;
            scoreText.color=new Color(.10f,.26f,.24f);scoreText.raycastTarget=false;
            PlacePlayerScore();
            UpdatePlayerScore();
        }

        void PlacePlayerScore()
        {
            // Use a conservative angular inset for stereo views.
            Vector3 position = new Vector3(.58f, .43f, ScoreDepth);
            float scale = ScoreScale;
            if (!Input.IsXR)
            {
                var head = Input.Head;
                Vector3 corner = head.ViewportToWorldPoint(new Vector3(.95f, .92f, ScoreDepth));
                position = head.transform.InverseTransformPoint(corner);
                scale = Mathf.Min(scale, 2f * position.x / ScoreSize.x);
                position -= new Vector3(ScoreSize.x, ScoreSize.y, 0) * (scale * .5f);
            }
            PlayerScorePanel.localScale = Vector3.one * scale;
            PlayerScorePanel.localPosition = position;
        }

        void UpdatePlayerScore()
        {
            if(!PlayerScorePanel)return;
            bool visible=cloudOptions.ShowPlayerScore && (IsPlaying || State==SkySessionState.Paused);
            PlayerScorePanel.gameObject.SetActive(visible);
            if(visible)PlacePlayerScore();
            if(lastDisplayedScore!=Score){scoreText.text="Score: "+Score;lastDisplayedScore=Score;}
        }
        protected override void SessionStarted()
        {
            lastRestViewEntry = lastPacedEntry = null;
            UpdatePlayerScore();
        }
        protected override void SessionEnded(string reason)
        {
            if(PlayerScorePanel)PlayerScorePanel.gameObject.SetActive(false);
            foreach (var cloud in clouds)
            {
                ClearMark(cloud);
            }
            foreach (var pass in pacedClouds)
            {
                ClearMark(pass.Cloud);
            }
            foreach (var pass in boxedByTarget.Values)
            {
                ClearMark(pass.Cloud);
            }
        }
        void ClearMark(PassingCloud cloud)
        {
            if (cloud.Target.Marked)
            {
                RestoreCloudSelection(cloud);
                TintUnmarkedCloud(cloud.Target);
            }
        }
        bool IsPacedPassSelectable(PacedCloud pass) =>
            cloudOptions.StaggeredCloudArrivals && pass.Visibility >= SelectableVisibility;

        protected override bool CanSelect(SkyTarget target, bool gaze)
        {
            return target && cloudsByTarget.TryGetValue(target, out var cloud) && cloud.CanMark &&
                (!gaze || !cloud.AwaitingLookAway) &&
                (!boxedByTarget.TryGetValue(target, out var boxed) || boxed.Selectable) &&
                (!pacedByTarget.TryGetValue(target, out var pass) || IsPacedPassSelectable(pass));
        }

        protected override object DescribeTarget(SkyTarget target) =>
            cloudsByTarget.TryGetValue(target, out var cloud) ? CloudPassDetails(cloud) : null;

        object CloudPassDetails(PassingCloud cloud, int earnedLevel = 0)
        {
            var target = cloud.Target;
            bool paced = pacedByTarget.TryGetValue(target, out var pass);
            bool boxed = boxedByTarget.TryGetValue(target, out var boxPass);
            bool selected = earnedLevel > 0;
            int level = selected ? earnedLevel : cloud.MarkLevel;

            return new
            {
                CloudSlot = cloud.Slot + 1,
                StaggeredPass = paced,
                SpawnBox = boxed && boxPass.Stream.Box ? boxPass.Stream.Box.name : null,
                CloudVariant = cloud.ModelIndex,
                CloudModel = cloud.ModelName,
                WidthMetres = cloud.WidthAtUnitScale * cloudOptions.Size,
                SpeedMetresPerSecond = cloud.Speed,
                TravelDirectionSkyLocal = boxed ? sky.InverseTransformDirection(boxPass.Route.Direction) : cloud.Direction,
                TravelDirectionWorld = boxed ? boxPass.Route.Direction : sky.TransformDirection(cloud.Direction),
                RouteHalfSpanMetres = boxed ? boxPass.Route.Length / 2f : paced ? cloud.HalfSpan : cloud.HalfSpan + cloud.BaseWidth * cloudOptions.Size,
                RouteStartWorld = boxed ? (Vector3?)boxPass.Route.Start : null,
                RouteEndWorld = boxed ? (Vector3?)boxPass.Route.End : null,
                PositionInSky = target.transform.localPosition,
                MarkedWorldPosition = selected ? target.transform.position : (Vector3?)null,
                MarkLevel = level,
                PreviousMarkLevel = selected ? cloud.MarkLevel : (int?)null,
                MarkColor = level > 0 ? "#" + ColorUtility.ToHtmlStringRGB(MarkColors[level - 1]) : null,
                RepeatMark = selected && cloud.MarkLevel > 0,
                PointsForMark = selected ? earnedLevel : (int?)null,
                NextMarkLevel = level < MarkColors.Length ? level + 1 : (int?)null
            };
        }

        protected override void SelectTarget(SkyTarget target,string method)
        {
            bool gaze = method == "HeadDwell";
            if (!IsPlaying || !CanSelect(target, gaze))
            {
                return;
            }

            var cloud = cloudsByTarget[target];
            int earnedLevel = cloud.MarkLevel + 1;
            Award(target, earnedLevel, method, CloudPassDetails(cloud, earnedLevel));
            cloud.MarkLevel = earnedLevel;
            cloud.MarkReady = false;
            bool hasNextLevel = earnedLevel < MarkColors.Length;
            cloud.NextMarkAt = hasNextLevel ? SessionTime + MarkCooldownSeconds : 0d;
            cloud.AwaitingLookAway = hasNextLevel && (gaze || (Input.HeadTracked && IsHeadOnCloud(cloud)));
            cloud.Rim?.Hide();
            SetCloudHitboxes(target, false);
            target.Tint(MarkColors[earnedLevel - 1]);
            UpdatePlayerScore();
        }
        public override Dictionary<string,object> AdditionalSettings()=>new Dictionary<string,object>
        {
            {"CloudCount",CloudCount},{"CloudVariants",CloudModels?.Length??0},
            {"CloudRouteMode",CloudRouteMode},
            {"CloudSpawnBoxCount",boxStreams.Count},
            {"StaggeredCloudArrivals",boxStreams.Count == 0 && cloudOptions.StaggeredCloudArrivals},{"StaggeredCloudCount",PacedCloudCount},
            {"RestViewHalfAngleDegrees",RestViewHalfAngle},
            {"CloudSpeedMetresPerSecond",cloudOptions.Speed},{"CloudSizeMultiplier",cloudOptions.Size},
            {"CloudTint",cloudOptions.Tint},{"CloudSourceDirection",cloudOptions.Direction},{"ShowPlayerScore",cloudOptions.ShowPlayerScore},
            {"CloudRotation",cloudOptions.CloudRotation},
            {"SkyHalfExtentMetres",SkyHalfExtent},{"AllPassingCloudsSelectable",true},
            {"CloudRandomSpeed",cloudOptions.RandomSpeed},{"CloudMinSpeedMetresPerSecond",cloudOptions.MinSpeed},
            {"CloudMaxSpeedMetresPerSecond",cloudOptions.MaxSpeed},
            {"WorldRunsBeforeAndAfterSession",true},{"MarkedCloudsContinueMoving",true},
            {"MarkLevelCount",MarkColors.Length},{"MarkCooldownSeconds",MarkCooldownSeconds},{"MarkPulseSeconds",MarkPulseSeconds},
            {"PointsByMarkLevel",Enumerable.Range(1,MarkColors.Length).ToArray()},{"UnmarkedDeparturesPenalty",0}
        };
    }
}
