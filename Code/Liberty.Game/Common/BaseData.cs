using System.Collections.Generic;

namespace Liberty.Game.Common;

public class BaseData
{
    public BaseId GetBaseId()
    {
        return BaseId;
    }

    public List<RoomData> GetConstRoomDataList()
    {
        return RoomDataList;
    }

    public SortedDictionary<GoodId, MarketGoodInfo> GetMarket()
    {
        return Market;
    }

    public float GetPriceVariance()
    {
        return PriceVariance;
    }

    public float GetShipRepairCost()
    {
        return ShipRepairCost;
    }

    public RoomId GetStartLocation()
    {
        return StartLocation;
    }

    public BaseId BaseId;
    public RoomId StartLocation;
    public float PriceVariance;
    public float ShipRepairCost;
    public SortedDictionary<GoodId, MarketGoodInfo> Market = [];
    public List<RoomData> RoomDataList = [];

    public BaseData()
    {
        BaseId = BaseId.None;
        StartLocation = RoomId.None;
        PriceVariance = 0.0f;
        ShipRepairCost = 0.33f;
    }

    protected virtual void Destruct()
    {
        foreach (RoomData? room in RoomDataList)
        {
            room.Delete();
        }
    }

    public void Delete() => Destruct();

    public void SetMarketGood(GoodId goodId, int minimum, int stock, TransactionType transactionType, float priceScale, float requiredLevel, float requiredReputation)
    {
        if (minimum == 0 && stock == 0 && transactionType == TransactionType.BuysAndSells && priceScale == 1.0 && requiredLevel == 0.0f && requiredReputation == -1.0f)
        {
            return;
        }

        MarketGoodInfo marketGood = new MarketGoodInfo();
        marketGood.GoodId = goodId;
        marketGood.Price = (float)FloatToInt(GoodList.Require(goodId).Price * priceScale);
        marketGood.Minimum = minimum;
        marketGood.Stock = stock;
        marketGood.Transaction = transactionType;
        marketGood.RequiredLevel = requiredLevel;
        marketGood.RequiredReputation = requiredReputation;
        if (Market.TryGetValue(goodId, out MarketGoodInfo? entry))
        {
            entry.CopyFrom(marketGood);
        }
        else
        {
            Market.Add(goodId, marketGood);
        }
    }

    private void ReadBaseBlock(IniFileReader ini)
    {
        while (ini.ReadValue())
        {
            if (ini.IsValue("nickname"))
            {
            }
            else if (ini.IsValue("start_room"))
            {
                StartLocation = MakeLocationId(BaseId, ini.GetValueString());
            }
            else if (ini.IsValue("price_variance"))
            {
                PriceVariance = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("ship_repair_cost"))
            {
                ShipRepairCost = ini.GetValueFloat(0);
            }
            else
            {
                GameLog.Error($"Invalid ini data in file {ini.GetFileName()}");
            }
        }

        if (StartLocation == RoomId.None)
        {
            GameLog.Error($"No start room in base ini file {ini.GetFileName()}");
        }
    }

    private void ReadRoomBlock(IniFileReader ini)
    {
        RoomData room = new RoomData();
        RoomDataList.Add(room);

        string nickname = "";
        string file = "";
        while (ini.ReadValue())
        {
            if (ini.IsValue("nickname"))
            {
                nickname = ini.GetValueString();
            }
            else if (ini.IsValue("file"))
            {
                file = ini.GetValueString();
            }
            else
            {
                GameLog.Error($"Invalid ini data in file {ini.GetName()}");
            }
        }

        if (nickname.Length != 0 && file.Length != 0)
        {
            room.Initialize(GetBaseId(), MakeLocationId(GetBaseId(), nickname), nickname, file);
        }
        else
        {
            GameLog.Error($"Invalid [Room] entry in ini file {ini.GetName()}, nickname or file is missing");
        }
    }

    public void ReadFromIni(string? file, BaseId id)
    {
        BaseId = id;

        string path = "";
        GamePaths.GetFileSystemPath(ref path, file, global::Liberty.Files.FileSystems.DataFolder.Files);

        IniFileReader ini = new IniFileReader();
        if (!ini.Open(path))
        {
            GameLog.Error($"Cannot open base .ini file {path}");
            return;
        }

        while (ini.ReadHeader())
        {
            if (ini.IsHeader("Base") || ini.IsHeader("BaseInfo"))
            {
                ReadBaseBlock(ini);
            }
            else if (ini.IsHeader("Room"))
            {
                ReadRoomBlock(ini);
            }
            else
            {
                GameLog.Error($"Invalid ini block in file {ini.GetFileName()}");
            }
        }
        ini.Close();
    }

    public static RoomId MakeLocationId(BaseId @base, string? name)
    {
        return new RoomId(NicknameId.Create($"{@base:X}_{name ?? "(null)"}"));
    }
}
