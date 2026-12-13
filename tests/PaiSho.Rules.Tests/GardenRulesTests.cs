using PaiSho.Domain;
using Xunit;

namespace PaiSho.Rules.Tests
{
    public class GardenRulesTests
    {
        // Full mid-axis Mixed border set (live mid=180). Dual-legal for light and dark flowers.
        [Theory]
        [InlineData(47)]
        [InlineData(66)]
        [InlineData(85)]
        [InlineData(104)]
        [InlineData(123)]
        [InlineData(142)]
        [InlineData(161)]
        [InlineData(173)]
        [InlineData(174)]
        [InlineData(175)]
        [InlineData(176)]
        [InlineData(177)]
        [InlineData(178)]
        [InlineData(179)]
        [InlineData(181)]
        [InlineData(182)]
        [InlineData(183)]
        [InlineData(184)]
        [InlineData(185)]
        [InlineData(186)]
        [InlineData(187)]
        [InlineData(199)]
        [InlineData(218)]
        [InlineData(237)]
        [InlineData(256)]
        [InlineData(275)]
        [InlineData(294)]
        [InlineData(313)]
        public void MixedBorders_AreDualLegal(int coordinate)
        {
            Assert.Equal(GardenZone.Mixed, GardenRules.Classify(coordinate));
            Assert.True(GardenRules.AllowsFlowerColor(whiteFlower: true, coordinate));
            Assert.True(GardenRules.AllowsFlowerColor(whiteFlower: false, coordinate));
        }

        [Theory]
        [InlineData(0, -7)]
        [InlineData(0, -3)]
        [InlineData(-1, 0)]
        [InlineData(3, 0)]
        [InlineData(7, 0)]
        [InlineData(0, 5)]
        [InlineData(0, 7)]
        public void MixedBorders_DomainStride20_AreDualLegal(int x, int z)
        {
            Assert.Equal(GardenZone.Mixed, GardenRules.ClassifyAt(x, z));
            int domain = BoardCoords.ToCoordinate(x, z);
            Assert.Equal(GardenZone.Mixed, GardenRules.ClassifyDomain(domain));
            Assert.True(GardenRules.AllowsFlowerColorAt(whiteFlower: true, x, z));
            Assert.True(GardenRules.AllowsFlowerColorAt(whiteFlower: false, x, z));
            Assert.True(GardenRules.AllowsFlowerColorDomain(whiteFlower: true, domain));
            Assert.True(GardenRules.AllowsFlowerColorDomain(whiteFlower: false, domain));
        }

        [Fact]
        public void MixedBorderCount_IsTwentyEight()
        {
            GardenRules.GetDefaultGardens(out int[] light, out int[] dark);
            var lightSet = new System.Collections.Generic.HashSet<int>(light);
            lightSet.IntersectWith(dark);
            Assert.Equal(28, lightSet.Count);
            foreach (int coordinate in lightSet)
            {
                Assert.Equal(GardenZone.Mixed, GardenRules.Classify(coordinate));
                Assert.True(GardenRules.AllowsFlowerColor(true, coordinate));
                Assert.True(GardenRules.AllowsFlowerColor(false, coordinate));
            }
        }

        [Theory]
        // Outer-diagonal light cells that previously inherited Neutral (dual) via NeutralGardenBorder.
        [InlineData(46)]
        [InlineData(64)]
        [InlineData(154)]
        [InlineData(206)]
        [InlineData(314)]
        // Interior light-only adjacent to mixed
        [InlineData(65)]
        [InlineData(84)]
        public void LightOnly_AllowsWhite_NotRed(int coordinate)
        {
            Assert.Equal(GardenZone.Light, GardenRules.Classify(coordinate));
            Assert.True(GardenRules.IsWhiteOnly(coordinate));
            Assert.True(GardenRules.AllowsFlowerColor(whiteFlower: true, coordinate));
            Assert.False(GardenRules.AllowsFlowerColor(whiteFlower: false, coordinate));
        }

        [Theory]
        [InlineData(48)]
        [InlineData(68)]
        [InlineData(168)]
        [InlineData(192)]
        [InlineData(312)]
        [InlineData(67)]
        [InlineData(86)]
        public void DarkOnly_AllowsRed_NotWhite(int coordinate)
        {
            Assert.Equal(GardenZone.Dark, GardenRules.Classify(coordinate));
            Assert.True(GardenRules.IsRedOnly(coordinate));
            Assert.True(GardenRules.AllowsFlowerColor(whiteFlower: false, coordinate));
            Assert.False(GardenRules.AllowsFlowerColor(whiteFlower: true, coordinate));
        }

        [Fact]
        public void PointsTouchingMixed_DoNotInheritDualLegality()
        {
            // 66 is mixed; 65 (light) and 67 (dark) touch it and must stay exclusive.
            Assert.Equal(GardenZone.Mixed, GardenRules.Classify(66));
            Assert.Equal(GardenZone.Light, GardenRules.Classify(65));
            Assert.Equal(GardenZone.Dark, GardenRules.Classify(67));

            Assert.False(GardenRules.AllowsFlowerColor(whiteFlower: false, 65));
            Assert.False(GardenRules.AllowsFlowerColor(whiteFlower: true, 67));
        }

        [Theory]
        [InlineData(GardenRules.SouthGate)]
        [InlineData(GardenRules.MiddleGate)]
        [InlineData(GardenRules.NorthGate)]
        public void Ports_RejectBothFlowerColors(int coordinate)
        {
            Assert.Equal(GardenZone.Port, GardenRules.Classify(coordinate));
            Assert.False(GardenRules.AllowsFlowerColor(whiteFlower: true, coordinate));
            Assert.False(GardenRules.AllowsFlowerColor(whiteFlower: false, coordinate));
        }

        [Fact]
        public void OpenNeutral_AllowsBothColors()
        {
            // Legal diamond cell in neither garden set (not a port).
            const int coordinate = 26;
            Assert.Equal(GardenZone.Neutral, GardenRules.Classify(coordinate));
            Assert.True(GardenRules.AllowsFlowerColor(whiteFlower: true, coordinate));
            Assert.True(GardenRules.AllowsFlowerColor(whiteFlower: false, coordinate));
        }

        /// <summary>
        /// HJ-152 smoke: Host Jade on mixed 275 walking west toward neutral 271.
        /// Dark-only 274/273/272 are geometrically on the ortho path but illegal landings
        /// for white flowers — live must toast garden, not generic "can't reach".
        /// </summary>
        [Theory]
        [InlineData(274)]
        [InlineData(273)]
        [InlineData(272)]
        public void JadeWestCorridor_DarkOnly_RejectsWhite(int coordinate)
        {
            Assert.Equal(GardenZone.Dark, GardenRules.Classify(coordinate));
            Assert.False(GardenRules.AllowsFlowerColor(whiteFlower: true, coordinate));
            Assert.True(GardenRules.AllowsFlowerColor(whiteFlower: false, coordinate));
        }

        [Theory]
        [InlineData(275)] // mixed mid-axis
        [InlineData(271)] // neutral beyond dark corridor
        [InlineData(270)]
        public void JadeWestCorridor_MixedOrNeutral_AllowsWhite(int coordinate)
        {
            GardenZone zone = GardenRules.Classify(coordinate);
            Assert.True(zone == GardenZone.Mixed || zone == GardenZone.Neutral, zone.ToString());
            Assert.True(GardenRules.AllowsFlowerColor(whiteFlower: true, coordinate));
        }
    }
}
