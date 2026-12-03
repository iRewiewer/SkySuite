using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Cloudreach.Editor
{
    public static class CloudreachVerification
    {
        public static void UpgradeCloudStream()
        {
            EditorSceneManager.OpenScene(CloudreachBuild.ScenePath);
            var game=Object.FindFirstObjectByType<CloudreachGame>();
            game.FlightIslandPrefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Cloudreach/Prefabs/Legacy/FloatingIsland.prefab");
            if(!game.FlightIslandPrefab)throw new System.InvalidOperationException("Floating island prefab is missing");
            if(!game.OverrideExercise){game.MaxActiveTargets=4;game.SpawnDelay=4;game.DriftSpeed=0.08f;}
            foreach(var transform in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include,FindObjectsSortMode.None))
                if(transform && transform.name.StartsWith("Distant cloud "))Object.DestroyImmediate(transform.gameObject);
            EditorSceneManager.MarkSceneDirty(game.gameObject.scene);
            EditorSceneManager.SaveScene(game.gameObject.scene);
            AssetDatabase.SaveAssets();
        }
        public static void RebuildAndInspect()
        {
            CloudreachBuild.CreateScene();
            CloudreachBuild.DiagnoseArt();
        }
        [MenuItem("Cloudreach/Legacy demo/Run desktop smoke test")]
        public static void RunSmoke()
        {
            if (!File.Exists(CloudreachBuild.ScenePath)) CloudreachBuild.CreateScene();
            else EditorSceneManager.OpenScene(CloudreachBuild.ScenePath);
            var game=Object.FindFirstObjectByType<CloudreachGame>();
            game.Input.ForceDesktop=true;
            SessionState.SetBool("CloudreachSmoke",true);
            EditorApplication.EnterPlaymode();
        }
    }
}
