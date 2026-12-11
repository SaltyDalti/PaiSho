using System.Collections.Generic;
using PaiSho.Domain;
using PaiSho.Pieces;
using Xunit;

namespace PaiSho.Rules.Tests
{
    /// <summary>
    /// Domain VictoryRules: ortho cycle via HarmonyRules (now wheel types) around Domain center 189.
    /// Live Unity win path is HarmonyRingDetector over wheel pairs + Mid Port 180 + LoS edges.
    /// Geometry / center encoding still Domain-only — not live-match proof.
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

        [Fact]
        public void EightSameTypeFlowersAroundCenter_DoNotWin_OnWheel()
        {
            // Former Domain fantasy: Jasmine↔Jasmine is not a RULES.md / live harmonic pair.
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
        public void FourCardinalsAlone_DoNotWin_BecauseNotOrthoConnected()
        {
            var pieces = new List<BoardPiece>
            {
                Flower(Seat.Host, PieceType.Jasmine, 1, 0),
                Flower(Seat.Host, PieceType.Lily, -1, 0),
                Flower(Seat.Host, PieceType.Jasmine, 0, 1),
                Flower(Seat.Host, PieceType.Lily, 0, -1),
            };

            Assert.True(VictoryRules.IsCenterPortEncircled(new HashSet<int>
            {
                pieces[0].Coordinate, pieces[1].Coordinate, pieces[2].Coordinate, pieces[3].Coordinate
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
            // Jasmine at (1,0) next to Rose at (1,1) — clash, not harmonic.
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
        public void IsCenterPortEncircled_RequiresAllOrthoNeighbors()
        {
            var loop = new HashSet<int>
            {
                BoardCoords.ToCoordinate(1, 0),
                BoardCoords.ToCoordinate(-1, 0),
                BoardCoords.ToCoordinate(0, 1),
                BoardCoords.ToCoordinate(0, -1),
            };
            Assert.True(VictoryRules.IsCenterPortEncircled(loop));

            loop.Remove(BoardCoords.ToCoordinate(0, 1));
            Assert.False(VictoryRules.IsCenterPortEncircled(loop));
        }

        [Fact]
        public void EmptyOrNullBoard_NoVictory()
        {
            Assert.False(VictoryRules.HasHarmonicRing(Seat.Host, new List<BoardPiece>()));
            Assert.False(VictoryRules.HasHarmonicRing(Seat.Host, null));
        }

        [Fact]
        public void OrthogonalNeighbors_OfCenter_AreFour()
        {
            List<int> ortho = BoardCoords.GetOrthogonalNeighbors(BoardCoords.CenterPortCoordinate);
            Assert.Equal(4, ortho.Count);
            Assert.Contains(BoardCoords.ToCoordinate(1, 0), ortho);
            Assert.Contains(BoardCoords.ToCoordinate(-1, 0), ortho);
            Assert.Contains(BoardCoords.ToCoordinate(0, 1), ortho);
            Assert.Contains(BoardCoords.ToCoordinate(0, -1), ortho);
        }
    }
}
