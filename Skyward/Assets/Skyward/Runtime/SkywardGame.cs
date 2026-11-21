using System;
using System.Collections.Generic;
using Cloudreach;
using SkySuite;
using UnityEngine;

namespace Skyward
{
    /// <summary>The seeded world persists; a session only enables discovery and scoring.</summary>
    public sealed class SkywardGame : SkyGameBase
    {
        [Header("Landscape")]
        public GameObject BareIslandModel;
        [Tooltip("Zero chooses a seed once per launch. The resolved seed and layout are recorded.")]
        public int RandomSeed;
        [Header("Discovery")]
        [Min(1)] public int PointsPerBird = 10;
        [Range(2, 5)] public int BirdsPerTier = 3;
        [Range(1, 5)] public int HeightTiers = 3;
        [Min(0.5f)] public float RefreshFlightSeconds = 2.4f;
        [Header("Ascent presentation")]
        [Tooltip("When disabled, the rig stays still and scenery moves smoothly to present the next tier.")]
        public bool AscentEnabled = true;
        [Range(1.8f, 4.5f)] public float HeightPerTier = 2.6f;
        [Range(8f, 30f)] public float AscentDuration = 12f;
        public bool RepeatFinalTier = true;

        public override string GameTitle => "Skyward";
        public override string GameDescription => "Find the birds with mint rings in the floating gardens.\nLook at one or point and press the trigger. Find every bird in this level to reach the next gardens.";
        public override CloudPosture DefaultPosture => CloudPosture.Seated;
        public override int DefaultInputMode => 2;
        public override bool SupportsAscent => true;
        public override bool AscentSetting { get => AscentEnabled; set => AscentEnabled = value; }
        public override string ExtraOptionLabel => AscentEnabled ? "Ascent: gentle rise" : "Ascent: rig stays still";
        public int CurrentTier => currentTier + 1;
        public bool IsAscending => ascending;
        public int ResolvedRandomSeed => resolvedSeed;
        public override void CycleExtraOption()
        {
            if (IsPlaying || State == SkySessionState.Paused) return;
            AscentEnabled = !AscentEnabled;
            Notice = AscentEnabled ? "Your garden rises gently between levels." :
                "Your platform stays still; scenery moves smoothly to bring the next gardens into view.";
        }

        sealed class BirdState
        {
            public SkyTarget Target;
            public Transform Visual;
            public Vector3 FeetPosition;
            public Quaternion RestRotation;
            public Transform[] Wings;
            public Quaternion[] WingRotations;
            public int Tier, Slot;
            public float Phase, Width, Height, Yaw;
            public SphereCollider Collider;
            public GameObject DiscoveryBadge, EligibilityGlow;
        }
        sealed class CloudState
        {
            public Transform Root;
            public Vector3 Position;
            public float Edge, Speed, Direction, Bob, Phase;
        }
        sealed class ScenicIsland
        {
            public Transform Root;
            public Vector3 Position;
            public Quaternion Rotation;
            public float Phase, Bob, Sway;
        }
        sealed class TreeSway
        {
            public Transform Root;
            public Quaternion Rotation;
            public float Phase;
        }
        sealed class GardenPlacement
        {
            public Vector3 Surface;
            public float Width;
        }
        readonly List<BirdState> birds = new List<BirdState>();
        readonly List<CloudState> clouds = new List<CloudState>();
        readonly List<ScenicIsland> scenicIslands = new List<ScenicIsland>();
        readonly List<TreeSway> trees = new List<TreeSway>();
        readonly List<Renderer> discoveryLights = new List<Renderer>(), tierLights = new List<Renderer>();
        readonly List<GardenPlacement> resolvedGardens = new List<GardenPlacement>();
        Transform sceneryRoot;
        System.Random random;
        int resolvedSeed, resolvedTierCount, resolvedBirdCount;
        int currentTier, foundInTier, completedRounds;
        float resolvedTierGap, currentHeight, physicalRigHeight;
        float ascentElapsed, ascentFrom, ascentTo, ascentSeconds;
        int ascentDestinationTier;
        bool ascending, pendingAscent, ascentMovesRig, waitingForRefresh;
        float refreshAt;
        double tierAvailableSessionTime;
        readonly Color mint = new Color(0.28f, 0.64f, 0.53f), gold = new Color(1f, 0.75f, 0.24f), pale = new Color(0.79f, 0.89f, 0.86f);
        readonly Color[] birdColors = {
            new Color(1f, 0.53f, 0.26f), new Color(0.25f, 0.75f, 0.89f), new Color(0.95f, 0.64f, 0.84f),
            new Color(0.75f, 0.63f, 0.96f), new Color(0.97f, 0.85f, 0.3f)
        };

        protected override void CreateWorld()
        {
            resolvedSeed = RandomSeed != 0 ? RandomSeed : unchecked((int)DateTime.UtcNow.Ticks ^ GetInstanceID());
            if (resolvedSeed == 0) resolvedSeed = 1;
            random = new System.Random(resolvedSeed);
            resolvedTierCount = Mathf.Clamp(HeightTiers, 1, 5);
            resolvedBirdCount = Mathf.Clamp(BirdsPerTier, 2, 5);
            resolvedTierGap = Mathf.Clamp(HeightPerTier, 1.8f, 4.5f);
            sceneryRoot = new GameObject("Persistent gardens / scenery presentation").transform;
            sceneryRoot.SetParent(WorldFrame, false);
            CreateHomeGarden();
            for (int tier = 0; tier < resolvedTierCount; tier++) CreateTier(tier);
            if (EnvironmentLayout != null && EnvironmentLayout.HasScenery)
                EnvironmentLayout.AdoptScenery(sceneryRoot);
            else
            {
                CreateScenicGroups();
                CreateCloudLayer(12, 37f, 7.5f, 4f, 0.17f, 1f, 0);
                CreateCloudLayer(10, 24f, 5.4f, 2.9f, 0.25f, -1f, 1);
                CreateCloudLayer(9, 14f, -3.8f, 1.8f, 0.34f, 1f, 2);
            }
            UpdateBirdPresentation(); UpdateMarkers();
        }
        float Next(float minimum, float maximum) => minimum + (float)random.NextDouble() * (maximum - minimum);

        void CreateHomeGarden()
        {
            if (EnvironmentLayout != null && EnvironmentLayout.HasHome)
                EnvironmentLayout.AdoptHome(WorldFrame);
            else
            {
                var home = new GameObject("Travelling garden / stable footing").transform;
                home.SetParent(WorldFrame, false);
                home.localPosition = new Vector3(0, -1.4f, -0.35f);
                Island(home, Vector3.zero, 5.4f);
                Tree(home, new Vector3(-1.72f, 0, -0.65f), 0, 1.75f);
                Tree(home, new Vector3(1.8f, 0, -0.8f), 2, 1.65f);
                Tree(home, new Vector3(-0.25f, 0, -1.55f), 4, 1.35f);
                for (int index = 0; index < 12; index++)
                {
                    float angle = index / 12f * Mathf.PI * 2 + 0.2f;
                    Plant(home, new Vector3(Mathf.Sin(angle) * 1.68f, 0, Mathf.Cos(angle) * 1.37f), index, Next(0.16f, 0.25f));
                }
            }
            for (int index = 0; index < resolvedBirdCount; index++)
            {
                float x = (index - (resolvedBirdCount - 1) * 0.5f) * 0.26f;
                SkyArt.Primitive("Discovery pedestal", PrimitiveType.Cylinder, WorldFrame,
                    new Vector3(x, -0.98f, 1.3f), new Vector3(0.12f, 0.13f, 0.12f), mint);
                var orb = SkyArt.Primitive("Discovery light " + (index + 1), PrimitiveType.Sphere, WorldFrame,
                    new Vector3(x, -0.79f, 1.3f), Vector3.one * 0.14f, pale);
                discoveryLights.Add(orb.GetComponent<Renderer>());
            }
            for (int tier = 0; tier < resolvedTierCount; tier++)
            {
                var orb = SkyArt.Primitive("Height tier " + (tier + 1), PrimitiveType.Sphere, WorldFrame,
                    new Vector3(-1.92f, 0.05f + tier * 0.2f, 3.65f), Vector3.one * 0.11f, pale);
                tierLights.Add(orb.GetComponent<Renderer>());
            }
        }

        void CreateTier(int tier)
        {
            var placements = new List<GardenPlacement>();
            // Keep a clear size mix even when a random draw would produce similar birds.
            var widths = new float[resolvedBirdCount];
            float sizeStep = 0.16f / Mathf.Max(1, resolvedBirdCount - 1);
            for (int index = 0; index < widths.Length; index++)
                widths[index] = Mathf.Clamp(0.30f + index * sizeStep + Next(-sizeStep * 0.10f, sizeStep * 0.10f), 0.30f, 0.46f);
            for (int index = widths.Length - 1; index > 0; index--)
            {
                int other = random.Next(index + 1);
                float swap = widths[index]; widths[index] = widths[other]; widths[other] = swap;
            }
            for (int slot = 0; slot < resolvedBirdCount; slot++)
            {
                var placement = PickGardenPosition(tier, placements);
                placements.Add(placement); resolvedGardens.Add(placement);
                var garden = new GameObject("Level " + (tier + 1) + " / organic garden " + (slot + 1)).transform;
                garden.SetParent(sceneryRoot, false); garden.localPosition = placement.Surface;
                Island(garden, Vector3.zero, placement.Width);
                Tree(garden, new Vector3(placement.Width * (slot % 2 == 0 ? -0.23f : 0.23f), 0, 0.23f), tier * 3 + slot, Next(0.83f, 1.22f));
                for (int plant = 0; plant < 3; plant++)
                    Plant(garden, new Vector3(-0.42f + plant * 0.38f, 0, 0.15f + plant % 2 * 0.2f), tier + slot + plant, Next(0.12f, 0.20f));
                float perchHeight = Next(0.22f, 0.34f);
                Vector3 perch = new Vector3(Next(-0.14f, 0.14f), perchHeight, -placement.Width * 0.22f);
                SkyArt.Primitive("Bird perch stem", PrimitiveType.Cylinder, garden, new Vector3(perch.x, perchHeight * 0.5f, perch.z),
                    new Vector3(0.07f, perchHeight * 0.5f, 0.07f), new Color(0.55f, 0.41f, 0.29f));
                SkyArt.Primitive("Bird perch top", PrimitiveType.Cylinder, garden, perch - Vector3.up * 0.015f,
                    new Vector3(0.17f, 0.015f, 0.15f), new Color(0.62f, 0.49f, 0.34f));
                CreateBird(tier, slot, placement.Surface + perch, widths[slot], Next(0, 360));
            }
        }
        GardenPlacement PickGardenPosition(int tier, List<GardenPlacement> existing)
        {
            GardenPlacement best = null; float bestClearance = float.NegativeInfinity;
            for (int attempt = 0; attempt < 450; attempt++)
            {
                var candidate = new GardenPlacement {
                    Surface = new Vector3(Next(-4.2f, 4.2f), -0.68f + tier * resolvedTierGap + Next(-0.18f, 0.18f), Next(5.0f, 8.0f)), Width = Next(1.95f, 2.35f)
                };
                float angle = Mathf.Atan2(candidate.Surface.x, candidate.Surface.z) * Mathf.Rad2Deg;
                if (Mathf.Abs(angle) > 33) continue;
                float clearance = 100;
                foreach (var previous in existing)
                {
                    float metres = Vector2.Distance(new Vector2(candidate.Surface.x, candidate.Surface.z),
                        new Vector2(previous.Surface.x, previous.Surface.z)) - (candidate.Width + previous.Width) * 0.52f;
                    float previousAngle = Mathf.Atan2(previous.Surface.x, previous.Surface.z) * Mathf.Rad2Deg;
                    float degrees = Mathf.Abs(angle - previousAngle) - (resolvedBirdCount >= 5 ? 9 : 11);
                    clearance = Mathf.Min(clearance, Mathf.Min(metres, degrees * 0.12f));
                }
                if (clearance > bestClearance) { best = candidate; bestClearance = clearance; }
                if (clearance >= 0.15f) return candidate;
            }
            return best ?? new GardenPlacement { Surface = new Vector3(0, -0.68f + tier * resolvedTierGap, 6), Width = 2.1f };
        }

        void CreateBird(int tier, int slot, Vector3 feetPosition, float width, float yaw)
        {
            var root = new GameObject("Bird " + (tier + 1) + "." + (slot + 1));
            root.transform.SetParent(sceneryRoot, false); root.transform.localPosition = feetPosition;
            var visual = new GameObject("Bird visual / hidden until its level").transform;
            visual.SetParent(root.transform, false);
            var wings = new List<Transform>();
            GameObject geometry;
            if (BirdModel)
            {
                geometry = SkyArt.Instantiate(BirdModel, visual, Vector3.zero, width);
                geometry.name = "Foot-aligned songbird";
                foreach (var child in geometry.GetComponentsInChildren<Transform>())
                    if (child.name.IndexOf("wing", StringComparison.OrdinalIgnoreCase) >= 0) wings.Add(child);
            }
            else geometry = FallbackBird(visual, width, birdColors[(tier + slot) % birdColors.Length], wings);
            var bounds = SkyArt.LocalBounds(geometry);
            geometry.transform.localPosition -= Vector3.up * bounds.min.y;
            visual.localRotation = Quaternion.Euler(0, yaw, 0);
            float height = bounds.size.y;
            var badge = SkyArt.Primitive("Discovered acknowledgement light", PrimitiveType.Sphere, root.transform,
                new Vector3(0, height + 0.13f, 0), Vector3.one * 0.10f, gold);
            badge.SetActive(false);
            var glow = Ring("Mint ring / current level bird", root.transform, new Vector3(0, -0.015f, 0),
                Mathf.Max(0.24f, width * 0.72f), new Color(0.27f, 0.84f, 0.66f));
            var collider = root.AddComponent<SphereCollider>();
            collider.center = Vector3.up * height * 0.48f;
            collider.radius = Mathf.Max(width * 0.52f, height * 0.48f);
            var target = RegisterTarget(root, "bird", tier * 10 + slot); target.Visual = visual;
            var rotations = new Quaternion[wings.Count];
            for (int index = 0; index < wings.Count; index++) rotations[index] = wings[index].localRotation;
            birds.Add(new BirdState {
                Target = target, Visual = visual, FeetPosition = feetPosition, RestRotation = visual.localRotation,
                Tier = tier, Slot = slot, Phase = Next(0, Mathf.PI * 2), Width = width, Height = height, Yaw = yaw,
                Wings = wings.ToArray(), WingRotations = rotations, Collider = collider, DiscoveryBadge = badge, EligibilityGlow = glow
            });
        }
        GameObject FallbackBird(Transform parent, float width, Color color, List<Transform> wings)
        {
            var root = new GameObject("Small garden songbird"); root.transform.SetParent(parent, false);
            SkyArt.Primitive("Body", PrimitiveType.Sphere, root.transform, new Vector3(0, 0.26f, 0), new Vector3(0.42f, 0.42f, 0.38f), color);
            SkyArt.Primitive("Head", PrimitiveType.Sphere, root.transform, new Vector3(0, 0.49f, -0.08f), Vector3.one * 0.28f, color);
            SkyArt.Primitive("Cream breast", PrimitiveType.Sphere, root.transform, new Vector3(0, 0.25f, -0.14f),
                new Vector3(0.26f, 0.28f, 0.12f), new Color(1f, 0.95f, 0.78f));
            SkyArt.Primitive("Beak", PrimitiveType.Sphere, root.transform, new Vector3(0, 0.48f, -0.26f), new Vector3(0.08f, 0.07f, 0.13f), gold);
            for (int side = -1; side <= 1; side += 2)
            {
                SkyArt.Primitive("Eye", PrimitiveType.Sphere, root.transform, new Vector3(side * 0.085f, 0.52f, -0.19f),
                    Vector3.one * 0.036f, new Color(0.12f, 0.18f, 0.18f));
                SkyArt.Primitive("Foot", PrimitiveType.Sphere, root.transform, new Vector3(side * 0.075f, 0.025f, -0.04f),
                    new Vector3(0.05f, 0.05f, 0.12f), new Color(0.72f, 0.47f, 0.23f));
                var wing = SkyArt.Primitive("Wing", PrimitiveType.Sphere, root.transform, new Vector3(side * 0.20f, 0.26f, 0.015f),
                    new Vector3(0.08f, 0.24f, 0.26f), Color.Lerp(color, Color.white, 0.17f)); wings.Add(wing.transform);
            }
            float scale = width / Mathf.Max(0.01f, SkyArt.LocalBounds(root).size.x);
            foreach (Transform child in root.transform) { child.localPosition *= scale; child.localScale *= scale; }
            return root;
        }
        void CreateScenicGroups()
        {
            for (int index = 0; index < 14; index++)
            {
                int band = index / 2; float side = index % 2 == 0 ? -1 : 1;
                var position = new Vector3(side * Next(8.5f + band * 1.7f, 12f + band * 2f),
                    Next(-3.6f, 5.4f) + band * 0.12f, Next(15f + band * 2.5f, 22f + band * 3.1f));
                float width = Next(2.8f, 4.9f);
                var group = new GameObject("Living scenic island group " + (index + 1)).transform;
                group.SetParent(sceneryRoot, false); group.localPosition = position;
                group.localRotation = Quaternion.Euler(0, Next(-30, 30), 0);
                Island(group, Vector3.zero, width);
                Tree(group, new Vector3(-width * 0.17f, 0, 0.04f), index, Next(1.05f, 1.85f));
                if (index % 3 != 0) Tree(group, new Vector3(width * 0.18f, 0, width * 0.1f), index + 2, Next(0.9f, 1.4f));
                scenicIslands.Add(new ScenicIsland { Root = group, Position = position, Rotation = group.localRotation,
                    Phase = Next(0, 6.28f), Bob = Next(0.045f, 0.10f), Sway = Next(0.15f, 0.32f) });
            }
        }
        void CreateCloudLayer(int count, float depth, float height, float width, float speed, float direction, int layer)
        {
            float edge = depth * 1.8f;
            Color tint = layer == 0 ? new Color(0.79f, 0.87f, 0.91f) : layer == 1 ? new Color(0.88f, 0.93f, 0.95f) : new Color(0.94f, 0.96f, 0.97f);
            for (int index = 0; index < count; index++)
            {
                var position = new Vector3(Mathf.Lerp(-edge, edge, (index + Next(0.15f, 0.85f)) / count),
                    height + Next(-1.4f, 1.4f), depth + Next(-depth * 0.12f, depth * 0.12f));
                var cloud = Cloud(sceneryRoot, position, width * Next(0.78f, 1.20f));
                cloud.name = "Living cloud depth " + layer + " / " + index; Tint(cloud, tint);
                clouds.Add(new CloudState { Root = cloud.transform, Position = position, Edge = edge,
                    Speed = speed * Next(0.85f, 1.18f), Direction = direction, Bob = layer == 2 ? 0.06f : 0.12f, Phase = Next(0, 6.28f) });
            }
        }
        GameObject Cloud(Transform parent, Vector3 position, float width)
        {
            var available = new List<GameObject>();
            if (CloudModels != null) foreach (var candidate in CloudModels) if (candidate) available.Add(candidate);
            GameObject model = available.Count > 0 ? available[random.Next(available.Count)] : null;
            return SkyArt.Instantiate(model, parent, position, width);
        }
        GameObject Island(Transform parent, Vector3 position, float width)
        {
            var model = BareIslandModel ? BareIslandModel : IslandModel;
            if (model)
            {
                var island = SkyArt.Instantiate(model, parent, position, width);
                foreach (var renderer in island.GetComponentsInChildren<Renderer>())
                    if (IsTreeRenderer(renderer)) renderer.gameObject.SetActive(false);
                var grass = GrassBounds(island);
                if (grass.HasValue) island.transform.localPosition -= Vector3.up * grass.Value.max.y;
                else
                {
                    island.transform.localPosition -= Vector3.up * SkyArt.LocalBounds(island).max.y;
                    SkyArt.Primitive("Flat meadow fallback", PrimitiveType.Cylinder, parent, position - Vector3.up * 0.018f,
                        new Vector3(width * 0.94f, 0.018f, width * 0.72f), new Color(0.5f, 0.67f, 0.49f));
                }
                return island;
            }
            var fallback = new GameObject("Bare floating garden island");
            fallback.transform.SetParent(parent, false); fallback.transform.localPosition = position;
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
                bool grass = renderer.name.IndexOf("grass", StringComparison.OrdinalIgnoreCase) >= 0 || renderer.name.IndexOf("meadow", StringComparison.OrdinalIgnoreCase) >= 0;
                foreach (var material in renderer.sharedMaterials)
                    if (material && (material.name.IndexOf("grass", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        material.name.IndexOf("meadow", StringComparison.OrdinalIgnoreCase) >= 0)) grass = true;
                if (!grass) continue;
                var local = renderer.localBounds;
                for (int corner = 0; corner < 8; corner++)
                {
                    var point = local.center + Vector3.Scale(local.extents, new Vector3((corner & 1) == 0 ? -1 : 1,
                        (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1));
                    point = island.transform.InverseTransformPoint(renderer.transform.TransformPoint(point));
                    if (result.HasValue) { var value = result.Value; value.Encapsulate(point); result = value; }
                    else result = new Bounds(point, Vector3.zero);
                }
            }
            return result;
        }
        void Tree(Transform parent, Vector3 position, int variant, float height)
        {
            var root = new GameObject("Grounded height-normalized tree " + variant).transform;
            root.SetParent(parent, false); root.localPosition = position; root.localRotation = Quaternion.Euler(0, Next(0, 360), 0);
            if (TreeModels != null && TreeModels.Length > 0 && TreeModels[variant % TreeModels.Length])
            {
                var model = SkyArt.Instantiate(TreeModels[variant % TreeModels.Length], root, Vector3.zero, 1f);
                var bounds = SkyArt.LocalBounds(model); float factor = height / Mathf.Max(0.05f, bounds.size.y);
                model.transform.localScale = Vector3.one * factor; model.transform.localPosition = Vector3.up * (-bounds.min.y * factor);
            }
            else
            {
                SkyArt.Primitive("Tree trunk", PrimitiveType.Cylinder, root, Vector3.up * height * 0.29f,
                    new Vector3(height * 0.10f, height * 0.29f, height * 0.10f), new Color(0.43f, 0.32f, 0.24f));
                SkyArt.Primitive("Tree canopy", PrimitiveType.Sphere, root, Vector3.up * height * 0.70f,
                    new Vector3(height * 0.65f, height * 0.60f, height * 0.65f), new Color(0.35f, 0.57f, 0.43f));
            }
            trees.Add(new TreeSway { Root = root, Rotation = root.localRotation, Phase = Next(0, 6.28f) });
        }
        void Plant(Transform parent, Vector3 position, int variant, float size)
        {
            var flower = new GameObject("Grounded garden flower").transform; flower.SetParent(parent, false); flower.localPosition = position;
            SkyArt.Primitive("Stem", PrimitiveType.Cylinder, flower, Vector3.up * size * 0.5f,
                new Vector3(size * 0.08f, size * 0.5f, size * 0.08f), mint);
            SkyArt.Primitive("Flower", PrimitiveType.Sphere, flower, Vector3.up * size, Vector3.one * size * 0.45f, birdColors[variant % birdColors.Length]);
        }
        static void Tint(GameObject root, Color color)
        {
            var block = new MaterialPropertyBlock(); block.SetColor("_Color", color); block.SetColor("_BaseColor", color);
            foreach (var renderer in root.GetComponentsInChildren<Renderer>()) renderer.SetPropertyBlock(block);
        }
        static GameObject Ring(string name, Transform parent, Vector3 position, float radius, Color color)
        {
            var line = new GameObject(name).AddComponent<LineRenderer>(); line.transform.SetParent(parent, false); line.transform.localPosition = position;
            line.useWorldSpace = false; line.loop = true; line.positionCount = 48;
            for (int index = 0; index < line.positionCount; index++)
            {
                float angle = Mathf.PI * 2 * index / line.positionCount;
                line.SetPosition(index, new Vector3(Mathf.Cos(angle) * radius, 0, Mathf.Sin(angle) * radius * 0.8f));
            }
            line.widthMultiplier = 0.025f;
            line.material = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color")) { color = color };
            line.startColor = line.endColor = color; return line.gameObject;
        }

        protected override void TickWorld(float delta)
        {
            foreach (var cloud in clouds)
            {
                cloud.Position.x += cloud.Speed * cloud.Direction * delta;
                if (cloud.Position.x > cloud.Edge) cloud.Position.x = -cloud.Edge;
                else if (cloud.Position.x < -cloud.Edge) cloud.Position.x = cloud.Edge;
                cloud.Root.localPosition = cloud.Position + Vector3.up * Mathf.Sin(WorldTime * 0.14f + cloud.Phase) * cloud.Bob;
            }
            foreach (var island in scenicIslands)
            {
                island.Root.localPosition = island.Position + Vector3.up * Mathf.Sin(WorldTime * 0.18f + island.Phase) * island.Bob;
                island.Root.localRotation = island.Rotation * Quaternion.Euler(Mathf.Sin(WorldTime * 0.13f + island.Phase) * island.Sway,
                    0, Mathf.Cos(WorldTime * 0.15f + island.Phase) * island.Sway);
            }
            foreach (var tree in trees)
                tree.Root.localRotation = tree.Rotation * Quaternion.Euler(Mathf.Sin(WorldTime * 0.48f + tree.Phase) * 0.65f,
                    0, Mathf.Cos(WorldTime * 0.39f + tree.Phase) * 0.85f);
            if (IsPlaying && ascending) UpdateAscent(delta);
            if (waitingForRefresh && WorldTime >= refreshAt) RefreshBirds();
            foreach (var bird in birds)
            {
                // Feet remain on the perch while body yaw and authored wing meshes make idle gestures.
                bird.Visual.localRotation = bird.RestRotation * Quaternion.Euler(0, Mathf.Sin(WorldTime * 0.8f + bird.Phase) * 5f, 0);
                for (int index = 0; index < bird.Wings.Length; index++)
                {
                    float flap = Mathf.Sin(WorldTime * (bird.Target.Marked ? 5f : 1.4f) + bird.Phase) * (bird.Target.Marked ? 7f : 2f);
                    bird.Wings[index].localRotation = bird.WingRotations[index] * Quaternion.Euler(0, 0, index % 2 == 0 ? flap : -flap);
                }
                if (waitingForRefresh && bird.Tier == currentTier)
                {
                    float t = Mathf.Clamp01(1 - (refreshAt - WorldTime) / Mathf.Max(0.5f, RefreshFlightSeconds));
                    float arc = Mathf.Sin(t * Mathf.PI);
                    bird.Target.transform.localPosition = bird.FeetPosition + new Vector3(Mathf.Sin(t * Mathf.PI * 2 + bird.Phase) * arc * 0.32f,
                        arc * 0.65f, arc * 0.24f);
                }
                else bird.Target.transform.localPosition = bird.FeetPosition;
            }
            UpdateBirdPresentation();
        }
        public bool IsBirdAvailable(SkyTarget target)
        {
            return target && target.Kind == "bird" && !target.Marked && target.Index / 10 == currentTier &&
                !ascending && !pendingAscent && !waitingForRefresh;
        }
        void UpdateBirdPresentation()
        {
            foreach (var bird in birds)
            {
                bool revealed = bird.Tier <= currentTier;
                bool available = revealed && IsBirdAvailable(bird.Target);
                bird.Visual.gameObject.SetActive(revealed);
                bird.DiscoveryBadge.SetActive(revealed && bird.Target.Marked);
                bird.EligibilityGlow.SetActive(available);
                bird.Collider.enabled = available;
                float ease = Difficulty <= 0 ? 1.18f : Difficulty == 1 ? 1.04f : 0.94f;
                bird.Collider.radius = Mathf.Max(bird.Width * 0.52f, bird.Height * 0.48f) * ease;
            }
        }
        protected override bool CanSelect(SkyTarget target, bool gaze) => IsPlaying && IsBirdAvailable(target);
        protected override void SelectTarget(SkyTarget target, string method)
        {
            if (!target || target.Marked || !CanSelect(target, method == "HeadDwell")) return;
            var bird = birds.Find(item => item.Target == target);
            Award(target, PointsPerBird, method, new {
                tier = CurrentTier, bird = target.Index % 10 + 1, gardenHeightMetres = currentHeight,
                physicalRigAscentMetres = physicalRigHeight, round = completedRounds + 1,
                tierAvailableSessionSeconds = tierAvailableSessionTime, timeSinceTierAvailable = SessionTime - tierAvailableSessionTime,
                birdWidthMetres = bird != null ? bird.Width : 0, birdFacingYawDegrees = bird != null ? bird.Yaw : 0
            });
            if (!target.Marked) return;
            foundInTier++;
            LogEvent("BirdDiscovered", new { target.Id, tier = CurrentTier, foundInTier, height = currentHeight });
            UpdateBirdPresentation(); UpdateMarkers();
            if (foundInTier < resolvedBirdCount) return;
            completedRounds++;
            if (currentTier < resolvedTierCount - 1) BeginAscent(currentTier + 1);
            else if (RepeatFinalTier) BeginRefresh();
        }
        void BeginAscent(int destinationTier)
        {
            ascentDestinationTier = Mathf.Clamp(destinationTier, 0, resolvedTierCount - 1);
            ascentFrom = currentHeight; ascentTo = ascentDestinationTier * resolvedTierGap; ascentElapsed = 0;
            float remaining = Mathf.Abs(ascentTo - ascentFrom) / Mathf.Max(0.1f, resolvedTierGap);
            ascentSeconds = Mathf.Max(4f, Mathf.Clamp(AscentDuration, 8, 30) * remaining);
            ascentMovesRig = AscentEnabled; pendingAscent = true; ascending = true;
            LogEvent("TierTransitionStarted", new { fromTier = CurrentTier, toTier = destinationTier + 1,
                rigAscentEnabled = ascentMovesRig, fromHeight = ascentFrom, toHeight = ascentTo, durationSeconds = ascentSeconds });
            UpdateBirdPresentation();
        }
        void UpdateAscent(float delta)
        {
            ascentElapsed += delta;
            float t = Mathf.Clamp01(ascentElapsed / Mathf.Max(0.1f, ascentSeconds));
            float eased = t * t * t * (t * (t * 6 - 15) + 10);
            float height = Mathf.Lerp(ascentFrom, ascentTo, eased);
            float dy = height - currentHeight;
            if (ascentMovesRig && Mathf.Abs(dy) > 0.000001f)
            {
                TranslateExperience(Vector3.up * dy); physicalRigHeight += dy;
            }
            currentHeight = height; sceneryRoot.localPosition = Vector3.down * currentHeight;
            if (t >= 1) CompleteAscent();
        }
        void CompleteAscent()
        {
            currentHeight = ascentTo; sceneryRoot.localPosition = Vector3.down * currentHeight;
            currentTier = ascentDestinationTier; ascending = false; pendingAscent = false; foundInTier = 0;
            tierAvailableSessionTime = SessionTime;
            foreach (var bird in birds) if (bird.Tier == currentTier) MakeAvailable(bird.Target);
            UpdateBirdPresentation(); UpdateMarkers();
            LogEvent("HeightTierReached", new { tier = CurrentTier, presentationHeightMetres = currentHeight,
                physicalRigAscentMetres = physicalRigHeight, rigAscentEnabled = ascentMovesRig });
        }
        void BeginRefresh()
        {
            waitingForRefresh = true; refreshAt = WorldTime + Mathf.Max(0.5f, RefreshFlightSeconds);
            LogEvent("BirdRoundCompleted", new { tier = CurrentTier, round = completedRounds });
            UpdateBirdPresentation();
        }
        void RefreshBirds()
        {
            waitingForRefresh = false; foundInTier = 0; tierAvailableSessionTime = SessionTime;
            foreach (var bird in birds)
            {
                if (bird.Tier != currentTier) continue;
                bird.Target.Marked = false;
                if (IsPlaying) MakeAvailable(bird.Target);
                for (int index = 0; index < bird.Wings.Length; index++) bird.Wings[index].localRotation = bird.WingRotations[index];
            }
            UpdateBirdPresentation(); UpdateMarkers();
            LogEvent("BirdRoundReady", new { tier = CurrentTier, round = completedRounds + 1 });
        }
        protected override void SessionStarted()
        {
            completedRounds = 0;
            if (pendingAscent)
            {
                // Restart the unfinished leg from rest without moving the world during Start itself.
                BeginAscent(ascentDestinationTier);
                LogEvent("TierTransitionResumed", new { tier = CurrentTier, destinationTier = ascentDestinationTier + 1,
                    presentationHeightMetres = currentHeight, physicalRigAscentMetres = physicalRigHeight });
                return;
            }
            if (!waitingForRefresh)
            {
                foundInTier = 0; tierAvailableSessionTime = 0;
                foreach (var bird in birds)
                {
                    if (bird.Tier != currentTier) continue;
                    bird.Target.Marked = false; MakeAvailable(bird.Target);
                }
            }
            UpdateBirdPresentation(); UpdateMarkers();
            LogEvent("SkywardReady", new { tier = CurrentTier, height = currentHeight,
                physicalRigAscentMetres = physicalRigHeight, rigAscentEnabled = AscentEnabled });
        }
        protected override void SessionEnded(string reason)
        {
            if (ascending)
                LogEvent("TierTransitionStopped", new { reason, tier = CurrentTier, destinationTier = ascentDestinationTier + 1,
                    presentationHeightMetres = currentHeight, physicalRigAscentMetres = physicalRigHeight });
            ascending = false;
            UpdateBirdPresentation();
        }
        void UpdateMarkers()
        {
            for (int index = 0; index < discoveryLights.Count; index++)
                if (discoveryLights[index]) discoveryLights[index].sharedMaterial = SkyArt.Material(index < foundInTier ? gold : pale);
            for (int index = 0; index < tierLights.Count; index++)
                if (tierLights[index]) tierLights[index].sharedMaterial = SkyArt.Material(index <= currentTier ? gold : pale);
        }
        public override Dictionary<string, object> AdditionalSettings()
        {
            var layout = new List<object>();
            foreach (var bird in birds)
                layout.Add(new { bird = bird.Slot + 1, tier = bird.Tier + 1, feetPosition = bird.FeetPosition,
                    widthMetres = bird.Width, heightMetres = bird.Height, yawDegrees = bird.Yaw, selectionRadiusMetres = bird.Collider.radius,
                    islandSurface = resolvedGardens[bird.Tier * resolvedBirdCount + bird.Slot].Surface,
                    islandWidthMetres = resolvedGardens[bird.Tier * resolvedBirdCount + bird.Slot].Width });
            return new Dictionary<string, object> {
                { "requestedRandomSeed", RandomSeed }, { "resolvedRandomSeed", resolvedSeed },
                { "birdsPerTier", resolvedBirdCount }, { "heightTiers", resolvedTierCount }, { "resolvedBirdLayout", layout },
                { "pointsPerBird", PointsPerBird }, { "rigAscentEnabled", AscentEnabled },
                { "stationaryPresentation", "Smooth scenery translation; rig and home platform remain fixed" },
                { "requestedTierGapMetres", HeightPerTier }, { "resolvedTierGapMetres", resolvedTierGap },
                { "ascentDurationSeconds", Mathf.Clamp(AscentDuration, 8, 30) }, { "repeatFinalTier", RepeatFinalTier },
                { "startingTier", CurrentTier }, { "startingPresentationHeightMetres", currentHeight },
                { "startingPhysicalRigAscentMetres", physicalRigHeight }, { "unfinishedTransition", pendingAscent },
                { "futureBirdsHiddenUntilTierReached", true }, { "interaction", "head_reticle_dwell_or_controller_trigger" }
            };
        }
    }
}
