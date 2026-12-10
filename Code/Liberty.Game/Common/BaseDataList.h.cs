
namespace Liberty.Game.Common;

public partial class BaseDataList
{
    public StdList<BaseData?>? get_base_data_list()
    {
        return baseDataList;
    }

    public StdList<BaseData?>? get_const_base_data_list()
    {
        return baseDataList;
    }

    public StdList<BaseData?> baseDataList = new();
    public StdMap<uint, BaseData?> baseMap = new();
    public StdMap<uint, RoomData?> roomMap = new();
}
