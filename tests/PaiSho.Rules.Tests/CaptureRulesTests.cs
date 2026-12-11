using System.Collections.Generic;
using System.Linq;
using PaiSho.Domain;
using PaiSho.Pieces;
using Xunit;

namespace PaiSho.Rules.Tests
{
    /// <summary>
    /// Locks Domain CaptureRules to RULES.md / live landing clash (not adjacency).
    /// </summary>
    public class CaptureRulesTests
    {
        private static BoardPiece P(
            Seat seat,
            PieceType type,
            int x,
            int z,
            bool blooming = false) =>
            new BoardPiece(seat, type, BoardCoords.ToCoordinate(x, z), false, blooming);

        private static BoardPiece At(
            Seat seat,
            PieceType type,
            int coord,
            bool blooming = false) =>
            new BoardPiece(seat, type, coord, false, blooming);

        [Theory]
        [InlineData(PieceType.Boat, GardenSeason.Summer, false)]
        [InlineData(PieceType.Knotweed, GardenSeason.Summer, false)]
        [InlineData(PieceType.Boat, GardenSeason.Spring, true)]
        [InlineData(PieceType.Jasmine, GardenSeason.Summer, true)]
        public void SeasonImmunity_BoatAndKnotweedInSummer(PieceType type, GardenSeason season, bool expected)
        {
            using var _ = new HouseExtrasScope(enabled: true);
            Assert.Equal(expected, CaptureRules.CanBeCaptured(type, season));
        }

        [Theory]
        [InlineData(PieceType.Rose, GardenSeason.Autumn, false)]
        [InlineData(PieceType.Chrysanthemum, GardenSeason.Autumn, false)]
        [InlineData(PieceType.Rhododendron, GardenSeason.Autumn, false)]
        [InlineData(PieceType.Rose, GardenSeason.Spring, true)]
        [InlineData(PieceType.Jasmine, GardenSeason.Autumn, true)]
        public void AutumnDisharmonyResistance(PieceType type, GardenSeason season, bool expected)
        {
            using var _ = new HouseExtrasScope(enabled: true);
            Assert.Equal(expected, CaptureRules.CanBeDisharmonized(type, season));
        }

        [Fact]
        public void AdjacentClash_IsNotCapture_WithoutLanding()
        {
            // RULES.md: adjacent clash does not capture.
            BoardPiece attacker = P(Seat.Host, PieceType.Jasmine, 0, 0);
            BoardPiece enemy = P(Seat.Opponent, PieceType.Rose, 1, 0);
            var board = new List<BoardPiece> { attacker, enemy };

            Assert.Empty(CaptureRules.FindLandingCaptures(attacker, board, GardenSeason.Spring));
            Assert.Equal(
                CaptureDenyReason.NotLanding,
                CaptureRules.EvaluateLanding(attacker, enemy, GardenSeason.Spring));
        }

        [Fact]
        public void LandingOnClashPartner_IsCapture()
        {
            int land = BoardCoords.ToCoordinate(1, 0);
            BoardPiece attacker = At(Seat.Host, PieceType.Jasmine, land);
            BoardPiece enemy = At(Seat.Opponent, PieceType.Rose, land);
            var board = new List<BoardPiece> { attacker, enemy };

            List<CaptureOpportunity> targets = CaptureRules.FindLandingCaptures(
                attacker, board, GardenSeason.Spring);

            Assert.Single(targets);
            Assert.Equal(enemy.Coordinate, targets[0].Target.Coordinate);
            Assert.Equal(CaptureDenyReason.None, CaptureRules.EvaluateLanding(attacker, enemy, GardenSeason.Spring));
        }

        [Fact]
        public void LandingOnHarmonicEnemy_IsNotCapture()
        {
            int land = BoardCoords.ToCoordinate(1, 0);
            BoardPiece attacker = At(Seat.Host, PieceType.Jasmine, land);
            BoardPiece enemy = At(Seat.Opponent, PieceType.Lily, land);

            Assert.False(CaptureRules.CanCaptureTypes(
                PieceType.Jasmine, PieceType.Lily, false, false, GardenSeason.Spring));
            Assert.Equal(
                CaptureDenyReason.NotClash,
                CaptureRules.EvaluateLanding(attacker, enemy, GardenSeason.Spring));
        }

        [Fact]
        public void Orchid_CanCaptureAnyCapturableOnLanding()
        {
            int land = BoardCoords.ToCoordinate(0, 1);
            BoardPiece orchid = At(Seat.Host, PieceType.Orchid, land);
            BoardPiece jade = At(Seat.Opponent, PieceType.Jade, land);

            Assert.True(CaptureRules.CanCaptureTypes(
                PieceType.Orchid, PieceType.Jade, false, false, GardenSeason.Spring));
            Assert.Equal(
                CaptureDenyReason.None,
                CaptureRules.EvaluateLanding(orchid, jade, GardenSeason.Spring));
        }

        [Fact]
        public void Lotus_DoesNotClashCapture()
        {
            Assert.False(CaptureRules.CanCaptureTypes(
                PieceType.Lotus, PieceType.Rose, false, false, GardenSeason.Spring));
            Assert.False(CaptureRules.CanCaptureTypes(
                PieceType.Lotus, PieceType.Lily, true, false, GardenSeason.Spring));
        }

        [Fact]
        public void Accents_DoNotClashCapture()
        {
            Assert.False(CaptureRules.CanCaptureTypes(
                PieceType.Boat, PieceType.Jasmine, false, false, GardenSeason.Spring));
            Assert.False(CaptureRules.CanCaptureTypes(
                PieceType.Wheel, PieceType.Rose, false, false, GardenSeason.Spring));
        }

        [Fact]
        public void AllyOnSameSquare_NotCapturable()
        {
            int land = BoardCoords.ToCoordinate(1, 0);
            BoardPiece attacker = At(Seat.Host, PieceType.Lily, land);
            BoardPiece ally = At(Seat.Host, PieceType.Rose, land);

            Assert.Equal(
                CaptureDenyReason.SameSeat,
                CaptureRules.EvaluateLanding(attacker, ally, GardenSeason.Spring));
        }

        [Fact]
        public void SummerBoat_SeasonImmuneOnLanding()
        {
            using var _ = new HouseExtrasScope(enabled: true);
            int land = BoardCoords.ToCoordinate(0, 1);
            BoardPiece orchid = At(Seat.Host, PieceType.Orchid, land);
            BoardPiece boat = At(Seat.Opponent, PieceType.Boat, land);

            Assert.Equal(
                CaptureDenyReason.SeasonImmune,
                CaptureRules.EvaluateLanding(orchid, boat, GardenSeason.Summer));
            Assert.Equal(
                CaptureDenyReason.None,
                CaptureRules.EvaluateLanding(orchid, boat, GardenSeason.Spring));
        }

        [Fact]
        public void AutumnRed_ResistsClashCapture()
        {
            using var _ = new HouseExtrasScope(enabled: true);
            Assert.False(CaptureRules.CanCaptureTypes(
                PieceType.Jasmine, PieceType.Rose, false, false, GardenSeason.Autumn));
            Assert.True(CaptureRules.CanCaptureTypes(
                PieceType.Jasmine, PieceType.Rose, false, false, GardenSeason.Spring));
        }

        [Fact]
        public void GhostPieces_IgnoredOnBoard()
        {
            int land = BoardCoords.ToCoordinate(1, 0);
            BoardPiece attacker = At(Seat.Host, PieceType.Rose, land);
            var ghost = new BoardPiece(
                Seat.Opponent, PieceType.Jasmine, land, isGhost: true);
            var board = new List<BoardPiece> { attacker, ghost };

            Assert.Empty(CaptureRules.FindLandingCaptures(attacker, board, GardenSeason.Spring));
        }

        [Fact]
        public void FindCaptureTargets_AliasIsLandingNotAdjacent()
        {
            BoardPiece attacker = P(Seat.Host, PieceType.Jasmine, 0, 0);
            BoardPiece adjacent = P(Seat.Opponent, PieceType.Rose, 1, 0);
            Assert.Empty(CaptureRules.FindCaptureTargets(
                attacker, new List<BoardPiece> { attacker, adjacent }, GardenSeason.Spring));

            int land = BoardCoords.ToCoordinate(2, 0);
            BoardPiece landed = At(Seat.Host, PieceType.Jasmine, land);
            BoardPiece victim = At(Seat.Opponent, PieceType.Rose, land);
            Assert.Single(CaptureRules.FindCaptureTargets(
                landed, new List<BoardPiece> { landed, victim }, GardenSeason.Spring));
        }
    }
}
