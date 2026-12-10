using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text.Json;
using PaiSho.LanHost.Match;

const int Port = MatchEngine.DefaultPort;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(options =>
{
    options.Listen(IPAddress.Any, Port);
});

builder.Services.AddSingleton<MatchEngine>();
builder.Services.AddSingleton<MatchBroadcaster>();

var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();
app.UseWebSockets();

var jsonOptions = new JsonSerializerOptions
{
    PropertyNamingPolicy = null,
    DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
};

app.MapGet("/health", () => Results.Ok(new { ok = true, service = "PaiSho.LanHost" }));

app.MapPost("/v1/matches", async (HttpRequest req, MatchEngine engine, MatchBroadcaster hub) =>
{
    CreateMatchRequest? body = null;
    if (req.ContentLength > 0)
        body = await JsonSerializer.DeserializeAsync<CreateMatchRequest>(req.Body, jsonOptions);

    MatchSnapshotDto snapshot = engine.CreateNew();
    await hub.BroadcastAsync(new WsEnvelope { Type = "snapshot", Match = snapshot });
    return Results.Json(new
    {
        matchId = snapshot.MatchId,
        status = snapshot.Status,
        seats = snapshot.Seats,
        createdAt = DateTimeOffset.UtcNow.ToString("O"),
        snapshot
    }, jsonOptions);
});

app.MapPost("/v1/matches/{matchId}/join", async (string matchId, HttpRequest req, MatchEngine engine, MatchBroadcaster hub) =>
{
    if (!string.Equals(engine.MatchId, matchId, StringComparison.Ordinal))
        return Results.Json(new ErrorResponse { Code = "404", Reason = "match_not_found" }, jsonOptions, statusCode: 404);

    string? playerId = null;
    if (req.ContentLength > 0)
    {
        using var doc = await JsonDocument.ParseAsync(req.Body);
        if (doc.RootElement.TryGetProperty("playerId", out JsonElement idEl))
            playerId = idEl.GetString();
    }

    playerId ??= ExtractPlayerId(req);

    JoinResponse joined = engine.Join(playerId);
    await hub.BroadcastAsync(new WsEnvelope
    {
        Type = "joined",
        Seat = joined.Seat,
        PlayerId = joined.PlayerId,
        Role = joined.Role,
        Match = joined.Snapshot
    });
    return Results.Json(joined, jsonOptions);
});

app.MapGet("/v1/matches/{matchId}", (string matchId, MatchEngine engine) =>
{
    if (!string.Equals(engine.MatchId, matchId, StringComparison.Ordinal))
        return Results.Json(new ErrorResponse { Code = "404", Reason = "match_not_found" }, jsonOptions, statusCode: 404);

    return Results.Json(engine.GetSnapshot(), jsonOptions);
});

// LAN extension: Host alone fills Opponent with the computer and starts Spring.
// Keeps docs/match-lifecycle-api.md create/join/moves/events contract unchanged.
app.MapPost("/v1/matches/{matchId}/start-vs-computer", async (string matchId, HttpRequest req, MatchEngine engine, MatchBroadcaster hub) =>
{
    if (!string.Equals(engine.MatchId, matchId, StringComparison.Ordinal))
        return Results.Json(new ErrorResponse { Code = "404", Reason = "match_not_found" }, jsonOptions, statusCode: 404);

    string? playerId = ExtractPlayerId(req);
    if (string.IsNullOrWhiteSpace(playerId) && req.ContentLength > 0)
    {
        using var doc = await JsonDocument.ParseAsync(req.Body);
        if (doc.RootElement.TryGetProperty("playerId", out JsonElement idEl))
            playerId = idEl.GetString();
    }

    MoveOutcome outcome = engine.StartVsComputer(playerId);
    if (!outcome.Ok)
    {
        int status = outcome.Code switch
        {
            "403" => 403,
            "404" => 404,
            _ => 422
        };
        return Results.Json(new ErrorResponse
        {
            Code = outcome.Code == "403" ? (outcome.Reason ?? "forbidden") : "illegal_action",
            Reason = outcome.Reason,
            Version = outcome.Version
        }, jsonOptions, statusCode: status);
    }

    await hub.BroadcastAsync(new WsEnvelope { Type = "snapshot", Match = outcome.Snapshot });
    return Results.Json(outcome.Snapshot!, jsonOptions);
});

app.MapPost("/v1/matches/{matchId}/moves", async (string matchId, HttpRequest req, MatchEngine engine, MatchBroadcaster hub) =>
{
    if (!string.Equals(engine.MatchId, matchId, StringComparison.Ordinal))
        return Results.Json(new ErrorResponse { Code = "404", Reason = "match_not_found" }, jsonOptions, statusCode: 404);

    MoveRequest? move = await JsonSerializer.DeserializeAsync<MoveRequest>(req.Body, jsonOptions);
    if (move?.Action == null)
        return Results.Json(new ErrorResponse { Code = "422", Reason = "missing_action" }, jsonOptions, statusCode: 422);

    string? playerId = move.PlayerId ?? ExtractPlayerId(req);
    MoveOutcome outcome = engine.TryApplyMove(playerId, move);
    if (!outcome.Ok)
    {
        int status = outcome.Code switch
        {
            "409" => 409,
            "403" => 403,
            "404" => 404,
            _ => 422
        };
        var err = new ErrorResponse
        {
            Code = outcome.Code == "409" ? "version_conflict"
                : outcome.Code == "403" ? (outcome.Reason ?? "forbidden")
                : "illegal_action",
            Reason = outcome.Reason,
            Version = outcome.Version
        };
        await hub.BroadcastAsync(new WsEnvelope
        {
            Type = "rejected",
            Code = err.Code,
            Reason = err.Reason,
            Version = err.Version,
            Match = engine.GetSnapshot()
        });
        return Results.Json(err, jsonOptions, statusCode: status);
    }

    await hub.BroadcastAsync(new WsEnvelope { Type = "snapshot", Match = outcome.Snapshot });
    return Results.Json(new MoveSuccessResponse
    {
        Snapshot = outcome.Snapshot!,
        Event = new { type = outcome.Event, version = outcome.Snapshot!.Version }
    }, jsonOptions);
});

app.Map("/v1/matches/{matchId}/ws", async (string matchId, HttpContext ctx, MatchEngine engine, MatchBroadcaster hub) =>
{
    if (!ctx.WebSockets.IsWebSocketRequest)
    {
        ctx.Response.StatusCode = 400;
        await ctx.Response.WriteAsync("Expected WebSocket upgrade");
        return;
    }

    if (!string.Equals(engine.MatchId, matchId, StringComparison.Ordinal))
    {
        ctx.Response.StatusCode = 404;
        await ctx.Response.WriteAsync("match_not_found");
        return;
    }

    using WebSocket socket = await ctx.WebSockets.AcceptWebSocketAsync();
    Guid id = hub.Add(socket);
    try
    {
        await hub.SendAsync(socket, new WsEnvelope { Type = "snapshot", Match = engine.GetSnapshot() }, ctx.RequestAborted);

        var buffer = new byte[4096];
        while (socket.State == WebSocketState.Open)
        {
            WebSocketReceiveResult result = await socket.ReceiveAsync(buffer, ctx.RequestAborted);
            if (result.MessageType == WebSocketMessageType.Close)
                break;
            // Client messages are ignored — HTTP owns mutations; WS is push-only.
        }
    }
    finally
    {
        hub.Remove(id);
        if (socket.State == WebSocketState.Open)
            await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "bye", CancellationToken.None);
    }
});

// Convenience: current match id for the single-slot host.
app.MapGet("/v1/match", (MatchEngine engine) => Results.Json(engine.GetSnapshot(), jsonOptions));

PrintLanUrls(Port);
app.Logger.LogInformation("PaiSho LAN host listening on 0.0.0.0:{Port}", Port);
app.Run();

static string? ExtractPlayerId(HttpRequest req)
{
    string? auth = req.Headers.Authorization.FirstOrDefault();
    if (!string.IsNullOrEmpty(auth) && auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        return auth["Bearer ".Length..].Trim();

    if (req.Headers.TryGetValue("X-Player-Id", out var header))
        return header.FirstOrDefault();

    return null;
}

static void PrintLanUrls(int port)
{
    Console.WriteLine();
    Console.WriteLine("=== Harmonic Journey — LAN phone play ===");
    Console.WriteLine($"Local:   http://127.0.0.1:{port}/");
    foreach ((string ip, string nic) in GetLanIPv4Addresses())
        Console.WriteLine($"Phone:   http://{ip}:{port}/   ({nic})");
    Console.WriteLine("Join: first phone = Host, second = Opponent, further = spectators (read-only).");
    Console.WriteLine("Solo:  Host alone can POST /v1/matches/{{id}}/start-vs-computer to play the AI.");
    Console.WriteLine("API:     POST /v1/matches  |  POST /v1/matches/{{id}}/join  |  WS /v1/matches/{{id}}/ws");
    Console.WriteLine("==========================================");
    Console.WriteLine();
}

static IEnumerable<(string ip, string nic)> GetLanIPv4Addresses()
{
    var results = new List<(string ip, string nic)>();
    try
    {
        foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.OperationalStatus != OperationalStatus.Up)
                continue;
            if (nic.NetworkInterfaceType is NetworkInterfaceType.Loopback)
                continue;

            string name = nic.Name;
            // Prefer Wi-Fi (en0 on macOS) but print all non-loopback IPv4s.
            foreach (UnicastIPAddressInformation addr in nic.GetIPProperties().UnicastAddresses)
            {
                if (addr.Address.AddressFamily != AddressFamily.InterNetwork)
                    continue;
                if (IPAddress.IsLoopback(addr.Address))
                    continue;
                string ip = addr.Address.ToString();
                if (ip.StartsWith("169.254.", StringComparison.Ordinal))
                    continue;
                results.Add((ip, name));
            }
        }
    }
    catch
    {
        // Fallback below.
    }

    if (results.Count == 0)
        results.Add(("<no-lan-ipv4-found>", "none"));
    return results;
}
