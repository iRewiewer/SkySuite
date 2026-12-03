using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Random = System.Random;

namespace Cloudreach.Experience.Editor
{
    internal static class CloudreachDemoTerrain
    {
        const string MaterialsFolder = "Assets/Cloudreach/Art/Materials/";

        internal sealed class Surface
        {
            readonly Vector3[] rim;

            internal Surface(Transform root, Vector3[] rim)
            {
                Root = root;
                this.rim = rim;
            }

            public Transform Root { get; }

            // The grass is a fan of triangles meeting at local (0, 0, 0).
            // Reuse those same triangles to place foliage on the actual mesh.
            public bool TryGetHeight(float x, float z, out float y)
            {
                const float tolerance = 0.00001f;
                for (int i = 0; i < rim.Length; i++)
                {
                    Vector3 a = rim[i];
                    Vector3 b = rim[(i + 1) % rim.Length];
                    float area = a.x * b.z - a.z * b.x;
                    float weightA = (x * b.z - z * b.x) / area;
                    float weightB = (a.x * z - a.z * x) / area;
                    if (weightA >= -tolerance && weightB >= -tolerance &&
                        weightA + weightB <= 1 + tolerance)
                    {
                        y = weightA * a.y + weightB * b.y;
                        return true;
                    }
                }

                y = 0;
                return false;
            }
        }

        public static Surface Create(string name, Transform parent, Vector3 position, float radiusX,
            float radiusZ, float depth, Random random, string outputFolder, bool rockSpire = false)
        {
            if (radiusX <= 0 || radiusZ <= 0 || depth <= 0)
                throw new ArgumentException("Island radii and depth must be positive.");

            Vector3[] rim = CreateRim(radiusX, radiusZ, random);
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.localPosition = position;

            var tip = new Vector3(radiusX * Range(random, -0.34f, 0.34f), -depth,
                radiusZ * Range(random, -0.34f, 0.34f));
            var rock = CreateRock(rim, tip, random);
            if (rockSpire)
            {
                // Close the base before turning the tapered rock upside down.
                AddCap(rock, rim, _ => 0);
            }
            else
            {
                var grass = new Facets(2);
                AddCap(grass, rim, _ => random.NextDouble() < 0.26 ? 1 : 0);
                AddVisual(root, "Grass cap", grass.Save(outputFolder + "/" + name + " Grass.asset"),
                    LoadMaterial("CR_GrassSage"), LoadMaterial("CR_GrassLight"));
            }

            Transform slate = AddVisual(root, rockSpire ? "Slate spire" : "Slate body",
                rock.Save(outputFolder + "/" + name + " Rock.asset"),
                LoadMaterial("CR_RockWarmSlate"), LoadMaterial("CR_RockLight"), LoadMaterial("CR_RockShade"));
            if (rockSpire) slate.localRotation = Quaternion.Euler(180, 0, 0);
            return new Surface(root, rockSpire ? Array.Empty<Vector3>() : rim);
        }

        static Vector3[] CreateRim(float radiusX, float radiusZ, Random random)
        {
            const float circle = 2 * Mathf.PI;
            int count = random.Next(18, 23);
            float phase = Range(random, 0, circle);
            float shoulders = Range(random, 0, circle);
            float outline = Range(random, 0, circle);
            float rimDrop = Mathf.Min(0.48f, Mathf.Min(radiusX, radiusZ) * 0.04f);
            var rim = new Vector3[count];

            // Low-frequency waves offset and widen different parts of the shore.
            // Small per-vertex variations keep the facets from forming a regular ring.
            for (int i = 0; i < count; i++)
            {
                float angle = circle * (i + Range(random, -0.22f, 0.22f)) / count;
                float radius = 1 + 0.14f * Mathf.Sin(angle + phase) +
                    0.18f * Mathf.Sin(2 * angle + shoulders) + 0.12f * Mathf.Cos(3 * angle + outline) +
                    Range(random, -0.07f, 0.07f);
                rim[i] = new Vector3(radiusX * radius * Mathf.Cos(angle),
                    -rimDrop * Range(random, 0.55f, 1.12f), radiusZ * radius * Mathf.Sin(angle));
            }

            return rim;
        }

        static Facets CreateRock(Vector3[] rim, Vector3 tip, Random random)
        {
            var upper = new Vector3[rim.Length];
            var lower = new Vector3[rim.Length];
            var rock = new Facets(3);
            for (int i = 0; i < rim.Length; i++)
            {
                upper[i] = Vector3.Lerp(rim[i], tip, Range(random, 0.08f, 0.22f));
                upper[i].y = tip.y * Range(random, 0.25f, 0.38f);
                lower[i] = Vector3.Lerp(rim[i], tip, Range(random, 0.48f, 0.68f));
                lower[i].y = tip.y * Range(random, 0.63f, 0.82f);
            }

            for (int i = 0; i < rim.Length; i++)
            {
                int next = (i + 1) % rim.Length;
                rock.Add(0, rim[i], upper[next], upper[i]);
                rock.Add(i % 3 == 0 ? 1 : 0, rim[i], rim[next], upper[next]);
                rock.Add(i % 3 == 1 ? 1 : 0, upper[i], lower[next], lower[i]);
                rock.Add(i % 2 == 0 ? 2 : 0, upper[i], upper[next], lower[next]);
                rock.Add(i % 3 == 2 ? 0 : 2, lower[i], lower[next], tip);
            }

            return rock;
        }

        static void AddCap(Facets mesh, Vector3[] rim, Func<int, int> material)
        {
            for (int i = 0; i < rim.Length; i++)
                mesh.Add(material(i), Vector3.zero, rim[(i + 1) % rim.Length], rim[i]);
        }

        static float Range(Random random, float min, float max)
            => Mathf.Lerp(min, max, (float)random.NextDouble());

        static Material LoadMaterial(string name)
        {
            string path = MaterialsFolder + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material) throw new FileNotFoundException("Cloudreach island material is missing.", path);
            return material;
        }

        static Transform AddVisual(Transform parent, string name, Mesh mesh, params Material[] materials)
        {
            var visual = new GameObject(name);
            visual.transform.SetParent(parent, false);
            visual.AddComponent<MeshFilter>().sharedMesh = mesh;
            visual.AddComponent<MeshRenderer>().sharedMaterials = materials;
            return visual.transform;
        }

        sealed class Facets
        {
            readonly List<Vector3> vertices = new List<Vector3>();
            readonly List<int>[] indices;

            public Facets(int materialCount)
            {
                indices = new List<int>[materialCount];
                for (int i = 0; i < materialCount; i++) indices[i] = new List<int>();
            }

            public void Add(int material, Vector3 a, Vector3 b, Vector3 c)
            {
                int first = vertices.Count;
                // Separate vertices let each triangle keep its own surface normal.
                vertices.Add(a);
                vertices.Add(b);
                vertices.Add(c);
                indices[material].Add(first);
                indices[material].Add(first + 1);
                indices[material].Add(first + 2);
            }

            public Mesh Save(string path)
            {
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                bool update = mesh;
                if (!update && File.Exists(path))
                    throw new IOException("Cannot load existing generated mesh: " + path);

                if (update) mesh.Clear();
                else mesh = new Mesh { name = Path.GetFileNameWithoutExtension(path) };

                mesh.SetVertices(vertices);
                mesh.subMeshCount = indices.Length;
                for (int i = 0; i < indices.Length; i++) mesh.SetTriangles(indices[i], i);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                if (update) EditorUtility.SetDirty(mesh);
                else AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
        }
    }
}
