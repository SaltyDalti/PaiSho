using System.Collections.Generic;
using UnityEngine;
using PaiSho.Board;
using PaiSho.Domain;
using PaiSho.Pieces;

namespace PaiSho.Game
{
    public class PlacementValidator : MonoBehaviour
    {
        public static PlacementValidator Instance;

        private void Awake()
        {
            if (Instance != null && Instance != this)
                Destroy(gameObject);
            else
                Instance = this;
        }

        public bool CanPlace(Player player, PieceType type, int coordinate)
        {
            if (!BoardUtils.IsValidPointCoordinate(coordinate))
                return false;

            Piece occupant = BoardManager.Instance.GetPieceAt(coordinate);
            if (occupant != null)
                return false;

            if (!ReserveManager.Instance.HasAvailableToPlace(player, type))
                return false;

            if (MovementManager.Instance != null &&
                (MovementManager.Instance.PlacedThisTurn(player) || MovementManager.Instance.GetMovedTileCount(player) > 0))
                return false;

            if (GameStateManager.Instance.IsSpringPhase())
                return CanPlaceDuringSpring(player, type, coordinate);

            return CanPlaceDuringPlay(player, type, coordinate);
        }

        public bool CanPlacePiece(Player player, PieceType type, int coordinate)
        {
            return CanPlace(player, type, coordinate);
        }

        public List<int> GetLegalPlacements(Player player, PieceType type)
        {
            return LegalMoveCalculator.GetLegalPlacements(player, type);
        }

        private bool CanPlaceDuringSpring(Player player, PieceType type, int coordinate)
        {
            // Domain SoT: any basic flower, own side, GardenRules color (live mid=180).
            Seat seat = player == Player.Host ? Seat.Host : Seat.Opponent;
            PlacementResult result = PlacementRules.Evaluate(
                new PlacementIntent(
                    MatchPhase.Spring,
                    seat,
                    type,
                    coordinate,
                    hasReserveAvailable: true,
                    specialTilesUnlocked: false,
                    BoardEncoding.Live),
                c => BoardManager.Instance != null && BoardManager.Instance.GetPieceAt(c) != null);
            return result.IsAllowed;
        }

        private bool CanPlaceDuringPlay(Player player, PieceType type, int coordinate)
        {
            Seat seat = player == Player.Host ? Seat.Host : Seat.Opponent;
            bool unlocked = GameManager.Instance != null && GameManager.Instance.SpecialTilesUnlocked(player);
            PlacementResult result = PlacementRules.Evaluate(
                new PlacementIntent(
                    MatchPhase.Play,
                    seat,
                    type,
                    coordinate,
                    hasReserveAvailable: true,
                    specialTilesUnlocked: unlocked,
                    BoardEncoding.Live),
                c => BoardManager.Instance != null && BoardManager.Instance.GetPieceAt(c) != null);
            return result.IsAllowed;
        }

        public bool IsOnOwnSide(int coordinate, Player player)
        {
            Seat seat = player == Player.Host ? Seat.Host : Seat.Opponent;
            return PlacementRules.IsOnOwnSide(coordinate, seat, BoardEncoding.Live);
        }

        public bool IsOnOpponentSide(int coordinate, Player player)
        {
            Seat seat = player == Player.Host ? Seat.Host : Seat.Opponent;
            return PlacementRules.IsOnOpponentSide(coordinate, seat, BoardEncoding.Live);
        }

        public bool CanMoveTo(Piece piece, int coordinate)
        {
            return TryGetLegalMove(piece, coordinate, out _);
        }

        public bool TryGetLegalMove(Piece piece, int coordinate, out LegalMove legalMove)
        {
            legalMove = default;

            if (piece == null || piece.IsImmovable())
                return false;

            if (MovementManager.Instance != null && MovementManager.Instance.PlacedThisTurn(piece.Owner))
                return false;

            foreach (LegalMove move in GetLegalMoves(piece))
            {
                if (move.Coordinate != coordinate)
                    continue;

                legalMove = move;
                return true;
            }

            return false;
        }

        public List<LegalMove> GetLegalMoves(Piece piece)
        {
            if (piece == null || piece.IsImmovable())
                return new List<LegalMove>();

            if (MovementManager.Instance != null)
            {
                if (!MovementManager.Instance.CanMoveTile(piece))
                    return new List<LegalMove>();

                if (MovementManager.Instance.PlacedThisTurn(piece.Owner))
                    return new List<LegalMove>();
            }

            return LegalMoveCalculator.GetLegalMoves(piece);
        }

        public string ExplainPlacementFailure(Player player, PieceType type, int coordinate)
        {
            if (!BoardUtils.IsValidPointCoordinate(coordinate))
                return "That point isn't on the board.";

            Piece occupant = BoardManager.Instance.GetPieceAt(coordinate);

            if (occupant != null)
                return "That space is already occupied.";

            if (!ReserveManager.Instance.HasAvailableToPlace(player, type))
                return "You don't have that tile in hand or reserve.";

            if (MovementManager.Instance != null &&
                (MovementManager.Instance.PlacedThisTurn(player) || MovementManager.Instance.GetMovedTileCount(player) > 0))
                return "You already placed or moved a tile this turn.";

            if (GameStateManager.Instance.IsSpringPhase())
                return ExplainSpringPlacementFailure(player, type, coordinate);

            return ExplainPlayPlacementFailure(player, type, coordinate);
        }

        /// <summary>
        /// Why this tile cannot start a move (selection / CanMoveTile failures).
        /// Drain messaging must not reuse already-moved copy.
        /// </summary>
        public string ExplainCannotMove(Piece piece)
        {
            if (piece == null)
                return "No tile selected.";

            if (MovementManager.Instance == null)
            {
                if (piece.IsDrained)
                    return FormatMoveDenyReason(MoveDenyReason.Drained, piece.Type);
                if (PieceTraits.IsImmovableType(piece.Type))
                    return FormatMoveDenyReason(MoveDenyReason.ImmovableType, piece.Type);
                return null;
            }

            MoveDenyReason reason = MovementManager.Instance.GetMoveDenyReason(piece, includePlacedThisTurn: true);
            if (reason == MoveDenyReason.None)
                return null;

            return FormatMoveDenyReason(reason, piece.Type);
        }

        public string ExplainMoveFailure(Piece piece, int coordinate)
        {
            if (piece == null)
                return "No tile selected.";

            string eligibility = ExplainCannotMove(piece);
            if (!string.IsNullOrEmpty(eligibility))
                return eligibility;

            if (!BoardUtils.IsValidPointCoordinate(coordinate))
                return "That point isn't on the board.";

            if (BoardUtils.IsPort(coordinate))
                return "Tiles can't move onto a port.";

            if (TryGetLegalMove(piece, coordinate, out _))
                return "That move should be legal — try again.";

            Piece target = BoardManager.Instance.GetPieceAt(coordinate);
            if (target != null && target.Owner == piece.Owner)
                return "You can't move onto your own tile.";

            if (target != null)
                return $"{piece.Type} can't capture {target.Type} there.";

            // Probe geometry without garden/disharmony bans — otherwise garden rejects
            // collapse to the generic "can't reach" toast (HJ-152).
            if (LegalMoveCalculator.IsReachableIgnoringLandingBans(piece, coordinate))
            {
                if (PieceRules.IsWhiteFlower(piece.Type) && BoardUtils.IsRedOnlyGarden(coordinate))
                    return $"{piece.Type} can't end its move in a Red Garden.";

                if (PieceRules.IsRedFlower(piece.Type) && BoardUtils.IsWhiteOnlyGarden(coordinate))
                    return $"{piece.Type} can't end its move in a White Garden.";

                if (LegalMoveCalculator.IsDestinationInDisharmony(piece, coordinate))
                {
                    Piece blocker = LegalMoveCalculator.GetDisharmonyBlocker(piece, coordinate);
                    return blocker != null
                        ? $"Disharmony: can't land in line with your {blocker.Type}."
                        : "Disharmony: a friendly tile blocks that landing.";
                }
            }

            return $"{piece.Type} can't reach that space.";
        }

        public static string FormatMoveDenyReason(MoveDenyReason reason, PieceType type) =>
            reason switch
            {
                MoveDenyReason.Drained =>
                    "This tile is drained and cannot move until the Knotweed is destroyed.",
                MoveDenyReason.ImmovableType =>
                    $"{type} can't be moved.",
                MoveDenyReason.PlacedThisTurn =>
                    "You placed a tile this turn — you can't also move.",
                MoveDenyReason.AlreadyMovedThisPiece =>
                    "You've already moved this tile this turn — spend momentum to move again.",
                MoveDenyReason.MoveQuotaExhausted =>
                    "You've already moved this turn — spend momentum to move again.",
                MoveDenyReason.WrongOwner =>
                    "That's not your tile.",
                MoveDenyReason.MissingPiece =>
                    "No tile selected.",
                _ => null
            };

        private string ExplainSpringPlacementFailure(Player player, PieceType type, int coordinate)
        {
            Seat seat = player == Player.Host ? Seat.Host : Seat.Opponent;
            PlacementResult result = PlacementRules.Evaluate(
                new PlacementIntent(
                    MatchPhase.Spring,
                    seat,
                    type,
                    coordinate,
                    hasReserveAvailable: true,
                    specialTilesUnlocked: false,
                    BoardEncoding.Live),
                c => BoardManager.Instance != null && BoardManager.Instance.GetPieceAt(c) != null);

            return result.Reason switch
            {
                PlacementDenyReason.WrongOpeningFlower =>
                    "During spring you can only place basic flowers.",
                PlacementDenyReason.WrongSide =>
                    "During spring, place flowers on your side of the board.",
                PlacementDenyReason.WrongGarden when BoardUtils.IsPort(coordinate) =>
                    "Spring flowers can't be placed on a port.",
                PlacementDenyReason.WrongGarden when PlacementRules.IsWhiteFlower(type) =>
                    "White flowers can't be placed in a Red Garden.",
                PlacementDenyReason.WrongGarden when PlacementRules.IsRedFlower(type) =>
                    "Red flowers can't be placed in a White Garden.",
                PlacementDenyReason.Occupied => "That space is already occupied.",
                PlacementDenyReason.InvalidCoordinate => "That point isn't on the board.",
                _ => "That flower can't be placed there during spring."
            };
        }

        private string ExplainPlayPlacementFailure(Player player, PieceType type, int coordinate)
        {
            Seat seat = player == Player.Host ? Seat.Host : Seat.Opponent;
            bool unlocked = GameManager.Instance != null && GameManager.Instance.SpecialTilesUnlocked(player);
            PlacementResult result = PlacementRules.Evaluate(
                new PlacementIntent(
                    MatchPhase.Play,
                    seat,
                    type,
                    coordinate,
                    hasReserveAvailable: true,
                    specialTilesUnlocked: unlocked,
                    BoardEncoding.Live),
                c => BoardManager.Instance != null && BoardManager.Instance.GetPieceAt(c) != null);

            return result.Reason switch
            {
                PlacementDenyReason.WrongPort when PlacementRules.IsBasicFlower(type) && !BoardUtils.IsPort(coordinate) =>
                    $"Basic flowers must enter through a port ({PieceRules.DescribeRequiredPort(type)}).",
                PlacementDenyReason.WrongPort when PlacementRules.IsBasicFlower(type) =>
                    $"{type} must enter at {PieceRules.DescribeRequiredPort(type)}, not {BoardUtils.GetPortNameForPlayer(coordinate, player)}.",
                PlacementDenyReason.WrongPort =>
                    "Tiles can't be placed on a port.",
                PlacementDenyReason.HoldNotReleased =>
                    "Lotus and Dragon Orchid unlock after your 3rd play turn.",
                PlacementDenyReason.WrongSide when type == PieceType.Lotus =>
                    "Lotus must be placed on your side of the board.",
                PlacementDenyReason.WrongSide when type == PieceType.Orchid =>
                    "Dragon Orchid must be placed on your opponent's side.",
                PlacementDenyReason.WrongAccentSite when type == PieceType.Knotweed =>
                    "Knotweed must be placed at least one space away from any port.",
                PlacementDenyReason.WrongAccentSite when type == PieceType.Wheel =>
                    "Wheels must be placed on a neutral garden tile.",
                PlacementDenyReason.WrongAccentSite when type == PieceType.Boat =>
                    "Boats must be placed on a light or dark garden tile.",
                _ => "That tile can't be placed here."
            };
        }
    }
}
