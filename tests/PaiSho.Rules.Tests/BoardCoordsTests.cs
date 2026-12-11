using System.Collections.Generic;
using PaiSho.Domain;
using Xunit;

namespace PaiSho.Rules.Tests
{
    public class BoardCoordsTests
    {
        [Fact]
        public void Center_IsZeroZeroEncoding()
        {
            Assert.Equal(BoardCoords.ToCoordinate(0, 0), BoardCoords.CenterPortCoordinate);
            Assert.Equal(new GridPos(0, 0), BoardCoords.FromCoordinate(BoardCoords.CenterPortCoordinate));
        }

        [Theory]
        [InlineData(0, 0, true)]
        [InlineData(9, 0, true)]
        [InlineData(0, 9, true)]
        [InlineData(9, 3, true)]   // manhattan 12
        [InlineData(9, 4, false)]  // manhattan 13 — outside garden shape
        [InlineData(10, 0, false)] // outside bounding box
        public void LegalPoints_MatchGardenShape(int x, int z, bool expected)
        {
            int coord = BoardCoords.ToCoordinate(x, z);
            Assert.Equal(expected, BoardCoords.IsValidPointCoordinate(coord));
        }

        [Fact]
        public void RoundTrip_Coordinates()
        {
            for (int x = -9; x <= 9; x++)
            {
                for (int z = -9; z <= 9; z++)
                {
                    int coord = BoardCoords.ToCoordinate(x, z);
                    GridPos back = BoardCoords.FromCoordinate(coord);
                    Assert.Equal(x, back.X);
                    Assert.Equal(z, back.Z);
                }
            }
        }

        [Fact]
        public void CoordStride_IsTwenty_NotBoardWidth()
        {
            Assert.Equal(20, BoardCoords.CoordStride);
            Assert.Equal(19, BoardCoords.BoardWidth);
        }

        [Fact]
        public void LiveMiddleGate_IsOneEighty_DomainCenter_IsOneEightyNine()
        {
            // Same garden (0,0); different integer encodings. Do not drop Domain
            // coords onto BoardManager without DomainToLiveIndex.
            Assert.Equal(180, BoardCoords.LiveMiddleGateIndex);
            Assert.Equal(189, BoardCoords.CenterPortCoordinate);
            Assert.Equal(180, BoardCoords.ToLiveIndex(0, 0));
            Assert.Equal(189, BoardCoords.ToCoordinate(0, 0));
        }

        [Fact]
        public void DomainAndLive_RoundTrip_AtCenterAndCardinals()
        {
            Assert.Equal(180, BoardCoords.DomainToLiveIndex(BoardCoords.CenterPortCoordinate));
            Assert.Equal(189, BoardCoords.LiveIndexToDomain(BoardCoords.LiveMiddleGateIndex));

            int[] liveCardinals = { 180 - 19, 180 + 19, 180 - 1, 180 + 1 };
            foreach (int live in liveCardinals)
            {
                int domain = BoardCoords.LiveIndexToDomain(live);
                Assert.Equal(live, BoardCoords.DomainToLiveIndex(domain));
            }
        }

        [Fact]
        public void DomainLegalDiamond_RoundTripsThroughLiveIndex()
        {
            // Every Domain garden point must survive Domain→live→Domain without drift.
            // This is the PR #60 honesty bridge: never drop stride-20 ints onto BoardManager.
            foreach (int domain in BoardCoords.LegalPoints)
            {
                int live = BoardCoords.DomainToLiveIndex(domain);
                Assert.Equal(domain, BoardCoords.LiveIndexToDomain(live));

                GridPos g = BoardCoords.FromCoordinate(domain);
                Assert.Equal(BoardCoords.ToLiveIndex(g.X, g.Z), live);
            }
        }

        [Fact]
        public void DomainCenter_IsNotLiveMiddleGateInteger()
        {
            // Live painted band for mid row is 171 < i < 189, so Domain center 189 is
            // not a live piece key. Mixing encodings is a silent miss.
            Assert.NotEqual(BoardCoords.CenterPortCoordinate, BoardCoords.LiveMiddleGateIndex);
            Assert.Equal(189, BoardCoords.CenterPortCoordinate);
            Assert.False(171 < BoardCoords.CenterPortCoordinate && BoardCoords.CenterPortCoordinate < 189);
            Assert.True(171 < BoardCoords.LiveMiddleGateIndex && BoardCoords.LiveMiddleGateIndex < 189);
        }

        [Fact]
        public void OrthoNeighborsOfDomainCenter_MapToLiveCardinalsOfMiddleGate()
        {
            var expectedLive = new HashSet<int>
            {
                BoardCoords.LiveMiddleGateIndex - BoardCoords.BoardWidth,
                BoardCoords.LiveMiddleGateIndex + BoardCoords.BoardWidth,
                BoardCoords.LiveMiddleGateIndex - 1,
                BoardCoords.LiveMiddleGateIndex + 1,
            };

            List<int> domainOrtho = BoardCoords.GetOrthogonalNeighbors(BoardCoords.CenterPortCoordinate);
            Assert.Equal(4, domainOrtho.Count);

            var liveFromDomain = new HashSet<int>();
            foreach (int domain in domainOrtho)
                liveFromDomain.Add(BoardCoords.DomainToLiveIndex(domain));

            Assert.Equal(expectedLive, liveFromDomain);
        }

        [Fact]
        public void GardenRulesPorts_MatchLiveMiddleGateBridge()
        {
            // GardenRules speaks live mid=180 ints; BoardCoords center is Domain 189.
            Assert.Equal(GardenRules.MiddleGate, BoardCoords.LiveMiddleGateIndex);
            Assert.True(GardenRules.IsPort(BoardCoords.LiveMiddleGateIndex));
            Assert.False(GardenRules.IsPort(BoardCoords.CenterPortCoordinate));
        }

        [Fact]
        public void Neighbors_OfCenter_AreEightLegalPoints()
        {
            List<int> neighbors = BoardCoords.GetNeighbors(BoardCoords.CenterPortCoordinate);
            Assert.Equal(8, neighbors.Count);
            Assert.All(neighbors, n => Assert.True(BoardCoords.IsValidPointCoordinate(n)));
        }
    }
}
