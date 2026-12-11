using UnityEngine;
using PaiSho.Board;
using PaiSho.Pieces;
using PaiSho;

namespace PaiSho.Game
{
    /// <summary>Soft-resets match state without reloading the scene (keeps camera and room).</summary>
    public static class GameResetService
    {
        public static void ResetMatch()
        {
            if (BoardManager.Instance == null || GameManager.Instance == null)
                return;

            MatchSaveService.Instance?.ClearSnapshot();

            PieceFeedbackManager.Instance?.CancelAll();
            GameInputController.Instance?.ClearSelection();
            LegalMoveHighlighter.Instance?.Clear();
            GameUI.NotifyMatchReset();

            BoardManager.Instance.ClearAllPieces();
            BoatManager.Instance?.ClearAll();
            PotManager.Instance?.ClearCaptured();
            PotVisualManager.Instance?.ClearAll();
            EchoTileManager.Instance?.ResetForNewMatch();
            MomentumManager.Instance?.ResetForNewMatch();
            ScoringManager.Instance?.ResetForNewMatch();
            SeasonManager.Instance?.ResetForNewMatch();
            GameEndManager.Instance?.ResetForNewMatch();
            TileLifecycleManager.Instance?.ResetForNewMatch();
            GameManager.Instance.ResetForNewMatch();
            GameStateManager.Instance?.SetPhase(GamePhase.Spring);

            ReserveManager.Instance?.InitializeDefaultReserves();
            ReserveManager.Instance?.PrepareSpringTurn(GameManager.Instance.GetCurrentPlayer());
            MovementManager.Instance?.StartTurn();

            GameLogManager.Instance?.ClearEntries();
            AiPlanMemory.Clear();
            GameplayFeedback.Clear();
            GameplayVisualizer.Instance?.Refresh();
            GameManager.Instance.RefreshLiveScores();
            HandTrayController.Instance?.Refresh();
            ReframeAndFaceCurrentSeat();

            if (AiController.Instance != null)
                AiController.Instance.SetAiEnabled(GameSession.AiEnabled);

            DebugLogger.Log("--- New match ---");
            DebugLogger.Log("Harmonic Journey ready. Spring: random flower draws - place on your side.");
            if (!HeadlessActionExecutor.IsActive)
                AiController.Instance?.TryPlayTurn();
        }

        private static void ReframeAndFaceCurrentSeat()
        {
            var camera = Camera.main;
            var layout = Object.FindAnyObjectByType<BoardLayout>();
            if (camera == null || layout == null)
                return;

            var controller = camera.GetComponent<BoardCameraController>();
            if (controller == null)
                return;

            GameplayCameraFraming.ApplyTo(controller, camera, layout);
            Player seat = GameManager.Instance != null
                ? GameManager.Instance.GetCurrentPlayer()
                : Player.Host;
            controller.FacePlayerSeat(seat, animate: false);
        }
    }
}
