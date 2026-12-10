
namespace Liberty.Game.Server;
using static Liberty.Game.Server.CheatChecks_cpp;

public partial class PlayerData
{
    public void send_null_packet()
    {
        if (!SinglePlayer())
        {
            pClient.SendPacket(client, null);
        }
    }

    public bool check_position(in Vector position, double arg1)
    {
        if (SinglePlayer())
        {
            return true;
        }

        GameObject? @object = (GameObject?)GetObjRW(ship);
        if (@object == null)
        {
            return true;
        }

        double x = position.X;
        double y = position.Y;
        double z = position.Z;
        if (x * x + y * y + z * z > MAX_DISTANCE * MAX_DISTANCE)
        {
            @object.object_destroyed(FUSE, ship);
            return false;
        }
        return true;
    }

    public void update_worth()
    {
        worth = get_asset_value();
    }

    public int get_asset_value()
    {
        BaseInfo? info = GetPlayerBase(@base);
        if (info == null)
        {
            return 0;
        }

        int total = money;
        foreach (EquipDesc item in equipDescList.equip)
        {
            uint archID = item.get_arch_id();
            uint good = Arch2Good(archID);
            if (good == 0)
            {
                continue;
            }

            float price = info.get_price(good);
            long each;
            if (arch_is_combinable(archID))
            {
                each = FloatToLong(price);
            }
            else
            {
                each = DoubleToLong((double)CARGO_VALUE * price + (double)0.499999f);
            }
            int amount = (int)(each * item.get_count());
            if (amount > MAX_MONEY || total > MAX_MONEY)
            {
                total = MAX_MONEY;
            }
            else
            {
                total += amount;
            }
        }

        int shipPrice = 0;
        if ((shipArchetype & ID_MASK) != 0)
        {
            GoodInfo? shipGood = GoodList_get().find_by_ship_arch(shipArchetype);
            if (shipGood != null)
            {
                shipPrice = DoubleToInt((double)SHIP_VALUE * info.get_price(shipGood.goodID));
            }
        }

        if (shipPrice > MAX_MONEY || total > MAX_MONEY)
        {
            return MAX_MONEY;
        }
        return total + shipPrice;
    }

    public bool is_overloaded()
    {
        Archetype.Ship? archetype = Archetype.GetShip(shipArchetype);
        if (archetype == null)
        {
            return false;
        }
        return equipDescList.get_cargo_space_occupied() > archetype.holdSize;
    }

    public void store_landing_equipment()
    {
        shipArchetypeWhenLanding = shipArchetype;
        shadowEquipDescList.CopyFrom(equipDescList);
    }

    public bool not_sold_on_base()
    {
        BaseInfo? info = GetPlayerBase(@base);
        if (info == null)
        {
            return false;
        }

        EquipDescList shipEquipment = new EquipDescList();
        if (shipArchetypeWhenLanding != shipArchetype)
        {
            GoodInfo? shipGood = null;
            foreach (ref var entry in info.data.market)
            {
                if (!IsSoldByBase(entry.second))
                {
                    continue;
                }
                GoodInfo? good = GoodList.find_by_id(entry.second.goodID);
                if (good == null || good.type != GOOD_SHIP)
                {
                    continue;
                }
                GoodInfo? hull = GoodList.find_by_id(good.hullGoodID);
                if (hull != null && hull.shipGoodID == shipArchetype)
                {
                    shipGood = good;
                    break;
                }
            }
            if (shipGood == null)
            {
                return true;
            }
            shipEquipment.CopyFrom(shipGood.loadout);
        }

        EquipDescList equipment = equipDescList.Clone();
        if (shipArchetypeWhenLanding == shipArchetype)
        {
            foreach (EquipDesc item in equipDescList.equip)
            {
                if (shadowEquipDescList.find_equipment_item(item.get_id()) != null)
                {
                    equipment.remove_equipment_item(item.get_id(), -1);
                }
            }
        }

        foreach (EquipDesc item in equipment.equip)
        {
            uint archID = item.get_arch_id();
            if (Archetype.GetEquipment(archID) == null)
            {
                return true;
            }

            uint good = Arch2Good(archID);
            MarketGoodInfo? market = good != 0 ? info.get_market_good(good) : null;
            if (market != null && IsSoldByBase(market))
            {
                continue;
            }

            if (CountItems(equipDescList, archID) > CountItems(shadowEquipDescList, archID))
            {
                if (shipArchetypeWhenLanding == shipArchetype || CountItems(shipEquipment, archID) <= 0)
                {
                    return true;
                }
            }
        }
        return false;
    }

    public bool equipment_exceeds_class()
    {
        Archetype.Ship? ship = Archetype.GetShip(shipArchetype);
        if (ship == null)
        {
            return false;
        }

        int shieldIndex = GetHardpointTypeIndex(SHIELD_CLASSES, GetBestHardpointType(ship, SHIELD_CLASSES));
        int gunIndex = GetHardpointTypeIndex(GUN_CLASSES, GetBestHardpointType(ship, GUN_CLASSES));

        foreach (EquipDesc item in equipDescList.equip)
        {
            if (item.get_hardpoint().value == EquipDesc.CARGO_BAY_HP_NAME.value)
            {
                continue;
            }
            Archetype.Equipment? equipment = Archetype.GetEquipment(item.get_arch_id());
            if (equipment == null)
            {
                continue;
            }

            Archetype.AClassType type = equipment.get_class_type();
            if (type == Archetype.AClassType.SHIELD_GENERATOR)
            {
                if (GetHardpointTypeIndex(SHIELD_CLASSES, (int)equipment.get_hp_type()) < shieldIndex)
                {
                    return true;
                }
            }
            if (type == Archetype.AClassType.GUN)
            {
                Archetype.Gun gun = (Archetype.Gun)equipment;
                int best = 0;
                int count = gun.get_number_of_hp_types();
                for (int i = 0; i < count; i++)
                {
                    if ((int)gun.get_hp_type_by_index(i) > best)
                    {
                        best = (int)gun.get_hp_type_by_index(i);
                    }
                }
                if (GetHardpointTypeIndex(GUN_CLASSES, best) < gunIndex)
                {
                    return true;
                }
            }
        }
        return false;
    }

    public void report_cheat(int reason)
    {
        string name = Narrow(get_character_name());
        string accountText = Narrow(accountName);
        string? reasonText = CHEAT_REASONS[reason];

        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "LOG: Possible cheating detected (%s) by %s (%s)!", reasonText,
            name, accountText);

        RenderDisplayList rdl = new RenderDisplayList();
        rdl.nodes.push_back(new RDLNodePtr(new StyleNode(CHAT_STYLE_UNIVERSE)));
        rdl.nodes.push_back(new RDLNodePtr(new TextNode(cheatMessage, -1)));
        rdl.nodes.push_back(new RDLNodePtr(new TextNode(get_character_name(), -1)));
        BinaryRDLWriter writer = new BinaryRDLWriter();
        uint size = 0;
        if (writer.write_buffer(rdl, cheatChat, (uint)cheatChat.Length, ref size))
        {
            Globals.Server.SubmitChat(new CHAT_ID(), size, cheatChat, CHATID_UNIVERSE, -1);
        }

        string path = "";
        MakePath(ref path, GetAccountsPath(), "cheaters.log", null);
        CFile? file = CFile.fopen(path, "a+");
        if (file != null)
        {
            global::System.DateTime time = CRuntime.GetLocalTime();
            CFile.fprintf(file, "%d/%d/%d %.2d:%.2d:%.2d Possible cheating detected (", time.Month, time.Day, time.Year,
                time.Hour, time.Minute, time.Second);
            CFile.fprintf(file, "%s) by %s(%s)\n", reasonText, name, accountText);
            CFile.fclose(file);
        }
    }
}

public static partial class Globals
{
    public static void LoadCheatMessage()
    {
        if (SinglePlayer())
        {
            return;
        }

        string path;
        string drive;
        string dir;
        path = Text.Fit(global::System.Environment.ProcessPath, CRuntime.MAX_PATH - 1);
        CRuntime._splitpath(path, out drive, out dir, out _, out _);
        path = CRuntime._makepath(drive, dir, "CheatMessage", "txt");

        CFile? file = CFile.fopen(path, "rb");
        if (file == null)
        {
            return;
        }
        byte[] text = new byte[80 * sizeof(char)];
        int count = CFile.fread(text, sizeof(char), 80, file);
        if (count != 0)
        {
            string read = new string(global::System.Runtime.InteropServices.MemoryMarshal.Cast<byte, char>(new global::System.ReadOnlySpan<byte>(text, 0, count * sizeof(char))));
            read = read.Substring(0, count < 80 - 1 ? count : 80 - 1);
            int end = read.IndexOf('\0');
            cheatMessage = end >= 0 ? read.Substring(0, end) : read;
        }
        CFile.fclose(file);
    }

    public static CheatReason FindCheat(PlayerData player)
    {
        if (player.@base == 0)
        {
            return CHEAT_NONE;
        }
        if (player.equipment_exceeds_class())
        {
            return CHEAT_CLASS;
        }
        if (player.not_sold_on_base())
        {
            return CHEAT_NOT_SOLD;
        }
        if (player.get_asset_value() > player.worth)
        {
            return CHEAT_ASSETS;
        }
        if (player.is_overloaded())
        {
            return CHEAT_OVERLOADED;
        }
        return CHEAT_NONE;
    }
}

internal static partial class CheatChecks_cpp
{
    internal const double MAX_DISTANCE = 750000.0;
    internal const int GOOD_SHIP = 3;
    internal static readonly string?[] CHEAT_REASONS =
    [
        "None",
        "Ship Related",
        "Ship or Equipment not sold on base",
        "Equipment exceeds ship specs",
        "Ship capacity exceeded",
    ];
    internal static string cheatMessage { get; set => field = Text.Fit(value, 79); } = "Possible cheating detected: ";
    internal static byte[] cheatChat = new byte[512];
    internal static readonly int[] SHIELD_CLASSES = [ 46, 56, 66, 45, 55, 65, 44, 54, 64, 43, 53, 63, 42, 52, 62, 41, 51, 61, 40, 50, 60,
        39, 49, 59, 38, 48, 58, 37, 47, 57, 0 ];
    internal static readonly int[] GUN_CLASSES = [ 24, 34, 23, 33, 22, 32, 21, 31, 20, 30, 19, 29, 18, 28, 17, 27, 16, 26, 15, 25, 0 ];

    internal static int GetBestHardpointType(Archetype.Ship? ship, global::System.ReadOnlySpan<int> types)
    {
        for (int i = 0; types[i] != 0; i++)
        {
            if (ship.get_legal_hps((HpAttachmentType)types[i]) != null)
            {
                return types[i];
            }
        }
        return 0;
    }

    internal static int GetHardpointTypeIndex(global::System.ReadOnlySpan<int> types, int type)
    {
        int i = 0;
        while (types[i] != type && types[i] != 0)
        {
            i++;
        }
        return i;
    }

    internal static int CountItems(EquipDescList list, uint arch_id)
    {
        int count = 0;
        foreach (EquipDesc item in list.equip)
        {
            if (item.get_arch_id() == arch_id && item.get_count() > 0 && item.get_count() < 1000000)
            {
                count += item.get_count();
            }
        }
        return count;
    }

    internal static string Narrow(string? text)
    {
        string narrow = "";
        for (int i = 0; CRuntime.CharAt(text, i) != 0; i++)
        {
            narrow += (char)(byte)text[i];
        }
        return narrow;
    }

    internal static BaseInfo? GetPlayerBase(uint @base)
    {
        if (@base == 0)
        {
            return null;
        }
        BaseDB? db = BaseDB.get();
        return db != null ? db.get_base(@base) : null;
    }
}
