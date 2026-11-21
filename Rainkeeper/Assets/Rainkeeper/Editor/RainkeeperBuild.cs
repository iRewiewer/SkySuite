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
        [MenuItem("Rainkeeper/Create starter scene")]
        public static void CreateScene()
        {
            if (SkyProjectBuilder.CreateScene("Rainkeeper", typeof(RainkeeperGame))) PrepareScene(true);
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
            if(applyDefaultPresentation)
            {
                game.GardenLocations = new[]
                {
                    CreateGardenLocation(game, "Fern garden", new Vector3(-2.7f, -1.65f, 6.9f), 2.3f),
                    CreateGardenLocation(game, "Blossom garden", new Vector3(0.1f, -0.65f, 9.2f), 2.4f),
                    CreateGardenLocation(game, "Sunrise garden", new Vector3(3.05f, -1.12f, 7.55f), 2.27f)
                };
                game.Input.Head.clearFlags=CameraClearFlags.SolidColor;
                game.Input.Head.backgroundColor=new Color(0.43f,0.69f,0.78f,1);
                RenderSettings.fog=false;
                EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
                EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            }
        }

        static RainkeeperGame.GardenLocation CreateGardenLocation(RainkeeperGame game, string name, Vector3 headOffset, float cloudHeight)
        {
            var centre = new GameObject(name).transform;
            centre.SetParent(game.transform, false);
            centre.position = game.Input.Head.transform.position + headOffset;
            return new RainkeeperGame.GardenLocation { Centre = centre, CloudHeight = cloudHeight };
        }
    }
}
