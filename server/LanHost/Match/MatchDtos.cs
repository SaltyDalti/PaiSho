using System.Text.Json.Serialization;
using PaiSho.Domain;
using PaiSho.Pieces;

namespace PaiSho.LanHost.Match;

/// <summary>JSON shapes aligned with docs/match-lifecycle-api.md (LAN auth uses seat playerIds).</summary>
public sealed class MatchSnapshotDto
{
    [JsonPropertyName("matchId")] public required string MatchId { get; init; }
    [JsonPropertyName("status")] public required string Status { get; init; }
    [JsonPropertyName("phase")] public required string Phase { get; init; }
    [JsonPropertyName("currentSeat")] public string? CurrentSeat { get; init; }
    [JsonPropertyName("board")] public required BoardDto Board { get; init; }
    [JsonPropertyName("reserves")] public required Dictionary<string, Dictionary<string, int>> Reserves { get; init; }
    [JsonPropertyName("hands")] public required Dictionary<string, List<string>> Hands { get; init; }
    [JsonPropertyName("hold")] public required Dictionary<string, List<string>> Hold { get; init; }
    [JsonPropertyName("springDraw")] public Dictionary<string, string?>? SpringDraw { get; init; }
    [JsonPropertyName("springPlacements")] public int SpringPlacements { get; init; }
    [JsonPropertyName("springPlacementsTarget")] public int SpringPlacementsTarget { get; init; }
    [JsonPropertyName("legalCoords")] public List<int>? LegalCoords { get; init; }
    [JsonPropertyName("legalMoves")] public Dictionary<string, List<int>>? LegalMoves { get; init; }
    [JsonPropertyName("seats")] public required List<SeatSlotDto> Seats { get; init; }
    [JsonPropertyName("version")] public int Version { get; init; }
    [JsonPropertyName("winnerSeat")] public string? WinnerSeat { get; init; }
    [JsonPropertyName("lastEvent")] public string? LastEvent { get; init; }
    [JsonPropertyName("turnNumber")] public int TurnNumber { get; init; }
    /// <summary>True when Host is alone in waiting and may fill Opponent with the computer.</summary>
    [JsonPropertyName("canStartVsComputer")] public bool CanStartVsComputer { get; init; }
    /// <summary>True when the Opponent seat is the LAN computer (not a second phone).</summary>
    [JsonPropertyName("opponentIsAi")] public bool OpponentIsAi { get; init; }
}

public sealed class BoardDto
{
    [JsonPropertyName("pieces")] public required List<PieceDto> Pieces { get; init; }
}

public sealed class PieceDto
{
    [JsonPropertyName("id")] public required string Id { get; init; }
    [JsonPropertyName("type")] public required string Type { get; init; }
    [JsonPropertyName("seat")] public required string Seat { get; init; }
    [JsonPropertyName("coord")] public int Coord { get; init; }
}

public sealed class SeatSlotDto
{
    [JsonPropertyName("seat")] public required string Seat { get; init; }
    [JsonPropertyName("playerId")] public string? PlayerId { get; init; }
    [JsonPropertyName("role")] public required string Role { get; init; }
}

public sealed class CreateMatchRequest
{
    [JsonPropertyName("mode")] public string Mode { get; init; } = "realtime";
    [JsonPropertyName("ruleset")] public string Ruleset { get; init; } = "garden-v1";
    [JsonPropertyName("seatAssignment")] public string SeatAssignment { get; init; } = "open";
}

public sealed class JoinResponse
{
    [JsonPropertyName("matchId")] public required string MatchId { get; init; }
    [JsonPropertyName("seat")] public required string Seat { get; init; }
    [JsonPropertyName("playerId")] public required string PlayerId { get; init; }
    [JsonPropertyName("role")] public required string Role { get; init; }
    [JsonPropertyName("snapshot")] public required MatchSnapshotDto Snapshot { get; init; }
}

public sealed class MoveRequest
{
    [JsonPropertyName("version")] public int Version { get; init; }
    [JsonPropertyName("playerId")] public string? PlayerId { get; init; }
    [JsonPropertyName("action")] public required ActionDto Action { get; init; }
}

public sealed class ActionDto
{
    [JsonPropertyName("type")] public required string Type { get; init; }
    [JsonPropertyName("pieceType")] public string? PieceType { get; init; }
    [JsonPropertyName("fromCoord")] public int? FromCoord { get; init; }
    [JsonPropertyName("toCoord")] public int? ToCoord { get; init; }
    [JsonPropertyName("pieceId")] public string? PieceId { get; init; }
}

public sealed class MoveSuccessResponse
{
    [JsonPropertyName("snapshot")] public required MatchSnapshotDto Snapshot { get; init; }
    [JsonPropertyName("event")] public required object Event { get; init; }
}

public sealed class ErrorResponse
{
    [JsonPropertyName("code")] public required string Code { get; init; }
    [JsonPropertyName("reason")] public string? Reason { get; init; }
    [JsonPropertyName("version")] public int? Version { get; init; }
}

public sealed class WsEnvelope
{
    [JsonPropertyName("type")] public required string Type { get; init; }
    [JsonPropertyName("match")] public MatchSnapshotDto? Match { get; init; }
    [JsonPropertyName("code")] public string? Code { get; init; }
    [JsonPropertyName("reason")] public string? Reason { get; init; }
    [JsonPropertyName("version")] public int? Version { get; init; }
    [JsonPropertyName("seat")] public string? Seat { get; init; }
    [JsonPropertyName("playerId")] public string? PlayerId { get; init; }
    [JsonPropertyName("role")] public string? Role { get; init; }
}

public static class SeatNames
{
    public const string Host = "host";
    public const string Opponent = "opponent";
    public const string Spectator = "spectator";

    public static string FromSeat(Seat seat) => seat == Seat.Host ? Host : Opponent;

    public static bool TryParseSeat(string? value, out Seat seat)
    {
        if (string.Equals(value, Host, StringComparison.OrdinalIgnoreCase))
        {
            seat = Seat.Host;
            return true;
        }

        if (string.Equals(value, Opponent, StringComparison.OrdinalIgnoreCase))
        {
            seat = Seat.Opponent;
            return true;
        }

        seat = default;
        return false;
    }

    public static string PhaseName(MatchPhase phase) => phase.ToString();

    public static string PieceName(PieceType type) => type.ToString();

    public static bool TryParsePiece(string? value, out PieceType type) =>
        Enum.TryParse(value, ignoreCase: true, out type);
}
