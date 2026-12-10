
namespace Liberty.Client.RPCLocal;
using Liberty.Game.Network.Client;
using static Liberty.Game.Network.Client.Globals;
using static Liberty.Client.RPCLocal.Globals;

public partial class CPacketQueue
{
    private StdList<CDAPacket?> toServer = new();
    private StdList<CDAPacket?> toClient = new();
}
