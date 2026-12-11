using System;
using PaiSho.Pieces;

namespace PaiSho.Domain
{
    /// <summary>
    /// Harmony / disharmony predicates. Type pairs follow live RULES.md wheel via
    /// <see cref="HarmonyWheel"/>. Geometry for <see cref="IsHarmony"/> is still
    /// Chebyshev distance 1 (Domain/LanHost); live Unity uses clear cardinal LoS
    /// in HarmonyManager — that wire is a later slice. See docs/DESIGN.md.
    /// </summary>
    public static class HarmonyRules
    {
        /// <summary>Chebyshev distance on the garden grid (max of |dx|, |dz|).</summary>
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
        /// (matches live Piece.CanHarmonizeWith). Orchid never forms harmony.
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
        /// Same seat, wheel-compatible types, Chebyshev distance exactly 1 (ortho or diagonal).
        /// Live play still uses unlimited clear row/column — geometry not converged yet.
        /// </summary>
        public static bool IsHarmony(
            Seat seatA,
            Seat seatB,
            PieceType typeA,
            PieceType typeB,
            int coordA,
            int coordB,
            bool lotusABlooming,
            bool lotusBBlooming)
        {
            if (seatA != seatB)
                return false;

            if (!CanHarmonizeTypes(typeA, typeB, lotusABlooming, lotusBBlooming))
                return false;

            return ChebyshevDistance(coordA, coordB) == 1;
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
