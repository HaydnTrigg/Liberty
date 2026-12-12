using System.Collections.Immutable;

namespace Liberty.Game.Content.Encounters;

public static class EncounterTextParameter
{
    public const int OfferGroup = 1;
    public const int HostileGroup = 2;
    public const int BigSolar = 3;
    public const int OtherSolar = 4;
    public const int CriticalLoot = 5;
    public const int TargetFullName = 6;
    public const int RewardMoney = 7;
    public const int FactionReward = 8;
    public const int FactionHit = 9;
    public const int TimeToReturnToBattle = 10;
    public const int MissionDifficulty = 11;
    public const int OfferBase = 12;
    public const int TargetZone = 13;
    public const int TargetSystem = 14;

    public static readonly ImmutableArray<NamedValue> Names =
    [
        new NamedValue { Name = "FSTRING_PARAM_NONE", Value = 0 },
        new NamedValue { Name = "OFFER_GROUP", Value = EncounterTextParameter.OfferGroup },
        new NamedValue { Name = "HOSTILE_GROUP", Value = EncounterTextParameter.HostileGroup },
        new NamedValue { Name = "BIG_SOLAR", Value = EncounterTextParameter.BigSolar },
        new NamedValue { Name = "OTHER_SOLAR", Value = EncounterTextParameter.OtherSolar },
        new NamedValue { Name = "CRITICAL_LOOT", Value = EncounterTextParameter.CriticalLoot },
        new NamedValue { Name = "TARGET_FULL_NAME", Value = EncounterTextParameter.TargetFullName },
        new NamedValue { Name = "REWARD_MONEY", Value = EncounterTextParameter.RewardMoney },
        new NamedValue { Name = "FACTION_REWARD", Value = EncounterTextParameter.FactionReward },
        new NamedValue { Name = "FACTION_HIT", Value = EncounterTextParameter.FactionHit },
        new NamedValue { Name = "TIME_TO_RETURN_TO_BATTLE", Value = EncounterTextParameter.TimeToReturnToBattle },
        new NamedValue { Name = "MISSION_DIFFICULTY", Value = EncounterTextParameter.MissionDifficulty },
        new NamedValue { Name = "OFFER_BASE", Value = EncounterTextParameter.OfferBase },
        new NamedValue { Name = "TARGET_ZONE", Value = EncounterTextParameter.TargetZone },
        new NamedValue { Name = "TARGET_SYSTEM", Value = EncounterTextParameter.TargetSystem },
    ];
}
