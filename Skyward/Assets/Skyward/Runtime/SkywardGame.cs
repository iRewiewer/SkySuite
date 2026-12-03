using System;
using System.Collections.Generic;
using Cloudreach;
using SkySuite;
using UnityEngine;

namespace Skyward
{
    /// <summary>Birds persist across sessions in an editor-authored environment.</summary>
    public sealed class SkywardGame : SkyGameBase
    {
        [Header("Discovery")]
        [Tooltip("Zero chooses a seed once per launch for bird sizes, facing and animation.")]
        public int RandomSeed;
        [Min(1)] public int PointsPerBird = 10;
        [Range(2, 5)] public int BirdsPerTier = 3;
        [Range(1, 5)] public int HeightTiers = 3;
        [Tooltip("Use editable Bird Spawn Points and choose one per assigned island each round.")]
        public bool UseAuthoredBirdSpawnPoints;
        [Tooltip("For scenes without the marker option, optional bird feet positions in tier order.")]
        public Transform[] BirdSpawns;
        [Tooltip("The child transforms are landing spots filled in discovery order.")]
        public Transform BirdCollectionSpots;
        [Min(0.5f)] public float RefreshFlightSeconds = 2.4f;
        [Header("Ascent presentation")]
        [Tooltip("When disabled, the rig stays still and scenery moves smoothly to present the next tier.")]
        public bool AscentEnabled = true;
        [Range(1.8f, 4.5f)] public float HeightPerTier = 2.6f;
        [Range(8f, 30f)] public float AscentDuration = 12f;
        public bool RepeatFinalTier = true;
        [Tooltip("The pivot that travels to each level destination. Assign the lookout island under the player rig.")]
        public Transform LookoutAnchor;
        [Tooltip("A scene root containing one Level Destination per tier. Keep it outside the player rig and Scenery.")]
        public Transform LevelDestinations;

        public override string GameTitle => "Skyward";
        public override string GameDescription => "Find the birds with mint rings.\nLook at one or point and press the trigger. Find every bird in this level to reach the next level.";
        public override CloudPosture DefaultPosture => CloudPosture.Seated;
        public override int DefaultInputMode => 2;
        public override bool SupportsAscent => true;
        public override bool AscentSetting { get => AscentEnabled; set => AscentEnabled = value; }
        float platformSpeedMultiplier = 1f;
        public override float PlatformSpeedMultiplierSetting
        {
            get => platformSpeedMultiplier;
            set
            {
                float speed = Mathf.Max(value, SkyLaunchSettings.MinimumPlatformSpeedMultiplier);
                if (ascending && !Mathf.Approximately(platformSpeedMultiplier, speed))
                {
                    // Scale the elapsed and total time together so the current position stays continuous.
                    float adjustment = platformSpeedMultiplier / speed;
                    ascentElapsed *= adjustment;
                    ascentSeconds *= adjustment;
                }
                platformSpeedMultiplier = speed;
            }
        }
        public override string ExtraOptionLabel => AscentEnabled ? "Ascent: gentle rise" : "Ascent: rig stays still";
        public int CurrentTier => currentTier + 1;
        public bool IsAscending => ascending;
        public int ResolvedRandomSeed => resolvedSeed;
        protected override bool AllowTimerExpiry => collectionWave == null && !collectionMessage;
        protected override bool ResultsTransitionInProgress => roundResetInProgress;
        public override void CycleExtraOption()
        {
            if (IsPlaying || State == SkySessionState.Paused) return;
            AscentEnabled = !AscentEnabled;
            Notice = AscentEnabled ? "Your view rises gently between levels." :
                "Your view stays still while the scenery moves to the next level.";
        }

        sealed class BirdState
        {
            public SkyTarget Target;
            public Transform Visual;
            public Transform CollectedVisual;
            public List<BirdSpawnPoint> HidingSpots;
            public BirdSpawnPoint StartingHidingSpot;
            public Transform SpawnMarker;
            public Vector3 FeetPosition;
            public Quaternion RestRotation;
            public Transform[] Wings;
            public Quaternion[] WingRotations;
            public string ModelName;
            public int Tier, Slot;
            public float Phase, Width, Height, ModelWidth, ModelHeight, Yaw;
            public SphereCollider Collider;
            public GameObject DiscoveryBadge, EligibilityGlow;
        }
        sealed class BirdSpawnGroup
        {
            public readonly List<BirdSpawnPoint> Points = new List<BirdSpawnPoint>();
        }

        readonly List<BirdState> birds = new List<BirdState>();
        readonly List<Renderer> discoveryLights = new List<Renderer>(), tierLights = new List<Renderer>();
        List<BirdSpawnGroup>[] authoredSpawns;
        Vector3?[] levelOffsets;
        Transform sceneryRoot;
        SkywardBoxCloudField boxClouds;
        readonly List<SkywardCloudWind> suppressedCloudWinds = new List<SkywardCloudWind>();
        System.Random random;
        int resolvedSeed, resolvedTierCount, resolvedBirdCount;
        int birdIndexStride = 10;
        int currentTier, foundInTier, completedRounds, collectedBirdCount;
        float resolvedTierGap;
        Vector3 presentationOffset, physicalRigOffset;
        Vector3 ascentFrom, ascentTo, ascentRigFrom, ascentRigTo;
        float currentHeight => presentationOffset.y;
        float physicalRigHeight => physicalRigOffset.y;
        float ascentElapsed, ascentSeconds;
        int ascentDestinationTier;
        bool ascending, pendingAscent, ascentMovesRig, waitingForRefresh;
        float refreshAt;
        double tierAvailableSessionTime;
        const float CelebrationLeadIn = 0.24f;
        const float CelebrationStagger = 0.11f;
        const float CelebrationHopSeconds = 0.62f;
        const float CelebrationHopHeight = 0.10f;
        List<Transform> collectionWave;
        float collectionWaveElapsed;
        bool collectionCelebrated;
        SkywardCollectionMessage collectionMessage;
        bool roundResetInProgress;
        readonly Color gold = new Color(1f, 0.75f, 0.24f), pale = new Color(0.79f, 0.89f, 0.86f);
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
            Vector3 lookoutStart = LookoutAnchor ? LookoutAnchor.position : Input.transform.position;
            sceneryRoot = new GameObject("Skyward / bird tiers and scenery").transform;
            sceneryRoot.SetParent(WorldFrame, false);
            if (EnvironmentLayout != null)
            {
                EnvironmentLayout.AdoptHome(WorldFrame);
                EnvironmentLayout.AdoptScenery(sceneryRoot);
            }
            if (UseAuthoredBirdSpawnPoints)
            {
                ReadAuthoredBirdSpawns();
            }
            ReadLevelDestinations(lookoutStart);
            birdIndexStride = Mathf.Max(10, resolvedBirdCount);
            for (int tier = 0; tier < resolvedTierCount; tier++) CreateTier(tier);
            ReturnToStartingTier();
            ApplyCloudFieldSettings();
            if (BirdCollectionSpots && BirdCollectionSpots.childCount < birds.Count)
            {
                Debug.LogWarning("Skyward needs one collection spot per bird to display every discovery.", this);
            }
            CreateProgressLights();
            UpdateBirdPresentation(); UpdateMarkers();
        }

        void ApplyCloudFieldSettings()
        {
            if (!sceneryRoot)
            {
                return;
            }
            if (UseCloudSpawnBoxes && boxClouds != null && boxClouds.HasActiveBoxes)
            {
                boxClouds.SetDirection(CloudBoxDirection);
                return;
            }

            boxClouds?.Remove();
            boxClouds = null;
            foreach (var wind in suppressedCloudWinds)
            {
                if (wind)
                {
                    wind.ResumeFromSpawnBoxes();
                }
            }
            suppressedCloudWinds.Clear();
            if (!UseCloudSpawnBoxes)
            {
                return;
            }

            var boxes = SkyCloudSpawnBox.FindActive(gameObject.scene);
            if (boxes.Length == 0)
            {
                return;
            }
            var legacyWind = FindObjectsByType<SkywardCloudWind>(FindObjectsSortMode.None);
            float speed = SkywardCloudWind.DefaultSpeed;
            bool hasAuthoredSpeed = false;
            foreach (var wind in legacyWind)
            {
                if (wind.gameObject.scene != gameObject.scene || !wind.isActiveAndEnabled)
                {
                    continue;
                }
                if (!hasAuthoredSpeed)
                {
                    speed = wind.Speed;
                    hasAuthoredSpeed = true;
                }
                wind.SuppressForSpawnBoxes();
                suppressedCloudWinds.Add(wind);
            }
            boxClouds = new SkywardBoxCloudField(boxes, sceneryRoot, CloudModels, speed, CloudBoxDirection);
        }

        protected override void GameSettingsChanged(bool initializing)
        {
            ApplyCloudFieldSettings();
        }
        float Next(float minimum, float maximum) => minimum + (float)random.NextDouble() * (maximum - minimum);

        void ReadLevelDestinations(Vector3 lookoutStart)
        {
            levelOffsets = new Vector3?[resolvedTierCount];
            if (!LevelDestinations)
            {
                return;
            }

            foreach (var destination in LevelDestinations.GetComponentsInChildren<SkywardLevelDestination>())
            {
                int tier = destination.Tier - 1;
                if (!destination.isActiveAndEnabled || tier < 0 || tier >= levelOffsets.Length)
                {
                    continue;
                }
                if (levelOffsets[tier].HasValue)
                {
                    Debug.LogWarning($"Skyward has more than one Level Destination for level {tier + 1}.", destination);
                    continue;
                }
                levelOffsets[tier] = destination.transform.position - lookoutStart;
            }
        }

        Vector3 GetLevelOffset(int tier) => levelOffsets[tier] ?? Vector3.up * (tier * resolvedTierGap);

        void ReadAuthoredBirdSpawns()
        {
            authoredSpawns = new List<BirdSpawnGroup>[BirdSpawnPoint.MaximumTier];
            for (int tier = 0; tier < authoredSpawns.Length; tier++)
            {
                authoredSpawns[tier] = new List<BirdSpawnGroup>();
            }
            var groups = new Dictionary<(int Tier, Transform Island), BirdSpawnGroup>();
            resolvedTierCount = 0;
            resolvedBirdCount = 0;

            foreach (var marker in FindObjectsByType<BirdSpawnPoint>(FindObjectsSortMode.InstanceID))
            {
                if (!marker.isActiveAndEnabled || marker.gameObject.scene != gameObject.scene)
                {
                    continue;
                }
                int tier = Mathf.Clamp(marker.Tier, 1, authoredSpawns.Length);
                var tierSpawns = authoredSpawns[tier - 1];
                var key = (tier, marker.BirdIsland ? marker.BirdIsland : marker.transform);
                if (!groups.TryGetValue(key, out var group))
                {
                    group = new BirdSpawnGroup();
                    groups.Add(key, group);
                    tierSpawns.Add(group);
                }
                group.Points.Add(marker);
                resolvedTierCount = Mathf.Max(resolvedTierCount, tier);
                resolvedBirdCount = Mathf.Max(resolvedBirdCount, tierSpawns.Count);
            }

            if (resolvedTierCount == 0)
            {
                Debug.LogWarning("Skyward needs at least one active Bird Spawn Point to spawn birds.", this);
            }
        }

        int BirdCountForTier(int tier) => authoredSpawns == null ? resolvedBirdCount : authoredSpawns[tier].Count;

        int NextPopulatedTier(int afterTier)
        {
            for (int tier = afterTier + 1; tier < resolvedTierCount; tier++)
                if (BirdCountForTier(tier) > 0) return tier;
            return -1;
        }

        void CreateProgressLights()
        {
            if (!BirdCollectionSpots)
            {
                for (int index = 0; index < resolvedBirdCount; index++)
                {
                    float x = (index - (resolvedBirdCount - 1) * 0.5f) * 0.26f;
                    var orb = SkyArt.Primitive("Discovery light " + (index + 1), PrimitiveType.Sphere, WorldFrame,
                        new Vector3(x, -0.79f, 1.3f), Vector3.one * 0.14f, pale);
                    discoveryLights.Add(orb.GetComponent<Renderer>());
                }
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
            if (authoredSpawns != null)
            {
                var tierSpawns = authoredSpawns[tier];
                for (int slot = 0; slot < tierSpawns.Count; slot++)
                {
                    var points = tierSpawns[slot].Points;
                    var marker = ChooseHidingSpot(points);
                    var modelPoint = points.Find(point => point.BirdModel);
                    var bird = CreateBirdAtSpawn(tier, slot, marker.transform, Mathf.Clamp(marker.BirdWidth, 0.12f, 0.30f),
                        modelPoint ? modelPoint.BirdModel : null);
                    bird.HidingSpots = points;
                    bird.StartingHidingSpot = marker;
                }
                return;
            }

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
                Transform spawn = GetBirdSpawn(tier, slot, resolvedBirdCount);
                float yaw = Next(0, 360);
                if (spawn) CreateBirdAtSpawn(tier, slot, spawn, widths[slot]);
                else CreateBird(tier, slot, DefaultBirdPosition(tier, slot, resolvedBirdCount, resolvedTierGap), widths[slot], yaw);
            }
        }

        BirdSpawnPoint ChooseHidingSpot(List<BirdSpawnPoint> points) => points[points.Count == 1 ? 0 : random.Next(points.Count)];

        (Vector3 Feet, float Yaw) SpawnPose(Transform spawn)
        {
            Vector3 feetPosition = sceneryRoot.InverseTransformPoint(spawn.position);
            float yaw = (Quaternion.Inverse(sceneryRoot.rotation) * spawn.rotation).eulerAngles.y;
            return (feetPosition, yaw);
        }

        BirdState CreateBirdAtSpawn(int tier, int slot, Transform spawn, float width, GameObject birdModel = null)
        {
            var pose = SpawnPose(spawn);
            var bird = CreateBird(tier, slot, pose.Feet, width, pose.Yaw, birdModel);
            bird.SpawnMarker = spawn;
            return bird;
        }

        void ChooseRoundHidingSpots()
        {
            foreach (var bird in birds)
            {
                if (bird.Tier != currentTier || bird.HidingSpots == null || bird.HidingSpots.Count < 2)
                {
                    continue;
                }
                PlaceBirdAtHidingSpot(bird, ChooseHidingSpot(bird.HidingSpots));
            }
        }

        void PlaceBirdAtHidingSpot(BirdState bird, BirdSpawnPoint marker)
        {
            var pose = SpawnPose(marker.transform);
            bird.SpawnMarker = marker.transform;
            bird.FeetPosition = pose.Feet;
            bird.Yaw = pose.Yaw;
            bird.RestRotation = Quaternion.Euler(0f, pose.Yaw, 0f);
            bird.Target.transform.localPosition = pose.Feet;
            bird.Visual.localRotation = bird.RestRotation;

            bird.Width = Mathf.Clamp(marker.BirdWidth, 0.12f, 0.30f);
            float scale = bird.Width / bird.ModelWidth;
            bird.Height = bird.ModelHeight * scale;
            bird.Visual.localScale = Vector3.one * scale;
            bird.Collider.center = Vector3.up * (bird.Height * 0.48f);
            bird.DiscoveryBadge.transform.localPosition = Vector3.up * (bird.Height + 0.13f);
            bird.EligibilityGlow.transform.localScale = new Vector3(scale, 1f, scale);
        }

        void LogRoundHidingSpots()
        {
            foreach (var bird in birds)
            {
                if (bird.Tier == currentTier && bird.HidingSpots != null && bird.HidingSpots.Count > 1)
                {
                    LogEvent("BirdHidingSpotChosen", new
                    {
                        bird.Target.Id,
                        tier = CurrentTier,
                        bird = bird.Slot + 1,
                        feetPosition = bird.FeetPosition,
                        hidingSpot = DescribeHidingSpot(bird.SpawnMarker)
                    });
                }
            }
        }

        static object DescribeHidingSpot(Transform marker)
        {
            if (!marker)
            {
                return null;
            }

            var authored = marker.GetComponent<BirdSpawnPoint>();
            return new
            {
                name = marker.name,
                parent = marker.parent ? marker.parent.name : null,
                siblingIndex = marker.GetSiblingIndex(),
                island = authored && authored.BirdIsland ? authored.BirdIsland.name : null,
                positionInParentMetres = marker.localPosition
            };
        }

        Transform GetBirdSpawn(int tier, int slot, int birdsPerTier)
        {
            int index = tier * birdsPerTier + slot;
            return BirdSpawns != null && index < BirdSpawns.Length ? BirdSpawns[index] : null;
        }
        static Vector3 DefaultBirdPosition(int tier, int slot, int birdsPerTier, float tierGap)
        {
            float x = Mathf.Lerp(-3.1f, 3.1f, slot / (birdsPerTier - 1f));
            return new Vector3(x, -0.38f + tier * tierGap, 6f + slot % 2 * 0.55f);
        }

        void OnDrawGizmosSelected()
        {
            if (Application.isPlaying || UseAuthoredBirdSpawnPoints || !Input || !Input.Head) return;
            Transform head = Input.Head.transform;
            Quaternion facing = Quaternion.Euler(0, head.eulerAngles.y, 0);
            int count = Mathf.Clamp(BirdsPerTier, 2, 5);
            int tiers = Mathf.Clamp(HeightTiers, 1, 5);
            float gap = Mathf.Clamp(HeightPerTier, 1.8f, 4.5f);
            Gizmos.color = new Color(0.27f, 0.84f, 0.66f);
            for (int tier = 0; tier < tiers; tier++)
            for (int slot = 0; slot < count; slot++)
            {
                Transform spawn = GetBirdSpawn(tier, slot, count);
                Vector3 position = spawn ? spawn.position : head.position + facing * DefaultBirdPosition(tier, slot, count, gap);
                Gizmos.DrawWireSphere(position, 0.15f);
            }
        }

        BirdState CreateBird(int tier, int slot, Vector3 feetPosition, float width, float yaw, GameObject birdModel = null)
        {
            var root = new GameObject("Bird " + (tier + 1) + "." + (slot + 1));
            root.transform.SetParent(sceneryRoot, false); root.transform.localPosition = feetPosition;
            var visual = new GameObject("Bird visual / hidden until its level").transform;
            visual.SetParent(root.transform, false);
            var wings = new List<Transform>();
            GameObject geometry;
            var model = birdModel ? birdModel : BirdModel;
            if (model)
            {
                geometry = SkyArt.Instantiate(model, visual, Vector3.zero, width);
                foreach (var child in geometry.GetComponentsInChildren<Transform>())
                {
                    if (child.name.IndexOf("wing", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        wings.Add(child);
                    }
                }
            }
            else
            {
                geometry = FallbackBird(visual, width, birdColors[(tier + slot) % birdColors.Length], wings);
            }
            var bounds = SkyArt.LocalBounds(geometry);
            geometry.transform.localPosition -= Vector3.up * bounds.min.y;
            visual.localRotation = Quaternion.Euler(0, yaw, 0);
            float height = bounds.size.y;
            var badge = SkyArt.Primitive("Discovered acknowledgement light", PrimitiveType.Sphere, root.transform,
                new Vector3(0, height + 0.13f, 0), Vector3.one * 0.10f, gold);
            badge.SetActive(false);
            float ringRadius = UseAuthoredBirdSpawnPoints ? width * 0.72f : Mathf.Max(0.24f, width * 0.72f);
            float ringThickness = UseAuthoredBirdSpawnPoints ? 0.013f : 0.025f;
            float ringHeight = UseAuthoredBirdSpawnPoints ? 0.02f : -0.015f;
            var glow = Ring("Mint ring / current level bird", root.transform, Vector3.up * ringHeight,
                ringRadius, ringThickness, new Color(0.27f, 0.84f, 0.66f));
            var collider = root.AddComponent<SphereCollider>();
            collider.center = Vector3.up * height * 0.48f;
            collider.radius = Mathf.Max(width * 0.52f, height * 0.48f);
            var target = RegisterTarget(root, "bird", tier * birdIndexStride + slot); target.Visual = visual;
            var rotations = new Quaternion[wings.Count];
            for (int index = 0; index < wings.Count; index++) rotations[index] = wings[index].localRotation;
            var bird = new BirdState {
                Target = target, Visual = visual, FeetPosition = feetPosition, RestRotation = visual.localRotation,
                Tier = tier, Slot = slot, Phase = Next(0, Mathf.PI * 2), Width = width, Height = height, Yaw = yaw,
                ModelWidth = width, ModelHeight = height,
                ModelName = geometry.name,
                Wings = wings.ToArray(), WingRotations = rotations, Collider = collider, DiscoveryBadge = badge, EligibilityGlow = glow
            };
            birds.Add(bird);
            return bird;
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
        static GameObject Ring(string name, Transform parent, Vector3 position, float radius, float thickness, Color color)
        {
            var line = new GameObject(name).AddComponent<LineRenderer>(); line.transform.SetParent(parent, false); line.transform.localPosition = position;
            line.useWorldSpace = false; line.loop = true; line.positionCount = 48;
            for (int index = 0; index < line.positionCount; index++)
            {
                float angle = Mathf.PI * 2 * index / line.positionCount;
                line.SetPosition(index, new Vector3(Mathf.Cos(angle) * radius, 0, Mathf.Sin(angle) * radius * 0.8f));
            }
            line.widthMultiplier = thickness;
            line.material = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color")) { color = color };
            line.startColor = line.endColor = color; return line.gameObject;
        }

        protected override void TickWorld(float delta)
        {
            if (IsPlaying && ascending) UpdateAscent(delta);
            boxClouds?.Tick(delta);
            if (collectionWave != null)
            {
                UpdateCollectionWave(delta);
            }
            if (waitingForRefresh && WorldTime >= refreshAt) RefreshBirds();
            foreach (var bird in birds)
            {
                // Feet stay at the spawn position while the body and wings make small idle gestures.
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
            return target && target.Kind == "bird" && !target.Marked && target.Index / birdIndexStride == currentTier &&
                !ascending && !pendingAscent && !waitingForRefresh;
        }
        void UpdateBirdPresentation()
        {
            foreach (var bird in birds)
            {
                bool revealed = bird.Tier <= currentTier;
                bool available = revealed && IsBirdAvailable(bird.Target);
                bool displayedOnLookout = bird.CollectedVisual && bird.Target.Marked;
                bird.Visual.gameObject.SetActive(revealed && !displayedOnLookout);
                bird.DiscoveryBadge.SetActive(revealed && bird.Target.Marked && !displayedOnLookout);
                bird.EligibilityGlow.SetActive(available);
                bird.Collider.enabled = available;
                float ease = Difficulty <= 0 ? 1.18f : Difficulty == 1 ? 1.04f : 0.94f;
                bird.Collider.radius = Mathf.Max(bird.Width * 0.52f, bird.Height * 0.48f) * ease;
            }
        }
        protected override bool CanSelect(SkyTarget target, bool gaze) => IsPlaying && IsBirdAvailable(target);

        protected override object DescribeTarget(SkyTarget target)
        {
            var bird = birds.Find(item => item.Target == target);
            if (bird == null)
            {
                return null;
            }

            return new
            {
                tier = bird.Tier + 1,
                bird = bird.Slot + 1,
                model = bird.ModelName,
                hidingSpot = DescribeHidingSpot(bird.SpawnMarker),
                feetInSceneryMetres = bird.FeetPosition,
                widthMetres = bird.Width,
                heightMetres = bird.Height,
                yawDegrees = bird.Yaw,
                selectionRadiusMetres = bird.Collider.radius,
                currentTier = CurrentTier,
                round = completedRounds + 1,
                tierAvailableSessionSeconds = tierAvailableSessionTime,
                ascentActiveOrPending = ascending || pendingAscent,
                refreshActive = waitingForRefresh,
                collectionFinaleActive = collectionWave != null || collectionMessage,
                sceneryPositionInWorld = sceneryRoot.position,
                sceneryRotationInWorld = sceneryRoot.rotation
            };
        }

        protected override void SelectTarget(SkyTarget target, string method)
        {
            if (!target || target.Marked || !CanSelect(target, method == "HeadDwell")) return;
            var bird = birds.Find(item => item.Target == target);
            Award(target, PointsPerBird, method, new {
                tier = CurrentTier, bird = target.Index % birdIndexStride + 1, gardenHeightMetres = currentHeight,
                physicalRigAscentMetres = physicalRigHeight, round = completedRounds + 1,
                tierAvailableSessionSeconds = tierAvailableSessionTime, timeSinceTierAvailable = SessionTime - tierAvailableSessionTime,
                birdWidthMetres = bird != null ? bird.Width : 0, birdFacingYawDegrees = bird != null ? bird.Yaw : 0,
                model = bird?.ModelName, hidingSpot = DescribeHidingSpot(bird?.SpawnMarker),
                selectionRadiusMetres = bird != null ? bird.Collider.radius : (float?)null
            });
            if (!target.Marked) return;
            DisplayCollectedBird(bird);
            foundInTier++;
            LogEvent("BirdDiscovered", new { target.Id, tier = CurrentTier, foundInTier, height = currentHeight });
            UpdateBirdPresentation(); UpdateMarkers();
            if (foundInTier < BirdCountForTier(currentTier)) return;
            completedRounds++;
            int nextTier = NextPopulatedTier(currentTier);
            if (nextTier >= 0)
            {
                BeginAscent(nextTier);
                return;
            }

            if (!BeginCollectionWave() && RepeatFinalTier)
            {
                BeginRefresh();
            }
        }

        void DisplayCollectedBird(BirdState bird)
        {
            if (bird == null || bird.CollectedVisual || !BirdCollectionSpots ||
                collectedBirdCount >= BirdCollectionSpots.childCount)
            {
                return;
            }

            var spot = BirdCollectionSpots.GetChild(collectedBirdCount++);
            // Keep the search target on its island for scoring and repeat searches.
            bird.CollectedVisual = Instantiate(bird.Visual, spot, false);
            bird.CollectedVisual.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            bird.CollectedVisual.name = "Collected " + bird.ModelName;
            bird.CollectedVisual.gameObject.SetActive(true);
        }

        bool BeginCollectionWave()
        {
            if (collectionCelebrated || !BirdCollectionSpots || birds.Count == 0 || collectedBirdCount != birds.Count)
            {
                return false;
            }

            var wave = new List<Transform>(birds.Count);
            foreach (var bird in birds)
            {
                if (!bird.CollectedVisual)
                {
                    return false;
                }
                wave.Add(bird.CollectedVisual);
            }
            wave.Sort((left, right) => BirdCollectionSpots.InverseTransformPoint(left.position).x
                .CompareTo(BirdCollectionSpots.InverseTransformPoint(right.position).x));
            collectionCelebrated = true;
            collectionWave = wave;
            collectionWaveElapsed = 0f;
            LogEvent("BirdCollectionCompleted", new { tier = CurrentTier, birdsCollected = collectedBirdCount });
            return true;
        }

        float CollectionWaveDuration => CelebrationLeadIn + (collectionWave.Count - 1) * CelebrationStagger + CelebrationHopSeconds;

        void UpdateCollectionWave(float delta)
        {
            collectionWaveElapsed += delta;
            bool finished = collectionWaveElapsed >= CollectionWaveDuration;
            for (int index = 0; index < collectionWave.Count; index++)
            {
                var visual = collectionWave[index];
                if (!visual)
                {
                    continue;
                }

                float elapsed = collectionWaveElapsed - CelebrationLeadIn - index * CelebrationStagger;
                float phase = Mathf.Clamp01(elapsed / CelebrationHopSeconds);
                if (finished || phase >= 1f)
                {
                    visual.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                }
                else
                {
                    float arc = Mathf.Sin(phase * Mathf.PI);
                    float turn = Mathf.SmoothStep(0f, 360f, phase);
                    visual.SetLocalPositionAndRotation(Vector3.up * (arc * arc * CelebrationHopHeight),
                        Quaternion.Euler(0f, turn, 0f));
                }
            }
            if (finished)
            {
                collectionWave = null;
                collectionMessage = SkywardCollectionMessage.Show(Input && Input.Head ? Input.Head.transform : null, FinishCollection);
                if (!collectionMessage)
                {
                    FinishCollection();
                }
            }
        }

        void FinishCollection()
        {
            collectionMessage = null;
            EndSession("CollectionCompleted");
        }

        void BeginAscent(int destinationTier)
        {
            ascentDestinationTier = Mathf.Clamp(destinationTier, 0, resolvedTierCount - 1);
            ascentFrom = presentationOffset;
            ascentTo = GetLevelOffset(ascentDestinationTier);
            ascentRigFrom = physicalRigOffset;
            ascentRigTo = physicalRigOffset;
            ascentElapsed = 0;
            ascentMovesRig = AscentEnabled;
            if (ascentMovesRig)
            {
                ascentRigTo = levelOffsets[ascentDestinationTier].HasValue
                    ? ascentTo
                    : physicalRigOffset + ascentTo - ascentFrom;
            }
            float distance = Mathf.Max(Vector3.Distance(ascentFrom, ascentTo), Vector3.Distance(ascentRigFrom, ascentRigTo));
            float remaining = distance / Mathf.Max(0.1f, resolvedTierGap);
            ascentSeconds = Mathf.Max(4f, Mathf.Clamp(AscentDuration, 8, 30) * remaining) / PlatformSpeedMultiplierSetting;
            pendingAscent = true; ascending = true;
            LogEvent("TierTransitionStarted", new { fromTier = CurrentTier, toTier = destinationTier + 1,
                rigAscentEnabled = ascentMovesRig, fromHeight = ascentFrom.y, toHeight = ascentTo.y,
                fromOffset = ascentFrom, toOffset = ascentTo, durationSeconds = ascentSeconds });
            UpdateBirdPresentation();
        }
        void UpdateAscent(float delta)
        {
            ascentElapsed += delta;
            float t = Mathf.Clamp01(ascentElapsed / ascentSeconds);
            float eased = t * t * t * (t * (t * 6 - 15) + 10);
            ApplyPresentation(Vector3.Lerp(ascentFrom, ascentTo, eased), Vector3.Lerp(ascentRigFrom, ascentRigTo, eased));
            if (t >= 1)
            {
                CompleteAscent();
            }
        }

        void ApplyPresentation(Vector3 offset, Vector3 rigOffset)
        {
            Vector3 delta = rigOffset - physicalRigOffset;
            if (delta.sqrMagnitude > 0f)
            {
                // Transition events record milestones, and the optional pose stream samples motion.
                TranslateExperience(delta);
            }
            physicalRigOffset = rigOffset;
            presentationOffset = offset;
            // Offset scenery by the full presentation movement even when the rig stays put.
            sceneryRoot.localPosition = WorldFrame.InverseTransformVector(-presentationOffset);
        }

        void ReturnToStartingTier()
        {
            currentTier = Mathf.Max(0, NextPopulatedTier(-1));
            Vector3 offset = resolvedTierCount > 0 ? GetLevelOffset(currentTier) : Vector3.zero;
            bool useRig = AscentEnabled && resolvedTierCount > 0 && levelOffsets[currentTier].HasValue;
            ApplyPresentation(offset, useRig ? offset : Vector3.zero);
        }

        protected override void WorldRecalibrated()
        {
            sceneryRoot.localPosition = WorldFrame.InverseTransformVector(-presentationOffset);
            boxClouds?.Tick(0f);
        }

        void CompleteAscent()
        {
            ApplyPresentation(ascentTo, ascentRigTo);
            currentTier = ascentDestinationTier; ascending = false; pendingAscent = false; foundInTier = 0;
            tierAvailableSessionTime = SessionTime;
            ChooseRoundHidingSpots();
            LogRoundHidingSpots();
            foreach (var bird in birds) if (bird.Tier == currentTier) MakeAvailable(bird.Target);
            UpdateBirdPresentation(); UpdateMarkers();
            LogEvent("HeightTierReached", new { tier = CurrentTier, presentationHeightMetres = currentHeight,
                physicalRigAscentMetres = physicalRigHeight, rigAscentEnabled = ascentMovesRig,
                presentationOffset, physicalRigOffset });
        }
        void BeginRefresh()
        {
            waitingForRefresh = true;
            refreshAt = WorldTime + Mathf.Max(0.5f, RefreshFlightSeconds);
            LogEvent("BirdRoundCompleted", new { tier = CurrentTier, round = completedRounds });
            UpdateBirdPresentation();
        }
        void RefreshBirds()
        {
            waitingForRefresh = false; foundInTier = 0; tierAvailableSessionTime = SessionTime;
            ChooseRoundHidingSpots();
            LogRoundHidingSpots();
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
        protected override void PrepareSessionTargets()
        {
            if (!pendingAscent && !waitingForRefresh)
            {
                ChooseRoundHidingSpots();
            }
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
                LogRoundHidingSpots();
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
            if (collectionWave != null)
            {
                foreach (var visual in collectionWave)
                {
                    if (visual)
                    {
                        visual.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                    }
                }
                collectionWave = null;
            }
            if (collectionMessage)
            {
                collectionMessage.Dismiss();
                collectionMessage = null;
            }

            if (ascending)
                LogEvent("TierTransitionStopped", new { reason, tier = CurrentTier, destinationTier = ascentDestinationTier + 1,
                    presentationHeightMetres = currentHeight, physicalRigAscentMetres = physicalRigHeight });
            ascending = false;
            waitingForRefresh = false;
            UpdateBirdPresentation();
        }

        protected override void PresentResults(string reason)
        {
            if (reason == "ApplicationQuit" || reason == "GameClosed" || reason == "SceneReset")
            {
                return;
            }

            roundResetInProgress = true;
            Menu.SetVisible(false);
            SkywardResetFade.Play(Input ? Input.Head : null, ResetRound, () =>
            {
                roundResetInProgress = false;
                ShowResults();
            });
        }

        void ResetRound()
        {
            pendingAscent = false;
            collectionCelebrated = false;
            collectedBirdCount = 0;
            foundInTier = 0;
            completedRounds = 0;
            tierAvailableSessionTime = 0;
            ReturnToStartingTier();

            foreach (var bird in birds)
            {
                if (bird.CollectedVisual)
                {
                    bird.CollectedVisual.gameObject.SetActive(false);
                    Destroy(bird.CollectedVisual.gameObject);
                    bird.CollectedVisual = null;
                }
                bird.Target.Marked = false;
                if (bird.StartingHidingSpot)
                {
                    PlaceBirdAtHidingSpot(bird, bird.StartingHidingSpot);
                }
                else
                {
                    bird.Target.transform.localPosition = bird.FeetPosition;
                }
                for (int index = 0; index < bird.Wings.Length; index++)
                {
                    bird.Wings[index].localRotation = bird.WingRotations[index];
                }
            }
            if (boxClouds != null)
            {
                boxClouds.ResetPositions();
            }
            else
            {
                foreach (var cloudWind in sceneryRoot.GetComponentsInChildren<SkywardCloudWind>())
                {
                    cloudWind.ResetPositions();
                }
            }

            UpdateBirdPresentation();
            UpdateMarkers();
        }

        void UpdateMarkers()
        {
            for (int index = 0; index < discoveryLights.Count; index++)
            {
                var light = discoveryLights[index];
                if (!light) continue;
                light.gameObject.SetActive(index < BirdCountForTier(currentTier));
                light.sharedMaterial = SkyArt.Material(index < foundInTier ? gold : pale);
            }
            for (int index = 0; index < tierLights.Count; index++)
            {
                var light = tierLights[index];
                if (!light) continue;
                light.gameObject.SetActive(BirdCountForTier(index) > 0);
                light.sharedMaterial = SkyArt.Material(index <= currentTier ? gold : pale);
            }
        }
        public override Dictionary<string, object> AdditionalSettings()
        {
            var layout = new List<object>();
            foreach (var bird in birds)
            {
                layout.Add(new { bird = bird.Slot + 1, tier = bird.Tier + 1, feetPosition = bird.FeetPosition,
                    model = bird.ModelName, widthMetres = bird.Width, heightMetres = bird.Height,
                    yawDegrees = bird.Yaw, selectionRadiusMetres = bird.Collider.radius,
                    hidingSpot = DescribeHidingSpot(bird.SpawnMarker) });
            }
            var destinations = new Vector3[resolvedTierCount];
            for (int tier = 0; tier < destinations.Length; tier++)
            {
                destinations[tier] = GetLevelOffset(tier);
            }
            return new Dictionary<string, object> {
                { "requestedRandomSeed", RandomSeed }, { "resolvedRandomSeed", resolvedSeed },
                { "birdsPerTier", resolvedBirdCount }, { "heightTiers", resolvedTierCount }, { "resolvedBirdLayout", layout },
                { "pointsPerBird", PointsPerBird }, { "rigAscentEnabled", AscentEnabled },
                { "platformSpeedMultiplier", PlatformSpeedMultiplierSetting },
                { "cloudSpawnBoxCount", boxClouds?.BoxCount ?? 0 },
                { "stationaryPresentation", "Smooth scenery translation; rig and home platform remain fixed" },
                { "requestedTierGapMetres", HeightPerTier }, { "resolvedTierGapMetres", resolvedTierGap },
                { "levelDestinationOffsetsMetres", destinations },
                { "ascentDurationSeconds", Mathf.Clamp(AscentDuration, 8, 30) }, { "repeatFinalTier", RepeatFinalTier },
                { "startingTier", CurrentTier }, { "startingPresentationHeightMetres", currentHeight },
                { "startingPhysicalRigAscentMetres", physicalRigHeight }, { "unfinishedTransition", pendingAscent },
                { "futureBirdsHiddenUntilTierReached", true }, { "interaction", "head_reticle_dwell_or_controller_trigger" }
            };
        }
    }
}
