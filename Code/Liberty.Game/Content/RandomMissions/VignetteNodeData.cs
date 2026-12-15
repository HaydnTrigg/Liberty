using System;
using System.Collections.Generic;
using Liberty.Game.Content.Encounters;

namespace Liberty.Game.Content.RandomMissions;

public class VignetteNodeData
{
    public VignetteNodeData()
    {
        Weight = 0.0f;
        ZoneTypes = VignetteZoneTypes.All;
    }

    public float Weight;

    public List<VignetteOfferText> OfferTexts = new();

    public VignetteObjectiveTexts ObjectiveTexts = new();

    public EncounterText FailureText = new();

    public EncounterText RewardText = new();

    public VignetteRange Difficulty = new();

    public VectorSet<ReputationGroupId> OfferGroups = new();

    public VectorSet<ReputationGroupId> HostileGroups = new();

    public List<VignetteCommLine> CommSequence = new();

    public VignetteZoneTypes ZoneTypes;

    public void ReadValue(IniFileReader ini)
    {
        if (ini.IsValue("weight"))
        {
            Weight = ini.GetValueFloat(0);
        }
        else if (ini.IsValue("offer_text"))
        {
            VignetteOfferText text = new();
            OfferTexts.Add(text);
            text.Read(ini);
        }
        else if (ini.IsValue("objective_text"))
        {
            ObjectiveTexts.Read(ini, 0);
        }
        else if (ini.IsValue("failure_text"))
        {
            FailureText.Read(ini, 0);
        }
        else if (ini.IsValue("reward_text"))
        {
            RewardText.Read(ini, 0);
        }
        else if (ini.IsValue("difficulty"))
        {
            Difficulty.Read(ini);
        }
        else if (ini.IsValue("offer_group"))
        {
            VignetteNode.ReadVignetteGroups(ini, OfferGroups);
        }
        else if (ini.IsValue("hostile_group"))
        {
            VignetteNode.ReadVignetteGroups(ini, HostileGroups);
        }
        else if (ini.IsValue("comm_sequence"))
        {
            VignetteCommLine line = new();
            CommSequence.Add(line);
            line.Read(ini);
        }
        else if (ini.IsValue("allowable_zone_types"))
        {
            ZoneTypes = VignetteZoneTypes.None;
            for (uint valueIndex = 0; !ini.IsValueEmpty(valueIndex); valueIndex++)
            {
                string? type = ini.GetValueString(valueIndex);
                if (string.Equals(type, "open", StringComparison.OrdinalIgnoreCase))
                {
                    ZoneTypes |= VignetteZoneTypes.Open;
                }
                else if (string.Equals(type, "field", StringComparison.OrdinalIgnoreCase))
                {
                    ZoneTypes |= VignetteZoneTypes.Field;
                }
                else if (string.Equals(type, "exclusion", StringComparison.OrdinalIgnoreCase))
                {
                    ZoneTypes |= VignetteZoneTypes.Exclusion;
                }
            }
        }
        else
        {
            return;
        }
    }
}
