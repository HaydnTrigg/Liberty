
namespace Liberty.Client;
using static Liberty.Client.InventoryItems_cpp;

public partial class InventoryItems
{
    public InventoryItems()
    {
        view = null;
        name = null;
        hull = null;
        frame = null;
        toggle = null;
        info = null;
        archID = 0;
        damaged = false;
        reset();
    }

    protected virtual void Destruct()
    {
        equipment.Delete();
    }

    public void Delete() => Destruct();

    public void reset()
    {
        equipment.equip.clear();
        damaged = false;
        if (view != null)
        {
            view.set_type(0u, false);
            view.select(-1, false, 0);
        }
    }

    public void set_ship(EquipDescList? list, bool damaged)
    {
        if (view != null)
            view.reset();
        if (archID == 0)
            return;
        Archetype.Ship? ship = Archetype.GetShip(archID);
        if (ship == null)
            return;

        reset();
        this.damaged = damaged;
        if (view != null)
        {
            view.set_ship(ship.archID.get_id(), true, damaged);
            view.set_equipment(list);
        }
        sort(list);

        foreach (EquipDesc item in equipment.equip)
        {
            if (GoodList.find_by_archetype(item.get_arch_id()) != null)
                item.set_owner((int)ObjectSerial.Of(this));
        }

        if (name != null)
            name.set_text_resource(ship.idsName);
        if (hull != null)
        {
            hull.handle_message(CARGOBAR_SET_AMOUNT, 100, FloatToInt(Player_GetHullStatus() * 100.0f));
            hull.handle_message(WIN_SET_TOOLTIP, IDS_HULL_TOOLTIP, 0);
        }
    }

    public void get_cargo(ref float capacity, ref float used)
    {
        capacity = 0.0f;
        used = 0.0f;
        if (archID != 0)
        {
            capacity = Archetype.GetShip(archID)!.holdSize;
            used = equipment.get_cargo_space_occupied();
        }
    }

    public bool remove(EquipDesc? item, int count)
    {
        if (count == 0)
            count = item!.count;

        for (StdList<EquipDesc>.Iterator it = equipment.equip.begin(); it != equipment.equip.end(); ++it)
        {
            if (it.Value != item)
                continue;

            if ((uint)count >= (uint)item.count)
                equipment.equip.erase(it);
            else
                item.set_count(item.count - count);
            if (view != null)
                view.set_equipment(equipment);
            return true;
        }
        return false;
    }

    public bool add(EquipDesc? item, int count, bool sound)
    {
        if (item == null)
            return false;
        if (count == 0)
            count = item.count;

        int old = item.count;
        item.set_count(count);
        item.set_equipped(false);
        equipment.add_equipment_item(item, arch_is_combinable(item.get_arch_id()));
        if (sound)
            InterfaceSound_PlayOrRestart(INTERFACE_SOUND_LOAD_CARGO);
        item.set_count(old);
        return true;
    }

    public bool install(EquipDesc? item, in CacheString hardpoint, int count, bool sound)
    {
        if (item == null || view == null)
            return false;
        if (count == 0)
            count = item.count;

        float volume = 0.0f;
        if (item.get_arch_id() != 0)
        {
            Archetype.Equipment? arch = Archetype.GetEquipment(item.get_arch_id());
            if (arch != null)
                volume = arch.volume;
        }
        uint space = (uint)FloatToInt((count < 1 ? 1 : count) * volume);
        float capacity = 0.0f, used = 0.0f;
        get_cargo(ref capacity, ref used);
        bool full = space > (uint)FloatToInt(capacity - used);

        int old = item.count;
        item.set_count(count);

        bool toBay = hardpoint.value == EquipDesc.CARGO_BAY_HP_NAME.value;
        if (item.is_internal() && toBay)
        {
            if (full)
            {
                item.set_count(old);
                if (sound)
                    Messaging_Say(InsufficientCargoSpace(), false);
                return false;
            }
            item.set_equipped(false);
            equipment.add_equipment_item(item, arch_is_combinable(item.get_arch_id()));
            if (sound)
                InterfaceSound_PlayOrRestart(INTERFACE_SOUND_LOAD_CARGO);
        }
        else
        {
            HardpointSummary summary = new HardpointSummary();
            summary.analyze_instance(view.instance);
            if (toBay)
            {
                if (full)
                {
                    item.set_count(old);
                    if (sound)
                        Messaging_Say(InsufficientCargoSpace(), false);
                    summary.Delete();
                    return false;
                }
                item.make_internal();
                item.set_equipped(false);
            }
            else
            {
                if (summary.find_name(hardpoint) == -1)
                {
                    item.set_count(old);
                    summary.Delete();
                    return false;
                }
                item.set_hardpoint(hardpoint);
                item.set_equipped(true);
            }

            equipment.add_equipment_item(item, arch_is_combinable(item.get_arch_id()));
            if (sound)
            {
                if (item.is_internal())
                    InterfaceSound_PlayOrRestart(INTERFACE_SOUND_LOAD_CARGO);
                else
                    play_sound(item.get_arch_id());
            }
            summary.Delete();
        }

        view.set_equipment(equipment);
        item.set_count(old);
        return true;
    }

    public void play_sound(uint archID)
    {
        Archetype.Equipment? arch = Archetype.GetEquipment(archID);
        if (arch == null)
            return;

        switch (arch.get_class_type())
        {
            case Archetype.AClassType.MINE_DROPPER:
            case Archetype.AClassType.PROJECTILE:
            case Archetype.AClassType.MUNITION:
            case Archetype.AClassType.MINE:
                InterfaceSound_PlayOrRestart(INTERFACE_SOUND_EQUIP_MOUNT03);
                break;

            case Archetype.AClassType.GUN:
            case Archetype.AClassType.COUNTER_MEASURE_DROPPER:
            case Archetype.AClassType.COUNTER_MEASURE:
                InterfaceSound_PlayOrRestart(INTERFACE_SOUND_EQUIP_MOUNT01);
                break;

            case Archetype.AClassType.EQUIPMENT:
            case Archetype.AClassType.COMMODITY:
            case Archetype.AClassType.SCANNER:
            case Archetype.AClassType.LIGHT:
            case Archetype.AClassType.TRACTOR:
            case Archetype.AClassType.REPAIR_DROID:
            case Archetype.AClassType.CLOAKING_DEVICE:
                InterfaceSound_PlayOrRestart(INTERFACE_SOUND_EQUIP_MOUNT05);
                break;

            case Archetype.AClassType.ENGINE:
            case Archetype.AClassType.THRUSTER:
                InterfaceSound_PlayOrRestart(INTERFACE_SOUND_EQUIP_MOUNT02);
                break;

            case Archetype.AClassType.POWER:
            case Archetype.AClassType.SHIELD:
            case Archetype.AClassType.SHIELD_GENERATOR:
                InterfaceSound_PlayOrRestart(INTERFACE_SOUND_EQUIP_MOUNT04);
                break;

            default:
                break;
        }
    }

    public void mount(EquipDesc? item, string? hardpoint)
    {
        if (item == null || view == null)
            return;
        if (CRuntime.StrICmp(item.hardpoint, hardpoint) == 0)
            return;

        item.set_hardpoint(new CacheString(hardpoint));
        if (hardpoint != EquipDesc.CARGO_BAY_HP_NAME.value)
            item.set_equipped(true);
        view.set_equipment(equipment);
        if (item.is_internal())
            InterfaceSound_PlayOrRestart(INTERFACE_SOUND_LOAD_CARGO);
        else
            play_sound(item.get_arch_id());
    }

    public bool show(EquipDesc? item, bool bought, int mode)
    {
        if (view == null)
            return false;

        if (item == null)
        {
            view.set_type(0u, false);
            view.select(-1, false, 0);
        }
        else if (item.is_internal() && (mode == INVENTORY_WEAPONS || mode == INVENTORY_EQUIPMENT))
        {
            Archetype.Gun? gun = null;
            Archetype.ShieldGenerator? shield = null;
            int type = GetEquipmentHardpointType(item, ref gun, ref shield);
            view.set_type(type, gun, shield, bought);
            view.select(-1, false, 0);
        }
        else if (item.is_internal())
        {
            view.set_type(0u, bought);
            view.select(-1, false, 0);
        }
        else
        {
            view.set_type(item, bought);
            view.select(view.find_instance(item.hardpoint), true, 0);
        }
        return true;
    }

    public void sort(EquipDescList? list)
    {
        equipment.equip.clear();

        StdVector<InventorySortEntry> entries = new();
        entries.reserve(list!.equip.size());
        foreach (EquipDesc item in list.equip)
        {
            InventorySortEntry entry = new();
            GoodInfo? good = GoodList.find_by_archetype(item.get_arch_id());
            entry.item = item;
            entry.arch = Archetype.GetEquipment(item.get_arch_id());
            entry.mountable = true;
            entry.named = false;
            entry.name = "";

            int category = NN_Inventory_GetCategory(item.get_arch_id());
            if (good != null && view != null)
            {
                if (category == INVENTORY_WEAPONS || category == INVENTORY_EQUIPMENT)
                {
                    if (view.find_free_hardpoint(good.goodID, true) == null)
                        entry.mountable = false;
                }
                else if (category == INVENTORY_AMMO)
                    entry.mountable = NN_Inventory_HasLauncherFor(list, item.get_arch_id());

                if (category == INVENTORY_COMMODITIES && entry.arch != null && !item.get_temporary())
                {
                    entry.named = true;
                    string text = entry.name;
                    LoadResourceString(entry.arch.idsName, ref text, 64);
                    entry.name = text;
                }
            }
            entries.push_back(entry);
        }

        Std.stable_sort(entries.begin(), entries.end(), SortsBefore);

        foreach (InventorySortEntry entry in entries)
            equipment.equip.push_back(entry.item!.Clone());
    }

    public void update_view()
    {
        if (view != null)
            view.set_equipment(equipment);
    }
}

public static partial class Globals
{
    public static int Inventory_GetShipValue(uint ship, bool damaged)
    {
        if (ship == 0 || locationController.@base == 0)
            return 0;
        LocationMarket? market = locationController.get_market(locationController.@base);
        if (market == null)
            return 0;
        GoodInfo? good = GoodList_get()!.find_by_ship_arch(ship);
        if (good == null)
            return 0;

        int price = FloatToInt(market.get_price(good.goodID));
        if (!damaged)
            return price;

        float hull = Player_GetHullStatus();
        float total = 0.0f;
        int count = 0;
        foreach (CollisionGroupDesc group in Player_GetCollisionGroups()!)
        {
            total += group.health;
            count++;
        }
        float health = count > 0 ? total / count : 1.0f;
        int value = FloatToInt(price * health * hull);
        return FloatToInt(value * SHIP_RESALE_FACTOR);
    }

    public static int Inventory_GetItemsValue(EquipDescList items, int owner, EquipDescList? mounted)
    {
        if (locationController.@base == 0)
            return 0;
        LocationMarket? market = locationController.get_market(locationController.@base);
        if (market == null)
            return 0;

        int total = 0;
        foreach (EquipDesc item in items.equip)
        {
            uint arch = item.get_arch_id();
            GoodInfo? good = GoodList.find_by_archetype(arch);
            if (good == null)
                continue;
            if (owner != 0 && item.owner != owner)
                continue;

            bool listed = mounted == null || mounted.find_equipment_item(item.get_id()) != null;
            if (NN_Inventory_GetCategory(arch) != INVENTORY_COMMODITIES && !good.multiCount && listed)
            {
                int price = FloatToInt(market.get_price(good.goodID) * USED_PRICE_FACTOR + 0.499999f);
                total += FloatToInt(item.count * item.status * price);
            }
            else
                total += item.count * FloatToInt(market.get_price(good.goodID));
        }
        return total;
    }
}

internal static partial class InventoryItems_cpp
{
    internal const int IDS_HULL_TOOLTIP = 0x408;
    internal const float USED_PRICE_FACTOR = 0.3f;
    internal const float SHIP_RESALE_FACTOR = 0.8f;

    internal static uint InsufficientCargoSpace_id;
    internal static bool InsufficientCargoSpace_id_guard;

    internal static uint InsufficientCargoSpace()
    {
        if (!InsufficientCargoSpace_id_guard)
        {
            InsufficientCargoSpace_id = CreateID("insufficient_cargo_space");
            InsufficientCargoSpace_id_guard = true;
        }
        return InsufficientCargoSpace_id;
    }

    public partial class InventorySortEntry
    {
        public EquipDesc? item;
        public Archetype.Equipment? arch;
        public bool mountable;
        public bool named;
        public string name { get; set => field = Text.Fit(value, 63); } = "";
    }

    internal static bool SortsBefore(InventorySortEntry a, InventorySortEntry b)
    {
        if (a.named != b.named)
            return b.named;
        if (a.named)
            return CRuntime.WcsICmp(a.name, b.name) < 0;
        if (a.mountable != b.mountable)
            return a.mountable;
        bool temporaryA = a.item!.get_temporary();
        bool temporaryB = b.item!.get_temporary();
        if (temporaryA != temporaryB)
            return temporaryA;

        int typeA = a.arch != null ? (int)a.arch.get_class_type() : 0;
        int typeB = b.arch != null ? (int)b.arch.get_class_type() : 0;
        if (typeA != typeB)
            return typeA < typeB;
        return a.item.get_arch_id() < b.item.get_arch_id();
    }
}
