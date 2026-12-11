using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using PaiSho.Board;
using PaiSho.Domain;
using PaiSho.Pieces;

namespace PaiSho.Game
{
    /// <summary>
    /// Local-only match snapshot: survives OS background kill via pause/focus hooks.
    /// Uses Application.persistentDataPath JSON — no cloud sync.
    /// </summary>
    public class MatchSaveService : MonoBehaviour
    {
        public static MatchSaveService Instance { get; private set; }

        private const string FileName = "harmonic_journey_match.json";
        private const string PrefsKey = "harmonic_journey_match_present";

        private bool _suppressSave;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus)
                TrySaveInProgressMatch();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
                TrySaveInProgressMatch();
        }

        private void OnApplicationQuit()
        {
            TrySaveInProgressMatch();
        }

        public static string SnapshotPath =>
            Path.Combine(Application.persistentDataPath, FileName);

        public static bool HasValidSnapshotOnDisk()
        {
            if (!File.Exists(SnapshotPath))
                return false;

            try
            {
                string json = File.ReadAllText(SnapshotPath);
                return LocalMatchSnapshotCodec.TryDeserialize(json, out _, out _);
            }
            catch
            {
                return false;
            }
        }

        public static bool TryLoadFromDisk(out LocalMatchSnapshot snapshot)
        {
            snapshot = null;
            if (!File.Exists(SnapshotPath))
                return false;

            try
            {
                string json = File.ReadAllText(SnapshotPath);
                return LocalMatchSnapshotCodec.TryDeserialize(json, out snapshot, out _);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[MatchSave] Failed to read snapshot: {ex.Message}");
                return false;
            }
        }

        public void ClearSnapshot()
        {
            try
            {
                if (File.Exists(SnapshotPath))
                    File.Delete(SnapshotPath);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[MatchSave] Failed to clear snapshot file: {ex.Message}");
            }

            PlayerPrefs.DeleteKey(PrefsKey);
            PlayerPrefs.Save();
        }

        public void TrySaveInProgressMatch()
        {
            if (_suppressSave || HeadlessActionExecutor.IsActive)
                return;

            if (!GameSession.MatchStarted)
                return;

            if (GameStateManager.Instance == null || GameStateManager.Instance.IsEndPhase())
            {
                ClearSnapshot();
                return;
            }

            if (GameManager.Instance == null || BoardManager.Instance == null || ReserveManager.Instance == null)
                return;

            try
            {
                LocalMatchSnapshot snapshot = CaptureSnapshot();
                if (!LocalMatchSnapshotCodec.TryValidate(snapshot, out string error))
                {
                    Debug.LogWarning($"[MatchSave] Skip save — invalid capture ({error}).");
                    return;
                }

                string json = LocalMatchSnapshotCodec.Serialize(snapshot);
                File.WriteAllText(SnapshotPath, json);
                PlayerPrefs.SetInt(PrefsKey, 1);
                PlayerPrefs.Save();
                DebugLogger.Log("[MatchSave] Snapshot written.");
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[MatchSave] Save failed: {ex.Message}");
            }
        }

        public bool TryResumeFromDisk()
        {
            if (!TryLoadFromDisk(out LocalMatchSnapshot snapshot))
                return false;

            return TryApplySnapshot(snapshot);
        }

        public bool TryApplySnapshot(LocalMatchSnapshot snapshot)
        {
            string error = "null snapshot";
            if (snapshot == null ||
                !LocalMatchSnapshotCodec.TryValidate(snapshot, out error))
            {
                Debug.LogWarning($"[MatchSave] Resume rejected ({error}).");
                ClearSnapshot();
                return false;
            }

            if (BoardManager.Instance == null || GameManager.Instance == null || ReserveManager.Instance == null)
                return false;

            _suppressSave = true;
            try
            {
                PieceFeedbackManager.Instance?.CancelAll();
                GameInputController.Instance?.ClearSelection();
                LegalMoveHighlighter.Instance?.Clear();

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
                GameLogManager.Instance?.ClearEntries();
                AiPlanMemory.Clear();
                GameplayFeedback.Clear();

                MatchRules.HouseExtrasEnabled = snapshot.HouseExtrasEnabled;
                GameSession.AiEnabled = snapshot.AiEnabled;

                GamePhase phase = snapshot.Phase switch
                {
                    MatchPhase.Play => GamePhase.Play,
                    MatchPhase.End => GamePhase.End,
                    _ => GamePhase.Spring
                };
                GameStateManager.Instance?.SetPhase(phase);

                SeasonManager.Instance?.RestoreState(snapshot.SeasonIndex, snapshot.SeasonTurnCounter);
                GameManager.Instance.RestoreState(
                    currentPlayerIndex: snapshot.CurrentSeat == Seat.Opponent ? 1 : 0,
                    turnNumber: snapshot.TurnNumber,
                    turnComplete: snapshot.TurnComplete,
                    pendingBonusMove: snapshot.PendingBonusMove,
                    springPlacements: snapshot.SpringPlacements,
                    playTurnsCompleted: snapshot.PlayTurnsCompleted);

                ReserveManager.Instance.RestoreState(
                    ToPlayerSide(snapshot.Host),
                    ToPlayerSide(snapshot.Opponent));

                RestoreBoard(snapshot.Board);
                RestoreCaptures(snapshot.Captures);
                RestoreBoatCargo(snapshot.BoatCargo);

                MovementManager.Instance?.RestoreTurnState(
                    snapshot.MovedCoordsThisTurn,
                    snapshot.HostPlacedThisTurn,
                    snapshot.OpponentPlacedThisTurn);

                BoardManager.Instance.RefreshAllHarmony();
                KnotweedManager.Instance?.ProcessDrainEffects();
                GameplayVisualizer.Instance?.Refresh();
                PotVisualManager.Instance?.RebuildVisualsFromCaptures();
                HandTrayController.Instance?.Refresh();
                GameManager.Instance.RefreshLiveScores();
                GameInputController.Instance?.SyncSelectionToPhase();

                if (AiController.Instance != null)
                    AiController.Instance.SetAiEnabled(snapshot.AiEnabled);

                GameSession.MarkMatchStarted();
                DebugLogger.Log(
                    $"[MatchSave] Resumed {snapshot.Phase} turn {snapshot.TurnNumber} " +
                    $"({snapshot.CurrentSeat}, ai={snapshot.AiEnabled}).");

                AiController.Instance?.TryPlayTurn();
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[MatchSave] Apply failed: {ex}");
                ClearSnapshot();
                return false;
            }
            finally
            {
                _suppressSave = false;
            }
        }

        public LocalMatchSnapshot CaptureSnapshot()
        {
            var snapshot = new LocalMatchSnapshot
            {
                SchemaVersion = LocalMatchSnapshot.CurrentSchemaVersion,
                AiEnabled = GameSession.AiEnabled,
                HouseExtrasEnabled = MatchRules.HouseExtrasEnabled,
                Phase = ToMatchPhase(GameStateManager.Instance.GetCurrentPhase()),
                CurrentSeat = GameManager.Instance.GetCurrentPlayer() == Player.Opponent
                    ? Seat.Opponent
                    : Seat.Host,
                TurnNumber = GameManager.Instance.GetTurnNumber(),
                TurnComplete = GameManager.Instance.IsTurnComplete,
                PendingBonusMove = GameManager.Instance.PendingBonusMove,
                SpringPlacements = GameManager.Instance.SpringPlacements,
                PlayTurnsCompleted = GameManager.Instance.PlayTurnsCompleted,
                SeasonIndex = SeasonManager.Instance != null
                    ? (int)SeasonManager.Instance.GetCurrentSeason()
                    : 0,
                SeasonTurnCounter = SeasonManager.Instance?.SeasonTurnCounter ?? 0,
                HostPlacedThisTurn = MovementManager.Instance != null &&
                                     MovementManager.Instance.PlacedThisTurn(Player.Host),
                OpponentPlacedThisTurn = MovementManager.Instance != null &&
                                         MovementManager.Instance.PlacedThisTurn(Player.Opponent),
                Host = CaptureSide(Player.Host),
                Opponent = CaptureSide(Player.Opponent),
                Board = CaptureBoard(),
                Captures = CapturePots(),
                MovedCoordsThisTurn = CaptureMovedCoords(),
                BoatCargo = CaptureBoatCargo()
            };
            return snapshot;
        }

        private static MatchPhase ToMatchPhase(GamePhase phase) =>
            phase switch
            {
                GamePhase.Play => MatchPhase.Play,
                GamePhase.End => MatchPhase.End,
                _ => MatchPhase.Spring
            };

        private static LocalMatchSideState CaptureSide(Player player)
        {
            var side = new LocalMatchSideState
            {
                Reserve = ToArray(ReserveManager.Instance.GetReserve(player)),
                Hand = ToArray(ReserveManager.Instance.GetHand(player)),
                OnHold = ToArray(ReserveManager.Instance.GetOnHold(player)),
                SpringDraw = ReserveManager.Instance.GetSpringDrawnFlower(player),
                PlayTurns = ReserveManager.Instance.GetPlayTurns(player)
            };
            return side;
        }

        private static LocalMatchBoardPiece[] CaptureBoard()
        {
            List<Piece> pieces = BoardManager.Instance.GetAllPieces();
            var board = new LocalMatchBoardPiece[pieces.Count];
            for (int i = 0; i < pieces.Count; i++)
            {
                Piece piece = pieces[i];
                board[i] = new LocalMatchBoardPiece
                {
                    Seat = piece.Owner == Player.Opponent ? Seat.Opponent : Seat.Host,
                    Type = piece.Type,
                    Coord = piece.BoardCoordinate,
                    HasMovedSincePlaced = piece.HasMovedSincePlaced,
                    HasMovedThisTurn = piece.HasMovedThisTurn,
                    IsNewThisTurn = piece.IsNewThisTurn,
                    TurnsSinceMoved = piece.TurnsSinceMoved,
                    TurnsSinceHarmonized = piece.TurnsSinceHarmonized,
                    WiltLevel = piece.WiltLevel,
                    IsGhost = piece.IsGhost,
                    FreezeWiltNextTurn = piece.FreezeWiltNextTurn,
                    BoardYawDegrees = piece.BoardYawDegrees
                };
            }

            return board;
        }

        private static LocalMatchCapture[] CapturePots()
        {
            if (PotManager.Instance == null)
                return Array.Empty<LocalMatchCapture>();

            List<PotManager.CapturedPieceInfo> captured = PotManager.Instance.GetAllCapturedPieces();
            var list = new LocalMatchCapture[captured.Count];
            for (int i = 0; i < captured.Count; i++)
            {
                PotManager.CapturedPieceInfo info = captured[i];
                list[i] = new LocalMatchCapture
                {
                    Owner = info.Owner == Player.Opponent ? Seat.Opponent : Seat.Host,
                    Type = info.Type,
                    Coord = info.Coordinate,
                    CapturedBy = info.CapturedBy == Player.Opponent ? Seat.Opponent : Seat.Host
                };
            }

            return list;
        }

        private static int[] CaptureMovedCoords()
        {
            if (MovementManager.Instance == null)
                return Array.Empty<int>();

            List<int> coords = MovementManager.Instance.GetMovedCoordinatesThisTurn();
            return coords.ToArray();
        }

        private static LocalMatchBoatCargo[] CaptureBoatCargo()
        {
            if (BoatManager.Instance == null || BoardManager.Instance == null)
                return Array.Empty<LocalMatchBoatCargo>();

            var cargo = new List<LocalMatchBoatCargo>();
            foreach (Piece piece in BoardManager.Instance.GetAllPieces())
            {
                if (piece == null || piece.Type != PieceType.Boat)
                    continue;

                Piece passenger = BoatManager.Instance.GetCargo(piece);
                if (passenger == null)
                    continue;

                cargo.Add(new LocalMatchBoatCargo
                {
                    BoatCoord = piece.BoardCoordinate,
                    CargoSeat = passenger.Owner == Player.Opponent ? Seat.Opponent : Seat.Host,
                    CargoType = passenger.Type,
                    HasMovedSincePlaced = passenger.HasMovedSincePlaced,
                    BoardYawDegrees = passenger.BoardYawDegrees
                });
            }

            return cargo.ToArray();
        }

        private static void RestoreBoard(LocalMatchBoardPiece[] board)
        {
            if (board == null)
                return;

            foreach (LocalMatchBoardPiece entry in board)
            {
                if (entry == null)
                    continue;

                Player owner = entry.Seat == Seat.Opponent ? Player.Opponent : Player.Host;
                Piece piece = BoardManager.Instance.PlacePiece(owner, entry.Type, entry.Coord);
                if (piece == null)
                    continue;

                piece.HasMovedSincePlaced = entry.HasMovedSincePlaced;
                piece.HasMovedThisTurn = entry.HasMovedThisTurn;
                piece.IsNewThisTurn = entry.IsNewThisTurn;
                piece.TurnsSinceMoved = entry.TurnsSinceMoved;
                piece.TurnsSinceHarmonized = entry.TurnsSinceHarmonized;
                piece.WiltLevel = entry.WiltLevel;
                piece.PreviousWiltLevel = entry.WiltLevel;
                piece.IsGhost = entry.IsGhost;
                piece.FreezeWiltNextTurn = entry.FreezeWiltNextTurn;
                piece.SetBoardYawDegrees(entry.BoardYawDegrees);
                BoardManager.Instance.ApplyBoardSeatedVisual(piece.gameObject, entry.Coord, entry.BoardYawDegrees);
            }
        }

        private static void RestoreCaptures(LocalMatchCapture[] captures)
        {
            if (captures == null || PotManager.Instance == null)
                return;

            foreach (LocalMatchCapture capture in captures)
            {
                Player owner = capture.Owner == Seat.Opponent ? Player.Opponent : Player.Host;
                Player capturedBy = capture.CapturedBy == Seat.Opponent ? Player.Opponent : Player.Host;
                PotManager.Instance.RestoreCaptured(owner, capture.Type, capture.Coord, capturedBy);
            }
        }

        private static void RestoreBoatCargo(LocalMatchBoatCargo[] cargo)
        {
            if (cargo == null || BoatManager.Instance == null || BoardManager.Instance == null)
                return;

            foreach (LocalMatchBoatCargo entry in cargo)
            {
                Piece boat = BoardManager.Instance.GetPieceAt(entry.BoatCoord);
                if (boat == null)
                    continue;

                Player cargoOwner = entry.CargoSeat == Seat.Opponent ? Player.Opponent : Player.Host;
                GameObject visual = BoardManager.Instance.CreateHandVisual(cargoOwner, entry.CargoType);
                if (visual == null)
                    continue;

                Piece passenger = visual.GetComponent<Piece>();
                if (passenger == null)
                {
                    UnityEngine.Object.Destroy(visual);
                    continue;
                }

                passenger.HasMovedSincePlaced = entry.HasMovedSincePlaced;
                passenger.SetBoardYawDegrees(entry.BoardYawDegrees);
                BoatManager.Instance.ForceLoadForRestore(boat, passenger);
            }
        }

        private static (PieceType[] reserve, PieceType[] hand, PieceType[] onHold, PieceType? springDraw, int playTurns)
            ToPlayerSide(LocalMatchSideState side)
        {
            side ??= new LocalMatchSideState();
            return (
                side.Reserve ?? Array.Empty<PieceType>(),
                side.Hand ?? Array.Empty<PieceType>(),
                side.OnHold ?? Array.Empty<PieceType>(),
                side.SpringDraw,
                side.PlayTurns);
        }

        private static PieceType[] ToArray(IReadOnlyList<PieceType> list)
        {
            if (list == null || list.Count == 0)
                return Array.Empty<PieceType>();

            var arr = new PieceType[list.Count];
            for (int i = 0; i < list.Count; i++)
                arr[i] = list[i];
            return arr;
        }
    }
}
