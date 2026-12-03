using System.Collections.Generic;
using SkySuite;
using SkySuite.Editor;
using UnityEditor;
using UnityEngine;

namespace Rainkeeper.Editor
{
    /// <summary>Missing-only, editable decoration assets. Gameplay gardens remain runtime-owned.</summary>
    public static class RainkeeperWorldPrefabs
    {
        const string Game = "Rainkeeper";
        static string Root => SkyWorldPrefabUtility.Root(Game);
        static string LayoutPath => Root + "/Layouts/Rainkeeper Environment.prefab";

        [MenuItem("Rainkeeper/World building/Create missing prefab library")]
        public static void BuildLibrary()
        {
            var palette = new List<GameObject>();
            GameObject Model(string category, string name, string source, float width, SkyPrefabPivot pivot)
            {
                var prefab = SkyWorldPrefabUtility.Save(Root + "/" + category + "/" + name + ".prefab",
                    () => SkyWorldPrefabUtility.ModelPiece(name, source, width, pivot));
                palette.Add(prefab); return prefab;
            }
            var gardenIsland = Model("Islands", "Bare garden island", "GardenIsland", 2.65f, SkyPrefabPivot.Top);
            Model("Islands", "Floating forest island", "FloatingIsland", 3.4f, SkyPrefabPivot.Centre);
            var trees = new GameObject[5]; var clouds = new GameObject[5];
            for (int i = 0; i < 5; i++)
            {
                string number = (i + 1).ToString("00");
                trees[i] = Model("Trees", "Tree " + number, "Tree" + number, 1, SkyPrefabPivot.Bottom);
                clouds[i] = Model("Clouds", "Cloud " + number, "Cloud" + number, 1.2f, SkyPrefabPivot.Centre);
            }
            var plant = Model("Plants", "Garden plant", "Plant01", 0.5f, SkyPrefabPivot.Bottom);
            string materialsPath = Root + "/Support/Materials";
            var soil = SkyWorldPrefabUtility.ColorMaterial(materialsPath, "Garden soil", new Color(0.37f, 0.29f, 0.20f));
            var seed = SkyWorldPrefabUtility.ColorMaterial(materialsPath, "Seed earth", new Color(0.40f, 0.31f, 0.22f));
            var soilPatch = SkyWorldPrefabUtility.Save(Root + "/Props/Soil patch.prefab", () =>
            {
                var item = SkyWorldPrefabUtility.Node("Soil patch");
                SkyWorldPrefabUtility.Primitive("Earth", PrimitiveType.Cylinder, item.transform,
                    new Vector3(0, 0.013f, 0), new Vector3(0.58f, 0.013f, 0.46f), soil);
                return item;
            });
            var seedMound = SkyWorldPrefabUtility.Save(Root + "/Props/Seed mound.prefab", () =>
            {
                var item = SkyWorldPrefabUtility.Node("Seed mound");
                SkyWorldPrefabUtility.Primitive("Earth mound", PrimitiveType.Sphere, item.transform,
                    new Vector3(0, 0.03f, 0), new Vector3(0.18f, 0.06f, 0.15f), seed);
                return item;
            });
            var decorativeGarden = SkyWorldPrefabUtility.Save(Root + "/Props/Decorative garden platform.prefab", () =>
            {
                var item = SkyWorldPrefabUtility.Node("Decorative garden platform / no watering target");
                SkyWorldPrefabUtility.Add(gardenIsland, item.transform, Vector3.zero);
                foreach (var position in new[] { new Vector3(-0.55f, 0, 0.1f), new Vector3(0, 0, -0.25f), new Vector3(0.55f, 0, 0.1f) })
                {
                    SkyWorldPrefabUtility.Add(soilPatch, item.transform, position);
                    SkyWorldPrefabUtility.Add(plant, item.transform, position + Vector3.up * 0.027f);
                }
                return item;
            });
            palette.AddRange(new[] { soilPatch, seedMound, decorativeGarden });
            var clusters = new GameObject[3];
            for (int i = 0; i < clusters.Length; i++)
            {
                int variant = i;
                clusters[i] = SkyWorldPrefabUtility.Save(Root + "/Assemblies/Scenic island cluster " + (i + 1) + ".prefab", () =>
                {
                    var item = SkyWorldPrefabUtility.Node("Scenic island cluster " + (variant + 1));
                    SkyWorldPrefabUtility.Add(gardenIsland, item.transform, Vector3.zero, Quaternion.identity, Vector3.one * (3.4f / 2.65f));
                    AddTree(trees[variant], item.transform, new Vector3(-0.58f, 0, 0.02f), 1.3f, variant * 37);
                    AddTree(trees[(variant + 2) % trees.Length], item.transform, new Vector3(0.61f, 0, 0.34f), 1.05f, 75 + variant * 23);
                    return item;
                });
                palette.Add(clusters[i]);
            }
            var home = SkyWorldPrefabUtility.Save(Root + "/Assemblies/Rainkeeper Home.prefab", () =>
            {
                var item = SkyWorldPrefabUtility.Node("Rainkeeper home / fixed footing");
                var platform = SkyWorldPrefabUtility.Node("Home island", item.transform).transform;
                platform.localPosition = new Vector3(0, -1.45f, -0.25f);
                SkyWorldPrefabUtility.Add(gardenIsland, platform, Vector3.zero, Quaternion.identity, Vector3.one * (5.6f / 2.65f));
                AddTree(trees[0], platform, new Vector3(-1.75f, 0, -0.65f), 1.85f, 0);
                AddTree(trees[2], platform, new Vector3(1.8f, 0, -0.75f), 1.65f, 74);
                AddTree(trees[4], platform, new Vector3(-0.5f, 0, -1.65f), 1.5f, 148);
                return item;
            });
            palette.Add(home);
            var cloudMaterials = new[]
            {
                SkyWorldPrefabUtility.ColorMaterial(materialsPath, "Distant cloud mist", new Color(0.77f, 0.86f, 0.89f)),
                SkyWorldPrefabUtility.ColorMaterial(materialsPath, "Middle cloud mist", new Color(0.85f, 0.91f, 0.93f)),
                SkyWorldPrefabUtility.ColorMaterial(materialsPath, "Lower cloud mist", new Color(0.89f, 0.94f, 0.94f))
            };
            var scenery = SkyWorldPrefabUtility.Save(Root + "/Assemblies/Rainkeeper Scenery.prefab", () =>
            {
                var item = SkyWorldPrefabUtility.Node("Rainkeeper background scenery");
                for (int i = 0; i < 8; i++)
                {
                    float side = i % 2 == 0 ? -1 : 1; int band = i / 2;
                    var position = new Vector3(side * (8.7f + band * 3.2f), -1.8f + band % 2 * 1.45f, 15 + band * 6);
                    var island = SkyWorldPrefabUtility.Add(clusters[i % clusters.Length], item.transform, position,
                        Quaternion.identity, Vector3.one * ((3.4f + band * 0.35f) / 3.4f));
                    var motion = island.GetComponent<RainkeeperSceneryMotion>() ?? island.AddComponent<RainkeeperSceneryMotion>();
                    motion.BobAmplitude = 0.045f + band * 0.016f; motion.SwayDegrees = 0.22f + band * 0.06f; motion.Phase = i * 1.12f;
                }
                AddCloudLayer(item.transform, clouds, cloudMaterials[0], 10, 36, 7.2f, 3.7f, 0.17f, 1, 0);
                AddCloudLayer(item.transform, clouds, cloudMaterials[1], 9, 23, 5.6f, 2.5f, 0.24f, -1, 1);
                AddCloudLayer(item.transform, clouds, cloudMaterials[2], 8, 13.5f, -4.2f, 1.5f, 0.34f, 1, 2);
                return item;
            });
            SkyWorldPrefabUtility.Save(LayoutPath, () =>
            {
                var item = SkyWorldPrefabUtility.CreateLayout(Game);
                var layout = item.GetComponent<SkyEnvironmentLayout>();
                SkyWorldPrefabUtility.Add(home, layout.Home, Vector3.zero);
                SkyWorldPrefabUtility.Add(scenery, layout.Scenery, Vector3.zero);
                return item;
            });
            SkyWorldPrefabUtility.CreateGallery(Game, palette);
            SkyWorldPrefabUtility.ValidateLibrary(Game);
        }

        static void AddTree(GameObject prefab, Transform parent, Vector3 position, float height, float yaw)
        {
            float factor = height / Mathf.Max(0.05f, SkyArt.LocalBounds(prefab).size.y);
            SkyWorldPrefabUtility.Add(prefab, parent, position, Quaternion.Euler(0, yaw, 0), Vector3.one * factor);
        }

        static void AddCloudLayer(Transform parent, GameObject[] clouds, Material material, int count, float depth,
            float height, float width, float speed, float direction, int layer)
        {
            float edge = depth * 1.75f;
            for (int i = 0; i < count; i++)
            {
                var position = new Vector3(Mathf.Lerp(-edge, edge, (i + 0.35f) / count),
                    height + Mathf.Sin(i * 2.17f + layer) * (layer == 2 ? 0.65f : 1.25f), depth + Mathf.Cos(i * 1.37f) * depth * 0.11f);
                float scale = width * (0.78f + i % 3 * 0.14f) / 1.2f;
                var cloud = SkyWorldPrefabUtility.Add(clouds[(i + layer * 3) % clouds.Length], parent, position, Quaternion.identity, Vector3.one * scale);
                foreach (var renderer in cloud.GetComponentsInChildren<Renderer>(true)) renderer.sharedMaterial = material;
                var motion = cloud.GetComponent<RainkeeperSceneryMotion>() ?? cloud.AddComponent<RainkeeperSceneryMotion>();
                motion.DriftVelocity = Vector3.right * speed * direction * (0.9f + i % 3 * 0.1f);
                motion.HorizontalWrapHalfWidth = edge; motion.BobFrequency = 0.14f;
                motion.BobAmplitude = layer == 2 ? 0.06f : 0.12f; motion.Phase = i * 1.47f + layer;
            }
        }

        [MenuItem("Rainkeeper/World building/Open prefab gallery")]
        public static void OpenGallery() { BuildLibrary(); SkyWorldPrefabUtility.OpenGallery(Game); }

        [MenuItem("Rainkeeper/World building/Add environment layout to current scene")]
        public static void AddLayoutToCurrentScene()
        {
            BuildLibrary();
            SkyWorldPrefabUtility.AddLayoutToCurrentScene(Game, AssetDatabase.LoadAssetAtPath<GameObject>(LayoutPath));
        }
    }
}
