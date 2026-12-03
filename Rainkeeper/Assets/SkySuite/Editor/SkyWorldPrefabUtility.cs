using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace SkySuite.Editor
{
    public enum SkyPrefabPivot { Centre, Bottom, Top }

    /// <summary>Missing-only prefab creation. Never regenerates source art or the playable scene.</summary>
    public static class SkyWorldPrefabUtility
    {
        internal const string ModelsFolder = "Assets/SkySuite/Art/Models";

        public static string Root(string game) => "Assets/" + game + "/Prefabs/WorldBuilding";
        public static void EnsureFolder(string path)
        {
            path = path.Replace('\\', '/').TrimEnd('/');
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        public static GameObject Save(string path, Func<GameObject> create)
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing) return existing;
            if (File.Exists(path)) throw new InvalidOperationException("Existing prefab could not be loaded; it was left untouched: " + path);
            EnsureFolder(Path.GetDirectoryName(path));
            GameObject root = null;
            try
            {
                root = create();
                if (!root) throw new InvalidOperationException("No prefab content for " + path);
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
                if (!prefab) throw new InvalidOperationException("Could not save " + path);
                return prefab;
            }
            finally { if (root) Object.DestroyImmediate(root); }
        }

        public static GameObject ModelPiece(string name, string sourceModel, float width, SkyPrefabPivot pivot = SkyPrefabPivot.Centre)
        {
            string path = ModelsFolder + "/" + sourceModel + ".fbx";
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!source) throw new InvalidOperationException("Missing source model: " + path);
            var root = new GameObject(name);
            try
            {
                var visual = (GameObject)PrefabUtility.InstantiatePrefab(source, root.transform);
                visual.name = "Visual";
                // Keep the imported axis conversion and bake metre normalization
                // into the visual child so the placement root stays at unit scale.
                Bounds bounds = SkyArt.LocalBounds(root);
                float factor = width / Mathf.Max(0.001f, bounds.size.x);
                visual.transform.localScale *= factor;
                bounds = SkyArt.LocalBounds(root);
                Vector3 offset = bounds.center;
                offset.y = pivot == SkyPrefabPivot.Bottom ? bounds.min.y : pivot == SkyPrefabPivot.Top ? bounds.max.y : bounds.center.y;
                visual.transform.localPosition -= offset;
                foreach (var collider in root.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(collider);
                return root;
            }
            catch { Object.DestroyImmediate(root); throw; }
        }

        public static GameObject Node(string name, Transform parent = null)
        {
            var node = new GameObject(name);
            if (parent) node.transform.SetParent(parent, false);
            return node;
        }

        public static GameObject Add(GameObject prefab, Transform parent, Vector3 position)
            => Add(prefab, parent, position, Quaternion.identity, Vector3.one);
        public static GameObject Add(GameObject prefab, Transform parent, Vector3 position, Quaternion rotation, Vector3 scale)
        {
            if (!prefab) throw new ArgumentNullException(nameof(prefab));
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.transform.localPosition = position;
            instance.transform.localRotation = rotation;
            instance.transform.localScale = scale;
            return instance;
        }

        public static Material ColorMaterial(string folder, string name, Color color)
        {
            EnsureFolder(folder);
            string path = folder + "/" + name + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing) return existing;
            if (File.Exists(path)) throw new InvalidOperationException("Existing material was left untouched: " + path);
            var material = new Material(Shader.Find("Standard")) { name = name, color = color, enableInstancing = true };
            material.SetFloat("_Glossiness", 0.12f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        public static GameObject Primitive(string name, PrimitiveType type, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            var item = GameObject.CreatePrimitive(type);
            item.name = name; item.transform.SetParent(parent, false);
            item.transform.localPosition = position; item.transform.localScale = scale;
            item.GetComponent<Renderer>().sharedMaterial = material;
            foreach (var collider in item.GetComponents<Collider>()) Object.DestroyImmediate(collider);
            return item;
        }

        public static GameObject CreateLayout(string game)
        {
            var root = new GameObject(game + " Environment");
            var layout = root.AddComponent<SkyEnvironmentLayout>();
            layout.Game = game;
            layout.Home = Node("Home", root.transform).transform;
            layout.Scenery = Node("Scenery", root.transform).transform;
            return root;
        }

        public static string CreateGallery(string game, IEnumerable<GameObject> pieces, string galleryName = "Prefab Gallery")
        {
            string path = GalleryPath(game, galleryName);
            if (File.Exists(path)) return path;
            EnsureFolder(Path.GetDirectoryName(path));
            var original = SceneManager.GetActiveScene();
            // Unity refuses additive creation beside an unsaved untitled scene.
            // A batch editor starts there; an interactive user's work is retained.
            bool untitled = original.IsValid() && string.IsNullOrEmpty(original.path);
            if (untitled && !Application.isBatchMode)
            {
                Debug.LogWarning("Prefabs are ready. Save the untitled scene, then build the library again to create its gallery.");
                return path;
            }
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, untitled ? NewSceneMode.Single : NewSceneMode.Additive);
            try
            {
                var light = new GameObject("Gallery light"); SceneManager.MoveGameObjectToScene(light, scene);
                light.AddComponent<Light>().type = LightType.Directional;
                light.transform.rotation = Quaternion.Euler(45, -35, 0);
                int column = 0;
                float x = 0, z = 0, rowDepth = 0;
                foreach (var prefab in pieces.Where(piece => piece).Distinct())
                {
                    // Complete layouts have their own working scene origin; the
                    // gallery is for individual pieces and assemblies only.
                    if (prefab.GetComponent<SkyEnvironmentLayout>()) continue;
                    var item = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                    item.name = prefab.name;
                    Bounds bounds = PlacementBounds(item);
                    item.transform.position = new Vector3(x - bounds.min.x, -bounds.min.y, z - bounds.min.z);
                    x += Mathf.Max(2, bounds.size.x) + 3;
                    rowDepth = Mathf.Max(rowDepth, bounds.size.z);
                    if (++column == 5) { column = 0; x = 0; z += Mathf.Max(2, rowDepth) + 5; rowDepth = 0; }
                }
                if (!EditorSceneManager.SaveScene(scene, path)) throw new InvalidOperationException("Could not save " + path);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
                if (original.IsValid() && original.isLoaded) SceneManager.SetActiveScene(original);
            }
            return path;
        }

        public static void OpenGallery(string game, string galleryName = "Prefab Gallery")
        {
            string path = GalleryPath(game, galleryName);
            if (!File.Exists(path)) throw new InvalidOperationException("Build the prefab library first.");
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(path);
        }
        static string GalleryPath(string game, string name) => "Assets/" + game + "/Scenes/Galleries/" + game + " " + name + ".unity";

        public static Bounds PlacementBounds(GameObject root)
        {
            bool first = root.GetComponentsInChildren<Renderer>(true).Length == 0;
            Bounds bounds = first ? new Bounds() : SkyArt.LocalBounds(root);
            foreach (var terrain in root.GetComponentsInChildren<Terrain>(true))
            {
                if (!terrain.terrainData) continue;
                var local = terrain.terrainData.bounds;
                for (int index = 0; index < 8; index++)
                {
                    var corner = local.center + Vector3.Scale(local.extents, new Vector3((index & 1) == 0 ? -1 : 1,
                        (index & 2) == 0 ? -1 : 1, (index & 4) == 0 ? -1 : 1));
                    var point = root.transform.InverseTransformPoint(terrain.transform.TransformPoint(corner));
                    if (first) { bounds = new Bounds(point, Vector3.zero); first = false; } else bounds.Encapsulate(point);
                }
            }
            return bounds;
        }

        public static void AddLayoutToCurrentScene(string game, GameObject prefab)
        {
            var scene = SceneManager.GetActiveScene();
            var games = Object.FindObjectsByType<SkyGameBase>(FindObjectsSortMode.None)
                .Where(item => item.gameObject.scene == scene && item.GameTitle == game).ToArray();
            if (games.Length != 1) throw new InvalidOperationException("Open the " + game + " playable scene first.");
            if (games[0].EnvironmentLayout)
            {
                Selection.activeObject = games[0].EnvironmentLayout;
                return;
            }
            var existing = Object.FindObjectsByType<SkyEnvironmentLayout>(FindObjectsSortMode.None)
                .Where(item => item.gameObject.scene == scene && item.Game == game).ToArray();
            if (existing.Length > 1) throw new InvalidOperationException("Assign one of the existing environment layouts on the game component.");
            var layout = existing.Length == 1 ? existing[0] : ((GameObject)PrefabUtility.InstantiatePrefab(prefab, scene)).GetComponent<SkyEnvironmentLayout>();
            if (existing.Length == 0) Undo.RegisterCreatedObjectUndo(layout.gameObject, "Add " + game + " environment");
            Undo.RecordObject(games[0], "Assign environment layout");
            games[0].EnvironmentLayout = layout;
            EditorUtility.SetDirty(games[0]); EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = layout.gameObject;
            if (SceneView.lastActiveSceneView) SceneView.lastActiveSceneView.FrameSelected();
        }

        public static void ValidateLibrary(string game)
        {
            string[] paths = Directory.GetFiles(Root(game), "*.prefab", SearchOption.AllDirectories)
                .Select(path => path.Replace('\\', '/')).OrderBy(path => path).ToArray();
            if (paths.Length == 0) throw new InvalidOperationException("No world prefabs were created for " + game);
            foreach (string path in paths)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!prefab) throw new InvalidOperationException("Invalid prefab: " + path);
                if (prefab.GetComponentsInChildren<MonoBehaviour>(true).Any(component => component == null))
                    throw new InvalidOperationException("Missing script in " + path);
                foreach (var filter in prefab.GetComponentsInChildren<MeshFilter>(true))
                    if (!filter.sharedMesh || !EditorUtility.IsPersistent(filter.sharedMesh)) throw new InvalidOperationException("Missing/unsaved mesh in " + path);
                foreach (var terrain in prefab.GetComponentsInChildren<Terrain>(true))
                {
                    if (!terrain.terrainData || !EditorUtility.IsPersistent(terrain.terrainData))
                        throw new InvalidOperationException("Missing/unsaved terrain data in " + path);
                    if (terrain.terrainData.terrainLayers.Length == 0 || terrain.terrainData.terrainLayers.Any(layer => !layer || !EditorUtility.IsPersistent(layer)))
                        throw new InvalidOperationException("Missing/unsaved terrain layer in " + path);
                    var collider = terrain.GetComponent<TerrainCollider>();
                    if (!collider || collider.terrainData != terrain.terrainData)
                        throw new InvalidOperationException("Terrain collider does not match its data in " + path);
                }
                foreach (var renderer in prefab.GetComponentsInChildren<Renderer>(true))
                    foreach (var material in renderer.sharedMaterials)
                        if (!material || !EditorUtility.IsPersistent(material)) throw new InvalidOperationException("Unsaved/missing material in " + path);
                if (prefab.GetComponentInChildren<SkyTarget>(true)) throw new InvalidOperationException("Scenery prefab contains a gameplay target: " + path);
            }
            string evidence = Environment.GetEnvironmentVariable("SKYSUITE_SCRATCH");
            if (string.IsNullOrEmpty(evidence)) evidence = "Logs";
            Directory.CreateDirectory(evidence);
            File.WriteAllText(Path.Combine(evidence, game + "-world-prefabs.json"),
                JsonUtility.ToJson(new LibraryEvidence { Game = game, Count = paths.Length, Prefabs = paths, Valid = true }, true));
            Debug.Log("SKYSUITE_WORLD_PREFABS_READY " + game + " / " + paths.Length);
        }
        [Serializable] class LibraryEvidence { public string Game; public int Count; public string[] Prefabs; public bool Valid; }
    }
}
