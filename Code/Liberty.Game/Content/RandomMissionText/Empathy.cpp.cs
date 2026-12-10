
namespace Liberty.Game.Content;
using static Liberty.Game.Content.Empathy_cpp;

public static partial class Globals
{
    public static void LoadEmpathy(string? file)
    {
        using INI_Reader ini = new();
        if (!OpenDataIni(file, ini))
        {
            return;
        }

        GroupCounter counter = new();
        Pub.Reputation.EnumerateGroups(counter);

        while (ini.read_header())
        {
            if (!ini.is_header("RepChangeEffects"))
            {
                continue;
            }

            FactionEmpathy entry = new();
            entry.rates.reserve(counter.count);
            uint group = unchecked((uint)-1);
            while (ini.read_value())
            {
                if (ini.is_value("empathy_rate"))
                {
                    EmpathyRate rate = new();
                    Pub.Reputation.GetReputationGroup(ref rate.group, ini.get_value_string(0));
                    rate.rate = ini.get_value_float(1);
                    entry.rates.push_back(rate);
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

            Std.sort(entry.rates.begin(), entry.rates.end(), (left, right) => left.CompareTo(right));
            s_empathy.insert(new StdPair<uint, FactionEmpathy>(group, entry));
        }
    }

    public static void ClearEmpathy()
    {
        s_empathy.clear();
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

        StdMap<uint, FactionEmpathy>.Iterator it = s_empathy.find(group);
        if (it == s_empathy.end())
        {
            return;
        }

        foreach (EmpathyRate rate in it.Value.second.rates)
        {
            Pub.Reputation.GetReputation(rep, rate.group, ref current);
            Pub.Reputation.SetReputation(rep, rate.group, ClampReputation(amount * rate.rate + current));
        }
    }

    public static void GetFactionNames(uint group, global::System.Span<uint> names, uint count)
    {
        StdMap<uint, FactionEmpathy>.Iterator it = s_empathy.find(group);
        if (it == s_empathy.end())
        {
            return;
        }

        StdVector<EmpathyRate>.Iterator rate = it.Value.second.rates.begin();
        for (uint i = 0; i < count; i++)
        {
            if (rate == it.Value.second.rates.end() || !(rate.Value.rate < 0.0f))
            {
                names[(int)i] = unchecked((uint)-1);
            }
            else
            {
                names[(int)i] = rate.Value.group;
                ++rate;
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
        StdMap<uint, FactionEmpathy>.Iterator it = s_empathy.find(group);
        return it != s_empathy.end() ? it.Value.second.events[@event] : 0.0f;
    }

    public static void CensusEmpathy(CensusWriter census)
    {
        foreach (ref StdPair<uint, FactionEmpathy> entry in s_empathy)
        {
            using CensusScope scope = new(census, "empathy 0x%08x", entry.first);
            for (int i = 0; i < 4; i++)
            {
                string key = Text.Fit(CFormat.Sprintf("event[%d]", i), 15);
                census.real(key, entry.second.events[i]);
            }
            using CensusScope rates = new(census, "rate");
            census.integer("count", (long)entry.second.rates.size());
            for (int i = 0; i < entry.second.rates.size(); i++)
            {
                using CensusScope element = new(census, "[%u]", (uint)i);
                census.hex("group", entry.second.rates[i].group);
                census.real("rate", entry.second.rates[i].rate);
            }
        }
        using CensusScope scope2 = new(census, "empathy");
        census.integer("count", (long)s_empathy.size());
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

        public StdVector<EmpathyRate> rates = new(() => new EmpathyRate());
        public float[] events = new float[4];
    }

    internal static StdMap<uint, FactionEmpathy> s_empathy = new(() => new FactionEmpathy());
    internal static NamedValue[] EMPATHY_EVENTS =
    [
        new() { name = "object_destruction", value = EMPATHY_OBJECT_DESTRUCTION },
        new() { name = "random_mission_success", value = EMPATHY_SUCCESS },
        new() { name = "random_mission_failure", value = EMPATHY_FAILURE },
        new() { name = "random_mission_abortion", value = EMPATHY_ABORTION },
    ];

    public partial class GroupCounter : Pub.Reputation.Enumerator
    {
        public override bool process(uint arg0)
        {
            count++;
            return true;
        }

        public int count = 0;
    }

    internal static float ClampReputation(float reputation)
    {
        const double high = 1.0 - 0.1;
        const double low = -1.0 + 0.1;
        double value = high < reputation ? high : reputation;
        return (float)(value > low ? value : low);
    }
}
