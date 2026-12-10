
namespace Liberty.Game.Network;

public partial class CDAPacketFactory
{
    public partial class PacketClass
    {
        public PACKET_CREATE_PROC? create;
    }

    private StdMap<uint, CDAPacketFactory.PacketClass> classes = new(() => new CDAPacketFactory.PacketClass());
}

public static partial class Globals
{
    public static T? NewPacket<T>(CDAPacketFactory? factory, uint type) where T : CDAPacket
    {
        CDAPacket? packet = null;
        if (factory!.CreatePacket(type >> 16, type & 0xFFFF, ref packet) != PACKET_OK)
        {
            return null;
        }
        return (T?)packet;
    }
}
