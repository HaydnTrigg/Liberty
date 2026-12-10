using static Liberty.Game.Network.DAPacketFactory_cpp;

namespace Liberty.Game.Network;

public partial class CDAPacketFactory
{
    public CDAPacketFactory()
    {
    }

    protected override void Destruct()
    {
        if (factory == this)
        {
            factory = null;
        }
        base.Destruct();
    }

    public int Register(uint type, string? name, PACKET_CREATE_PROC? create)
    {
        if (classes.find(type) != classes.end())
        {
            return PACKET_E_ALREADY_REGISTERED;
        }
        CDAPacketFactory.PacketClass packetClass = new CDAPacketFactory.PacketClass();
        packetClass.create = create;
        packetClass.name = name!;
        classes[type] = packetClass;
        return PACKET_OK;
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

    public void DumpStats(string? filename)
    {
        CFile? file = CFile.fopen(filename, "w");
        if (file == null)
        {
            return;
        }

        CFile.fprintf(file, "Packet Name,In Count,In Max Size,In Avg Size,In Total Bytes,Exec Time Total,Exec Time Avg,Out Count,Out Max Size,Out Avg Size,Out Total Bytes\n\n");
        foreach (ref StdPair<uint, CDAPacketFactory.PacketClass> element in classes)
        {
            uint type = element.first;
            CDAPacketFactory.PacketClass packetClass = element.second;
            PacketStats stats = CDAPacket.GetPacketStats(type);
            if (stats.outCount != 0 || stats.inCount != 0)
            {
                CFile.fprintf(file, "%s,", packetClass.name);
                CFile.fprintf(file, "%u,%u,%u,%u,%f,%f,", stats.inCount, stats.inMaxSize, stats.inAvgSize, stats.inTotalBytes, stats.execTimeTotal, stats.execTimeAvg);
                CFile.fprintf(file, "%u,%u,%u,%u", stats.outCount, stats.outMaxSize, stats.outAvgSize, stats.outTotalBytes);
                CFile.fprintf(file, "\n");
            }
        }
        CFile.fclose(file);
    }
}

public static partial class Globals
{
    public static CDAPacketFactory? GetPacketFactory()
    {
        if (factory == null)
        {
            factory = new CDAPacketFactory();
        }
        return factory;
    }
}

internal static partial class DAPacketFactory_cpp
{
    internal static CDAPacketFactory? factory = null;
}
