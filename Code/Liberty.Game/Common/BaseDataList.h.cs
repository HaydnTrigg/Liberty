
namespace Liberty.Game.Common;

public partial class BaseDataList
{
    public StdList<BaseData?> baseDataList = new();
    public StdMap<uint, BaseData?> baseMap = new();
    public StdMap<uint, RoomData?> roomMap = new();
}
