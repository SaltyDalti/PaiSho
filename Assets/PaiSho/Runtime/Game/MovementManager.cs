using System.Collections.Generic;
using UnityEngine;
using PaiSho.Board;
using PaiSho.Domain;
using PaiSho.Pieces;

namespace PaiSho.Game
{
    public class MovementManager : MonoBehaviour
    {
        public static MovementManager Instance;

        private const int MaxMovesPerTurn = MoveEligibility.DefaultMaxMovesPerTurn;
        private readonly HashSet<Piece> movedThisTurn = new();
        private readonly Dictionary<Player, int> movedCountByPlayer = new();
        private readonly Dictionary<Player, bool> placedThisTurn = new();

        private void Awake()
        {
            if (Instance != null && Instance != this)
                Destroy(gameObject);
            else
                Instance = this;
        }

        public void StartTurn()
        {
            movedThisTurn.Clear();
            movedCountByPlayer.Clear();
            placedThisTurn.Clear();
        }

        public void RegisterPlacement(Player player)
        {
            placedThisTurn[player] = true;
        }

        public bool PlacedThisTurn(Player player)
        {
            return placedThisTurn.TryGetValue(player, out bool placed) && placed;
        }

        public int GetMovedTileCount(Player player)
        {
            return movedCountByPlayer.TryGetValue(player, out int count) ? count : 0;
        }

        public int GetMovedTileCount()
        {
            int total = 0;
            foreach (var count in movedCountByPlayer.Values)
                total += count;
            return total;
        }

        public bool CanMoveTile(Piece piece) =>
            GetMoveDenyReason(piece, includePlacedThisTurn: false) == MoveDenyReason.None;

        /// <summary>
        /// Structured rejection for toast / dock copy. Drain is never reported as already-moved.
        /// </summary>
        /// <param name="includePlacedThisTurn">
        /// When true, also returns <see cref="MoveDenyReason.PlacedThisTurn"/> (selection / explain paths).
        /// CanMoveTile keeps the historical gate that ignores place-exclusion.
        /// </param>
        public MoveDenyReason GetMoveDenyReason(Piece piece, bool includePlacedThisTurn = true)
        {
            if (piece == null)
                return MoveDenyReason.MissingPiece;

            Player currentPlayer = GameManager.Instance != null
                ? GameManager.Instance.GetCurrentPlayer()
                : piece.Owner;
            bool pendingBonus = GameManager.Instance != null && GameManager.Instance.PendingBonusMove;
            bool placed = includePlacedThisTurn && PlacedThisTurn(piece.Owner);

            return MoveEligibility.Evaluate(
                piece.Type,
                piece.IsDrained,
                isOwner: piece.Owner == currentPlayer,
                pieceAlreadyMovedThisTurn: movedThisTurn.Contains(piece),
                movedTileCountThisTurn: movedThisTurn.Count,
                pendingBonusMove: pendingBonus,
                placedThisTurn: placed,
                maxMovesPerTurn: MaxMovesPerTurn);
        }

        public void RegisterMovement(Piece piece)
        {
            if (piece.IsImmovable())
            {
                DebugLogger.LogWarning($"Cannot move immovable tile: {piece.Type}");
                return;
            }

            if (!CanMoveTile(piece))
                return;

            movedThisTurn.Add(piece);
            if (!movedCountByPlayer.ContainsKey(piece.Owner))
                movedCountByPlayer[piece.Owner] = 0;
            movedCountByPlayer[piece.Owner]++;
            EchoTileManager.Instance.OnEchoMoved(piece);
            piece.MarkAsMovedThisTurn();
            DebugLogger.Log($"{piece.Type} moved by {piece.Owner}");
        }

        public void RegisterWheelRotation(Piece wheel)
        {
            if (wheel == null || wheel.Type != PieceType.Wheel)
                return;

            if (!CanMoveTile(wheel))
                return;

            movedThisTurn.Add(wheel);
            if (!movedCountByPlayer.ContainsKey(wheel.Owner))
                movedCountByPlayer[wheel.Owner] = 0;
            movedCountByPlayer[wheel.Owner]++;
            wheel.MarkAsMovedThisTurn();
            DebugLogger.Log($"Wheel rotated by {wheel.Owner}");
        }

        public bool HasMoved(Piece piece) => movedThisTurn.Contains(piece);

        public bool ExceededMoveLimit() => movedThisTurn.Count >= MaxMovesPerTurn;

        public List<int> GetMovedCoordinatesThisTurn()
        {
            var coords = new List<int>(movedThisTurn.Count);
            foreach (Piece piece in movedThisTurn)
            {
                if (piece != null && piece.BoardCoordinate >= 0)
                    coords.Add(piece.BoardCoordinate);
            }

            return coords;
        }

        public void RestoreTurnState(int[] movedCoords, bool hostPlaced, bool opponentPlaced)
        {
            StartTurn();

            if (hostPlaced)
                placedThisTurn[Player.Host] = true;
            if (opponentPlaced)
                placedThisTurn[Player.Opponent] = true;

            if (movedCoords == null || BoardManager.Instance == null)
                return;

            foreach (int coord in movedCoords)
            {
                Piece piece = BoardManager.Instance.GetPieceAt(coord);
                if (piece == null)
                    continue;

                movedThisTurn.Add(piece);
                if (!movedCountByPlayer.ContainsKey(piece.Owner))
                    movedCountByPlayer[piece.Owner] = 0;
                movedCountByPlayer[piece.Owner]++;
                piece.HasMovedThisTurn = true;
            }
        }
    }
}
