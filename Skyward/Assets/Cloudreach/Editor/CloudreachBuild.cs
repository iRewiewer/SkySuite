using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Cloudreach.Editor
{
    /// <summary>Reproducible authoring entry points. BuildWindows preserves an existing authored scene.</summary>
    public static class CloudreachBuild
    {
        public const string ScenePath = "Assets/Cloudreach/Scenes/Cloudreach.unity";
        const string Root = "Assets/Cloudreach";
        const string Materials = Root + "/Art/Materials";
        const string Prefabs = Root + "/Prefabs";
        const string Profiles = Root + "/Profiles";
        static readonly Dictionary<string, Color> Palette = new Dictionary<string, Color>
        {
            {"CR_CloudWarmIvory", new Color(0.95f, 0.92f, 0.84f)},
            {"CR_BedIvory", new Color(0.88f, 0.85f, 0.73f)},
            {"CR_LinenMistBlue", new Color(0.57f, 0.76f, 0.79f)},
            {"CR_ChairSoftTeal", new Color(0.12f, 0.42f, 0.42f)},
            {"CR_PaleWood", new Color(0.69f, 0.50f, 0.31f)},
            {"CR_GrassSage", new Color(0.40f, 0.57f, 0.36f)},
            {"CR_GrassLight", new Color(0.54f, 0.67f, 0.43f)},
            {"CR_RockWarmSlate", new Color(0.35f, 0.42f, 0.43f)},
            {"CR_RockLight", new Color(0.47f, 0.51f, 0.48f)},
            {"CR_RockShade", new Color(0.26f, 0.32f, 0.34f)},
            {"CR_TreeSage", new Color(0.22f, 0.43f, 0.32f)},
            {"CR_TreeMint", new Color(0.40f, 0.60f, 0.41f)},
            {"CR_TreeTrunk", new Color(0.39f, 0.29f, 0.20f)}
        };
        static readonly Dictionary<string, Vector3> ModelDimensions = new Dictionary<string, Vector3>
        {
            { "CloudTarget", new Vector3(0.600f, 0.344f, 0.246f) },
            { "CloudBed", new Vector3(1.000f, 0.930f, 2.100f) },
            { "CloudChair", new Vector3(0.6412f, 0.981759f, 0.553608f) },
            { "FloatingIsland", new Vector3(7.555203f, 4.800f, 5.776995f) }
        };

        [MenuItem("Cloudreach/Create scene")]
        public static void CreateScene()
        {
            EnsureFolders();
            ConfigurePlayer();
            ConfigureLayers();
            CloudreachXRSetup.Configure();
            TMP_FontAsset font = EnsureTextResources();
            foreach (var entry in Palette) Material(entry.Key, entry.Value.gamma);
            EnsureRuntimeShaders();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var input = CloudreachXRSetup.CreateRig();
            input.Head.clearFlags = CameraClearFlags.Skybox;
            input.Head.backgroundColor = new Color(0.76f, 0.88f, 0.86f);
            input.Head.allowMSAA = true;
            input.SetDesktopPosture(CloudPosture.LyingDown);
            PrefabUtility.SaveAsPrefabAssetAndConnect(input.gameObject, Prefabs + "/CloudreachXR.prefab", InteractionMode.AutomatedAction);

            var target = CreateTargetPrefab();
            var bed = CreateArtPrefab("CloudBed", true);
            var chair = CreateArtPrefab("CloudChair", true);
            var island = CreateArtPrefab("FloatingIsland", false);
            var decoration = CreateArtPrefab("CloudTarget", false, "DistantCloud");
            var lying = new GameObject("01 / Lying down environment");
            var seated = new GameObject("02 / Seated environment");
            var standing = new GameObject("03 / Standing environment");
            var bedInstance = Instance(bed, lying.transform, Vector3.zero, Quaternion.identity, Vector3.one);
            // Align the authored pillow with the rig's horizontal origin, regardless of FBX axis conversion.
            Renderer pillow = bedInstance.GetComponentsInChildren<Renderer>().FirstOrDefault(r => r.name.Contains("Pillow"));
            Bounds bedBounds = BoundsOf(bedInstance);
            Vector3 pillowCenter = pillow ? pillow.bounds.center : bedBounds.center;
            bedInstance.transform.position = new Vector3(-pillowCenter.x, -bedBounds.min.y, -pillowCenter.z);
            Instance(chair, seated.transform, new Vector3(0f, 0f, 0f), Quaternion.identity, Vector3.one);
            var platform = Primitive("Standing position", PrimitiveType.Cylinder, standing.transform,
                new Vector3(0, 0.005f, 0), new Vector3(1.4f, 0.008f, 1.4f),
                Material("Standing Sage", new Color(0.64f, 0.78f, 0.73f)), true);
            platform.layer = 10;
            seated.SetActive(false);
            standing.SetActive(false);

            var landscape = new GameObject("The quiet sky / authored environment");
            CreateLandscape(landscape.transform, island, decoration);
            SetLighting();
            var hud = new GameObject("Session interface").AddComponent<CloudreachHUD>();
            hud.Font = font;
            var game = new GameObject("Cloudreach session").AddComponent<CloudreachGame>();
            game.Input = input;
            game.HUD = hud;
            game.TargetPrefab = target;
            game.FlightIslandPrefab = island;
            game.SpawnAnchor = new GameObject("Calibrated session frame").transform;
            game.LyingEnvironment = lying;
            game.SeatedEnvironment = seated;
            game.StandingEnvironment = standing;
            game.Posture = CloudPosture.LyingDown;
            game.Postures = CreatePostures();
            game.Difficulties = CreateDifficulties();
            game.DifficultyIndex = 0;
            game.Mode = SelectionMode.Both;
            game.SessionDuration = 180f;
            game.RecordPoses = true;
            game.PoseSamplingHz = 20f;
            game.AutoStart = false;
            game.ReportFolder = "";

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            ValidateScene(game);
            Debug.Log("CLOUDREACH_SCENE_CREATED " + ScenePath + " | default=LyingDown | target width=1m before gameplay scale | pose telemetry=20Hz");
        }

        [MenuItem("Cloudreach/Build Windows player")]
        public static void BuildWindows()
        {
            if (!File.Exists(ScenePath)) CreateScene();
            else ConfigurePlayer();
            EnsureRuntimeShaders();
            AssetDatabase.SaveAssets();
            CloudreachOpenXRValidation.ValidateWindows();
            Directory.CreateDirectory("Builds/Windows");
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = "Builds/Windows/Cloudreach.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            });
            Directory.CreateDirectory("Logs");
            var summary = new BuildSummaryData
            {
                Result = report.summary.result.ToString(),
                OutputPath = report.summary.outputPath,
                Errors = (uint)report.summary.totalErrors,
                Warnings = (uint)report.summary.totalWarnings,
                Bytes = report.summary.totalSize,
                DurationSeconds = report.summary.totalTime.TotalSeconds,
                UnityVersion = Application.unityVersion
            };
            File.WriteAllText("Logs/windows-build-summary.json", JsonUtility.ToJson(summary, true));
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Cloudreach Windows build failed: " + report.summary.result);
            File.WriteAllText("Builds/Windows/Play Desktop.cmd", "@echo off\r\nstart \"\" \"%~dp0Cloudreach.exe\" --desktop\r\n");
            Debug.Log("CLOUDREACH_WINDOWS_BUILD_SUCCEEDED " + Path.GetFullPath("Builds/Windows/Cloudreach.exe"));
        }

        static void EnsureFolders()
        {
            foreach (string path in new[] { Root + "/Scenes", Prefabs, Profiles, Materials, Root + "/Settings" })
                if (!AssetDatabase.IsValidFolder(path))
                    AssetDatabase.CreateFolder(Path.GetDirectoryName(path).Replace('\\', '/'), Path.GetFileName(path));
        }

        static void ConfigurePlayer()
        {
            PlayerSettings.companyName = "Cloudreach University";
            PlayerSettings.productName = "Cloudreach";
            PlayerSettings.bundleVersion = "0.2.0";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.defaultScreenWidth = 1440;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11 });
            QualitySettings.antiAliasing = 4;
            QualitySettings.vSyncCount = 0;
            QualitySettings.shadowDistance = 20f;
            QualitySettings.shadows = ShadowQuality.All;
            QualitySettings.shadowResolution = ShadowResolution.Medium;
            QualitySettings.pixelLightCount = 2;
            PlayerSettings playerSettings = Resources.FindObjectsOfTypeAll<PlayerSettings>().FirstOrDefault();
            if (!playerSettings)
                playerSettings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset").OfType<PlayerSettings>().FirstOrDefault();
            if (!playerSettings) throw new InvalidOperationException("Cannot locate project PlayerSettings for Input System configuration.");
            var serialized = new SerializedObject(playerSettings);
            var inputMode = serialized.FindProperty("activeInputHandler");
            if (inputMode == null) throw new InvalidOperationException("Unity's activeInputHandler setting was not found.");
            inputMode.intValue = 1;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        static void ConfigureLayers()
        {
            var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = settings.FindProperty("layers");
            layers.GetArrayElementAtIndex(8).stringValue = "Cloudreach UI";
            layers.GetArrayElementAtIndex(9).stringValue = "Cloudreach Targets";
            layers.GetArrayElementAtIndex(10).stringValue = "Cloudreach Environment";
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        static TMP_FontAsset EnsureTextResources()
        {
            var settings = Resources.Load<TMP_Settings>("TMP Settings");
            if (!settings || !TMP_Settings.defaultFontAsset)
            {
                string package = Directory.GetFiles("Library/PackageCache", "TMP Essential Resources.unitypackage", SearchOption.AllDirectories).FirstOrDefault();
                if (package == null) throw new FileNotFoundException("TMP Essential Resources package is missing from the installed UGUI package.");
                // ImportPackage queues work for a later editor update and is not synchronous with
                // -executeMethod/-quit. Unpack the installed resource package with its original GUIDs.
                ImportTMPResourcesSynchronously(package);
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            }
            settings = Resources.Load<TMP_Settings>("TMP Settings");
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            if (!settings || (!TMP_Settings.defaultFontAsset && !font))
                throw new InvalidOperationException("TMP Essential Resources import did not produce its default font.");
            if (!TMP_Settings.defaultFontAsset)
            {
                TMP_Settings.defaultFontAsset = font;
                EditorUtility.SetDirty(settings);
                AssetDatabase.SaveAssets();
            }
            return TMP_Settings.defaultFontAsset;
        }

        sealed class PackageAsset
        {
            public string Path;
            public byte[] Contents, Meta;
        }

        static void ImportTMPResourcesSynchronously(string packagePath)
        {
            var entries = new Dictionary<string, PackageAsset>();
            using (var file = File.OpenRead(packagePath))
            using (var gzip = new GZipStream(file, CompressionMode.Decompress))
            {
                var header = new byte[512];
                while (ReadBlock(gzip, header))
                {
                    if (header[0] == 0) break;
                    string name = Encoding.UTF8.GetString(header, 0, 100).TrimEnd('\0');
                    string sizeText = Encoding.ASCII.GetString(header, 124, 12).Trim('\0', ' ');
                    int size = checked((int)Convert.ToInt64(sizeText.Length == 0 ? "0" : sizeText, 8));
                    var payload = new byte[size];
                    if (size > 0 && !ReadBlock(gzip, payload)) throw new InvalidDataException("Truncated TMP resource package.");
                    int padding = (512 - (size % 512)) % 512;
                    if (padding > 0 && !ReadBlock(gzip, new byte[padding])) throw new InvalidDataException("Truncated TMP tar padding.");
                    if (name.StartsWith("./", StringComparison.Ordinal)) name = name.Substring(2);
                    string[] parts = name.Split('/');
                    if (parts.Length != 2 || parts[0].Length != 32) continue;
                    if (!entries.TryGetValue(parts[0], out PackageAsset entry))
                        entries[parts[0]] = entry = new PackageAsset();
                    if (parts[1] == "pathname") entry.Path = Encoding.UTF8.GetString(payload).Trim('\0', '\r', '\n');
                    else if (parts[1] == "asset") entry.Contents = payload;
                    else if (parts[1] == "asset.meta") entry.Meta = payload;
                }
            }
            string allowed = Path.GetFullPath("Assets/TextMesh Pro");
            int imported = 0;
            foreach (PackageAsset entry in entries.Values)
            {
                if (string.IsNullOrEmpty(entry.Path)) continue;
                string destination = Path.GetFullPath(entry.Path);
                if (!destination.Equals(allowed, StringComparison.OrdinalIgnoreCase) &&
                    !destination.StartsWith(allowed + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("TMP package attempted to write outside Assets/TextMesh Pro: " + entry.Path);
                bool folder = entry.Contents == null ||
                    (entry.Meta != null && Encoding.UTF8.GetString(entry.Meta).Contains("folderAsset: yes"));
                if (folder) Directory.CreateDirectory(destination);
                else
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(destination));
                    if (!File.Exists(destination)) { File.WriteAllBytes(destination, entry.Contents); imported++; }
                }
                if (entry.Meta != null && !File.Exists(destination + ".meta"))
                    File.WriteAllBytes(destination + ".meta", entry.Meta);
            }
            Debug.Log("CLOUDREACH_TMP_RESOURCES_IMPORTED " + imported + " files from installed UGUI package");
        }

        static bool ReadBlock(Stream stream, byte[] buffer)
        {
            int offset = 0;
            while (offset < buffer.Length)
            {
                int count = stream.Read(buffer, offset, buffer.Length - offset);
                if (count == 0) return offset == 0 ? false : throw new InvalidDataException("Truncated TMP resource archive.");
                offset += count;
            }
            return true;
        }

        static void EnsureRuntimeShaders()
        {
            var asset = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset").FirstOrDefault();
            if (!asset) throw new InvalidOperationException("GraphicsSettings asset was not found.");
            var settings = new SerializedObject(asset);
            var shaders = settings.FindProperty("m_AlwaysIncludedShaders");
            // Standard is referenced by the saved materials, retaining the variants this scene uses.
            // Sprites/Default is constructed only at runtime by the ray/dwell visualization.
            foreach (string name in new[] { "Sprites/Default", "UI/Default" })
            {
                Shader shader = Shader.Find(name);
                if (!shader) throw new InvalidOperationException("Required runtime shader is missing: " + name);
                bool found = false;
                for (int i = 0; i < shaders.arraySize; i++)
                    found |= shaders.GetArrayElementAtIndex(i).objectReferenceValue == shader;
                if (found) continue;
                int index = shaders.arraySize;
                shaders.InsertArrayElementAtIndex(index);
                shaders.GetArrayElementAtIndex(index).objectReferenceValue = shader;
            }
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        static Material Material(string name, Color color)
        {
            string path = Materials + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                Shader shader = Shader.Find("Standard");
                if (!shader) throw new InvalidOperationException("Built-in Standard shader was not found.");
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            material.color = color;
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Glossiness", 0.18f);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        static GameObject Model(string name, Transform parent)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Art/Models/" + name + ".fbx");
            if (!model) throw new FileNotFoundException("Required Blender FBX is missing: " + name);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            instance.transform.SetParent(parent, false);
            instance.transform.localPosition = Vector3.zero;
            // Preserve the imported root's axis correction. Blender is Z-up; Unity's FBX importer
            // carries the conversion on this transform when bakeAxisConversion is disabled.
            // Clearing that rotation stands the bed upright and rotates every visible cloud.
            Vector3 actual = BoundsOf(instance).size;
            if (ModelDimensions.TryGetValue(name, out Vector3 expected))
            {
                float uniformScale = expected.x / Mathf.Max(actual.x, 0.0001f);
                if (Mathf.Abs(uniformScale - 1f) > 0.001f)
                    instance.transform.localScale *= uniformScale;
                actual = BoundsOf(instance).size;
                if (Vector3.Distance(actual, expected) > Mathf.Max(0.004f, expected.magnitude * 0.003f))
                    throw new InvalidOperationException("Imported " + name + " has incorrect axis or meter dimensions: " + actual.ToString("F4") +
                        "; expected " + expected.ToString("F4") + ". Root rotation=" + instance.transform.localEulerAngles);
            }
            foreach (var collider in instance.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(collider);
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>())
            {
                var originals = renderer.sharedMaterials;
                for (int i = 0; i < originals.Length; i++)
                {
                    string materialName = originals[i] ? originals[i].name : "CR_CloudWarmIvory";
                    materialName = materialName.Replace(" (Instance)", "");
                    if (!Palette.TryGetValue(materialName, out Color color)) color = new Color(0.75f, 0.84f, 0.80f);
                    originals[i] = Material(materialName, color.gamma);
                }
                renderer.sharedMaterials = originals;
            }
            return instance;
        }

        [MenuItem("Cloudreach/Diagnose imported art")]
        public static void DiagnoseArt()
        {
            var data = new ArtDiagnostics();
            foreach (var item in ModelDimensions)
            {
                string path = Root + "/Art/Models/" + item.Key + ".fbx";
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                var source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
                Bounds bounds = BoundsOf(instance);
                var record = new ModelDiagnostic
                {
                    Name = item.Key,
                    ExpectedDimensions = item.Value,
                    ImportedDimensions = bounds.size,
                    ImportedCenter = bounds.center,
                    ImportedRotation = instance.transform.localEulerAngles,
                    ImportedScale = instance.transform.localScale,
                    FileScale = importer.fileScale,
                    GlobalScale = importer.globalScale,
                    UseFileScale = importer.useFileScale,
                    BakeAxisConversion = importer.bakeAxisConversion
                };
                Object.DestroyImmediate(instance);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "/" + item.Key + ".prefab");
                if (prefab)
                {
                    var prefabInstance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                    record.GeneratedPrefabDimensions = BoundsOf(prefabInstance).size;
                    var collider = prefabInstance.GetComponent<BoxCollider>();
                    if (collider) record.GeneratedColliderDimensions = collider.size;
                    Object.DestroyImmediate(prefabInstance);
                }
                data.Models.Add(record);
            }
            if (File.Exists(ScenePath))
            {
                var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var game = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<CloudreachGame>(true)).FirstOrDefault();
                if (game && game.Input && game.Input.Head)
                {
                    data.CameraPosition = game.Input.Head.transform.position;
                    data.CameraRotation = game.Input.Head.transform.eulerAngles;
                    foreach (var environment in new[] { game.LyingEnvironment, game.SeatedEnvironment, game.StandingEnvironment })
                    {
                        if (!environment) continue;
                        foreach (var collider in environment.GetComponentsInChildren<BoxCollider>(true))
                            data.EnvironmentColliders.Add(new ColliderDiagnostic
                            {
                                Name = collider.name,
                                Position = collider.transform.position,
                                Rotation = collider.transform.eulerAngles,
                                Center = collider.center,
                                Size = collider.size,
                                Scale = collider.transform.lossyScale
                            });
                    }
                }
            }
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/art-diagnostics.json", JsonUtility.ToJson(data, true));
            Debug.Log("CLOUDREACH_ART_DIAGNOSTICS " + Path.GetFullPath("Logs/art-diagnostics.json"));
        }

        [Serializable]
        sealed class ArtDiagnostics
        {
            public List<ModelDiagnostic> Models = new List<ModelDiagnostic>();
            public List<ColliderDiagnostic> EnvironmentColliders = new List<ColliderDiagnostic>();
            public Vector3 CameraPosition, CameraRotation;
        }

        [Serializable]
        sealed class ModelDiagnostic
        {
            public string Name;
            public Vector3 ExpectedDimensions, ImportedDimensions, ImportedCenter, ImportedRotation, ImportedScale;
            public Vector3 GeneratedPrefabDimensions, GeneratedColliderDimensions;
            public float FileScale, GlobalScale;
            public bool UseFileScale, BakeAxisConversion;
        }

        [Serializable]
        sealed class ColliderDiagnostic
        {
            public string Name;
            public Vector3 Position, Rotation, Center, Size, Scale;
        }

        static CloudTarget CreateTargetPrefab()
        {
            var root = new GameObject("Cloud target");
            root.layer = 9;
            var visual = Model("CloudTarget", root.transform);
            float width = BoundsOf(visual).size.x;
            if (width <= 0.0001f) throw new InvalidOperationException("Imported cloud has zero width.");
            visual.transform.localScale /= width;
            Bounds bounds = BoundsOf(visual);
            visual.transform.localPosition -= bounds.center;
            bounds = BoundsOf(visual);
            foreach (Transform child in root.GetComponentsInChildren<Transform>()) child.gameObject.layer = 9;
            var collider = root.AddComponent<BoxCollider>();
            collider.center = bounds.center;
            collider.size = bounds.size;
            root.AddComponent<CloudTarget>();
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, Prefabs + "/CloudTarget.prefab");
            Object.DestroyImmediate(root);
            return prefab.GetComponent<CloudTarget>();
        }

        static GameObject CreateArtPrefab(string modelName, bool collider, string prefabName = null)
        {
            prefabName = prefabName ?? modelName;
            var root = new GameObject(prefabName);
            Model(modelName, root.transform);
            if (collider)
            {
                Bounds bounds = BoundsOf(root);
                var box = root.AddComponent<BoxCollider>();
                box.center = bounds.center;
                box.size = bounds.size;
            }
            foreach (Transform child in root.GetComponentsInChildren<Transform>()) child.gameObject.layer = 10;
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, Prefabs + "/" + prefabName + ".prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        static Bounds BoundsOf(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) throw new InvalidOperationException(root.name + " contains no renderer.");
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            return bounds;
        }

        static GameObject Instance(GameObject prefab, Transform parent, Vector3 position, Quaternion rotation, Vector3 scale)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.transform.SetParent(parent, false);
            instance.transform.localPosition = position;
            instance.transform.localRotation = rotation;
            instance.transform.localScale = scale;
            return instance;
        }

        static GameObject Primitive(string name, PrimitiveType type, Transform parent, Vector3 position, Vector3 scale, Material material, bool collider)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            else if (type == PrimitiveType.Cylinder)
            {
                // Unity's default cylinder uses a CapsuleCollider. Its rounded ends enforce a
                // minimum height based on the scaled radius, turning a flat terrace into a giant
                // invisible sphere. A box follows the authored thin vertical mesh bounds exactly.
                Object.DestroyImmediate(go.GetComponent<Collider>());
                Bounds meshBounds = go.GetComponent<MeshFilter>().sharedMesh.bounds;
                var box = go.AddComponent<BoxCollider>();
                box.center = meshBounds.center;
                box.size = meshBounds.size;
            }
            go.layer = 10;
            return go;
        }

        static void CreateLandscape(Transform parent, GameObject island, GameObject cloud)
        {
            var deck = Material("Quiet Stone", new Color(0.88f, 0.92f, 0.88f));
            var rim = Material("Quiet Teal Edge", new Color(0.44f, 0.63f, 0.59f));
            Primitive("Circular terrace", PrimitiveType.Cylinder, parent, new Vector3(0,-0.10f,0), new Vector3(9.5f,0.10f,9.5f), deck, true);
            Primitive("Terrace soft edge", PrimitiveType.Cylinder, parent, new Vector3(0,-0.24f,0), new Vector3(9.65f,0.06f,9.65f), rim, false);
            Vector3[] islandPositions =
            {
                new Vector3(-13,-3,18), new Vector3(16,-5,23), new Vector3(-27,-5,-2),
                new Vector3(29,-7,-12), new Vector3(1,-9,38), new Vector3(-16,-9,-28)
            };
            for (int i = 0; i < islandPositions.Length; i++)
            {
                var item = Instance(island, parent, islandPositions[i], Quaternion.Euler(0, i * 47, 0), Vector3.one * (0.8f + (i % 3) * 0.18f));
                item.name = "Distant island " + (i + 1).ToString("00");
            }
        }

        static void SetLighting()
        {
            Shader shader = Shader.Find("Cloudreach/Quiet Sky");
            if (!shader) throw new InvalidOperationException("Authored Cloudreach sky shader was not imported.");
            string path = Materials + "/Quiet Sky.mat";
            var sky = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!sky) { sky = new Material(shader); AssetDatabase.CreateAsset(sky, path); }
            sky.SetColor("_Zenith", new Color(0.35f, 0.65f, 0.72f));
            sky.SetColor("_Horizon", new Color(0.86f, 0.93f, 0.89f));
            sky.SetColor("_Lower", new Color(0.77f, 0.85f, 0.82f));
            EditorUtility.SetDirty(sky);
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.67f, 0.80f, 0.85f);
            RenderSettings.ambientEquatorColor = new Color(0.71f, 0.78f, 0.72f);
            RenderSettings.ambientGroundColor = new Color(0.43f, 0.52f, 0.47f);
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.reflectionIntensity = 0.35f;
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.82f, 0.90f, 0.87f);
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 28f;
            RenderSettings.fogEndDistance = 80f;
            var sun = new GameObject("Warm morning light").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(43f, -32f, 0f);
            sun.color = new Color(1f, 0.95f, 0.83f);
            sun.intensity = 1.05f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.3f;
            RenderSettings.sun = sun;
        }

        static CloudreachPostureProfile[] CreatePostures()
        {
            var result = new CloudreachPostureProfile[3];
            for (int i = 0; i < result.Length; i++)
            {
                CloudPosture posture = (CloudPosture)i;
                string path = Profiles + "/Posture " + posture + ".asset";
                var profile = AssetDatabase.LoadAssetAtPath<CloudreachPostureProfile>(path);
                if (!profile) { profile = ScriptableObject.CreateInstance<CloudreachPostureProfile>(); AssetDatabase.CreateAsset(profile, path); }
                profile.ApplyPreset(posture);
                EditorUtility.SetDirty(profile);
                result[i] = profile;
            }
            return result;
        }

        static CloudreachDifficultyProfile[] CreateDifficulties()
        {
            string[] names = { "Easy", "Medium", "Hard" };
            var result = new CloudreachDifficultyProfile[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                string path = Profiles + "/Difficulty " + names[i] + ".asset";
                var profile = AssetDatabase.LoadAssetAtPath<CloudreachDifficultyProfile>(path);
                if (!profile) { profile = ScriptableObject.CreateInstance<CloudreachDifficultyProfile>(); AssetDatabase.CreateAsset(profile, path); }
                profile.ApplyPreset(names[i]);
                EditorUtility.SetDirty(profile);
                result[i] = profile;
            }
            return result;
        }

        static void ValidateScene(CloudreachGame game)
        {
            if (!game.Input || !game.Input.Head || !game.HUD || !game.HUD.Font || !game.TargetPrefab || !game.SpawnAnchor ||
                !game.LyingEnvironment || !game.SeatedEnvironment || !game.StandingEnvironment ||
                game.Postures.Length != 3 || game.Difficulties.Length != 3)
                throw new InvalidOperationException("Generated scene is missing a required reference.");
            var collider = game.TargetPrefab.GetComponent<BoxCollider>();
            if (!collider || Mathf.Abs(collider.size.x - 1f) > 0.001f || game.TargetPrefab.gameObject.layer != 9)
                throw new InvalidOperationException("Target prefab normalization or selection collider failed validation.");
            if (game.TargetPrefab.GetComponentsInChildren<Collider>().Length != 1)
                throw new InvalidOperationException("Cloud target must have exactly one authoritative selection collider.");
        }

        [Serializable]
        sealed class BuildSummaryData
        {
            public string Result, OutputPath, UnityVersion;
            public uint Errors, Warnings;
            public ulong Bytes;
            public double DurationSeconds;
        }
    }
}
