using System.Collections.Generic;
using PaiSho.Pieces;

namespace PaiSho.Domain
{
    public enum CaptureDenyReason
    {
        None = 0,
        SameSeat,
        /// <summary>Attacker and target must share a coordinate (landing), not merely adjacency.</summary>
        NotLanding,
        NotClash,
        SeasonImmune,
        MissingPiece
    }

    public readonly struct CaptureOpportunity
    {
        public BoardPiece Attacker { get; }
        public BoardPiece Target { get; }

        public CaptureOpportunity(BoardPiece attacker, BoardPiece target)
        {
            Attacker = attacker;
            Target = target;
        }
    }

    /// <summary>
    /// Landing capture targeting per docs/RULES.md / live LegalMoveCalculator.CanCapture:
    /// capture only by landing on an enemy clash partner (Orchid may take any capturable tile).
    /// Adjacent clash does not capture. Season immunity helpers shared with live Piece.
    /// </summary>
    public static class CaptureRules
    {
        /// <summary>
        /// Boat and Knotweed are immune during Summer (house extras only).
        /// Live <c>Piece.CanBeCaptured</c> delegates here after its gate check.
        /// </summary>
        public static bool CanBeCaptured(PieceType type, GardenSeason season)
        {
            if (!MatchRules.HouseExtrasEnabled)
                return true;

            if (season == GardenSeason.Summer
                && (type == PieceType.Boat || type == PieceType.Knotweed))
            {
                return false;
            }

            return true;
        }

        /// <summary>
        /// Autumn reds resist disharmony / clash-capture. Live landing capture applies this
        /// via LegalMoveCalculator → defender.CanBeDisharmonized(). Parked when extras off.
        /// </summary>
        public static bool CanBeDisharmonized(PieceType type, GardenSeason season)
        {
            if (!MatchRules.HouseExtrasEnabled)
                return true;

            if (season == GardenSeason.Autumn
                && (type == PieceType.Rose
                    || type == PieceType.Chrysanthemum
                    || type == PieceType.Rhododendron))
            {
                return false;
            }

            return true;
        }

        /// <summary>
        /// Type-level landing capture gate (no coordinates). Matches live
        /// <c>LegalMoveCalculator.CanCapture</c> clash / Orchid / season rules.
        /// </summary>
        public static bool CanCaptureTypes(
            PieceType attackerType,
            PieceType defenderType,
            bool attackerLotusBlooming,
            bool defenderLotusBlooming,
            GardenSeason season)
        {
            if (!CanBeCaptured(defenderType, season))
                return false;

            // Dragon Orchid may capture any capturable opposing tile it can land on.
            if (attackerType == PieceType.Orchid)
                return true;

            if (!CanBeDisharmonized(defenderType, season))
                return false;

            // Lotus and accents do not clash-capture (RULES.md).
            if (attackerType == PieceType.Lotus || PieceTraits.IsAccent(attackerType))
                return false;

            // Blooming flags reserved for future type gates; clash table is authoritative today.
            _ = attackerLotusBlooming;
            _ = defenderLotusBlooming;

            return HarmonyWheel.AreClashPartners(attackerType, defenderType);
        }

        /// <summary>
        /// Landing capture: same coordinate, opposite seats, <see cref="CanCaptureTypes"/>.
        /// </summary>
        public static CaptureDenyReason EvaluateLanding(
            BoardPiece attacker,
            BoardPiece target,
            GardenSeason season)
        {
            if (attacker.Seat == target.Seat)
                return CaptureDenyReason.SameSeat;

            if (attacker.Coordinate != target.Coordinate)
                return CaptureDenyReason.NotLanding;

            if (!CanCaptureTypes(
                    attacker.Type,
                    target.Type,
                    attacker.LotusBlooming,
                    target.LotusBlooming,
                    season))
            {
                if (!CanBeCaptured(target.Type, season))
                    return CaptureDenyReason.SeasonImmune;

                return CaptureDenyReason.NotClash;
            }

            return CaptureDenyReason.None;
        }

        /// <summary>
        /// After a piece lands on an enemy square, find the capturable target sharing that coordinate.
        /// Does not scan orthogonal neighbors — adjacent clash is not capture.
        /// </summary>
        public static List<CaptureOpportunity> FindLandingCaptures(
            BoardPiece attacker,
            IReadOnlyList<BoardPiece> board,
            GardenSeason season)
        {
            var results = new List<CaptureOpportunity>();
            if (board == null || board.Count == 0)
                return results;

            foreach (BoardPiece piece in board)
            {
                if (piece.IsGhost)
                    continue;

                if (piece.Coordinate != attacker.Coordinate)
                    continue;

                if (EvaluateLanding(attacker, piece, season) == CaptureDenyReason.None)
                    results.Add(new CaptureOpportunity(attacker, piece));
            }

            return results;
        }

        /// <summary>Alias for <see cref="FindLandingCaptures"/> (landing model; not adjacency).</summary>
        public static List<CaptureOpportunity> FindCaptureTargets(
            BoardPiece attacker,
            IReadOnlyList<BoardPiece> board,
            GardenSeason season) =>
            FindLandingCaptures(attacker, board, season);
    }
}
