
namespace Liberty.Game.Common;
using static Liberty.Game.Common.GoodList_cpp;

public partial class GoodInfo
{
    public GoodInfo()
    {
        goodID = 0;
        type = -1;
        archID = 0;
        shipGoodID = 0;
        price = 0.0f;
        goodBuyPrice = 0.0f;
        badBuyPrice = 0.0f;
        goodSellPrice = 0.0f;
        badSellPrice = 0.0f;
        jumpDist = 50;
        multiCount = false;
        idsName = 0;
        idsInfo = 0;
        hullGoodID = 0;
        freeAmmoArchetype = 0;
        freeAmmoCount = 0;
    }

    protected virtual void Destruct()
    {
        loadout.Delete();
    }

    public void Delete() => Destruct();

    public bool has_visual_attachment()
    {
        return attachmentArchetype.value.Length != 0;
    }
}

public partial class GoodInfoList
{
    public GoodInfoList()
    {
    }

    protected virtual void Destruct()
    {
        destroy();
    }

    public void Delete() => Destruct();

    public void destroy()
    {
        foreach (GoodInfo? good in goods)
        {
            good.Delete();
        }
        goods.clear();
        byID.clear();
        byArchetype.clear();
    }

    private void read_Good_block(INI_Reader? ini, GoodInfo? good)
    {
        uint equipment = 0;

        while (ini.read_value())
        {
            if (ini.is_value("nickname"))
            {
                uint id = CreateID(ini.get_value_string());
                if (find_by_id(id) != null)
                {
                    return;
                }
                good.goodID = id;
            }
            else if (ini.is_value("equipment"))
            {
                equipment = Archetype.GetEquipmentID(new ID_String(ini.get_value_string()));
            }
            else if (ini.is_value("free_ammo"))
            {
                good.freeAmmoArchetype = Archetype.GetEquipmentID(new ID_String(ini.get_value_string(0)));
                good.freeAmmoCount = ini.get_value_int(1);
            }
            else if (ini.is_value("ids_name") || ini.is_value("name"))
            {
                good.idsName = ini.get_value_int(0);
            }
            else if (ini.is_value("ids_info") || ini.is_value("info_desc"))
            {
                good.idsInfo = ini.get_value_int(0);
            }
            else if (ini.is_value("category"))
            {
                string? value = ini.get_value_string();
                bool found = false;
                foreach (GoodCategory category in GOOD_CATEGORIES)
                {
                    if (CRuntime.StrICmp(value, category.name) == 0)
                    {
                        good.type = category.value;
                        found = true;
                        break;
                    }
                }
                if (!found)
                {
                    COMMON_ERROR("Common/GoodList.cpp", 135, "unknown value: category = %s", ini.get_value_string());
                }
            }
            else if (ini.is_value("ship"))
            {
                good.shipGoodID = Archetype.GetShipID(new ID_String(ini.get_value_string()));
            }
            else if (ini.is_value("price"))
            {
                good.price = (float)ini.get_value_int(0);
                if (good.goodBuyPrice == 0.0f)
                {
                    good.goodBuyPrice = good.price * 0.95f;
                }
                if (good.badBuyPrice == 0.0f)
                {
                    good.badBuyPrice = good.price * 1.05f;
                }
                if (good.goodSellPrice == 0.0f)
                {
                    good.goodSellPrice = good.price * 1.05f;
                }
                if (good.badSellPrice == 0.0f)
                {
                    good.badSellPrice = good.price * 0.95f;
                }
            }
            else if (ini.is_value("good_buy_price"))
            {
                good.goodBuyPrice = ini.get_value_float(0) * good.price;
            }
            else if (ini.is_value("bad_buy_price"))
            {
                good.badBuyPrice = ini.get_value_float(0) * good.price;
            }
            else if (ini.is_value("good_sell_price"))
            {
                good.goodSellPrice = ini.get_value_float(0) * good.price;
            }
            else if (ini.is_value("bad_sell_price"))
            {
                good.badSellPrice = ini.get_value_float(0) * good.price;
            }
            else if (ini.is_value("jump_dist"))
            {
                good.jumpDist = ini.get_value_int(0);
            }
            else if (ini.is_value("shop_archetype"))
            {
                good.shopArchetype = new UniqueCacheString(ini.get_value_string());
            }
            else if (ini.is_value("material_library"))
            {
                good.materialLibrary = new UniqueCacheString(ini.get_value_string());
            }
            else if (ini.is_value("item_icon"))
            {
                good.itemIcon = new UniqueCacheString(ini.get_value_string());
            }
            else if (ini.is_value("HP_child"))
            {
                good.hpChild = new CacheString(ini.get_value_string());
            }
            else if (ini.is_value("attachment_archetype"))
            {
                good.attachmentArchetype = new UniqueCacheString(ini.get_value_string());
            }
            else if (ini.is_value("hull"))
            {
                GoodInfo? hull = GoodList.find_by_nickname(ini.get_value_string());
                if (hull != null)
                {
                    good.hullGoodID = hull.goodID;
                }
                else
                {
                    COMMON_WARNING("Common/GoodList.cpp", 213, "unknown hull = %s", ini.get_value_string());
                }
            }
            else if (ini.is_value("addon"))
            {
                ID_String archetype = new ID_String(ini.get_value_string(0));
                CacheString hardpoint = new CacheString(ini.get_value_string(1));
                int count = ini.get_value_int(2);
                if (count <= 0)
                {
                    count = 1;
                }

                string slot = "";
                if (!ini.is_value_empty(3))
                {
                    slot = Text.Fit(ini.get_value_string(3), 64 - 1);
                }

                EquipDesc desc;
                if (CRuntime.StrICmp(slot, "mid") == 0)
                {
                    good.addonsMid.push_back(new EquipDesc());
                    desc = good.addonsMid.back();
                }
                else if (CRuntime.StrICmp(slot, "high") == 0)
                {
                    good.addonsHigh.push_back(new EquipDesc());
                    desc = good.addonsHigh.back();
                }
                else
                {
                    good.loadout.equip.push_back(new EquipDesc());
                    desc = good.loadout.equip.back();
                }

                desc.set_arch_id(Archetype.GetEquipmentID(archetype));
                desc.set_count(count);
                desc.set_status(1.0f);
                desc.set_equipped(true);
                if (CRuntime.StrICmp(hardpoint.value, "internal") == 0)
                {
                    desc.make_internal();
                }
                else
                {
                    desc.set_hardpoint(hardpoint);
                }
            }
            else if (ini.is_value("combinable"))
            {
                good.multiCount = ini.get_value_bool(0);
            }
            else
            {
                ((CommReferrable)good).read_comm_ini_data(ini);
            }
        }

        if (good.type == 0 || good.type == 1)
        {
            good.archID = equipment;

            Archetype.Equipment? archetype = Archetype.GetEquipment(equipment);
            if (archetype == null)
            {
                COMMON_WARNING("Common/GoodList.cpp", 285, "Good (%u) has no known equipment archetype", good.goodID);
            }
            else
            {
                if (good.idsName == 0)
                {
                    good.idsName = (int)archetype.idsName;
                }
                if (good.idsInfo == 0)
                {
                    good.idsInfo = (int)archetype.idsInfo;
                }
                if (archetype.is_attached())
                {
                    if (good.attachmentArchetype.value.Length == 0 && archetype.archName.value.Length != 0)
                    {
                        good.attachmentArchetype.value = archetype.archName.value;
                    }

                    Archetype.AttachedEquipment attached = (Archetype.AttachedEquipment)archetype;
                    if (good.hpChild.value.Length == 0 && attached.hpChild.value.Length != 0)
                    {
                        good.hpChild = attached.hpChild;
                    }
                }
            }
        }
        else
        {
            good.archID = 0;
        }

        if (good.shopArchetype.value.Length == 0 && good.attachmentArchetype.value.Length != 0)
        {
            good.shopArchetype = good.attachmentArchetype;
        }
    }

    public void load(string? file)
    {
        string path = "";
        GetFileSysPath(ref path, file, DALib.Data);

        using INI_Reader ini = new INI_Reader();
        if (ini.open(path, false))
        {
            while (ini.read_header())
            {
                if (ini.is_header("Good"))
                {
                    GoodInfo good = new GoodInfo();
                    read_Good_block(ini, good);
                    if (good.goodID == 0)
                    {
                        good.Delete();
                        continue;
                    }
                    goods.push_back(good);

                    uint id = good.goodID;
                    uint equipment = good.archID;
                    if (id != 0 && equipment != 0 && id != equipment)
                    {
                        ID_String nickname = new ID_String();
                        nickname.id = id;
                        COMMON_WARNING("Common/GoodList.cpp", 352, "Good (%s) nickname different from equipment", nickname.get_string());
                    }
                    byID[id] = good;
                    byArchetype[equipment] = good;
                }
                else if (ini.is_header("GoodType"))
                {
                    COMMON_WARNING("Common/GoodList.cpp", 359, "[GoodType] is obsolete in ini file %s\n", file);
                }
            }
            ini.close();
        }
        else
        {
            COMMON_ERROR("Common/GoodList.cpp", 366, "Cannot open goods file %s\n", path);
        }
    }

    public GoodInfo? find_by_id(uint id)
    {
        StdMap<uint, GoodInfo?>.Iterator it = byID.find(id);
        return it != byID.end() ? it.Value.second : null;
    }

    public GoodInfo? find_by_archetype(uint id)
    {
        StdMap<uint, GoodInfo?>.Iterator it = byArchetype.find(id);
        return it != byArchetype.end() ? it.Value.second : null;
    }

    public GoodInfo? find_by_name(string? name)
    {
        return find_by_id(CreateID(name));
    }

    public GoodInfo? find_by_ship_arch(uint ship)
    {
        foreach (GoodInfo? good in goods)
        {
            if (good.shipGoodID == ship)
            {
                return good;
            }
        }
        return null;
    }
}

public static partial class GoodList
{
    public static GoodInfo? find_by_id(uint id)
    {
        return Goods.find_by_id(id);
    }

    public static GoodInfo? find_by_nickname(string? name)
    {
        return Goods.find_by_name(name);
    }

    public static GoodInfo? find_by_archetype(uint id)
    {
        return Goods.find_by_archetype(id);
    }
}

public static partial class Globals
{
    public static void GoodList_destroy()
    {
        Goods.destroy();
    }

    public static void GoodList_load(string? file_name)
    {
        Goods.load(file_name);
    }

    public static GoodInfoList? GoodList_get()
    {
        return Goods;
    }

    public static uint Good2Arch(uint good_id)
    {
        GoodInfo? good = GoodList.find_by_id(good_id);
        return good != null ? good.archID : 0;
    }

    public static uint Arch2Good(uint arch_id)
    {
        GoodInfo? good = GoodList.find_by_archetype(arch_id);
        return good != null ? good.goodID : 0;
    }
}

internal static partial class GoodList_cpp
{
    public partial class GoodCategory
    {
        public string? name;
        public int value;
    }

    internal static readonly GoodCategory[] GOOD_CATEGORIES =
    [
        new GoodCategory { name = "Commodity", value = 0 },
        new GoodCategory { name = "Equipment", value = 1 },
        new GoodCategory { name = "ShipHull", value = 2 },
        new GoodCategory { name = "Ship", value = 3 },
    ];
    internal static GoodInfoList Goods = new();
}
