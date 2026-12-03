using System;
using System.Collections.Generic;
using SkySuite;
using SkySuite.Editor;
using UnityEditor;
using UnityEngine;
using Random = System.Random;

namespace Cloudreach.Experience.Editor
{
    internal static class CloudreachDemoForest
    {
        private static readonly string[] TreeNames = { "Tree01", "Tree02", "Tree03", "Tree04", "Tree05" };
        private static readonly string[] PlantNames = { "Plant", "Round shrub", "Grass clump", "Bluebells" };

        internal static (int trees, int plants) Plant(
            Transform surface, Vector2 radii, Vector2 clearing, float clearingRadius,
            int trees, int plants, Random random, Func<Vector2, float?> height, bool frameView = false)
        {
            var treePositions = new List<Vector2>();
            var plantPositions = new List<Vector2>();
            var interior = radii * 0.9f;
            float islandSize = Mathf.Min(radii.x, radii.y);
            float treeSpacing = Mathf.Clamp(islandSize * 0.16f, 1.15f, 2.1f);
            float treeHeight = frameView ? 5.25f : Mathf.Clamp(islandSize * 0.55f, 1.4f, 3.6f);

            if (trees > 0)
            {
                var parent = SkyWorldPrefabUtility.Node("Trees", surface).transform;
                var palette = LoadPalette("Trees", TreeNames);
                if (frameView)
                {
                    // Root the two tallest trees outside the clearing to bracket the initial view.
                    TryTree(clearing + new Vector2(-clearingRadius - 0.35f, 1.45f), 0, 6.0f);
                    if (treePositions.Count < trees)
                        TryTree(clearing + new Vector2(clearingRadius + 0.15f, 2.05f), 2, 5.65f);
                }

                for (int attempt = 0; attempt < trees * 24 && treePositions.Count < trees; attempt++)
                {
                    Vector2 point = Vector2.Scale(SampleDisk(random), interior);
                    if (frameView && random.NextDouble() < 0.4)
                        point = clearing + SampleDirection(random) * (clearingRadius + Range(random, 0.6f, 3.3f));

                    int species = random.Next(palette.Length);
                    TryTree(point, species, treeHeight * Range(random, 0.67f, 1f));
                }

                void TryTree(Vector2 point, int species, float size)
                {
                    Vector2 fromClearing = point - clearing;
                    // +Z is forward from the bed. Leave a widening line of sight to the distant peaks.
                    if (frameView && fromClearing.y > 0f && Mathf.Abs(fromClearing.x) < 1.4f + fromClearing.y * 0.2f)
                        return;
                    if (!Fits(point, interior, clearing, clearingRadius) || !Spaced(point, treePositions, treeSpacing))
                        return;

                    float? ground = height(point);
                    if (!ground.HasValue)
                        return;
                    var asset = palette[species];
                    Place(asset, parent, point, ground.Value, size / asset.bounds.size.y, random);
                    treePositions.Add(point);
                }
            }

            if (plants > 0)
            {
                var parent = SkyWorldPrefabUtility.Node("Understory", surface).transform;
                var palette = LoadPalette("Plants", PlantNames);
                float clusterSize = Mathf.Clamp(islandSize * 0.22f, 0.8f, 2.6f);
                for (int attempt = 0; attempt < plants * 18 && plantPositions.Count < plants; attempt++)
                {
                    // Most plants are sampled near an accepted tree, with occasional open-ground patches.
                    Vector2 point = treePositions.Count > 0 && random.NextDouble() < 0.8
                        ? treePositions[random.Next(treePositions.Count)] + SampleDisk(random) * clusterSize
                        : Vector2.Scale(SampleDisk(random), interior);
                    if (!Fits(point, interior, clearing, clearingRadius) ||
                        !Spaced(point, plantPositions, 0.55f) || !Spaced(point, treePositions, 0.42f))
                        continue;

                    float? ground = height(point);
                    if (!ground.HasValue)
                        continue;
                    var asset = palette[random.NextDouble() < 0.52 ? 0 : random.Next(1, palette.Length)];
                    Place(asset, parent, point, ground.Value, Range(random, 0.75f, 1.3f), random);
                    plantPositions.Add(point);
                }
            }

            return (treePositions.Count, plantPositions.Count);
        }

        private static (GameObject prefab, Bounds bounds)[] LoadPalette(string category, string[] names)
        {
            var result = new (GameObject prefab, Bounds bounds)[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                string path = SkyWorldPrefabUtility.Root("Cloudreach") + "/" + category + "/" + names[i] + ".prefab";
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!prefab)
                    throw new InvalidOperationException("Missing Cloudreach vegetation prefab: " + path);

                Bounds bounds = SkyArt.LocalBounds(prefab);
                if (bounds.size.y <= 0f)
                    throw new InvalidOperationException("Cloudreach vegetation has no visible height: " + path);
                result[i] = (prefab, bounds);
            }
            return result;
        }

        private static void Place((GameObject prefab, Bounds bounds) asset, Transform parent,
            Vector2 point, float ground, float scale, Random random)
        {
            Vector3 position = new Vector3(point.x, ground - asset.bounds.min.y * scale, point.y);
            Quaternion rotation = Quaternion.Euler(0f, Range(random, 0f, 360f), 0f);
            SkyWorldPrefabUtility.Add(asset.prefab, parent, position, rotation, Vector3.one * scale);
        }

        private static bool Fits(Vector2 point, Vector2 interior, Vector2 clearing, float clearingRadius)
        {
            var relative = new Vector2(point.x / interior.x, point.y / interior.y);
            return relative.sqrMagnitude <= 1f && (point - clearing).sqrMagnitude >= clearingRadius * clearingRadius;
        }

        private static bool Spaced(Vector2 point, List<Vector2> placed, float spacing)
        {
            float limit = spacing * spacing;
            foreach (var other in placed)
                if ((point - other).sqrMagnitude < limit)
                    return false;
            return true;
        }

        private static Vector2 SampleDisk(Random random) =>
            SampleDirection(random) * Mathf.Sqrt((float)random.NextDouble());

        private static Vector2 SampleDirection(Random random)
        {
            float angle = Range(random, 0f, 2f * Mathf.PI);
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        }

        private static float Range(Random random, float min, float max) =>
            Mathf.Lerp(min, max, (float)random.NextDouble());
    }
}
