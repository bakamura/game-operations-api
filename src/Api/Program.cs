using System.Diagnostics;
using Api;
using Microsoft.AspNetCore.Http.HttpResults;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false); // dev matches prod
builder.Services.AddSingleton<PlayerDatabase>();
builder.Services.AddOpenApi();

WebApplication app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
if (app.Environment.IsDevelopment()) app.MapOpenApi();

const int playerNameLengthCap = 20;
const int playerLevelCap = 100;

app.MapPost("/players", Results<Created<PlayerResponseDto>, ValidationProblem, ProblemHttpResult> (
        PlayerDatabase playerDatabase, PlayerCreateRequestDto playerCreateRequestDto) =>
    {
        Dictionary<string, string[]> validate =
            PlayerRequestValidate(playerCreateRequestDto.Name ?? "", playerCreateRequestDto.Level);
        if (validate.Count > 0) return TypedResults.ValidationProblem(validate);

        Player? player = playerDatabase.Create(playerCreateRequestDto);

        return player == null
            ? TypedResults.Problem(detail: $"Name {playerCreateRequestDto.Name} already exists.", statusCode: 409)
            : TypedResults.Created($"/players/{player.Id}",
                new PlayerResponseDto(player.Id, player.Name, player.Level));
    })
    .ProducesProblem(409);

app.MapGet("/players", (PlayerDatabase playerDatabase) => playerDatabase.GetAll());

app.MapGet("/players/{id:guid}", Results<Ok<PlayerResponseDto>, NotFound> (PlayerDatabase playerDatabase, Guid id) =>
{
    Player? player = playerDatabase.Get(id);
    return player == null
        ? TypedResults.NotFound()
        : TypedResults.Ok(new PlayerResponseDto(player.Id, player.Name, player.Level));
});

app.MapPut("/players/{id:guid}", Results<Ok<PlayerResponseDto>, NotFound, ValidationProblem, ProblemHttpResult>
        (PlayerDatabase playerDatabase, Guid id, PlayerUpdateRequestDto playerUpdateRequestDto) =>
    {
        Dictionary<string, string[]> validate =
            PlayerRequestValidate(playerUpdateRequestDto.Name ?? "", playerUpdateRequestDto.Level);
        if (validate.Count > 0) return TypedResults.ValidationProblem(validate);

        (PlayerDatabase.UpdateResult result, Player? player, string? nameRequested) update =
            playerDatabase.Update(id, playerUpdateRequestDto);
        return PlayerUpdateResult(update.result, update.player, update.nameRequested);
    })
    .ProducesProblem(409);

app.MapPatch("/players/{id:guid}", Results<Ok<PlayerResponseDto>, NotFound, ValidationProblem, ProblemHttpResult>
        (PlayerDatabase playerDatabase, Guid id, PlayerPatchRequestDto playerPatchRequestDto) =>
    {
        Dictionary<string, string[]> validate =
            PlayerRequestValidate(playerPatchRequestDto.Name, playerPatchRequestDto.Level);
        if (validate.Count > 0) return TypedResults.ValidationProblem(validate);

        (PlayerDatabase.UpdateResult result, Player? player, string? nameRequested) patch =
            playerDatabase.Patch(id, playerPatchRequestDto);
        return PlayerUpdateResult(patch.result, patch.player, patch.nameRequested);
    })
    .ProducesProblem(409);

app.MapDelete("/players/{id:guid}", Results<NoContent, NotFound> (PlayerDatabase playerDatabase, Guid id) =>
    !playerDatabase.Remove(id)
        ? TypedResults.NotFound()
        : TypedResults.NoContent());

if (app.Environment.IsDevelopment())
    app.MapGet("/debug/throw", IResult () => throw new InvalidOperationException("secret detail"));

app.Run();

Dictionary<string, string[]> PlayerRequestValidate(string? name, int? level)
{
    Dictionary<string, List<string>> issues = new()
    {
        { nameof(name), new() },
        { nameof(level), new() }
    };
    if (name is { } nonNullName)
    {
        if (string.IsNullOrWhiteSpace(nonNullName))
            issues[nameof(name)].Add("Name cannot be empty.");
        else if (nonNullName.Length > playerNameLengthCap)
            issues[nameof(name)].Add($"Name should be at most {playerNameLengthCap} characters.");
    }

    if (level is { } nonNullLevel)
    {
        if (nonNullLevel is < 1 or > playerLevelCap)
            issues[nameof(level)].Add($"Level must be between 1 and {playerLevelCap}.");
    }

    return issues.Where(d => d.Value.Count > 0)
        .ToDictionary(d => d.Key, d => d.Value.ToArray());
}

Results<Ok<PlayerResponseDto>, NotFound, ValidationProblem, ProblemHttpResult> PlayerUpdateResult(
    PlayerDatabase.UpdateResult result, Player? player, string? nameRequested) => result switch
{
    PlayerDatabase.UpdateResult.NotFound => TypedResults.NotFound(),
    PlayerDatabase.UpdateResult.NameConflict => TypedResults.Problem(
        detail: $"Name {nameRequested} already exists.", statusCode: 409),
    PlayerDatabase.UpdateResult.Success => TypedResults.Ok(new PlayerResponseDto(player!.Id,
        player.Name,
        player.Level)),
    _ => throw new UnreachableException()
};