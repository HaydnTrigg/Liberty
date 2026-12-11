using System.Collections.Generic;

namespace Liberty.Game.Common;

public partial class GoodInfoList
{
    public List<GoodInfo> goods = [];
    public SortedDictionary<uint, GoodInfo> byID = [];
    public SortedDictionary<uint, GoodInfo> byArchetype = [];
}
