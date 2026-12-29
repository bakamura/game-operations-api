using Api;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<PlayerDatabase>();

WebApplication app = builder.Build();

const int playerNameLengthCap = 20;
const int playerLevelCap = 100;


app.MapPost("/players", (PlayerDatabase playerDatabase, PlayerCreateRequestDto playerCreateRequestDto) =>
{
    if (string.IsNullOrWhiteSpace(playerCreateRequestDto.Name))
        return Results.BadRequest("Name cannot be empty.");
    if (playerCreateRequestDto.Name.Length > playerNameLengthCap)
        return Results.BadRequest($"Name should be at most {playerNameLengthCap} characters.");
    if (playerCreateRequestDto.Level is < 1 or > playerLevelCap)
        return Results.BadRequest($"Level must be between 1 and {playerLevelCap}.");

    Player player;
    lock (playerDatabase.Players)
    {
        while (true)
        {
            if (playerDatabase.Players.Values.Any(p =>
                    p.Name.Equals(playerCreateRequestDto.Name, StringComparison.OrdinalIgnoreCase)))
                return Results.Conflict($"Name {playerCreateRequestDto.Name} already exists.");
            Thread.Sleep(200);
            Guid id = Guid.NewGuid();
            player = new(id, playerCreateRequestDto.Name, playerCreateRequestDto.Level);
            if (playerDatabase.Players.TryAdd(id, player)) break;
        }
    }

    return Results.Created($"/players/{player.Id}", new PlayerResponseDto(player.Id, player.Name, player.Level));
});

app.MapGet("/players", (PlayerDatabase playerDatabase) =>
{
    lock (playerDatabase.Players)
    {
        return Results.Ok(playerDatabase.Players.Values.Select(p => new PlayerResponseDto(p.Id, p.Name, p.Level)));
    }
});

app.MapGet("/players/{id:guid}", (PlayerDatabase playerDatabase, Guid id) =>
{
    lock (playerDatabase.Players)
    {
        if (!playerDatabase.Players.TryGetValue(id, out Player player)) return Results.NotFound();
        return Results.Ok(new PlayerResponseDto(player.Id, player.Name, player.Level));
    }
});

app.MapPut("/players/{id:guid}",
    (PlayerDatabase playerDatabase, Guid id, PlayerUpdateRequestDto playerUpdateRequestDto) =>
    {
        lock (playerDatabase.Players)
        {
            if (!playerDatabase.Players.TryGetValue(id, out Player playerCurrent)) return Results.NotFound();

            if (string.IsNullOrWhiteSpace(playerUpdateRequestDto.Name))
                return Results.BadRequest("Name cannot be empty.");
            if (playerUpdateRequestDto.Name.Length > playerNameLengthCap)
                return Results.BadRequest($"Name should be at most {playerNameLengthCap} characters.");
            if (playerUpdateRequestDto.Level is < 1 or > playerLevelCap)
                return Results.BadRequest($"Level must be between 1 and {playerLevelCap}.");

            if (!playerUpdateRequestDto.Name.Equals(playerCurrent.Name, StringComparison.OrdinalIgnoreCase) &&
                playerDatabase.Players.Values.Any(p =>
                    p.Name.Equals(playerUpdateRequestDto.Name, StringComparison.OrdinalIgnoreCase)))
                return Results.Conflict($"Name {playerUpdateRequestDto.Name} already exists.");

            Player playerUpdated = new(id, playerUpdateRequestDto.Name, playerUpdateRequestDto.Level);
            if (!playerDatabase.Players.TryUpdate(id, playerUpdated, playerCurrent))
                return Results.Conflict();

            return Results.Ok(new PlayerResponseDto(playerUpdated.Id, playerUpdated.Name, playerUpdated.Level));
        }
    });

app.MapDelete("/players/{id:guid}", (PlayerDatabase playerDatabase, Guid id) =>
{
    lock (playerDatabase.Players)
    {
        if (!playerDatabase.Players.TryRemove(id, out _)) return Results.NotFound();
        return Results.NoContent();
    }
});

app.Run();