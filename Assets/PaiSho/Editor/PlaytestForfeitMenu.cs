#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using PaiSho.Game;

namespace PaiSho.EditorTools
{
    /// <summary>Dev-only playtest helper for local gameplay smoke (editor only).</summary>
    public static class PlaytestForfeitMenu
    {
        [MenuItem("Pai Sho/Dev/Forfeit Current Match (Host)")]
        public static void ForfeitHost()
        {
            if (!Application.isPlaying || GameManager.Instance == null)
            {
                Debug.LogWarning("[Playtest] Enter Play Mode with an active match first.");
                return;
            }

            GameManager.Instance.ForfeitMatch(Player.Host);
        }
    }
}
#endif
