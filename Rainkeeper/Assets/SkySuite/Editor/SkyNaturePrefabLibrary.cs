using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace SkySuite.Editor
{
    /// <summary>Optional nature models, created without changing existing prefabs or gameplay scenes.</summary>
    public static class SkyNaturePrefabLibrary
    {
        const string Gallery = "Nature Prefab Gallery";

        [MenuItem("SkySuite/World building/Create nature prefab library")]
        public static void BuildLibrary() => BuildPalette();

        static List<GameObject> BuildPalette()
        {
            string game = SkyWorldPrefabExpansion.CurrentGame;
            var pieces = new List<GameObject>();
            pieces.AddRange(SkyPlantDetailPalette.Build(game));
            pieces.AddRange(SkyRockDetailPalette.Build(game));
            pieces.AddRange(SkyWoodlandPropPalette.Build(game));
            Validate(game, pieces);
            SkyWorldPrefabUtility.CreateGallery(game, pieces, Gallery);
            AssetDatabase.SaveAssets();
            SkyWorldPrefabUtility.ValidateLibrary(game);
            string scratch = Environment.GetEnvironmentVariable("SKYSUITE_SCRATCH");
            if (string.IsNullOrEmpty(scratch)) scratch = "Logs";
            Directory.CreateDirectory(scratch);
            File.WriteAllText(Path.Combine(scratch, game + "-nature-prefabs.json"), JsonUtility.ToJson(new Evidence
            {
                Game = game, Count = pieces.Count, Valid = true,
                Prefabs = pieces.Select(AssetDatabase.GetAssetPath).OrderBy(path => path).ToArray()
            }, true));
            Debug.Log("SKYSUITE_NATURE_PREFABS_READY " + game + " / " + pieces.Count);
            return pieces;
        }

        static void Validate(string game, List<GameObject> pieces)
        {
            if (pieces.Count != 54 || pieces.Distinct().Count() != 54)
                throw new InvalidOperationException("Expected 54 unique nature pieces.");
            foreach (var prefab in pieces)
            {
                if (!prefab || !EditorUtility.IsPersistent(prefab))
                    throw new InvalidOperationException("Nature piece was not saved.");
                if (prefab.transform.localScale != Vector3.one || prefab.transform.localRotation != Quaternion.identity)
                    throw new InvalidOperationException("Placement root must have unit scale and identity rotation: " + prefab.name);
                Bounds bounds = SkyWorldPrefabUtility.PlacementBounds(prefab);
                if (bounds.size.sqrMagnitude <= 0 || float.IsNaN(bounds.size.sqrMagnitude) || float.IsInfinity(bounds.size.sqrMagnitude))
                    throw new InvalidOperationException("Empty or invalid bounds: " + prefab.name);
                if (Mathf.Abs(bounds.min.y) > 0.002f)
                    throw new InvalidOperationException("Nature piece must be grounded at local Y zero: " + prefab.name);
                if (prefab.GetComponentsInChildren<Collider>(true).Length != 0 ||
                    prefab.GetComponentsInChildren<MonoBehaviour>(true).Length != 0)
                    throw new InvalidOperationException("Nature models must remain decoration without attached scripts/colliders: " + prefab.name);
            }
            string root = SkyWorldPrefabUtility.Root(game) + "/";
            foreach (string category in new[] { "Plants", "Rocks", "Props" })
                if (pieces.Count(piece => AssetDatabase.GetAssetPath(piece).StartsWith(root + category + "/", StringComparison.Ordinal)) != 18)
                    throw new InvalidOperationException("Expected 18 pieces in " + category);
        }

        [MenuItem("SkySuite/World building/Open nature prefab gallery")]
        public static void OpenGallery()
        {
            BuildLibrary();
            SkyWorldPrefabUtility.OpenGallery(SkyWorldPrefabExpansion.CurrentGame, Gallery);
        }

        public static void RenderPreviews()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Run previews in a batch editor.");
            SkyPalettePreview.RenderLibrary(SkyWorldPrefabExpansion.CurrentGame, BuildPalette(),
                new[] { "Plants", "Rocks", "Props" }, "nature-previews");
        }

        [Serializable] sealed class Evidence { public string Game; public int Count; public bool Valid; public string[] Prefabs; }
    }
}
