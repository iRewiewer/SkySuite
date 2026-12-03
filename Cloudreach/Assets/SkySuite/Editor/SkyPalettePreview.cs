using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace SkySuite.Editor
{
    /// <summary>Batch-only contact sheets for checking the saved palette assets.</summary>
    public static class SkyPalettePreview
    {
        public static void Render()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Run this preview check in a batch editor.");
            RenderLibrary(SkyWorldPrefabExpansion.CurrentGame, SkyWorldPrefabExpansion.BuildPalette(),
                new[] { "Clouds", "Trees", "Birds", "Islands", "Terrains" }, "palette-previews");
        }

        internal static void RenderLibrary(string game, IReadOnlyList<GameObject> pieces, string[] categories, string outputFolder)
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Run this preview check in a batch editor.");
            string output = Environment.GetEnvironmentVariable("SKYSUITE_SCRATCH") ?? "Logs";
            output = Path.Combine(output, outputFolder);
            Directory.CreateDirectory(output);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.7f, 0.74f, 0.76f);
            RenderSettings.fog = false;
            var light = new GameObject("Preview light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            light.transform.rotation = Quaternion.Euler(45, -35, 0);
            var camera = new GameObject("Preview camera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.87f, 0.92f, 0.93f);
            camera.orthographic = true;
            camera.aspect = 420f / 360;
            camera.allowHDR = false;
            var label = new GameObject("Asset name").AddComponent<TextMesh>();
            label.transform.SetParent(camera.transform, false);
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.GetComponent<MeshRenderer>().sharedMaterial = label.font.material;
            label.fontSize = 36;
            label.anchor = TextAnchor.LowerLeft;
            label.color = new Color(0.08f, 0.19f, 0.2f);
            try
            {
                foreach (string category in categories)
                    Sheet(game, pieces, category, output, camera, label);
            }
            finally
            {
                Object.DestroyImmediate(label.gameObject);
                Object.DestroyImmediate(camera.gameObject);
                Object.DestroyImmediate(light.gameObject);
            }
            Debug.Log("SKYSUITE_PALETTE_PREVIEWS_READY " + output);
        }

        static void Sheet(string game, IReadOnlyList<GameObject> pieces, string category, string output, Camera camera, TextMesh label)
        {
            string folder = SkyWorldPrefabUtility.Root(game) + "/" + category + "/";
            var assets = pieces.Where(piece => AssetDatabase.GetAssetPath(piece).StartsWith(folder, StringComparison.Ordinal))
                .OrderBy(AssetDatabase.GetAssetPath).ToArray();
            if (assets.Length == 0) throw new InvalidOperationException("No preview assets in " + folder);
            const int width = 420, height = 360;
            int columns = Math.Min(4, assets.Length), rows = Mathf.CeilToInt(assets.Length / (float)columns);
            var sheet = new Texture2D(width * columns, height * rows, TextureFormat.RGB24, false);
            sheet.SetPixels32(Enumerable.Repeat((Color32)camera.backgroundColor, sheet.width * sheet.height).ToArray());
            var tile = new Texture2D(width, height, TextureFormat.RGB24, false);
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var previousTarget = RenderTexture.active;
            camera.targetTexture = target;
            try
            {
                for (int index = 0; index < assets.Length; index++)
                {
                    var asset = assets[index];
                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset);
                    try
                    {
                        Bounds bounds = SkyWorldPrefabUtility.PlacementBounds(instance);
                        float extent = Mathf.Max(0.2f, bounds.size.magnitude);
                        camera.transform.position = bounds.center + new Vector3(1.5f, 1.2f, 1.8f).normalized * extent * 2;
                        camera.transform.LookAt(bounds.center);
                        float vertical = 0, horizontal = 0;
                        for (int corner = 0; corner < 8; corner++)
                        {
                            var offset = Vector3.Scale(bounds.extents, new Vector3((corner & 1) == 0 ? -1 : 1,
                                (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1));
                            var projected = camera.transform.InverseTransformDirection(offset);
                            vertical = Mathf.Max(vertical, Mathf.Abs(projected.y));
                            horizontal = Mathf.Max(horizontal, Mathf.Abs(projected.x));
                        }
                        camera.orthographicSize = Mathf.Max(0.1f, vertical, horizontal / camera.aspect) * 1.22f;
                        camera.nearClipPlane = 0.01f;
                        camera.farClipPlane = extent * 5 + 10;
                        label.text = Regex.Replace(asset.name, "(?<=[a-z])(?=[A-Z])", " ").Replace(" - ", "\n");
                        label.characterSize = camera.orthographicSize * 0.045f;
                        label.transform.localPosition = new Vector3(-camera.orthographicSize * camera.aspect * 0.93f,
                            -camera.orthographicSize * 0.92f, extent * 0.5f);
                        foreach (var terrain in instance.GetComponentsInChildren<Terrain>()) terrain.Flush();
                        camera.Render();
                        RenderTexture.active = target;
                        tile.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                        tile.Apply();
                        sheet.SetPixels(index % columns * width, (rows - 1 - index / columns) * height,
                            width, height, tile.GetPixels());
                    }
                    finally { Object.DestroyImmediate(instance); }
                }
                sheet.Apply();
                File.WriteAllBytes(Path.Combine(output, game + "-" + category + ".png"), sheet.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = previousTarget;
                target.Release();
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(tile);
                Object.DestroyImmediate(sheet);
            }
        }
    }
}
