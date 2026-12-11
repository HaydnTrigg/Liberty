using System.Collections.Generic;

namespace Liberty.Game.Common;

public partial class BaseDataList
{
    public List<BaseData> baseDataList = [];
    public Dictionary<uint, BaseData> baseMap = [];
    public SortedDictionary<uint, RoomData> roomMap = [];
}
