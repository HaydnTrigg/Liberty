
namespace Liberty.Game.Common;
using static Liberty.Game.Common.FuseAction_cpp;

public partial class FuseAction
{
    public virtual int Load()
    {
        return ++loadCount;
    }

    public virtual int UnLoad()
    {
        return --loadCount;
    }

    protected virtual void CopyArchProperties(FuseAction action)
    {
        triggerTime = action.triggerTime;
        triggerTimeMax = action.triggerTimeMax;
    }

    protected bool ReadFuseActionValue(INI_Reader ini)
    {
        if (!ini.is_value("at_t"))
        {
            return false;
        }

        triggerTime = ini.get_value_float(0);
        if (!ini.is_value_empty(1))
        {
            triggerTimeMax = ini.get_value_float(1);
        }
        return true;
    }

    public virtual float Randomize()
    {
        float high = triggerTimeMax;
        float low = triggerTime;
        float fraction = CRuntime.rand() / 32768.0f;

        triggerTimeMax = -1.0f;
        triggerTime = low + fraction * (high - low);
        return triggerTime;
    }
}

internal static partial class FuseAction_cpp
{
}
