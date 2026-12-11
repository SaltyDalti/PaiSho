using PaiSho.Pieces;

namespace PaiSho.Domain
{
    /// <summary>
    /// Pure local-match snapshot for pause/kill resume. No networking — Device-only.
    /// Coordinates use the live board encoding (BoardUtils / stride-19 gate space).
    /// </summary>
    public sealed class LocalMatchSnapshot
    {
        public const int CurrentSchemaVersion = 1;

        public int SchemaVersion = CurrentSchemaVersion;
        public bool AiEnabled;
        public bool HouseExtrasEnabled;
        public MatchPhase Phase = MatchPhase.Spring;
        public Seat CurrentSeat = Seat.Host;
        public int TurnNumber = 1;
        public bool TurnComplete;
        public bool PendingBonusMove;
        public int SpringPlacements;
        public int PlayTurnsCompleted;
        public int SeasonIndex;
        public int SeasonTurnCounter;
        public LocalMatchBoardPiece[] Board = System.Array.Empty<LocalMatchBoardPiece>();
        public LocalMatchSideState Host = new LocalMatchSideState();
        public LocalMatchSideState Opponent = new LocalMatchSideState();
        public LocalMatchCapture[] Captures = System.Array.Empty<LocalMatchCapture>();
        public int[] MovedCoordsThisTurn = System.Array.Empty<int>();
        public bool HostPlacedThisTurn;
        public bool OpponentPlacedThisTurn;
        public LocalMatchBoatCargo[] BoatCargo = System.Array.Empty<LocalMatchBoatCargo>();
    }

    public sealed class LocalMatchBoardPiece
    {
        public Seat Seat;
        public PieceType Type;
        public int Coord;
        public bool HasMovedSincePlaced;
        public bool HasMovedThisTurn;
        public bool IsNewThisTurn;
        public int TurnsSinceMoved;
        public int TurnsSinceHarmonized;
        public int WiltLevel;
        public bool IsGhost;
        public bool FreezeWiltNextTurn;
        public float BoardYawDegrees;
    }

    public sealed class LocalMatchSideState
    {
        public PieceType[] Reserve = System.Array.Empty<PieceType>();
        public PieceType[] Hand = System.Array.Empty<PieceType>();
        public PieceType[] OnHold = System.Array.Empty<PieceType>();
        public PieceType? SpringDraw;
        public int PlayTurns;
    }

    public sealed class LocalMatchCapture
    {
        public Seat Owner;
        public PieceType Type;
        public int Coord = -1;
        public Seat CapturedBy;
    }

    /// <summary>
    /// Loaded boat passengers are lifted off the board (coord -1), so cargo is stored by type/seat.
    /// </summary>
    public sealed class LocalMatchBoatCargo
    {
        public int BoatCoord;
        public Seat CargoSeat;
        public PieceType CargoType;
        public bool HasMovedSincePlaced;
        public float BoardYawDegrees;
    }
}
