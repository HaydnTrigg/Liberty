using System;
using System.Collections.Generic;

namespace Liberty.Game.Common;

public class BaseDataList
{
    public List<BaseData> Bases = [];
    public Dictionary<BaseId, BaseData> BaseMap = [];
    public SortedDictionary<RoomId, RoomData> RoomMap = [];

    public BaseDataList()
    {
    }

    protected virtual void Destruct()
    {
        foreach (BaseData? @base in Bases)
        {
            @base.Delete();
        }
    }

    public void Delete() => Destruct();

    public void Load()
    {
        for (Universe.Base? universeBase = Universe.GetFirstBase(); universeBase != null; universeBase = Universe.GetNextBase())
        {
            BaseData @base = new BaseData();
            Bases.Add(@base);

            string? file = universeBase.GetFile();
            if (file != null && file.Length != 0)
            {
                @base.ReadFromIni(file, universeBase.GetId());
            }
            else
            {
                GameLog.Error($"No ini file for base {universeBase.GetId()}");
            }
        }

        foreach (BaseData? @base in Bases)
        {
            BaseMap.TryAdd(@base.BaseId, @base);
            foreach (RoomData room in @base.RoomDataList)
            {
                RoomMap.TryAdd(room.RoomId, room);
            }
        }
    }

    public void LoadMarketData(string? file)
    {
        string path = "";
        GamePaths.GetFileSystemPath(ref path, file, global::Liberty.Files.FileSystems.DataFolder.Files);

        IniFileReader ini = new IniFileReader();
        if (!ini.Open(path))
        {
            GameLog.Error($"Cannot open market .ini file {path}");
            return;
        }

        while (ini.ReadHeader())
        {
            if (!ini.IsHeader("BaseGood"))
            {
                GameLog.Warning($"Unknown ini block [{ini.GetHeader()}] in market .ini file {path} - ignoring");
                continue;
            }

            BaseData? @base = null;
            while (ini.ReadValue())
            {
                if (ini.IsValue("base"))
                {
                    string? name = ini.GetValueString();
                    BaseId id = Universe.GetBaseId(name);
                    if (id == BaseId.None)
                    {
                        GameLog.Warning($"base name {name} is unknown in market data file {path}");
                    }
                    else
                    {
                        @base = GetBaseData(id);
                    }
                }
                else if (ini.IsValue("MarketGood"))
                {
                    GoodInfo? good = GoodList.FindByNickname(ini.GetValueString(0));
                    GoodId goodId = good != null ? good.GoodId : GoodId.None;

                    int minimum = 0;
                    int stock = 0;
                    TransactionType transactionType = TransactionType.BuysAndSells;
                    float priceScale = 1.0f;
                    float requiredLevel = 0.0f;
                    float requiredReputation = -1.0f;
                    if (!ini.IsValueEmpty(1))
                    {
                        requiredLevel = ini.GetValueFloat(1);
                    }
                    if (!ini.IsValueEmpty(2))
                    {
                        requiredReputation = ini.GetValueFloat(2);
                    }
                    if (!ini.IsValueEmpty(3))
                    {
                        minimum = ini.GetValueInt(3);
                    }
                    if (!ini.IsValueEmpty(4))
                    {
                        stock = ini.GetValueInt(4);
                    }
                    if (!ini.IsValueEmpty(5))
                    {
                        transactionType = (TransactionType)ini.GetValueInt(5);
                    }
                    if (!ini.IsValueEmpty(6))
                    {
                        priceScale = ini.GetValueFloat(6);
                    }

                    if (goodId != GoodId.None && @base != null)
                    {
                        @base.SetMarketGood(goodId, minimum, stock, transactionType, priceScale, requiredLevel, requiredReputation);
                    }
                }
                else
                {
                    string? value = ini.GetValueString();
                    string? name = ini.GetValueName();
                    string? header = ini.GetHeader();
                    GameLog.Warning($"Unknown ini data: [{header}]  {name} = {value} in market .ini file - ignoring");
                }
            }
        }
        ini.Close();
    }

    public BaseData? GetBaseData(BaseId @base)
    {
        if (!BaseMap.TryGetValue(@base, out BaseData? data))
        {
            GameLog.Error($"Could not find base {(@base)}");
            return null;
        }
        return data;
    }

    public RoomData? GetUnloadedRoomData(RoomId room)
    {
        if (!RoomMap.TryGetValue(room, out RoomData? data))
        {
            GameLog.Error($"Could not find room {room}");
            return null;
        }
        return data;
    }

    public static void LoadBases()
    {
        s_bases = new BaseDataList();
        s_bases.Load();
    }

    public static void LoadMarkets(string? fileName)
    {
        Required.LoadMarketData(fileName);
    }

    public static void Destroy()
    {
        s_bases?.Delete();
        s_bases = null;
    }

    public static BaseDataList? Get()
    {
        return s_bases;
    }

    public static BaseDataList Required => s_bases ?? throw new InvalidOperationException("The list of bases is not loaded.");

    internal static BaseDataList? s_bases;
}
