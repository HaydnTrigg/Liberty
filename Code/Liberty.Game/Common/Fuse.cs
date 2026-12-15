using System.Collections.Generic;

namespace Liberty.Game.Common;

public class Fuse
{
    public class Burning
    {
        public ObjectId Id;
        public ushort SubObject;
        public float Start;
        public float Low;
        public float High;
    }

    public Fuse(in IdString name, float lifetime = -1.0f)
    {
        this.Name = name;
        this.Lifetime = lifetime;
        DeathFuse = false;
        Randomize = false;
    }

    public Fuse() : this(new IdString(""), -1.0f)
    {
    }

    public bool IsBurning()
    {
        return Burnings.Count != 0;
    }

    public bool IsDeathFuse()
    {
        return DeathFuse;
    }

    public float GetLifetime()
    {
        return Lifetime;
    }

    public ref readonly IdString GetName()
    {
        return ref Name;
    }

    protected internal IdString Name = new();
    protected internal float Lifetime;
    protected internal bool DeathFuse;
    protected internal List<(float time, FuseAction action)> Actions = [];
    protected internal bool Randomize;
    protected internal List<Fuse.Burning> Burnings = [];

    protected Fuse(Fuse other)
    {
        Name = other.Name;
        Lifetime = other.Lifetime;
        DeathFuse = other.DeathFuse;
        Randomize = other.Randomize;
        foreach ((float time, FuseAction action) in other.Actions)
        {
            Actions.Add((time, action.Clone()));
        }
    }

    protected virtual void Destruct()
    {
        FreeActionsOwn();
    }

    public void Delete() => Destruct();

    public virtual void FreeActions()
    {
        FreeActionsOwn();
    }

    private void FreeActionsOwn()
    {
        foreach ((float _, FuseAction action) in Actions)
        {
            action.Delete();
        }
        Actions.Clear();
    }

    protected int AddAction(float time, FuseAction action)
    {
        int index = UpperBound(time);
        Actions.Insert(index, (time, action));
        return index;
    }

    private int LowerBound(float time)
    {
        int index = 0;
        while (index < Actions.Count && Actions[index].time < time)
        {
            index++;
        }
        return index;
    }

    private int UpperBound(float time)
    {
        int index = 0;
        while (index < Actions.Count && !(time < Actions[index].time))
        {
            index++;
        }
        return index;
    }

    protected bool ReadFuseValues(IniFileReader ini)
    {
        FreeActions();
        Name.Clear();
        Lifetime = -1.0f;
        DeathFuse = false;

        while (ini.ReadValue())
        {
            if (ini.IsValue("name"))
            {
                Name = new IdString(ini.GetValueString());
            }
            else if (ini.IsValue("lifetime"))
            {
                Lifetime = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("death_fuse"))
            {
                DeathFuse = ini.GetValueBool(0);
            }
        }
        return true;
    }

    public bool IsSpent()
    {
        foreach (Burning burning in Burnings)
        {
            if (burning.Low <= 0.0f && burning.High >= 1.0f)
            {
                return true;
            }
        }
        return false;
    }

    public bool IgniteAt(ObjectId id, ushort subObject, float start)
    {
        foreach (Burning burning in Burnings)
        {
            if (burning.SubObject == subObject && burning.Start == start)
            {
                return false;
            }
        }

        Burning newBurning = new Burning();
        newBurning.Id = id;
        newBurning.SubObject = subObject;
        newBurning.Start = start;
        newBurning.High = start;
        newBurning.Low = start;
        Burnings.Add(newBurning);
        return true;
    }

    public void Burn(float time)
    {
        if (!IsBurning())
        {
            return;
        }

        time /= Lifetime;
        foreach (Burning burning in Burnings)
        {
            float low = burning.Low - time;
            burning.Low = 0.0f < low ? low : 0.0f;
            float high = time + burning.High;
            burning.High = high < 1.0f ? high : 1.0f;
        }

        for (int index = 0; index < Burnings.Count; index++)
        {
            Burning burning = Burnings[index];
            for (int actionIndex = LowerBound(burning.Low), endIndex = UpperBound(burning.High); actionIndex < endIndex; actionIndex++)
            {
                FuseAction fuseAction = Actions[actionIndex].action;
                if (!fuseAction.IsTriggered(burning.SubObject))
                {
                    fuseAction.Trigger(burning.Id, burning.SubObject);
                }
            }
        }
    }

    public bool UnBurn(ushort subObject, float start)
    {
        int index = Burnings.FindIndex(burning => burning.SubObject == subObject && burning.Start == start);
        if (index == -1)
        {
            return false;
        }

        Burning burning = Burnings[index];
        for (int actionIndex = LowerBound(burning.Low), endIndex = UpperBound(burning.High); actionIndex < endIndex; actionIndex++)
        {
            FuseAction fuseAction = Actions[actionIndex].action;
            if (fuseAction.IsTriggered())
            {
                fuseAction.Untrigger(burning.SubObject);
            }
        }

        Burnings.RemoveAt(index);
        return true;
    }

    public void Load()
    {
        foreach ((float _, FuseAction action) in Actions)
        {
            action.Load();
        }
    }

    public void UnLoad()
    {
        foreach ((float _, FuseAction action) in Actions)
        {
            action.Unload();
        }
    }

    public void RandomizeActions()
    {
        if (!Randomize)
        {
            return;
        }

        for (int index = 0; index < Actions.Count;)
        {
            FuseAction action = Actions[index].action;
            if (action.ShouldRandomize())
            {
                Actions.RemoveAt(index);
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

        Randomize = false;
    }

    public void OverrideLifetime(float time)
    {
        if (IsBurning())
        {
            return;
        }
        Lifetime = time;
    }
}
