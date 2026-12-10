using static Liberty.Game.Network.DAPacketFactory_cpp;

namespace Liberty.Game.Network;

public partial class CDAPacketFactory
{
    public CDAPacketFactory()
    {
    }

    public void Release()
    {
        if (factory == this)
        {
            factory = null;
        }
    }

    public void Register(uint type, PACKET_CREATE_PROC? create)
    {
        if (classes.find(type) != classes.end())
        {
            return;
        }
        CDAPacketFactory.PacketClass packetClass = new CDAPacketFactory.PacketClass();
        packetClass.create = create;
        classes[type] = packetClass;
    }

    public int CreatePacket(uint direction, uint message, ref CDAPacket? packet)
    {

        StdMap<uint, CDAPacketFactory.PacketClass>.Iterator it = classes.find(MakePacketType(direction & 0xFFFF, message & 0xFFFF));
        if (it == classes.end())
        {
            return PACKET_E_UNKNOWN_TYPE;
        }
        return it.Value.second.create!(ref packet);
    }
}

public static partial class Globals
{
    public static CDAPacketFactory GetPacketFactory()
    {
        return factory ??= new CDAPacketFactory();
    }
}

internal static partial class DAPacketFactory_cpp
{
    internal static CDAPacketFactory? factory = null;
}
