
namespace Liberty.Game.Network;

public partial class CDAPacketFactory
{
    public CDAPacketFactory()
    {
    }

    public void Release(ref CDAPacketFactory? moduleFactory)
    {
        if (moduleFactory == this)
        {
            moduleFactory = null;
        }
    }

    public void Register(uint type, global::System.Func<CDAPacket> create)
    {
        classes.TryAdd(type, create);
    }

    public CDAPacket? CreatePacket(uint direction, uint message)
    {
        return classes.TryGetValue(MakePacketType(direction & 0xFFFF, message & 0xFFFF), out global::System.Func<CDAPacket>? create)
            ? create()
            : null;
    }
}

public static partial class Globals
{
    public static CDAPacketFactory GetPacketFactory(ref CDAPacketFactory? moduleFactory)
    {
        return moduleFactory ??= new CDAPacketFactory();
    }
}
