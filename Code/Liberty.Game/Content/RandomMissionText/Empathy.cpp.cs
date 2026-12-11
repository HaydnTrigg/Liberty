
namespace Liberty.Game.Content;
using System.Collections.Generic;
using System.Collections.Immutable;
using static Liberty.Game.Content.Empathy_cpp;

public static partial class Globals
{
    public static void LoadEmpathy(string? file)
    {
        INI_Reader ini = new();
        if (!OpenDataIni(file, ini))
        {
            return;
        }

        while (ini.read_header())
        {
            if (!ini.is_header("RepChangeEffects"))
            {
                continue;
            }

            FactionEmpathy entry = new();
            uint group = unchecked((uint)-1);
            while (ini.read_value())
            {
                if (ini.is_value("empathy_rate"))
                {
                    EmpathyRate rate = new();
                    Pub.Reputation.GetReputationGroup(ref rate.group, ini.get_value_string(0));
                    rate.rate = ini.get_value_float(1);
                    entry.rates.Add(rate);
                }
                else if (ini.is_value("group"))
                {
                    Pub.Reputation.GetReputationGroup(ref group, ini.get_value_string());
                }
                else if (ini.is_value("event"))
                {
                    int @event = 0;
                    if (FindNamedValue(EMPATHY_EVENTS, 4, ini.get_value_string(0), ref @event))
                    {
                        entry.events[@event] = ini.get_value_float(1);
                    }
                }
            }

            entry.rates.SortAsVisualCpp((left, right) => left.CompareTo(right));
            ContentModule.Current.s_empathy.TryAdd(group, entry);
        }
    }

    public static void ClearEmpathy()
    {
        ContentModule.Current.s_empathy.Clear();
    }

    public static void ApplyBribe(int rep, float amount, uint group, bool empathy)
    {
        if (amount == 0.0f || group == unchecked((uint)-1))
        {
            return;
        }

        float current = 0.0f;
        Pub.Reputation.GetReputation(rep, group, ref current);
        Pub.Reputation.SetReputation(rep, group, ClampReputation(current + amount));

        if (!empathy)
        {
            return;
        }

        if (!ContentModule.Current.s_empathy.TryGetValue(group, out FactionEmpathy? entry))
        {
            return;
        }

        foreach (EmpathyRate rate in entry.rates)
        {
            Pub.Reputation.GetReputation(rep, rate.group, ref current);
            Pub.Reputation.SetReputation(rep, rate.group, ClampReputation(amount * rate.rate + current));
        }
    }

    public static void GetFactionNames(uint group, global::System.Span<uint> names, uint count)
    {
        if (!ContentModule.Current.s_empathy.TryGetValue(group, out FactionEmpathy? entry))
        {
            return;
        }

        int rate = 0;
        for (uint i = 0; i < count; i++)
        {
            if (rate == entry.rates.Count || !(entry.rates[rate].rate < 0.0f))
            {
                names[(int)i] = unchecked((uint)-1);
            }
            else
            {
                names[(int)i] = entry.rates[rate].group;
                rate++;
            }
        }
    }

    public static float GetBribeReputation(int rep, uint group, float target)
    {
        float current = 0.0f;
        Pub.Reputation.GetReputation(rep, group, ref current);
        return target - current;
    }

    public static float GetEmpathyEvent(uint group, int @event)
    {
        return ContentModule.Current.s_empathy.TryGetValue(group, out FactionEmpathy? entry) ? entry.events[@event] : 0.0f;
    }

    public static void CensusEmpathy(CensusWriter census)
    {
        SortedDictionary<uint, FactionEmpathy> empathy = ContentModule.Current.s_empathy;
        foreach ((uint group, FactionEmpathy entry) in empathy)
        {
            using CensusScope scope = new(census, $"empathy 0x{group:x8}");
            for (int i = 0; i < 4; i++)
            {
                string key = $"event[{i}]";
                census.real(key, entry.events[i]);
            }
            using CensusScope rates = new(census, "rate");
            census.integer("count", (long)entry.rates.Count);
            for (int i = 0; i < entry.rates.Count; i++)
            {
                using CensusScope element = new(census, $"[{(uint)i}]");
                census.hex("group", entry.rates[i].group);
                census.real("rate", entry.rates[i].rate);
            }
        }
        using CensusScope scope2 = new(census, "empathy");
        census.integer("count", (long)empathy.Count);
    }
}

internal static partial class Empathy_cpp
{
    public partial class EmpathyRate
    {
        public bool CompareTo(EmpathyRate other)
        {
            return rate < other.rate;
        }

        public uint group;
        public float rate;
    }

    public partial class FactionEmpathy
    {
        public FactionEmpathy()
        {
        }

        public List<EmpathyRate> rates = new();
        public float[] events = new float[4];
    }

    internal static readonly ImmutableArray<NamedValue> EMPATHY_EVENTS =
    [
        new() { name = "object_destruction", value = EMPATHY_OBJECT_DESTRUCTION },
        new() { name = "random_mission_success", value = EMPATHY_SUCCESS },
        new() { name = "random_mission_failure", value = EMPATHY_FAILURE },
        new() { name = "random_mission_abortion", value = EMPATHY_ABORTION },
    ];

    internal static float ClampReputation(float reputation)
    {
        const double high = 1.0 - 0.1;
        const double low = -1.0 + 0.1;
        double value = high < reputation ? high : reputation;
        return (float)(value > low ? value : low);
    }
}

public sealed partial class ContentModule
{
    internal readonly SortedDictionary<uint, FactionEmpathy> s_empathy = new();
}
