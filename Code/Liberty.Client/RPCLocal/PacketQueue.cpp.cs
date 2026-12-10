
namespace Liberty.Client.RPCLocal;
using Liberty.Game.Network.Client;
using static Liberty.Game.Network.Client.Globals;
using static Liberty.Client.RPCLocal.Globals;
using static Liberty.Client.RPCLocal.PacketQueue_cpp;

public partial class CPacketQueue
{
    protected virtual void Destruct()
    {
        foreach (CDAPacket? packet in toClient)
        {
            packet!.Release();
        }

        foreach (CDAPacket? packet in toServer)
        {
            packet!.Release();
        }
    }

    public void Delete() => Destruct();

    public void PushToClient(CDAPacket? packet)
    {
        toClient.push_back(packet);
    }

    public void PushToServer(CDAPacket? packet)
    {
        toServer.push_back(packet);
    }

    public CDAPacket? PopForClient()
    {
        return Pop(toClient);
    }

    public CDAPacket? PopForServer()
    {
        return Pop(toServer);
    }

    private static CDAPacket? Pop(StdList<CDAPacket?> queue)
    {
        if (queue.empty())
        {
            return null;
        }

        CDAPacket? packet = queue.front();
        queue.pop_front();
        return packet;
    }
}

internal static partial class PacketQueue_cpp
{
}
