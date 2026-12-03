using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace SkySuite.Editor
{
    /// <summary>Adds optional palette pieces without altering existing layouts or scene assets.</summary>
    public static class SkyWorldPrefabExpansion
    {
        public static string CurrentGame
        {
            get
            {
                string game = Path.GetFileName(Path.GetDirectoryName(Application.dataPath));
                if (!new[] { "Cloudreach", "Rainkeeper", "Skyward" }.Contains(game))
                    throw new InvalidOperationException("Open one of the three game projects.");
                return game;
            }
        }

        [MenuItem("SkySuite/World building/Create expanded prefab library")]
        public static void BuildLibrary() => BuildPalette();

        internal static List<GameObject> BuildPalette()
        {
            string game = CurrentGame;
            var pieces = new List<GameObject>();
            pieces.AddRange(SkyCloudTreePalette.Build(game));
            pieces.AddRange(SkyBirdPalette.Build(game));
            pieces.AddRange(SkyIslandTerrainPalette.Build(game));
            ValidateExpanded(game, pieces);
            SkyWorldPrefabUtility.CreateGallery(game, pieces, "Expanded Prefab Gallery");
            AssetDatabase.SaveAssets();
            SkyWorldPrefabUtility.ValidateLibrary(game);
            string scratch = Environment.GetEnvironmentVariable("SKYSUITE_SCRATCH");
            if (string.IsNullOrEmpty(scratch)) scratch = "Logs";
            Directory.CreateDirectory(scratch);
            File.WriteAllText(Path.Combine(scratch, game + "-expanded-prefabs.json"), JsonUtility.ToJson(new Evidence
            {
                Game = game, Count = pieces.Count,
                Prefabs = pieces.Select(AssetDatabase.GetAssetPath).OrderBy(path => path).ToArray(), Valid = true
            }, true));
            Debug.Log("SKYSUITE_EXPANDED_PREFABS_READY " + game + " / " + pieces.Count);
            return pieces;
        }

        static void ValidateExpanded(string game, List<GameObject> pieces)
        {
            if (pieces.Count != 51 || pieces.Distinct().Count() != 51)
                throw new InvalidOperationException("The expanded palette must contain 51 unique pieces.");
            foreach (var prefab in pieces)
            {
                if (prefab.transform.localScale != Vector3.one || prefab.transform.localRotation != Quaternion.identity)
                    throw new InvalidOperationException("Placement root must have unit scale and no rotation: " + prefab.name);
                Bounds bounds = SkyWorldPrefabUtility.PlacementBounds(prefab);
                if (bounds.size.sqrMagnitude <= 0 || float.IsNaN(bounds.size.sqrMagnitude))
                    throw new InvalidOperationException("Empty or invalid placement bounds: " + prefab.name);
                bool terrain = prefab.GetComponentInChildren<Terrain>(true);
                if (!terrain && prefab.GetComponentsInChildren<Collider>(true).Length != 0)
                    throw new InvalidOperationException("Decorative palette pieces must not block gameplay: " + prefab.name);
            }
            string root = SkyWorldPrefabUtility.Root(game) + "/";
            foreach (string category in new[] { "Clouds", "Trees", "Birds", "Islands", "Terrains" })
            {
                int expected = category == "Terrains" ? 3 : 12;
                if (pieces.Count(piece => AssetDatabase.GetAssetPath(piece).StartsWith(root + category + "/", StringComparison.Ordinal)) != expected)
                    throw new InvalidOperationException("Unexpected piece count in " + category);
            }
        }

        [MenuItem("SkySuite/World building/Open expanded prefab gallery")]
        public static void OpenGallery()
        {
            BuildLibrary();
            SkyWorldPrefabUtility.OpenGallery(CurrentGame, "Expanded Prefab Gallery");
        }

        [Serializable] class Evidence { public string Game; public int Count; public string[] Prefabs; public bool Valid; }
    }
}
