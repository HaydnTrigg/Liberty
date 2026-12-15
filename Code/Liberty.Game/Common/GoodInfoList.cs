using System;
using System.Collections.Generic;

namespace Liberty.Game.Common;

public class GoodInfoList
{
    public List<GoodInfo> Goods = [];
    public SortedDictionary<GoodId, GoodInfo> ById = [];
    public SortedDictionary<ArchetypeId, GoodInfo> ByArchetype = [];

    public GoodInfoList()
    {
    }

    public void Destroy()
    {
        foreach (GoodInfo? good in Goods)
        {
            good.Delete();
        }
        Goods.Clear();
        ById.Clear();
        ByArchetype.Clear();
    }

    private void ReadGoodBlock(IniFileReader ini, GoodInfo good)
    {
        ArchetypeId equipment = ArchetypeId.None;

        while (ini.ReadValue())
        {
            if (ini.IsValue("nickname"))
            {
                GoodId id = GoodId.FromNickname(ini.GetValueString());
                if (FindById(id) != null)
                {
                    return;
                }
                good.GoodId = id;
            }
            else if (ini.IsValue("equipment"))
            {
                equipment = Archetype.GetEquipmentId(new IdString(ini.GetValueString()));
            }
            else if (ini.IsValue("free_ammo"))
            {
                good.FreeAmmoArchetype = Archetype.GetEquipmentId(new IdString(ini.GetValueString(0)));
                good.FreeAmmoCount = ini.GetValueInt(1);
            }
            else if (ini.IsValue("ids_name") || ini.IsValue("name"))
            {
                good.IdsName = (StringId)ini.GetValueInt(0);
            }
            else if (ini.IsValue("ids_info") || ini.IsValue("info_desc"))
            {
                good.IdsInfo = (StringId)ini.GetValueInt(0);
            }
            else if (ini.IsValue("category"))
            {
                string? value = ini.GetValueString();
                bool found = false;
                foreach (GoodCategory category in s_goodCategories)
                {
                    if (string.Equals(value, category.Name, StringComparison.OrdinalIgnoreCase))
                    {
                        good.Type = category.Value;
                        found = true;
                        break;
                    }
                }
                if (!found)
                {
                    GameLog.Error($"unknown value: category = {ini.GetValueString()}");
                }
            }
            else if (ini.IsValue("ship"))
            {
                good.ShipArchetypeId = Archetype.GetShipId(new IdString(ini.GetValueString()));
            }
            else if (ini.IsValue("price"))
            {
                good.Price = (float)ini.GetValueInt(0);
                if (good.GoodBuyPrice == 0.0f)
                {
                    good.GoodBuyPrice = good.Price * 0.95f;
                }
                if (good.BadBuyPrice == 0.0f)
                {
                    good.BadBuyPrice = good.Price * 1.05f;
                }
                if (good.GoodSellPrice == 0.0f)
                {
                    good.GoodSellPrice = good.Price * 1.05f;
                }
                if (good.BadSellPrice == 0.0f)
                {
                    good.BadSellPrice = good.Price * 0.95f;
                }
            }
            else if (ini.IsValue("good_buy_price"))
            {
                good.GoodBuyPrice = ini.GetValueFloat(0) * good.Price;
            }
            else if (ini.IsValue("bad_buy_price"))
            {
                good.BadBuyPrice = ini.GetValueFloat(0) * good.Price;
            }
            else if (ini.IsValue("good_sell_price"))
            {
                good.GoodSellPrice = ini.GetValueFloat(0) * good.Price;
            }
            else if (ini.IsValue("bad_sell_price"))
            {
                good.BadSellPrice = ini.GetValueFloat(0) * good.Price;
            }
            else if (ini.IsValue("shop_archetype"))
            {
                good.ShopArchetype = new UniqueCacheString(ini.GetValueString());
            }
            else if (ini.IsValue("material_library"))
            {
                good.MaterialLibrary = new UniqueCacheString(ini.GetValueString());
            }
            else if (ini.IsValue("item_icon"))
            {
                good.ItemIcon = new UniqueCacheString(ini.GetValueString());
            }
            else if (ini.IsValue("HP_child"))
            {
                good.ChildHardpoint = new CacheString(ini.GetValueString());
            }
            else if (ini.IsValue("attachment_archetype"))
            {
                good.AttachmentArchetype = new UniqueCacheString(ini.GetValueString());
            }
            else if (ini.IsValue("hull"))
            {
                GoodInfo? hull = GoodList.FindByNickname(ini.GetValueString());
                if (hull != null)
                {
                    good.HullGoodId = hull.GoodId;
                }
                else
                {
                    GameLog.Warning($"unknown hull = {ini.GetValueString()}");
                }
            }
            else if (ini.IsValue("addon"))
            {
                IdString archetype = new IdString(ini.GetValueString(0));
                CacheString hardpoint = new CacheString(ini.GetValueString(1));
                int count = ini.GetValueInt(2);
                if (count <= 0)
                {
                    count = 1;
                }

                string slot = "";
                if (!ini.IsValueEmpty(3))
                {
                    slot = ini.GetValueString(3);
                }

                EquipmentItem addon;
                if (string.Equals(slot, "mid", StringComparison.OrdinalIgnoreCase))
                {
                    addon = new EquipmentItem();
                    good.AddonsMid.Add(addon);
                }
                else if (string.Equals(slot, "high", StringComparison.OrdinalIgnoreCase))
                {
                    addon = new EquipmentItem();
                    good.AddonsHigh.Add(addon);
                }
                else
                {
                    good.Loadout.Equip.Add(new EquipmentItem());
                    addon = good.Loadout.Equip[^1];
                }

                addon.SetArchetypeId(Archetype.GetEquipmentId(archetype));
                addon.SetCount(count);
                addon.SetStatus(1.0f);
                addon.SetEquipped(true);
                if (string.Equals(hardpoint.Value, "internal", StringComparison.OrdinalIgnoreCase))
                {
                    addon.MakeInternal();
                }
                else
                {
                    addon.SetHardpoint(hardpoint);
                }
            }
            else if (ini.IsValue("combinable"))
            {
                good.MultiCount = ini.GetValueBool(0);
            }
            else
            {
                ((ICommReferrable)good).ReadCommIniData(ini);
            }
        }

        if (good.Type == GoodType.Commodity || good.Type == GoodType.Equipment)
        {
            good.ArchetypeId = equipment;

            Archetype.Equipment? archetype = Archetype.GetEquipment(equipment);
            if (archetype == null)
            {
                GameLog.Warning($"Good ({good.GoodId}) has no known equipment archetype");
            }
            else
            {
                if (good.IdsName == StringId.None)
                {
                    good.IdsName = archetype.IdsName;
                }
                if (good.IdsInfo == StringId.None)
                {
                    good.IdsInfo = archetype.IdsInfo;
                }
                if (archetype.IsAttached())
                {
                    if (good.AttachmentArchetype.Value.Length == 0 && archetype.ArchetypeFile.Value.Length != 0)
                    {
                        good.AttachmentArchetype.Value = archetype.ArchetypeFile.Value;
                    }

                    Archetype.AttachedEquipment attached = (Archetype.AttachedEquipment)archetype;
                    if (good.ChildHardpoint.Value.Length == 0 && attached.ChildHardpoint.Value.Length != 0)
                    {
                        good.ChildHardpoint = attached.ChildHardpoint;
                    }
                }
            }
        }
        else
        {
            good.ArchetypeId = ArchetypeId.None;
        }

        if (good.ShopArchetype.Value.Length == 0 && good.AttachmentArchetype.Value.Length != 0)
        {
            good.ShopArchetype = good.AttachmentArchetype;
        }
    }

    public void Load(string? file)
    {
        string path = "";
        GamePaths.GetFileSystemPath(ref path, file, global::Liberty.Files.FileSystems.DataFolder.Files);

        IniFileReader ini = new IniFileReader();
        if (ini.Open(path))
        {
            while (ini.ReadHeader())
            {
                if (ini.IsHeader("Good"))
                {
                    GoodInfo good = new GoodInfo();
                    ReadGoodBlock(ini, good);
                    if (good.GoodId == GoodId.None)
                    {
                        good.Delete();
                        continue;
                    }
                    Goods.Add(good);

                    GoodId id = good.GoodId;
                    ArchetypeId equipment = good.ArchetypeId;
                    if (id != GoodId.None && equipment != ArchetypeId.None && id.Value != equipment.Value)
                    {
                        IdString nickname = new IdString();
                        nickname.Id = id.Value;
                        GameLog.Warning($"Good ({nickname.GetString()}) nickname different from equipment");
                    }
                    ById[id] = good;
                    ByArchetype[equipment] = good;
                }
                else if (ini.IsHeader("GoodType"))
                {
                    GameLog.Warning($"[GoodType] is obsolete in ini file {file}");
                }
            }
            ini.Close();
        }
        else
        {
            GameLog.Error($"Cannot open goods file {path}");
        }
    }

    public GoodInfo? FindById(GoodId id)
    {
        return ById.GetValueOrDefault(id);
    }

    public GoodInfo? FindByArchetype(ArchetypeId id)
    {
        return ByArchetype.GetValueOrDefault(id);
    }

    public GoodInfo? FindByName(string? name)
    {
        return FindById(GoodId.FromNickname(name));
    }

    public GoodInfo? FindByShipArchetype(ArchetypeId shipArchetypeId)
    {
        foreach (GoodInfo? good in Goods)
        {
            if (good.ShipArchetypeId == shipArchetypeId)
            {
                return good;
            }
        }
        return null;
    }

    internal class GoodCategory
    {
        public string? Name;
        public GoodType Value;
    }

    internal static readonly GoodInfoList.GoodCategory[] s_goodCategories =
    [
        new GoodInfoList.GoodCategory { Name = "Commodity", Value = GoodType.Commodity },
        new GoodInfoList.GoodCategory { Name = "Equipment", Value = GoodType.Equipment },
        new GoodInfoList.GoodCategory { Name = "ShipHull", Value = GoodType.ShipHull },
        new GoodInfoList.GoodCategory { Name = "Ship", Value = GoodType.Ship },
    ];
}
