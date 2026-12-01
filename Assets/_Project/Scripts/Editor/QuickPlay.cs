using UnityEditor;
using UnityEditor.SceneManagement;

namespace Antjam.EditorTools
{
    /// <summary>Hangi sahnede olursan ol, oyunu ana menüden başlatır. Kısayol: Ctrl+Shift+P</summary>
    public static class QuickPlay
    {
        const string MenuScene = "Assets/_Project/Scenes/MainMenu.unity";

        [MenuItem("Antjam/Play From Main Menu %#p")]
        public static void PlayFromMenu()
        {
            if (EditorApplication.isPlaying) { EditorApplication.isPlaying = false; return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(MenuScene);
            EditorApplication.isPlaying = true;
        }
    }
}
