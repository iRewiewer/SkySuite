using System;
using System.IO;
using System.Linq;
using SkySuite.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace Cloudreach.Experience.Editor
{
    /// <summary>Builds an editable scene from one seed, before play begins.</summary>
    public sealed class CloudreachDemo : EditorWindow
    {
        const int DefaultSeed = 1977;
        const float ClearingRadius = 3.1f;
        const string Assets = "Assets/Cloudreach";
        const string Template = Assets + "/Scenes/Cloudreach.unity";

        [SerializeField] int seed = DefaultSeed;

        [MenuItem("Cloudreach/World building/Generate clearing demo")]
        static void OpenGenerator() => GetWindow<CloudreachDemo>("Clearing demo");

        void OnGUI()
        {
            seed = EditorGUILayout.IntField("Seed", seed);
            EditorGUILayout.LabelField("Scene", SceneName(seed));
            if (!GUILayout.Button("Generate or open")) return;
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(Generate(seed));
        }

        public static void Build() => Generate(DefaultSeed);

        static string SceneName(int seed) => seed == DefaultSeed ? "cd_demo" :
            "cd_demo_" + seed.ToString(System.Globalization.CultureInfo.InvariantCulture);

        static string Generate(int seed)
        {
            string name = SceneName(seed);
            string path = Assets + "/Scenes/" + name + ".unity";
            string output = Assets + "/Generated/" + name;
            if (File.Exists(path)) return path;
            if (Directory.Exists(output))
                throw new InvalidOperationException("This seed already has an asset folder: " + output);

            Scene previous = SceneManager.GetActiveScene();
            bool untitled = previous.IsValid() && string.IsNullOrEmpty(previous.path);
            if (untitled && previous.isDirty)
                throw new InvalidOperationException("Save the current scene before generating the clearing demo.");

            Scene scene = default;
            bool complete = false;
            try
            {
                if (!AssetDatabase.CopyAsset(Template, path))
                    throw new InvalidOperationException("Could not copy the Cloudreach scene.");
                scene = EditorSceneManager.OpenScene(path, untitled ? OpenSceneMode.Single : OpenSceneMode.Additive);
                SceneManager.SetActiveScene(scene);
                PrepareRig(scene);
                SkyWorldPrefabUtility.EnsureFolder(output);
                BuildEnvironment(output, seed);
                AssetDatabase.SaveAssets();
                if (!EditorSceneManager.SaveScene(scene))
                    throw new InvalidOperationException("Could not save " + path);
                complete = true;
                Debug.Log("CLOUDREACH_DEMO_READY " + path + " (seed " + seed + ")");
                return path;
            }
            finally
            {
                if (scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
                if (!complete)
                {
                    AssetDatabase.DeleteAsset(path);
                    AssetDatabase.DeleteAsset(output);
                }
            }
        }

        static void PrepareRig(Scene scene)
        {
            var roots = scene.GetRootGameObjects();
            var game = roots.Select(root => root.GetComponent<CloudreachExperience>()).FirstOrDefault(item => item);
            if (!game || !game.Input || !game.Input.Head || !game.Input.TrackingSpace)
                throw new InvalidOperationException("The Cloudreach template needs its experience and XR rig.");

            var rig = game.Input;
            var sun = roots.Select(root => root.GetComponent<Light>())
                .FirstOrDefault(light => light && light.type == LightType.Directional);
            foreach (var root in roots)
                if (root != game.gameObject && root != rig.gameObject && (!sun || root != sun.gameObject))
                    Object.DestroyImmediate(root);

            game.EnvironmentLayout = null;
            rig.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            rig.TrackingSpace.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            rig.SetDesktopPosture(game.DefaultPosture);

            var bed = rig.transform.Find("Cloud Bed");
            if (bed) Object.DestroyImmediate(bed.gameObject);
            var bedPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                SkyWorldPrefabUtility.Root("Cloudreach") + "/Seating/CloudBed.prefab");
            var placedBed = SkyWorldPrefabUtility.Add(bedPrefab, rig.transform, new Vector3(0, 0, 0.65f));
            placedBed.name = "Cloud Bed";

            if (!sun)
            {
                sun = new GameObject("Warm afternoon sun").AddComponent<Light>();
                sun.type = LightType.Directional;
            }
            sun.transform.rotation = Quaternion.Euler(47f, -38f, 0f);
            sun.color = new Color(1f, .94f, .83f);
            sun.intensity = 1.05f;
            sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = .008f;
            RenderSettings.fogColor = new Color(.67f, .80f, .83f);
        }

        static void BuildEnvironment(string output, int seed)
        {
            var random = new Random(seed);
            var environment = SkyWorldPrefabUtility.Node("Generated clearing (seed " + seed + ")").transform;
            var core = CloudreachDemoTerrain.Create("Clearing island", environment,
                new Vector3(0, -.51f, 0), 15f, 12f, 6f, random, output);
            var forest = Plant(core, new Vector2(15f, 12f), ClearingRadius, 44, 72, random, true);

            // Scatter smaller islands beyond the clearing's own forest.
            var islands = SkyWorldPrefabUtility.Node("Forest islands", environment).transform;
            for (int index = 0; index < 6; index++)
            {
                float angle = (index * 60f + Between(random, -12f, 12f)) * Mathf.Deg2Rad;
                float distance = Between(random, 27f, 39f);
                float height = index % 2 == 0 ? Between(random, -5f, 2f) : Between(random, 5f, 11f);
                var radius = new Vector2(Between(random, 4.2f, 6.8f), Between(random, 3.4f, 5.4f));
                var island = CloudreachDemoTerrain.Create("Forest island " + (index + 1), islands,
                    Around(angle, distance, height), radius.x, radius.y, Between(random, 3f, 5f), random, output);
                Plant(island, radius, 0f, random.Next(4, 8), random.Next(5, 11), random);
            }

            // Elevated tips show at the edge of the player's upward resting view.
            var peaks = SkyWorldPrefabUtility.Node("Distant peaks", environment).transform;
            for (int index = 0; index < 7; index++)
            {
                float angle = ((index - 3) * 17f + Between(random, -4f, 4f)) * Mathf.Deg2Rad;
                float distance = Between(random, 76f, 110f);
                float baseHeight = distance * Between(random, .17f, .25f);
                CloudreachDemoTerrain.Create("Peak " + (index + 1), peaks,
                    Around(angle, distance, baseHeight),
                    distance * Between(random, .14f, .22f), distance * Between(random, .11f, .17f),
                    distance * Between(random, .56f, .73f), random, output, rockSpire: true);
            }
            Debug.Log("CLOUDREACH_CLEARING seed=" + seed + " radius=" + ClearingRadius +
                " trees=" + forest.trees + " understory=" + forest.plants);
        }

        static (int trees, int plants) Plant(CloudreachDemoTerrain.Surface island, Vector2 radius,
            float clearing, int trees, int plants, Random random, bool frameView = false)
        {
            return CloudreachDemoForest.Plant(island.Root, radius, Vector2.zero, clearing, trees, plants,
                random, point => island.TryGetHeight(point.x, point.y, out float height) ? height : (float?)null,
                frameView);
        }

        static float Between(Random random, float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

        static Vector3 Around(float angle, float distance, float height) =>
            new Vector3(Mathf.Sin(angle) * distance, height, Mathf.Cos(angle) * distance);
    }
}
