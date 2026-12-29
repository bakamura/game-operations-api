using System.Diagnostics;
using Api;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false); // dev matches prod
builder.Services.AddSingleton<PlayerDatabase>();

WebApplication app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

const int playerNameLengthCap = 20;
const int playerLevelCap = 100;

app.MapPost("/players", (PlayerDatabase playerDatabase, PlayerCreateRequestDto playerCreateRequestDto) =>
{
    Dictionary<string, string[]> validate =
        PlayerRequestValidate(playerCreateRequestDto.Name, playerCreateRequestDto.Level);
    if (validate.Count > 0) return Results.ValidationProblem(errors: validate, statusCode: 400);

    Player? player = playerDatabase.Create(playerCreateRequestDto);

    return player == null
        ? Results.Problem(detail: $"Name {playerCreateRequestDto.Name} already exists.", statusCode: 409)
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
        Dictionary<string, string[]> validate =
            PlayerRequestValidate(playerUpdateRequestDto.Name, playerUpdateRequestDto.Level);
        if (validate.Count > 0) return Results.ValidationProblem(errors: validate, statusCode: 400);

        (PlayerDatabase.UpdateResult result, Player? player) update = playerDatabase.Update(id, playerUpdateRequestDto);
        return update.result switch
        {
            PlayerDatabase.UpdateResult.NotFound => Results.NotFound(),
            PlayerDatabase.UpdateResult.NameConflict => Results.Problem(
                detail: $"Name {playerUpdateRequestDto.Name} already exists.", statusCode: 409),
            PlayerDatabase.UpdateResult.Success => Results.Ok(new PlayerResponseDto(update.player!.Id,
                update.player.Name,
                update.player.Level)),
            _ => throw new UnreachableException()
        };
    });

app.MapDelete("/players/{id:guid}", (PlayerDatabase playerDatabase, Guid id) => !playerDatabase.Remove(id)
    ? Results.NotFound()
    : Results.NoContent());

app.MapGet("/debug/throw", IResult () => throw new InvalidOperationException("secret detail"));

app.Run();

Dictionary<string, string[]> PlayerRequestValidate(string name, int level)
{
    Dictionary<string, List<string>> issues = new()
    {
        { nameof(name), new() },
        { nameof(level), new() }
    };
    if (string.IsNullOrWhiteSpace(name))
        issues[nameof(name)].Add("Name cannot be empty.");
    else if (name.Length > playerNameLengthCap)
        issues[nameof(name)].Add($"Name should be at most {playerNameLengthCap} characters.");
    if (level is < 1 or > playerLevelCap)
        issues[nameof(level)].Add($"Level must be between 1 and {playerLevelCap}.");

    return issues.Where(d => d.Value.Count > 0)
        .ToDictionary(d => d.Key, d => d.Value.ToArray());
}