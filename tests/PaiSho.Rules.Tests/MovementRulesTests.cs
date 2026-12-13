using System.Collections.Generic;
using PaiSho.Domain;
using PaiSho.Pieces;
using Xunit;

namespace PaiSho.Rules.Tests
{
    /// <summary>
    /// Locks Domain MovementRules to docs/RULES.md / live LegalMoveCalculator geometry.
    /// Garden landing and capture packaging remain Unity-side.
    /// </summary>
    public class MovementRulesTests
    {
        private static readonly HashSet<int> Empty = new HashSet<int>();

        private static bool Occupied(HashSet<int> occupied, int coord) => occupied.Contains(coord);

        [Fact]
        public void Rock_HasNoMoves()
        {
            int start = BoardCoords.ToCoordinate(0, 0);
            var moves = MovementRules.GetLegalMoves(PieceType.Rock, start, 0, c => false);
            Assert.Empty(moves);
        }

        [Fact]
        public void Jasmine_MovesOrthogonallyUpToThree()
        {
            int start = BoardCoords.ToCoordinate(0, 0);
            var moves = MovementRules.GetLegalMoves(PieceType.Jasmine, start, 0, c => Occupied(Empty, c));

            Assert.Contains(BoardCoords.ToCoordinate(3, 0), moves);
            Assert.Contains(BoardCoords.ToCoordinate(0, 3), moves);
            Assert.DoesNotContain(BoardCoords.ToCoordinate(4, 0), moves);
            Assert.DoesNotContain(BoardCoords.ToCoordinate(1, 1), moves);
        }

        [Fact]
        public void Jasmine_SeasonalBonus_ExtendsRange()
        {
            int start = BoardCoords.ToCoordinate(0, 0);
            var moves = MovementRules.GetLegalMoves(PieceType.Jasmine, start, seasonalBonus: 1, c => false);
            Assert.Contains(BoardCoords.ToCoordinate(4, 0), moves);
        }

        [Fact]
        public void Rose_IgnoresSeasonalBonus()
        {
            int start = BoardCoords.ToCoordinate(0, 0);
            var moves = MovementRules.GetLegalMoves(PieceType.Rose, start, seasonalBonus: 1, c => false);
            Assert.Contains(BoardCoords.ToCoordinate(3, 0), moves);
            Assert.DoesNotContain(BoardCoords.ToCoordinate(4, 0), moves);
        }

        [Fact]
        public void StraightLine_BlockedByOccupant()
        {
            int start = BoardCoords.ToCoordinate(0, 0);
            var occupied = new HashSet<int> { BoardCoords.ToCoordinate(2, 0) };

            var moves = MovementRules.GetLegalMoves(PieceType.Jasmine, start, 0, c => Occupied(occupied, c));

            Assert.Contains(BoardCoords.ToCoordinate(1, 0), moves);
            Assert.DoesNotContain(BoardCoords.ToCoordinate(2, 0), moves);
            Assert.DoesNotContain(BoardCoords.ToCoordinate(3, 0), moves);
        }

        [Fact]
        public void Orchid_SlidesThreeAndCanJump()
        {
            int start = BoardCoords.ToCoordinate(0, 0);
            var open = MovementRules.GetLegalMoves(PieceType.Orchid, start, 0, c => false);
            Assert.Contains(BoardCoords.ToCoordinate(3, 0), open);
            Assert.DoesNotContain(BoardCoords.ToCoordinate(4, 0), open); // was Domain fantasy range 6

            var occupied = new HashSet<int> { BoardCoords.ToCoordinate(2, 0) };
            var jumps = MovementRules.GetLegalMoves(PieceType.Orchid, start, 0, c => Occupied(occupied, c));
            Assert.DoesNotContain(BoardCoords.ToCoordinate(2, 0), jumps);
            Assert.Contains(BoardCoords.ToCoordinate(3, 0), jumps);
        }

        [Fact]
        public void Lotus_SlidesThreeOrthoAndCanJump_NoDiagonal()
        {
            int start = BoardCoords.ToCoordinate(0, 0);
            var moves = MovementRules.GetLegalMoves(PieceType.Lotus, start, 0, c => false);
            Assert.Contains(BoardCoords.ToCoordinate(3, 0), moves);
            Assert.DoesNotContain(BoardCoords.ToCoordinate(1, 1), moves);
            Assert.DoesNotContain(BoardCoords.ToCoordinate(4, 0), moves);
        }

        [Fact]
        public void Lily_LShapeIsTwoThenTwo_NotKnight()
        {
            int start = BoardCoords.ToCoordinate(0, 0);
            var open = MovementRules.GetLegalMoves(PieceType.Lily, start, 0, c => false);

            // 2 ortho then 2 perpendicular → (2,2) family, not knight (2,1).
            Assert.Contains(BoardCoords.ToCoordinate(2, 2), open);
            Assert.Contains(BoardCoords.ToCoordinate(2, -2), open);
            Assert.DoesNotContain(BoardCoords.ToCoordinate(2, 1), open);

            // Both routes to (2,2) use (1,0) or (0,1) on the primary leg.
            var blockedMid = new HashSet<int>
            {
                BoardCoords.ToCoordinate(1, 0),
                BoardCoords.ToCoordinate(0, 1),
            };
            var blocked = MovementRules.GetLegalMoves(PieceType.Lily, start, 0, c => Occupied(blockedMid, c));
            Assert.DoesNotContain(BoardCoords.ToCoordinate(2, 2), blocked);
        }

        [Fact]
        public void Jade_OrthoOnly_NoDiagonal()
        {
            int start = BoardCoords.ToCoordinate(0, 0);
            var moves = MovementRules.GetLegalMoves(PieceType.Jade, start, 0, c => false);
            Assert.Contains(BoardCoords.ToCoordinate(5, 0), moves);
            Assert.DoesNotContain(BoardCoords.ToCoordinate(1, 1), moves);
        }

        /// <summary>
        /// HJ-152: empty-board Jade geometry from mixed live 275 reaches dark 274/273/272 and
        /// neutral 271. Garden bans are Unity-side; Domain only locks the ortho path.
        /// </summary>
        [Fact]
        public void Jade_FromLive275_OrthoWestIncludesDarkCorridorAndNeutral()
        {
            const int liveStart = 275;
            List<int> liveMoves = MovementRules.GetLegalMovesFromLiveIndex(
                PieceType.Jade, liveStart, seasonalBonus: 0, _ => false);

            Assert.Contains(274, liveMoves);
            Assert.Contains(273, liveMoves);
            Assert.Contains(272, liveMoves);
            Assert.Contains(271, liveMoves);
            Assert.DoesNotContain(275 - 19 - 1, liveMoves); // diagonal SW neighbor
        }

        [Fact]
        public void Wheel_UnlimitedAndCanJump()
        {
            int start = BoardCoords.ToCoordinate(0, 0);
            var occupied = new HashSet<int> { BoardCoords.ToCoordinate(2, 0) };
            var moves = MovementRules.GetLegalMoves(PieceType.Wheel, start, 0, c => Occupied(occupied, c));
            Assert.Contains(BoardCoords.ToCoordinate(1, 0), moves);
            Assert.DoesNotContain(BoardCoords.ToCoordinate(2, 0), moves);
            Assert.Contains(BoardCoords.ToCoordinate(3, 0), moves);
            Assert.Contains(BoardCoords.ToCoordinate(8, 0), moves);
        }

        [Fact]
        public void Boat_EmptySlideUnlimited_PushLandsOnBlockerWithinTwo()
        {
            int start = BoardCoords.ToCoordinate(0, 0);
            int blocker = BoardCoords.ToCoordinate(3, 0);
            // Push targets at +1 and +2 beyond blocker are empty → boat may land on blocker.
            var occupied = new HashSet<int> { blocker };
            var moves = MovementRules.GetLegalMoves(PieceType.Boat, start, 0, c => Occupied(occupied, c));

            Assert.Contains(BoardCoords.ToCoordinate(1, 0), moves);
            Assert.Contains(BoardCoords.ToCoordinate(2, 0), moves);
            Assert.Contains(blocker, moves);
            Assert.DoesNotContain(BoardCoords.ToCoordinate(4, 0), moves); // beyond push packaging
        }

        [Fact]
        public void Boat_CannotPushWhenBeyondBlockerFilled()
        {
            int start = BoardCoords.ToCoordinate(0, 0);
            int blocker = BoardCoords.ToCoordinate(2, 0);
            int beyond = BoardCoords.ToCoordinate(3, 0);
            var occupied = new HashSet<int> { blocker, beyond };

            var moves = MovementRules.GetLegalMoves(PieceType.Boat, start, 0, c => Occupied(occupied, c));
            Assert.DoesNotContain(blocker, moves);
        }

        [Fact]
        public void GetLegalMovesFromLiveIndex_MatchesDomainRoundTrip()
        {
            // Live mid-row east of MiddleGate 180: empty board Jasmine reaches +3.
            int liveStart = BoardCoords.LiveMiddleGateIndex; // 180
            // Occupy a Domain-translated cell so jump/block semantics stay consistent.
            var occupiedLive = new HashSet<int>();

            List<int> liveMoves = MovementRules.GetLegalMovesFromLiveIndex(
                PieceType.Jasmine, liveStart, seasonalBonus: 0, occupiedLive.Contains);

            Assert.Contains(liveStart + 1, liveMoves);
            Assert.Contains(liveStart + 3, liveMoves);
            Assert.DoesNotContain(liveStart + 4, liveMoves);

            // Same geometry via Domain encoding.
            int domainStart = BoardCoords.LiveIndexToDomain(liveStart);
            List<int> domainMoves = MovementRules.GetLegalMoves(
                PieceType.Jasmine, domainStart, 0, _ => false);
            foreach (int domain in domainMoves)
                Assert.Contains(BoardCoords.DomainToLiveIndex(domain), liveMoves);
        }

        [Fact]
        public void GetLegalMovesFromLiveIndex_LilyUsesTwoThenTwo()
        {
            int liveStart = BoardCoords.ToLiveIndex(0, 0); // same garden origin as Domain (0,0) → live 180
            Assert.Equal(BoardCoords.LiveMiddleGateIndex, liveStart);

            List<int> liveMoves = MovementRules.GetLegalMovesFromLiveIndex(
                PieceType.Lily, liveStart, 0, _ => false);

            Assert.Contains(BoardCoords.ToLiveIndex(2, 2), liveMoves);
            Assert.DoesNotContain(BoardCoords.ToLiveIndex(2, 1), liveMoves);
        }

        [Fact]
        public void GetLegalMoves_NullOccupancy_Throws()
        {
            Assert.Throws<System.ArgumentNullException>(() =>
                MovementRules.GetLegalMoves(PieceType.Jasmine, BoardCoords.CenterPortCoordinate, 0, null));
        }
    }
}
