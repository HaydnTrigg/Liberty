using System;
using System.Collections.Generic;
using System.Linq;

namespace Liberty.Game.Content;

public static class ShipClasses
{
    public static readonly uint Fighters = NicknameId.Create("fighters");
    public static readonly uint LargeShips = NicknameId.Create("large_ships");
    public static readonly uint Fighter = NicknameId.Create("fighter");
    public static readonly uint Freighter = NicknameId.Create("freighter");
    public static readonly uint ClassFighter = NicknameId.Create("class_fighter");
    public static readonly uint CanUseBerths = NicknameId.Create("can_use_berths");
    public static readonly uint CanUseSmallMoors = NicknameId.Create("can_use_small_moors");
    public static readonly uint CanUseMediumMoors = NicknameId.Create("can_use_medium_moors");
    public static readonly uint CanUseLargeMoors = NicknameId.Create("can_use_large_moors");

    public static void Clear()
    {
        ContentModule.Current._shipClasses.Clear();
    }

    public static VectorSet<uint>? Find(uint shipClass)
    {
        return ContentModule.Current._shipClasses.GetValueOrDefault(shipClass);
    }

    public static void Pick(ref IdString shipClass, List<uint> archetypes)
    {
        foreach ((uint id, VectorSet<uint> members) in ContentModule.Current._shipClasses)
        {
            if (members.SequenceEqual(archetypes))
            {
                shipClass.Id = id;
                return;
            }
        }
    }

    public static void Load(IniFileReader ini)
    {
        while (ini.ReadHeader())
        {
            if (!ini.IsHeader("ShipClass"))
            {
                continue;
            }

            VectorSet<uint> members = new();
            IdString nickname = new();
            while (ini.ReadValue())
            {
                if (ini.IsValue("nickname"))
                {
                    nickname.Id = NicknameId.Create(ini.GetValueString());
                }
                else if (ini.IsValue("member"))
                {
                    uint member = NicknameId.Create(ini.GetValueString());
                    VectorSet<uint>? memberClass = Find(member);
                    if (memberClass != null)
                    {
                        members.AddUnique(memberClass);
                    }
                    else
                    {
                        members.AddUnique(member);
                    }
                }
            }
            ContentModule.Current._shipClasses.TryAdd(nickname.Id, members);
        }
    }

    public static void LoadProperties(IniFileReader ini)
    {
        if (ContentModule.Current._shipPropertiesRead)
        {
            return;
        }

        while (ini.ReadHeader())
        {
            if (!ini.IsHeader("Ship"))
            {
                continue;
            }

            VectorSet<uint> classes = new();
            ArchetypeId archetype = ArchetypeId.None;
            while (ini.ReadValue())
            {
                if (ini.IsValue("nickname"))
                {
                    GameApi.GetShipId(ref archetype, ini.GetValueString());
                }
                else if (ini.IsValue("mission_property"))
                {
                    string property = ini.GetValueString();
                    if (string.Equals(property, "can_use_berths", StringComparison.OrdinalIgnoreCase))
                    {
                        classes.AddUnique(ShipClasses.CanUseBerths);
                    }
                    else if (string.Equals(property, "can_use_med_moors", StringComparison.OrdinalIgnoreCase))
                    {
                        classes.AddUnique(ShipClasses.CanUseMediumMoors);
                    }
                    else if (string.Equals(property, "can_use_large_moors", StringComparison.OrdinalIgnoreCase))
                    {
                        classes.AddUnique(ShipClasses.CanUseLargeMoors);
                    }
                }
            }
            ContentModule.Current._shipProperties.TryAdd(archetype, classes);
        }

        ContentModule.Current._shipPropertiesRead = true;
    }

    public static bool Get(ArchetypeId shipArchetype, VectorSet<uint> classes)
    {
        if (!ContentModule.Current._shipProperties.TryGetValue(shipArchetype, out List<uint>? properties))
        {
            return false;
        }
        classes.AddUnique(properties);
        return true;
    }

    public static SortedDictionary<uint, VectorSet<uint>> Census()
    {
        return ContentModule.Current._shipClasses;
    }

    public static SortedDictionary<ArchetypeId, List<uint>> CensusProperties()
    {
        return ContentModule.Current._shipProperties;
    }
}
