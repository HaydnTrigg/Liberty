
namespace Liberty.Game.Common;

public partial class GoodInfoList
{
    public StdList<GoodInfo?> goods = new();
    public StdMap<uint, GoodInfo?> byID = new();
    public StdMap<uint, GoodInfo?> byArchetype = new();
}
