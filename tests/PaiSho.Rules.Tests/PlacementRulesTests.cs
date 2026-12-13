using System.Collections.Generic;
using PaiSho.Domain;
using PaiSho.Pieces;
using Xunit;

namespace PaiSho.Rules.Tests
{
    public class PlacementRulesTests
    {
        private static PlacementResult Eval(
            MatchPhase phase,
            Seat seat,
            PieceType type,
            int coord,
            bool hasReserve,
            HashSet<int> occupied = null,
            bool specialUnlocked = false)
        {
            occupied ??= new HashSet<int>();
            return PlacementRules.Evaluate(
                new PlacementIntent(phase, seat, type, coord, hasReserve, specialUnlocked),
                c => occupied.Contains(c));
        }

        [Fact]
        public void OpeningFlowers_AreSeatSpecific()
        {
            Assert.Equal(PieceType.Jasmine, PlacementRules.GetOpeningFlower(Seat.Host));
            Assert.Equal(PieceType.Rose, PlacementRules.GetOpeningFlower(Seat.Opponent));
        }

        [Fact]
        public void Spring_AllowsOpeningFlowerOnEmptyLegalPoint()
        {
            int coord = BoardCoords.ToCoordinate(0, -3);
            var result = Eval(MatchPhase.Spring, Seat.Host, PieceType.Jasmine, coord, hasReserve: false);
            Assert.True(result.IsAllowed);
            Assert.Equal(PlacementDenyReason.None, result.Reason);
        }

        [Fact]
        public void Spring_AllowsHostLilyOnOwnSideNeutral()
        {
            int coord = BoardCoords.ToCoordinate(0, -3);
            var result = Eval(MatchPhase.Spring, Seat.Host, PieceType.Lily, coord, hasReserve: false);
            Assert.True(result.IsAllowed);
            Assert.Equal(PlacementDenyReason.None, result.Reason);
        }

        [Fact]
        public void Spring_AllowsHostLilyOnLiveLightGarden()
        {
            const int coord = 46;
            Assert.Equal(GardenZone.Light, GardenRules.Classify(coord));
            var result = Eval(MatchPhase.Spring, Seat.Host, PieceType.Lily, coord, hasReserve: false);
            Assert.True(result.IsAllowed);
        }

        [Fact]
        public void Spring_RejectsHostLilyOnLiveRedOnlyGarden()
        {
            const int coord = 48;
            Assert.Equal(GardenZone.Dark, GardenRules.Classify(coord));
            Assert.True(PlacementRules.IsOnOwnSide(coord, Seat.Host));
            var result = Eval(MatchPhase.Spring, Seat.Host, PieceType.Lily, coord, hasReserve: true);
            Assert.False(result.IsAllowed);
            Assert.Equal(PlacementDenyReason.WrongGarden, result.Reason);
        }

        [Fact]
        public void Spring_RejectsHostLilyOnOpponentSide()
        {
            int coord = BoardCoords.ToCoordinate(0, 5);
            var result = Eval(MatchPhase.Spring, Seat.Host, PieceType.Lily, coord, hasReserve: true);
            Assert.False(result.IsAllowed);
            Assert.Equal(PlacementDenyReason.WrongSide, result.Reason);
        }

        [Fact]
        public void Spring_RejectsNonBasicFlower()
        {
            int coord = BoardCoords.ToCoordinate(0, -3);
            var result = Eval(MatchPhase.Spring, Seat.Host, PieceType.Boat, coord, hasReserve: true);
            Assert.False(result.IsAllowed);
            Assert.Equal(PlacementDenyReason.WrongOpeningFlower, result.Reason);
        }

        [Fact]
        public void Spring_AllowsHostRoseOnOwnSideWhenDrawn()
        {
            int coord = BoardCoords.ToCoordinate(0, -3);
            var result = Eval(MatchPhase.Spring, Seat.Host, PieceType.Rose, coord, hasReserve: true);
            Assert.True(result.IsAllowed);
        }

        [Fact]
        public void Spring_IgnoresReserveRequirement()
        {
            int coord = BoardCoords.ToCoordinate(1, 2);
            var result = Eval(MatchPhase.Spring, Seat.Opponent, PieceType.Rose, coord, hasReserve: false);
            Assert.True(result.IsAllowed);
        }

        [Fact]
        public void Play_BasicFlower_RequiresDesignatedPort()
        {
            // Lily may enter East or West — not Mid, not a garden cell.
            Assert.False(Eval(
                MatchPhase.Play, Seat.Host, PieceType.Lily, GardenRules.MiddleGate, true).IsAllowed);
            Assert.Equal(
                PlacementDenyReason.WrongPort,
                Eval(MatchPhase.Play, Seat.Host, PieceType.Lily, GardenRules.MiddleGate, true).Reason);

            Assert.True(Eval(
                MatchPhase.Play, Seat.Host, PieceType.Lily, GardenRules.EastGate, true).IsAllowed);
            Assert.True(Eval(
                MatchPhase.Play, Seat.Host, PieceType.Lily, GardenRules.WestGate, true).IsAllowed);
        }

        [Fact]
        public void Play_Jasmine_HomePort_HostAndOpponent()
        {
            Assert.True(Eval(
                MatchPhase.Play, Seat.Host, PieceType.Jasmine, GardenRules.SouthGate, true).IsAllowed);
            Assert.False(Eval(
                MatchPhase.Play, Seat.Host, PieceType.Jasmine, GardenRules.NorthGate, true).IsAllowed);

            Assert.True(Eval(
                MatchPhase.Play, Seat.Opponent, PieceType.Jasmine, GardenRules.NorthGate, true).IsAllowed);
            Assert.False(Eval(
                MatchPhase.Play, Seat.Opponent, PieceType.Jasmine, GardenRules.SouthGate, true).IsAllowed);
        }

        [Fact]
        public void Play_Jade_MidPort_ViaDomainBridge()
        {
            // Domain center 189 ↔ live Mid 180.
            Assert.Equal(
                GardenRules.MiddleGate,
                BoardCoords.DomainToLiveIndex(BoardCoords.CenterPortCoordinate));

            Assert.True(Eval(
                MatchPhase.Play, Seat.Host, PieceType.Jade,
                BoardCoords.CenterPortCoordinate, true).IsAllowed);
            Assert.True(Eval(
                MatchPhase.Play, Seat.Host, PieceType.Jade, GardenRules.MiddleGate, true).IsAllowed);
            Assert.False(Eval(
                MatchPhase.Play, Seat.Host, PieceType.Jade, GardenRules.EastGate, true).IsAllowed);
        }

        [Fact]
        public void Play_RequiresReserve_OnLegalPort()
        {
            int east = GardenRules.EastGate;
            var denied = Eval(MatchPhase.Play, Seat.Host, PieceType.Lily, east, hasReserve: false);
            Assert.False(denied.IsAllowed);
            Assert.Equal(PlacementDenyReason.PieceNotInReserve, denied.Reason);

            var allowed = Eval(MatchPhase.Play, Seat.Host, PieceType.Lily, east, hasReserve: true);
            Assert.True(allowed.IsAllowed);
        }

        [Fact]
        public void Play_Boat_ColoredGarden_NotPort()
        {
            Assert.False(Eval(
                MatchPhase.Play, Seat.Host, PieceType.Boat, GardenRules.MiddleGate, true).IsAllowed);
            Assert.Equal(
                PlacementDenyReason.WrongAccentSite,
                Eval(MatchPhase.Play, Seat.Host, PieceType.Boat, GardenRules.MiddleGate, true).Reason);

            // Live SW light-only.
            Assert.True(Eval(MatchPhase.Play, Seat.Host, PieceType.Boat, 46, true).IsAllowed);
        }

        [Fact]
        public void Play_Wheel_NeutralOnly()
        {
            Assert.False(Eval(MatchPhase.Play, Seat.Host, PieceType.Wheel, 46, true).IsAllowed);
            // Domain-only Neutral point (not in live light/dark sets).
            int neutral = BoardCoords.ToCoordinate(0, -3);
            Assert.True(PlacementRules.IsNeutralGarden(neutral));
            Assert.True(Eval(MatchPhase.Play, Seat.Host, PieceType.Wheel, neutral, true).IsAllowed);
        }

        [Fact]
        public void Play_Knotweed_AwayFromPorts()
        {
            // Ortho neighbor of Mid Port is too close.
            int nextToMid = GardenRules.MiddleGate + 1;
            Assert.False(Eval(MatchPhase.Play, Seat.Host, PieceType.Knotweed, nextToMid, true).IsAllowed);

            int far = BoardCoords.ToCoordinate(0, -5);
            Assert.True(PlacementRules.IsAwayFromPorts(far));
            Assert.True(Eval(MatchPhase.Play, Seat.Host, PieceType.Knotweed, far, true).IsAllowed);
        }

        [Fact]
        public void Play_Lotus_RequiresHoldReleaseAndOwnSide()
        {
            int own = BoardCoords.ToCoordinate(0, -3);
            Assert.Equal(
                PlacementDenyReason.HoldNotReleased,
                Eval(MatchPhase.Play, Seat.Host, PieceType.Lotus, own, true, specialUnlocked: false).Reason);

            Assert.True(Eval(
                MatchPhase.Play, Seat.Host, PieceType.Lotus, own, true, specialUnlocked: true).IsAllowed);

            int opp = BoardCoords.ToCoordinate(0, 5);
            Assert.Equal(
                PlacementDenyReason.WrongSide,
                Eval(MatchPhase.Play, Seat.Host, PieceType.Lotus, opp, true, specialUnlocked: true).Reason);

            Assert.Equal(
                PlacementDenyReason.WrongPort,
                Eval(MatchPhase.Play, Seat.Host, PieceType.Lotus, GardenRules.SouthGate, true,
                    specialUnlocked: true).Reason);
        }

        [Fact]
        public void Play_Orchid_RequiresHoldReleaseAndOpponentSide()
        {
            int opp = BoardCoords.ToCoordinate(0, 5);
            Assert.Equal(
                PlacementDenyReason.HoldNotReleased,
                Eval(MatchPhase.Play, Seat.Host, PieceType.Orchid, opp, true, specialUnlocked: false).Reason);

            Assert.True(Eval(
                MatchPhase.Play, Seat.Host, PieceType.Orchid, opp, true, specialUnlocked: true).IsAllowed);

            int own = BoardCoords.ToCoordinate(0, -3);
            Assert.Equal(
                PlacementDenyReason.WrongSide,
                Eval(MatchPhase.Play, Seat.Host, PieceType.Orchid, own, true, specialUnlocked: true).Reason);
        }

        [Fact]
        public void Rejects_OccupiedAndInvalidPoints()
        {
            int east = GardenRules.EastGate;
            var occupied = new HashSet<int> { east };

            var onPiece = Eval(MatchPhase.Play, Seat.Host, PieceType.Lily, east, true, occupied);
            Assert.Equal(PlacementDenyReason.Occupied, onPiece.Reason);

            // Outside garden Manhattan shape and outside the live 19×19 diamond.
            int illegal = BoardCoords.ToCoordinate(9, 9);
            Assert.False(BoardCoords.IsValidPointCoordinate(illegal));
            var bad = Eval(MatchPhase.Play, Seat.Host, PieceType.Boat, illegal, true);
            Assert.Equal(PlacementDenyReason.InvalidCoordinate, bad.Reason);
        }

        [Fact]
        public void EndPhase_RejectsPlacement()
        {
            int coord = BoardCoords.CenterPortCoordinate;
            var result = Eval(MatchPhase.End, Seat.Host, PieceType.Jasmine, coord, true);
            Assert.Equal(PlacementDenyReason.WrongPhase, result.Reason);
        }

        [Theory]
        [InlineData(0, -5, Seat.Host, false)]
        [InlineData(0, 5, Seat.Host, true)]
        [InlineData(0, 0, Seat.Host, false)]
        [InlineData(0, 5, Seat.Opponent, false)]
        [InlineData(0, -5, Seat.Opponent, true)]
        public void OpponentSide_UsesEncodedRows(int x, int z, Seat seat, bool expected)
        {
            int coord = BoardCoords.ToCoordinate(x, z);
            Assert.Equal(expected, PlacementRules.IsOnOpponentSide(coord, seat));
        }

        [Fact]
        public void OwnSide_RejectsCenterLine()
        {
            int coord = BoardCoords.ToCoordinate(0, 0);
            Assert.False(PlacementRules.IsOnOwnSide(coord, Seat.Host));
            Assert.False(PlacementRules.IsOnOwnSide(coord, Seat.Opponent));
        }

        [Fact]
        public void StartingReserves_MatchCanonicalCounts()
        {
            Dictionary<PieceType, int> reserves = StartingReserves.Create();

            Assert.Equal(6, StartingReserves.Flowers.Length);
            Assert.Equal(6, StartingReserves.Accents.Length);
            Assert.Equal(12, reserves.Count);
            Assert.Equal(54, StartingReserves.TilesPerSeat);

            foreach (PieceType flower in StartingReserves.Flowers)
                Assert.Equal(6, reserves[flower]);

            foreach (PieceType accent in StartingReserves.Accents)
                Assert.Equal(3, reserves[accent]);

            int total = 0;
            foreach (var pair in reserves)
                total += pair.Value;
            Assert.Equal(StartingReserves.TilesPerSeat, total);
        }

        [Fact]
        public void IsEmptyLegalPoint_NullOccupancy_Throws()
        {
            Assert.Throws<System.ArgumentNullException>(() =>
                PlacementRules.IsEmptyLegalPoint(BoardCoords.CenterPortCoordinate, null));
        }
    }
}
