using PaiSho.Domain;
using PaiSho.Pieces;
using Xunit;

namespace PaiSho.Rules.Tests
{
    /// <summary>
    /// Locks Domain HarmonyRules type pairs to RULES.md / live wheel + clash lists.
    /// Geometry for IsHarmony is still Chebyshev-1 (not live clear cardinal LoS).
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
            // Live / RULES.md: Jasmine does not harmonize with Jasmine.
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
            // Live profiles list Lotus on every basic harmonic set (blooming expands further).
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
        public void IsHarmony_RequiresSameSeatAdjacentWheelPair()
        {
            int a = BoardCoords.ToCoordinate(0, 0);
            int b = BoardCoords.ToCoordinate(1, 0);

            Assert.True(HarmonyRules.IsHarmony(
                Seat.Host, Seat.Host, PieceType.Jasmine, PieceType.Lily, a, b, false, false));

            Assert.False(HarmonyRules.IsHarmony(
                Seat.Host, Seat.Opponent, PieceType.Jasmine, PieceType.Lily, a, b, false, false));

            Assert.False(HarmonyRules.IsHarmony(
                Seat.Host, Seat.Host, PieceType.Jasmine, PieceType.Jasmine, a, b, false, false));

            int far = BoardCoords.ToCoordinate(2, 0);
            Assert.False(HarmonyRules.IsHarmony(
                Seat.Host, Seat.Host, PieceType.Jasmine, PieceType.Lily, a, far, false, false));
        }

        [Fact]
        public void IsHarmony_AllowsDiagonalAdjacency_ForWheelPair()
        {
            // Geometry still Domain Chebyshev-1 (incl. diagonal); live uses clear cardinal only.
            int a = BoardCoords.ToCoordinate(0, 0);
            int diag = BoardCoords.ToCoordinate(1, 1);

            Assert.True(HarmonyRules.IsHarmony(
                Seat.Opponent, Seat.Opponent, PieceType.Jasmine, PieceType.Lily, a, diag, false, false));
        }

        [Fact]
        public void IsDisharmony_UsesClashList_NotNonHarmonic()
        {
            Assert.True(HarmonyRules.IsDisharmony(
                Seat.Host, Seat.Opponent, PieceType.Jasmine, PieceType.Rose, false, false));

            // Jasmine↔Jade are not clash partners (Jade clashes with Rhododendron/Orchid).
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
