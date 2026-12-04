using System;
using System.IO;
using System.Linq;
using Cloudreach;
using Cloudreach.Editor;
using SkySuite;
using TMPro;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace SkySuite.Editor
{
    public static class SkyProjectBuilder
    {
        public static bool CreateScene(string title,Type gameType)
        {
            string path=ScenePath(title);
            if(File.Exists(path))
            {
                Debug.Log("Open the existing scene at "+path+" to edit it.");
                return false;
            }
            Configure(title);
            CloudreachXRSetup.Configure();
            Directory.CreateDirectory("Assets/"+title+"/Scenes");
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var rig=CloudreachXRSetup.CreateRig();rig.name=title+" / OpenXR origin";
            var game=(SkyGameBase)new GameObject(title+" / persistent experience").AddComponent(gameType);
            game.Input=rig;
            rig.SetDesktopPosture(game.DefaultPosture);
            game.CloudModels=Enumerable.Range(1,5).Select(i=>Model("Cloud"+i.ToString("00"))).ToArray();
            game.BirdModel=Model("Bird");game.PlantModel=Model("Plant01");
            if(game.CloudModels.Any(model=>!model))throw new InvalidOperationException("Required cloud target model variant is missing");
            var bridge=game.gameObject.AddComponent<SkyOperatorBridge>();bridge.Game=game;
            Lighting();
            EditorSceneManager.SaveScene(scene,path);EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(path,true)};
            AssetDatabase.SaveAssets();
            Debug.Log("SKYSUITE_SCENE_CREATED "+path);
            return true;
        }
        public static void BuildWindows(string title,Type gameType)
        {
            Configure(title);
            if(!File.Exists(ScenePath(title)))CreateScene(title,gameType);
            CloudreachOpenXRValidation.ValidateWindows();
            bool sceneryBaseline = Environment.GetEnvironmentVariable("SKYSUITE_SCENERY_BASELINE") == "1";
            bool cleanBuild = sceneryBaseline || Environment.GetEnvironmentVariable("SKYSUITE_SCENERY_CLEAN") == "1";
            string folder = sceneryBaseline ? "Builds/SceneryBaseline" : "Builds/Windows";
            Directory.CreateDirectory(folder);
            BuildReport report;
            try
            {
                if (sceneryBaseline)
                {
                    QualitySettings.shadowDistance = 35f;
                    QualitySettings.shadowCascades = 4;
                }
                report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { ScenePath(title) },
                    locationPathName = folder + "/" + title + ".exe",
                    target = BuildTarget.StandaloneWindows64,
                    options = cleanBuild ? BuildOptions.CleanBuildCache : BuildOptions.None
                });
            }
            finally
            {
                ApplySceneryShadowDefaults();
            }
            string evidence=Environment.GetEnvironmentVariable("SKYSUITE_SCRATCH");
            if(string.IsNullOrEmpty(evidence))evidence=Path.Combine(Path.GetDirectoryName(Application.dataPath),"Logs");
            Directory.CreateDirectory(evidence);
            File.WriteAllText(Path.Combine(evidence,title+"-build.json"),JsonUtility.ToJson(new BuildEvidence{Game=title,Result=report.summary.result.ToString(),Errors=report.summary.totalErrors,Warnings=report.summary.totalWarnings,Bytes=report.summary.totalSize,Seconds=report.summary.totalTime.TotalSeconds},true));
            if(report.summary.result!=BuildResult.Succeeded)throw new Exception(title+" build failed");
            File.WriteAllText(folder+"/Play Desktop.cmd","@echo off\r\nstart \"\" \"%~dp0"+title+".exe\" --desktop\r\n");
            File.WriteAllText(folder+"/Play VR.cmd","@echo off\r\nstart \"\" \"%~dp0"+title+".exe\"\r\n");
            Debug.Log("SKYSUITE_BUILD_SUCCEEDED "+title);
        }
        public static string ScenePath(string title)=>"Assets/"+title+"/Scenes/"+title+".unity";
        static GameObject Model(string name)=>AssetDatabase.LoadAssetAtPath<GameObject>(SkyWorldPrefabUtility.ModelsFolder+"/"+name+".fbx");
        static void Configure(string title)
        {
            PlayerSettings.companyName="TRAVEE Prototypes";PlayerSettings.productName=title;PlayerSettings.bundleVersion="0.3.0";
            PlayerSettings.colorSpace=ColorSpace.Linear;PlayerSettings.defaultScreenWidth=1440;PlayerSettings.defaultScreenHeight=900;
            PlayerSettings.fullScreenMode=FullScreenMode.Windowed;PlayerSettings.resizableWindow=true;PlayerSettings.runInBackground=true;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone,ScriptingImplementation.Mono2x);
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64,false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64,new[]{GraphicsDeviceType.Direct3D11});
            QualitySettings.antiAliasing = 4;
            QualitySettings.vSyncCount = 0;
            ApplySceneryShadowDefaults();
            QualitySettings.pixelLightCount = 2;
            var settings=Resources.FindObjectsOfTypeAll<PlayerSettings>().FirstOrDefault();
            if(settings){var serialized=new SerializedObject(settings);var prop=serialized.FindProperty("activeInputHandler");if(prop!=null){prop.intValue=1;serialized.ApplyModifiedPropertiesWithoutUndo();}}
            var tagManager=new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers=tagManager.FindProperty("layers");layers.GetArrayElementAtIndex(8).stringValue="SkyMenu";layers.GetArrayElementAtIndex(9).stringValue="SkyTargets";tagManager.ApplyModifiedPropertiesWithoutUndo();
            // Runtime-created Standard, UI and reticle materials must survive player shader stripping.
            var graphics=new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0]);
            var shaders=graphics.FindProperty("m_AlwaysIncludedShaders");
            foreach(string name in new[]{"Standard","Sprites/Default","UI/Default","Cloudreach/Quiet Sky","TextMeshPro/Distance Field"})
            {
                var shader=Shader.Find(name);if(!shader)continue;
                bool exists=false;for(int i=0;i<shaders.arraySize;i++)if(shaders.GetArrayElementAtIndex(i).objectReferenceValue==shader)exists=true;
                if(!exists){shaders.InsertArrayElementAtIndex(shaders.arraySize);shaders.GetArrayElementAtIndex(shaders.arraySize-1).objectReferenceValue=shader;}
            }
            graphics.ApplyModifiedPropertiesWithoutUndo();
            var font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            if(TMP_Settings.defaultFontAsset==null && !font)throw new Exception("TMP font resources are missing");
        }
        static void ApplySceneryShadowDefaults()
        {
            QualitySettings.shadowDistance = 20f;
            QualitySettings.shadowCascades = 2;
        }

        static void Lighting()
        {
            var sun=new GameObject("Warm afternoon sun").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=0.85f;sun.color=new Color(1,0.94f,0.82f);sun.transform.rotation=Quaternion.Euler(45,-25,0);sun.shadows=LightShadows.Soft;
            RenderSettings.ambientMode=AmbientMode.Trilight;RenderSettings.ambientSkyColor=new Color(0.78f,0.88f,0.89f);RenderSettings.ambientEquatorColor=new Color(0.76f,0.84f,0.76f);RenderSettings.ambientGroundColor=new Color(0.46f,0.54f,0.49f);
            var shader=Shader.Find("Cloudreach/Quiet Sky");
            if(shader)
            {
                Directory.CreateDirectory("Assets/SkySuite/Art/Materials");var sky=new Material(shader);
                sky.SetColor("_Zenith",new Color(0.38f,0.65f,0.73f));sky.SetColor("_Horizon",new Color(0.87f,0.92f,0.86f));sky.SetColor("_Lower",new Color(0.69f,0.79f,0.77f));
                const string path="Assets/SkySuite/Art/Materials/Sky.mat";
                var existing=AssetDatabase.LoadAssetAtPath<Material>(path);
                if(existing){EditorUtility.CopySerialized(sky,existing);UnityEngine.Object.DestroyImmediate(sky);sky=existing;}else AssetDatabase.CreateAsset(sky,path);
                RenderSettings.skybox=sky;
            }
        }
        [Serializable]class BuildEvidence{public string Game,Result;public int Errors,Warnings;public ulong Bytes;public double Seconds;}
    }
}
