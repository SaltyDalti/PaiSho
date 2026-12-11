using PaiSho.Domain;
using PaiSho.Pieces;

namespace PaiSho.LanHost.Match;

/// <summary>
/// v1 LAN computer opponent: pick a legal Domain place/move at random.
/// Unity AiController is presentation-only and is not linked into LanHost.
/// </summary>
internal static class SimpleMatchAi
{
    public const string PlayerId = "ai_computer";

    public static bool IsAiPlayerId(string? playerId) =>
        string.Equals(playerId, PlayerId, StringComparison.Ordinal);

    /// <summary>
    /// Choose one legal spring place, play place, or board move for <paramref name="seat"/>.
    /// Returns null when no legal action exists (caller may resign).
    /// </summary>
    public static ActionDto? ChooseAction(
        MatchPhase phase,
        Seat seat,
        PieceType? springDraw,
        IReadOnlyList<PieceType> hand,
        IReadOnlyList<(string Id, PieceType Type, int Coordinate)> ownPieces,
        Func<int, bool> isOccupied,
        bool specialTilesUnlocked,
        Random rng)
    {
        if (phase == MatchPhase.Spring)
        {
            if (!springDraw.HasValue)
                return null;

            List<int> legal = CollectSpringPlaces(seat, springDraw.Value, isOccupied);
            if (legal.Count == 0)
                return null;

            int to = legal[rng.Next(legal.Count)];
            return new ActionDto
            {
                Type = "place",
                PieceType = SeatNames.PieceName(springDraw.Value),
                ToCoord = to
            };
        }

        if (phase != MatchPhase.Play)
            return null;

        var candidates = new List<ActionDto>();

        foreach (PieceType type in hand.Distinct())
        {
            foreach (int coord in BoardCoords.LegalPoints)
            {
                var intent = new PlacementIntent(
                    MatchPhase.Play,
                    seat,
                    type,
                    coord,
                    hasReserveAvailable: true,
                    specialTilesUnlocked: specialTilesUnlocked);
                if (!PlacementRules.Evaluate(intent, isOccupied).IsAllowed)
                    continue;

                candidates.Add(new ActionDto
                {
                    Type = "place",
                    PieceType = SeatNames.PieceName(type),
                    ToCoord = coord
                });
            }
        }

        foreach ((string id, PieceType type, int from) in ownPieces)
        {
            List<int> moves = MovementRules.GetLegalMoves(type, from, seasonalBonus: 0, isOccupied);
            foreach (int to in moves)
            {
                if (PlacementRules.IsBasicFlower(type))
                {
                    bool white = PlacementRules.IsWhiteFlower(type);
                    if (!GardenRules.AllowsFlowerColor(white, to) || GardenRules.IsPort(to))
                        continue;
                }

                candidates.Add(new ActionDto
                {
                    Type = "move",
                    PieceId = id,
                    FromCoord = from,
                    ToCoord = to
                });
            }
        }

        if (candidates.Count == 0)
            return null;

        return candidates[rng.Next(candidates.Count)];
    }

    private static List<int> CollectSpringPlaces(Seat seat, PieceType draw, Func<int, bool> isOccupied)
    {
        var legal = new List<int>();
        foreach (int coord in BoardCoords.LegalPoints)
        {
            var intent = new PlacementIntent(
                MatchPhase.Spring,
                seat,
                draw,
                coord,
                hasReserveAvailable: true);
            if (PlacementRules.Evaluate(intent, isOccupied).IsAllowed)
                legal.Add(coord);
        }

        return legal;
    }
}
