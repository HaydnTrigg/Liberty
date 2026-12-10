
namespace Liberty.Game.Server;

public static partial class SysDB
{
    public const uint solarHashConst = 0x80000000;
    public static StdMap<uint, StarSystem> SysMap = new(() => new StarSystem());
    public static global::System.Collections.Generic.Dictionary<uint, GameObject?> globalSolarMap = new();
    public static global::System.Collections.Generic.Dictionary<uint, GameObject?> globalNonSolarMap = new();
}
