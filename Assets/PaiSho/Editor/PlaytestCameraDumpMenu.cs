#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using PaiSho;
using PaiSho.Board;
using PaiSho.Game;

namespace PaiSho.EditorTools
{
    public static class PlaytestCameraDumpMenu
    {
        [MenuItem("Pai Sho/Dev/Dump Camera Framing")]
        public static void Dump()
        {
            var scene = SceneManager.GetActiveScene();
            Debug.Log($"[Dev] scene={scene.path} name={scene.name} play={EditorApplication.isPlaying} rootCount={scene.rootCount}");
            foreach (var root in scene.GetRootGameObjects())
                Debug.Log($"[Dev] root={root.name} active={root.activeInHierarchy}");

            var cam = Camera.main;
            Debug.Log($"[Dev] cam={(cam != null ? cam.transform.position.ToString("F2") : "null")} " +
                      $"forward={(cam != null ? cam.transform.forward.ToString("F2") : "?")} " +
                      $"fov={(cam != null ? cam.fieldOfView : -1)} aspect={(cam != null ? cam.aspect : -1)} " +
                      $"screen={Screen.width}x{Screen.height}");

            var bm = Object.FindObjectsByType<BoardManager>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var titles = Object.FindObjectsByType<TitleMenu>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var boots = Object.FindObjectsByType<GameBootstrap>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Debug.Log($"[Dev] BoardManager count={bm.Length} TitleMenu count={titles.Length} GameBootstrap count={boots.Length} " +
                      $"BoardManager.Instance={(BoardManager.Instance != null)}");
        }

        [MenuItem("Pai Sho/Dev/Open GamePlay Scene")]
        public static void OpenGamePlay()
        {
            if (EditorApplication.isPlaying)
            {
                EditorApplication.isPlaying = false;
                EditorApplication.delayCall += () =>
                {
                    EditorSceneManager.OpenScene("Assets/Scenes/GamePlay.unity");
                    Debug.Log("[Dev] Opened GamePlay.unity (after exit play)");
                };
                return;
            }

            EditorSceneManager.OpenScene("Assets/Scenes/GamePlay.unity");
            Debug.Log("[Dev] Opened GamePlay.unity");
        }
    }
}
#endif
