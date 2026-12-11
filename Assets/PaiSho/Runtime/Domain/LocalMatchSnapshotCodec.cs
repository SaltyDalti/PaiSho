using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using PaiSho.Pieces;

namespace PaiSho.Domain
{
    /// <summary>Deterministic JSON encode/decode for <see cref="LocalMatchSnapshot"/> (no UnityEngine).</summary>
    public static class LocalMatchSnapshotCodec
    {
        public static string Serialize(LocalMatchSnapshot snapshot)
        {
            if (snapshot == null)
                throw new ArgumentNullException(nameof(snapshot));

            var sb = new StringBuilder(1024);
            sb.Append('{');
            WriteInt(sb, "schemaVersion", snapshot.SchemaVersion, first: true);
            WriteBool(sb, "aiEnabled", snapshot.AiEnabled);
            WriteBool(sb, "houseExtrasEnabled", snapshot.HouseExtrasEnabled);
            WriteString(sb, "phase", snapshot.Phase.ToString());
            WriteString(sb, "currentSeat", snapshot.CurrentSeat.ToString());
            WriteInt(sb, "turnNumber", snapshot.TurnNumber);
            WriteBool(sb, "turnComplete", snapshot.TurnComplete);
            WriteBool(sb, "pendingBonusMove", snapshot.PendingBonusMove);
            WriteInt(sb, "springPlacements", snapshot.SpringPlacements);
            WriteInt(sb, "playTurnsCompleted", snapshot.PlayTurnsCompleted);
            WriteInt(sb, "seasonIndex", snapshot.SeasonIndex);
            WriteInt(sb, "seasonTurnCounter", snapshot.SeasonTurnCounter);
            WriteBool(sb, "hostPlacedThisTurn", snapshot.HostPlacedThisTurn);
            WriteBool(sb, "opponentPlacedThisTurn", snapshot.OpponentPlacedThisTurn);

            sb.Append(",\"board\":[");
            LocalMatchBoardPiece[] board = snapshot.Board ?? Array.Empty<LocalMatchBoardPiece>();
            for (int i = 0; i < board.Length; i++)
            {
                if (i > 0) sb.Append(',');
                WriteBoardPiece(sb, board[i]);
            }

            sb.Append("],\"host\":");
            WriteSide(sb, snapshot.Host ?? new LocalMatchSideState());
            sb.Append(",\"opponent\":");
            WriteSide(sb, snapshot.Opponent ?? new LocalMatchSideState());

            sb.Append(",\"captures\":[");
            LocalMatchCapture[] captures = snapshot.Captures ?? Array.Empty<LocalMatchCapture>();
            for (int i = 0; i < captures.Length; i++)
            {
                if (i > 0) sb.Append(',');
                WriteCapture(sb, captures[i]);
            }

            sb.Append("],\"movedCoordsThisTurn\":[");
            int[] moved = snapshot.MovedCoordsThisTurn ?? Array.Empty<int>();
            for (int i = 0; i < moved.Length; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(moved[i].ToString(CultureInfo.InvariantCulture));
            }

            sb.Append("],\"boatCargo\":[");
            LocalMatchBoatCargo[] cargo = snapshot.BoatCargo ?? Array.Empty<LocalMatchBoatCargo>();
            for (int i = 0; i < cargo.Length; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append('{');
                WriteInt(sb, "boatCoord", cargo[i].BoatCoord, first: true);
                WriteString(sb, "cargoSeat", cargo[i].CargoSeat.ToString());
                WriteString(sb, "cargoType", cargo[i].CargoType.ToString());
                WriteBool(sb, "hasMovedSincePlaced", cargo[i].HasMovedSincePlaced);
                WriteFloat(sb, "boardYawDegrees", cargo[i].BoardYawDegrees);
                sb.Append('}');
            }

            sb.Append("]}");
            return sb.ToString();
        }

        public static bool TryDeserialize(string json, out LocalMatchSnapshot snapshot, out string error)
        {
            snapshot = null;
            error = null;
            if (string.IsNullOrWhiteSpace(json))
            {
                error = "empty";
                return false;
            }

            try
            {
                var parser = new JsonParser(json);
                Dictionary<string, object> root = parser.ParseObject();
                var result = new LocalMatchSnapshot();

                result.SchemaVersion = ReadInt(root, "schemaVersion", LocalMatchSnapshot.CurrentSchemaVersion);
                result.AiEnabled = ReadBool(root, "aiEnabled", false);
                result.HouseExtrasEnabled = ReadBool(root, "houseExtrasEnabled", false);

                if (!TryParsePhase(ReadString(root, "phase", "Spring"), out MatchPhase phase))
                {
                    error = "bad phase";
                    return false;
                }

                result.Phase = phase;

                if (!TryParseSeat(ReadString(root, "currentSeat", "Host"), out Seat seat))
                {
                    error = "bad currentSeat";
                    return false;
                }

                result.CurrentSeat = seat;
                result.TurnNumber = ReadInt(root, "turnNumber", 1);
                result.TurnComplete = ReadBool(root, "turnComplete", false);
                result.PendingBonusMove = ReadBool(root, "pendingBonusMove", false);
                result.SpringPlacements = ReadInt(root, "springPlacements", 0);
                result.PlayTurnsCompleted = ReadInt(root, "playTurnsCompleted", 0);
                result.SeasonIndex = ReadInt(root, "seasonIndex", 0);
                result.SeasonTurnCounter = ReadInt(root, "seasonTurnCounter", 0);
                result.HostPlacedThisTurn = ReadBool(root, "hostPlacedThisTurn", false);
                result.OpponentPlacedThisTurn = ReadBool(root, "opponentPlacedThisTurn", false);

                result.Board = ReadBoard(root);
                result.Host = ReadSide(root, "host");
                result.Opponent = ReadSide(root, "opponent");
                result.Captures = ReadCaptures(root);
                result.MovedCoordsThisTurn = ReadIntArray(root, "movedCoordsThisTurn");
                result.BoatCargo = ReadBoatCargo(root);

                if (!TryValidate(result, out error))
                    return false;

                snapshot = result;
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        public static bool TryValidate(LocalMatchSnapshot snapshot, out string error)
        {
            error = null;
            if (snapshot == null)
            {
                error = "null";
                return false;
            }

            if (snapshot.SchemaVersion != LocalMatchSnapshot.CurrentSchemaVersion)
            {
                error = "schemaVersion";
                return false;
            }

            if (snapshot.Phase == MatchPhase.End)
            {
                error = "ended";
                return false;
            }

            if (snapshot.TurnNumber < 1)
            {
                error = "turnNumber";
                return false;
            }

            if (snapshot.SeasonIndex < 0 || snapshot.SeasonIndex > 3)
            {
                error = "seasonIndex";
                return false;
            }

            if (snapshot.Host == null || snapshot.Opponent == null)
            {
                error = "sides";
                return false;
            }

            LocalMatchBoardPiece[] board = snapshot.Board ?? Array.Empty<LocalMatchBoardPiece>();
            var seen = new HashSet<int>();
            for (int i = 0; i < board.Length; i++)
            {
                LocalMatchBoardPiece piece = board[i];
                if (piece == null)
                {
                    error = "null piece";
                    return false;
                }

                if (piece.Coord < 0)
                {
                    error = "piece coord";
                    return false;
                }

                if (!seen.Add(piece.Coord))
                {
                    error = "duplicate coord";
                    return false;
                }
            }

            return true;
        }

        private static void WriteBoardPiece(StringBuilder sb, LocalMatchBoardPiece piece)
        {
            sb.Append('{');
            WriteString(sb, "seat", piece.Seat.ToString(), first: true);
            WriteString(sb, "type", piece.Type.ToString());
            WriteInt(sb, "coord", piece.Coord);
            WriteBool(sb, "hasMovedSincePlaced", piece.HasMovedSincePlaced);
            WriteBool(sb, "hasMovedThisTurn", piece.HasMovedThisTurn);
            WriteBool(sb, "isNewThisTurn", piece.IsNewThisTurn);
            WriteInt(sb, "turnsSinceMoved", piece.TurnsSinceMoved);
            WriteInt(sb, "turnsSinceHarmonized", piece.TurnsSinceHarmonized);
            WriteInt(sb, "wiltLevel", piece.WiltLevel);
            WriteBool(sb, "isGhost", piece.IsGhost);
            WriteBool(sb, "freezeWiltNextTurn", piece.FreezeWiltNextTurn);
            WriteFloat(sb, "boardYawDegrees", piece.BoardYawDegrees);
            sb.Append('}');
        }

        private static void WriteSide(StringBuilder sb, LocalMatchSideState side)
        {
            sb.Append('{');
            WritePieceArray(sb, "reserve", side.Reserve, first: true);
            WritePieceArray(sb, "hand", side.Hand);
            WritePieceArray(sb, "onHold", side.OnHold);
            if (side.SpringDraw.HasValue)
                WriteString(sb, "springDraw", side.SpringDraw.Value.ToString());
            else
            {
                sb.Append(",\"springDraw\":null");
            }

            WriteInt(sb, "playTurns", side.PlayTurns);
            sb.Append('}');
        }

        private static void WriteCapture(StringBuilder sb, LocalMatchCapture capture)
        {
            sb.Append('{');
            WriteString(sb, "owner", capture.Owner.ToString(), first: true);
            WriteString(sb, "type", capture.Type.ToString());
            WriteInt(sb, "coord", capture.Coord);
            WriteString(sb, "capturedBy", capture.CapturedBy.ToString());
            sb.Append('}');
        }

        private static void WritePieceArray(StringBuilder sb, string key, PieceType[] values, bool first = false)
        {
            if (!first) sb.Append(',');
            sb.Append('"').Append(key).Append("\":[");
            values ??= Array.Empty<PieceType>();
            for (int i = 0; i < values.Length; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append('"').Append(values[i]).Append('"');
            }

            sb.Append(']');
        }

        private static void WriteInt(StringBuilder sb, string key, int value, bool first = false)
        {
            if (!first) sb.Append(',');
            sb.Append('"').Append(key).Append("\":");
            sb.Append(value.ToString(CultureInfo.InvariantCulture));
        }

        private static void WriteFloat(StringBuilder sb, string key, float value, bool first = false)
        {
            if (!first) sb.Append(',');
            sb.Append('"').Append(key).Append("\":");
            sb.Append(value.ToString("R", CultureInfo.InvariantCulture));
        }

        private static void WriteBool(StringBuilder sb, string key, bool value, bool first = false)
        {
            if (!first) sb.Append(',');
            sb.Append('"').Append(key).Append("\":");
            sb.Append(value ? "true" : "false");
        }

        private static void WriteString(StringBuilder sb, string key, string value, bool first = false)
        {
            if (!first) sb.Append(',');
            sb.Append('"').Append(key).Append("\":\"");
            AppendEscaped(sb, value ?? string.Empty);
            sb.Append('"');
        }

        private static void AppendEscaped(StringBuilder sb, string value)
        {
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                switch (c)
                {
                    case '\\': sb.Append("\\\\"); break;
                    case '"': sb.Append("\\\""); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default: sb.Append(c); break;
                }
            }
        }

        private static LocalMatchBoardPiece[] ReadBoard(Dictionary<string, object> root)
        {
            if (!root.TryGetValue("board", out object raw) || !(raw is List<object> list))
                return Array.Empty<LocalMatchBoardPiece>();

            var pieces = new LocalMatchBoardPiece[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                var obj = (Dictionary<string, object>)list[i];
                if (!TryParseSeat(ReadString(obj, "seat", "Host"), out Seat seat))
                    throw new FormatException("board seat");
                if (!TryParsePiece(ReadString(obj, "type", null), out PieceType type))
                    throw new FormatException("board type");

                pieces[i] = new LocalMatchBoardPiece
                {
                    Seat = seat,
                    Type = type,
                    Coord = ReadInt(obj, "coord", -1),
                    HasMovedSincePlaced = ReadBool(obj, "hasMovedSincePlaced", false),
                    HasMovedThisTurn = ReadBool(obj, "hasMovedThisTurn", false),
                    IsNewThisTurn = ReadBool(obj, "isNewThisTurn", false),
                    TurnsSinceMoved = ReadInt(obj, "turnsSinceMoved", 0),
                    TurnsSinceHarmonized = ReadInt(obj, "turnsSinceHarmonized", 0),
                    WiltLevel = ReadInt(obj, "wiltLevel", 0),
                    IsGhost = ReadBool(obj, "isGhost", false),
                    FreezeWiltNextTurn = ReadBool(obj, "freezeWiltNextTurn", false),
                    BoardYawDegrees = ReadFloat(obj, "boardYawDegrees", 0f)
                };
            }

            return pieces;
        }

        private static LocalMatchSideState ReadSide(Dictionary<string, object> root, string key)
        {
            var side = new LocalMatchSideState();
            if (!root.TryGetValue(key, out object raw) || !(raw is Dictionary<string, object> obj))
                return side;

            side.Reserve = ReadPieceArray(obj, "reserve");
            side.Hand = ReadPieceArray(obj, "hand");
            side.OnHold = ReadPieceArray(obj, "onHold");
            side.PlayTurns = ReadInt(obj, "playTurns", 0);
            if (obj.TryGetValue("springDraw", out object drawRaw) && drawRaw != null)
            {
                if (!TryParsePiece(drawRaw as string ?? drawRaw.ToString(), out PieceType draw))
                    throw new FormatException("springDraw");
                side.SpringDraw = draw;
            }

            return side;
        }

        private static LocalMatchCapture[] ReadCaptures(Dictionary<string, object> root)
        {
            if (!root.TryGetValue("captures", out object raw) || !(raw is List<object> list))
                return Array.Empty<LocalMatchCapture>();

            var captures = new LocalMatchCapture[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                var obj = (Dictionary<string, object>)list[i];
                if (!TryParseSeat(ReadString(obj, "owner", "Host"), out Seat owner))
                    throw new FormatException("capture owner");
                if (!TryParseSeat(ReadString(obj, "capturedBy", "Opponent"), out Seat capturedBy))
                    throw new FormatException("capture capturedBy");
                if (!TryParsePiece(ReadString(obj, "type", null), out PieceType type))
                    throw new FormatException("capture type");

                captures[i] = new LocalMatchCapture
                {
                    Owner = owner,
                    Type = type,
                    Coord = ReadInt(obj, "coord", -1),
                    CapturedBy = capturedBy
                };
            }

            return captures;
        }

        private static LocalMatchBoatCargo[] ReadBoatCargo(Dictionary<string, object> root)
        {
            if (!root.TryGetValue("boatCargo", out object raw) || !(raw is List<object> list))
                return Array.Empty<LocalMatchBoatCargo>();

            var cargo = new LocalMatchBoatCargo[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                var obj = (Dictionary<string, object>)list[i];
                if (!TryParseSeat(ReadString(obj, "cargoSeat", "Host"), out Seat cargoSeat))
                    throw new FormatException("boat cargo seat");
                if (!TryParsePiece(ReadString(obj, "cargoType", null), out PieceType cargoType))
                    throw new FormatException("boat cargo type");

                cargo[i] = new LocalMatchBoatCargo
                {
                    BoatCoord = ReadInt(obj, "boatCoord", -1),
                    CargoSeat = cargoSeat,
                    CargoType = cargoType,
                    HasMovedSincePlaced = ReadBool(obj, "hasMovedSincePlaced", false),
                    BoardYawDegrees = ReadFloat(obj, "boardYawDegrees", 0f)
                };
            }

            return cargo;
        }

        private static PieceType[] ReadPieceArray(Dictionary<string, object> obj, string key)
        {
            if (!obj.TryGetValue(key, out object raw) || !(raw is List<object> list))
                return Array.Empty<PieceType>();

            var types = new PieceType[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                if (!TryParsePiece(list[i] as string ?? list[i]?.ToString(), out PieceType type))
                    throw new FormatException(key);
                types[i] = type;
            }

            return types;
        }

        private static int[] ReadIntArray(Dictionary<string, object> root, string key)
        {
            if (!root.TryGetValue(key, out object raw) || !(raw is List<object> list))
                return Array.Empty<int>();

            var values = new int[list.Count];
            for (int i = 0; i < list.Count; i++)
                values[i] = Convert.ToInt32(list[i], CultureInfo.InvariantCulture);
            return values;
        }

        private static int ReadInt(Dictionary<string, object> obj, string key, int fallback)
        {
            if (!obj.TryGetValue(key, out object raw) || raw == null)
                return fallback;
            return Convert.ToInt32(raw, CultureInfo.InvariantCulture);
        }

        private static float ReadFloat(Dictionary<string, object> obj, string key, float fallback)
        {
            if (!obj.TryGetValue(key, out object raw) || raw == null)
                return fallback;
            return Convert.ToSingle(raw, CultureInfo.InvariantCulture);
        }

        private static bool ReadBool(Dictionary<string, object> obj, string key, bool fallback)
        {
            if (!obj.TryGetValue(key, out object raw) || raw == null)
                return fallback;
            if (raw is bool b)
                return b;
            return string.Equals(raw.ToString(), "true", StringComparison.OrdinalIgnoreCase);
        }

        private static string ReadString(Dictionary<string, object> obj, string key, string fallback)
        {
            if (!obj.TryGetValue(key, out object raw) || raw == null)
                return fallback;
            return raw.ToString();
        }

        private static bool TryParsePhase(string value, out MatchPhase phase) =>
            Enum.TryParse(value, ignoreCase: true, out phase);

        private static bool TryParseSeat(string value, out Seat seat) =>
            Enum.TryParse(value, ignoreCase: true, out seat);

        private static bool TryParsePiece(string value, out PieceType type) =>
            Enum.TryParse(value, ignoreCase: true, out type);

        /// <summary>Minimal JSON object/array/value parser for this codec's output.</summary>
        private sealed class JsonParser
        {
            private readonly string _json;
            private int _i;

            public JsonParser(string json)
            {
                _json = json;
                _i = 0;
            }

            public Dictionary<string, object> ParseObject()
            {
                SkipWs();
                Expect('{');
                var result = new Dictionary<string, object>(StringComparer.Ordinal);
                SkipWs();
                if (Peek() == '}')
                {
                    _i++;
                    return result;
                }

                while (true)
                {
                    SkipWs();
                    string key = ParseString();
                    SkipWs();
                    Expect(':');
                    SkipWs();
                    result[key] = ParseValue();
                    SkipWs();
                    char c = Peek();
                    if (c == ',')
                    {
                        _i++;
                        continue;
                    }

                    Expect('}');
                    break;
                }

                return result;
            }

            private object ParseValue()
            {
                SkipWs();
                char c = Peek();
                if (c == '{')
                    return ParseObject();
                if (c == '[')
                    return ParseArray();
                if (c == '"')
                    return ParseString();
                if (c == 't' || c == 'f')
                    return ParseBool();
                if (c == 'n')
                {
                    if (_json.Substring(_i, 4) != "null")
                        throw new FormatException("null");
                    _i += 4;
                    return null;
                }

                return ParseNumber();
            }

            private List<object> ParseArray()
            {
                Expect('[');
                var list = new List<object>();
                SkipWs();
                if (Peek() == ']')
                {
                    _i++;
                    return list;
                }

                while (true)
                {
                    list.Add(ParseValue());
                    SkipWs();
                    char c = Peek();
                    if (c == ',')
                    {
                        _i++;
                        continue;
                    }

                    Expect(']');
                    break;
                }

                return list;
            }

            private string ParseString()
            {
                Expect('"');
                var sb = new StringBuilder();
                while (_i < _json.Length)
                {
                    char c = _json[_i++];
                    if (c == '"')
                        return sb.ToString();
                    if (c != '\\')
                    {
                        sb.Append(c);
                        continue;
                    }

                    if (_i >= _json.Length)
                        throw new FormatException("escape");
                    char e = _json[_i++];
                    sb.Append(e switch
                    {
                        '"' => '"',
                        '\\' => '\\',
                        '/' => '/',
                        'n' => '\n',
                        'r' => '\r',
                        't' => '\t',
                        _ => e
                    });
                }

                throw new FormatException("unterminated string");
            }

            private bool ParseBool()
            {
                if (_json.Substring(_i, 4) == "true")
                {
                    _i += 4;
                    return true;
                }

                if (_json.Substring(_i, 5) == "false")
                {
                    _i += 5;
                    return false;
                }

                throw new FormatException("bool");
            }

            private object ParseNumber()
            {
                int start = _i;
                if (Peek() == '-')
                    _i++;
                while (_i < _json.Length && char.IsDigit(_json[_i]))
                    _i++;
                bool isFloat = false;
                if (_i < _json.Length && _json[_i] == '.')
                {
                    isFloat = true;
                    _i++;
                    while (_i < _json.Length && char.IsDigit(_json[_i]))
                        _i++;
                }

                string token = _json.Substring(start, _i - start);
                if (isFloat)
                    return float.Parse(token, CultureInfo.InvariantCulture);
                return int.Parse(token, CultureInfo.InvariantCulture);
            }

            private void SkipWs()
            {
                while (_i < _json.Length && char.IsWhiteSpace(_json[_i]))
                    _i++;
            }

            private char Peek()
            {
                if (_i >= _json.Length)
                    throw new FormatException("eof");
                return _json[_i];
            }

            private void Expect(char c)
            {
                if (Peek() != c)
                    throw new FormatException($"expected {c}");
                _i++;
            }
        }
    }
}
