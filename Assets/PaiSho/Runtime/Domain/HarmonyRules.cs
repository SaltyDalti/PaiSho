using System;
using PaiSho.Pieces;

namespace PaiSho.Domain
{
    /// <summary>
    /// Harmony / disharmony predicates. Type pairs from <see cref="HarmonyWheel"/>.
    /// Geometry is clear cardinal row/column with empty tiles between (RULES.md / live).
    /// Use Domain stride-20 coords via <see cref="IsHarmony"/> or live stride-19 keys via
    /// <see cref="IsHarmonyOnLiveIndices"/>. See docs/DESIGN.md.
    /// </summary>
    public static class HarmonyRules
    {
        /// <summary>Chebyshev distance on Domain stride-20 garden encoding.</summary>
        public static int ChebyshevDistance(int coordA, int coordB)
        {
            GridPos a = BoardCoords.FromCoordinate(coordA);
            GridPos b = BoardCoords.FromCoordinate(coordB);
            int dx = Math.Abs(a.X - b.X);
            int dz = Math.Abs(a.Z - b.Z);
            return Math.Max(dx, dz);
        }

        /// <summary>
        /// Type-level harmonization (no ownership/distance).
        /// Wheel pairs from <see cref="HarmonyWheel"/>; blooming Lotus with any flower
        /// (matches live Piece.CanHarmonizeWith). Orchid never forms harmony unless blooming Lotus.
        /// </summary>
        public static bool CanHarmonizeTypes(
            PieceType typeA,
            PieceType typeB,
            bool lotusABlooming,
            bool lotusBBlooming)
        {
            // Blooming Lotus first — live Piece.CanHarmonizeWith includes Orchid via IsFlower.
            if (typeA == PieceType.Lotus && lotusABlooming && PieceTraits.IsFlower(typeB))
                return true;
            if (typeB == PieceType.Lotus && lotusBBlooming && PieceTraits.IsFlower(typeA))
                return true;

            if (!PieceTraits.CanFormHarmony(typeA) || !PieceTraits.CanFormHarmony(typeB))
                return false;

            return HarmonyWheel.AreHarmonic(typeA, typeB);
        }

        /// <summary>
        /// Clear cardinal line in garden (x,z): same row or column, no occupied cell between.
        /// Diagonals never qualify. <paramref name="isOccupiedAtGarden"/> null = empty board.
        /// </summary>
        public static bool HasClearCardinalLine(
            GridPos from,
            GridPos to,
            Func<int, int, bool> isOccupiedAtGarden)
        {
            if (from == to)
                return false;

            int dx = to.X - from.X;
            int dz = to.Z - from.Z;
            if (dx != 0 && dz != 0)
                return false;

            int stepX = dx == 0 ? 0 : (dx > 0 ? 1 : -1);
            int stepZ = dz == 0 ? 0 : (dz > 0 ? 1 : -1);
            int x = from.X + stepX;
            int z = from.Z + stepZ;

            while (x != to.X || z != to.Z)
            {
                if (isOccupiedAtGarden != null && isOccupiedAtGarden(x, z))
                    return false;

                x += stepX;
                z += stepZ;
            }

            return true;
        }

        /// <summary>
        /// Same seat, wheel-compatible types, clear cardinal LoS on Domain stride-20 coords.
        /// </summary>
        public static bool IsHarmony(
            Seat seatA,
            Seat seatB,
            PieceType typeA,
            PieceType typeB,
            int coordA,
            int coordB,
            bool lotusABlooming,
            bool lotusBBlooming,
            Func<int, bool> isOccupied = null)
        {
            if (seatA != seatB)
                return false;

            if (!CanHarmonizeTypes(typeA, typeB, lotusABlooming, lotusBBlooming))
                return false;

            Func<int, int, bool> gardenOcc = null;
            if (isOccupied != null)
                gardenOcc = (x, z) => isOccupied(BoardCoords.ToCoordinate(x, z));

            return HasClearCardinalLine(
                BoardCoords.FromCoordinate(coordA),
                BoardCoords.FromCoordinate(coordB),
                gardenOcc);
        }

        /// <summary>
        /// Same seat, wheel types, clear cardinal LoS on live BoardUtils stride-19 piece keys.
        /// </summary>
        public static bool IsHarmonyOnLiveIndices(
            Seat seatA,
            Seat seatB,
            PieceType typeA,
            PieceType typeB,
            int liveIndexA,
            int liveIndexB,
            bool lotusABlooming,
            bool lotusBBlooming,
            Func<int, bool> isOccupiedLive)
        {
            if (seatA != seatB)
                return false;

            if (!CanHarmonizeTypes(typeA, typeB, lotusABlooming, lotusBBlooming))
                return false;

            Func<int, int, bool> gardenOcc = null;
            if (isOccupiedLive != null)
                gardenOcc = (x, z) => isOccupiedLive(BoardCoords.ToLiveIndex(x, z));

            return HasClearCardinalLine(
                BoardCoords.FromLiveIndex(liveIndexA),
                BoardCoords.FromLiveIndex(liveIndexB),
                gardenOcc);
        }

        /// <summary>
        /// Opposite seats and clash-list partners (<see cref="HarmonyWheel.AreClashPartners"/>).
        /// Matches live landing-capture type check (Disharmonic contains), not the stricter
        /// HarmonyManager gate that also requires CanFormDisharmony on both pieces.
        /// Distance remains the caller's responsibility.
        /// </summary>
        public static bool IsDisharmony(
            Seat seatA,
            Seat seatB,
            PieceType typeA,
            PieceType typeB,
            bool lotusABlooming,
            bool lotusBBlooming)
        {
            if (seatA == seatB)
                return false;

            // Blooming Lotus does not clash with flowers (live Piece blooming path / empty Lotus clash list).
            if (typeA == PieceType.Lotus && lotusABlooming && PieceTraits.IsFlower(typeB))
                return false;
            if (typeB == PieceType.Lotus && lotusBBlooming && PieceTraits.IsFlower(typeA))
                return false;

            return HarmonyWheel.AreClashPartners(typeA, typeB);
        }
    }
}
