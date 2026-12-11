using System.Collections.Generic;

namespace Liberty.Client.RPCLocal;
using Liberty.Game.Network.Client;
using static Liberty.Client.RPCLocal.Globals;

public partial class CPacketQueue
{
    private readonly Queue<CDAPacket?> toServer = new();
    private readonly Queue<CDAPacket?> toClient = new();
}
