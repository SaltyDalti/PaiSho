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
        public void MixedBorderCount_IncludesMidAxisAndGardenNeutralContacts()
        {
            GardenRules.GetDefaultGardens(out int[] light, out int[] dark);
            var lightSet = new System.Collections.Generic.HashSet<int>(light);
            lightSet.IntersectWith(dark);
            // 28 mid-axis + 28 orthogonal garden–neutral contact cells.
            Assert.Equal(56, lightSet.Count);
            foreach (int coordinate in lightSet)
            {
                Assert.Equal(GardenZone.Mixed, GardenRules.Classify(coordinate));
                Assert.True(GardenRules.AllowsFlowerColor(true, coordinate));
                Assert.True(GardenRules.AllowsFlowerColor(false, coordinate));
            }
        }

        /// <summary>
        /// Dalton: garden (x, z) — (1,7)…(7,1) on the NE light wedge are borders.
        /// Same encoding as the clickable map and BoardCoords.FromCoordinate / FromLiveIndex.
        /// </summary>
        [Theory]
        [InlineData(1, 7)]
        [InlineData(2, 6)]
        [InlineData(3, 5)]
        [InlineData(4, 4)]
        [InlineData(5, 3)]
        [InlineData(6, 2)]
        [InlineData(7, 1)]
        public void DaltonListedNeContactPoints_AreMixedBorders(int x, int z)
        {
            Assert.Equal(GardenZone.Mixed, GardenRules.ClassifyAt(x, z));
            Assert.True(GardenRules.AllowsFlowerColorAt(whiteFlower: true, x, z));
            Assert.True(GardenRules.AllowsFlowerColorAt(whiteFlower: false, x, z));

            int domain = BoardCoords.ToCoordinate(x, z);
            Assert.Equal(GardenZone.Mixed, GardenRules.ClassifyDomain(domain));
            Assert.True(GardenRules.AllowsFlowerColorDomain(true, domain));
            Assert.True(GardenRules.AllowsFlowerColorDomain(false, domain));
        }

        [Theory]
        [InlineData(-1, -7)]
        [InlineData(-2, -6)]
        [InlineData(-7, -1)]
        [InlineData(1, -7)]
        [InlineData(7, -1)]
        [InlineData(-1, 7)]
        [InlineData(-7, 1)]
        public void SymmetricGardenNeutralContacts_AreMixedBorders(int x, int z)
        {
            Assert.Equal(GardenZone.Mixed, GardenRules.ClassifyAt(x, z));
            Assert.True(GardenRules.AllowsFlowerColorAt(true, x, z));
            Assert.True(GardenRules.AllowsFlowerColorAt(false, x, z));
        }

        [Fact]
        public void EveryOrthogonalGardenNeutralContact_IsDualLegal()
        {
            int[] dx = { -1, 1, 0, 0 };
            int[] dz = { 0, 0, -1, 1 };

            foreach (int domain in BoardCoords.LegalPoints)
            {
                GridPos g = BoardCoords.FromCoordinate(domain);
                GardenZone zone = GardenRules.ClassifyAt(g.X, g.Z);
                if (zone != GardenZone.Light && zone != GardenZone.Dark)
                    continue;

                for (int i = 0; i < 4; i++)
                {
                    int nx = g.X + dx[i];
                    int nz = g.Z + dz[i];
                    int neighborDomain = BoardCoords.ToCoordinate(nx, nz);
                    if (!BoardCoords.IsValidPointCoordinate(neighborDomain))
                        continue;

                    GardenZone neighbor = GardenRules.ClassifyAt(nx, nz);
                    Assert.False(
                        neighbor == GardenZone.Neutral,
                        $"Exclusive {zone} ({g.X},{g.Z}) still touches Neutral ({nx},{nz}).");
                }
            }

            foreach (int domain in BoardCoords.LegalPoints)
            {
                GridPos g = BoardCoords.FromCoordinate(domain);
                if (GardenRules.ClassifyAt(g.X, g.Z) != GardenZone.Neutral)
                    continue;

                bool touchesExclusive = false;
                for (int i = 0; i < 4; i++)
                {
                    int neighborDomain = BoardCoords.ToCoordinate(g.X + dx[i], g.Z + dz[i]);
                    if (!BoardCoords.IsValidPointCoordinate(neighborDomain))
                        continue;
                    GardenZone neighbor = GardenRules.ClassifyDomain(neighborDomain);
                    if (neighbor == GardenZone.Light || neighbor == GardenZone.Dark)
                        touchesExclusive = true;
                }

                Assert.False(
                    touchesExclusive,
                    $"Neutral ({g.X},{g.Z}) still orthogonally touches an exclusive garden.");
                Assert.True(GardenRules.AllowsFlowerColorAt(true, g.X, g.Z));
                Assert.True(GardenRules.AllowsFlowerColorAt(false, g.X, g.Z));
            }
        }

        [Theory]
        // Interior light-only (does not orthogonally touch Neutral)
        [InlineData(65)]
        [InlineData(84)]
        [InlineData(201)]
        [InlineData(295)]
        public void LightOnly_AllowsWhite_NotRed(int coordinate)
        {
            Assert.Equal(GardenZone.Light, GardenRules.Classify(coordinate));
            Assert.True(GardenRules.IsWhiteOnly(coordinate));
            Assert.True(GardenRules.AllowsFlowerColor(whiteFlower: true, coordinate));
            Assert.False(GardenRules.AllowsFlowerColor(whiteFlower: false, coordinate));
        }

        [Theory]
        [InlineData(67)]
        [InlineData(86)]
        [InlineData(193)]
        [InlineData(273)]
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
        /// Dark-only 274/273 stay illegal for white flowers. Live 272 is the NW
        /// garden–neutral contact (−3,5) and is Mixed after the HJ-154 border rule.
        /// </summary>
        [Theory]
        [InlineData(274)]
        [InlineData(273)]
        public void JadeWestCorridor_DarkOnly_RejectsWhite(int coordinate)
        {
            Assert.Equal(GardenZone.Dark, GardenRules.Classify(coordinate));
            Assert.False(GardenRules.AllowsFlowerColor(whiteFlower: true, coordinate));
            Assert.True(GardenRules.AllowsFlowerColor(whiteFlower: false, coordinate));
        }

        [Theory]
        [InlineData(275)] // mixed mid-axis
        [InlineData(272)] // mixed garden–neutral contact (−3,5)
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
