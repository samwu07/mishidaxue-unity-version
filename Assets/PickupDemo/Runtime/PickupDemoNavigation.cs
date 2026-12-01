using System.IO;
using UnityEngine.SceneManagement;

namespace Foraging.Pickup {
    public static class PickupDemoNavigation {
        static string entryScene;
        public static string MenuScene=>string.IsNullOrEmpty(entryScene)?Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(0)):entryScene;
        public static void Enter(){entryScene=SceneManager.GetActiveScene().name;SceneManager.LoadScene("PickupDemo",LoadSceneMode.Single);}
    }
}
