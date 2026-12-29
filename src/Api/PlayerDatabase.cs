using System.Collections.Concurrent;

namespace Api;

public class PlayerDatabase
{
    private readonly ConcurrentDictionary<Guid, Player> _players = new();

    public Player? Create(PlayerCreateRequestDto playerCreateRequest)
    {
        lock (_players)
        {
            if (_players.Values.Any(p =>
                    p.Name.Equals(playerCreateRequest.Name, StringComparison.OrdinalIgnoreCase)))
                return null;

            Player player = new(Guid.NewGuid(), playerCreateRequest.Name, playerCreateRequest.Level);
            while (!_players.TryAdd(player.Id, player))
                player = new(Guid.NewGuid(), playerCreateRequest.Name, playerCreateRequest.Level);

            return player;
        }
    }

    public IEnumerable<PlayerResponseDto> GetAll() =>
        _players.Values.Select(p => new PlayerResponseDto(p.Id, p.Name, p.Level));

    public Player? Get(Guid id) => _players.GetValueOrDefault(id);

    public (UpdateResult, Player?, string?) Update(Guid id, PlayerUpdateRequestDto playerUpdateRequest)
    {
        lock (_players)
        {
            if (!_players.TryGetValue(id, out Player? playerCurrent)) return (UpdateResult.NotFound, null, null);
            if (!playerUpdateRequest.Name.Equals(playerCurrent.Name, StringComparison.OrdinalIgnoreCase) &&
                _players.Values.Any(p =>
                    p.Name.Equals(playerUpdateRequest.Name, StringComparison.OrdinalIgnoreCase)))
                return (UpdateResult.NameConflict, playerCurrent, playerUpdateRequest.Name);
            _players[id] = new(id, playerUpdateRequest.Name, playerUpdateRequest.Level);
            return (UpdateResult.Success, _players[id], playerUpdateRequest.Name);
        }
    }

    public (UpdateResult, Player?, string?) Patch(Guid id, PlayerPatchRequestDto playerPatchRequest)
    {
        lock (_players)
        {
            if (!_players.TryGetValue(id, out Player? playerCurrent)) return (UpdateResult.NotFound, null, null);
            if (playerPatchRequest.Name is { } name &&
                !name.Equals(playerCurrent.Name, StringComparison.OrdinalIgnoreCase) &&
                _players.Values.Any(p =>
                    p.Name.Equals(playerPatchRequest.Name, StringComparison.OrdinalIgnoreCase)))
                return (UpdateResult.NameConflict, playerCurrent, name);
            _players[id] = new(id, playerPatchRequest.Name ?? playerCurrent.Name,
                playerPatchRequest.Level ?? playerCurrent.Level);
            return (UpdateResult.Success, _players[id], playerPatchRequest.Name);
        }
    }

    public bool Remove(Guid id)
    {
        lock (_players)
        {
            return _players.TryRemove(id, out _);
        }
    }

    public enum UpdateResult
    {
        Success,
        NotFound,
        NameConflict
    }
}