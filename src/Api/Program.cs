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
            PlayerRequestValidate(playerCreateRequestDto.Name, playerCreateRequestDto.Level);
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
            PlayerRequestValidate(playerUpdateRequestDto.Name, playerUpdateRequestDto.Level);
        if (validate.Count > 0) return TypedResults.ValidationProblem(errors: validate);

        (PlayerDatabase.UpdateResult result, Player? player) update = playerDatabase.Update(id, playerUpdateRequestDto);
        return update.result switch
        {
            PlayerDatabase.UpdateResult.NotFound => TypedResults.NotFound(),
            PlayerDatabase.UpdateResult.NameConflict => TypedResults.Problem(
                detail: $"Name {playerUpdateRequestDto.Name} already exists.", statusCode: 409),
            PlayerDatabase.UpdateResult.Success => TypedResults.Ok(new PlayerResponseDto(update.player!.Id,
                update.player.Name,
                update.player.Level)),
            _ => throw new UnreachableException()
        };
    })
    .ProducesProblem(409);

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