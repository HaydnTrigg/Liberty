
namespace Liberty.Game.Common;
using static Liberty.Game.Common.BaseData_cpp;

public partial class MarketGoodInfo
{
    public MarketGoodInfo()
    {
        goodID = 0;
        price = 1.0f;
        minimum = 0;
        stock = 0;
        transType = (TransactionType)0;
        rep = 0.0f;
        rank = -1.0f;
    }
}

public partial class BaseData
{
    public BaseData()
    {
        baseID = 0;
        startLocation = 0;
        priceVariance = 0.0f;
        shipRepairCost = 0.33f;
    }

    protected virtual void Destruct()
    {
        foreach (RoomData? room in roomDataList)
        {
            room.Delete();
        }
    }

    public void Delete() => Destruct();

    public void set_market_good(uint goodID, int min, int stock, TransactionType transactionType, float priceScale, float rep, float rank)
    {
        if (min == 0 && stock == 0 && (int)transactionType == 0 && priceScale == 1.0 && rep == 0.0f && rank == -1.0f)
        {
            return;
        }

        MarketGoodInfo info = new MarketGoodInfo();
        info.goodID = goodID;
        info.price = (float)FloatToInt(GoodList.find_by_id(goodID).price * priceScale);
        info.minimum = min;
        info.stock = stock;
        info.transType = transactionType;
        info.rep = rep;
        info.rank = rank;
        market[goodID].CopyFrom(info);
    }

    private void read_Base_block(INI_Reader? ini)
    {
        while (ini.read_value())
        {
            if (ini.is_value("nickname"))
            {
            }
            else if (ini.is_value("start_room"))
            {
                startLocation = MakeLocationID(baseID, ini.get_value_string());
            }
            else if (ini.is_value("price_variance"))
            {
                priceVariance = ini.get_value_float(0);
            }
            else if (ini.is_value("ship_repair_cost"))
            {
                shipRepairCost = ini.get_value_float(0);
            }
            else
            {
                COMMON_ERROR("Common/BaseData.cpp", 108, "Invalid ini data in file %s\n", ini.get_file_name());
            }
        }

        if (startLocation == 0)
        {
            COMMON_ERROR("Common/BaseData.cpp", 114, "No start room in base ini file %s\n", ini.get_file_name());
        }
    }

    private void read_Room_block(INI_Reader? ini)
    {
        RoomData room = new RoomData();
        roomDataList.push_back(room);

        string nickname = "";
        string file = "";
        while (ini.read_value())
        {
            if (ini.is_value("nickname"))
            {
                nickname = ini.get_value_string();
            }
            else if (ini.is_value("file"))
            {
                file = ini.get_value_string();
            }
            else
            {
                COMMON_ERROR("Common/BaseData.cpp", 139, "Invalid ini data in file %s\n", ini.get_name());
            }
        }

        if (nickname.Length != 0 && file.Length != 0)
        {
            room.init(get_base_id(), MakeLocationID(get_base_id(), nickname), nickname, file);
        }
        else
        {
            COMMON_ERROR("Common/BaseData.cpp", 149, "Invalid [Room] entry in ini file %s, nickname or file is missing\n", ini.get_name());
        }
    }

    public void read_from_ini(string? file, uint id)
    {
        baseID = id;

        string path = "";
        GetFileSysPath(ref path, file, DALib.Data);

        using INI_Reader ini = new INI_Reader();
        if (!ini.open(path, false))
        {
            COMMON_ERROR("Common/BaseData.cpp", 163, "Cannot open base .ini file %s\n", path);
            return;
        }

        while (ini.read_header())
        {
            if (ini.is_header("Base") || ini.is_header("BaseInfo"))
            {
                read_Base_block(ini);
            }
            else if (ini.is_header("Room"))
            {
                read_Room_block(ini);
            }
            else
            {
                COMMON_ERROR("Common/BaseData.cpp", 179, "Invalid ini block in file %s\n", ini.get_file_name());
            }
        }
        ini.close();
    }
}

public partial class BaseDataList
{
    public BaseDataList()
    {
    }

    protected virtual void Destruct()
    {
        foreach (BaseData? @base in baseDataList)
        {
            @base.Delete();
        }
    }

    public void Delete() => Destruct();

    public void load()
    {
        for (Universe.IBase? universeBase = Universe.GetFirstBase(); universeBase != null; universeBase = Universe.GetNextBase())
        {
            BaseData @base = new BaseData();
            baseDataList.push_back(@base);

            string? file = universeBase.get_file();
            if (file != null && file.Length != 0)
            {
                @base.read_from_ini(file, universeBase.get_id());
            }
            else
            {
                COMMON_ERROR("Common/BaseData.cpp", 217, "No ini file for base %u\n", universeBase.get_id());
            }
        }

        foreach (BaseData? @base in baseDataList)
        {
            baseMap.insert(new StdPair<uint, BaseData?>(@base.baseID, @base));
            foreach (RoomData? room in @base.roomDataList)
            {
                roomMap.insert(new StdPair<uint, RoomData?>(room.roomID, room));
            }
        }
    }

    public void load_market_data(string? file)
    {
        string path = "";
        GetFileSysPath(ref path, file, DALib.Data);

        using INI_Reader ini = new INI_Reader();
        if (!ini.open(path, false))
        {
            COMMON_ERROR("Common/BaseData.cpp", 245, "Cannot open market .ini file %s\n", path);
            return;
        }

        while (ini.read_header())
        {
            if (!ini.is_header("BaseGood"))
            {
                COMMON_WARNING("Common/BaseData.cpp", 253, "Unknown ini block [%s] in market .ini file %s - ignoring\n", ini.get_header_ptr(), path);
                continue;
            }

            BaseData? @base = null;
            while (ini.read_value())
            {
                if (ini.is_value("base"))
                {
                    string? name = ini.get_value_string();
                    uint id = Universe.get_base_id(name);
                    if (id == 0)
                    {
                        COMMON_WARNING("Common/BaseData.cpp", 266, "base name %s is unknown in market data file %s", name, path);
                    }
                    else
                    {
                        @base = get_base_data(id);
                    }
                }
                else if (ini.is_value("MarketGood"))
                {
                    GoodInfo? good = GoodList.find_by_nickname(ini.get_value_string(0));
                    uint goodID = good != null ? good.goodID : 0;

                    int min = 0;
                    int stock = 0;
                    int transactionType = 0;
                    float priceScale = 1.0f;
                    float rep = 0.0f;
                    float rank = -1.0f;
                    if (!ini.is_value_empty(1))
                    {
                        rep = ini.get_value_float(1);
                    }
                    if (!ini.is_value_empty(2))
                    {
                        rank = ini.get_value_float(2);
                    }
                    if (!ini.is_value_empty(3))
                    {
                        min = ini.get_value_int(3);
                    }
                    if (!ini.is_value_empty(4))
                    {
                        stock = ini.get_value_int(4);
                    }
                    if (!ini.is_value_empty(5))
                    {
                        transactionType = ini.get_value_int(5);
                    }
                    if (!ini.is_value_empty(6))
                    {
                        priceScale = ini.get_value_float(6);
                    }

                    if (goodID != 0 && @base != null)
                    {
                        @base.set_market_good(goodID, min, stock, (TransactionType)transactionType, priceScale, rep, rank);
                    }
                }
                else
                {
                    string? value = ini.get_value_string();
                    string? name = ini.get_name_ptr();
                    string? header = ini.get_header_ptr();
                    COMMON_WARNING("Common/BaseData.cpp", 317, "Unknown ini data: [%s]  %s = %s in market .ini file - ignoring\n", header,
                        name, value);
                }
            }
        }
        ini.close();
    }

    public BaseData? get_base_data(uint @base)
    {
        StdMap<uint, BaseData?>.Iterator it = baseMap.find(@base);
        if (it == baseMap.end())
        {
            COMMON_ERROR("Common/BaseData.cpp", 330, "Could not find base %u\n", @base);
            return null;
        }
        return it.Value.second;
    }

    public RoomData? get_unloaded_room_data(uint room)
    {
        StdMap<uint, RoomData?>.Iterator it = roomMap.find(room);
        if (it == roomMap.end())
        {
            COMMON_ERROR("Common/BaseData.cpp", 342, "Could not find room %u\n", room);
            return null;
        }
        return it.Value.second;
    }

    public RoomData? get_room_data(uint room)
    {
        return get_unloaded_room_data(room);
    }
}

public static partial class Globals
{
    public static uint MakeLocationID(uint @base, string? name)
    {
        string buffer = CFormat.Sprintf("%X_%s", @base, name);
        return CreateID(buffer);
    }

    public static void BaseDataList_load()
    {
        Bases = new BaseDataList();
        Bases.load();
    }

    public static void BaseDataList_load_market_data(string? file_name)
    {
        Bases.load_market_data(file_name);
    }

    public static void BaseDataList_destroy()
    {
        Bases?.Delete();
        Bases = null;
    }

    public static BaseDataList? BaseDataList_get()
    {
        return Bases;
    }
}

internal static partial class BaseData_cpp
{
    internal static BaseDataList? Bases;
}
