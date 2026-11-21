using System.Collections.Generic;
using Cloudreach;
using SkySuite;
using UnityEngine;

namespace Rainkeeper
{
    /// <summary>The gardens and clouds live independently of the timed session.</summary>
    public sealed class RainkeeperGame : SkyGameBase
    {
        public override string GameTitle => "Rainkeeper";
        public override string GameDescription => "Bring rain to the floating gardens. Choose a golden cloud above its island: point and press the trigger, or hold the head reticle on it until the ring fills.";
        public override CloudPosture DefaultPosture => CloudPosture.Seated;
        public override int DefaultInputMode => 2;
        [Min(0.1f)] public float CloudSpeed = 0.43f;
        [Min(1f)] public float CloudSpacing = 5.2f;
        [Range(0.3f, 2f)] public float TimingHalfWidth = 1.05f;
        [Range(1f, 5f)] public float RainDuration = 2.8f;
        [Header("Garden landscape")]
        [Tooltip("Bare grass-and-rock island. Garden plots never contain built-in trees.")]
        public GameObject GardenIslandModel;
        public int SceneryCloudCount => backgroundClouds.Count;
        public int CloudCount => flights.Count;
        public int GardenCount => gardens.Count;
        public int WateredCount { get; private set; }
        public string LastFeedback { get; private set; } = "Wait for a cloud to glow above a garden.";

        const float LeftEdge = -11f, RightEdge = 11f;
        static readonly Color Ivory = new Color(0.94f, 0.97f, 1f);
        static readonly Color Ready = new Color(1f, 0.85f, 0.40f);
        static readonly Color Watered = new Color(0.52f, 0.82f, 0.95f);
        readonly List<Flight> flights = new List<Flight>();
        readonly List<Garden> gardens = new List<Garden>();
        readonly Dictionary<string, Flight> flightById = new Dictionary<string, Flight>();
        readonly List<BackgroundCloud> backgroundClouds = new List<BackgroundCloud>();
        readonly List<FloatingScenery> floatingScenery = new List<FloatingScenery>();
        readonly List<TreeSway> swayingTrees = new List<TreeSway>();
        Transform world;
        float[] nextCloud;
        int serial, sessionWatered;

        sealed class BackgroundCloud
        {
            public Transform Root;
            public Vector3 Position;
            public float Speed, Direction, Edge, Bob, Phase;
        }
        sealed class FloatingScenery
        {
            public Transform Root;
            public Vector3 Position;
            public float Phase, Bob, Sway;
        }
        sealed class TreeSway
        {
            public Transform Root;
            public Quaternion Rotation;
            public float Phase;
        }
        sealed class Flight
        {
            public SkyTarget Target;
            public int Lane;
            public float X, Speed, Phase, LastAttempt = -100;
            public bool InWindow;
        }
        sealed class Garden
        {
            public string Name;
            public Vector3 Centre;
            public float CloudY, RainingUntil;
            public int Growth, Waterings;
            public Transform Rain;
            public Transform[] Drops;
            public Vector3[] DropPositions;
            public GameObject[][] PlantStages;
            public LineRenderer Ring;
            public bool HasCloud;
        }

        protected override void CreateWorld()
        {
            world = new GameObject("Rainkeeper living world").transform;
            world.SetParent(WorldFrame, false);
            if (EnvironmentLayout && EnvironmentLayout.HasHome) EnvironmentLayout.AdoptHome(world);
            else CreateHome();
            CreateGarden("Fern garden", new Vector3(-2.7f, -1.65f, 6.9f), 0.65f, 0);
            CreateGarden("Blossom garden", new Vector3(0.1f, -0.65f, 9.2f), 1.75f, 1);
            CreateGarden("Sunrise garden", new Vector3(3.05f, -1.12f, 7.55f), 1.15f, 2);
            if (EnvironmentLayout && EnvironmentLayout.HasScenery) EnvironmentLayout.AdoptScenery(world);
            else CreateScenery();
            nextCloud = new float[gardens.Count];
            for (int lane = 0; lane < gardens.Count; lane++)
            {
                // Every lane is occupied before the Start button appears.
                for (int n = 0; n < 4; n++) SpawnCloud(lane, LeftEdge + 1.2f + n * CloudSpacing + lane * 0.25f);
                nextCloud[lane] = WorldTime + (1f + lane * 0.7f) / CloudSpeed;
            }
            LogEvent("rainkeeper_world_created", new { gardens = gardens.Count, prewarmedClouds = flights.Count });
        }

        protected override void TickWorld(float delta)
        {
            TickScenery(delta);
            if (nextCloud == null) return;
            for (int lane = 0; lane < gardens.Count; lane++)
            {
                if (WorldTime >= nextCloud[lane])
                {
                    SpawnCloud(lane, LeftEdge);
                    nextCloud[lane] = WorldTime + CloudSpacing / CloudSpeed;
                }
                gardens[lane].HasCloud = false;
            }
            for (int i = flights.Count - 1; i >= 0; i--)
            {
                var flight = flights[i];
                if (!flight.Target) { flights.RemoveAt(i); continue; }
                var garden = gardens[flight.Lane];
                flight.X += flight.Speed * delta;
                flight.Target.transform.localPosition = new Vector3(flight.X,
                    garden.CloudY + Mathf.Sin(WorldTime * 0.24f + flight.Phase) * 0.06f, garden.Centre.z);
                bool window = Mathf.Abs(flight.X - garden.Centre.x) <= WindowHalfWidth();
                if (window != flight.InWindow && IsPlaying && !flight.Target.Marked)
                    LogEvent(window ? "watering_window_entered" : "watering_window_left_unselected",
                        new { cloudId = flight.Target.Id, island = flight.Lane, worldTime = WorldTime });
                if (window && !flight.InWindow && !flight.Target.Marked) MakeAvailable(flight.Target);
                flight.InWindow = window;
                if (window && !flight.Target.Marked) garden.HasCloud = true;
                flight.Target.Tint(flight.Target.Marked ? Watered : window ? Ready : Ivory);
                if (flight.X <= RightEdge) continue;
                if (IsPlaying) LogEvent("cloud_departed", new { cloudId = flight.Target.Id, island = flight.Lane, watered = flight.Target.Marked });
                flightById.Remove(flight.Target.Id);
                UnregisterTarget(flight.Target);
                Destroy(flight.Target.gameObject);
                flights.RemoveAt(i);
            }
            foreach (var garden in gardens) TickGarden(garden);
        }

        protected override void SessionStarted()
        {
            sessionWatered = 0;
            ShowFeedback("Golden cloud: click it, or hold your head reticle on it until the ring fills.");
            LogEvent("garden_state_at_start", GardenState());
        }
        protected override void SessionEnded(string reason)
        {
            LogEvent("garden_state_at_end", new { reason, thisRound = sessionWatered, gardens = GardenState() });
            ShowFeedback("A little rain makes a big difference. Your gardens will be here next time.");
        }
        protected override bool CanSelect(SkyTarget target, bool gaze)
        {
            // Mistimed clicks produce feedback without points or punishment.
            return IsPlaying && target && target.Kind == "rain_cloud" && !target.Marked && flightById.ContainsKey(target.Id) && (!gaze || IsTimingWindow(target));
        }
        protected override void SelectTarget(SkyTarget target, string method)
        {
            if (!target || !flightById.TryGetValue(target.Id, out var flight) || target.Marked || !IsPlaying) return;
            var garden = gardens[flight.Lane];
            float offset = flight.X - garden.Centre.x;
            if (Mathf.Abs(offset) > WindowHalfWidth())
            {
                if (WorldTime - flight.LastAttempt < 0.6f) return;
                flight.LastAttempt = WorldTime;
                LogEvent("watering_attempt_outside_window", new { cloudId = target.Id, method, island = flight.Lane,
                    offsetMetres = offset, permittedHalfWidthMetres = WindowHalfWidth(), worldTime = WorldTime });
                ShowFeedback(offset < 0 ? "A little longer — wait for the golden glow." : "That cloud has passed. Another is on its way.");
                return;
            }
            target.Tint(Watered);
            garden.Waterings++;
            garden.Growth = Mathf.Min(3, garden.Growth + 1);
            garden.RainingUntil = Mathf.Max(garden.RainingUntil, WorldTime + RainDuration);
            WateredCount++;
            sessionWatered++;
            Award(target, 10, method, new { island = flight.Lane, islandName = garden.Name, growthStage = garden.Growth,
                waterings = garden.Waterings, offsetMetres = offset, worldTime = WorldTime });
            // A watered cloud remains visible but can no longer block another cloud.
            foreach (var hitbox in target.GetComponentsInChildren<Collider>()) hitbox.enabled = false;
            LogEvent("garden_watered", new { island = flight.Lane, growthStage = garden.Growth, waterings = garden.Waterings });
            ShowFeedback(garden.Name + (garden.Growth < 3 ? " is growing! +10" : " is in bloom! +10"));
            UpdatePlantStages(garden);
        }
        public bool IsTimingWindow(SkyTarget target) => target && !target.Marked && flightById.TryGetValue(target.Id, out var flight) &&
            Mathf.Abs(flight.X - gardens[flight.Lane].Centre.x) <= WindowHalfWidth();
        public float TimingWindowSecondsRemaining(SkyTarget target)
        {
            if (!IsTimingWindow(target) || !flightById.TryGetValue(target.Id, out var flight)) return 0;
            return Mathf.Max(0, (gardens[flight.Lane].Centre.x + WindowHalfWidth() - flight.X) / Mathf.Max(0.01f, flight.Speed));
        }
        public override Dictionary<string, object> AdditionalSettings() => new Dictionary<string, object>
        {
            { "cloudSpeedMetresPerSecond", CloudSpeed }, { "cloudSpacingMetres", CloudSpacing },
            { "timingHalfWidthMetres", WindowHalfWidth() }, { "wateringWindowSeconds", 2 * WindowHalfWidth() / Mathf.Max(0.01f, CloudSpeed) },
            { "rainDurationSeconds", RainDuration }, { "dwellStartsOnlyWhileGold", true }, { "selectionHitShape", "Visible cloud mesh" },
            { "sceneryCloudLayers", 3 }, { "sceneryCloudCount", backgroundClouds.Count }, { "gardenModel", GardenIslandModel ? GardenIslandModel.name : "Bare island fallback" },
            { "authoredHome", EnvironmentLayout && EnvironmentLayout.HasHome }, { "authoredScenery", EnvironmentLayout && EnvironmentLayout.HasScenery },
            { "gardenCount", gardens.Count }, { "pointsPerWatering", 10 }, { "growthStages", 3 },
            { "gardensPersistBetweenSessions", true }, { "worldContinuesBehindMenu", true }, { "gardenState", GardenState() }
        };
        float WindowHalfWidth()
        {
            float difficultyWidth = TimingHalfWidth * (Difficulty <= 0 ? 1.15f : Difficulty >= 2 ? 0.8f : 1f);
            // Preserve enough gold time for a full dwell, including when cloud speed is edited.
            return Mathf.Max(difficultyWidth, CloudSpeed * (DwellSeconds + 1f) * 0.5f);
        }
        object[] GardenState()
        {
            var result = new object[gardens.Count];
            for (int i = 0; i < gardens.Count; i++)
                result[i] = new { island = i, name = gardens[i].Name, growthStage = gardens[i].Growth, waterings = gardens[i].Waterings };
            return result;
        }

        void SpawnCloud(int lane, float x)
        {
            var garden = gardens[lane];
            var root = new GameObject("Rain cloud " + (++serial));
            root.transform.SetParent(world, false);
            root.transform.localPosition = new Vector3(x, garden.CloudY, garden.Centre.z);
            float width = 1.20f + serial % 3 * 0.12f;
            var visual = Cloud(root.transform, Vector3.zero, width, serial);
            SkyArt.AddVisualHitboxes(root);
            var target = RegisterTarget(root, "rain_cloud", lane);
            target.Visual = visual.transform;
            target.Tint(Ivory);
            var flight = new Flight { Target = target, Lane = lane, X = x, Speed = CloudSpeed, Phase = serial * 1.618f };
            flights.Add(flight);
            flightById[target.Id] = flight;
            if (IsPlaying) LogEvent("cloud_arrived", new { cloudId = target.Id, island = lane, widthMetres = width, worldTime = WorldTime });
        }
        void CreateGarden(string name, Vector3 centre, float cloudY, int index)
        {
            var garden = new Garden { Name = name, Centre = centre, CloudY = cloudY };
            gardens.Add(garden);
            // Garden roots stay fixed; every visible plot/plant shares the exact grass plane.
            var gardenRoot = new GameObject(name + " / grass and garden plots").transform;
            gardenRoot.SetParent(world, false);
            gardenRoot.localPosition = centre;
            Island(gardenRoot, Vector3.zero, 2.65f);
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
            bool raining = WorldTime < garden.RainingUntil;
            Color ring = raining ? Watered : garden.HasCloud ? Ready : new Color(0.62f, 0.81f, 0.76f);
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
                    var plant = SkyArt.Instantiate(PlantModel, root, Vector3.zero, height * (stage == 1 ? 0.65f : 0.85f));
                    plant.transform.localPosition -= Vector3.up * SkyArt.LocalBounds(plant).min.y;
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
                if (stage != 3) continue;
                for (int petal = 0; petal < 5; petal++)
                {
                    float angle = petal * Mathf.PI * 0.4f;
                    SkyArt.Primitive("Flower petal", PrimitiveType.Sphere, root,
                        new Vector3(Mathf.Cos(angle) * 0.12f, height + Mathf.Sin(angle) * 0.12f, -0.01f),
                        new Vector3(0.18f, 0.18f, 0.07f), petals);
                }
                SkyArt.Primitive("Flower centre", PrimitiveType.Sphere, root, new Vector3(0, height, -0.055f),
                    new Vector3(0.1f, 0.1f, 0.07f), new Color(1f, 0.88f, 0.44f));
            }
            return stages;
        }
        static void UpdatePlantStages(Garden garden)
        {
            foreach (var plant in garden.PlantStages)
                for (int stage = 0; stage < plant.Length; stage++) plant[stage].SetActive(stage == garden.Growth);
        }
        void CreateHome()
        {
            // This platform and the player never bob, translate, or follow head rotation.
            var home = new GameObject("Home island / fixed comfortable footing").transform;
            home.SetParent(world, false);
            home.localPosition = new Vector3(0, -1.45f, -0.25f);
            Island(home, Vector3.zero, 5.6f);
            Tree(home, new Vector3(-1.75f, 0, -0.65f), 0, 1.85f);
            Tree(home, new Vector3(1.8f, 0, -0.75f), 2, 1.65f);
            Tree(home, new Vector3(-0.5f, 0, -1.65f), 4, 1.5f);
        }
        void CreateScenery()
        {
            // Scenery is arranged in depth rather than one oversized stationary cloud wall.
            for (int i = 0; i < 8; i++)
            {
                float side = i % 2 == 0 ? -1 : 1;
                int band = i / 2;
                float width = 3.4f + band * 0.35f;
                var p = new Vector3(side * (8.7f + band * 3.2f), -1.8f + band % 2 * 1.45f, 15f + band * 6f);
                var group = new GameObject("Living scenic island " + (i + 1)).transform;
                group.SetParent(world, false);
                group.localPosition = p;
                Island(group, Vector3.zero, width);
                Tree(group, new Vector3(-width * 0.17f, 0, 0.02f), i, 1.3f + band * 0.2f);
                if (i % 3 != 0) Tree(group, new Vector3(width * 0.18f, 0, width * 0.10f), i + 2, 1.0f + band * 0.15f);
                floatingScenery.Add(new FloatingScenery
                {
                    Root = group, Position = p, Phase = i * 1.12f,
                    Bob = 0.045f + band * 0.016f, Sway = 0.22f + band * 0.06f
                });
            }
            // These clouds have no interaction colliders. Their different depths and speeds
            // produce parallax while the calibrated world itself remains completely stable.
            CreateCloudLayer(10, 36f, 7.2f, 3.7f, 0.17f, 1f, 0);
            CreateCloudLayer(9, 23f, 5.6f, 2.5f, 0.24f, -1f, 1);
            CreateCloudLayer(8, 13.5f, -4.2f, 1.5f, 0.34f, 1f, 2);
        }
        void CreateCloudLayer(int count, float depth, float height, float width, float speed, float direction, int layer)
        {
            float edge = depth * 1.75f;
            Color tint = layer == 0 ? new Color(0.77f, 0.86f, 0.89f) :
                layer == 1 ? new Color(0.85f, 0.91f, 0.93f) : new Color(0.89f, 0.94f, 0.94f);
            for (int i = 0; i < count; i++)
            {
                var position = new Vector3(Mathf.Lerp(-edge, edge, (i + 0.35f) / count),
                    height + Mathf.Sin(i * 2.17f + layer) * (layer == 2 ? 0.65f : 1.25f),
                    depth + Mathf.Cos(i * 1.37f) * depth * 0.11f);
                var cloud = Cloud(world, position, width * (0.78f + i % 3 * 0.14f), i + layer * 3);
                cloud.name = "Background cloud layer " + layer + " / " + i;
                TintScenery(cloud, tint);
                backgroundClouds.Add(new BackgroundCloud
                {
                    Root = cloud.transform, Position = position, Edge = edge,
                    Speed = speed * (0.9f + i % 3 * 0.1f), Direction = direction,
                    Bob = layer == 2 ? 0.06f : 0.12f, Phase = i * 1.47f + layer
                });
            }
        }
        void TickScenery(float delta)
        {
            foreach (var cloud in backgroundClouds)
            {
                if (!cloud.Root) continue;
                cloud.Position.x += cloud.Speed * cloud.Direction * delta;
                if (cloud.Position.x > cloud.Edge) cloud.Position.x = -cloud.Edge;
                else if (cloud.Position.x < -cloud.Edge) cloud.Position.x = cloud.Edge;
                cloud.Root.localPosition = cloud.Position + Vector3.up * Mathf.Sin(WorldTime * 0.14f + cloud.Phase) * cloud.Bob;
            }
            foreach (var island in floatingScenery)
            {
                if (!island.Root) continue;
                island.Root.localPosition = island.Position + Vector3.up * Mathf.Sin(WorldTime * 0.18f + island.Phase) * island.Bob;
                island.Root.localRotation = Quaternion.Euler(Mathf.Sin(WorldTime * 0.13f + island.Phase) * island.Sway,
                    0, Mathf.Cos(WorldTime * 0.15f + island.Phase) * island.Sway);
            }
            foreach (var tree in swayingTrees)
            {
                if (!tree.Root) continue;
                tree.Root.localRotation = tree.Rotation * Quaternion.Euler(Mathf.Sin(WorldTime * 0.48f + tree.Phase) * 0.65f,
                    0, Mathf.Cos(WorldTime * 0.39f + tree.Phase) * 0.85f);
            }
        }
        GameObject Island(Transform parent, Vector3 position, float width)
        {
            var model = GardenIslandModel ? GardenIslandModel : IslandModel;
            if (model)
            {
                var island = SkyArt.Instantiate(model, parent, position, width);
                // The fallback forest island has a combined trees renderer. Disable it before
                // measuring the meadow; canopy bounds must never determine the grass height.
                foreach (var renderer in island.GetComponentsInChildren<Renderer>())
                    if (IsTreeRenderer(renderer)) renderer.gameObject.SetActive(false);
                var grass = GrassBounds(island);
                if (grass.HasValue)
                    island.transform.localPosition -= Vector3.up * grass.Value.max.y;
                else
                {
                    // Unknown optional models remain below an explicit flat grass cap.
                    island.transform.localPosition -= Vector3.up * SkyArt.LocalBounds(island).max.y;
                    SkyArt.Primitive("Flat meadow fallback", PrimitiveType.Cylinder, parent, position - Vector3.up * 0.018f,
                        new Vector3(width * 0.94f, 0.018f, width * 0.72f), new Color(0.5f, 0.67f, 0.49f));
                }
                return island;
            }
            var fallback = new GameObject("Bare floating garden island");
            fallback.transform.SetParent(parent, false);
            fallback.transform.localPosition = position;
            SkyArt.Primitive("Floating rock", PrimitiveType.Sphere, fallback.transform, new Vector3(0, -width * 0.19f, 0),
                new Vector3(width, width * 0.45f, width * 0.78f), new Color(0.49f, 0.57f, 0.54f));
            SkyArt.Primitive("Flat island meadow", PrimitiveType.Cylinder, fallback.transform, new Vector3(0, -0.025f, 0),
                new Vector3(width, 0.025f, width * 0.78f), new Color(0.5f, 0.67f, 0.49f));
            return fallback;
        }
        static bool IsTreeRenderer(Renderer renderer)
        {
            string name = renderer.name.ToLowerInvariant();
            if (name.Contains("tree") || name.Contains("canopy") || name.Contains("foliage") || name.Contains("trunk")) return true;
            foreach (var material in renderer.sharedMaterials)
            {
                if (!material) continue;
                string materialName = material.name.ToLowerInvariant();
                if (materialName.Contains("tree") || materialName.Contains("trunk")) return true;
            }
            return false;
        }
        static Bounds? GrassBounds(GameObject island)
        {
            Bounds? result = null;
            foreach (var renderer in island.GetComponentsInChildren<Renderer>())
            {
                if (!renderer.enabled || !renderer.gameObject.activeInHierarchy || IsTreeRenderer(renderer)) continue;
                bool grass = renderer.name.ToLowerInvariant().Contains("grass") || renderer.name.ToLowerInvariant().Contains("meadow");
                foreach (var material in renderer.sharedMaterials)
                    if (material && (material.name.ToLowerInvariant().Contains("grass") || material.name.ToLowerInvariant().Contains("meadow"))) grass = true;
                if (!grass) continue;
                var local = renderer.localBounds;
                for (int corner = 0; corner < 8; corner++)
                {
                    var point = local.center + Vector3.Scale(local.extents, new Vector3((corner & 1) == 0 ? -1 : 1,
                        (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1));
                    point = island.transform.InverseTransformPoint(renderer.transform.TransformPoint(point));
                    if (result.HasValue)
                    {
                        var value = result.Value;
                        value.Encapsulate(point);
                        result = value;
                    }
                    else result = new Bounds(point, Vector3.zero);
                }
            }
            return result;
        }
        void Tree(Transform parent, Vector3 position, int variant, float height)
        {
            var root = new GameObject("Grounded scenic tree " + variant).transform;
            root.SetParent(parent, false);
            root.localPosition = position;
            root.localRotation = Quaternion.Euler(0, variant * 37f, 0);
            if (TreeModels != null && TreeModels.Length > 0 && TreeModels[variant % TreeModels.Length])
            {
                var model = SkyArt.Instantiate(TreeModels[variant % TreeModels.Length], root, Vector3.zero, 1f);
                var bounds = SkyArt.LocalBounds(model);
                float factor = height / Mathf.Max(0.05f, bounds.size.y);
                model.transform.localScale = Vector3.one * factor;
                model.transform.localPosition = new Vector3(0, -bounds.min.y * factor, 0);
            }
            else
            {
                SkyArt.Primitive("Tree trunk", PrimitiveType.Cylinder, root, Vector3.up * height * 0.29f,
                    new Vector3(height * 0.10f, height * 0.29f, height * 0.10f), new Color(0.43f, 0.32f, 0.24f));
                SkyArt.Primitive("Tree canopy", PrimitiveType.Sphere, root, Vector3.up * height * 0.70f,
                    new Vector3(height * 0.65f, height * 0.60f, height * 0.65f), new Color(0.35f, 0.57f, 0.43f));
            }
            swayingTrees.Add(new TreeSway { Root = root, Rotation = root.localRotation, Phase = variant * 1.13f });
        }
        static void TintScenery(GameObject root, Color color)
        {
            var block = new MaterialPropertyBlock();
            block.SetColor("_Color", color);
            block.SetColor("_BaseColor", color);
            foreach (var renderer in root.GetComponentsInChildren<Renderer>()) renderer.SetPropertyBlock(block);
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
    }
}
