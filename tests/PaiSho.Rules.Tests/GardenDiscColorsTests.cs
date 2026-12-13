using PaiSho.Domain;
using PaiSho.Pieces;
using Xunit;

namespace PaiSho.Rules.Tests
{
    public class GardenDiscColorsTests
    {
        [Theory]
        [InlineData(PieceType.Jasmine, GardenDiscClass.White, GardenDiscColors.WhiteHex)]
        [InlineData(PieceType.Lily, GardenDiscClass.White, GardenDiscColors.WhiteHex)]
        [InlineData(PieceType.Jade, GardenDiscClass.White, GardenDiscColors.WhiteHex)]
        [InlineData(PieceType.Rose, GardenDiscClass.Red, GardenDiscColors.RedHex)]
        [InlineData(PieceType.Chrysanthemum, GardenDiscClass.Red, GardenDiscColors.RedHex)]
        [InlineData(PieceType.Rhododendron, GardenDiscClass.Red, GardenDiscColors.RedHex)]
        [InlineData(PieceType.Boat, GardenDiscClass.AccentNeutral, GardenDiscColors.AccentNeutralHex)]
        [InlineData(PieceType.Rock, GardenDiscClass.AccentNeutral, GardenDiscColors.AccentNeutralHex)]
        [InlineData(PieceType.Knotweed, GardenDiscClass.AccentNeutral, GardenDiscColors.AccentNeutralHex)]
        [InlineData(PieceType.Wheel, GardenDiscClass.AccentNeutral, GardenDiscColors.AccentNeutralHex)]
        [InlineData(PieceType.Lotus, GardenDiscClass.SpecialSerene, GardenDiscColors.SpecialSereneHex)]
        [InlineData(PieceType.Orchid, GardenDiscClass.SpecialAggressor, GardenDiscColors.SpecialAggressorHex)]
        public void ClassAndHex_MatchFlowerFamilyTaxonomy(PieceType type, GardenDiscClass expectedClass, string expectedHex)
        {
            // Taxonomy / Colorblind Assist anchors only — disc bodies use HexForSeat.
            Assert.Equal(expectedClass, GardenDiscColors.ClassFor(type));
            Assert.Equal(expectedHex, GardenDiscColors.HexFor(type));
            Assert.Equal(expectedHex, GardenDiscColors.HexFor(expectedClass));
        }

        [Fact]
        public void ContractHexes_AreLockedAListAnchors()
        {
            Assert.Equal("#F4F0EA", GardenDiscColors.WhiteHex);
            Assert.Equal("#9E4A38", GardenDiscColors.RedHex);
            Assert.NotEqual(GardenDiscColors.RedHex, GardenDiscColors.AccentNeutralHex);
            Assert.NotEqual(GardenDiscColors.RedHex, GardenDiscColors.SpecialAggressorHex);
        }

        [Fact]
        public void HexForSeat_HostWhite_OpponentTerracotta()
        {
            Assert.Equal(GardenDiscColors.WhiteHex, GardenDiscColors.HexForSeat(Seat.Host));
            Assert.Equal(GardenDiscColors.RedHex, GardenDiscColors.HexForSeat(Seat.Opponent));
            Assert.NotEqual(
                GardenDiscColors.HexForSeat(Seat.Host),
                GardenDiscColors.HexForSeat(Seat.Opponent));
        }

        [Fact]
        public void SeatJersey_IsOwnerNotFlowerFamily()
        {
            // Disc body SoT is HexForSeat. Flower-family HexFor is taxonomy/assist only.
            Assert.NotEqual(GardenDiscColors.ClassFor(PieceType.Jasmine), GardenDiscColors.ClassFor(PieceType.Rose));

            // Host Rose disc body ≠ Rose-family taxonomy hex (would be terracotta-by-class).
            Assert.NotEqual(
                GardenDiscColors.HexForSeat(Seat.Host),
                GardenDiscColors.HexFor(PieceType.Rose));

            // Opponent Jasmine disc body ≠ Jasmine-family taxonomy hex (would be ceramic-by-class).
            Assert.NotEqual(
                GardenDiscColors.HexForSeat(Seat.Opponent),
                GardenDiscColors.HexFor(PieceType.Jasmine));

            // Seat jersey hexes stay Host ceramic / Opponent terracotta regardless of family.
            Assert.Equal(GardenDiscColors.WhiteHex, GardenDiscColors.HexForSeat(Seat.Host));
            Assert.Equal(GardenDiscColors.RedHex, GardenDiscColors.HexForSeat(Seat.Opponent));
        }

        [Theory]
        [InlineData("Terracotta Rough Red Earth", GardenDiscClass.White, false)]
        [InlineData("OpponentBody_Terracotta", GardenDiscClass.White, false)]
        [InlineData("WhiteGardenCeramic", GardenDiscClass.White, true)]
        [InlineData("white_garden_base", GardenDiscClass.White, true)]
        [InlineData("Terracotta Rough Red Earth", GardenDiscClass.Red, false)]
        [InlineData("RedGardenTerracotta", GardenDiscClass.Red, true)]
        [InlineData("AccentGlaze_Neutral", GardenDiscClass.AccentNeutral, true)]
        [InlineData("Terracotta Rough Red Earth", GardenDiscClass.AccentNeutral, false)]
        public void LooksLikeAuthoredClassAlbedo_RejectsSharedTerracotta(
            string materialName,
            GardenDiscClass gardenClass,
            bool expected)
        {
            Assert.Equal(expected, GardenDiscColors.LooksLikeAuthoredClassAlbedo(materialName, gardenClass));
        }

        [Theory]
        [InlineData(PieceType.Jasmine, GardenClassAssistMark.OpenRing)]
        [InlineData(PieceType.Lily, GardenClassAssistMark.OpenRing)]
        [InlineData(PieceType.Jade, GardenClassAssistMark.OpenRing)]
        [InlineData(PieceType.Lotus, GardenClassAssistMark.OpenRing)]
        [InlineData(PieceType.Rose, GardenClassAssistMark.HashBars)]
        [InlineData(PieceType.Chrysanthemum, GardenClassAssistMark.HashBars)]
        [InlineData(PieceType.Rhododendron, GardenClassAssistMark.HashBars)]
        [InlineData(PieceType.Boat, GardenClassAssistMark.SquareBadge)]
        [InlineData(PieceType.Rock, GardenClassAssistMark.SquareBadge)]
        [InlineData(PieceType.Wheel, GardenClassAssistMark.SquareBadge)]
        [InlineData(PieceType.Knotweed, GardenClassAssistMark.SquareBadge)]
        [InlineData(PieceType.Orchid, GardenClassAssistMark.DiamondBadge)]
        public void AssistMarkFor_IsNonHueClassStamp(PieceType type, GardenClassAssistMark expected)
        {
            Assert.Equal(expected, GardenDiscColors.AssistMarkFor(type));
            Assert.Equal(expected, GardenDiscColors.AssistMarkFor(GardenDiscColors.ClassFor(type)));
        }

        [Fact]
        public void AssistMarkFor_RedAndWhite_DifferWithoutHue()
        {
            Assert.NotEqual(
                GardenDiscColors.AssistMarkFor(GardenDiscClass.White),
                GardenDiscColors.AssistMarkFor(GardenDiscClass.Red));
            Assert.Equal(GardenClassAssistMark.OpenRing, GardenDiscColors.AssistMarkFor(GardenDiscClass.White));
            Assert.Equal(GardenClassAssistMark.HashBars, GardenDiscColors.AssistMarkFor(GardenDiscClass.Red));
        }
    }
}
