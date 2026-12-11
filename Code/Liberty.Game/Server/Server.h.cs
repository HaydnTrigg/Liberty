
namespace Liberty.Game.Server;

public sealed partial class ServerModule
{
    public readonly IServerImpl Server = new();
}
