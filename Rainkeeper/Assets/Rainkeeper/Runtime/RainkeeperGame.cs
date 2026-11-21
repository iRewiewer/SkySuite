using System;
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
        [Tooltip("Place each centre at the top of an island in the scene. The cloud lane height is relative to that centre.")]
        public GardenLocation[] GardenLocations = Array.Empty<GardenLocation>();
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
        Transform world;
        float[] nextCloud;
        int serial, sessionWatered;

        [Serializable]
        public sealed class GardenLocation
        {
            public Transform Centre;
            [Min(0.5f)] public float CloudHeight = 2.3f;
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
                if (flight.X <= garden.Centre.x + RightEdge) continue;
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
            x += garden.Centre.x;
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
