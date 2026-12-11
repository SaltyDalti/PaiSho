using System.Collections.Concurrent;
using PaiSho.Domain;
using PaiSho.Pieces;

namespace PaiSho.LanHost.Match;

/// <summary>
/// One-match authoritative engine. Validates place/move/resign with Domain rules.
/// Spring through Play turns; portfolio core (HouseExtras off).
/// </summary>
public sealed class MatchEngine
{
    public const int SpringFlowerCount = 6;
    public const int HandSize = 7;
    public const int TurnsBeforeHoldRelease = 3;
    public const int DefaultPort = 5080;

    private readonly object _gate = new();
    private readonly Random _rng;
    private int _nextPieceId = 1;

    private string _matchId = "";
    private string _status = "waiting";
    private MatchPhase _phase = MatchPhase.Spring;
    private Seat _currentSeat = Seat.Host;
    private int _version;
    private Seat? _winnerSeat;
    private string? _lastEvent;
    private int _turnNumber = 1;
    private int _springPlacements;
    private bool _actionTaken;
    private readonly Dictionary<Seat, string?> _seatPlayers = new()
    {
        [Seat.Host] = null,
        [Seat.Opponent] = null
    };
    private readonly ConcurrentDictionary<string, string> _spectators = new();
    private readonly List<LivePiece> _pieces = new();
    private readonly Dictionary<Seat, List<PieceType>> _reserve = new();
    private readonly Dictionary<Seat, List<PieceType>> _hand = new();
    private readonly Dictionary<Seat, List<PieceType>> _hold = new();
    private readonly Dictionary<Seat, PieceType?> _springDraw = new();
    private readonly Dictionary<Seat, int> _playTurnsFinished = new();

    public MatchEngine(int? seed = null)
    {
        _rng = seed.HasValue ? new Random(seed.Value) : new Random();
        MatchRules.UsePortfolioCore();
        ResetInternal("m_lan");
    }

    public string MatchId
    {
        get { lock (_gate) return _matchId; }
    }

    public MatchSnapshotDto CreateNew(string? matchId = null)
    {
        lock (_gate)
        {
            ResetInternal(matchId ?? ("m_" + Guid.NewGuid().ToString("N")[..10]));
            return BuildSnapshotUnlocked();
        }
    }

    public JoinResponse Join(string? preferredPlayerId = null)
    {
        lock (_gate)
        {
            string playerId = string.IsNullOrWhiteSpace(preferredPlayerId)
                ? "p_" + Guid.NewGuid().ToString("N")[..12]
                : preferredPlayerId.Trim();

            // Never let a phone claim the reserved computer id.
            if (SimpleMatchAi.IsAiPlayerId(playerId))
                playerId = "p_" + Guid.NewGuid().ToString("N")[..12];

            // Reconnect: same playerId keeps their seat.
            foreach (Seat seat in new[] { Seat.Host, Seat.Opponent })
            {
                if (_seatPlayers[seat] == playerId)
                {
                    return new JoinResponse
                    {
                        MatchId = _matchId,
                        Seat = SeatNames.FromSeat(seat),
                        PlayerId = playerId,
                        Role = "player",
                        Snapshot = BuildSnapshotUnlocked()
                    };
                }
            }

            if (_spectators.ContainsKey(playerId))
            {
                return new JoinResponse
                {
                    MatchId = _matchId,
                    Seat = SeatNames.Spectator,
                    PlayerId = playerId,
                    Role = "spectator",
                    Snapshot = BuildSnapshotUnlocked()
                };
            }

            if (_seatPlayers[Seat.Host] == null)
            {
                _seatPlayers[Seat.Host] = playerId;
                MaybeStartSpringUnlocked();
                _lastEvent = "host_joined";
                BumpVersionUnlocked();
                return new JoinResponse
                {
                    MatchId = _matchId,
                    Seat = SeatNames.Host,
                    PlayerId = playerId,
                    Role = "player",
                    Snapshot = BuildSnapshotUnlocked()
                };
            }

            if (_seatPlayers[Seat.Opponent] == null)
            {
                _seatPlayers[Seat.Opponent] = playerId;
                MaybeStartSpringUnlocked();
                _lastEvent = "opponent_joined";
                BumpVersionUnlocked();
                return new JoinResponse
                {
                    MatchId = _matchId,
                    Seat = SeatNames.Opponent,
                    PlayerId = playerId,
                    Role = "player",
                    Snapshot = BuildSnapshotUnlocked()
                };
            }

            _spectators[playerId] = SeatNames.Spectator;
            _lastEvent = "spectator_joined";
            BumpVersionUnlocked();
            return new JoinResponse
            {
                MatchId = _matchId,
                Seat = SeatNames.Spectator,
                PlayerId = playerId,
                Role = "spectator",
                Snapshot = BuildSnapshotUnlocked()
            };
        }
    }

    public MatchSnapshotDto GetSnapshot()
    {
        lock (_gate) return BuildSnapshotUnlocked();
    }

    /// <summary>
    /// Host alone in waiting: seat the computer as Opponent and begin Spring.
    /// Disabled once a second phone has claimed Opponent.
    /// </summary>
    public MoveOutcome StartVsComputer(string? hostPlayerId)
    {
        lock (_gate)
        {
            if (string.IsNullOrWhiteSpace(hostPlayerId))
                return MoveOutcome.Fail("403", "missing_player", _version);

            if (!TrySeatForPlayer(hostPlayerId, out Seat seat) || seat != Seat.Host)
                return MoveOutcome.Fail("403", "host_only", _version);

            if (_status != "waiting")
                return MoveOutcome.Fail("422", "match_already_started", _version);

            if (_seatPlayers[Seat.Opponent] != null)
                return MoveOutcome.Fail("422", "opponent_already_seated", _version);

            _seatPlayers[Seat.Opponent] = SimpleMatchAi.PlayerId;
            MaybeStartSpringUnlocked();
            _lastEvent = "ai_opponent_seated";
            BumpVersionUnlocked();
            // Host opens Spring; no AI turn yet.
            return MoveOutcome.Success(BuildSnapshotUnlocked(), _lastEvent!);
        }
    }

    public MoveOutcome TryApplyMove(string? playerId, MoveRequest request)
    {
        lock (_gate)
        {
            if (string.IsNullOrWhiteSpace(playerId))
                return MoveOutcome.Fail("403", "missing_player", _version);

            if (SimpleMatchAi.IsAiPlayerId(playerId))
                return MoveOutcome.Fail("403", "ai_moves_are_server_only", _version);

            if (!TrySeatForPlayer(playerId, out Seat seat))
                return MoveOutcome.Fail("403", "spectators_cannot_move", _version);

            if (_status is "finished" or "aborted")
                return MoveOutcome.Fail("422", "match_over", _version);

            if (_status == "waiting")
                return MoveOutcome.Fail("422", "waiting_for_players", _version);

            if (request.Version != _version)
                return MoveOutcome.Fail("409", "version_conflict", _version);

            if (_currentSeat != seat)
                return MoveOutcome.Fail("403", "not_your_turn", _version);

            string actionType = (request.Action.Type ?? "").Trim().ToLowerInvariant();
            MoveOutcome outcome = actionType switch
            {
                "place" => ApplyPlaceUnlocked(seat, request.Action),
                "move" => ApplyMoveUnlocked(seat, request.Action),
                "end_turn" => ApplyEndTurnUnlocked(seat),
                "resign" => ApplyResignUnlocked(seat),
                _ => MoveOutcome.Fail("422", $"unknown_action:{actionType}", _version)
            };

            if (!outcome.Ok)
                return outcome;

            PlayAiUntilHumanUnlocked();
            return MoveOutcome.Success(BuildSnapshotUnlocked(), _lastEvent ?? outcome.Event!);
        }
    }

    private void PlayAiUntilHumanUnlocked()
    {
        const int maxAiSteps = 64;
        for (int i = 0; i < maxAiSteps; i++)
        {
            if (_status is "finished" or "aborted" or "waiting")
                return;

            if (!SimpleMatchAi.IsAiPlayerId(_seatPlayers[_currentSeat]))
                return;

            ActionDto? action = SimpleMatchAi.ChooseAction(
                _phase,
                _currentSeat,
                _springDraw[_currentSeat],
                _hand[_currentSeat],
                _pieces.Where(p => p.Seat == _currentSeat)
                    .Select(p => (p.Id, p.Type, p.Coordinate))
                    .ToList(),
                IsOccupiedUnlocked,
                _playTurnsFinished[_currentSeat] >= TurnsBeforeHoldRelease,
                _rng);

            MoveOutcome step;
            if (action == null)
            {
                // No legal Domain action — resign so the match cannot soft-lock.
                step = ApplyResignUnlocked(_currentSeat);
            }
            else
            {
                string type = (action.Type ?? "").Trim().ToLowerInvariant();
                step = type switch
                {
                    "place" => ApplyPlaceUnlocked(_currentSeat, action),
                    "move" => ApplyMoveUnlocked(_currentSeat, action),
                    _ => MoveOutcome.Fail("422", "ai_bad_action", _version)
                };

                if (!step.Ok)
                    step = ApplyResignUnlocked(_currentSeat);
            }

            if (!step.Ok || _status is "finished" or "aborted")
                return;
        }
    }

    private MoveOutcome ApplyPlaceUnlocked(Seat seat, ActionDto action)
    {
        if (_actionTaken)
            return MoveOutcome.Fail("422", "already_acted_this_turn", _version);

        if (!SeatNames.TryParsePiece(action.PieceType, out PieceType type))
            return MoveOutcome.Fail("422", "missing_or_invalid_pieceType", _version);

        if (!action.ToCoord.HasValue)
            return MoveOutcome.Fail("422", "missing_toCoord", _version);

        int toCoord = action.ToCoord.Value;
        bool hasReserve = HasTileAvailableUnlocked(seat, type);
        bool unlocked = _playTurnsFinished[seat] >= TurnsBeforeHoldRelease;
        var intent = new PlacementIntent(_phase, seat, type, toCoord, hasReserve, unlocked);
        PlacementResult result = PlacementRules.Evaluate(intent, IsOccupiedUnlocked);
        if (!result.IsAllowed)
            return MoveOutcome.Fail("422", $"illegal_action:{result.Reason}", _version);

        if (_phase == MatchPhase.Spring)
        {
            if (_springDraw[seat] != type)
                return MoveOutcome.Fail("422", "illegal_action:WrongOpeningFlower", _version);
            _springDraw[seat] = null;
            _springPlacements++;
        }
        else
        {
            if (!_hand[seat].Remove(type))
                return MoveOutcome.Fail("422", "illegal_action:PieceNotInReserve", _version);
        }

        var piece = new LivePiece($"p{_nextPieceId++}", seat, type, toCoord);
        _pieces.Add(piece);
        _actionTaken = true;
        _lastEvent = $"place:{SeatNames.FromSeat(seat)}:{type}:{toCoord}";

        // Phone-friendly: one successful action ends the turn.
        AdvanceAfterActionUnlocked();
        BumpVersionUnlocked();
        return MoveOutcome.Success(BuildSnapshotUnlocked(), _lastEvent!);
    }

    private MoveOutcome ApplyMoveUnlocked(Seat seat, ActionDto action)
    {
        if (_phase != MatchPhase.Play)
            return MoveOutcome.Fail("422", "illegal_action:WrongPhase", _version);

        if (_actionTaken)
            return MoveOutcome.Fail("422", "already_acted_this_turn", _version);

        LivePiece? piece = null;
        if (!string.IsNullOrWhiteSpace(action.PieceId))
            piece = _pieces.FirstOrDefault(p => p.Id == action.PieceId);
        else if (action.FromCoord.HasValue)
            piece = _pieces.FirstOrDefault(p => p.Coordinate == action.FromCoord.Value);

        if (piece == null)
            return MoveOutcome.Fail("422", "illegal_action:MissingPiece", _version);

        if (piece.Seat != seat)
            return MoveOutcome.Fail("422", "illegal_action:NotYourPiece", _version);

        if (!action.ToCoord.HasValue)
            return MoveOutcome.Fail("422", "missing_toCoord", _version);

        int toCoord = action.ToCoord.Value;
        LivePiece? occupant = _pieces.FirstOrDefault(p => p.Coordinate == toCoord && p.Id != piece.Id);

        // Empty-slide geometry, treating a capture destination as vacant for pathing
        // (Domain MovementRules returns empty landings only).
        List<int> legal = MovementRules.GetLegalMoves(
            piece.Type,
            piece.Coordinate,
            seasonalBonus: 0,
            c => IsOccupiedUnlocked(c) && c != toCoord);

        if (!legal.Contains(toCoord))
            return MoveOutcome.Fail("422", "illegal_action:IllegalMove", _version);

        if (occupant != null)
        {
            if (occupant.Seat == piece.Seat)
                return MoveOutcome.Fail("422", "illegal_action:Blocked", _version);

            var attackerBp = new BoardPiece(piece.Seat, piece.Type, toCoord);
            var targetBp = new BoardPiece(occupant.Seat, occupant.Type, toCoord);
            if (CaptureRules.EvaluateLanding(attackerBp, targetBp, GardenSeason.Spring)
                != CaptureDenyReason.None)
            {
                return MoveOutcome.Fail("422", "illegal_action:CannotCapture", _version);
            }
        }

        // Landing garden color for basic flowers (Domain garden sets; Neutral for most stride-20).
        if (PlacementRules.IsBasicFlower(piece.Type))
        {
            bool white = PlacementRules.IsWhiteFlower(piece.Type);
            if (!GardenRules.AllowsFlowerColor(white, toCoord) || GardenRules.IsPort(toCoord))
                return MoveOutcome.Fail("422", "illegal_action:WrongGarden", _version);
        }

        piece.Coordinate = toCoord;
        if (occupant != null)
            _pieces.Remove(occupant);
        _actionTaken = true;
        _lastEvent = $"move:{piece.Id}:{toCoord}";

        if (VictoryRules.HasHarmonicRing(seat, ToBoardPiecesUnlocked()))
        {
            _winnerSeat = seat;
            _phase = MatchPhase.End;
            _status = "finished";
            _lastEvent += ":ring_win";
            BumpVersionUnlocked();
            return MoveOutcome.Success(BuildSnapshotUnlocked(), _lastEvent!);
        }

        AdvanceAfterActionUnlocked();
        BumpVersionUnlocked();
        return MoveOutcome.Success(BuildSnapshotUnlocked(), _lastEvent!);
    }

    private MoveOutcome ApplyEndTurnUnlocked(Seat seat)
    {
        if (!_actionTaken)
            return MoveOutcome.Fail("422", "must_act_before_end_turn", _version);

        AdvanceAfterActionUnlocked();
        _lastEvent = $"end_turn:{SeatNames.FromSeat(seat)}";
        BumpVersionUnlocked();
        return MoveOutcome.Success(BuildSnapshotUnlocked(), _lastEvent!);
    }

    private MoveOutcome ApplyResignUnlocked(Seat seat)
    {
        Seat winner = seat == Seat.Host ? Seat.Opponent : Seat.Host;
        _winnerSeat = winner;
        _phase = MatchPhase.End;
        _status = "finished";
        _lastEvent = $"resign:{SeatNames.FromSeat(seat)}";
        BumpVersionUnlocked();
        return MoveOutcome.Success(BuildSnapshotUnlocked(), _lastEvent!);
    }

    private void AdvanceAfterActionUnlocked()
    {
        if (_status == "finished")
            return;

        // end_turn path may call this when action already consumed; spring/play share handoff.
        if (_phase == MatchPhase.Spring && _springPlacements >= SpringFlowerCount)
        {
            _phase = MatchPhase.Play;
            _status = "active";
            DealHandsUnlocked();
            _lastEvent = (_lastEvent ?? "") + ":spring_complete";
        }
        else if (_phase == MatchPhase.Play && _actionTaken)
        {
            _playTurnsFinished[_currentSeat]++;
            if (_playTurnsFinished[_currentSeat] == TurnsBeforeHoldRelease)
                ReleaseHoldUnlocked(_currentSeat);
        }

        _currentSeat = _currentSeat == Seat.Host ? Seat.Opponent : Seat.Host;
        _turnNumber++;
        _actionTaken = false;

        if (_phase == MatchPhase.Spring)
            PrepareSpringDrawUnlocked(_currentSeat);
        else if (_phase == MatchPhase.Play)
            DrawUpToHandUnlocked(_currentSeat);
    }

    private void MaybeStartSpringUnlocked()
    {
        if (_seatPlayers[Seat.Host] == null || _seatPlayers[Seat.Opponent] == null)
            return;

        if (_status != "waiting")
            return;

        _status = "spring";
        _phase = MatchPhase.Spring;
        _currentSeat = Seat.Host;
        _turnNumber = 1;
        _springPlacements = 0;
        _actionTaken = false;
        PrepareSpringDrawUnlocked(Seat.Host);
        _lastEvent = "spring_started";
    }

    private void PrepareSpringDrawUnlocked(Seat seat)
    {
        _springDraw[seat] = DrawUntilBasicFlowerUnlocked(seat);
    }

    private PieceType? DrawUntilBasicFlowerUnlocked(Seat seat)
    {
        while (_reserve[seat].Count > 0)
        {
            PieceType drawn = DrawRandomUnlocked(seat);
            if (PlacementRules.IsBasicFlower(drawn))
                return drawn;
            _hold[seat].Add(drawn);
        }

        return null;
    }

    private PieceType DrawRandomUnlocked(Seat seat)
    {
        int index = _rng.Next(_reserve[seat].Count);
        PieceType drawn = _reserve[seat][index];
        _reserve[seat].RemoveAt(index);
        return drawn;
    }

    private void DealHandsUnlocked()
    {
        foreach (Seat seat in new[] { Seat.Host, Seat.Opponent })
        {
            _hand[seat].Clear();
            _springDraw[seat] = null;
            while (_hand[seat].Count < HandSize && _reserve[seat].Count > 0)
                _hand[seat].Add(DrawRandomUnlocked(seat));
        }
    }

    private void DrawUpToHandUnlocked(Seat seat)
    {
        while (_hand[seat].Count < HandSize && _reserve[seat].Count > 0)
            _hand[seat].Add(DrawRandomUnlocked(seat));
    }

    private void ReleaseHoldUnlocked(Seat seat)
    {
        if (_hold[seat].Count == 0)
            return;
        _reserve[seat].AddRange(_hold[seat]);
        _hold[seat].Clear();
    }

    private bool HasTileAvailableUnlocked(Seat seat, PieceType type)
    {
        if (_phase == MatchPhase.Spring)
            return _springDraw[seat] == type;
        return _hand[seat].Contains(type);
    }

    private bool IsOccupiedUnlocked(int coord) =>
        _pieces.Any(p => p.Coordinate == coord);

    private bool TrySeatForPlayer(string playerId, out Seat seat)
    {
        foreach (var pair in _seatPlayers)
        {
            if (pair.Value == playerId)
            {
                seat = pair.Key;
                return true;
            }
        }

        seat = default;
        return false;
    }

    private List<BoardPiece> ToBoardPiecesUnlocked()
    {
        var list = new List<BoardPiece>(_pieces.Count);
        foreach (LivePiece p in _pieces)
            list.Add(new BoardPiece(p.Seat, p.Type, p.Coordinate));
        return list;
    }

    private void BumpVersionUnlocked() => _version++;

    private void ResetInternal(string matchId)
    {
        _matchId = matchId;
        _status = "waiting";
        _phase = MatchPhase.Spring;
        _currentSeat = Seat.Host;
        _version = 0;
        _winnerSeat = null;
        _lastEvent = "created";
        _turnNumber = 1;
        _springPlacements = 0;
        _actionTaken = false;
        _nextPieceId = 1;
        _seatPlayers[Seat.Host] = null;
        _seatPlayers[Seat.Opponent] = null;
        _spectators.Clear();
        _pieces.Clear();

        foreach (Seat seat in new[] { Seat.Host, Seat.Opponent })
        {
            _reserve[seat] = BuildReserveBag();
            _hand[seat] = new List<PieceType>();
            _hold[seat] = new List<PieceType>();
            _springDraw[seat] = null;
            _playTurnsFinished[seat] = 0;
        }
    }

    private static List<PieceType> BuildReserveBag()
    {
        var tiles = new List<PieceType>();
        foreach (PieceType flower in StartingReserves.Flowers)
        {
            for (int i = 0; i < StartingReserves.FlowerCount; i++)
                tiles.Add(flower);
        }

        foreach (PieceType accent in StartingReserves.Accents)
        {
            for (int i = 0; i < StartingReserves.AccentCount; i++)
                tiles.Add(accent);
        }

        return tiles;
    }

    private MatchSnapshotDto BuildSnapshotUnlocked()
    {
        var reserves = new Dictionary<string, Dictionary<string, int>>();
        var hands = new Dictionary<string, List<string>>();
        var hold = new Dictionary<string, List<string>>();
        var springDraw = new Dictionary<string, string?>();

        foreach (Seat seat in new[] { Seat.Host, Seat.Opponent })
        {
            string key = SeatNames.FromSeat(seat);
            reserves[key] = CountTypes(_reserve[seat]);
            hands[key] = _hand[seat].Select(SeatNames.PieceName).ToList();
            hold[key] = _hold[seat].Select(SeatNames.PieceName).ToList();
            springDraw[key] = _springDraw[seat]?.ToString();
        }

        List<int>? legalCoords = null;
        Dictionary<string, List<int>>? legalMoves = null;
        if ((_status is "spring" or "active") && !_actionTaken)
        {
            if (_phase == MatchPhase.Spring)
            {
                PieceType? draw = _springDraw[_currentSeat];
                if (draw.HasValue)
                {
                    legalCoords = new List<int>();
                    foreach (int coord in BoardCoords.LegalPoints)
                    {
                        var intent = new PlacementIntent(
                            MatchPhase.Spring,
                            _currentSeat,
                            draw.Value,
                            coord,
                            hasReserveAvailable: true);
                        if (PlacementRules.Evaluate(intent, IsOccupiedUnlocked).IsAllowed)
                            legalCoords.Add(coord);
                    }
                }
            }
            else if (_phase == MatchPhase.Play)
            {
                legalCoords = new List<int>();
                legalMoves = new Dictionary<string, List<int>>();
                bool unlocked = _playTurnsFinished[_currentSeat] >= TurnsBeforeHoldRelease;
                foreach (PieceType type in _hand[_currentSeat].Distinct())
                {
                    foreach (int coord in BoardCoords.LegalPoints)
                    {
                        var intent = new PlacementIntent(
                            MatchPhase.Play,
                            _currentSeat,
                            type,
                            coord,
                            hasReserveAvailable: true,
                            specialTilesUnlocked: unlocked);
                        if (PlacementRules.Evaluate(intent, IsOccupiedUnlocked).IsAllowed
                            && !legalCoords.Contains(coord))
                        {
                            legalCoords.Add(coord);
                        }
                    }
                }

                foreach (LivePiece piece in _pieces.Where(p => p.Seat == _currentSeat))
                {
                    List<int> moves = MovementRules.GetLegalMoves(
                        piece.Type,
                        piece.Coordinate,
                        seasonalBonus: 0,
                        IsOccupiedUnlocked);
                    if (moves.Count > 0)
                        legalMoves[piece.Id] = moves;
                }
            }
        }

        return new MatchSnapshotDto
        {
            MatchId = _matchId,
            Status = _status,
            Phase = SeatNames.PhaseName(_phase),
            CurrentSeat = _status is "waiting" or "finished" or "aborted"
                ? null
                : SeatNames.FromSeat(_currentSeat),
            Board = new BoardDto
            {
                Pieces = _pieces.Select(p => new PieceDto
                {
                    Id = p.Id,
                    Type = SeatNames.PieceName(p.Type),
                    Seat = SeatNames.FromSeat(p.Seat),
                    Coord = p.Coordinate
                }).ToList()
            },
            Reserves = reserves,
            Hands = hands,
            Hold = hold,
            SpringDraw = springDraw,
            SpringPlacements = _springPlacements,
            SpringPlacementsTarget = SpringFlowerCount,
            LegalCoords = legalCoords,
            LegalMoves = legalMoves,
            Seats = new List<SeatSlotDto>
            {
                new()
                {
                    Seat = SeatNames.Host,
                    PlayerId = _seatPlayers[Seat.Host],
                    Role = _seatPlayers[Seat.Host] == null ? "open" : "player"
                },
                new()
                {
                    Seat = SeatNames.Opponent,
                    PlayerId = _seatPlayers[Seat.Opponent],
                    Role = OpponentRoleUnlocked()
                }
            },
            Version = _version,
            WinnerSeat = _winnerSeat.HasValue ? SeatNames.FromSeat(_winnerSeat.Value) : null,
            LastEvent = _lastEvent,
            TurnNumber = _turnNumber,
            CanStartVsComputer = _status == "waiting"
                && _seatPlayers[Seat.Host] != null
                && _seatPlayers[Seat.Opponent] == null,
            OpponentIsAi = SimpleMatchAi.IsAiPlayerId(_seatPlayers[Seat.Opponent])
        };
    }

    private string OpponentRoleUnlocked()
    {
        string? id = _seatPlayers[Seat.Opponent];
        if (id == null)
            return "open";
        if (SimpleMatchAi.IsAiPlayerId(id))
            return "ai";
        return "player";
    }

    private static Dictionary<string, int> CountTypes(List<PieceType> tiles)
    {
        var counts = new Dictionary<string, int>();
        foreach (PieceType type in tiles)
        {
            string key = SeatNames.PieceName(type);
            counts.TryGetValue(key, out int n);
            counts[key] = n + 1;
        }

        return counts;
    }

    private sealed class LivePiece
    {
        public string Id { get; }
        public Seat Seat { get; }
        public PieceType Type { get; }
        public int Coordinate { get; set; }

        public LivePiece(string id, Seat seat, PieceType type, int coordinate)
        {
            Id = id;
            Seat = seat;
            Type = type;
            Coordinate = coordinate;
        }
    }
}

public readonly struct MoveOutcome
{
    public bool Ok { get; }
    public string? Code { get; }
    public string? Reason { get; }
    public int Version { get; }
    public MatchSnapshotDto? Snapshot { get; }
    public string? Event { get; }

    private MoveOutcome(bool ok, string? code, string? reason, int version, MatchSnapshotDto? snapshot, string? evt)
    {
        Ok = ok;
        Code = code;
        Reason = reason;
        Version = version;
        Snapshot = snapshot;
        Event = evt;
    }

    public static MoveOutcome Success(MatchSnapshotDto snapshot, string evt) =>
        new(true, null, null, snapshot.Version, snapshot, evt);

    public static MoveOutcome Fail(string code, string reason, int version) =>
        new(false, code, reason, version, null, null);
}
