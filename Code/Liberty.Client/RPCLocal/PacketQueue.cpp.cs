using System.Collections.Generic;

namespace Liberty.Client.RPCLocal;
using Liberty.Game.Network.Client;
using static Liberty.Client.RPCLocal.Globals;
using static Liberty.Client.RPCLocal.PacketQueue_cpp;

public partial class CPacketQueue
{
    public void PushToClient(CDAPacket? packet)
    {
        toClient.Enqueue(packet);
    }

    public void PushToServer(CDAPacket? packet)
    {
        toServer.Enqueue(packet);
    }

    public CDAPacket? PopForClient()
    {
        return Pop(toClient);
    }

    public CDAPacket? PopForServer()
    {
        return Pop(toServer);
    }

    private static CDAPacket? Pop(Queue<CDAPacket?> queue)
    {
        return queue.TryDequeue(out CDAPacket? packet) ? packet : null;
    }
}

internal static partial class PacketQueue_cpp
{
}
