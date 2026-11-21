using SkySuite.Editor;
using UnityEditor;
namespace Cloudreach.Experience.Editor
{
    public static class CloudreachExperienceBuild
    {
        [MenuItem("Cloudreach/Persistent world/Create current scene")]
        public static void CreateScene()=>SkyProjectBuilder.CreateScene("Cloudreach",typeof(CloudreachExperience));
        [MenuItem("Cloudreach/Persistent world/Build Windows")]
        public static void BuildWindows()=>SkyProjectBuilder.BuildWindows("Cloudreach",typeof(CloudreachExperience));
    }
}
