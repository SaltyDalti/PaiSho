using PaiSho.Domain;
using PaiSho.Pieces;
using Xunit;

namespace PaiSho.Rules.Tests
{
    public class LocalMatchSnapshotTests
    {
        [Fact]
        public void RoundTrip_PreservesMidTurnHotseatState()
        {
            var original = BuildSampleSnapshot();

            string json = LocalMatchSnapshotCodec.Serialize(original);
            Assert.Contains("\"schemaVersion\":1", json);

            Assert.True(LocalMatchSnapshotCodec.TryDeserialize(json, out LocalMatchSnapshot restored, out string error), error);
            Assert.Equal(original.SchemaVersion, restored.SchemaVersion);
            Assert.False(restored.AiEnabled);
            Assert.Equal(MatchPhase.Play, restored.Phase);
            Assert.Equal(Seat.Opponent, restored.CurrentSeat);
            Assert.Equal(7, restored.TurnNumber);
            Assert.True(restored.TurnComplete);
            Assert.Equal(2, restored.Board.Length);
            Assert.Equal(PieceType.Jasmine, restored.Board[0].Type);
            Assert.Equal(180, restored.Board[0].Coord);
            Assert.True(restored.Board[0].HasMovedSincePlaced);
            Assert.Equal(PieceType.Rose, restored.Host.Hand[0]);
            Assert.Equal(PieceType.Lily, restored.Opponent.SpringDraw);
            Assert.Single(restored.Captures);
            Assert.Equal(PieceType.Rock, restored.Captures[0].Type);
            Assert.Equal(new[] { 180 }, restored.MovedCoordsThisTurn);
            Assert.True(restored.OpponentPlacedThisTurn);
            Assert.Single(restored.BoatCargo);
            Assert.Equal(PieceType.Jade, restored.BoatCargo[0].CargoType);
        }

        [Fact]
        public void Validate_RejectsEndedMatchAndBadSchema()
        {
            var ended = BuildSampleSnapshot();
            ended.Phase = MatchPhase.End;
            Assert.False(LocalMatchSnapshotCodec.TryValidate(ended, out string endedError));
            Assert.Equal("ended", endedError);

            var badSchema = BuildSampleSnapshot();
            badSchema.SchemaVersion = 99;
            Assert.False(LocalMatchSnapshotCodec.TryValidate(badSchema, out string schemaError));
            Assert.Equal("schemaVersion", schemaError);
        }

        [Fact]
        public void Validate_RejectsDuplicateBoardCoords()
        {
            var snapshot = BuildSampleSnapshot();
            snapshot.Board = new[]
            {
                new LocalMatchBoardPiece { Seat = Seat.Host, Type = PieceType.Jasmine, Coord = 100 },
                new LocalMatchBoardPiece { Seat = Seat.Opponent, Type = PieceType.Rose, Coord = 100 }
            };

            Assert.False(LocalMatchSnapshotCodec.TryValidate(snapshot, out string error));
            Assert.Equal("duplicate coord", error);
        }

        [Fact]
        public void Deserialize_RejectsGarbage()
        {
            Assert.False(LocalMatchSnapshotCodec.TryDeserialize("{not-json", out _, out _));
            Assert.False(LocalMatchSnapshotCodec.TryDeserialize("", out _, out _));
        }

        private static LocalMatchSnapshot BuildSampleSnapshot()
        {
            return new LocalMatchSnapshot
            {
                SchemaVersion = LocalMatchSnapshot.CurrentSchemaVersion,
                AiEnabled = false,
                HouseExtrasEnabled = false,
                Phase = MatchPhase.Play,
                CurrentSeat = Seat.Opponent,
                TurnNumber = 7,
                TurnComplete = true,
                PendingBonusMove = false,
                SpringPlacements = 6,
                PlayTurnsCompleted = 4,
                SeasonIndex = 0,
                SeasonTurnCounter = 0,
                HostPlacedThisTurn = false,
                OpponentPlacedThisTurn = true,
                Board = new[]
                {
                    new LocalMatchBoardPiece
                    {
                        Seat = Seat.Host,
                        Type = PieceType.Jasmine,
                        Coord = 180,
                        HasMovedSincePlaced = true,
                        HasMovedThisTurn = true,
                        BoardYawDegrees = 45.5f
                    },
                    new LocalMatchBoardPiece
                    {
                        Seat = Seat.Opponent,
                        Type = PieceType.Boat,
                        Coord = 200,
                        HasMovedSincePlaced = true
                    }
                },
                Host = new LocalMatchSideState
                {
                    Reserve = new[] { PieceType.Lotus, PieceType.Orchid },
                    Hand = new[] { PieceType.Rose, PieceType.Lily },
                    OnHold = new[] { PieceType.Wheel },
                    PlayTurns = 2
                },
                Opponent = new LocalMatchSideState
                {
                    Reserve = new[] { PieceType.Rock },
                    Hand = new[] { PieceType.Chrysanthemum },
                    SpringDraw = PieceType.Lily,
                    PlayTurns = 2
                },
                Captures = new[]
                {
                    new LocalMatchCapture
                    {
                        Owner = Seat.Opponent,
                        Type = PieceType.Rock,
                        Coord = 150,
                        CapturedBy = Seat.Host
                    }
                },
                MovedCoordsThisTurn = new[] { 180 },
                BoatCargo = new[]
                {
                    new LocalMatchBoatCargo
                    {
                        BoatCoord = 200,
                        CargoSeat = Seat.Opponent,
                        CargoType = PieceType.Jade,
                        HasMovedSincePlaced = true,
                        BoardYawDegrees = 12f
                    }
                }
            };
        }
    }
}
