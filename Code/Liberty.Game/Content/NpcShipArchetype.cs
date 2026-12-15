using System;
using System.Collections.Generic;
using System.Globalization;

namespace Liberty.Game.Content;

public class NpcShipArchetype
{
    public NpcShipArchetype()
    {
        ShipArchetype = ArchetypeId.None;
        Loadout = 0;
        StateGraph = -1;
        Level = 0;
    }

    public IdString Nickname = new();

    public ArchetypeId ShipArchetype;

    public uint Loadout;

    public IdString Pilot = new();

    public int StateGraph;

    public VectorSet<uint> NpcClass = new();

    public int Level;

    public int GetLevel()
    {
        return Level;
    }

    public static NpcShipArchetype? Find(uint nickname, SortedDictionary<uint, NpcShipArchetype> archetypes)
    {
        return archetypes.GetValueOrDefault(nickname);
    }

    public static NpcShipArchetype Require(uint nickname, SortedDictionary<uint, NpcShipArchetype> archetypes) =>
        Find(nickname, archetypes) ?? throw new InvalidOperationException($"There is no NPC ship archetype {nickname}.");

    public static NpcShipArchetype? FindByShip(ArchetypeId shipArchetype, SortedDictionary<uint, NpcShipArchetype> archetypes)
    {
        foreach (NpcShipArchetype archetype in archetypes.Values)
        {
            if (archetype.ShipArchetype == shipArchetype)
            {
                return archetype;
            }
        }
        return null;
    }

    public static void LoadAll(IniFileReader ini, SortedDictionary<uint, NpcShipArchetype> archetypes)
    {
        while (ini.ReadHeader())
        {
            if (!ini.IsHeader("NPCShipArch"))
            {
                continue;
            }

            NpcShipArchetype archetype = new();
            IdString nickname = new();
            while (ini.ReadValue())
            {
                if (ini.IsValue("nickname"))
                {
                    nickname = new IdString(ini.GetValueString(0));
                    archetype.Nickname = nickname;
                }
                else if (ini.IsValue("ship_archetype"))
                {
                    GameApi.GetShipId(ref archetype.ShipArchetype, ini.GetValueString(0));
                }
                else if (ini.IsValue("pilot"))
                {
                    archetype.Pilot = new IdString(ini.GetValueString(0));
                }
                else if (ini.IsValue("loadout"))
                {
                    GameApi.GetLoadoutId(ref archetype.Loadout, ini.GetValueString(0));
                }
                else if (ini.IsValue("state_graph"))
                {
                    archetype.StateGraph = StateGraphs.GetStateGraph(ini.GetValueString(0),
                        StateGraphs.GraphType.Leader);
                }
                else if (ini.IsValue("npc_class"))
                {
                    for (uint valueIndex = 0; !ini.IsValueEmpty(valueIndex); valueIndex++)
                    {
                        archetype.NpcClass.AddUnique(NicknameId.Create(ini.GetValueString(valueIndex)));
                    }
                }
                else if (ini.IsValue("level"))
                {
                    archetype.Level = ParseLevel(ini.GetValueString(0));
                }
            }
            archetypes.TryAdd(nickname.GetId(), archetype);
        }
    }

    private static int ParseLevel(string level)
    {
        int start = 0;
        while (start < level.Length && !char.IsAsciiDigit(level[start]))
        {
            start++;
        }
        int end = start;
        while (end < level.Length && char.IsAsciiDigit(level[end]))
        {
            end++;
        }
        return end == start ? 0 :
            int.TryParse(level.AsSpan(start, end - start), NumberStyles.None, CultureInfo.InvariantCulture, out int digits) ? digits : int.MaxValue;
    }

    public static void ClearAll()
    {
        ContentModule.Current._npcShipArchetypes.Clear();
    }
}
