using System.Collections.Generic;
using PaiSho.Pieces;

namespace PaiSho.Domain
{
    /// <summary>
    /// IPSA / RULES.md harmonic wheel + clash pairs (live SoT).
    /// Geometry (cardinal LoS vs Chebyshev) stays outside this type —
    /// <see cref="HarmonyRules"/> still owns adjacency for Domain ring/capture paths.
    /// </summary>
    public static class HarmonyWheel
    {
        // Declared first so dictionary initializers can share it safely.
        private static readonly HashSet<PieceType> Empty = new();

        private static readonly Dictionary<PieceType, HashSet<PieceType>> Harmonic = new()
        {
            [PieceType.Jasmine] = H(PieceType.Lily, PieceType.Rhododendron, PieceType.Lotus),
            [PieceType.Rose] = H(PieceType.Jade, PieceType.Chrysanthemum, PieceType.Lotus),
            [PieceType.Lily] = H(PieceType.Jasmine, PieceType.Jade, PieceType.Lotus),
            [PieceType.Jade] = H(PieceType.Lily, PieceType.Rose, PieceType.Lotus),
            [PieceType.Chrysanthemum] = H(PieceType.Rose, PieceType.Rhododendron, PieceType.Lotus),
            [PieceType.Rhododendron] = H(PieceType.Chrysanthemum, PieceType.Jasmine, PieceType.Lotus),
            [PieceType.Lotus] = H(
                PieceType.Jasmine, PieceType.Rose, PieceType.Lily,
                PieceType.Jade, PieceType.Chrysanthemum, PieceType.Rhododendron),
            [PieceType.Orchid] = Empty,
            [PieceType.Boat] = Empty,
            [PieceType.Rock] = Empty,
            [PieceType.Knotweed] = Empty,
            [PieceType.Wheel] = Empty,
        };

        private static readonly Dictionary<PieceType, HashSet<PieceType>> Clash = new()
        {
            [PieceType.Jasmine] = H(PieceType.Rose, PieceType.Orchid),
            [PieceType.Rose] = H(PieceType.Jasmine, PieceType.Orchid),
            [PieceType.Lily] = H(PieceType.Chrysanthemum, PieceType.Orchid),
            [PieceType.Jade] = H(PieceType.Rhododendron, PieceType.Orchid),
            [PieceType.Chrysanthemum] = H(PieceType.Lily, PieceType.Orchid),
            [PieceType.Rhododendron] = H(PieceType.Jade, PieceType.Orchid),
            [PieceType.Lotus] = Empty,
            [PieceType.Orchid] = Empty,
            [PieceType.Boat] = Empty,
            [PieceType.Rock] = Empty,
            [PieceType.Knotweed] = Empty,
            [PieceType.Wheel] = Empty,
        };

        public static IReadOnlyCollection<PieceType> GetHarmonicPartners(PieceType type) =>
            Harmonic.TryGetValue(type, out HashSet<PieceType> set) ? set : Empty;

        public static IReadOnlyCollection<PieceType> GetClashPartners(PieceType type) =>
            Clash.TryGetValue(type, out HashSet<PieceType> set) ? set : Empty;

        /// <summary>Wheel pair check (no ownership / blooming / distance).</summary>
        public static bool AreHarmonic(PieceType typeA, PieceType typeB)
        {
            if (Harmonic.TryGetValue(typeA, out HashSet<PieceType> fromA) && fromA.Contains(typeB))
                return true;
            return Harmonic.TryGetValue(typeB, out HashSet<PieceType> fromB) && fromB.Contains(typeA);
        }

        /// <summary>Clash / disharmony pair check (no ownership / distance).</summary>
        public static bool AreClashPartners(PieceType typeA, PieceType typeB)
        {
            if (Clash.TryGetValue(typeA, out HashSet<PieceType> fromA) && fromA.Contains(typeB))
                return true;
            return Clash.TryGetValue(typeB, out HashSet<PieceType> fromB) && fromB.Contains(typeA);
        }

        private static HashSet<PieceType> H(params PieceType[] types) =>
            new HashSet<PieceType>(types);
    }
}
