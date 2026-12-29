using System.Collections.Concurrent;

namespace Api;

public class PlayerDatabase
{
    public ConcurrentDictionary<Guid, Player> Players = new();
}
