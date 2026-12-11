using System.Collections.Generic;

namespace Liberty.Game.Network;

public partial class CDAPacketFactory
{
    private readonly Dictionary<uint, global::System.Func<CDAPacket>> classes = new();
}

public static partial class Globals
{
    public static T? NewPacket<T>(CDAPacketFactory? factory, uint type) where T : CDAPacket
    {
        return (T?)factory!.CreatePacket(type >> 16, type & 0xFFFF);
    }
}
