
namespace Liberty.Game.Server;

public partial class ServerFuseDB : FuseDB
{
    internal global::System.Collections.Generic.SortedDictionary<uint, ServerFuse> fuses = new();
}

public sealed partial class ServerModule
{
    internal readonly ServerFuseDB fuseDB = new();
}
