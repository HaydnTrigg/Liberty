
namespace Liberty.Game.Common;
using static Liberty.Game.Common.Fuse_cpp;

public partial class Fuse
{
    protected virtual void Destruct()
    {
        FreeActions_Own();
    }

    public void Delete() => Destruct();

    public virtual void FreeActions()
    {
        FreeActions_Own();
    }

    private void FreeActions_Own()
    {
        for (StdMultiMap<float, FuseAction?>.Iterator it = actions.begin(); it != actions.end(); ++it)
        {
            it.Value.second!.Delete();
        }
        actions.clear();
    }

    protected bool ReadFuseValues(INI_Reader ini)
    {
        FreeActions();
        name.clear();
        lifetime = -1.0f;
        deathFuse = false;

        while (ini.read_value())
        {
            if (ini.is_value("name"))
            {
                name = new ID_String(ini.get_value_string());
            }
            else if (ini.is_value("lifetime"))
            {
                lifetime = ini.get_value_float(0);
            }
            else if (ini.is_value("death_fuse"))
            {
                deathFuse = ini.get_value_bool(0);
            }
        }
        return true;
    }

    public bool IsSpent()
    {
        foreach (Burning burning in burnings)
        {
            if (burning.low <= 0.0f && burning.high >= 1.0f)
            {
                return true;
            }
        }
        return false;
    }

    public bool IsSpentAt(float t)
    {
        if (t < 0.0f || t > 1.0f)
        {
            return false;
        }

        foreach (Burning burning in burnings)
        {
            if (burning.low <= t && t <= burning.high)
            {
                return true;
            }
        }
        return false;
    }

    public bool IgniteAt(uint id, ushort subObj, float t)
    {
        foreach (Burning burning in burnings)
        {
            if (burning.subObj == subObj && burning.start == t)
            {
                return false;
            }
        }

        Burning burning1 = new Burning();
        burning1.id = id;
        burning1.subObj = subObj;
        burning1.start = t;
        burning1.high = t;
        burning1.low = t;
        burnings.push_back(burning1);
        return true;
    }

    public void Burn(float time)
    {
        if (!IsBurning())
        {
            return;
        }

        time /= lifetime;
        foreach (Burning burning in burnings)
        {
            float low = burning.low - time;
            burning.low = 0.0f < low ? low : 0.0f;
            float high = time + burning.high;
            burning.high = high < 1.0f ? high : 1.0f;
        }

        for (StdList<Burning>.Iterator it = burnings.begin(); it != burnings.end(); ++it)
        {
            Burning burning = it.Value;
            for (StdMultiMap<float, FuseAction?>.Iterator action = actions.lower_bound(burning.low), last = actions.upper_bound(burning.high); action != last; ++action)
            {
                FuseAction? a = action.Value.second;
                if (!a!.IsTriggered(burning.subObj))
                {
                    a.Trigger(burning.id, burning.subObj);
                }
            }
        }
    }

    public bool UnBurn(ushort subObj, float t)
    {
        for (StdList<Burning>.Iterator it = burnings.begin(); it != burnings.end(); ++it)
        {
            if (it.Value.subObj == subObj && it.Value.start == t)
            {
                for (StdMultiMap<float, FuseAction?>.Iterator action = actions.lower_bound(it.Value.low), last = actions.upper_bound(it.Value.high); action != last; ++action)
                {
                    FuseAction? a = action.Value.second;
                    if (a!.IsTriggered())
                    {
                        a.UnTrigger(it.Value.subObj);
                    }
                }

                burnings.erase(it);
                return true;
            }
        }
        return false;
    }

    public void Load()
    {
        for (StdMultiMap<float, FuseAction?>.Iterator it = actions.begin(); it != actions.end(); ++it)
        {
            it.Value.second!.Load();
        }
    }

    public void UnLoad()
    {
        for (StdMultiMap<float, FuseAction?>.Iterator it = actions.begin(); it != actions.end(); ++it)
        {
            it.Value.second!.UnLoad();
        }
    }

    public void RandomizeActions()
    {
        if (!randomize)
        {
            return;
        }

        for (StdMultiMap<float, FuseAction?>.Iterator it = actions.begin(); it != actions.end(); )
        {
            FuseAction? action = it.Value.second;
            if (action!.ShouldRandomize())
            {
                it = actions.erase(it);
                action.Randomize();
                actions.insert(new StdPair<float, FuseAction?>(action.GetTriggerTime(), action));
            }
            else
            {
                ++it;
            }
        }

        randomize = false;
    }

    public bool OverrideLifetime(float time)
    {
        if (IsBurning())
        {
            return false;
        }
        lifetime = time;
        return true;
    }
}

public partial class FuseDB
{
    public static void AddFuseINIFile(string? file)
    {
        m_FuseINIFiles.push_back(Text.Fit(file ?? "", 260 - 1));
    }

    public static void Shutdown()
    {
        m_FuseINIFiles.clear();
    }
}

internal static partial class Fuse_cpp
{
}
