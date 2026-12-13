using System.Collections.Generic;
using PaiSho.Board;
using PaiSho.Domain;
using PaiSho.Pieces;

namespace PaiSho.Game
{
    public static class LegalMoveCalculator
    {
        private static readonly int[] SlideVectors = { -BoardUtils.GridSize, BoardUtils.GridSize, -1, 1 };
        private static readonly int[] NorthSouth = { -BoardUtils.GridSize, BoardUtils.GridSize };
        private static readonly int[] EastWest = { -1, 1 };

        private const int UnlimitedRange = 64;

        /// <summary>
        /// Basic Pai Sho (IPSA): White Flowers may not end in Red (dark) gardens;
        /// Red Flowers may not end in White (light) gardens. Neutral is allowed.
        /// </summary>
        private enum GardenLanding
        {
            AnyNonPort,
            AvoidDark,
            AvoidLight
        }

        private static bool skipDisharmonyCheck;
        private static bool skipGardenCheck;

        public static List<LegalMove> GetLegalMoves(Piece piece)
        {
            skipDisharmonyCheck = false;
            skipGardenCheck = false;
            return ComputeLegalMoves(piece);
        }

        public static List<LegalMove> GetLegalMovesIgnoringDisharmony(Piece piece)
        {
            skipDisharmonyCheck = true;
            skipGardenCheck = false;
            try
            {
                return ComputeLegalMoves(piece);
            }
            finally
            {
                skipDisharmonyCheck = false;
            }
        }

        /// <summary>
        /// Geometry + occupancy only — skips friendly disharmony and garden color bans.
        /// Used to surface garden-blocked destinations that otherwise vanish from move lists.
        /// </summary>
        public static List<LegalMove> GetLegalMovesIgnoringLandingBans(Piece piece)
        {
            skipDisharmonyCheck = true;
            skipGardenCheck = true;
            try
            {
                return ComputeLegalMoves(piece);
            }
            finally
            {
                skipDisharmonyCheck = false;
                skipGardenCheck = false;
            }
        }

        public static bool IsReachableIgnoringDisharmony(Piece piece, int coordinate)
        {
            foreach (LegalMove move in GetLegalMovesIgnoringDisharmony(piece))
            {
                if (move.Coordinate == coordinate)
                    return true;
            }

            return false;
        }

        public static bool IsReachableIgnoringLandingBans(Piece piece, int coordinate)
        {
            foreach (LegalMove move in GetLegalMovesIgnoringLandingBans(piece))
            {
                if (move.Coordinate == coordinate)
                    return true;
            }

            return false;
        }

        public static List<int> GetDisharmonyBlockedLandings(Piece piece)
        {
            var legal = new HashSet<int>();
            foreach (LegalMove move in GetLegalMoves(piece))
                legal.Add(move.Coordinate);

            var blocked = new List<int>();
            foreach (LegalMove move in GetLegalMovesIgnoringDisharmony(piece))
            {
                if (legal.Contains(move.Coordinate))
                    continue;

                if (IsDestinationInDisharmony(piece, move.Coordinate))
                    blocked.Add(move.Coordinate);
            }

            return blocked;
        }

        public static List<int> GetGardenBlockedLandings(Piece piece)
        {
            var legal = new HashSet<int>();
            foreach (LegalMove move in GetLegalMoves(piece))
                legal.Add(move.Coordinate);

            var blocked = new List<int>();
            // Must ignore garden bans in the probe set — otherwise dark/light-only cells never appear
            // and garden-blocked markers / toasts stay dead (HJ-152 Jade 275→274/273/272).
            foreach (LegalMove move in GetLegalMovesIgnoringLandingBans(piece))
            {
                if (legal.Contains(move.Coordinate))
                    continue;

                if (IsDestinationInDisharmony(piece, move.Coordinate))
                    continue;

                if (FailsGardenLanding(piece, move.Coordinate))
                    blocked.Add(move.Coordinate);
            }

            return blocked;
        }

        public static Piece GetDisharmonyBlocker(Piece mover, int destinationCoordinate)
        {
            var profile = PieceHarmonyProfiles.Get(mover.Type);

            foreach (int direction in BoardUtils.CardinalDirections)
            {
                int ray = destinationCoordinate;

                while (BoardUtils.IsValidPointCoordinate(ray))
                {
                    ray += direction;
                    if (!BoardUtils.IsValidPointCoordinate(ray))
                        break;

                    Piece found = BoardManager.Instance.GetPieceAt(ray);
                    if (found == null)
                        continue;

                    if (found.Owner == mover.Owner && profile.Disharmonic.Contains(found.Type))
                        return found;

                    break;
                }
            }

            return null;
        }

        private static List<LegalMove> ComputeLegalMoves(Piece piece)
        {
            var results = new List<LegalMove>();
            if (piece == null || piece.IsImmovable() || BoardManager.Instance == null)
                return results;

            switch (piece.Type)
            {
                case PieceType.Jasmine:
                    AddDomainGeometryAndCaptures(
                        piece, SeasonalBonusFor(piece), GetSpringBonus(piece, 3),
                        canJump: false, GardenLanding.AvoidDark, results);
                    break;
                case PieceType.Rose:
                    AddDomainGeometryAndCaptures(
                        piece, 0, 3, canJump: false, GardenLanding.AvoidLight, results);
                    break;
                case PieceType.Lily:
                    AddDomainGeometry(piece, 0, GardenLanding.AvoidDark, results);
                    AddLShapeCaptureLandings(piece, GardenLanding.AvoidDark, results);
                    break;
                case PieceType.Jade:
                    AddDomainGeometryAndCaptures(
                        piece, SeasonalBonusFor(piece), GetSpringBonus(piece, 5),
                        canJump: false, GardenLanding.AvoidDark, results);
                    break;
                case PieceType.Chrysanthemum:
                    AddDomainGeometry(piece, 0, GardenLanding.AvoidLight, results);
                    AddLShapeCaptureLandings(piece, GardenLanding.AvoidLight, results);
                    break;
                case PieceType.Rhododendron:
                    AddDomainGeometryAndCaptures(
                        piece, 0, 5, canJump: false, GardenLanding.AvoidLight, results);
                    break;
                case PieceType.Lotus:
                    AddDomainGeometryAndCaptures(
                        piece, 0, 3, canJump: true, GardenLanding.AnyNonPort, results);
                    break;
                case PieceType.Orchid:
                    AddDomainGeometryAndCaptures(
                        piece, 0, 3, canJump: true, GardenLanding.AnyNonPort, results);
                    break;
                case PieceType.Boat:
                    AddDomainGeometry(piece, 0, GardenLanding.AnyNonPort, results);
                    break;
                case PieceType.Wheel:
                    AddDomainGeometryAndCaptures(
                        piece, 0, UnlimitedRange, canJump: true, GardenLanding.AnyNonPort, results);
                    break;
            }

            return results;
        }

        /// <summary>
        /// Empty (and boat-push) landings from Domain <see cref="MovementRules"/> via live indices;
        /// optional ortho capture pass for slides / jumpers.
        /// </summary>
        private static void AddDomainGeometryAndCaptures(
            Piece piece,
            int seasonalBonus,
            int captureRange,
            bool canJump,
            GardenLanding landing,
            List<LegalMove> results)
        {
            AddDomainGeometry(piece, seasonalBonus, landing, results);
            AddOrthoCaptureLandings(piece, captureRange, canJump, landing, results);
        }

        private static void AddDomainGeometry(Piece piece, int seasonalBonus, GardenLanding landing, List<LegalMove> results)
        {
            List<int> liveTargets = MovementRules.GetLegalMovesFromLiveIndex(
                piece.Type,
                piece.BoardCoordinate,
                seasonalBonus,
                IsLiveCellOccupied);

            foreach (int live in liveTargets)
            {
                if (!BoardUtils.IsValidPointCoordinate(live))
                    continue;

                Piece occupant = BoardManager.Instance.GetPieceAt(live);
                if (occupant == null)
                {
                    TryAddLanding(piece, live, landing, results, null);
                    continue;
                }

                // Domain Boat may return the blocker square when a push ≤2 exists.
                if (piece.Type != PieceType.Boat || occupant.IsImmovable())
                    continue;

                if (!TryGetCardinalOffset(piece.BoardCoordinate, live, out int offset))
                    continue;

                int pushTo = FindMaxPushDestination(live, offset, MovementRules.BoatMaxPushDistance);
                if (pushTo >= 0 && CanLandOn(piece, live, landing))
                {
                    AddUnique(results, new LegalMove(
                        live,
                        false,
                        null,
                        new PushMove(occupant, pushTo)));
                }
            }
        }

        private static void AddOrthoCaptureLandings(
            Piece piece,
            int maxSteps,
            bool canJump,
            GardenLanding landing,
            List<LegalMove> results)
        {
            foreach (int offset in SlideVectors)
            {
                int coordinate = piece.BoardCoordinate;
                int steps = 0;

                while (steps < maxSteps)
                {
                    coordinate += offset;
                    steps++;

                    if (!BoardUtils.IsValidPointCoordinate(coordinate))
                        break;

                    Piece occupant = BoardManager.Instance.GetPieceAt(coordinate);
                    if (occupant == null)
                    {
                        // Empty cells already come from Domain geometry.
                        continue;
                    }

                    if (occupant.Owner != piece.Owner)
                    {
                        if (CanLandOn(piece, coordinate, landing) && CanCapture(piece, occupant))
                            AddUnique(results, new LegalMove(coordinate, true, occupant));

                        if (!canJump)
                            break;

                        continue;
                    }

                    if (canJump)
                        continue;

                    break;
                }
            }
        }

        private static void AddLShapeCaptureLandings(Piece piece, GardenLanding landing, List<LegalMove> results)
        {
            AddLShapeCapturePrimary(piece, NorthSouth, EastWest, landing, results);
            AddLShapeCapturePrimary(piece, EastWest, NorthSouth, landing, results);
        }

        private static void AddLShapeCapturePrimary(
            Piece piece,
            int[] primaryAxes,
            int[] secondaryAxes,
            GardenLanding landing,
            List<LegalMove> results)
        {
            int leg = MovementRules.LShapeLegSteps;
            foreach (int primaryOffset in primaryAxes)
            {
                int coordinate = piece.BoardCoordinate;
                int moveCount = 0;

                while (moveCount < leg)
                {
                    coordinate += primaryOffset;
                    moveCount++;

                    if (!BoardUtils.IsValidPointCoordinate(coordinate))
                        break;

                    if (BoardManager.Instance.GetPieceAt(coordinate) != null)
                        break;
                }

                if (moveCount < leg || !BoardUtils.IsValidPointCoordinate(coordinate))
                    continue;

                foreach (int secondaryOffset in secondaryAxes)
                {
                    int branchCoordinate = coordinate;
                    int branchCount = 0;

                    while (BoardUtils.IsValidPointCoordinate(branchCoordinate) && branchCount < leg)
                    {
                        branchCoordinate += secondaryOffset;
                        branchCount++;

                        Piece occupant = BoardManager.Instance.GetPieceAt(branchCoordinate);
                        if (occupant != null && branchCount < leg)
                            break;

                        if (branchCount == leg && occupant != null)
                            TryAddLanding(piece, branchCoordinate, landing, results, occupant);
                    }
                }
            }
        }

        private static int SeasonalBonusFor(Piece piece)
        {
            if (piece.Type == PieceType.Jasmine)
                return GetSpringBonus(piece, 3) - 3;
            if (piece.Type == PieceType.Jade)
                return GetSpringBonus(piece, 5) - 5;
            return 0;
        }

        private static bool IsLiveCellOccupied(int liveIndex) =>
            BoardManager.Instance.GetPieceAt(liveIndex) != null;

        private static bool TryGetCardinalOffset(int from, int to, out int offset)
        {
            offset = 0;
            int rowA = BoardUtils.GetRow(from);
            int colA = BoardUtils.GetColumn(from);
            int rowB = BoardUtils.GetRow(to);
            int colB = BoardUtils.GetColumn(to);

            if (rowA == rowB && colA != colB)
            {
                offset = colB > colA ? 1 : -1;
                return true;
            }

            if (colA == colB && rowA != rowB)
            {
                offset = rowB > rowA ? BoardUtils.GridSize : -BoardUtils.GridSize;
                return true;
            }

            return false;
        }

        public static List<int> GetLegalPlacements(Player player, PieceType type)
        {
            var results = new List<int>();
            if (BoardManager.Instance == null || PlacementValidator.Instance == null)
                return results;

            bool playPhase = GameStateManager.Instance != null && GameStateManager.Instance.IsPlayPhase();
            if (playPhase && PieceRules.IsBasicFlower(type))
            {
                foreach (int port in PieceRules.GetLegalEntryPorts(player, type))
                {
                    if (PlacementValidator.Instance.CanPlace(player, type, port))
                        results.Add(port);
                }

                return results;
            }

            for (int i = 0; i < BoardUtils.NumPoints; i++)
            {
                if (!BoardUtils.IsValidPointCoordinate(i))
                    continue;

                if (PlacementValidator.Instance.CanPlace(player, type, i))
                    results.Add(i);
            }

            return results;
        }

        private static int GetSpringBonus(Piece piece, int baseMax)
        {
            if (!MatchRules.HouseExtrasEnabled || SeasonManager.Instance == null)
                return baseMax;

            if (SeasonManager.Instance.GetCurrentSeason() == Season.Spring &&
                (piece.Type == PieceType.Jasmine || piece.Type == PieceType.Lily || piece.Type == PieceType.Jade))
                return baseMax + 1;

            return baseMax;
        }

        private static int FindMaxPushDestination(int blockerCoordinate, int offset, int maxPushDistance)
        {
            int best = -1;
            for (int distance = 1; distance <= maxPushDistance; distance++)
            {
                int destination = blockerCoordinate + offset * distance;
                if (!BoardUtils.IsValidPointCoordinate(destination) || BoardUtils.IsPort(destination))
                    break;

                if (BoardManager.Instance.GetPieceAt(destination) != null)
                    break;

                best = destination;
            }

            return best;
        }

        private static void TryAddLanding(
            Piece piece,
            int coordinate,
            GardenLanding landing,
            List<LegalMove> results,
            Piece occupant = null)
        {
            occupant ??= BoardManager.Instance.GetPieceAt(coordinate);

            if (occupant == null)
            {
                if (CanLandOn(piece, coordinate, landing))
                    AddUnique(results, new LegalMove(coordinate, false));
                return;
            }

            if (occupant.Owner != piece.Owner &&
                CanLandOn(piece, coordinate, landing) &&
                CanCapture(piece, occupant))
            {
                AddUnique(results, new LegalMove(coordinate, true, occupant));
            }
        }

        private static bool CanLandOn(Piece piece, int coordinate, GardenLanding landing)
        {
            if (BoardUtils.IsPort(coordinate))
                return false;

            if (!skipGardenCheck)
            {
                switch (landing)
                {
                    case GardenLanding.AvoidDark:
                        if (BoardUtils.IsRedOnlyGarden(coordinate))
                            return false;
                        break;
                    case GardenLanding.AvoidLight:
                        if (BoardUtils.IsWhiteOnlyGarden(coordinate))
                            return false;
                        break;
                }
            }

            if (!skipDisharmonyCheck && IsDestinationInDisharmony(piece, coordinate))
                return false;

            return true;
        }

        private static bool FailsGardenLanding(Piece piece, int coordinate)
        {
            if (BoardUtils.IsPort(coordinate))
                return false;

            switch (piece.Type)
            {
                case PieceType.Jasmine:
                case PieceType.Lily:
                case PieceType.Jade:
                    return BoardUtils.IsRedOnlyGarden(coordinate);
                case PieceType.Rose:
                case PieceType.Chrysanthemum:
                case PieceType.Rhododendron:
                    return BoardUtils.IsWhiteOnlyGarden(coordinate);
                default:
                    return false;
            }
        }

        private static bool CanCapture(Piece attacker, Piece defender)
        {
            if (attacker == null || defender == null)
                return false;

            if (attacker.Owner == defender.Owner)
                return false;

            // Live gate / port immunity on the defender Piece, then Domain type SoT.
            if (!defender.CanBeCaptured())
                return false;

            GardenSeason season = GardenSeason.Spring;
            if (MatchRules.HouseExtrasEnabled && SeasonManager.Instance != null)
                season = (GardenSeason)(int)SeasonManager.Instance.GetCurrentSeason();

            return CaptureRules.CanCaptureTypes(
                attacker.Type,
                defender.Type,
                attacker.IsBlooming(),
                defender.IsBlooming(),
                season);
        }

        public static bool IsDestinationInDisharmony(Piece mover, int destinationCoordinate)
        {
            var profile = PieceHarmonyProfiles.Get(mover.Type);

            foreach (int direction in BoardUtils.CardinalDirections)
            {
                int ray = destinationCoordinate;

                while (BoardUtils.IsValidPointCoordinate(ray))
                {
                    ray += direction;
                    if (!BoardUtils.IsValidPointCoordinate(ray))
                        break;

                    Piece found = BoardManager.Instance.GetPieceAt(ray);
                    if (found == null)
                        continue;

                    if (found.Owner == mover.Owner && profile.Disharmonic.Contains(found.Type))
                        return true;

                    break;
                }
            }

            return false;
        }

        public static bool TryGetLMovePath(Piece piece, int landing, List<int> path)
        {
            path.Clear();
            if (piece == null || BoardManager.Instance == null)
                return false;

            if (piece.Type != PieceType.Lily && piece.Type != PieceType.Chrysanthemum)
                return false;

            int[] northSouth = { -BoardUtils.GridSize, BoardUtils.GridSize };
            int[] eastWest = { -1, 1 };

            if (TryTraceLPath(piece.BoardCoordinate, landing, northSouth, eastWest, path))
                return true;

            return TryTraceLPath(piece.BoardCoordinate, landing, eastWest, northSouth, path);
        }

        private static bool TryTraceLPath(
            int from,
            int landing,
            int[] primaryAxes,
            int[] secondaryAxes,
            List<int> path)
        {
            int leg = MovementRules.LShapeLegSteps;
            foreach (int primaryOffset in primaryAxes)
            {
                int coordinate = from;
                int moveCount = 0;

                while (moveCount < leg)
                {
                    coordinate += primaryOffset;
                    moveCount++;

                    if (!BoardUtils.IsValidPointCoordinate(coordinate))
                        break;

                    if (BoardManager.Instance.GetPieceAt(coordinate) != null)
                        break;
                }

                if (moveCount < leg || !BoardUtils.IsValidPointCoordinate(coordinate))
                    continue;

                foreach (int secondaryOffset in secondaryAxes)
                {
                    var candidate = new List<int> { coordinate };
                    int branchCoordinate = coordinate;
                    int branchCount = 0;

                    while (BoardUtils.IsValidPointCoordinate(branchCoordinate) && branchCount < leg)
                    {
                        branchCoordinate += secondaryOffset;
                        branchCount++;

                        Piece occupant = BoardManager.Instance.GetPieceAt(branchCoordinate);
                        if (occupant != null && branchCount < leg)
                            break;

                        candidate.Add(branchCoordinate);

                        if (branchCount == leg && branchCoordinate == landing)
                        {
                            path.Clear();
                            path.AddRange(candidate);
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        private static void AddUnique(List<LegalMove> results, LegalMove move)
        {
            foreach (var existing in results)
            {
                if (existing.Coordinate == move.Coordinate &&
                    existing.HasPush == move.HasPush &&
                    (!move.HasPush || existing.Push.ToCoordinate == move.Push.ToCoordinate))
                {
                    return;
                }
            }

            results.Add(move);
        }
    }
}
