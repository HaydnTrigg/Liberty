using System.Collections.Generic;

namespace Liberty.Game.Common;

public static class Loadout
{
    public class Map
    {
        public Map()
        {
        }

        public IdString Nickname = new();
        public EquipmentItemVector Equipment = new();
        public SubObjectIds.EquipmentIdMaker Maker = new();
    }

    public static Loadout.Map? Get(uint id)
    {
        return s_loadouts.GetValueOrDefault(id);
    }

    public static uint GetId(string? nickname)
    {
        return NicknameId.Create(nickname);
    }

    public static int Load(string file)
    {
        int count = s_loadouts.Count;

        IniFileReader ini = new IniFileReader();
        if (ini.Open(file))
        {
            while (ini.ReadHeader())
            {
                if (!ini.IsHeader("Loadout"))
                {
                    continue;
                }

                Map? loadout = null;
                while (ini.ReadValue())
                {
                    if (loadout == null && (ini.IsValue("equip") || ini.IsValue("cargo")))
                    {
                        GameLog.Warning($"{file}: [Loadout] {ini.GetValueName()} line before the nickname ignored");
                    }
                    else if (ini.IsValue("nickname"))
                    {
                        if (loadout == null)
                        {
                            uint id = new IdString(ini.GetValueString()).Id;
                            if (!s_loadouts.TryGetValue(id, out loadout))
                            {
                                loadout = new Map();
                                s_loadouts.Add(id, loadout);
                            }
                            else
                            {
                                loadout.Equipment.Equip.Clear();
                                loadout.Maker.Reset();
                            }
                            loadout.Nickname.Id = id;
                        }
                    }
                    else if (loadout != null && ini.IsValue("equip"))
                    {
                        loadout.Equipment.Equip.Add(new EquipmentItem());
                        ReadEquipLine(ini, loadout.Equipment.Equip[^1]);
                        loadout.Equipment.Equip[^1].SetId(loadout.Maker.CreateEquipmentId());
                    }
                    else if (loadout != null && ini.IsValue("cargo"))
                    {
                        EquipmentItem cargo = new EquipmentItem();
                        ReadCargoLine(ini, cargo);

                        bool combine = GoodList.IsCombinable(cargo.ArchetypeId) && cargo.IsInternal();
                        if (!loadout.Equipment.AddEquipmentItem(cargo, combine))
                        {
                            loadout.Equipment.Equip[^1].SetId(loadout.Maker.CreateEquipmentId());
                        }
                    }
                }
            }
        }
        else
        {
            GameLog.Error($"unable to open Loadout file {file}");
        }

        return s_loadouts.Count - count;
    }

    public static void Free()
    {
        s_loadouts.Clear();
    }

    public static void ReadEquipLine(IniFileReader ini, EquipmentItem item)
    {
        item.SetEquipped(true);
        item.SetCount(1);
        item.SetArchetypeId(ReadArchetype(ini));

        if (!ini.IsValueEmpty(1))
        {
            item.SetHardpoint(new CacheString(ini.GetValueString(1)));
        }
        else
        {
            item.MakeInternal();
        }

        if (!ini.IsValueEmpty(2))
        {
            item.SetStatus(ini.GetValueFloat(2));
        }
    }

    public static void ReadCargoLine(IniFileReader ini, EquipmentItem item)
    {
        item.SetEquipped(false);
        item.SetArchetypeId(ReadArchetype(ini));

        if (!ini.IsValueEmpty(1))
        {
            item.SetCount(ini.GetValueInt(1));
        }

        if (!ini.IsValueEmpty(2))
        {
            if (LeadingNumber.Real(ini.GetValueString(2)) != 0.0)
            {
                return;
            }
            item.SetHardpoint(new CacheString(ini.GetValueString(2)));
        }
        else
        {
            item.MakeInternal();
        }

        if (!ini.IsValueEmpty(3))
        {
            item.SetStatus(ini.GetValueFloat(3));
        }
        if (!ini.IsValueEmpty(4))
        {
            item.SetTemporary(ini.GetValueBool(4));
        }
    }

    internal static SortedDictionary<uint, Loadout.Map> s_loadouts = [];

    internal static ArchetypeId ReadArchetype(IniFileReader ini)
    {
        ArchetypeId id = new ArchetypeId((uint)LeadingNumber.WrappingInteger(ini.GetValueString(0)));
        if (id != ArchetypeId.None)
        {
            return id;
        }
        return Archetype.GetEquipmentId(new IdString(ini.GetValueString(0)));
    }

    public static SortedDictionary<uint, Loadout.Map> CensusLoadouts()
    {
        return Loadout.s_loadouts;
    }
}
