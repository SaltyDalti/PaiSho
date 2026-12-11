using System.Collections.Generic;
using PaiSho.Domain;
using PaiSho.Pieces;
using Xunit;

namespace PaiSho.Rules.Tests
{
    /// <summary>
    /// Locks Domain HarmonyRules to RULES.md / live: wheel types + clear cardinal LoS.
    /// </summary>
    public class HarmonyRulesTests
    {
        [Theory]
        [InlineData(0, 0, 1, 0, 1)]
        [InlineData(0, 0, 1, 1, 1)] // diagonal
        [InlineData(0, 0, 2, 0, 2)]
        [InlineData(-3, 4, -3, 4, 0)]
        public void ChebyshevDistance_MatchesGrid(int ax, int az, int bx, int bz, int expected)
        {
            int a = BoardCoords.ToCoordinate(ax, az);
            int b = BoardCoords.ToCoordinate(bx, bz);
            Assert.Equal(expected, HarmonyRules.ChebyshevDistance(a, b));
        }

        [Theory]
        [InlineData(PieceType.Jasmine, PieceType.Lily)]
        [InlineData(PieceType.Jasmine, PieceType.Rhododendron)]
        [InlineData(PieceType.Rose, PieceType.Jade)]
        [InlineData(PieceType.Lily, PieceType.Jade)]
        [InlineData(PieceType.Chrysanthemum, PieceType.Rose)]
        [InlineData(PieceType.Lotus, PieceType.Jasmine)]
        public void WheelPairs_CanHarmonize(PieceType a, PieceType b)
        {
            Assert.True(HarmonyRules.CanHarmonizeTypes(a, b, false, false));
            Assert.True(HarmonyRules.CanHarmonizeTypes(b, a, false, false));
            Assert.True(HarmonyWheel.AreHarmonic(a, b));
        }

        [Fact]
        public void SameFlowerType_DoesNotHarmonize_OnWheel()
        {
            Assert.False(HarmonyRules.CanHarmonizeTypes(
                PieceType.Jasmine, PieceType.Jasmine, false, false));
        }

        [Fact]
        public void ClashPartners_DoNotHarmonize()
        {
            Assert.False(HarmonyRules.CanHarmonizeTypes(
                PieceType.Jasmine, PieceType.Rose, false, false));
            Assert.True(HarmonyWheel.AreClashPartners(PieceType.Jasmine, PieceType.Rose));
        }

        [Fact]
        public void NonBloomingLotus_HarmonizesWithBasics_ViaWheel()
        {
            Assert.True(HarmonyRules.CanHarmonizeTypes(
                PieceType.Lotus, PieceType.Rose, lotusABlooming: false, lotusBBlooming: false));
        }

        [Fact]
        public void BloomingLotus_HarmonizesWithAnyFlowerIncludingOrchid()
        {
            Assert.True(HarmonyRules.CanHarmonizeTypes(
                PieceType.Lotus, PieceType.Orchid, lotusABlooming: true, lotusBBlooming: false));
            Assert.False(HarmonyRules.CanHarmonizeTypes(
                PieceType.Lotus, PieceType.Orchid, lotusABlooming: false, lotusBBlooming: false));
        }

        [Fact]
        public void Orchid_NeverFormsHarmonyWithoutBloomingLotus()
        {
            Assert.False(HarmonyRules.CanHarmonizeTypes(
                PieceType.Orchid, PieceType.Jasmine, false, false));
            Assert.False(PieceTraits.CanFormHarmony(PieceType.Orchid));
        }

        [Fact]
        public void Accents_CannotHarmonize()
        {
            Assert.False(HarmonyRules.CanHarmonizeTypes(
                PieceType.Boat, PieceType.Boat, false, false));
            Assert.False(HarmonyRules.CanHarmonizeTypes(
                PieceType.Rock, PieceType.Jasmine, false, false));
        }

        [Fact]
        public void IsHarmony_RequiresSameSeatClearCardinalWheelPair()
        {
            int a = BoardCoords.ToCoordinate(0, 0);
            int b = BoardCoords.ToCoordinate(1, 0);

            Assert.True(HarmonyRules.IsHarmony(
                Seat.Host, Seat.Host, PieceType.Jasmine, PieceType.Lily, a, b, false, false));

            Assert.False(HarmonyRules.IsHarmony(
                Seat.Host, Seat.Opponent, PieceType.Jasmine, PieceType.Lily, a, b, false, false));

            Assert.False(HarmonyRules.IsHarmony(
                Seat.Host, Seat.Host, PieceType.Jasmine, PieceType.Jasmine, a, b, false, false));
        }

        [Fact]
        public void IsHarmony_AllowsUnlimitedClearCardinal()
        {
            int a = BoardCoords.ToCoordinate(0, 0);
            int far = BoardCoords.ToCoordinate(3, 0);

            Assert.True(HarmonyRules.IsHarmony(
                Seat.Host, Seat.Host, PieceType.Jasmine, PieceType.Lily, a, far, false, false));
        }

        [Fact]
        public void IsHarmony_RejectsDiagonalEvenWhenAdjacent()
        {
            int a = BoardCoords.ToCoordinate(0, 0);
            int diag = BoardCoords.ToCoordinate(1, 1);

            Assert.False(HarmonyRules.IsHarmony(
                Seat.Opponent, Seat.Opponent, PieceType.Jasmine, PieceType.Lily, a, diag, false, false));
            Assert.False(HarmonyRules.HasClearCardinalLine(
                new GridPos(0, 0), new GridPos(1, 1), isOccupiedAtGarden: null));
        }

        [Fact]
        public void IsHarmony_BlockedByOccupiedCellBetween()
        {
            int a = BoardCoords.ToCoordinate(0, 0);
            int mid = BoardCoords.ToCoordinate(1, 0);
            int b = BoardCoords.ToCoordinate(2, 0);
            var occupied = new HashSet<int> { mid };

            Assert.False(HarmonyRules.IsHarmony(
                Seat.Host, Seat.Host, PieceType.Jasmine, PieceType.Lily, a, b, false, false,
                c => occupied.Contains(c)));

            Assert.True(HarmonyRules.IsHarmony(
                Seat.Host, Seat.Host, PieceType.Jasmine, PieceType.Lily, a, b, false, false,
                c => false));
        }

        [Fact]
        public void IsHarmonyOnLiveIndices_UsesStride19MidMapping()
        {
            // Live mid neighbors: 180±1 on the mid row.
            int liveA = BoardCoords.LiveMiddleGateIndex - 1; // 179
            int liveB = BoardCoords.LiveMiddleGateIndex + 1; // 181

            // Mid occupied between them → blocked.
            Assert.False(HarmonyRules.IsHarmonyOnLiveIndices(
                Seat.Host, Seat.Host, PieceType.Jasmine, PieceType.Lily,
                liveA, liveB, false, false,
                isOccupiedLive: c => c == BoardCoords.LiveMiddleGateIndex));

            // Clear path when mid empty.
            Assert.True(HarmonyRules.IsHarmonyOnLiveIndices(
                Seat.Host, Seat.Host, PieceType.Jasmine, PieceType.Lily,
                liveA, liveB, false, false,
                isOccupiedLive: _ => false));
        }

        [Fact]
        public void IsHarmonyOnLiveIndices_BlockedWhenMidOccupied()
        {
            int liveA = BoardCoords.LiveMiddleGateIndex - 2;
            int liveB = BoardCoords.LiveMiddleGateIndex + 2;
            int mid = BoardCoords.LiveMiddleGateIndex;

            Assert.False(HarmonyRules.IsHarmonyOnLiveIndices(
                Seat.Host, Seat.Host, PieceType.Jasmine, PieceType.Lily,
                liveA, liveB, false, false,
                c => c == mid));
        }

        [Fact]
        public void IsDisharmony_UsesClashList_NotNonHarmonic()
        {
            Assert.True(HarmonyRules.IsDisharmony(
                Seat.Host, Seat.Opponent, PieceType.Jasmine, PieceType.Rose, false, false));

            Assert.False(HarmonyRules.IsDisharmony(
                Seat.Host, Seat.Opponent, PieceType.Jasmine, PieceType.Jade, false, false));

            Assert.False(HarmonyRules.IsDisharmony(
                Seat.Host, Seat.Opponent, PieceType.Jasmine, PieceType.Jasmine, false, false));

            Assert.False(HarmonyRules.IsDisharmony(
                Seat.Host, Seat.Host, PieceType.Jasmine, PieceType.Rose, false, false));
        }

        [Fact]
        public void Jasmine_ClashesWithOrchid()
        {
            Assert.True(HarmonyRules.IsDisharmony(
                Seat.Host, Seat.Opponent, PieceType.Jasmine, PieceType.Orchid, false, false));
        }

        [Fact]
        public void BloomingLotus_BlocksDisharmonyWithEnemyFlower()
        {
            Assert.False(HarmonyRules.IsDisharmony(
                Seat.Host, Seat.Opponent, PieceType.Lotus, PieceType.Lily,
                lotusABlooming: true, lotusBBlooming: false));
        }

        [Fact]
        public void PieceTraits_FlowerAndHarmonyFlags()
        {
            Assert.True(PieceTraits.IsFlower(PieceType.Orchid));
            Assert.True(PieceTraits.IsAccent(PieceType.Wheel));
            Assert.False(PieceTraits.CanFormHarmony(PieceType.Orchid));
            Assert.True(PieceTraits.BlocksHarmony(PieceType.Knotweed));
        }
    }
}
