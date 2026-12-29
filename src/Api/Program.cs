using System.Diagnostics;
using Api;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<PlayerDatabase>();

WebApplication app = builder.Build();

const int playerNameLengthCap = 20;
const int playerLevelCap = 100;

app.MapPost("/players", (PlayerDatabase playerDatabase, PlayerCreateRequestDto playerCreateRequestDto) =>
{
    string? validate = PlayerRequestValidate(playerCreateRequestDto.Name, playerCreateRequestDto.Level);
    if (!string.IsNullOrWhiteSpace(validate)) return Results.BadRequest(validate);

    Player? player = playerDatabase.Create(playerCreateRequestDto);

    return player == null
        ? Results.Conflict($"Name {playerCreateRequestDto.Name} already exists.")
        : Results.Created($"/players/{player.Id}", new PlayerResponseDto(player.Id, player.Name, player.Level));
});

app.MapGet("/players", (PlayerDatabase playerDatabase) => playerDatabase.GetAll());

app.MapGet("/players/{id:guid}", (PlayerDatabase playerDatabase, Guid id) =>
{
    Player? player = playerDatabase.Get(id);
    return player == null
        ? Results.NotFound()
        : Results.Ok(new PlayerResponseDto(player.Id, player.Name, player.Level));
});

app.MapPut("/players/{id:guid}",
    (PlayerDatabase playerDatabase, Guid id, PlayerUpdateRequestDto playerUpdateRequestDto) =>
    {
        string? validate = PlayerRequestValidate(playerUpdateRequestDto.Name, playerUpdateRequestDto.Level);
        if (!string.IsNullOrWhiteSpace(validate)) return Results.BadRequest(validate);

        (PlayerDatabase.UpdateResult result, Player? player) update = playerDatabase.Update(id, playerUpdateRequestDto);
        return update.result switch
        {
            PlayerDatabase.UpdateResult.NotFound => Results.NotFound(),
            PlayerDatabase.UpdateResult.NameConflict => Results.Conflict(
                $"Name {playerUpdateRequestDto.Name} already exists."),
            PlayerDatabase.UpdateResult.Success => Results.Ok(new PlayerResponseDto(update.player!.Id,
                update.player.Name,
                update.player.Level)),
            _ => throw new UnreachableException()
        };
    });

app.MapDelete("/players/{id:guid}", (PlayerDatabase playerDatabase, Guid id) => !playerDatabase.Remove(id)
    ? Results.NotFound()
    : Results.NoContent());

app.Run();

string? PlayerRequestValidate(string name, int level)
{
    if (string.IsNullOrWhiteSpace(name))
        return "Name cannot be empty.";
    if (name.Length > playerNameLengthCap)
        return $"Name should be at most {playerNameLengthCap} characters.";
    if (level is < 1 or > playerLevelCap)
        return $"Level must be between 1 and {playerLevelCap}.";

    return null;
}