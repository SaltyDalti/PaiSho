using PaiSho.Domain;
using PaiSho.Pieces;
using Xunit;

namespace PaiSho.Rules.Tests
{
    /// <summary>
    /// Locks drain vs already-moved rejection reasons so toast copy can stay accurate.
    /// </summary>
    public class MoveEligibilityTests
    {
        [Fact]
        public void DrainedFlower_IsDrained_NotAlreadyMoved()
        {
            MoveDenyReason reason = MoveEligibility.Evaluate(
                PieceType.Jasmine,
                isDrained: true,
                isOwner: true,
                pieceAlreadyMovedThisTurn: false,
                movedTileCountThisTurn: 0,
                pendingBonusMove: false,
                placedThisTurn: false);

            Assert.Equal(MoveDenyReason.Drained, reason);
            Assert.NotEqual(MoveDenyReason.AlreadyMovedThisPiece, reason);
            Assert.NotEqual(MoveDenyReason.MoveQuotaExhausted, reason);
        }

        [Fact]
        public void DrainedTakesPriority_OverAlreadyMovedFlags()
        {
            MoveDenyReason reason = MoveEligibility.Evaluate(
                PieceType.Rose,
                isDrained: true,
                isOwner: true,
                pieceAlreadyMovedThisTurn: true,
                movedTileCountThisTurn: 1,
                pendingBonusMove: false,
                placedThisTurn: false);

            Assert.Equal(MoveDenyReason.Drained, reason);
        }

        [Theory]
        [InlineData(PieceType.Rock)]
        [InlineData(PieceType.Knotweed)]
        public void ImmovableAccentTypes(PieceType type)
        {
            Assert.True(PieceTraits.IsImmovableType(type));

            MoveDenyReason reason = MoveEligibility.Evaluate(
                type,
                isDrained: false,
                isOwner: true,
                pieceAlreadyMovedThisTurn: false,
                movedTileCountThisTurn: 0,
                pendingBonusMove: false,
                placedThisTurn: false);

            Assert.Equal(MoveDenyReason.ImmovableType, reason);
        }

        [Fact]
        public void MovableFlower_AllowsWhenFreshTurn()
        {
            MoveDenyReason reason = MoveEligibility.Evaluate(
                PieceType.Lily,
                isDrained: false,
                isOwner: true,
                pieceAlreadyMovedThisTurn: false,
                movedTileCountThisTurn: 0,
                pendingBonusMove: false,
                placedThisTurn: false);

            Assert.Equal(MoveDenyReason.None, reason);
        }

        [Fact]
        public void AlreadyMovedThisPiece_DistinctFromDrain()
        {
            MoveDenyReason reason = MoveEligibility.Evaluate(
                PieceType.Jade,
                isDrained: false,
                isOwner: true,
                pieceAlreadyMovedThisTurn: true,
                movedTileCountThisTurn: 1,
                pendingBonusMove: false,
                placedThisTurn: false);

            Assert.Equal(MoveDenyReason.AlreadyMovedThisPiece, reason);
        }

        [Fact]
        public void MoveQuotaExhausted_WithoutBonus()
        {
            MoveDenyReason reason = MoveEligibility.Evaluate(
                PieceType.Lotus,
                isDrained: false,
                isOwner: true,
                pieceAlreadyMovedThisTurn: false,
                movedTileCountThisTurn: 1,
                pendingBonusMove: false,
                placedThisTurn: false);

            Assert.Equal(MoveDenyReason.MoveQuotaExhausted, reason);
        }

        [Fact]
        public void PendingBonusMove_AllowsSecondTile()
        {
            MoveDenyReason reason = MoveEligibility.Evaluate(
                PieceType.Orchid,
                isDrained: false,
                isOwner: true,
                pieceAlreadyMovedThisTurn: false,
                movedTileCountThisTurn: 1,
                pendingBonusMove: true,
                placedThisTurn: false);

            Assert.Equal(MoveDenyReason.None, reason);
        }

        [Fact]
        public void PlacedThisTurn_BlocksMove()
        {
            MoveDenyReason reason = MoveEligibility.Evaluate(
                PieceType.Jasmine,
                isDrained: false,
                isOwner: true,
                pieceAlreadyMovedThisTurn: false,
                movedTileCountThisTurn: 0,
                pendingBonusMove: false,
                placedThisTurn: true);

            Assert.Equal(MoveDenyReason.PlacedThisTurn, reason);
        }

        [Fact]
        public void WrongOwner_Blocks()
        {
            MoveDenyReason reason = MoveEligibility.Evaluate(
                PieceType.Rose,
                isDrained: false,
                isOwner: false,
                pieceAlreadyMovedThisTurn: false,
                movedTileCountThisTurn: 0,
                pendingBonusMove: false,
                placedThisTurn: false);

            Assert.Equal(MoveDenyReason.WrongOwner, reason);
        }
    }
}
