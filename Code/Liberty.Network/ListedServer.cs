using System;

namespace Liberty.Network;

public sealed record ListedServer(Guid Guid, string Ipv4, string Ipv6, ushort Port, string Name, string Description, int Players,
    int MaxPlayers, bool HasPassword, bool AllowPvp, bool AllowNewPlayers, uint Version, uint Id, string Key);
