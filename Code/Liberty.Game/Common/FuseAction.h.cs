using System.Collections.Generic;

namespace Liberty.Game.Common;

public abstract partial class FuseAction
{
    public FuseAction()
    {
        triggerTime = -1.0f;
        triggerTimeMax = -1.0f;
        loadCount = 0;
        triggered = false;
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public abstract FuseAction? Clone();

    public abstract bool Read(INI_Reader ini);

    public virtual bool IsTriggered()
    {
        return triggered;
    }

    public virtual bool ShouldRandomize()
    {
        return triggerTimeMax != -1.0f;
    }

    public float GetTriggerTime()
    {
        return triggerTime;
    }

    protected internal float triggerTime;
    protected internal float triggerTimeMax;
    protected int loadCount;
    protected bool triggered;
    protected List<ushort> triggeredSubObjs = [];
}

public partial class FuseAction
{
    public virtual bool IsTriggered(ushort subObj)
    {
        if (!triggered)
        {
            return false;
        }
        return triggeredSubObjs.Contains(subObj);
    }

    public virtual void Trigger(uint @object, ushort subObj)
    {
        triggered = true;
        if (!triggeredSubObjs.Contains(subObj))
        {
            triggeredSubObjs.Add(subObj);
        }
    }

    public virtual void UnTrigger(ushort subObj)
    {
        triggeredSubObjs.Remove(subObj);
    }
}
