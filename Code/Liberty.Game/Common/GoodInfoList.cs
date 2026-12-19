using System;
using System.Collections.Generic;
using Liberty.Files;

namespace Liberty.Game.Common;

public class GoodInfoList
{
    public List<GoodInfo> Goods = [];
    public SortedDictionary<GoodId, GoodInfo> ById = [];
    public SortedDictionary<ArchetypeId, GoodInfo> ByArchetype = [];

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

    private static readonly IniFields<GoodInfo> s_goodFields = new()
    {
        ["free_ammo"] = (good, ini) =>
        {
            good.FreeAmmoArchetype = Archetype.GetEquipmentId(new IdString(ini.GetValueString(0)));
            good.FreeAmmoCount = ini.GetValueInt(1);
        },
        ["ids_name"] = (good, ini) => good.IdsName = (StringId)ini.GetValueInt(0),
        ["name"] = (good, ini) => good.IdsName = (StringId)ini.GetValueInt(0),
        ["ids_info"] = (good, ini) => good.IdsInfo = (StringId)ini.GetValueInt(0),
        ["info_desc"] = (good, ini) => good.IdsInfo = (StringId)ini.GetValueInt(0),
        ["ship"] = (good, ini) => good.ShipArchetypeId = Archetype.GetShipId(new IdString(ini.GetValueString())),
        ["price"] = (good, ini) =>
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
        },
        ["good_buy_price"] = (good, ini) => good.GoodBuyPrice = ini.GetValueFloat(0) * good.Price,
        ["bad_buy_price"] = (good, ini) => good.BadBuyPrice = ini.GetValueFloat(0) * good.Price,
        ["good_sell_price"] = (good, ini) => good.GoodSellPrice = ini.GetValueFloat(0) * good.Price,
        ["bad_sell_price"] = (good, ini) => good.BadSellPrice = ini.GetValueFloat(0) * good.Price,
        ["shop_archetype"] = (good, ini) => good.ShopArchetype = new UniqueCacheString(ini.GetValueString()),
        ["material_library"] = (good, ini) => good.MaterialLibrary = new UniqueCacheString(ini.GetValueString()),
        ["item_icon"] = (good, ini) => good.ItemIcon = new UniqueCacheString(ini.GetValueString()),
        ["HP_child"] = (good, ini) => good.ChildHardpoint = new CacheString(ini.GetValueString()),
        ["attachment_archetype"] = (good, ini) => good.AttachmentArchetype = new UniqueCacheString(ini.GetValueString()),
        ["hull"] = (good, ini) =>
        {
            GoodInfo? hull = GoodList.FindByNickname(ini.GetValueString());
            if (hull != null)
            {
                good.HullGoodId = hull.GoodId;
            }
            else
            {
                Log.Warning($"unknown hull = {ini.GetValueString()}");
            }
        },
        ["addon"] = (good, ini) =>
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

            addon.ArchetypeId = Archetype.GetEquipmentId(archetype);
            addon.SetCount(count);
            addon.Status = 1.0f;
            addon.Equipped = true;
            if (string.Equals(hardpoint.Value, "internal", StringComparison.OrdinalIgnoreCase))
            {
                addon.MakeInternal();
            }
            else
            {
                addon.SetHardpoint(hardpoint);
            }
        },
        ["combinable"] = (good, ini) => good.MultiCount = ini.GetValueBool(0),
    };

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
                    Log.Error($"unknown value: category = {ini.GetValueString()}");
                }
            }
            else if (!s_goodFields.Read(ini, good))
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
                Log.Warning($"Good ({good.GoodId}) has no known equipment archetype");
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
        string path = DataFolder.Path(file);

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
                        Log.Warning($"Good ({nickname.GetString()}) nickname different from equipment");
                    }
                    ById[id] = good;
                    ByArchetype[equipment] = good;
                }
                else if (ini.IsHeader("GoodType"))
                {
                    Log.Warning($"[GoodType] is obsolete in ini file {file}");
                }
            }
            ini.Close();
        }
        else
        {
            Log.Error($"Cannot open goods file {path}");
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
