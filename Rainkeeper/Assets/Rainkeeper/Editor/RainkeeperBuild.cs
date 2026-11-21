using System;
using SkySuite.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rainkeeper.Editor
{
    public static class RainkeeperBuild
    {
        [MenuItem("Rainkeeper/Create or rebuild scene")]
        public static void CreateScene()
        {
            SkyProjectBuilder.CreateScene("Rainkeeper", typeof(RainkeeperGame));
            PrepareScene(true);
        }

        [MenuItem("Rainkeeper/Build Windows player")]
        public static void BuildWindows()
        {
            string path=SkyProjectBuilder.ScenePath("Rainkeeper");
            if(!System.IO.File.Exists(path))CreateScene();
            else if (SceneManager.GetActiveScene().path != path) EditorSceneManager.OpenScene(path);
            PrepareScene(false);
            SkyProjectBuilder.BuildWindows("Rainkeeper", typeof(RainkeeperGame));
        }

        static void PrepareScene(bool applyDefaultPresentation)
        {
            var game=UnityEngine.Object.FindFirstObjectByType<RainkeeperGame>();
            if(!game || !game.Input || !game.Input.Head)throw new InvalidOperationException("Rainkeeper rig is missing");
            // Validate without changing imported art or its existing import settings.
            foreach(var model in game.CloudModels ?? Array.Empty<GameObject>())
            {
                if(!model)continue;
                var importer=AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(model)) as ModelImporter;
                if(importer!=null && !importer.isReadable)
                    Debug.LogWarning("Rainkeeper cloud mesh is not Read/Write Enabled: " + AssetDatabase.GetAssetPath(model) +
                        ". Enable it in the model Inspector if runtime mesh selection needs it; building does not reimport your art.");
            }
            bool changed=false;
            if(!game.GardenIslandModel)
            {
                var island=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Cloudreach/Art/Models/GardenIsland.fbx");
                if(!island)throw new InvalidOperationException("Assign a garden island model to RainkeeperGame; the default GardenIsland model is missing");
                var serialized=new SerializedObject(game);
                serialized.FindProperty(nameof(RainkeeperGame.GardenIslandModel)).objectReferenceValue=island;
                serialized.ApplyModifiedPropertiesWithoutUndo();changed=true;
            }
            if(applyDefaultPresentation)
            {
                // Only explicit scene creation applies the starter presentation.
                game.Input.Head.clearFlags=CameraClearFlags.SolidColor;
                game.Input.Head.backgroundColor=new Color(0.43f,0.69f,0.78f,1);
                RenderSettings.fog=false;changed=true;
            }
            if(changed)
            {
                EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
                EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            }
        }
    }
}
