using System;
using PaiSho.Pieces;

namespace PaiSho.Domain
{
    public enum PlacementDenyReason
    {
        None = 0,
        InvalidCoordinate,
        Occupied,
        WrongPhase,
        WrongOpeningFlower,
        PieceNotInReserve,
        WrongSide,
        WrongGarden,
        WrongPort,
        HoldNotReleased,
        WrongAccentSite
    }

    public readonly struct PlacementIntent
    {
        public MatchPhase Phase { get; }
        public Seat Seat { get; }
        public PieceType Type { get; }
        public int Coordinate { get; }
        public bool HasReserveAvailable { get; }
        /// <summary>True after hold release (3 finished Play turns) — Lotus / Orchid.</summary>
        public bool SpecialTilesUnlocked { get; }

        public PlacementIntent(
            MatchPhase phase,
            Seat seat,
            PieceType type,
            int coordinate,
            bool hasReserveAvailable)
            : this(phase, seat, type, coordinate, hasReserveAvailable, specialTilesUnlocked: false)
        {
        }

        public PlacementIntent(
            MatchPhase phase,
            Seat seat,
            PieceType type,
            int coordinate,
            bool hasReserveAvailable,
            bool specialTilesUnlocked)
        {
            Phase = phase;
            Seat = seat;
            Type = type;
            Coordinate = coordinate;
            HasReserveAvailable = hasReserveAvailable;
            SpecialTilesUnlocked = specialTilesUnlocked;
        }
    }

    public readonly struct PlacementResult
    {
        public bool IsAllowed { get; }
        public PlacementDenyReason Reason { get; }

        private PlacementResult(bool allowed, PlacementDenyReason reason)
        {
            IsAllowed = allowed;
            Reason = reason;
        }

        public static PlacementResult Allow() => new PlacementResult(true, PlacementDenyReason.None);

        public static PlacementResult Deny(PlacementDenyReason reason) =>
            new PlacementResult(false, reason);
    }

    /// <summary>
    /// Deterministic placement legality (RULES.md / live PlacementValidator + PieceRules).
    /// Spring: any basic flower, own side, GardenRules color (live mid=180 ints).
    /// Play: basic flowers enter via designated ports; accents by site; Lotus/Orchid after hold.
    /// Occupancy is injected for Unity/tests.
    /// </summary>
    public static class PlacementRules
    {
        public const int LiveBoardStride = 19;
        public const int TurnsBeforeHoldRelease = 3;

        public static PieceType GetOpeningFlower(Seat seat) =>
            seat == Seat.Host ? PieceType.Jasmine : PieceType.Rose;

        public static int HomePort(Seat seat) =>
            seat == Seat.Host ? GardenRules.SouthGate : GardenRules.NorthGate;

        public static int ForeignPort(Seat seat) =>
            seat == Seat.Host ? GardenRules.NorthGate : GardenRules.SouthGate;

        /// <summary>
        /// Host plays from negative Z (encoded rows 0..8); Opponent from positive Z (10..18).
        /// Row 9 is the center line (z = 0) and is neither side.
        /// </summary>
        public static bool IsOnOpponentSide(int coordinate, Seat seat)
        {
            int row = SideRow(coordinate);
            if (seat == Seat.Host)
                return row > 9;
            return row < 9;
        }

        /// <summary>Own half only — center row is neither side (spring / Lotus).</summary>
        public static bool IsOnOwnSide(int coordinate, Seat seat)
        {
            int row = SideRow(coordinate);
            if (row == 9)
                return false;
            return !IsOnOpponentSide(coordinate, seat);
        }

        public static bool IsBasicFlower(PieceType type) =>
            type == PieceType.Jasmine
            || type == PieceType.Rose
            || type == PieceType.Lily
            || type == PieceType.Jade
            || type == PieceType.Chrysanthemum
            || type == PieceType.Rhododendron;

        public static bool IsSpecialFlower(PieceType type) =>
            type == PieceType.Lotus || type == PieceType.Orchid;

        public static bool IsWhiteFlower(PieceType type) =>
            type == PieceType.Jasmine || type == PieceType.Lily || type == PieceType.Jade;

        public static bool IsRedFlower(PieceType type) =>
            type == PieceType.Rose
            || type == PieceType.Chrysanthemum
            || type == PieceType.Rhododendron;

        /// <summary>
        /// Live-index port entry (RULES.md / PieceRules.IsValidPortEntry).
        /// Coordinate may be live mid=180 or Domain stride-20 — normalized via BoardCoords bridge.
        /// </summary>
        public static bool IsValidPortEntry(Seat seat, PieceType type, int coordinate)
        {
            int live = ToLiveIndex(coordinate);
            if (!GardenRules.IsPort(live))
                return false;

            return type switch
            {
                PieceType.Jasmine => live == HomePort(seat),
                PieceType.Rose => live == ForeignPort(seat),
                PieceType.Lily or PieceType.Chrysanthemum =>
                    live == GardenRules.EastGate || live == GardenRules.WestGate,
                PieceType.Jade or PieceType.Rhododendron => live == GardenRules.MiddleGate,
                _ => false
            };
        }

        public static bool IsAwayFromPorts(int coordinate)
        {
            int live = ToLiveIndex(coordinate);
            if (GardenRules.IsPort(live))
                return false;

            foreach (int neighbor in LiveAdjacent(live))
            {
                if (GardenRules.IsPort(neighbor))
                    return false;
            }

            return true;
        }

        public static bool IsNeutralGarden(int coordinate) =>
            GardenRules.Classify(ToLiveIndex(coordinate)) == GardenZone.Neutral;

        public static bool IsColoredGarden(int coordinate)
        {
            GardenZone zone = GardenRules.Classify(ToLiveIndex(coordinate));
            return zone == GardenZone.Light
                || zone == GardenZone.Dark
                || zone == GardenZone.Mixed;
        }

        public static bool IsEmptyLegalPoint(int coordinate, Func<int, bool> isOccupied)
        {
            if (isOccupied == null)
                throw new ArgumentNullException(nameof(isOccupied));

            return BoardCoords.IsValidPointCoordinate(coordinate) && !isOccupied(coordinate);
        }

        public static PlacementResult Evaluate(PlacementIntent intent, Func<int, bool> isOccupied)
        {
            if (isOccupied == null)
                throw new ArgumentNullException(nameof(isOccupied));

            if (intent.Phase == MatchPhase.End)
                return PlacementResult.Deny(PlacementDenyReason.WrongPhase);

            if (intent.Phase == MatchPhase.Spring)
                return EvaluateSpring(intent, isOccupied);

            return EvaluatePlay(intent, isOccupied);
        }

        private static PlacementResult EvaluatePlay(PlacementIntent intent, Func<int, bool> isOccupied)
        {
            if (!IsPlayLegalCoordinate(intent.Coordinate))
                return PlacementResult.Deny(PlacementDenyReason.InvalidCoordinate);

            if (isOccupied(intent.Coordinate))
                return PlacementResult.Deny(PlacementDenyReason.Occupied);

            if (!intent.HasReserveAvailable)
                return PlacementResult.Deny(PlacementDenyReason.PieceNotInReserve);

            if (IsBasicFlower(intent.Type))
            {
                if (!IsValidPortEntry(intent.Seat, intent.Type, intent.Coordinate))
                    return PlacementResult.Deny(PlacementDenyReason.WrongPort);
                return PlacementResult.Allow();
            }

            if (PieceTraits.IsAccent(intent.Type))
                return EvaluateAccent(intent);

            if (IsSpecialFlower(intent.Type))
                return EvaluateSpecialFlower(intent);

            return PlacementResult.Deny(PlacementDenyReason.WrongOpeningFlower);
        }

        private static PlacementResult EvaluateAccent(PlacementIntent intent)
        {
            int live = ToLiveIndex(intent.Coordinate);

            return intent.Type switch
            {
                PieceType.Knotweed when !IsAwayFromPorts(intent.Coordinate) =>
                    PlacementResult.Deny(PlacementDenyReason.WrongAccentSite),
                PieceType.Wheel when !IsNeutralGarden(intent.Coordinate) =>
                    PlacementResult.Deny(PlacementDenyReason.WrongAccentSite),
                PieceType.Boat when GardenRules.IsPort(live) || !IsColoredGarden(intent.Coordinate) =>
                    PlacementResult.Deny(PlacementDenyReason.WrongAccentSite),
                // Rock: any empty legal point (live CanPlace allows ports).
                PieceType.Rock => PlacementResult.Allow(),
                PieceType.Knotweed or PieceType.Wheel or PieceType.Boat => PlacementResult.Allow(),
                _ => PlacementResult.Deny(PlacementDenyReason.WrongAccentSite)
            };
        }

        private static PlacementResult EvaluateSpecialFlower(PlacementIntent intent)
        {
            if (!intent.SpecialTilesUnlocked)
                return PlacementResult.Deny(PlacementDenyReason.HoldNotReleased);

            if (GardenRules.IsPort(ToLiveIndex(intent.Coordinate)))
                return PlacementResult.Deny(PlacementDenyReason.WrongPort);

            if (intent.Type == PieceType.Lotus)
            {
                if (!IsOnOwnSide(intent.Coordinate, intent.Seat))
                    return PlacementResult.Deny(PlacementDenyReason.WrongSide);
                return PlacementResult.Allow();
            }

            if (intent.Type == PieceType.Orchid)
            {
                if (!IsOnOpponentSide(intent.Coordinate, intent.Seat))
                    return PlacementResult.Deny(PlacementDenyReason.WrongSide);
                return PlacementResult.Allow();
            }

            return PlacementResult.Deny(PlacementDenyReason.WrongOpeningFlower);
        }

        private static PlacementResult EvaluateSpring(PlacementIntent intent, Func<int, bool> isOccupied)
        {
            // Spring accepts live mid=180 garden cells (BoardUtils) or Domain stride-20 points.
            bool livePoint = IsLiveBoardCoordinate(intent.Coordinate);
            bool domainPoint = BoardCoords.IsValidPointCoordinate(intent.Coordinate);
            if (!livePoint && !domainPoint)
                return PlacementResult.Deny(PlacementDenyReason.InvalidCoordinate);

            if (isOccupied(intent.Coordinate))
                return PlacementResult.Deny(PlacementDenyReason.Occupied);

            // RULES.md: any basic flower drawn in spring — not only the seat's ceremonial opener.
            if (!IsBasicFlower(intent.Type))
                return PlacementResult.Deny(PlacementDenyReason.WrongOpeningFlower);

            if (!IsOnOwnSide(intent.Coordinate, intent.Seat))
                return PlacementResult.Deny(PlacementDenyReason.WrongSide);

            bool white = IsWhiteFlower(intent.Type);
            if (!GardenRules.AllowsFlowerColor(white, intent.Coordinate))
                return PlacementResult.Deny(PlacementDenyReason.WrongGarden);

            return PlacementResult.Allow();
        }

        /// <summary>
        /// Map Domain stride-20 or live mid=180 ints to live port/garden indices.
        /// </summary>
        public static int ToLiveIndex(int coordinate)
        {
            if (IsLiveBoardCoordinate(coordinate))
                return coordinate;

            if (BoardCoords.IsValidPointCoordinate(coordinate))
                return BoardCoords.DomainToLiveIndex(coordinate);

            return coordinate;
        }

        private static bool IsPlayLegalCoordinate(int coordinate)
        {
            if (IsLiveBoardCoordinate(coordinate))
                return true;
            return BoardCoords.IsValidPointCoordinate(coordinate);
        }

        /// <summary>
        /// Live painted board (mid=180) uses stride 19 for side-of-board. Domain BoardCoords
        /// points that are not on that diamond keep stride 20.
        /// </summary>
        private static int SideRow(int coordinate) =>
            IsLiveBoardCoordinate(coordinate)
                ? coordinate / LiveBoardStride
                : coordinate / BoardCoords.CoordStride;

        private static bool IsLiveBoardCoordinate(int coordinate)
        {
            if (GardenRules.IsPort(coordinate))
                return true;
            if (GardenRules.Classify(coordinate) != GardenZone.Neutral)
                return true;
            return IsLiveLegalDiamond(coordinate);
        }

        private static System.Collections.Generic.IEnumerable<int> LiveAdjacent(int live)
        {
            int[] offsets =
            {
                -1, 1, -LiveBoardStride, LiveBoardStride,
                -(LiveBoardStride + 1), -(LiveBoardStride - 1),
                LiveBoardStride + 1, LiveBoardStride - 1
            };

            int row = live / LiveBoardStride;
            int col = live % LiveBoardStride;
            foreach (int offset in offsets)
            {
                int n = live + offset;
                if (n < 0 || n >= LiveBoardStride * LiveBoardStride)
                    continue;
                int nr = n / LiveBoardStride;
                int nc = n % LiveBoardStride;
                if (Math.Abs(nr - row) > 1 || Math.Abs(nc - col) > 1)
                    continue;
                yield return n;
            }
        }

        /// <summary>
        /// Live board diamond (BoardUtils LegalPoints ranges) — spring garden tests can speak
        /// mid=180 integers without a stride converter.
        /// </summary>
        private static bool IsLiveLegalDiamond(int coordinate)
        {
            if (coordinate < 0 || coordinate >= LiveBoardStride * LiveBoardStride)
                return false;
            return (24 < coordinate && coordinate < 32)
                || (41 < coordinate && coordinate < 53)
                || (59 < coordinate && coordinate < 73)
                || (77 < coordinate && coordinate < 93)
                || (96 < coordinate && coordinate < 112)
                || (114 < coordinate && coordinate < 132)
                || (133 < coordinate && coordinate < 151)
                || (152 < coordinate && coordinate < 170)
                || (171 < coordinate && coordinate < 189)
                || (190 < coordinate && coordinate < 208)
                || (209 < coordinate && coordinate < 227)
                || (228 < coordinate && coordinate < 246)
                || (248 < coordinate && coordinate < 264)
                || (267 < coordinate && coordinate < 283)
                || (287 < coordinate && coordinate < 301)
                || (307 < coordinate && coordinate < 319)
                || (328 < coordinate && coordinate < 336);
        }
    }
}
