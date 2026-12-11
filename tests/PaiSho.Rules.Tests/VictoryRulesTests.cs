using System.Collections.Generic;
using PaiSho.Domain;
using PaiSho.Pieces;
using Xunit;

namespace PaiSho.Rules.Tests
{
    /// <summary>
    /// Domain VictoryRules aligned with live HarmonyRingDetector / RULES.md:
    /// LoS pairwise harmony graph + Mid Port polygon enclosure (garden 0,0 =
    /// live 180 = Domain 189 via BoardCoords bridge).
    /// </summary>
    public class VictoryRulesTests
    {
        private static BoardPiece Flower(Seat seat, PieceType type, int x, int z, bool ghost = false) =>
            new BoardPiece(seat, type, BoardCoords.ToCoordinate(x, z), ghost);

        /// <summary>
        /// Alternating Jasmine/Lily around the eight cells bordering center — wheel-legal edges.
        /// </summary>
        private static List<BoardPiece> WheelEightRing(Seat seat)
        {
            return new List<BoardPiece>
            {
                Flower(seat, PieceType.Jasmine, 1, 0),
                Flower(seat, PieceType.Lily, 1, 1),
                Flower(seat, PieceType.Jasmine, 0, 1),
                Flower(seat, PieceType.Lily, -1, 1),
                Flower(seat, PieceType.Jasmine, -1, 0),
                Flower(seat, PieceType.Lily, -1, -1),
                Flower(seat, PieceType.Jasmine, 0, -1),
                Flower(seat, PieceType.Lily, 1, -1),
            };
        }

        /// <summary>
        /// Axis-aligned rectangle of 4 that encloses Mid without sitting on Domain 189's
        /// ortho neighbors — wins under live polygon mid-gate, fails legacy ortho-cover.
        /// </summary>
        private static List<BoardPiece> OuterRectangleRing(Seat seat)
        {
            return new List<BoardPiece>
            {
                Flower(seat, PieceType.Jasmine, 2, 1),
                Flower(seat, PieceType.Lily, 2, -1),
                Flower(seat, PieceType.Jasmine, -2, -1),
                Flower(seat, PieceType.Lily, -2, 1),
            };
        }

        [Fact]
        public void MidPortBridge_Live180_Domain189_SameGardenOrigin()
        {
            Assert.Equal(180, BoardCoords.LiveMiddleGateIndex);
            Assert.Equal(189, BoardCoords.CenterPortCoordinate);
            Assert.Equal(BoardCoords.CenterPortCoordinate,
                BoardCoords.LiveIndexToDomain(BoardCoords.LiveMiddleGateIndex));
            Assert.Equal(BoardCoords.LiveMiddleGateIndex,
                BoardCoords.DomainToLiveIndex(BoardCoords.CenterPortCoordinate));

            GridPos mid = BoardCoords.FromCoordinate(BoardCoords.CenterPortCoordinate);
            Assert.Equal(0, mid.X);
            Assert.Equal(0, mid.Z);
        }

        [Fact]
        public void EightSameTypeFlowersAroundCenter_DoNotWin_OnWheel()
        {
            var pieces = new List<BoardPiece>
            {
                Flower(Seat.Host, PieceType.Jasmine, 1, 0),
                Flower(Seat.Host, PieceType.Jasmine, 1, 1),
                Flower(Seat.Host, PieceType.Jasmine, 0, 1),
                Flower(Seat.Host, PieceType.Jasmine, -1, 1),
                Flower(Seat.Host, PieceType.Jasmine, -1, 0),
                Flower(Seat.Host, PieceType.Jasmine, -1, -1),
                Flower(Seat.Host, PieceType.Jasmine, 0, -1),
                Flower(Seat.Host, PieceType.Jasmine, 1, -1),
            };
            Assert.False(VictoryRules.HasHarmonicRing(Seat.Host, pieces));
        }

        [Fact]
        public void WheelAlternatingEightAroundCenter_Wins()
        {
            var pieces = WheelEightRing(Seat.Host);
            Assert.True(VictoryRules.HasHarmonicRing(Seat.Host, pieces));
            Assert.False(VictoryRules.HasHarmonicRing(Seat.Opponent, pieces));
        }

        [Fact]
        public void OuterRectangle_EnclosingMid_Wins_WithoutOrthoCoverOf189()
        {
            var pieces = OuterRectangleRing(Seat.Host);

            // None of the four Domain-189 ortho neighbors are occupied — legacy cover fails.
            var loop = new HashSet<int>();
            foreach (BoardPiece p in pieces)
                loop.Add(p.Coordinate);
            foreach (int ortho in BoardCoords.GetOrthogonalNeighbors(BoardCoords.CenterPortCoordinate))
                Assert.DoesNotContain(ortho, loop);

            Assert.True(VictoryRules.EnclosesMidPort(new List<int>(loop)));
            Assert.True(VictoryRules.HasHarmonicRing(Seat.Host, pieces));
        }

        [Fact]
        public void FourCardinalsAlone_DoNotWin_NoLoSCycle()
        {
            var pieces = new List<BoardPiece>
            {
                Flower(Seat.Host, PieceType.Jasmine, 1, 0),
                Flower(Seat.Host, PieceType.Lily, -1, 0),
                Flower(Seat.Host, PieceType.Jasmine, 0, 1),
                Flower(Seat.Host, PieceType.Lily, 0, -1),
            };

            // Polygon of the four cardinals does enclose Mid, but they do not form a
            // LoS harmony cycle (diagonals / same-type axes).
            Assert.True(VictoryRules.EnclosesMidPort(new List<int>
            {
                pieces[0].Coordinate, pieces[1].Coordinate,
                pieces[2].Coordinate, pieces[3].Coordinate
            }));
            Assert.False(VictoryRules.HasHarmonicRing(Seat.Host, pieces));
        }

        [Fact]
        public void MissingCornerBreaksOrthoCycle()
        {
            var pieces = WheelEightRing(Seat.Host);
            pieces.RemoveAll(p =>
            {
                GridPos g = BoardCoords.FromCoordinate(p.Coordinate);
                return g.X == 1 && g.Z == 1;
            });

            Assert.False(VictoryRules.HasHarmonicRing(Seat.Host, pieces));
        }

        [Fact]
        public void ClashPairOnEdge_BreaksRing()
        {
            var pieces = WheelEightRing(Seat.Host);
            pieces[1] = Flower(Seat.Host, PieceType.Rose, 1, 1);
            Assert.False(VictoryRules.HasHarmonicRing(Seat.Host, pieces));
        }

        [Fact]
        public void GhostPieces_AreIgnored()
        {
            var pieces = WheelEightRing(Seat.Host);
            pieces[0] = Flower(Seat.Host, PieceType.Jasmine, 1, 0, ghost: true);
            Assert.False(VictoryRules.HasHarmonicRing(Seat.Host, pieces));
        }

        [Fact]
        public void OpponentPieces_DoNotCountForSeat()
        {
            var pieces = WheelEightRing(Seat.Host);
            pieces[2] = Flower(Seat.Opponent, PieceType.Jasmine, 0, 1);
            Assert.False(VictoryRules.HasHarmonicRing(Seat.Host, pieces));
        }

        [Fact]
        public void ExtraOuterPiece_DoesNotBreakWinningRing()
        {
            var pieces = WheelEightRing(Seat.Opponent);
            pieces.Add(Flower(Seat.Opponent, PieceType.Jasmine, 2, 0));
            Assert.True(VictoryRules.HasHarmonicRing(Seat.Opponent, pieces));
        }

        [Fact]
        public void EnclosesMidPort_RequiresPolygonContainment()
        {
            var enclosing = new List<int>
            {
                BoardCoords.ToCoordinate(2, 1),
                BoardCoords.ToCoordinate(2, -1),
                BoardCoords.ToCoordinate(-2, -1),
                BoardCoords.ToCoordinate(-2, 1),
            };
            Assert.True(VictoryRules.EnclosesMidPort(enclosing));
            Assert.True(VictoryRules.IsCenterPortEncircled(new HashSet<int>(enclosing)));

            // All pieces on one side of Mid — no enclosure.
            var open = new List<int>
            {
                BoardCoords.ToCoordinate(2, 1),
                BoardCoords.ToCoordinate(2, 0),
                BoardCoords.ToCoordinate(2, -1),
                BoardCoords.ToCoordinate(3, 0),
            };
            Assert.False(VictoryRules.EnclosesMidPort(open));
        }

        [Fact]
        public void EmptyOrNullBoard_NoVictory()
        {
            Assert.False(VictoryRules.HasHarmonicRing(Seat.Host, new List<BoardPiece>()));
            Assert.False(VictoryRules.HasHarmonicRing(Seat.Host, null));
        }
    }
}
