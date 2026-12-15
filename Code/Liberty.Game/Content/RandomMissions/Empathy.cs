using System.Collections.Generic;
using System.Collections.Immutable;
using Liberty.Game.Common;

namespace Liberty.Game.Content.RandomMissions;

public static class Empathy
{
    public static void Load(string? file)
    {
        IniFileReader ini = new();
        if (!ContentData.OpenIni(file, ini))
        {
            return;
        }

        while (ini.ReadHeader())
        {
            if (!ini.IsHeader("RepChangeEffects"))
            {
                continue;
            }

            FactionEmpathy entry = new();
            ReputationGroupId group = ReputationGroupId.None;
            while (ini.ReadValue())
            {
                if (ini.IsValue("empathy_rate"))
                {
                    EmpathyRate rate = new();
                    Reputations.GetReputationGroup(ref rate.Group, ini.GetValueString(0));
                    rate.Rate = ini.GetValueFloat(1);
                    entry.Rates.Add(rate);
                }
                else if (ini.IsValue("group"))
                {
                    Reputations.GetReputationGroup(ref group, ini.GetValueString());
                }
                else if (ini.IsValue("event"))
                {
                    EmpathyEvent @event = default;
                    if (Archetype.FindName(s_empathyEvents.AsSpan(), ini.GetValueString(0), ref @event))
                    {
                        entry.Events[(int)@event] = ini.GetValueFloat(1);
                    }
                }
            }

            entry.Rates.SortAsVisualCpp((left, right) => left.HasLowerRateThan(right));
            ContentModule.Current._empathy.TryAdd(group, entry);
        }
    }

    public static void Clear()
    {
        ContentModule.Current._empathy.Clear();
    }

    public static void ApplyBribe(int reputation, float amount, ReputationGroupId group, bool empathy)
    {
        if (amount == 0.0f || group == ReputationGroupId.None)
        {
            return;
        }

        float current = 0.0f;
        Reputations.GetReputation(reputation, group, ref current);
        Reputations.SetReputation(reputation, group, ClampReputation(current + amount));

        if (!empathy)
        {
            return;
        }

        if (!ContentModule.Current._empathy.TryGetValue(group, out FactionEmpathy? entry))
        {
            return;
        }

        foreach (EmpathyRate rate in entry.Rates)
        {
            Reputations.GetReputation(reputation, rate.Group, ref current);
            Reputations.SetReputation(reputation, rate.Group, ClampReputation(amount * rate.Rate + current));
        }
    }

    public static void GetResentfulGroups(ReputationGroupId group, global::System.Span<ReputationGroupId> names, uint count)
    {
        if (!ContentModule.Current._empathy.TryGetValue(group, out FactionEmpathy? entry))
        {
            return;
        }

        int rate = 0;
        for (uint eventIndex = 0; eventIndex < count; eventIndex++)
        {
            if (rate == entry.Rates.Count || !(entry.Rates[rate].Rate < 0.0f))
            {
                names[(int)eventIndex] = ReputationGroupId.None;
            }
            else
            {
                names[(int)eventIndex] = entry.Rates[rate].Group;
                rate++;
            }
        }
    }

    public static float GetBribeReputation(int reputation, ReputationGroupId group, float target)
    {
        float current = 0.0f;
        Reputations.GetReputation(reputation, group, ref current);
        return target - current;
    }

    public static float GetForEvent(ReputationGroupId group, EmpathyEvent @event)
    {
        return ContentModule.Current._empathy.TryGetValue(group, out FactionEmpathy? entry) ? entry.Events[(int)@event] : 0.0f;
    }

    public static void Census(CensusWriter census)
    {
        SortedDictionary<ReputationGroupId, FactionEmpathy> empathy = ContentModule.Current._empathy;
        foreach ((ReputationGroupId group, FactionEmpathy entry) in empathy)
        {
            using CensusScope scope = new(census, $"empathy 0x{group:x8}");
            for (int eventIndex = 0; eventIndex < 4; eventIndex++)
            {
                string key = $"event[{eventIndex}]";
                census.Real(key, entry.Events[eventIndex]);
            }
            using CensusScope rates = new(census, "rate");
            census.Integer("count", (long)entry.Rates.Count);
            for (int rateIndex = 0; rateIndex < entry.Rates.Count; rateIndex++)
            {
                using CensusScope element = new(census, $"[{(uint)rateIndex}]");
                census.Hex("group", entry.Rates[rateIndex].Group.Value);
                census.Real("rate", entry.Rates[rateIndex].Rate);
            }
        }
        using CensusScope empathyScope = new(census, "empathy");
        census.Integer("count", (long)empathy.Count);
    }

    private static readonly ImmutableArray<Archetype.NameValue<EmpathyEvent>> s_empathyEvents =
    [
        new() { Name = "object_destruction", Value = EmpathyEvent.ObjectDestruction },
        new() { Name = "random_mission_success", Value = EmpathyEvent.Success },
        new() { Name = "random_mission_failure", Value = EmpathyEvent.Failure },
        new() { Name = "random_mission_abortion", Value = EmpathyEvent.Abortion },
    ];

    internal static float ClampReputation(float reputation)
    {
        const double High = 1.0 - 0.1;
        const double Low = -1.0 + 0.1;
        double value = High < reputation ? High : reputation;
        return (float)(value > Low ? value : Low);
    }
}
