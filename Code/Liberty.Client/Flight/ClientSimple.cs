using System;
using Liberty.Client.Screens;

namespace Liberty.Client.Flight;

public abstract class ClientSimple : ClientGameObject
{
    public abstract override void MakeCommonObject(Archetype.Root archetype);

    public bool Listed;

    public ClientSimple(ObjectKind kind) : base(kind)
    {
        Listed = false;
    }

    public override void ApplyDamage(DamageList damage)
    {
        if (GameMode.IsSinglePlayer())
        {
            return;
        }

        foreach (DamageEntry entry in damage.DamageEntries)
        {
            if (entry.SubObjectId == SubObjectIds.Root)
            {
                CommonSimpleObject().SetHitPoints(entry.Health);
            }
        }
    }

    public override void Destroy(DestroyType type)
    {
        CommonSimpleObject().SetHitPoints(0.0f);
        base.Destroy(type);
    }

    public virtual ObjectType GetObjectType()
    {
        return CommonSimpleObject().Type;
    }

    public void SetListed(bool listed)
    {
        this.Listed = listed;
        if (listed)
        {
            NeuroNet.Watch(this);
        }
        else
        {
            NeuroNet.Unwatch(this);
        }
    }

    public SimpleObject CommonSimpleObject()
    {
        return SimpleObject.Cast(((ICommonObjectLink)this).GetCommonObject()) ??
            throw new InvalidOperationException("The client object is linked to no simple object.");
    }
}
