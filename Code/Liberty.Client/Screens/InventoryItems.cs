using System;
using System.Collections.Generic;
using System.Linq;
using Liberty.Client.Bases;
using Liberty.Files.Text;
using Liberty.Client.Common;
using Liberty.Client.Interface;

namespace Liberty.Client.Screens;

public class InventoryItems
{
    private static int s_listsCreated;

    public readonly int OwnerMark = global::System.Threading.Interlocked.Increment(ref s_listsCreated);

    public InventoryItems()
    {
        ShipView = null;
        InformationButton = null;
        ShipArchetypeId = ArchetypeId.None;
        Reset();
    }

    protected virtual void Destruct()
    {
        Equipment.Delete();
    }

    public void Delete() => Destruct();

    public void Reset()
    {
        Equipment.Equip.Clear();
        if (ShipView != null)
        {
            ShipView.Deselect();
        }
    }

    public void SetShip(EquipmentItemList list, bool damaged)
    {
        if (ShipView != null)
            ShipView.Reset();
        if (ShipArchetypeId == ArchetypeId.None)
            return;
        Archetype.Ship? ship = Archetype.GetShip(ShipArchetypeId);
        if (ship == null)
            return;

        Reset();
        if (ShipView != null)
        {
            ShipView.SetShip(ship.GetId(), true, damaged);
            ShipView.SetEquipment(list);
        }
        Sort(list);

        foreach (EquipmentItem item in Equipment.Equip)
        {
            if (GoodList.FindByArchetype(item.GetArchetypeId()) != null)
                item.SetOwner(OwnerMark);
        }
    }

    public void GetCargo(ref float capacity, ref float used)
    {
        capacity = 0.0f;
        used = 0.0f;
        if (ShipArchetypeId != ArchetypeId.None)
        {
            capacity = Archetype.RequireShip(ShipArchetypeId).HoldSize;
            used = Equipment.GetCargoSpaceOccupied();
        }
    }

    public void Remove(EquipmentItem item, int count)
    {
        if (count == 0)
            count = item.Count;

        if (!Equipment.Equip.Contains(item))
            return;

        if ((uint)count >= (uint)item.Count)
            Equipment.Equip.Remove(item);
        else
            item.SetCount(item.Count - count);
        if (ShipView != null)
            ShipView.SetEquipment(Equipment);
    }

    public bool Add(EquipmentItem? item, int count, bool sound)
    {
        if (item == null)
            return false;
        if (count == 0)
            count = item.Count;

        int ownCount = item.Count;
        item.SetCount(count);
        item.SetEquipped(false);
        Equipment.AddEquipmentItem(item, GoodList.IsCombinable(item.GetArchetypeId()));
        if (sound)
            InterfaceSound.PlayOrRestart(InterfaceSoundId.LoadCargo);
        item.SetCount(ownCount);
        return true;
    }

    public bool Install(EquipmentItem? item, in CacheString hardpoint, int count, bool sound)
    {
        if (item == null || ShipView == null)
            return false;
        if (count == 0)
            count = item.Count;

        float volume = 0.0f;
        if (item.GetArchetypeId() != ArchetypeId.None)
        {
            Archetype.Equipment? archetype = Archetype.GetEquipment(item.GetArchetypeId());
            if (archetype != null)
                volume = archetype.Volume;
        }
        uint space = (uint)FloatToInt((count < 1 ? 1 : count) * volume);
        float capacity = 0.0f, used = 0.0f;
        GetCargo(ref capacity, ref used);
        bool holdFull = space > (uint)FloatToInt(capacity - used);

        int ownCount = item.Count;
        item.SetCount(count);

        bool toCargoBay = hardpoint.Value == EquipmentItem.CargoBayHardpointName.Value;
        if (item.IsInternal() && toCargoBay)
        {
            if (holdFull)
            {
                item.SetCount(ownCount);
                if (sound)
                    Messaging.Say(InsufficientCargoSpaceVoiceLine());
                return false;
            }
            item.SetEquipped(false);
            Equipment.AddEquipmentItem(item, GoodList.IsCombinable(item.GetArchetypeId()));
            if (sound)
                InterfaceSound.PlayOrRestart(InterfaceSoundId.LoadCargo);
        }
        else
        {
            HardpointSummary summary = new HardpointSummary();
            summary.AnalyzeInstance(ShipView.Instance);
            if (toCargoBay)
            {
                if (holdFull)
                {
                    item.SetCount(ownCount);
                    if (sound)
                        Messaging.Say(InsufficientCargoSpaceVoiceLine());
                    summary.Delete();
                    return false;
                }
                item.MakeInternal();
                item.SetEquipped(false);
            }
            else
            {
                if (summary.FindName(hardpoint) == -1)
                {
                    item.SetCount(ownCount);
                    summary.Delete();
                    return false;
                }
                item.SetHardpoint(hardpoint);
                item.SetEquipped(true);
            }

            Equipment.AddEquipmentItem(item, GoodList.IsCombinable(item.GetArchetypeId()));
            if (sound)
            {
                if (item.IsInternal())
                    InterfaceSound.PlayOrRestart(InterfaceSoundId.LoadCargo);
                else
                    PlaySound(item.GetArchetypeId());
            }
            summary.Delete();
        }

        ShipView.SetEquipment(Equipment);
        item.SetCount(ownCount);
        return true;
    }

    public void PlaySound(ArchetypeId archetypeId)
    {
        Archetype.Equipment? archetype = Archetype.GetEquipment(archetypeId);
        if (archetype == null)
            return;

        switch (archetype.GetClassType())
        {
            case Archetype.ClassType.MineDropper:
            case Archetype.ClassType.Projectile:
            case Archetype.ClassType.Munition:
            case Archetype.ClassType.Mine:
                InterfaceSound.PlayOrRestart(InterfaceSoundId.EquipMount03);
                break;

            case Archetype.ClassType.Gun:
            case Archetype.ClassType.CounterMeasureDropper:
            case Archetype.ClassType.CounterMeasure:
                InterfaceSound.PlayOrRestart(InterfaceSoundId.EquipMount01);
                break;

            case Archetype.ClassType.Equipment:
            case Archetype.ClassType.Commodity:
            case Archetype.ClassType.Scanner:
            case Archetype.ClassType.Light:
            case Archetype.ClassType.Tractor:
            case Archetype.ClassType.RepairDroid:
            case Archetype.ClassType.CloakingDevice:
                InterfaceSound.PlayOrRestart(InterfaceSoundId.EquipMount05);
                break;

            case Archetype.ClassType.Engine:
            case Archetype.ClassType.Thruster:
                InterfaceSound.PlayOrRestart(InterfaceSoundId.EquipMount02);
                break;

            case Archetype.ClassType.Power:
            case Archetype.ClassType.Shield:
            case Archetype.ClassType.ShieldGenerator:
                InterfaceSound.PlayOrRestart(InterfaceSoundId.EquipMount04);
                break;

            default:
                break;
        }
    }

    public void Show(EquipmentItem? item)
    {
        if (ShipView == null)
            return;

        ShipView.Deselect();
        if (item != null && !item.IsInternal())
            ShipView.Select(ShipView.FindInstance(item.Hardpoint));
    }

    public void Sort(EquipmentItemList list)
    {
        Equipment.Equip.Clear();

        List<InventorySortEntry> entries = [];
        foreach (EquipmentItem item in list.Equip)
        {
            InventorySortEntry entry = new() { Item = item };
            GoodInfo? good = GoodList.FindByArchetype(item.GetArchetypeId());
            entry.Archetype = Archetype.GetEquipment(item.GetArchetypeId());
            entry.Mountable = true;
            entry.Named = false;
            entry.Name = "";

            InventoryCategory category = NeuroNetInventory.GetCategory(item.GetArchetypeId());
            if (good != null && ShipView != null)
            {
                if (category == InventoryCategory.Weapons || category == InventoryCategory.Equipment)
                {
                    if (ShipView.FindFreeHardpoint(good.GoodId, true) == null)
                        entry.Mountable = false;
                }
                else if (category == InventoryCategory.Ammo)
                    entry.Mountable = NeuroNetInventory.HasLauncherFor(list, item.GetArchetypeId());

                if (category == InventoryCategory.Commodities && entry.Archetype != null && !item.GetTemporary())
                {
                    entry.Named = true;
                    ResourceStrings.Load(entry.Archetype.IdsName, ref entry.Name, 64);
                }
            }
            entries.Add(entry);
        }

        foreach (InventorySortEntry entry in entries.Order(Comparer<InventorySortEntry>.Create((left, right) =>
            SortsBefore(left, right) ? -1 : SortsBefore(right, left) ? 1 : 0)))
            Equipment.Equip.Add(entry.Item.Clone());
    }

    public void UpdateView()
    {
        if (ShipView != null)
            ShipView.SetEquipment(Equipment);
    }

    public static int GetShipValue(ArchetypeId shipArchetypeId)
    {
        if (shipArchetypeId == ArchetypeId.None || LocationController.Instance.CurrentBase == BaseId.None)
            return 0;
        LocationMarket? market = LocationController.Instance.GetMarket(LocationController.Instance.CurrentBase);
        if (market == null)
            return 0;
        GoodInfo? good = GoodList.Get().FindByShipArchetype(shipArchetypeId);
        if (good == null)
            return 0;

        int price = FloatToInt(market.GetPrice(good.GoodId));

        float hullHealth = Player.GetHullStatus();
        float total = 0.0f;
        int count = 0;
        foreach (CollisionGroupState group in Player.GetCollisionGroups())
        {
            total += group.Health;
            count++;
        }
        float averageGroupHealth = count > 0 ? total / count : 1.0f;
        int value = FloatToInt(price * averageGroupHealth * hullHealth);
        return FloatToInt(value * ShipResaleFactor);
    }

    public static int GetItemsValue(EquipmentItemList items, int owner, EquipmentItemList? mounted)
    {
        if (LocationController.Instance.CurrentBase == BaseId.None)
            return 0;
        LocationMarket? market = LocationController.Instance.GetMarket(LocationController.Instance.CurrentBase);
        if (market == null)
            return 0;

        int total = 0;
        foreach (EquipmentItem item in items.Equip)
        {
            ArchetypeId archetypeId = item.GetArchetypeId();
            GoodInfo? good = GoodList.FindByArchetype(archetypeId);
            if (good == null)
                continue;
            if (owner != 0 && item.Owner != owner)
                continue;

            bool listed = mounted == null || mounted.FindEquipmentItem(item.GetId()) != null;
            if (NeuroNetInventory.GetCategory(archetypeId) != InventoryCategory.Commodities && !good.MultiCount && listed)
            {
                int price = FloatToInt(market.GetPrice(good.GoodId) * UsedPriceFactor + 0.499999f);
                total += FloatToInt(item.Count * item.Status * price);
            }
            else
                total += item.Count * FloatToInt(market.GetPrice(good.GoodId));
        }
        return total;
    }

    internal static bool s_insufficientCargoSpaceIdInitialized;
    internal const float UsedPriceFactor = 0.3f;
    internal const float ShipResaleFactor = 0.8f;
    internal static uint s_insufficientCargoSpaceId;

    internal static uint InsufficientCargoSpaceVoiceLine()
    {
        if (!s_insufficientCargoSpaceIdInitialized)
        {
            s_insufficientCargoSpaceId = NicknameId.Create("insufficient_cargo_space");
            s_insufficientCargoSpaceIdInitialized = true;
        }
        return s_insufficientCargoSpaceId;
    }

    public class InventorySortEntry
    {
        public required EquipmentItem Item;
        public Archetype.Equipment? Archetype;
        public bool Mountable;
        public bool Named;
        public string Name = "";
    }

    internal static bool SortsBefore(InventorySortEntry left, InventorySortEntry right)
    {
        if (left.Named != right.Named)
            return right.Named;
        if (left.Named)
            return AsciiLowerCaseComparer.Instance.Compare(left.Name, right.Name) < 0;
        if (left.Mountable != right.Mountable)
            return left.Mountable;
        bool leftTemporary = left.Item.GetTemporary();
        bool rightTemporary = right.Item.GetTemporary();
        if (leftTemporary != rightTemporary)
            return leftTemporary;

        Archetype.ClassType leftClass = left.Archetype != null ? left.Archetype.GetClassType() : Archetype.ClassType.Root;
        Archetype.ClassType rightClass = right.Archetype != null ? right.Archetype.GetClassType() : Archetype.ClassType.Root;
        if (leftClass != rightClass)
            return leftClass < rightClass;
        return left.Item.GetArchetypeId().CompareTo(right.Item.GetArchetypeId()) < 0;
    }

    public ShipViewControl? ShipView;
    public ShipViewControl RequiredShipView => ShipView ?? throw new InvalidOperationException("The window has no ship view.");
    public WindowControl? InformationButton;
    public ArchetypeId ShipArchetypeId;
    public EquipmentItemList Equipment = new();
}
