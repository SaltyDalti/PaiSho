using System.Collections.Generic;
using PaiSho.Domain;

namespace PaiSho.Pieces
{
    public readonly struct PieceHarmonyProfile
    {
        public readonly HashSet<PieceType> Harmonic;
        public readonly HashSet<PieceType> Disharmonic;

        public PieceHarmonyProfile(HashSet<PieceType> harmonic, HashSet<PieceType> disharmonic)
        {
            Harmonic = harmonic;
            Disharmonic = disharmonic;
        }

        public static PieceHarmonyProfile Empty => new(
            new HashSet<PieceType>(),
            new HashSet<PieceType>());
    }

    /// <summary>
    /// Live manager facade over Domain <see cref="HarmonyWheel"/> (RULES.md wheel/clash).
    /// Do not reintroduce a second pair table here.
    /// </summary>
    public static class PieceHarmonyProfiles
    {
        public static PieceHarmonyProfile Get(PieceType type)
        {
            return new PieceHarmonyProfile(
                new HashSet<PieceType>(HarmonyWheel.GetHarmonicPartners(type)),
                new HashSet<PieceType>(HarmonyWheel.GetClashPartners(type)));
        }
    }
}
