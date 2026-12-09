#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using PaiSho.Domain;
using PaiSho.Game;
using PaiSho.Pieces;

namespace PaiSho.EditorTools
{
    /// <summary>Editor playtest helper — place the current spring/hand tile on the first legal cell.</summary>
    public static class PlaytestSpringPlaceMenu
    {
        [MenuItem("Pai Sho/Dev/Place First Legal")]
        public static void PlaceFirstLegal()
        {
            if (!Application.isPlaying || GameManager.Instance == null || TileSelector.Instance == null)
            {
                Debug.LogWarning("[Dev] Place First Legal requires Play mode with a match.");
                return;
            }

            if (!TryResolveType(out Player player, out PieceType type))
                return;

            List<int> legal = PlacementValidator.Instance.GetLegalPlacements(player, type);
            if (legal.Count == 0)
            {
                Debug.LogWarning($"[Dev] No legal placements for {player} {type}.");
                return;
            }

            int coordinate = legal[0];
            // Skip place animation so EndTurn / pass-scrim land before the next Dev action.
            HeadlessActionExecutor.Begin();
            bool ok;
            try
            {
                ok = TileSelector.Instance.TryPlaceTile(player, type, coordinate);
            }
            finally
            {
                HeadlessActionExecutor.End();
            }

            Debug.Log($"[Dev] Place First Legal: {player} {type} @ {coordinate} ok={ok} (legal={legal.Count})");
        }

        [MenuItem("Pai Sho/Dev/Dump Legal Placements")]
        public static void DumpLegal()
        {
            if (!Application.isPlaying || GameManager.Instance == null)
            {
                Debug.LogWarning("[Dev] Dump Legal requires Play mode.");
                return;
            }

            if (!TryResolveType(out Player player, out PieceType type))
                return;

            List<int> legal = PlacementValidator.Instance.GetLegalPlacements(player, type);
            int lightOnly = 0, darkOnly = 0, other = 0;
            foreach (int c in legal)
            {
                GardenZone zone = GardenRules.Classify(c);
                if (zone == GardenZone.Light) lightOnly++;
                else if (zone == GardenZone.Dark) darkOnly++;
                else other++;
            }

            bool redFlower = PieceRules.IsRedFlower(type);
            bool whiteFlower = PieceRules.IsWhiteFlower(type);
            Debug.Log(
                $"[Dev] Legal for {player} {type} (red={redFlower} white={whiteFlower}): " +
                $"count={legal.Count} lightOnly={lightOnly} darkOnly={darkOnly} other={other}");
            if (redFlower && lightOnly > 0)
                Debug.LogWarning($"[Dev] BUG: red flower has {lightOnly} white-garden legal cells.");
            if (whiteFlower && darkOnly > 0)
                Debug.LogWarning($"[Dev] BUG: white flower has {darkOnly} red-garden legal cells.");
        }

        private static bool TryResolveType(out Player player, out PieceType type)
        {
            player = GameManager.Instance.GetCurrentPlayer();
            PieceType? resolved = null;
            if (GameStateManager.Instance != null && GameStateManager.Instance.IsSpringPhase())
                resolved = ReserveManager.Instance != null
                    ? ReserveManager.Instance.GetSpringDrawnFlower(player)
                    : null;
            if (resolved == null && GameInputController.Instance != null)
                resolved = GameInputController.Instance.SelectedHandType;

            if (resolved == null)
            {
                bool spring = GameStateManager.Instance != null && GameStateManager.Instance.IsSpringPhase();
                Debug.LogWarning(
                    $"[Dev] No spring/hand tile to place. player={player} spring={spring} " +
                    $"reserve={(ReserveManager.Instance != null)} " +
                    $"drawn={(ReserveManager.Instance != null ? ReserveManager.Instance.GetSpringDrawnFlower(player)?.ToString() : "n/a")}");
                type = default;
                return false;
            }

            type = resolved.Value;
            return true;
        }
    }
}
#endif
