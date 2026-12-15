namespace Liberty.Game.Server.Space;

public class IgniteFuseAction : ServerFuseAction
{
    public IgniteFuseAction()
    {
        FuseStartTime = 0.0f;
    }

    protected internal IdString Fuse = new();
    protected internal float FuseStartTime;

    public override FuseAction Clone()
    {
        IgniteFuseAction action = new IgniteFuseAction();
        action.CopyArchetypeProperties(this);
        return action;
    }

    public override bool Read(IniFileReader ini)
    {
        while (ini.ReadValue())
        {
            if (ReadFuseActionValue(ini))
            {
                continue;
            }

            if (ini.IsValue("fuse"))
            {
                Fuse.Id = NicknameId.Create(ini.GetValueString());
            }
            else if (ini.IsValue("fuse_t"))
            {
                FuseStartTime = ini.GetValueFloat(0);
            }
        }
        return true;
    }

    public override void Trigger(ObjectId @object, ushort subObject)
    {
        if (!IsTriggered())
        {
            RequiredOwner.LightFuse(@object, Fuse, subObject, FuseStartTime, -1.0f);
        }
        base.Trigger(@object, subObject);
    }

    public override void Untrigger(ushort subObject)
    {
        base.Untrigger(subObject);
        Triggered = false;
        RequiredOwner.UnlightFuse(Fuse, subObject, FuseStartTime);
    }

    protected internal void CopyArchetypeProperties(IgniteFuseAction other)
    {
        base.CopyArchetypeProperties(other);
        Fuse = other.Fuse;
        FuseStartTime = other.FuseStartTime;
    }
}
