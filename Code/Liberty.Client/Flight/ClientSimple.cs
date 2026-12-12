using Liberty.Client.Screens;

namespace Liberty.Client.Flight;

public abstract class ClientSimple : ClientGameObject
{
    public abstract override void MakeCommonObject(Archetype.Root? archetype);

    public bool Listed;

    public ClientSimple(uint kind) : base(kind)
    {
        Listed = false;
    }

    public override void ApplyDamage(DamageList? damage)
    {
        if (GameMode.IsSinglePlayer())
        {
            return;
        }

        foreach (DamageEntry entry in damage!.DamageEntries)
        {
            if (entry.SubObjectId == SubObjectIds.Root)
            {
                SimpleObject.Cast(((ICommonObjectLink)this).GetCommonObject())!.SetHitPoints(entry.Health);
            }
        }
    }

    public override void Destroy(DestroyType type)
    {
        SimpleObject.Cast(((ICommonObjectLink)this).GetCommonObject())!.SetHitPoints(0.0f);
        base.Destroy(type);
    }

    public virtual ObjectType GetObjectType()
    {
        return SimpleObject.Cast(((ICommonObjectLink)this).GetCommonObject())!.Type;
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
}
