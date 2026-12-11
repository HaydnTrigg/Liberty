using System.Collections.Generic;

namespace Liberty.Game.Common;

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
        foreach ((float _, FuseAction action) in actions)
        {
            action.Delete();
        }
        actions.Clear();
    }

    protected int AddAction(float time, FuseAction action)
    {
        int index = UpperBound(time);
        actions.Insert(index, (time, action));
        return index;
    }

    private int LowerBound(float time)
    {
        int index = 0;
        while (index < actions.Count && actions[index].time < time)
        {
            index++;
        }
        return index;
    }

    private int UpperBound(float time)
    {
        int index = 0;
        while (index < actions.Count && !(time < actions[index].time))
        {
            index++;
        }
        return index;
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
        burnings.Add(burning1);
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

        for (int index = 0; index < burnings.Count; index++)
        {
            Burning burning = burnings[index];
            for (int action = LowerBound(burning.low), last = UpperBound(burning.high); action < last; action++)
            {
                FuseAction a = actions[action].action;
                if (!a.IsTriggered(burning.subObj))
                {
                    a.Trigger(burning.id, burning.subObj);
                }
            }
        }
    }

    public bool UnBurn(ushort subObj, float t)
    {
        int index = burnings.FindIndex(burning => burning.subObj == subObj && burning.start == t);
        if (index == -1)
        {
            return false;
        }

        Burning burning = burnings[index];
        for (int action = LowerBound(burning.low), last = UpperBound(burning.high); action < last; action++)
        {
            FuseAction a = actions[action].action;
            if (a.IsTriggered())
            {
                a.UnTrigger(burning.subObj);
            }
        }

        burnings.RemoveAt(index);
        return true;
    }

    public void Load()
    {
        foreach ((float _, FuseAction action) in actions)
        {
            action.Load();
        }
    }

    public void UnLoad()
    {
        foreach ((float _, FuseAction action) in actions)
        {
            action.UnLoad();
        }
    }

    public void RandomizeActions()
    {
        if (!randomize)
        {
            return;
        }

        for (int index = 0; index < actions.Count;)
        {
            FuseAction action = actions[index].action;
            if (action.ShouldRandomize())
            {
                actions.RemoveAt(index);
                action.Randomize();
                if (AddAction(action.GetTriggerTime(), action) <= index)
                {
                    index++;
                }
            }
            else
            {
                index++;
            }
        }

        randomize = false;
    }

    public void OverrideLifetime(float time)
    {
        if (IsBurning())
        {
            return;
        }
        lifetime = time;
    }
}

public partial class FuseDB
{
    public static void AddFuseINIFile(string? file)
    {
        m_FuseINIFiles.Add(file ?? "");
    }

    public static void Shutdown()
    {
        m_FuseINIFiles.Clear();
    }
}

