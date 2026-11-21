using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using SkySuite.Editor;

namespace Skyward.Editor
{
    public static class SkywardBuild
    {
        [MenuItem("Skyward/Create starter scene")]
        public static void CreateScene()
        {
            if(SkyProjectBuilder.CreateScene("Skyward", typeof(SkywardGame)))PrepareScene(true);
        }

        [MenuItem("Skyward/Build Windows player")]
        public static void BuildWindows()
        {
            string path=SkyProjectBuilder.ScenePath("Skyward");
            if(!System.IO.File.Exists(path))CreateScene();
            else if(SceneManager.GetActiveScene().path!=path)EditorSceneManager.OpenScene(path);
            PrepareScene(false);
            SkyProjectBuilder.BuildWindows("Skyward", typeof(SkywardGame));
        }

        static void PrepareScene(bool defaultStyling)
        {
            var game=UnityEngine.Object.FindFirstObjectByType<SkywardGame>();
            if(!game || !game.Input || !game.Input.Head)throw new InvalidOperationException("Skyward rig is missing");
            bool changed=false;
            if(defaultStyling)
            {
                game.Input.Head.clearFlags=CameraClearFlags.SolidColor;
                game.Input.Head.backgroundColor=new Color(0.43f,0.69f,0.78f,1);
                RenderSettings.fog=false;
                changed=true;
            }
            var scene=SceneManager.GetActiveScene();
            if(changed)EditorSceneManager.MarkSceneDirty(scene);
            if(scene.isDirty)EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }
    }
}
