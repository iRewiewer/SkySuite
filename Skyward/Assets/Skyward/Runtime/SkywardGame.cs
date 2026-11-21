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
        [Tooltip("Optional bird feet positions, listed in tier order. Unassigned entries use the default layout.")]
        public Transform[] BirdSpawns;
        [Min(0.5f)] public float RefreshFlightSeconds = 2.4f;
        [Header("Ascent presentation")]
        [Tooltip("When disabled, the rig stays still and scenery moves smoothly to present the next tier.")]
        public bool AscentEnabled = true;
        [Range(1.8f, 4.5f)] public float HeightPerTier = 2.6f;
        [Range(8f, 30f)] public float AscentDuration = 12f;
        public bool RepeatFinalTier = true;

        public override string GameTitle => "Skyward";
        public override string GameDescription => "Find the birds with mint rings.\nLook at one or point and press the trigger. Find every bird in this level to reach the next level.";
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
            Notice = AscentEnabled ? "Your view rises gently between levels." :
                "Your view stays still while the scenery moves to the next level.";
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
        readonly List<BirdState> birds = new List<BirdState>();
        readonly List<Renderer> discoveryLights = new List<Renderer>(), tierLights = new List<Renderer>();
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
            sceneryRoot = new GameObject("Skyward / bird tiers and scenery").transform;
            sceneryRoot.SetParent(WorldFrame, false);
            if (EnvironmentLayout != null)
            {
                EnvironmentLayout.AdoptHome(WorldFrame);
                EnvironmentLayout.AdoptScenery(sceneryRoot);
            }
            for (int tier = 0; tier < resolvedTierCount; tier++) CreateTier(tier);
            CreateProgressLights();
            UpdateBirdPresentation(); UpdateMarkers();
        }
        float Next(float minimum, float maximum) => minimum + (float)random.NextDouble() * (maximum - minimum);

        void CreateProgressLights()
        {
            for (int index = 0; index < resolvedBirdCount; index++)
            {
                float x = (index - (resolvedBirdCount - 1) * 0.5f) * 0.26f;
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
                Vector3 feetPosition = DefaultBirdPosition(tier, slot, resolvedBirdCount, resolvedTierGap);
                float yaw = Next(0, 360);
                if (spawn)
                {
                    feetPosition = sceneryRoot.InverseTransformPoint(spawn.position);
                    yaw = (Quaternion.Inverse(sceneryRoot.rotation) * spawn.rotation).eulerAngles.y;
                }
                CreateBird(tier, slot, feetPosition, widths[slot], yaw);
            }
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
            if (Application.isPlaying || !Input || !Input.Head) return;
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
                    widthMetres = bird.Width, heightMetres = bird.Height, yawDegrees = bird.Yaw, selectionRadiusMetres = bird.Collider.radius });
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
