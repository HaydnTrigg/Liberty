namespace Liberty.Client.Flight;

public class ClientLoot : ClientSimple
{
    public Archetype.Explosion? TractoredExplosion;

    public ClientLoot() : base((uint)ObjectKind.Loot)
    {
        TractoredExplosion = null;
    }

    protected override void Destruct()
    {
        if (TractoredExplosion != null)
        {
            ExplosionResources.Release(TractoredExplosion);
        }

        base.Destruct();
    }

    public override void MakeCommonObject(Archetype.Root? archetype)
    {
        CreateCommonObject(GameObject.Class.Loot, archetype);
        Loot.Cast(((ICommonObjectLink)this).GetCommonObject())!.Open(archetype);
    }

    public override bool FindCommonObject(uint id)
    {
        ((ICommonObjectLink)this).SetCommonObject(GameObject.Find(id, GameObject.Class.Loot));
        return ((ICommonObjectLink)this).GetCommonObject() != null;
    }

    public override void OnCreated()
    {
        base.OnCreated();

        Archetype.Equipment? archetype = (Archetype.Equipment?)Loot.Cast(((ICommonObjectLink)this).GetCommonObject())!.GetArchetype();
        ref readonly IdString name = ref archetype!.TractoredExplosion;
        if (!name.IsEmpty())
        {
            TractoredExplosion = Archetype.GetExplosion(name);
            if (TractoredExplosion != null)
            {
                ExplosionResources.AddReference(TractoredExplosion);
            }
            else
            {
                GameLog.Warning($"Archtype({Link.CommonObject!.GetArchetype()!.Nickname.GetString()}) tractored_explosion({name.GetString()}) not found.");
            }
        }

        Zone = CurrentSystem.FindNebula(GetPosition(), out ZoneImmersion, null);
    }

    public override void Update(float deltaTime)
    {
        base.Update(deltaTime);

        if (OwnerPlayer() == Space.GetClientId())
        {
            Loot.Cast(((ICommonObjectLink)this).GetCommonObject())!.Update(deltaTime, UpdateFlags.Default);
        }
        else if (!GameMode.IsSinglePlayer())
        {
            Loot.Cast(((ICommonObjectLink)this).GetCommonObject())!.Update(deltaTime, UpdateFlags.Dumb);
        }
    }

    public override void ApplyDamage(DamageList? damage)
    {
        if (GameMode.IsSinglePlayer())
        {
            return;
        }

        Loot? loot = Loot.Cast(((ICommonObjectLink)this).GetCommonObject());
        foreach (DamageEntry entry in damage!.DamageEntries)
        {
            if (entry.SubObjectId == SubObjectIds.Root)
            {
                loot!.SetHitPoints(entry.Health);
            }
            else if (entry.Health > 0.0f)
            {
                loot!.SetContentsHitPoints(entry.Health);
            }
            else
            {
                loot!.SetUnits(loot.GetUnits() - 1);
                loot.SetContentsHitPoints(loot.ContentsArchetype()!.HitPoints);
            }
        }
    }

    public override void Destroy(DestroyType type)
    {
        if (type != DestroyType.Tractored)
        {
            base.Destroy(type);
        }
        else if (TractoredExplosion != null)
        {
            Actions.Add(ExplosionAction.Create(TractoredExplosion, this, GetPosition()));
        }
        else
        {
            SetVanished(true);
        }
    }
}
