using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace SkySuite.Editor
{
    /// <summary>Optional, collider-free scenery pieces. Existing authored assets are never replaced.</summary>
    public static class SkyCloudTreePalette
    {
        static readonly string[] CloudNames =
        {
            "CumulusCluster", "LongLowBank", "FeatherWisp", "CloudArch", "CloudRing", "CloudTower",
            "TwinClouds", "AnvilCloud", "CloudCrescent", "WavingRibbon", "CloudStairway", "ScatteredCloudlets"
        };
        static readonly string[] TreeNames =
        {
            "Broadleaf", "LayeredPine", "WeepingWillow", "SilverBirch", "LeaningTree", "SplitTrunk",
            "RoundOak", "YoungSapling", "SlenderCypress", "UmbrellaTree", "SoftPalm", "BlossomTree"
        };

        public static List<GameObject> Build(string game)
        {
            var palette = new Palette(game);
            var result = new List<GameObject>();
            for (int i = 0; i < CloudNames.Length; i++)
            {
                int variant = i;
                result.Add(SkyWorldPrefabUtility.Save(palette.Root + "/Clouds/" + CloudNames[i] + ".prefab",
                    () => CreateCloud(palette, variant)));
            }
            for (int i = 0; i < TreeNames.Length; i++)
            {
                int variant = i;
                result.Add(SkyWorldPrefabUtility.Save(palette.Root + "/Trees/" + TreeNames[i] + ".prefab",
                    () => CreateTree(palette, variant)));
            }
            return result;
        }

        sealed class Palette
        {
            public readonly string Root;
            readonly string support;
            public readonly Material Cloud, Bark, Birch, Sage, Mint, Forest, Blossom;
            Mesh foliage, cone;
            public Mesh Foliage => foliage ? foliage : (foliage = SavedMesh(support, "FacetedFoliage", false));
            public Mesh Cone => cone ? cone : (cone = SavedMesh(support, "EightSidedCone", true));
            public Palette(string game)
            {
                Root = SkyWorldPrefabUtility.Root(game);
                support = Root + "/Support/Expanded";
                string folder = support + "/Materials";
                Cloud = SkyWorldPrefabUtility.ColorMaterial(folder, "CloudIvory", new Color(0.94f, 0.95f, 0.89f));
                Bark = SkyWorldPrefabUtility.ColorMaterial(folder, "WarmBark", new Color(0.38f, 0.31f, 0.25f));
                Birch = SkyWorldPrefabUtility.ColorMaterial(folder, "BirchBark", new Color(0.82f, 0.83f, 0.75f));
                Sage = SkyWorldPrefabUtility.ColorMaterial(folder, "LeafSage", new Color(0.40f, 0.56f, 0.41f));
                Mint = SkyWorldPrefabUtility.ColorMaterial(folder, "LeafMint", new Color(0.56f, 0.67f, 0.51f));
                Forest = SkyWorldPrefabUtility.ColorMaterial(folder, "LeafForest", new Color(0.26f, 0.43f, 0.36f));
                Blossom = SkyWorldPrefabUtility.ColorMaterial(folder, "DustyBlossom", new Color(0.75f, 0.58f, 0.62f));
            }
        }

        static GameObject CreateCloud(Palette p, int variant)
        {
            var root = SkyWorldPrefabUtility.Node(CloudNames[variant]);
            var parent = root.transform;
            switch (variant)
            {
                case 0:
                    Puff(p, parent, new Vector3(-0.65f, 0, 0), new Vector3(1.1f, 0.65f, 0.8f));
                    Puff(p, parent, Vector3.zero, new Vector3(1.5f, 0.85f, 1));
                    Puff(p, parent, new Vector3(0.65f, -0.05f, 0), new Vector3(1.05f, 0.55f, 0.7f));
                    Puff(p, parent, new Vector3(-0.15f, 0.35f, 0), new Vector3(0.95f, 0.85f, 0.85f));
                    break;
                case 1:
                    for (int i = 0; i < 6; i++) Puff(p, parent, new Vector3((i - 2.5f) * 0.42f, i % 2 * 0.08f, 0),
                        new Vector3(0.95f, 0.34f + i % 3 * 0.07f, 0.65f));
                    break;
                case 2:
                    for (int i = 0; i < 4; i++)
                    {
                        var puff = Puff(p, parent, new Vector3((i - 1.5f) * 0.51f, i * 0.11f, i * 0.05f),
                            new Vector3(1.3f - i * 0.2f, 0.19f, 0.32f));
                        puff.transform.localRotation = Quaternion.Euler(0, -12, 12);
                    }
                    break;
                case 3:
                    for (int i = 0; i < 7; i++)
                    {
                        float angle = i / 6f * Mathf.PI;
                        Puff(p, parent, new Vector3(Mathf.Cos(angle) * 1.15f, Mathf.Sin(angle) * 0.95f, 0), new Vector3(0.7f, 0.58f, 0.6f));
                    }
                    break;
                case 4:
                    for (int i = 0; i < 9; i++)
                    {
                        float angle = i / 9f * Mathf.PI * 2;
                        Puff(p, parent, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle) * 0.76f, 0), new Vector3(0.59f, 0.5f, 0.55f));
                    }
                    break;
                case 5:
                    for (int i = 0; i < 4; i++) Puff(p, parent, new Vector3(Mathf.Sin(i * 1.7f) * 0.16f, i * 0.49f, 0),
                        new Vector3(1.2f - i * 0.17f, 0.88f, 0.8f - i * 0.08f));
                    Puff(p, parent, new Vector3(0.52f, 0.18f, 0), new Vector3(0.75f, 0.55f, 0.6f));
                    break;
                case 6:
                    Puff(p, parent, new Vector3(-0.7f, 0.1f, 0), new Vector3(1.35f, 1.05f, 0.8f));
                    Puff(p, parent, new Vector3(0.65f, -0.1f, 0), new Vector3(1.15f, 0.85f, 0.85f));
                    Puff(p, parent, new Vector3(0, -0.25f, 0), new Vector3(1.15f, 0.36f, 0.65f));
                    break;
                case 7:
                    Puff(p, parent, new Vector3(0, -0.3f, 0), new Vector3(0.9f, 1.2f, 0.7f));
                    Puff(p, parent, new Vector3(-0.35f, 0.28f, 0), new Vector3(1.75f, 0.5f, 0.75f));
                    Puff(p, parent, new Vector3(0.65f, 0.32f, 0), new Vector3(1.5f, 0.35f, 0.6f));
                    Puff(p, parent, new Vector3(-0.65f, 0.12f, 0), new Vector3(0.7f, 0.6f, 0.65f));
                    break;
                case 8:
                    for (int i = 0; i < 7; i++)
                    {
                        float angle = Mathf.Lerp(-110, 110, i / 6f) * Mathf.Deg2Rad;
                        float size = 0.35f + Mathf.Sin(i / 6f * Mathf.PI) * 0.35f;
                        Puff(p, parent, new Vector3(-Mathf.Cos(angle) * 0.8f, Mathf.Sin(angle) * 0.95f, 0), new Vector3(size, size, 0.5f));
                    }
                    break;
                case 9:
                    for (int i = 0; i < 7; i++) Puff(p, parent, new Vector3((i - 3) * 0.43f, Mathf.Sin(i * 1.2f) * 0.18f, Mathf.Cos(i) * 0.1f),
                        new Vector3(0.83f, 0.24f, 0.34f));
                    break;
                case 10:
                    for (int i = 0; i < 4; i++) Puff(p, parent, new Vector3((i - 1.5f) * 0.6f, i * 0.37f, 0), new Vector3(1.12f, 0.55f, 0.7f));
                    break;
                default:
                    Puff(p, parent, new Vector3(-0.9f, 0.3f, 0.1f), new Vector3(0.85f, 0.55f, 0.55f));
                    Puff(p, parent, new Vector3(0.1f, -0.1f, 0), new Vector3(1.15f, 0.65f, 0.7f));
                    Puff(p, parent, new Vector3(1.13f, 0.42f, -0.1f), new Vector3(0.68f, 0.4f, 0.5f));
                    break;
            }
            OffsetChildren(root, -SkyArt.LocalBounds(root).center);
            return root;
        }

        static GameObject Puff(Palette p, Transform parent, Vector3 position, Vector3 scale) =>
            SkyWorldPrefabUtility.Primitive("Cloud puff", PrimitiveType.Sphere, parent, position, scale, p.Cloud);

        static GameObject CreateTree(Palette p, int variant)
        {
            var root = SkyWorldPrefabUtility.Node(TreeNames[variant]);
            var parent = root.transform;
            switch (variant)
            {
                case 0:
                    Branch(p, parent, Vector3.zero, new Vector3(0, 2.2f, 0), 0.16f);
                    Branch(p, parent, new Vector3(0, 1.4f, 0), new Vector3(-0.7f, 2.3f, 0), 0.09f);
                    Leaf(p, parent, new Vector3(-0.65f, 2.7f, 0), new Vector3(1.65f, 1.5f, 1.5f), p.Sage);
                    Leaf(p, parent, new Vector3(0.55f, 2.65f, 0.1f), new Vector3(1.8f, 1.6f, 1.6f), p.Mint);
                    Leaf(p, parent, new Vector3(0, 3.15f, -0.2f), new Vector3(1.6f, 1.35f, 1.5f), p.Sage);
                    break;
                case 1:
                    Branch(p, parent, Vector3.zero, new Vector3(0, 3.3f, 0), 0.12f);
                    for (int i = 0; i < 3; i++) Shape("Pine tier", p.Cone, parent, new Vector3(0, 0.65f + i * 0.8f, 0),
                        new Vector3(2.1f - i * 0.5f, 1.65f, 2.1f - i * 0.5f), i % 2 == 0 ? p.Forest : p.Sage);
                    break;
                case 2:
                    Branch(p, parent, Vector3.zero, new Vector3(0.12f, 2.6f, 0), 0.17f);
                    Leaf(p, parent, new Vector3(0, 2.75f, 0), new Vector3(2.8f, 1.2f, 2.4f), p.Sage);
                    for (int i = 0; i < 7; i++)
                    {
                        float angle = i / 7f * Mathf.PI * 2;
                        Leaf(p, parent, new Vector3(Mathf.Cos(angle) * 1.05f, 1.95f, Mathf.Sin(angle) * 0.9f), new Vector3(0.65f, 1.85f, 0.7f), p.Mint);
                    }
                    break;
                case 3:
                    Branch(p, parent, Vector3.zero, new Vector3(0, 3.3f, 0), 0.10f, p.Birch);
                    for (int i = 0; i < 5; i++) Branch(p, parent, new Vector3(-0.08f, 0.45f + i * 0.43f, -0.095f),
                        new Vector3(0.08f, 0.49f + i * 0.43f, -0.095f), 0.018f);
                    Leaf(p, parent, new Vector3(-0.35f, 2.7f, 0), new Vector3(1.25f, 1.7f, 1.1f), p.Mint);
                    Leaf(p, parent, new Vector3(0.35f, 3.25f, 0), new Vector3(1.3f, 1.75f, 1.2f), p.Sage);
                    break;
                case 4:
                    Branch(p, parent, Vector3.zero, new Vector3(-0.95f, 2.4f, 0), 0.14f);
                    Branch(p, parent, new Vector3(-0.5f, 1.3f, 0), new Vector3(-1.65f, 2.1f, 0.1f), 0.08f);
                    Leaf(p, parent, new Vector3(-1.1f, 2.85f, 0), new Vector3(2.2f, 1.45f, 1.6f), p.Sage);
                    Leaf(p, parent, new Vector3(-1.8f, 2.4f, 0.1f), new Vector3(1.25f, 1.15f, 1.1f), p.Mint);
                    break;
                case 5:
                    Branch(p, parent, Vector3.zero, new Vector3(0, 1, 0), 0.18f);
                    for (int i = -1; i <= 1; i += 2)
                    {
                        Branch(p, parent, new Vector3(0, 0.8f, 0), new Vector3(i * 0.8f, 2.7f, 0), 0.12f);
                        Leaf(p, parent, new Vector3(i * 0.85f, 3, 0), new Vector3(1.6f, 1.8f, 1.5f), i < 0 ? p.Sage : p.Mint);
                    }
                    break;
                case 6:
                    Branch(p, parent, Vector3.zero, new Vector3(0, 1.9f, 0), 0.23f);
                    Leaf(p, parent, new Vector3(0, 2.8f, 0), new Vector3(3, 2.8f, 2.8f), p.Forest);
                    break;
                case 7:
                    Branch(p, parent, Vector3.zero, new Vector3(0, 1.9f, 0), 0.045f);
                    for (int i = 0; i < 4; i++)
                    {
                        float side = i % 2 == 0 ? -1 : 1;
                        var leaf = Leaf(p, parent, new Vector3(side * 0.27f, 0.65f + i * 0.31f, 0), new Vector3(0.75f, 0.28f, 0.4f), p.Mint);
                        leaf.transform.localRotation = Quaternion.Euler(0, i * 35, side * 22);
                    }
                    Leaf(p, parent, new Vector3(0, 1.92f, 0), new Vector3(0.45f, 0.8f, 0.5f), p.Sage);
                    break;
                case 8:
                    Branch(p, parent, Vector3.zero, new Vector3(0, 3, 0), 0.10f);
                    Leaf(p, parent, new Vector3(0, 2.2f, 0), new Vector3(0.95f, 3.3f, 1), p.Forest);
                    Leaf(p, parent, new Vector3(0, 3.5f, 0), new Vector3(0.6f, 1.5f, 0.65f), p.Sage);
                    break;
                case 9:
                    Branch(p, parent, Vector3.zero, new Vector3(0, 2.65f, 0), 0.14f);
                    Branch(p, parent, new Vector3(0, 1.9f, 0), new Vector3(-1, 2.7f, 0), 0.08f);
                    Branch(p, parent, new Vector3(0, 1.9f, 0), new Vector3(1, 2.7f, 0), 0.08f);
                    Leaf(p, parent, new Vector3(0, 2.9f, 0), new Vector3(3.5f, 0.8f, 2.7f), p.Sage);
                    Leaf(p, parent, new Vector3(-0.75f, 3.12f, 0.2f), new Vector3(1.7f, 0.65f, 1.7f), p.Mint);
                    break;
                case 10:
                    Branch(p, parent, Vector3.zero, new Vector3(0.35f, 2.8f, 0), 0.12f);
                    for (int i = 0; i < 6; i++)
                    {
                        float angle = i / 6f * Mathf.PI * 2;
                        var frond = Leaf(p, parent, new Vector3(0.35f + Mathf.Cos(angle) * 0.65f, 2.8f, Mathf.Sin(angle) * 0.65f),
                            new Vector3(1.8f, 0.22f, 0.6f), i % 2 == 0 ? p.Sage : p.Mint);
                        frond.transform.localRotation = Quaternion.Euler(0, -angle * Mathf.Rad2Deg, -10);
                    }
                    break;
                default:
                    Branch(p, parent, Vector3.zero, new Vector3(0, 2.25f, 0), 0.13f);
                    Branch(p, parent, new Vector3(0, 1.1f, 0), new Vector3(0.75f, 2.3f, 0), 0.075f);
                    Leaf(p, parent, new Vector3(-0.65f, 2.4f, 0), new Vector3(1.6f, 1.35f, 1.5f), p.Blossom);
                    Leaf(p, parent, new Vector3(0.65f, 2.55f, 0.1f), new Vector3(1.5f, 1.4f, 1.4f), p.Blossom);
                    Leaf(p, parent, new Vector3(0, 2.95f, -0.1f), new Vector3(1.4f, 1.25f, 1.3f), p.Mint);
                    break;
            }
            // A leaning trunk can extend slightly below its endpoint. Ground the whole piece precisely.
            OffsetChildren(root, Vector3.down * SkyArt.LocalBounds(root).min.y);
            return root;
        }

        static void Branch(Palette p, Transform parent, Vector3 from, Vector3 to, float radius, Material material = null)
        {
            var branch = SkyWorldPrefabUtility.Primitive("Trunk or branch", PrimitiveType.Cylinder, parent, (from + to) * 0.5f,
                new Vector3(radius * 2, Vector3.Distance(from, to) * 0.5f, radius * 2), material ? material : p.Bark);
            branch.transform.localRotation = Quaternion.FromToRotation(Vector3.up, to - from);
        }
        static GameObject Leaf(Palette p, Transform parent, Vector3 position, Vector3 size, Material material) =>
            Shape("Foliage", p.Foliage, parent, position, size, material);
        static GameObject Shape(string name, Mesh mesh, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            var item = SkyWorldPrefabUtility.Node(name, parent);
            item.transform.localPosition = position; item.transform.localScale = scale;
            item.AddComponent<MeshFilter>().sharedMesh = mesh;
            item.AddComponent<MeshRenderer>().sharedMaterial = material;
            return item;
        }
        static void OffsetChildren(GameObject root, Vector3 offset)
        {
            foreach (Transform child in root.transform) child.localPosition += offset;
        }

        static Mesh SavedMesh(string root, string name, bool cone)
        {
            string folder = root + "/Meshes", path = folder + "/" + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing) return existing;
            if (File.Exists(path)) throw new InvalidOperationException("Existing mesh was left untouched: " + path);
            SkyWorldPrefabUtility.EnsureFolder(folder);
            var vertices = new List<Vector3>();
            var indices = new List<int>();
            if (cone)
            {
                for (int i = 0; i < 8; i++)
                {
                    var a = Ring(i, 8, 0.5f, 0); var b = Ring(i + 1, 8, 0.5f, 0);
                    Triangle(vertices, indices, a, Vector3.up, b);
                    Triangle(vertices, indices, Vector3.zero, a, b);
                }
            }
            else
            {
                for (int ring = 0; ring < 4; ring++)
                    for (int i = 0; i < 8; i++)
                    {
                        var a = SpherePoint(ring, i); var b = SpherePoint(ring + 1, i);
                        var c = SpherePoint(ring + 1, i + 1); var d = SpherePoint(ring, i + 1);
                        if (ring != 3) Triangle(vertices, indices, a, c, b);
                        if (ring != 0) Triangle(vertices, indices, a, d, c);
                    }
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices); mesh.SetTriangles(indices, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }
        static Vector3 Ring(int index, int count, float radius, float y)
        {
            float angle = index / (float)count * Mathf.PI * 2;
            return new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius);
        }
        static Vector3 SpherePoint(int ring, int longitude)
        {
            float angle = ring / 4f * Mathf.PI;
            return Ring(longitude, 8, Mathf.Sin(angle) * 0.5f, Mathf.Cos(angle) * 0.5f);
        }
        static void Triangle(List<Vector3> vertices, List<int> indices, Vector3 a, Vector3 b, Vector3 c)
        {
            int offset = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c);
            indices.Add(offset); indices.Add(offset + 1); indices.Add(offset + 2);
        }
    }
}
