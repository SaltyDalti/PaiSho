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
            bool specialUnlocked = false,
            BoardEncoding encoding = BoardEncoding.Domain)
        {
            occupied ??= new HashSet<int>();
            return PlacementRules.Evaluate(
                new PlacementIntent(phase, seat, type, coord, hasReserve, specialUnlocked, encoding),
                c => occupied.Contains(c));
        }

        private static PlacementResult EvalLive(
            MatchPhase phase,
            Seat seat,
            PieceType type,
            int coord,
            bool hasReserve,
            HashSet<int> occupied = null,
            bool specialUnlocked = false) =>
            Eval(phase, seat, type, coord, hasReserve, occupied, specialUnlocked, BoardEncoding.Live);

        [Fact]
        public void OpeningFlowers_AreSeatSpecific()
        {
            Assert.Equal(PieceType.Jasmine, PlacementRules.GetOpeningFlower(Seat.Host));
            Assert.Equal(PieceType.Rose, PlacementRules.GetOpeningFlower(Seat.Opponent));
        }

        [Fact]
        public void Spring_AllowsOpeningFlowerOnEmptyLegalPoint()
        {
            // (0,-3) is Mixed mid-axis border — dual-legal for Jasmine (white).
            int coord = BoardCoords.ToCoordinate(0, -3);
            Assert.Equal(GardenZone.Mixed, GardenRules.ClassifyDomain(coord));
            var result = Eval(MatchPhase.Spring, Seat.Host, PieceType.Jasmine, coord, hasReserve: false);
            Assert.True(result.IsAllowed);
            Assert.Equal(PlacementDenyReason.None, result.Reason);
        }

        [Fact]
        public void Spring_AllowsHostLilyOnOwnSideMixedBorder()
        {
            int coord = BoardCoords.ToCoordinate(0, -3);
            var result = Eval(MatchPhase.Spring, Seat.Host, PieceType.Lily, coord, hasReserve: false);
            Assert.True(result.IsAllowed);
            Assert.Equal(PlacementDenyReason.None, result.Reason);
        }

        [Fact]
        public void Spring_AllowsHostLilyOnLiveLightGarden()
        {
            const int coord = 65; // interior SW light (−1,−6)
            Assert.Equal(GardenZone.Light, GardenRules.Classify(coord));
            var result = EvalLive(MatchPhase.Spring, Seat.Host, PieceType.Lily, coord, hasReserve: false);
            Assert.True(result.IsAllowed);
        }

        [Fact]
        public void Spring_AllowsBothColorsOnLiveGardenNeutralContact()
        {
            const int coord = 46; // (−1,−7) SW light wedge touching Neutral
            Assert.Equal(GardenZone.Mixed, GardenRules.Classify(coord));
            Assert.True(EvalLive(MatchPhase.Spring, Seat.Host, PieceType.Lily, coord, true).IsAllowed);
            Assert.True(EvalLive(MatchPhase.Spring, Seat.Host, PieceType.Rose, coord, true).IsAllowed);
        }

        [Fact]
        public void Spring_RejectsHostLilyOnLiveRedOnlyGarden()
        {
            const int coord = 67; // interior SE dark (1,−6); 48 is now Mixed contact
            Assert.Equal(GardenZone.Dark, GardenRules.Classify(coord));
            Assert.True(PlacementRules.IsOnOwnSide(coord, Seat.Host, BoardEncoding.Live));
            var result = EvalLive(MatchPhase.Spring, Seat.Host, PieceType.Lily, coord, hasReserve: true);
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
        public void Spring_AllowsHostRoseOnOwnSideMixedBorder()
        {
            // Mixed borders accept red flowers too (HJ-154).
            int coord = BoardCoords.ToCoordinate(0, -3);
            Assert.Equal(GardenZone.Mixed, GardenRules.ClassifyDomain(coord));
            var result = Eval(MatchPhase.Spring, Seat.Host, PieceType.Rose, coord, hasReserve: true);
            Assert.True(result.IsAllowed);
        }

        [Theory]
        [InlineData(3, 0)]   // Domain 192 previously misread as live Dark-only
        [InlineData(7, 0)]   // Domain 196 previously misread as live Dark-only
        [InlineData(-1, 0)]  // Domain 188 previously misread as live WestGate port
        [InlineData(0, -7)]
        [InlineData(0, 5)]
        public void Spring_DomainMixedBorders_AcceptBothFlowerColors(int x, int z)
        {
            int domain = BoardCoords.ToCoordinate(x, z);
            Assert.Equal(GardenZone.Mixed, GardenRules.ClassifyDomain(domain));
            Assert.True(GardenRules.AllowsFlowerColorDomain(whiteFlower: true, domain));
            Assert.True(GardenRules.AllowsFlowerColorDomain(whiteFlower: false, domain));

            // Center-line Mixed (z=0) is neither side — spring own-side still fails.
            if (z == 0)
                return;

            Seat seat = z < 0 ? Seat.Host : Seat.Opponent;
            Assert.True(Eval(MatchPhase.Spring, seat, PieceType.Lily, domain, true).IsAllowed);
            Assert.True(Eval(MatchPhase.Spring, seat, PieceType.Rose, domain, true).IsAllowed);
        }

        [Fact]
        public void Spring_IgnoresReserveRequirement()
        {
            // Opponent-side Neutral (not light-only) so Rose (red flower) is garden-legal.
            int coord = BoardCoords.ToCoordinate(-9, 1);
            Assert.Equal(GardenZone.Neutral, GardenRules.ClassifyDomain(coord));
            var result = Eval(MatchPhase.Spring, Seat.Opponent, PieceType.Rose, coord, hasReserve: false);
            Assert.True(result.IsAllowed);
        }

        [Fact]
        public void Play_BasicFlower_RequiresDesignatedPort()
        {
            // Lily may enter East or West — not Mid, not a garden cell.
            Assert.False(EvalLive(
                MatchPhase.Play, Seat.Host, PieceType.Lily, GardenRules.MiddleGate, true).IsAllowed);
            Assert.Equal(
                PlacementDenyReason.WrongPort,
                EvalLive(MatchPhase.Play, Seat.Host, PieceType.Lily, GardenRules.MiddleGate, true).Reason);

            Assert.True(EvalLive(
                MatchPhase.Play, Seat.Host, PieceType.Lily, GardenRules.EastGate, true).IsAllowed);
            Assert.True(EvalLive(
                MatchPhase.Play, Seat.Host, PieceType.Lily, GardenRules.WestGate, true).IsAllowed);
        }

        [Fact]
        public void Play_Jasmine_HomePort_HostAndOpponent()
        {
            Assert.True(EvalLive(
                MatchPhase.Play, Seat.Host, PieceType.Jasmine, GardenRules.SouthGate, true).IsAllowed);
            Assert.False(EvalLive(
                MatchPhase.Play, Seat.Host, PieceType.Jasmine, GardenRules.NorthGate, true).IsAllowed);

            Assert.True(EvalLive(
                MatchPhase.Play, Seat.Opponent, PieceType.Jasmine, GardenRules.NorthGate, true).IsAllowed);
            Assert.False(EvalLive(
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
            Assert.True(EvalLive(
                MatchPhase.Play, Seat.Host, PieceType.Jade, GardenRules.MiddleGate, true).IsAllowed);
            Assert.False(EvalLive(
                MatchPhase.Play, Seat.Host, PieceType.Jade, GardenRules.EastGate, true).IsAllowed);
        }

        [Fact]
        public void Play_RequiresReserve_OnLegalPort()
        {
            int east = GardenRules.EastGate;
            var denied = EvalLive(MatchPhase.Play, Seat.Host, PieceType.Lily, east, hasReserve: false);
            Assert.False(denied.IsAllowed);
            Assert.Equal(PlacementDenyReason.PieceNotInReserve, denied.Reason);

            var allowed = EvalLive(MatchPhase.Play, Seat.Host, PieceType.Lily, east, hasReserve: true);
            Assert.True(allowed.IsAllowed);
        }

        [Fact]
        public void Play_Boat_ColoredGarden_NotPort()
        {
            Assert.False(EvalLive(
                MatchPhase.Play, Seat.Host, PieceType.Boat, GardenRules.MiddleGate, true).IsAllowed);
            Assert.Equal(
                PlacementDenyReason.WrongAccentSite,
                EvalLive(MatchPhase.Play, Seat.Host, PieceType.Boat, GardenRules.MiddleGate, true).Reason);

            // Live SW mixed contact (still a colored garden).
            Assert.True(EvalLive(MatchPhase.Play, Seat.Host, PieceType.Boat, 46, true).IsAllowed);
            // Domain Mixed border is colored (not port).
            Assert.True(Eval(
                MatchPhase.Play, Seat.Host, PieceType.Boat, BoardCoords.ToCoordinate(0, -3), true).IsAllowed);
        }

        [Fact]
        public void Play_Wheel_NeutralOnly()
        {
            Assert.False(EvalLive(MatchPhase.Play, Seat.Host, PieceType.Wheel, 46, true).IsAllowed);
            Assert.False(EvalLive(MatchPhase.Play, Seat.Host, PieceType.Wheel, 65, true).IsAllowed);
            // Domain Neutral Host-side point (not Mixed / Light / Dark).
            int neutral = BoardCoords.ToCoordinate(-3, -9);
            Assert.Equal(GardenZone.Neutral, GardenRules.ClassifyDomain(neutral));
            Assert.True(PlacementRules.IsNeutralGarden(neutral, BoardEncoding.Domain));
            Assert.True(Eval(MatchPhase.Play, Seat.Host, PieceType.Wheel, neutral, true).IsAllowed);
        }

        [Fact]
        public void Play_Knotweed_AwayFromPorts()
        {
            // Ortho neighbor of Mid Port is too close (live encoding).
            int nextToMid = GardenRules.MiddleGate + 1;
            Assert.False(EvalLive(MatchPhase.Play, Seat.Host, PieceType.Knotweed, nextToMid, true).IsAllowed);

            int far = BoardCoords.ToCoordinate(0, -5);
            Assert.True(PlacementRules.IsAwayFromPorts(far, BoardEncoding.Domain));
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
                EvalLive(MatchPhase.Play, Seat.Host, PieceType.Lotus, GardenRules.SouthGate, true,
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

            var onPiece = EvalLive(MatchPhase.Play, Seat.Host, PieceType.Lily, east, true, occupied);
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
        public void OpponentSide_UsesGardenZ(int x, int z, Seat seat, bool expected)
        {
            int coord = BoardCoords.ToCoordinate(x, z);
            Assert.Equal(expected, PlacementRules.IsOnOpponentSide(coord, seat, BoardEncoding.Domain));
        }

        [Fact]
        public void OwnSide_RejectsCenterLine()
        {
            int coord = BoardCoords.ToCoordinate(0, 0);
            Assert.False(PlacementRules.IsOnOwnSide(coord, Seat.Host, BoardEncoding.Domain));
            Assert.False(PlacementRules.IsOnOwnSide(coord, Seat.Opponent, BoardEncoding.Domain));
        }

        [Fact]
        public void DomainMixedMinusOneZero_IsNotWestGate()
        {
            // Regression: Domain (−1,0)=188 collides numerically with live WestGate.
            int domain = BoardCoords.ToCoordinate(-1, 0);
            Assert.Equal(188, domain);
            Assert.Equal(GardenRules.WestGate, domain);
            Assert.Equal(GardenZone.Mixed, GardenRules.ClassifyDomain(domain));
            Assert.Equal(GardenZone.Port, GardenRules.Classify(domain)); // live int = WestGate
            Assert.Equal(179, PlacementRules.ToLiveIndex(domain, BoardEncoding.Domain));
            Assert.Equal(188, PlacementRules.ToLiveIndex(domain, BoardEncoding.Live));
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
