using PaiSho.Pieces;

namespace PaiSho.Domain
{
    /// <summary>
    /// Why a board tile cannot be moved this turn. Live MovementManager / PlacementValidator
    /// map these to toast copy — drained must not reuse AlreadyMoved messaging.
    /// </summary>
    public enum MoveDenyReason
    {
        None = 0,
        MissingPiece,
        /// <summary>Enemy flower adjacent to Knotweed — immobile until adjacency ends.</summary>
        Drained,
        /// <summary>Rock / Knotweed are permanently immovable by type.</summary>
        ImmovableType,
        WrongOwner,
        AlreadyMovedThisPiece,
        /// <summary>Move quota used; Extra Move (momentum) needed for another tile.</summary>
        MoveQuotaExhausted,
        PlacedThisTurn
    }

    /// <summary>
    /// Pure move-eligibility gates matching live MovementManager.CanMoveTile + place/move exclusion.
    /// Drain is checked before generic immovable-type and before already-moved.
    /// </summary>
    public static class MoveEligibility
    {
        public const int DefaultMaxMovesPerTurn = 1;

        public static MoveDenyReason Evaluate(
            PieceType type,
            bool isDrained,
            bool isOwner,
            bool pieceAlreadyMovedThisTurn,
            int movedTileCountThisTurn,
            bool pendingBonusMove,
            bool placedThisTurn,
            int maxMovesPerTurn = DefaultMaxMovesPerTurn)
        {
            if (isDrained)
                return MoveDenyReason.Drained;

            if (PieceTraits.IsImmovableType(type))
                return MoveDenyReason.ImmovableType;

            if (!isOwner)
                return MoveDenyReason.WrongOwner;

            if (placedThisTurn)
                return MoveDenyReason.PlacedThisTurn;

            if (pieceAlreadyMovedThisTurn)
                return MoveDenyReason.AlreadyMovedThisPiece;

            if (movedTileCountThisTurn >= maxMovesPerTurn && !pendingBonusMove)
                return MoveDenyReason.MoveQuotaExhausted;

            return MoveDenyReason.None;
        }
    }
}
