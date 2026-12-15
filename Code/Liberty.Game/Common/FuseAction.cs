using System.Collections.Generic;

namespace Liberty.Game.Common;

public abstract class FuseAction
{
    public FuseAction()
    {
        TriggerTime = -1.0f;
        TriggerTimeMax = -1.0f;
        LoadCount = 0;
        Triggered = false;
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public abstract FuseAction Clone();

    public abstract bool Read(IniFileReader ini);

    public virtual bool IsTriggered()
    {
        return Triggered;
    }

    public virtual bool ShouldRandomize()
    {
        return TriggerTimeMax != -1.0f;
    }

    public float GetTriggerTime()
    {
        return TriggerTime;
    }

    protected internal float TriggerTime;
    protected internal float TriggerTimeMax;
    protected int LoadCount;
    protected bool Triggered;
    protected List<ushort> TriggeredSubObjects = [];

    public virtual bool IsTriggered(ushort subObject)
    {
        if (!Triggered)
        {
            return false;
        }
        return TriggeredSubObjects.Contains(subObject);
    }

    public virtual void Trigger(ObjectId objectId, ushort subObject)
    {
        Triggered = true;
        if (!TriggeredSubObjects.Contains(subObject))
        {
            TriggeredSubObjects.Add(subObject);
        }
    }

    public virtual void Untrigger(ushort subObject)
    {
        TriggeredSubObjects.Remove(subObject);
    }

    public virtual int Load()
    {
        return ++LoadCount;
    }

    public virtual int Unload()
    {
        return --LoadCount;
    }

    protected virtual void CopyArchetypeProperties(FuseAction action)
    {
        TriggerTime = action.TriggerTime;
        TriggerTimeMax = action.TriggerTimeMax;
    }

    protected bool ReadFuseActionValue(IniFileReader ini)
    {
        if (!ini.IsValue("at_t"))
        {
            return false;
        }

        TriggerTime = ini.GetValueFloat(0);
        if (!ini.IsValueEmpty(1))
        {
            TriggerTimeMax = ini.GetValueFloat(1);
        }
        return true;
    }

    public virtual void Randomize()
    {
        float high = TriggerTimeMax;
        float low = TriggerTime;
        float fraction = GameRandom.NextSingle();

        TriggerTimeMax = -1.0f;
        TriggerTime = low + fraction * (high - low);
    }
}
