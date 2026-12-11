using PaiSho.Domain;
using Xunit;

namespace PaiSho.Rules.Tests
{
    public class BoardGardenColorsTests
    {
        [Fact]
        public void ContractHexes_AreLockedPhoneSilhouetteAnchors()
        {
            Assert.Equal("#EDD9A8", BoardGardenColors.LightHex);
            Assert.Equal("#4A2C18", BoardGardenColors.DarkHex);
            Assert.Equal("#D8C08A", BoardGardenColors.NeutralHex);
            Assert.Equal("#3E2818", BoardGardenColors.PortHex);
            Assert.Equal("#2E1C12", BoardGardenColors.GateHex);
            Assert.Equal("#9A6B45", BoardGardenColors.StandHex);
        }

        [Fact]
        public void LightVsDark_SeparatesAtPhoneDistanceLuminance()
        {
            float delta = BoardGardenColors.LightDarkLuminanceDelta();
            Assert.True(
                delta >= BoardGardenColors.MinLightDarkLuminanceDelta,
                $"Expected light−dark luminance ≥ {BoardGardenColors.MinLightDarkLuminanceDelta:F2}, got {delta:F3}");
        }

        [Fact]
        public void Neutral_SitsBetweenLightAndDark()
        {
            float light = BoardGardenColors.LuminanceOfHex(BoardGardenColors.LightHex);
            float dark = BoardGardenColors.LuminanceOfHex(BoardGardenColors.DarkHex);
            float neutral = BoardGardenColors.LuminanceOfHex(BoardGardenColors.NeutralHex);

            Assert.True(neutral < light, "Neutral path should sit under light garden hinoki");
            Assert.True(neutral > dark, "Neutral path should sit above dark garden oak");
        }

        [Fact]
        public void PortAndGate_AreDarkerThanNeutralPath()
        {
            float neutral = BoardGardenColors.LuminanceOfHex(BoardGardenColors.NeutralHex);
            float port = BoardGardenColors.LuminanceOfHex(BoardGardenColors.PortHex);
            float gate = BoardGardenColors.LuminanceOfHex(BoardGardenColors.GateHex);

            Assert.True(port < neutral);
            Assert.True(gate <= port + 0.02f);
        }
    }
}
