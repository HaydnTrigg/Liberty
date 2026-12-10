
namespace Liberty.Game.Server;

public partial class ServerFuseDB : FuseDB
{
    internal StdMap<uint, ServerFuse?> fuses = new();
    internal static ServerFuseDB db = new();
}
