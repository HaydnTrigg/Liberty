
namespace Liberty.Client;
using static Liberty.Client.Simple_cpp;

public partial class Simple
{
    public Simple(uint kind) : base(kind)
    {
        listed = false;
    }

    public override void apply_damage(DamageList? damage)
    {
        if (global::Liberty.Game.Common.Globals.SinglePlayer())
        {
            return;
        }

        foreach (ref var entry in damage!.damageEntries)
        {
            if (entry.subObj == SUBOBJ_ID_ROOT)
            {
                CSimple.cast(((CBase)this).cobject())!.set_hit_pts(entry.health);
            }
        }
    }

    public override void destroy(DestroyType type)
    {
        CSimple.cast(((CBase)this).cobject())!.set_hit_pts(0.0f);
        base.destroy(type);
    }

    public virtual uint get_object_type()
    {
        return CSimple.cast(((CBase)this).cobject())!.type;
    }

    public void set_listed(uint unused, int state)
    {
        listed = state == 1;
        if (listed)
        {
            NeuroNet_Watch(this);
        }
        else
        {
            NeuroNet_Unwatch(this);
        }
    }
}

internal static partial class Simple_cpp
{
}
