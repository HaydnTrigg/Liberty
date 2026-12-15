namespace Liberty.Client.Flight;

public class ClientLoot : ClientSimple
{
    public Archetype.Explosion? TractoredExplosion;

    public ClientLoot() : base(ObjectKind.Loot)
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

    public override void MakeCommonObject(Archetype.Root archetype)
    {
        CreateCommonObject(GameObject.Class.Loot, archetype);
        ((Loot)RequiredCommonObject).Open(archetype);
    }

    public override bool FindCommonObject(ObjectId id)
    {
        ((ICommonObjectLink)this).SetCommonObject(GameObject.Find(id, GameObject.Class.Loot));
        return ((ICommonObjectLink)this).GetCommonObject() != null;
    }

    public override void OnCreated()
    {
        base.OnCreated();

        Archetype.Equipment archetype = (Archetype.Equipment)((Loot)RequiredCommonObject).GetArchetype();
        ref readonly IdString name = ref archetype.TractoredExplosion;
        if (!name.IsEmpty())
        {
            TractoredExplosion = Archetype.GetExplosion(name);
            if (TractoredExplosion != null)
            {
                ExplosionResources.AddReference(TractoredExplosion);
            }
            else
            {
                GameLog.Warning($"Archtype({RequiredCommonObject.GetArchetype().Nickname.GetString()}) tractored_explosion({name.GetString()}) not found.");
            }
        }

        Zone = CurrentSystem.FindNebula(GetPosition(), out ZoneImmersion, null);
    }

    public override void Update(float deltaTime)
    {
        base.Update(deltaTime);

        if (OwnerPlayer() == Space.GetClientId())
        {
            ((Loot)RequiredCommonObject).Update(deltaTime, UpdateLevel.Full);
        }
        else if (!GameMode.IsSinglePlayer())
        {
            ((Loot)RequiredCommonObject).Update(deltaTime, UpdateLevel.Dumb);
        }
    }

    public override void ApplyDamage(DamageList damage)
    {
        if (GameMode.IsSinglePlayer())
        {
            return;
        }

        Loot loot = (Loot)RequiredCommonObject;
        foreach (DamageEntry entry in damage.DamageEntries)
        {
            if (entry.SubObjectId == SubObjectIds.Root)
            {
                loot.SetHitPoints(entry.Health);
            }
            else if (entry.Health > 0.0f)
            {
                loot.SetContentsHitPoints(entry.Health);
            }
            else
            {
                loot.SetUnits(loot.GetUnits() - 1);
                loot.SetContentsHitPoints(loot.RequiredContents.HitPoints);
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
