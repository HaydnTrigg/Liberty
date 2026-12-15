using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Liberty.Game.Content.Encounters;

namespace Liberty.Game.Content.RandomMissions;

public class VignetteNode
{
    public VignetteNode()
    {
        Id = unchecked((uint)-1);
        Implemented = true;
    }

    public float GetFirstChance()
    {
        return 1.0f / Children.Count;
    }

    public bool Fits(VignetteParameters parameters)
    {
        return Data.OfferGroups.Contains(parameters.OfferGroup) && Data.HostileGroups.Contains(parameters.EnemyGroup) &&
            Ranges.Contains(parameters.Difficulty);
    }

    public IdString Nickname = new();

    public uint Id;

    public List<uint> Parents = new();

    public List<uint> Children = new();

    public bool Implemented;

    public VignetteRangeList Ranges = new();

    public VignetteNodeData Data = new();

    public bool ReadValue(IniFileReader ini)
    {
        if (ini.IsValue("node_id"))
        {
            Id = (uint)ini.GetValueInt(0);
        }
        else if (ini.IsValue("child_node"))
        {
            Children.Add((uint)ini.GetValueInt(0));
        }
        else if (ini.IsValue("implemented"))
        {
            Implemented = ini.GetValueBool(0);
        }
        else if (ini.IsValue("nickname") || ini.IsValue("documentation"))
        {
            Nickname = ini.GetValueString();
        }
        else
        {
            return false;
        }
        return true;
    }

    public void Read(IniFileReader ini)
    {
        while (ini.ReadValue())
        {
            if (!ReadValue(ini))
            {
                Data.ReadValue(ini);
            }
        }

        if (Data.Weight == 0.0f)
        {
            Data.Weight = 1.0f;
        }
    }

    internal static VectorSet<ReputationGroupId> GetAllReputationGroups()
    {
        ContentModule module = ContentModule.Current;
        if (!module._allReputationGroupsEnumerated)
        {
            Reputations.EnumerateGroups(module._allReputationGroups);
            module._allReputationGroupsEnumerated = true;
        }
        return module._allReputationGroups.Groups;
    }

    internal static void ReadVignetteGroups(IniFileReader ini, VectorSet<ReputationGroupId> groups)
    {
        if (string.Equals(ini.GetValueString(0), "all", StringComparison.OrdinalIgnoreCase))
        {
            groups.Clear();
            groups.AddRange(GetAllReputationGroups());
            return;
        }

        for (uint valueIndex = 0; !ini.IsValueEmpty(valueIndex); valueIndex++)
        {
            ReputationGroupId group = default;
            Reputations.GetReputationGroup(ref group, ini.GetValueString(valueIndex));
            groups.AddUnique(group);
        }
    }

    internal static readonly ImmutableArray<Archetype.NameValue<EncounterObjectiveKind>> s_objectiveNames =
    [
        new() { Name = "guide_to_main_battle", Value = EncounterObjectiveKind.GuideToMainBattle },
        new() { Name = "guide_to_pre_battle", Value = EncounterObjectiveKind.GuideToPreBattle },
        new() { Name = "guide_to_main_from_pre", Value = EncounterObjectiveKind.GuideToMainFromPre },
        new() { Name = "kill_big_solar", Value = EncounterObjectiveKind.KillBigSolar },
        new() { Name = "kill_other_solars", Value = EncounterObjectiveKind.KillOtherSolars },
        new() { Name = "pb_kill_ships", Value = EncounterObjectiveKind.PreBattleKillShips },
        new() { Name = "pb_kill_big_ships", Value = EncounterObjectiveKind.PreBattleKillBigShips },
        new() { Name = "pb_dont_kill_ships", Value = EncounterObjectiveKind.PreBattleDontKillShips },
        new() { Name = "mb_kill_ships", Value = EncounterObjectiveKind.MainBattleKillShips },
        new() { Name = "mb_kill_big_ships", Value = EncounterObjectiveKind.MainBattleKillBigShips },
        new() { Name = "mb_dont_kill_ships", Value = EncounterObjectiveKind.MainBattleDontKillShips },
        new() { Name = "return_to_battle", Value = EncounterObjectiveKind.ReturnToBattle },
        new() { Name = "destroy_loot", Value = EncounterObjectiveKind.DestroyLoot },
        new() { Name = "tractor_loot", Value = EncounterObjectiveKind.TractorLoot },
        new() { Name = "return_loot", Value = EncounterObjectiveKind.ReturnLoot },
        new() { Name = "jettison_loot", Value = EncounterObjectiveKind.JettisonLoot },
    ];
}
