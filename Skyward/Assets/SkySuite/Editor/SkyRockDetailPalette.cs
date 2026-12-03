using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace SkySuite.Editor
{
    /// <summary>Optional natural rock decoration, with persistent meshes and no gameplay components.</summary>
    public static class SkyRockDetailPalette
    {
        static readonly string[] Names =
        {
            "PebblePatch", "FlatSteppingRock", "RoundedBoulder", "RoughBoulder", "SplitBoulder", "MossyBoulder",
            "StandingStone", "BalancedStones", "RockArch", "ShelfOutcrop", "CliffColumn", "ThreePeakOutcrop",
            "RoughStonePath", "CurvedStonePath", "BasaltCluster", "QuartzCluster", "DryCreekStones", "RockStairway"
        };

        public static List<GameObject> Build(string game)
        {
            var palette = new Palette(game);
            var result = new List<GameObject>();
            for (int i = 0; i < Names.Length; i++)
            {
                int variant = i;
                result.Add(SkyWorldPrefabUtility.Save(palette.Root + "/Rocks/" + Names[i] + ".prefab",
                    () => Create(palette, variant)));
            }
            return result;
        }

        sealed class Palette
        {
            public readonly string Root;
            public readonly Material Stone, Slate, Moss, Quartz;
            readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();

            public Palette(string game)
            {
                Root = SkyWorldPrefabUtility.Root(game);
                string folder = Root + "/Support/Nature/Materials";
                Stone = SkyWorldPrefabUtility.ColorMaterial(folder, "RockWarmStone", new Color(0.51f, 0.52f, 0.46f));
                Slate = SkyWorldPrefabUtility.ColorMaterial(folder, "RockCoolSlate", new Color(0.36f, 0.43f, 0.44f));
                Moss = SkyWorldPrefabUtility.ColorMaterial(folder, "RockMossSage", new Color(0.43f, 0.55f, 0.36f));
                Quartz = SkyWorldPrefabUtility.ColorMaterial(folder, "RockPaleQuartz", new Color(0.72f, 0.77f, 0.72f));
            }

            public Mesh Mesh(string shape)
            {
                if (!meshes.TryGetValue(shape, out var mesh) || !mesh)
                {
                    mesh = SavedMesh(Root + "/Support/Nature/Meshes", shape);
                    meshes[shape] = mesh;
                }
                return mesh;
            }
        }

        static GameObject Create(Palette p, int variant)
        {
            var root = SkyWorldPrefabUtility.Node(Names[variant]);
            var parent = root.transform;
            try
            {
                switch (variant)
                {
                    case 0:
                        for (int i = 0; i < 9; i++)
                        {
                            float angle = i * 2.399963f;
                            float radius = i == 0 ? 0 : 0.42f + i * 0.09f;
                            float size = 0.27f + i % 3 * 0.11f;
                            Part(p, parent, "Rounded", new Vector3(Mathf.Cos(angle) * radius, 0, Mathf.Sin(angle) * radius * 0.8f),
                                new Vector3(size, size * 0.52f, size * 0.8f), i % 3 == 0 ? p.Slate : p.Stone, new Vector3(0, i * 37, 0));
                        }
                        break;
                    case 1:
                        Part(p, parent, "Slab", Vector3.zero, new Vector3(1.6f, 0.22f, 1.1f), p.Stone);
                        break;
                    case 2:
                        Part(p, parent, "Rounded", Vector3.zero, new Vector3(2, 1.6f, 1.75f), p.Stone);
                        break;
                    case 3:
                        Part(p, parent, "Rough", Vector3.zero, new Vector3(2.1f, 1.95f, 1.85f), p.Slate, new Vector3(0, 17, 0));
                        break;
                    case 4:
                        Part(p, parent, "Shard", new Vector3(-0.58f, 0, 0), new Vector3(0.95f, 1.85f, 1.55f), p.Stone, new Vector3(0, -8, -4));
                        Part(p, parent, "Shard", new Vector3(0.58f, 0, 0.04f), new Vector3(0.95f, 1.65f, 1.5f), p.Stone, new Vector3(0, 172, 4));
                        break;
                    case 5:
                        Part(p, parent, "Rounded", Vector3.zero, new Vector3(2, 1.3f, 1.65f), p.Stone);
                        Part(p, parent, "Slab", new Vector3(-0.25f, 1.06f, 0.05f), new Vector3(1.35f, 0.16f, 1.1f), p.Moss, new Vector3(0, 23, -7));
                        break;
                    case 6:
                        Part(p, parent, "Shard", Vector3.zero, new Vector3(0.85f, 2.8f, 0.75f), p.Slate, new Vector3(0, 18, -7));
                        break;
                    case 7:
                        Part(p, parent, "Rounded", Vector3.zero, new Vector3(1.45f, 0.75f, 1.3f), p.Stone);
                        Part(p, parent, "Slab", new Vector3(0.08f, 0.63f, 0.02f), new Vector3(1.1f, 0.5f, 1), p.Slate, new Vector3(0, 34, 0));
                        Part(p, parent, "Rounded", new Vector3(-0.05f, 1.06f, 0), new Vector3(0.62f, 0.42f, 0.58f), p.Stone);
                        break;
                    case 8:
                        // Separate closed stones preserve a real opening without concave cap triangulation.
                        Part(p, parent, "Rough", new Vector3(-1.15f, 0, 0), new Vector3(0.85f, 1.85f, 0.95f), p.Stone);
                        Part(p, parent, "Rough", new Vector3(1.15f, 0, 0), new Vector3(0.85f, 1.85f, 0.95f), p.Stone);
                        Part(p, parent, "Slab", new Vector3(-0.65f, 1.65f, 0), new Vector3(1.25f, 0.7f, 0.95f), p.Stone, new Vector3(0, 0, 19));
                        Part(p, parent, "Slab", new Vector3(0.65f, 1.65f, 0), new Vector3(1.25f, 0.7f, 0.95f), p.Stone, new Vector3(0, 0, -19));
                        Part(p, parent, "Rough", new Vector3(0, 1.96f, 0), new Vector3(1.0f, 0.65f, 1), p.Slate);
                        break;
                    case 9:
                        Part(p, parent, "Rough", new Vector3(-0.45f, 0, 0), new Vector3(2.7f, 1.4f, 1.9f), p.Slate);
                        Part(p, parent, "Slab", new Vector3(0.25f, 1.06f, 0.1f), new Vector3(3.4f, 0.38f, 2.15f), p.Stone);
                        Part(p, parent, "Rough", new Vector3(-0.9f, 1.2f, 0.35f), new Vector3(1.15f, 0.95f, 1.1f), p.Slate);
                        break;
                    case 10:
                        Part(p, parent, "Column", Vector3.zero, new Vector3(1.25f, 4.4f, 1.3f), p.Slate);
                        Part(p, parent, "Rounded", new Vector3(0, 0, 0), new Vector3(1.8f, 0.65f, 1.65f), p.Stone);
                        Part(p, parent, "Slab", new Vector3(0.22f, 2.1f, 0.1f), new Vector3(1.95f, 0.26f, 1.65f), p.Stone, new Vector3(0, 23, 0));
                        break;
                    case 11:
                        Part(p, parent, "Shard", new Vector3(0, 0, 0.15f), new Vector3(1.5f, 2.6f, 1.3f), p.Slate);
                        Part(p, parent, "Shard", new Vector3(-0.85f, 0, 0), new Vector3(1.15f, 1.9f, 1.2f), p.Stone, new Vector3(0, -25, 0));
                        Part(p, parent, "Shard", new Vector3(0.8f, 0, -0.08f), new Vector3(1.1f, 1.45f, 1.15f), p.Stone, new Vector3(0, 37, 0));
                        break;
                    case 12:
                        for (int i = 0; i < 7; i++)
                            Part(p, parent, "Slab", new Vector3(i % 2 == 0 ? -0.12f : 0.12f, 0, (i - 3) * 0.76f),
                                new Vector3(0.86f + i % 2 * 0.12f, 0.14f + i % 3 * 0.025f, 0.68f), p.Stone, new Vector3(0, i * 31, 0));
                        break;
                    case 13:
                        for (int i = 0; i < 7; i++)
                        {
                            float angle = Mathf.Lerp(-65, 65, i / 6f) * Mathf.Deg2Rad;
                            Part(p, parent, "Slab", new Vector3(Mathf.Sin(angle) * 2.6f, 0, Mathf.Cos(angle) * 2.6f - 2),
                                new Vector3(0.78f, 0.17f, 0.64f), p.Stone, new Vector3(0, -angle * Mathf.Rad2Deg, 0));
                        }
                        break;
                    case 14:
                        for (int i = 0; i < 7; i++)
                        {
                            float angle = i / 6f * Mathf.PI * 2;
                            float radius = i == 6 ? 0 : 0.6f;
                            Part(p, parent, "Column", new Vector3(Mathf.Cos(angle) * radius, 0, Mathf.Sin(angle) * radius),
                                new Vector3(0.62f, 1.35f + i % 3 * 0.6f, 0.62f), p.Slate, new Vector3(0, 30, 0));
                        }
                        break;
                    case 15:
                        Part(p, parent, "Crystal", Vector3.zero, new Vector3(0.55f, 1.8f, 0.55f), p.Quartz);
                        for (int i = 0; i < 4; i++)
                        {
                            float angle = i * 90 * Mathf.Deg2Rad;
                            Part(p, parent, "Crystal", new Vector3(Mathf.Cos(angle) * 0.35f, 0, Mathf.Sin(angle) * 0.35f),
                                new Vector3(0.4f, 0.85f + i % 2 * 0.3f, 0.4f), p.Quartz, new Vector3(Mathf.Sin(angle) * 17, i * 90, -Mathf.Cos(angle) * 17));
                        }
                        break;
                    case 16:
                        for (int i = 0; i < 12; i++)
                        {
                            float side = i % 2 == 0 ? -1 : 1;
                            float z = (i / 2 - 2.5f) * 0.65f;
                            float size = 0.38f + i % 3 * 0.1f;
                            Part(p, parent, "Rounded", new Vector3(side * (0.68f + Mathf.Sin(i * 1.7f) * 0.13f), 0, z),
                                new Vector3(size, size * 0.55f, size * 0.85f), i % 3 == 0 ? p.Slate : p.Stone, new Vector3(0, i * 47, 0));
                        }
                        for (int i = 0; i < 4; i++)
                            Part(p, parent, "Slab", new Vector3(Mathf.Sin(i) * 0.15f, 0, (i - 1.5f) * 0.7f),
                                new Vector3(0.4f, 0.045f, 0.35f), p.Slate, new Vector3(0, i * 39, 0));
                        break;
                    default:
                        for (int i = 0; i < 4; i++)
                            Part(p, parent, "Slab", new Vector3(0, 0, (i - 1.5f) * 0.72f),
                                new Vector3(1.45f - i * 0.07f, 0.18f + i * 0.22f, 0.9f), p.Stone, new Vector3(0, (i % 2 * 2 - 1) * 5, 0));
                        break;
                }
                // Rotated shards can extend below their local base. Ground the whole composition once.
                float bottom = SkyArt.LocalBounds(root).min.y;
                foreach (Transform child in parent) child.localPosition -= Vector3.up * bottom;
                return root;
            }
            catch
            {
                UnityEngine.Object.DestroyImmediate(root);
                throw;
            }
        }

        static void Part(Palette p, Transform parent, string shape, Vector3 position, Vector3 size, Material material,
            Vector3 rotation = default(Vector3))
        {
            var item = SkyWorldPrefabUtility.Node("Rock " + shape, parent);
            item.transform.localPosition = position;
            item.transform.localScale = size;
            item.transform.localRotation = Quaternion.Euler(rotation);
            item.AddComponent<MeshFilter>().sharedMesh = p.Mesh(shape);
            item.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        static Mesh SavedMesh(string folder, string shape)
        {
            string path = folder + "/Rock" + shape + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing) return existing;
            if (File.Exists(path)) throw new InvalidOperationException("Existing rock mesh was left untouched: " + path);
            SkyWorldPrefabUtility.EnsureFolder(folder);

            int sides;
            float[] heights, radii;
            float roughness;
            switch (shape)
            {
                case "Rounded":
                    sides = 10; heights = new[] { 0f, 0.2f, 0.66f, 0.88f }; radii = new[] { 0.34f, 0.49f, 0.43f, 0.25f }; roughness = 0.06f;
                    break;
                case "Rough":
                    sides = 7; heights = new[] { 0f, 0.15f, 0.6f, 0.85f }; radii = new[] { 0.37f, 0.5f, 0.44f, 0.28f }; roughness = 0.18f;
                    break;
                case "Slab":
                    sides = 8; heights = new[] { 0f, 0.18f, 0.78f, 0.94f }; radii = new[] { 0.4f, 0.5f, 0.5f, 0.36f }; roughness = 0.10f;
                    break;
                case "Shard":
                    sides = 5; heights = new[] { 0f, 0.25f, 0.7f }; radii = new[] { 0.34f, 0.5f, 0.32f }; roughness = 0.13f;
                    break;
                case "Column":
                    sides = 6; heights = new[] { 0f, 1f }; radii = new[] { 0.5f, 0.5f }; roughness = 0;
                    break;
                case "Crystal":
                    sides = 6; heights = new[] { 0f, 0.7f }; radii = new[] { 0.38f, 0.4f }; roughness = 0;
                    break;
                default:
                    throw new ArgumentException("Unknown rock mesh shape: " + shape);
            }

            var rings = new Vector3[heights.Length, sides];
            for (int level = 0; level < heights.Length; level++)
                for (int i = 0; i < sides; i++)
                {
                    float angle = i / (float)sides * Mathf.PI * 2;
                    float radius = radii[level] * (1 + roughness * Mathf.Sin(i * 2.39f + 1.1f) * Mathf.Cos(i * 1.14f + level * 0.7f));
                    float y = heights[level];
                    if (level > 0 && roughness > 0) y += Mathf.Sin(i * 1.73f + level) * roughness * 0.18f;
                    rings[level, i] = new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius);
                }
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            int top = heights.Length - 1;
            var topCentre = new Vector3(shape == "Crystal" || shape == "Shard" ? 0.08f : 0, 1, -0.03f);
            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                Triangle(vertices, triangles, Vector3.zero, rings[0, i], rings[0, next]);
                Triangle(vertices, triangles, topCentre, rings[top, next], rings[top, i]);
                for (int level = 0; level < top; level++)
                {
                    var a = rings[level, i]; var b = rings[level, next];
                    var c = rings[level + 1, next]; var d = rings[level + 1, i];
                    Triangle(vertices, triangles, a, d, c);
                    Triangle(vertices, triangles, a, c, b);
                }
            }
            // Exact one-metre mesh bounds make the placement scale a readable width/height/depth in metres.
            var bounds = new Bounds(vertices[0], Vector3.zero);
            foreach (var vertex in vertices) bounds.Encapsulate(vertex);
            for (int i = 0; i < vertices.Count; i++)
            {
                var vertex = vertices[i];
                vertices[i] = new Vector3((vertex.x - bounds.center.x) / bounds.size.x,
                    (vertex.y - bounds.min.y) / bounds.size.y, (vertex.z - bounds.center.z) / bounds.size.z);
            }
            var mesh = new Mesh { name = "Rock" + shape };
            mesh.SetVertices(vertices); mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        static void Triangle(List<Vector3> vertices, List<int> triangles, Vector3 a, Vector3 b, Vector3 c)
        {
            int first = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c);
            triangles.Add(first); triangles.Add(first + 1); triangles.Add(first + 2);
        }
    }
}
