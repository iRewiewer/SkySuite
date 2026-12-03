using System;
using System.Collections.Generic;
using Cloudreach;
using SkySuite;
using UnityEngine;

namespace Rainkeeper
{
    /// <summary>Clouds keep drifting while each round starts with fresh gardens.</summary>
    public sealed class RainkeeperGame : SkyGameBase
    {
        public override string GameTitle => "Rainkeeper";
        public override string GameDescription => "Bring rain to the floating gardens. When a gray cloud gains a gold outline, select it with the trigger or by holding the head reticle on it.";
        public override CloudPosture DefaultPosture => CloudPosture.Seated;
        public override int DefaultInputMode => 2;
        [Tooltip("Shared wind speed for every cloud, in metres per second.")]
        [Min(0.1f)] public float CloudSpeed = 0.8f;
        public bool UseZoneCloudSpeed;
        [Tooltip("Cloud speed directly over a watering zone when the override is enabled.")]
        [Min(.1f)] public float ZoneCloudSpeed = 0.8f;
        [Tooltip("Spacing between watering clouds along each garden's route, in metres.")]
        [Min(1f)] public float CloudSpacing = 19f;
        [Tooltip("Number of moving sky clouds at each altitude, outside the garden routes.")]
        [Range(2, SkyLaunchSettings.MaximumRainkeeperSkyDensity)] public int SkyCloudsPerAltitude = 8;
        [Tooltip("Horizontal reach of the moving cloud routes around the islands, in metres.")]
        [Min(30f)] public float SkyReach = 66f;
        [Tooltip("Half the base length of the selection window before the garden centre.")]
        [Range(0.3f, 2f)] public float TimingHalfWidth = 1.05f;
        [Range(1f, 5f)] public float RainDuration = 2.8f;
        [Tooltip("Place each centre at the top of an island in the scene. The cloud lane height is relative to that centre.")]
        public GardenLocation[] GardenLocations = Array.Empty<GardenLocation>();
        public int CloudCount => flights.Count;
        public int GardenCount => gardens.Count;
        public int WateredCount { get; private set; }
        public string LastFeedback { get; private set; } = "Wait for a cloud's outline to turn gold.";
        public override RainkeeperOptions RainOptions => new RainkeeperOptions
        {
            CloudSpeed = CloudSpeed, GardenCloudSpacing = CloudSpacing, SkyCloudsPerAltitude = SkyCloudsPerAltitude,
            UseZoneCloudSpeed = UseZoneCloudSpeed, ZoneCloudSpeed = ZoneCloudSpeed
        };

        static readonly Color Ivory = new Color(0.94f, 0.97f, 1f);
        static readonly Color UnmarkedRainCloud = new Color(0.56f, 0.58f, 0.62f);
        static readonly Color ReadyRing = new Color(1f, 0.85f, 0.40f);
        static readonly Color Watered = new Color(0.52f, 0.82f, 0.95f);
        const float WateringApproachSpeed = 0.5f;
        const float MistimedClickBuffer = 1.5f;
        const float DownstreamClickRange = 4f;
        readonly List<Flight> flights = new List<Flight>();
        readonly List<Garden> gardens = new List<Garden>();
        readonly List<Behaviour> suspendedCloudMotion = new List<Behaviour>();
        readonly List<(int Garden, RainkeeperCloudRoute Route)> gardenRoutes = new List<(int, RainkeeperCloudRoute)>();
        readonly Dictionary<string, Flight> flightById = new Dictionary<string, Flight>();
        SkyCloudSpawnBox[] spawnBoxes = Array.Empty<SkyCloudSpawnBox>();
        bool appliedUseCloudSpawnBoxes;
        string appliedBoxDirection;
        Transform world, cloudRoot;
        Vector3 skyCentre;
        float skyReach, skyLeft, skyRight;
        int serial, sessionWatered;
        RainkeeperRoundMessage roundMessage;

        static readonly float[] SkyAltitudes = { -12f, -5f, 8f, 19f, 32f, 47f };
        // Keep the same default lanes and interleave the two sides as density changes.
        static readonly int[] SkySlotOrder = { 0, 5, 2, 6, 4, 1, 7, 3, 8, 9, 10, 11 };
        float SharedSpeed => Mathf.Max(.1f, CloudSpeed);
        float WateringSpeed => UseZoneCloudSpeed ? Mathf.Max(.1f, ZoneCloudSpeed) : SharedSpeed;

        [Serializable]
        public sealed class GardenLocation
        {
            public Transform Centre;
            [Min(0.5f)] public float CloudHeight = 2.3f;
        }
        sealed class Flight
        {
            public SkyTarget Target;
            public RainkeeperCloudRoute Route;
            public RainCloudOutline Outline;
            public Collider[] Hitboxes;
            public int Lane, SkyRank;
            public float Offset, Width, WateringStartOffset, LastAttempt = -100;
            public float WidthAtUnitScale;
            public Color Tint;
            public bool InWindow, Registered;
        }
        sealed class Garden
        {
            public string Name;
            public Vector3 Centre;
            public float CloudY, RainStartsAt, RainingUntil;
            public int Growth, Waterings;
            public Flight WateringCloud;
            public Transform Rain;
            public Transform[] Drops;
            public Vector3[] DropPositions;
            public GameObject[][] PlantStages;
            public LineRenderer Ring;
            public bool HasCloud;

            public bool IsWatering(float worldTime) => WateringCloud != null && worldTime < RainingUntil;
            public bool IsRaining(float worldTime) => IsWatering(worldTime) && worldTime >= RainStartsAt;

            public void ReleaseWateringCloud()
            {
                WateringCloud = null;
                RainStartsAt = RainingUntil = 0f;
            }
        }

        protected override void CreateWorld()
        {
            world = new GameObject("Rainkeeper gameplay").transform;
            // The gardens stay aligned to the scene when the player's view is recalibrated.
            world.SetParent(transform, false);
            if (EnvironmentLayout)
            {
                EnvironmentLayout.AdoptHome(WorldFrame);
                EnvironmentLayout.AdoptScenery(WorldFrame);
            }
            foreach (var location in GardenLocations ?? Array.Empty<GardenLocation>())
            {
                if (location == null || !location.Centre) continue;
                Vector3 centre = world.InverseTransformPoint(location.Centre.position);
                CreateGarden(location.Centre.name, centre, centre.y + location.CloudHeight, gardens.Count);
            }
            PopulateSky();
            LogEvent("rainkeeper_world_created", new { gardens = gardens.Count, prewarmedClouds = flights.Count });
        }

        protected override void TickWorld(float delta)
        {
            foreach (var garden in gardens) garden.HasCloud = false;
            foreach (var flight in flights) TickCloud(flight, delta);
            foreach (var garden in gardens) TickGarden(garden);
        }

        void PopulateSky()
        {
            cloudRoot = new GameObject("Moving clouds").transform;
            cloudRoot.SetParent(world, false);
            cloudRoot.rotation = Quaternion.identity;
            appliedUseCloudSpawnBoxes = UseCloudSpawnBoxes;
            PopulateCloudRoutes(FindRequestedSpawnBoxes());
        }

        SkyCloudSpawnBox[] FindRequestedSpawnBoxes() => UseCloudSpawnBoxes
            ? SkyCloudSpawnBox.FindActive(gameObject.scene)
            : Array.Empty<SkyCloudSpawnBox>();

        void PopulateCloudRoutes(SkyCloudSpawnBox[] boxes)
        {
            spawnBoxes = boxes;
            if (spawnBoxes.Length > 0)
            {
                FreezeAuthoredCloudDrift();
                PopulateBoxRoutes();
                return;
            }

            RestoreAuthoredCloudDrift();
            appliedBoxDirection = null;
            skyCentre = cloudRoot.InverseTransformPoint(Input.transform.position);
            skyReach = Mathf.Max(30f, SkyReach);
            skyLeft = skyCentre.x - skyReach;
            skyRight = skyCentre.x + skyReach;
            float clearance = WateringApproachClearance();
            for (int index = 0; index < gardens.Count; index++)
            {
                var crossing = cloudRoot.InverseTransformPoint(GardenCrossing(gardens[index]));
                gardenRoutes.Add((index, new RainkeeperCloudRoute(crossing, skyLeft, skyRight, clearance, DownstreamClickRange)));
            }
            RefreshGardenDensity();
            RefreshSkyDensity(0);
        }

        Vector3 GardenCrossing(Garden garden) =>
            world.TransformPoint(new Vector3(garden.Centre.x, garden.CloudY, garden.Centre.z));

        float WateringApproachClearance()
        {
            return Mathf.Max(DownstreamClickRange, WateringWindowWidth() + MistimedClickBuffer);
        }

        void PopulateBoxRoutes()
        {
            appliedBoxDirection = CloudBoxDirection;
            Vector3 direction = SkyCloudSpawnBox.TravelDirection(appliedBoxDirection);
            for (int index = 0; index < gardens.Count; index++)
            {
                Vector3 crossing = GardenCrossing(gardens[index]);
                RainkeeperCloudRoute best = null;
                foreach (var box in spawnBoxes)
                {
                    if (!box || !box.Contains(crossing) || !box.TryGetRoute(crossing, direction, out var clipped))
                    {
                        continue;
                    }

                    float crossingDistance = Vector3.Dot(crossing - clipped.Start, clipped.Direction);
                    var candidate = new RainkeeperCloudRoute(clipped, crossingDistance, box.name);
                    if (candidate.VisibleApproachDistance <= .01f ||
                        (best != null && candidate.VisibleApproachDistance <= best.VisibleApproachDistance))
                    {
                        continue;
                    }
                    best = candidate;
                }
                if (best != null)
                {
                    // Overlapping boxes must not give a garden multiple copies of the same watering lane.
                    gardenRoutes.Add((index, best));
                }
            }
            RefreshGardenDensity();
            RefreshBoxDensity(0);
        }

        void FreezeAuthoredCloudDrift()
        {
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                foreach (var motion in root.GetComponentsInChildren<SkySuite.Prefabs.PrefabCloudDrift>())
                {
                    SuspendCloudMotion(motion);
                }
                foreach (var motion in root.GetComponentsInChildren<RainkeeperSceneryMotion>())
                {
                    // Only the legacy cloud layers use horizontal wrap. Island bob/sway remains active.
                    if (motion.HorizontalWrapHalfWidth > 0f && motion.DriftVelocity.sqrMagnitude > 0f)
                    {
                        SuspendCloudMotion(motion);
                    }
                }
            }
        }

        void SuspendCloudMotion(Behaviour motion)
        {
            if (motion.enabled)
            {
                suspendedCloudMotion.Add(motion);
                motion.enabled = false;
            }
        }

        void RestoreAuthoredCloudDrift()
        {
            foreach (var motion in suspendedCloudMotion)
            {
                if (motion)
                {
                    motion.enabled = true;
                }
            }
            suspendedCloudMotion.Clear();
        }

        protected override void ApplyRainOptions(RainkeeperOptions options)
        {
            bool spacingChanged = CloudSpacing != options.GardenCloudSpacing;
            int previousSkyDensity = Mathf.Clamp(SkyCloudsPerAltitude, 2, SkyLaunchSettings.MaximumRainkeeperSkyDensity);
            CloudSpeed = options.CloudSpeed;
            CloudSpacing = options.GardenCloudSpacing;
            SkyCloudsPerAltitude = options.SkyCloudsPerAltitude;
            UseZoneCloudSpeed = options.UseZoneCloudSpeed;
            ZoneCloudSpeed = options.ZoneCloudSpeed;
            if (!cloudRoot)
            {
                return;
            }

            if (appliedUseCloudSpawnBoxes != UseCloudSpawnBoxes)
            {
                appliedUseCloudSpawnBoxes = UseCloudSpawnBoxes;
                var requestedBoxes = FindRequestedSpawnBoxes();
                if (requestedBoxes.Length != spawnBoxes.Length)
                {
                    RebuildCloudRoutes(requestedBoxes);
                    if (IsPlaying || State == SkySessionState.Paused)
                    {
                        ShowWateringGuidance();
                    }
                    return;
                }
            }
            if (spawnBoxes.Length > 0 && appliedBoxDirection != CloudBoxDirection)
            {
                RebuildCloudRoutes(spawnBoxes);
                return;
            }
            if (spawnBoxes.Length == 0)
            {
                spacingChanged |= UpdateLegacyWateringClearance();
            }
            if (spacingChanged)
            {
                RefreshGardenDensity();
            }
            if (previousSkyDensity != SkyCloudsPerAltitude)
            {
                if (spawnBoxes.Length > 0)
                {
                    RefreshBoxDensity(previousSkyDensity);
                }
                else
                {
                    RefreshSkyDensity(previousSkyDensity);
                }
            }
        }

        bool UpdateLegacyWateringClearance()
        {
            float clearance = WateringApproachClearance();
            bool changed = false;
            foreach (var (_, route) in gardenRoutes)
            {
                changed |= route.SetCrossingClearance(clearance, DownstreamClickRange);
            }
            if (changed)
            {
                foreach (var flight in flights)
                {
                    if (flight.Lane >= 0)
                    {
                        TickCloud(flight, 0f);
                    }
                }
            }
            return changed;
        }

        protected override void WorldRecalibrated()
        {
            if (spawnBoxes.Length > 0 && Array.Exists(spawnBoxes, box => box && box.transform.IsChildOf(WorldFrame)))
            {
                RebuildCloudRoutes(spawnBoxes);
            }
        }

        void RebuildCloudRoutes(SkyCloudSpawnBox[] boxes)
        {
            while (flights.Count > 0)
            {
                RemoveCloud(flights[flights.Count - 1], "CloudLayoutChanged", true);
            }
            gardenRoutes.Clear();
            foreach (var garden in gardens)
            {
                garden.HasCloud = false;
            }
            PopulateCloudRoutes(boxes);
        }

        void RefreshGardenDensity()
        {
            for (int lane = 0; lane < gardenRoutes.Count; lane++)
            {
                var (garden, route) = gardenRoutes[lane];
                int desired = Mathf.CeilToInt(Mathf.Clamp(route.Length / Mathf.Max(1f, CloudSpacing), 1f, 64f));
                var current = flights.FindAll(flight => flight.Route == route);
                if (current.Count == desired) continue;
                if (current.Count == 0)
                {
                    float spacing = route.Length / desired;
                    float first = -Mathf.Min(3f * WateringSpeed, WateringWindowWidth(route));
                    first -= spacing * lane / gardenRoutes.Count;
                    if (route.IsWorldSpace)
                    {
                        first = Mathf.Max(first, route.StartOffset + Mathf.Min(.25f, route.Length * .25f));
                    }
                    for (int index = 0; index < desired; index++)
                    {
                        AddCloud(route, garden, route.Wrap(first + spacing * index));
                    }
                    continue;
                }
                current.Sort((a, b) => a.Offset.CompareTo(b.Offset));
                while (current.Count > desired)
                {
                    // Remove closely spaced flights first and prefer leaving the current approach in place.
                    int removeIndex = 0;
                    float smallest = float.PositiveInfinity;
                    for (int index = 0; index < current.Count; index++)
                    {
                        if (gardens[garden].WateringCloud == current[index])
                        {
                            continue;
                        }
                        float pair = CloudGap(current, index, route.Length) +
                            CloudGap(current, (index + current.Count - 1) % current.Count, route.Length);
                        if (current[index].Registered) pair += route.Length;
                        if (pair >= smallest) continue;
                        smallest = pair;
                        removeIndex = index;
                    }
                    RemoveCloud(current[removeIndex]);
                    current.RemoveAt(removeIndex);
                }
                while (current.Count < desired)
                {
                    int largestIndex = 0;
                    for (int index = 1; index < current.Count; index++)
                        if (CloudGap(current, index, route.Length) > CloudGap(current, largestIndex, route.Length)) largestIndex = index;
                    float offset = route.Wrap(current[largestIndex].Offset + CloudGap(current, largestIndex, route.Length) * .5f);
                    current.Add(AddCloud(route, garden, offset));
                    current.Sort((a, b) => a.Offset.CompareTo(b.Offset));
                }
            }
        }

        static float CloudGap(List<Flight> ordered, int index, float length)
        {
            float next = index + 1 < ordered.Count ? ordered[index + 1].Offset : ordered[0].Offset + length;
            return next - ordered[index].Offset;
        }

        void RefreshSkyDensity(int previous)
        {
            int desired = Mathf.Clamp(SkyCloudsPerAltitude, 2, SkyLaunchSettings.MaximumRainkeeperSkyDensity);
            for (int index = flights.Count - 1; index >= 0; index--)
                if (flights[index].SkyRank >= desired) RemoveCloud(flights[index]);

            for (int rank = previous; rank < desired; rank++)
            for (int altitude = 0; altitude < SkyAltitudes.Length; altitude++)
            {
                int slot = SkySlot(rank);
                int index = slot * SkyAltitudes.Length + altitude;
                float y = SkyAltitudes[altitude] + Mathf.Lerp(-1.3f, 1.3f, Mathf.Repeat(index * .618034f, 1f));
                bool behind = slot < 5 || slot >= 8 && slot % 2 == 0;
                float sideFraction = slot < 5 ? (slot + .5f) / 5f : slot < 8 ? (slot - 4.5f) / 3f : .27f + (slot - 8) * .19f;
                float depth = Mathf.Repeat(sideFraction + altitude * .37f, 1f);
                float depthReach = skyReach * Mathf.Lerp(.95f, .55f, altitude / (SkyAltitudes.Length - 1f));
                float depthOffset = Mathf.Lerp(skyReach * (behind ? .16f : .37f), depthReach, depth);
                var position = skyCentre + new Vector3(0f, y, behind ? -depthOffset : depthOffset);
                var route = new RainkeeperCloudRoute(position, skyLeft, skyRight);
                float phase = Mathf.Repeat(index * .754878f + .17f + WorldTime * SharedSpeed / route.Length, 1f);
                AddCloud(route, -1, route.StartOffset + route.Length * phase, rank);
            }
        }

        void RefreshBoxDensity(int previous)
        {
            int desired = Mathf.Clamp(SkyCloudsPerAltitude, 2, SkyLaunchSettings.MaximumRainkeeperSkyDensity);
            for (int index = flights.Count - 1; index >= 0; index--)
            {
                if (flights[index].SkyRank >= desired)
                {
                    RemoveCloud(flights[index]);
                }
            }

            Vector3 direction = SkyCloudSpawnBox.TravelDirection(appliedBoxDirection);
            for (int boxIndex = 0; boxIndex < spawnBoxes.Length; boxIndex++)
            {
                var box = spawnBoxes[boxIndex];
                if (!box)
                {
                    continue;
                }
                for (int rank = previous; rank < desired; rank++)
                {
                    int extraRanks = SkyLaunchSettings.MaximumRainkeeperSkyDensity - SkySlotOrder.Length;
                    int slot = rank < SkySlotOrder.Length
                        ? boxIndex * SkySlotOrder.Length + SkySlot(rank)
                        : -1 - boxIndex * extraRanks - (rank - SkySlotOrder.Length);
                    var point = new Vector3(BoxCoordinate(slot * .618034f + .23f),
                        BoxCoordinate(slot * .754878f + .37f), BoxCoordinate(slot * .569840f + .53f));
                    if (!box.TryGetRoute(box.SamplePoint(point), direction, out var clipped))
                    {
                        continue;
                    }

                    var route = new RainkeeperCloudRoute(clipped, 0f, box.name);
                    float phase = Mathf.Repeat(slot * .414214f + .31f + WorldTime * SharedSpeed / route.Length, 1f);
                    AddCloud(route, -1, route.Length * phase, rank);
                }
            }
        }

        static float BoxCoordinate(float value) => Mathf.Lerp(.12f, .88f, Mathf.Repeat(value, 1f));
        static int SkySlot(int rank) => rank < SkySlotOrder.Length ? SkySlotOrder[rank] : rank;

        void RemoveCloud(Flight flight, string endReason = "Departed", bool censored = false)
        {
            if (flight.Lane >= 0 && gardens[flight.Lane].WateringCloud == flight)
            {
                gardens[flight.Lane].ReleaseWateringCloud();
            }
            EndGardenApproach(flight, endReason, censored);
            flights.Remove(flight);
            flight.Target.gameObject.SetActive(false);
            Destroy(flight.Target.gameObject);
        }

        void TickCloud(Flight flight, float delta)
        {
            var garden = flight.Lane >= 0 ? gardens[flight.Lane] : null;
            bool watering = garden?.WateringCloud == flight;
            if (watering)
            {
                if (garden.IsWatering(WorldTime))
                {
                    // Use the time until rain so the cloud is centred on the first frame of rainfall.
                    float remainingDistance = Mathf.Max(0f, garden.RainStartsAt - WorldTime) * WateringApproachSpeed;
                    flight.Offset = -Mathf.Min(-flight.WateringStartOffset, remainingDistance);
                }
                else
                {
                    // Resume from the crossing using only the part of this frame after the rain.
                    flight.Offset = 0f;
                    delta = Mathf.Min(delta, WorldTime - garden.RainingUntil);
                    garden.ReleaseWateringCloud();
                    watering = false;
                }
            }

            float windowWidth = garden != null ? WateringWindowWidth(flight.Route) : 0f;
            if (!watering)
            {
                float sharedSpeed = SharedSpeed;
                float zoneSpeed = garden != null ? WateringSpeed : sharedSpeed;
                flight.Offset = flight.Route.Advance(flight.Offset, delta, sharedSpeed, zoneSpeed, windowWidth);
                if (flight.Offset < flight.Route.StartOffset || flight.Offset >= flight.Route.EndOffset)
                {
                    EndGardenApproach(flight);
                    flight.Offset = flight.Route.Wrap(flight.Offset);
                    // Re-enter from the same upwind edge after passing through the distant fade area.
                    flight.Target.Id = Guid.NewGuid().ToString("N");
                    flight.Target.Marked = false;
                    flight.LastAttempt = -100f;
                }
            }

            var cloud = flight.Target.transform;
            Vector3 position = flight.Route.Sample(flight.Offset, out float edgeScale);
            if (flight.Route.IsWorldSpace)
            {
                cloud.position = position;
            }
            else
            {
                cloud.localPosition = position;
            }
            cloud.localScale = Vector3.one * edgeScale;

            // Keep nearby hitboxes around the window so a mistimed click can give feedback.
            bool approaching = garden != null && flight.Offset <= DownstreamClickRange &&
                flight.Offset >= -Mathf.Max(DownstreamClickRange, windowWidth + MistimedClickBuffer) &&
                (!flight.Route.IsWorldSpace || edgeScale >= RainkeeperCloudRoute.MinimumSelectionScale);
            if (approaching && !flight.Registered && !flight.Target.Marked) BeginGardenApproach(flight);
            bool withinWindow = approaching && IsWithinWateringWindow(flight.Offset, windowWidth);
            bool gardenBusy = withinWindow && garden.IsWatering(WorldTime);
            bool window = withinWindow && !gardenBusy;
            if (window != flight.InWindow && !flight.Target.Marked)
            {
                if (gardenBusy)
                {
                    CloseOpportunity(flight.Target.Id, "GardenBusy", true);
                }
                LogEvent(window ? "watering_window_entered" : "watering_window_left_unselected",
                    new { cloudId = flight.Target.Id, island = flight.Lane, gardenBusy, worldTime = WorldTime });
                if (window) MakeAvailable(flight.Target);
            }
            flight.InWindow = window;
            if (!approaching) EndGardenApproach(flight);
            bool ready = window && !flight.Target.Marked;
            if (ready)
            {
                garden.HasCloud = true;
            }
            Color cloudColor = garden != null && !flight.Target.Marked ? UnmarkedRainCloud : Ivory;
            TintCloud(flight, watering ? Watered : cloudColor);
            if (ready)
            {
                flight.Outline ??= RainCloudOutline.Create(flight.Target.Visual, ReadyRing);
            }
            flight.Outline?.SetVisible(ready);
        }

        void BeginGardenApproach(Flight flight)
        {
            if (flight.Hitboxes == null)
                SkyArt.AddVisualHitboxes(flight.Target.gameObject);
            else
                foreach (var hitbox in flight.Hitboxes) hitbox.enabled = true;
            var instance = flight.Target.gameObject;
            var visual = flight.Target.Visual;
            RegisterTarget(instance, "rain_cloud", flight.Lane);
            flight.Target.Visual = visual;
            flight.Hitboxes ??= Array.FindAll(instance.GetComponentsInChildren<Collider>(), hitbox => hitbox.enabled);
            flightById.Add(flight.Target.Id, flight);
            flight.Registered = true;
            LogEvent("cloud_arrived", new { cloudId = flight.Target.Id, island = flight.Lane, widthMetres = flight.Width, worldTime = WorldTime });
        }

        void EndGardenApproach(Flight flight, string endReason = "Departed", bool censored = false)
        {
            if (!flight.Registered) return;
            LogEvent("cloud_departed", new { cloudId = flight.Target.Id, island = flight.Lane, watered = flight.Target.Marked });
            UnregisterTarget(flight.Target, endReason, censored);
            flightById.Remove(flight.Target.Id);
            foreach (var hitbox in flight.Hitboxes) hitbox.enabled = false;
            flight.Registered = false;
            flight.InWindow = false;
        }

        static void TintCloud(Flight flight, Color color)
        {
            if (flight.Tint == color) return;
            flight.Tint = color;
            flight.Target.Tint(color);
        }

        protected override void SessionStarted()
        {
            sessionWatered = 0;
            ShowWateringGuidance();
            LogEvent("garden_state_at_start", GardenState());
        }

        void ShowWateringGuidance()
        {
            ShowFeedback(spawnBoxes.Length > 0 && gardenRoutes.Count == 0
                ? "Put a cloud spawn box around a garden's cloud-height marker to bring a watering cloud over it."
                : "Select a gray cloud when its outline turns gold.");
        }
        protected override bool ResultsTransitionInProgress => roundMessage != null;

        protected override void SessionEnded(string reason)
        {
            LogEvent("garden_state_at_end", new { reason, thisRound = sessionWatered, gardens = GardenState() });
        }

        protected override void PresentResults(string reason)
        {
            if (reason is "ApplicationQuit" or "GameClosed" or "SceneReset")
            {
                return;
            }

            if (reason is "TimerElapsed" or "OperatorEnded" or "UserEnded")
            {
                Menu.SetVisible(false);
                roundMessage = RainkeeperRoundMessage.Show(Input && Input.Head ? Input.Head.transform : null, FinishRound);
                if (roundMessage)
                {
                    return;
                }
            }

            FinishRound();
        }

        void FinishRound()
        {
            roundMessage = null;
            foreach (var garden in gardens)
            {
                garden.Growth = 0;
                garden.Waterings = 0;
                garden.ReleaseWateringCloud();
                UpdatePlantStages(garden);
                TickGarden(garden);
            }
            WateredCount = 0;
            ShowResults();
        }
        protected override bool CanSelect(SkyTarget target, bool gaze)
        {
            // Mistimed clicks produce feedback without points or punishment.
            return IsPlaying && target && target.Kind == "rain_cloud" && !target.Marked && flightById.ContainsKey(target.Id) && (!gaze || IsTimingWindow(target));
        }

        protected override bool CanScoreTarget(SkyTarget target, bool gaze) =>
            CanSelect(target, gaze) && IsTimingWindow(target);

        protected override object DescribeTarget(SkyTarget target)
        {
            if (!target || !flightById.TryGetValue(target.Id, out var flight))
            {
                return null;
            }

            var garden = gardens[flight.Lane];
            float windowWidth = WateringWindowWidth(flight.Route);
            bool gardenBusy = garden.IsWatering(WorldTime);
            bool inWindow = flight.InWindow && !gardenBusy;
            return new
            {
                island = flight.Lane,
                islandName = garden.Name,
                cloudSpawnBox = flight.Route.BoxName,
                cloudTravelDirection = flight.Route.WorldDirection,
                cloudModel = target.Visual ? target.Visual.name : null,
                renderedWidthMetres = flight.WidthAtUnitScale * target.transform.localScale.x,
                offsetMetres = flight.Offset,
                windowWidthMetres = windowWidth,
                wateringSpeedMetresPerSecond = WateringSpeed,
                windowDurationSeconds = windowWidth / WateringSpeed,
                inWindow,
                gardenBusy,
                secondsUntilWindowCloses = inWindow ? -flight.Offset / WateringSpeed : (float?)null,
                growthStage = garden.Growth,
                waterings = garden.Waterings
            };
        }

        protected override void SelectTarget(SkyTarget target, string method)
        {
            if (!target || !flightById.TryGetValue(target.Id, out var flight) || target.Marked || !IsPlaying) return;
            var garden = gardens[flight.Lane];
            float offset = flight.Offset;
            float windowWidth = WateringWindowWidth(flight.Route);
            bool withinWindow = IsWithinWateringWindow(offset, windowWidth);
            if (withinWindow && garden.IsWatering(WorldTime))
            {
                if (WorldTime - flight.LastAttempt >= 0.6f)
                {
                    flight.LastAttempt = WorldTime;
                    LogEvent("watering_attempt_garden_busy", new { cloudId = target.Id, method, island = flight.Lane, worldTime = WorldTime });
                    ShowFeedback(garden.Name + " is already being watered.");
                }
                return;
            }
            if (!withinWindow)
            {
                if (WorldTime - flight.LastAttempt < 0.6f) return;
                flight.LastAttempt = WorldTime;
                LogEvent("watering_attempt_outside_window", new { cloudId = target.Id, method, island = flight.Lane,
                    offsetMetres = offset, windowWidthMetres = windowWidth,
                    timing = offset < 0 ? "Early" : "Late", worldTime = WorldTime });
                ShowFeedback(offset < 0 ? "Wait for the cloud's outline to turn gold." : "That cloud has passed. Another is on its way.");
                return;
            }
            garden.Waterings++;
            garden.Growth = Mathf.Min(3, garden.Growth + 1);
            WateredCount++;
            sessionWatered++;
            float approachSeconds = -offset / WateringApproachSpeed;
            Award(target, 10, method, new { island = flight.Lane, islandName = garden.Name, growthStage = garden.Growth,
                waterings = garden.Waterings, offsetMetres = offset, windowWidthMetres = windowWidth,
                secondsUntilWindowCloses = -offset / WateringSpeed, windowDurationSeconds = windowWidth / WateringSpeed,
                wateringApproachSeconds = approachSeconds,
                cloudSpawnBox = flight.Route.BoxName, cloudTravelDirection = flight.Route.WorldDirection, worldTime = WorldTime });
            flight.WateringStartOffset = offset;
            garden.WateringCloud = flight;
            garden.RainStartsAt = WorldTime + approachSeconds;
            garden.RainingUntil = garden.RainStartsAt + RainDuration;
            flight.Outline?.SetVisible(false);
            TintCloud(flight, Watered);
            // A watered cloud remains visible but can no longer block another cloud.
            foreach (var hitbox in flight.Hitboxes) hitbox.enabled = false;
            LogEvent("garden_watered", new { island = flight.Lane, growthStage = garden.Growth, waterings = garden.Waterings });
            ShowFeedback(garden.Name + (garden.Growth < 3 ? " is growing! +10" : " is in bloom! +10"));
            UpdatePlantStages(garden);
        }
        public bool IsTimingWindow(SkyTarget target) => target && !target.Marked && flightById.TryGetValue(target.Id, out var flight) &&
            flight.InWindow && !gardens[flight.Lane].IsWatering(WorldTime);
        public float TimingWindowSecondsRemaining(SkyTarget target)
        {
            if (!IsTimingWindow(target) || !flightById.TryGetValue(target.Id, out var flight)) return 0;
            return Mathf.Max(0, -flight.Offset / WateringSpeed);
        }
        public override Dictionary<string, object> AdditionalSettings() => new Dictionary<string, object>
        {
            { "cloudSpeedMetresPerSecond", CloudSpeed }, { "cloudSpacingMetres", CloudSpacing },
            { "useZoneCloudSpeed", UseZoneCloudSpeed }, { "wateringZoneSpeedMetresPerSecond", WateringSpeed },
            { "skyCloudsPerAltitude", SkyCloudsPerAltitude },
            { "cloudPopulation", CloudCount }, { "skyReachMetres", SkyReach }, { "cloudsPersistBetweenSessions", true },
            { "cloudSpawnBoxes", spawnBoxes.Length }, { "cloudBoxDirection", appliedBoxDirection },
            { "gardensWithWateringRoutes", gardenRoutes.Count },
            { "wateringWindowWidthMetres", WateringWindowWidth() }, { "wateringWindowSeconds", WateringWindowWidth() / WateringSpeed },
            { "rainDurationSeconds", RainDuration }, { "wateringApproachSpeedMetresPerSecond", WateringApproachSpeed },
            // Keep the report key stable for the gold timing cue.
            { "dwellStartsOnlyWhileGold", true }, { "selectionHitShape", "Visible cloud mesh" },
            { "authoredHome", EnvironmentLayout && EnvironmentLayout.HasHome }, { "authoredScenery", EnvironmentLayout && EnvironmentLayout.HasScenery },
            { "gardenCount", gardens.Count }, { "pointsPerWatering", 10 }, { "growthStages", 3 },
            { "gardensPersistBetweenSessions", false }, { "worldContinuesBehindMenu", true }, { "gardenState", GardenState() }
        };
        float WateringWindowWidth()
        {
            float difficultyWidth = 2f * TimingHalfWidth * (Difficulty <= 0 ? 1.15f : Difficulty >= 2 ? 0.8f : 1f);
            // Move the entire window before the centre, preserving its duration.
            return Mathf.Max(difficultyWidth, WateringSpeed * (DwellSeconds + 1f));
        }
        float WateringWindowWidth(RainkeeperCloudRoute route) => Mathf.Min(WateringWindowWidth(), route.VisibleApproachDistance);
        static bool IsWithinWateringWindow(float offset, float width) => offset >= -width && offset < 0f;
        object[] GardenState()
        {
            var result = new object[gardens.Count];
            for (int i = 0; i < gardens.Count; i++)
            {
                var garden = gardens[i];
                result[i] = new
                {
                    island = i,
                    name = garden.Name,
                    growthStage = garden.Growth,
                    waterings = garden.Waterings,
                    centreInGardenWorld = garden.Centre,
                    cloudHeightInGardenWorldMetres = garden.CloudY,
                    raining = garden.IsRaining(WorldTime)
                };
            }
            return result;
        }

        Flight AddCloud(RainkeeperCloudRoute route, int lane, float offset, int skyRank = -1)
        {
            var root = new GameObject("Rain cloud " + (++serial));
            root.transform.SetParent(cloudRoot, false);
            float width = 1.20f + serial % 3 * 0.12f;
            if (lane < 0) width *= 2.4f;
            var visual = Cloud(root.transform, Vector3.zero, width, serial);
            var target = root.AddComponent<SkyTarget>();
            target.Kind = "rain_cloud";
            target.Index = lane;
            target.Visual = visual.transform;
            var flight = new Flight { Target = target, Lane = lane, Route = route, Offset = offset, SkyRank = skyRank,
                Width = width, WidthAtUnitScale = SkyArt.LocalBounds(visual).size.x };
            flights.Add(flight);
            TickCloud(flight, 0f);
            return flight;
        }
        void CreateGarden(string name, Vector3 centre, float cloudY, int index)
        {
            var garden = new Garden { Name = name, Centre = centre, CloudY = cloudY };
            gardens.Add(garden);
            // Keep the gameplay effects at the scene-authored soil surface.
            var gardenRoot = new GameObject(name + " / garden plots").transform;
            gardenRoot.SetParent(world, false);
            gardenRoot.localPosition = centre;
            var positions = new[] { new Vector3(-0.55f, 0.027f, 0.1f), new Vector3(0, 0.027f, -0.25f), new Vector3(0.55f, 0.027f, 0.1f) };
            garden.PlantStages = new GameObject[positions.Length][];
            for (int i = 0; i < positions.Length; i++)
            {
                var p = positions[i];
                // Three small earth patches leave a readable rim of green meadow around the beds.
                SkyArt.Primitive(name + " earth patch " + i, PrimitiveType.Cylinder, gardenRoot,
                    new Vector3(p.x, 0.013f, p.z), new Vector3(0.58f, 0.013f, 0.46f), new Color(0.37f, 0.29f, 0.20f));
                var plant = new GameObject(name + " plant " + i).transform;
                plant.SetParent(gardenRoot, false);
                plant.localPosition = p;
                garden.PlantStages[i] = BuildPlant(plant, index);
            }
            UpdatePlantStages(garden);
            garden.Ring = Circle(name + " watering area", centre + Vector3.up * 0.045f, 1.08f, new Color(0.62f, 0.81f, 0.76f));
            garden.Rain = new GameObject(name + " rain").transform;
            garden.Rain.SetParent(world, false);
            garden.Drops = new Transform[32];
            garden.DropPositions = new Vector3[32];
            for (int i = 0; i < garden.Drops.Length; i++)
            {
                float angle = i * 2.399963f, radius = Mathf.Sqrt((i + 0.5f) / garden.Drops.Length) * 0.83f;
                var p = new Vector3(centre.x + Mathf.Cos(angle) * radius, cloudY, centre.z + Mathf.Sin(angle) * radius * 0.8f);
                garden.DropPositions[i] = p;
                garden.Drops[i] = SkyArt.Primitive("Raindrop", PrimitiveType.Capsule, garden.Rain, p,
                    new Vector3(0.021f, 0.07f, 0.021f), new Color(0.44f, 0.76f, 0.91f)).transform;
            }
            garden.Rain.gameObject.SetActive(false);
        }
        void TickGarden(Garden garden)
        {
            bool raining = garden.IsRaining(WorldTime);
            Color ring = raining ? Watered : garden.HasCloud ? ReadyRing : new Color(0.62f, 0.81f, 0.76f);
            garden.Ring.startColor = garden.Ring.endColor = ring;
            garden.Ring.material.color = ring;
            garden.Ring.widthMultiplier = garden.HasCloud || raining ? 0.055f : 0.025f;
            garden.Rain.gameObject.SetActive(raining);
            if (!raining) return;
            float height = Mathf.Max(1f, garden.CloudY - garden.Centre.y - 0.15f);
            for (int i = 0; i < garden.Drops.Length; i++)
            {
                var p = garden.DropPositions[i];
                p.y = garden.CloudY - Mathf.Repeat(WorldTime * 1.12f + i * 0.618034f, 1f) * height;
                garden.Drops[i].localPosition = p;
            }
        }
        GameObject[] BuildPlant(Transform parent, int index)
        {
            var stages = new GameObject[4];
            Color petals = index == 0 ? new Color(0.94f, 0.73f, 0.39f) : index == 1 ? new Color(0.87f, 0.57f, 0.73f) : new Color(0.69f, 0.65f, 0.91f);
            for (int stage = 0; stage < stages.Length; stage++)
            {
                var root = new GameObject("Growth stage " + stage).transform;
                root.SetParent(parent, false);
                stages[stage] = root.gameObject;
                if (stage == 0)
                {
                    SkyArt.Primitive("Seed mound", PrimitiveType.Sphere, root, new Vector3(0, 0.015f, 0),
                        new Vector3(0.18f, 0.06f, 0.15f), new Color(0.40f, 0.31f, 0.22f));
                    continue;
                }
                float height = stage == 1 ? 0.23f : stage == 2 ? 0.43f : 0.65f;
                if (PlantModel && stage == 3)
                {
                    var plant = SkyArt.Instantiate(PlantModel, root, Vector3.zero, height * 0.85f);
                    plant.transform.localPosition -= Vector3.up * SkyArt.LocalBounds(plant).min.y;

                    // The bundled plant already has a blossom. Replace it with the garden's colored petals.
                    bool replaceBundledBlossom = false;
                    foreach (var renderer in plant.GetComponentsInChildren<Renderer>())
                    {
                        if (renderer.name == "Plant01_Blossom")
                        {
                            renderer.enabled = false;
                            replaceBundledBlossom = true;
                        }
                    }
                    if (!replaceBundledBlossom)
                    {
                        continue;
                    }
                }
                else
                {
                    SkyArt.Primitive("Stem", PrimitiveType.Cylinder, root, new Vector3(0, height * 0.5f, 0),
                        new Vector3(0.045f, height * 0.5f, 0.045f), new Color(0.28f, 0.53f, 0.31f));
                    for (int leaf = 0; leaf < (stage == 1 ? 2 : 4); leaf++)
                    {
                        float side = leaf % 2 == 0 ? -1 : 1;
                        var obj = SkyArt.Primitive("Leaf", PrimitiveType.Sphere, root,
                            new Vector3(side * height * 0.21f, height * (0.33f + leaf * 0.1f), 0),
                            new Vector3(height * 0.47f, height * 0.13f, height * 0.28f), new Color(0.34f, 0.64f, 0.36f));
                        obj.transform.localRotation = Quaternion.Euler(0, leaf * 32f, side * 24f);
                    }
                }
                if (stage != 3)
                {
                    continue;
                }
                for (int petal = 0; petal < 5; petal++)
                {
                    float angle = petal * Mathf.PI * 0.4f;
                    SkyArt.Primitive("Flower petal", PrimitiveType.Sphere, root,
                        new Vector3(Mathf.Cos(angle) * 0.12f, height + Mathf.Sin(angle) * 0.12f, -0.01f),
                        new Vector3(0.18f, 0.18f, 0.07f), petals);
                }
                SkyArt.Primitive("Flower centre", PrimitiveType.Sphere, root, new Vector3(0, height, -0.027f),
                    new Vector3(0.09f, 0.09f, 0.045f), new Color(1f, 0.88f, 0.44f));
            }
            return stages;
        }
        static void UpdatePlantStages(Garden garden)
        {
            foreach (var plant in garden.PlantStages)
                for (int stage = 0; stage < plant.Length; stage++) plant[stage].SetActive(stage == garden.Growth);
        }
        GameObject Cloud(Transform parent, Vector3 position, float width, int variant)
        {
            if (CloudModels != null && CloudModels.Length > 0 && CloudModels[variant % CloudModels.Length])
                return SkyArt.Instantiate(CloudModels[variant % CloudModels.Length], parent, position, width);
            var root = new GameObject("Soft cloud");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = position;
            for (int i = 0; i < 5; i++)
            {
                float x = (i - 2) * width * 0.16f, h = (i == 2 ? 0.33f : i % 2 == 0 ? 0.20f : 0.25f) * width;
                SkyArt.Primitive("Cloud puff", PrimitiveType.Sphere, root.transform, new Vector3(x, h * 0.12f, Mathf.Sin(i + variant) * width * 0.05f),
                    new Vector3(width * 0.40f, h, width * 0.34f), Ivory);
            }
            return root;
        }
        LineRenderer Circle(string name, Vector3 position, float radius, Color color)
        {
            var line = new GameObject(name).AddComponent<LineRenderer>();
            line.transform.SetParent(world, false);
            line.transform.localPosition = position;
            line.useWorldSpace = false;
            line.loop = true;
            line.positionCount = 64;
            for (int i = 0; i < line.positionCount; i++)
            {
                float angle = Mathf.PI * 2 * i / line.positionCount;
                line.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, 0, Mathf.Sin(angle) * radius * 0.8f));
            }
            line.widthMultiplier = 0.03f;
            line.material = LineMaterial(color);
            line.startColor = line.endColor = color;
            return line;
        }
        static Material LineMaterial(Color color)
        {
            var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            return new Material(shader) { color = color };
        }
        void ShowFeedback(string message)
        {
            LastFeedback = message;
        }

        void OnDrawGizmosSelected()
        {
            if (GardenLocations == null) return;
            Gizmos.color = new Color(0.62f, 0.81f, 0.76f);
            foreach (var location in GardenLocations)
            {
                if (location == null || !location.Centre) continue;
                Vector3 centre = location.Centre.position;
                Vector3 cloud = centre + transform.up * location.CloudHeight;
                Gizmos.DrawWireSphere(centre, 0.14f);
                Gizmos.DrawLine(centre, cloud);
                Gizmos.DrawWireSphere(cloud, 0.08f);
            }
        }
    }
}
