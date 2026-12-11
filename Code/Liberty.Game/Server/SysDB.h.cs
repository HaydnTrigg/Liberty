
namespace Liberty.Game.Server;

public static partial class SysDB
{
    public const uint solarHashConst = 0x80000000;
}

public sealed partial class ServerModule
{
    internal readonly global::System.Collections.Generic.SortedDictionary<uint, StarSystem> SysMap = new();
    internal readonly global::System.Collections.Generic.Dictionary<uint, GameObject?> globalSolarMap = new();
    internal readonly global::System.Collections.Generic.Dictionary<uint, GameObject?> globalNonSolarMap = new();
}
