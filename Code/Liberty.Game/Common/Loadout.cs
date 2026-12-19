using System.Collections.Generic;
using Liberty.Files.Ini;

namespace Liberty.Game.Common;

public static class Loadout
{
    public class Map
    {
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

        IniReader ini = new IniReader();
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
                        Log.Warning($"{file}: [Loadout] {ini.Name} line before the nickname ignored");
                    }
                    else if (ini.IsValue("nickname"))
                    {
                        if (loadout == null)
                        {
                            uint id = new IdString(ini.Value).Id;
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
                        loadout.Equipment.Equip[^1].Id = loadout.Maker.CreateEquipmentId();
                    }
                    else if (loadout != null && ini.IsValue("cargo"))
                    {
                        EquipmentItem cargo = new EquipmentItem();
                        ReadCargoLine(ini, cargo);

                        bool combine = GoodList.IsCombinable(cargo.ArchetypeId) && cargo.IsInternal();
                        if (!loadout.Equipment.AddEquipmentItem(cargo, combine))
                        {
                            loadout.Equipment.Equip[^1].Id = loadout.Maker.CreateEquipmentId();
                        }
                    }
                }
            }
        }
        else
        {
            Log.Error($"unable to open Loadout file {file}");
        }

        return s_loadouts.Count - count;
    }

    public static void Free()
    {
        s_loadouts.Clear();
    }

    public static void ReadEquipLine(IniReader ini, EquipmentItem item)
    {
        item.Equipped = true;
        item.SetCount(1);
        item.ArchetypeId = ReadArchetype(ini);

        if (!ini.IsEmpty(1))
        {
            item.SetHardpoint(new CacheString(ini.GetString(1)));
        }
        else
        {
            item.MakeInternal();
        }

        if (!ini.IsEmpty(2))
        {
            item.Status = ini.GetFloat(2);
        }
    }

    public static void ReadCargoLine(IniReader ini, EquipmentItem item)
    {
        item.Equipped = false;
        item.ArchetypeId = ReadArchetype(ini);

        if (!ini.IsEmpty(1))
        {
            item.SetCount(ini.GetInt(1));
        }

        if (!ini.IsEmpty(2))
        {
            if (Numbers.ParseDouble(ini.GetString(2)) != 0.0)
            {
                return;
            }
            item.SetHardpoint(new CacheString(ini.GetString(2)));
        }
        else
        {
            item.MakeInternal();
        }

        if (!ini.IsEmpty(3))
        {
            item.Status = ini.GetFloat(3);
        }
        if (!ini.IsEmpty(4))
        {
            item.Temporary = ini.GetBool(4);
        }
    }

    internal static SortedDictionary<uint, Loadout.Map> s_loadouts = [];

    internal static ArchetypeId ReadArchetype(IniReader ini)
    {
        ArchetypeId id = new ArchetypeId((uint)Numbers.ParseInt(ini.GetString(0)));
        if (id != ArchetypeId.None)
        {
            return id;
        }
        return Archetype.GetEquipmentId(new IdString(ini.GetString(0)));
    }

    public static SortedDictionary<uint, Loadout.Map> CensusLoadouts()
    {
        return Loadout.s_loadouts;
    }
}
