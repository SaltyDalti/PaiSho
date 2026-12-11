using System;
using System.Collections.Generic;
using PaiSho.Pieces;

namespace PaiSho.Domain
{
    /// <summary>
    /// Deterministic empty-landing move geometry matching docs/RULES.md / live LegalMoveCalculator
    /// ranges (Orchid/Lotus 3+jump, Lily 2+2 L, Wheel jump, Boat push ≤2, Jade ortho-only).
    /// Garden landing bans, friendly disharmony, and capture packaging stay on the Unity calculator.
    /// Occupancy is injected; no BoardManager.
    /// </summary>
    public static class MovementRules
    {
        public const int LShapeLegSteps = 2;
        public const int BoatMaxPushDistance = 2;
        public const int UnlimitedRange = 999;

        public static List<int> GetLegalMoves(
            PieceType type,
            int currentCoord,
            int seasonalBonus,
            Func<int, bool> isOccupied)
        {
            if (isOccupied == null)
                throw new ArgumentNullException(nameof(isOccupied));

            seasonalBonus = Math.Max(0, seasonalBonus);
            var legalMoves = new List<int>();

            switch (type)
            {
                case PieceType.Jasmine:
                    // Spring +1 for Jasmine only when caller passes seasonalBonus (house extras).
                    legalMoves.AddRange(GetStraightLineMoves(
                        currentCoord, 3 + seasonalBonus, canJump: false, isOccupied));
                    break;

                case PieceType.Rose:
                    // Rose has no spring range bump in RULES.md / LegalMoveCalculator.
                    legalMoves.AddRange(GetStraightLineMoves(
                        currentCoord, 3, canJump: false, isOccupied));
                    break;

                case PieceType.Lily:
                case PieceType.Chrysanthemum:
                    legalMoves.AddRange(GetLShapeMoves(currentCoord, isOccupied, LShapeLegSteps));
                    break;

                case PieceType.Jade:
                    legalMoves.AddRange(GetStraightLineMoves(
                        currentCoord, 5 + seasonalBonus, canJump: false, isOccupied));
                    break;

                case PieceType.Rhododendron:
                    legalMoves.AddRange(GetStraightLineMoves(
                        currentCoord, 5, canJump: false, isOccupied));
                    break;

                case PieceType.Lotus:
                    legalMoves.AddRange(GetStraightLineMoves(
                        currentCoord, 3 + seasonalBonus, canJump: true, isOccupied));
                    break;

                case PieceType.Orchid:
                    legalMoves.AddRange(GetStraightLineMoves(
                        currentCoord, 3 + seasonalBonus, canJump: true, isOccupied));
                    break;

                case PieceType.Rock:
                case PieceType.Knotweed:
                    break;

                case PieceType.Wheel:
                    legalMoves.AddRange(GetStraightLineMoves(
                        currentCoord, UnlimitedRange, canJump: true, isOccupied));
                    break;

                case PieceType.Boat:
                    legalMoves.AddRange(GetBoatMoves(currentCoord, isOccupied));
                    break;
            }

            return legalMoves;
        }

        /// <summary>
        /// Live BoardUtils piece-key entry point: converts stride-19 ↔ Domain stride-20,
        /// runs <see cref="GetLegalMoves"/>, converts targets back. Occupancy is live indices.
        /// </summary>
        public static List<int> GetLegalMovesFromLiveIndex(
            PieceType type,
            int liveIndex,
            int seasonalBonus,
            Func<int, bool> isOccupiedLive)
        {
            if (isOccupiedLive == null)
                throw new ArgumentNullException(nameof(isOccupiedLive));

            int domainStart = BoardCoords.LiveIndexToDomain(liveIndex);
            List<int> domainMoves = GetLegalMoves(
                type,
                domainStart,
                seasonalBonus,
                domainCoord => isOccupiedLive(BoardCoords.DomainToLiveIndex(domainCoord)));

            var liveMoves = new List<int>(domainMoves.Count);
            foreach (int domainCoord in domainMoves)
                liveMoves.Add(BoardCoords.DomainToLiveIndex(domainCoord));
            return liveMoves;
        }

        public static List<int> GetStraightLineMoves(
            int start,
            int range,
            bool canJump,
            Func<int, bool> isOccupied)
        {
            var moves = new List<int>();

            foreach (int dir in BoardCoords.OrthoDirections)
            {
                int current = start;
                for (int step = 0; step < range; step++)
                {
                    current += dir;

                    if (!BoardCoords.IsValidPointCoordinate(current))
                        break;

                    if (isOccupied(current))
                    {
                        if (canJump)
                            continue;
                        break;
                    }

                    moves.Add(current);
                }
            }

            return moves;
        }

        /// <summary>
        /// L: <paramref name="legSteps"/> orthogonal, then the same count perpendicular
        /// (RULES.md “2 then 2”). Both primary cells and secondary intermediates must be clear;
        /// only empty targets are returned (capture landings stay Unity-side).
        /// </summary>
        public static List<int> GetLShapeMoves(
            int start,
            Func<int, bool> isOccupied,
            int legSteps = LShapeLegSteps)
        {
            var moves = new List<int>();
            if (legSteps <= 0)
                return moves;

            int[] ortho = BoardCoords.OrthoDirections;
            // Pair each primary with the two perpendiculars (Domain ±stride / ±1).
            for (int i = 0; i < ortho.Length; i++)
            {
                int primary = ortho[i];
                int mid = WalkClear(start, primary, legSteps, isOccupied);
                if (mid < 0)
                    continue;

                for (int j = 0; j < ortho.Length; j++)
                {
                    int secondary = ortho[j];
                    // Perpendicular only: not continuing on the same axis.
                    if (Math.Abs(secondary) == Math.Abs(primary))
                        continue;

                    int target = WalkClear(mid, secondary, legSteps, isOccupied);
                    if (target >= 0 && !moves.Contains(target))
                        moves.Add(target);
                }
            }

            return moves;
        }

        /// <summary>
        /// Walk <paramref name="steps"/> cells along <paramref name="dir"/>. Returns the end
        /// coordinate if every cell is on-board and empty; otherwise -1.
        /// </summary>
        private static int WalkClear(int start, int dir, int steps, Func<int, bool> isOccupied)
        {
            int current = start;
            for (int i = 0; i < steps; i++)
            {
                current += dir;
                if (!BoardCoords.IsValidPointCoordinate(current) || isOccupied(current))
                    return -1;
            }

            return current;
        }

        /// <summary>
        /// Unlimited orthogonal empty slides; on a blocker, if it can be pushed ≤
        /// <see cref="BoatMaxPushDistance"/> onto empty points, the boat may land on the
        /// blocker coordinate (matches live AddRayMoves push packaging).
        /// </summary>
        public static List<int> GetBoatMoves(int start, Func<int, bool> isOccupied)
        {
            var moves = new List<int>();

            foreach (int dir in BoardCoords.OrthoDirections)
            {
                int current = start;
                for (int step = 0; step < UnlimitedRange; step++)
                {
                    current += dir;

                    if (!BoardCoords.IsValidPointCoordinate(current))
                        break;

                    if (!isOccupied(current))
                    {
                        moves.Add(current);
                        continue;
                    }

                    if (FindMaxPushDestination(current, dir, BoatMaxPushDistance, isOccupied) >= 0)
                        moves.Add(current);

                    break;
                }
            }

            return moves;
        }

        private static int FindMaxPushDestination(
            int blockerCoordinate,
            int dir,
            int maxPushDistance,
            Func<int, bool> isOccupied)
        {
            int best = -1;
            for (int distance = 1; distance <= maxPushDistance; distance++)
            {
                int destination = blockerCoordinate + dir * distance;
                if (!BoardCoords.IsValidPointCoordinate(destination))
                    break;

                if (isOccupied(destination))
                    break;

                best = destination;
            }

            return best;
        }
    }
}
