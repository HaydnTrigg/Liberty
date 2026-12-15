using System.Collections.Immutable;
using Liberty.Game.Common;

namespace Liberty.Game.Content.Encounters;

internal static class EncounterTextParameterNames
{
    internal static readonly ImmutableArray<Archetype.NameValue<EncounterTextParameter>> s_all =
    [
        new() { Name = "FSTRING_PARAM_NONE", Value = EncounterTextParameter.None },
        new() { Name = "OFFER_GROUP", Value = EncounterTextParameter.OfferGroup },
        new() { Name = "HOSTILE_GROUP", Value = EncounterTextParameter.HostileGroup },
        new() { Name = "BIG_SOLAR", Value = EncounterTextParameter.BigSolar },
        new() { Name = "OTHER_SOLAR", Value = EncounterTextParameter.OtherSolar },
        new() { Name = "CRITICAL_LOOT", Value = EncounterTextParameter.CriticalLoot },
        new() { Name = "TARGET_FULL_NAME", Value = EncounterTextParameter.TargetFullName },
        new() { Name = "REWARD_MONEY", Value = EncounterTextParameter.RewardMoney },
        new() { Name = "FACTION_REWARD", Value = EncounterTextParameter.FactionReward },
        new() { Name = "FACTION_HIT", Value = EncounterTextParameter.FactionHit },
        new() { Name = "TIME_TO_RETURN_TO_BATTLE", Value = EncounterTextParameter.TimeToReturnToBattle },
        new() { Name = "MISSION_DIFFICULTY", Value = EncounterTextParameter.MissionDifficulty },
        new() { Name = "OFFER_BASE", Value = EncounterTextParameter.OfferBase },
        new() { Name = "TARGET_ZONE", Value = EncounterTextParameter.TargetZone },
        new() { Name = "TARGET_SYSTEM", Value = EncounterTextParameter.TargetSystem },
    ];
}
