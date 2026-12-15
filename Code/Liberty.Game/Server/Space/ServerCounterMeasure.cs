namespace Liberty.Game.Server.Space;

public class ServerCounterMeasure : ServerProjectile
{
    public override ObjectType GetObjectType()
    {
        return ObjectType.Countermeasure;
    }

    public override void CreateCommonObject(Archetype.Root archetype)
    {
        Link.CommonObject = GameObject.Alloc(GameObject.Class.Countermeasure);
        archetype.CreateInstance(CommonSimpleObject());
        EngineHost.Engine.UpdateInstance(CommonSimpleObject().Index, 0.0f);
        CommonSimpleObject().Open(archetype);
    }

    public override void LinkCommonObject(ObjectId id)
    {
    }

    public override bool Update(float delta)
    {
        if (!base.Update(delta))
        {
            return false;
        }

        CounterMeasure counterMeasure = (CounterMeasure)CommonSimpleObject();
        counterMeasure.Update(delta, UpdateLevel.Full);
        if (!counterMeasure.IsAlive())
        {
            ObjectDestroyed(DestroyType.Vanish, ObjectId.None);
        }
        return !IsDead();
    }

    public void Start()
    {
        Archetype.CounterMeasure archetype = (Archetype.CounterMeasure)CommonSimpleObject().GetArchetype();
        GameObject?[] objects = new GameObject?[MaxObjectsInRange];
        int count = PhysicsSystem.FindSphereCollisions(RequiredSystem.GetId(), GetPosition(), archetype.Range, objects);
        for (int objectIndex = 0; objectIndex < count; objectIndex++)
        {
            Guided? guided = objects[objectIndex] as Guided;
            if (guided == null || guided.GetOwner() == ((CounterMeasure)CommonSimpleObject()).GetOwner())
            {
                continue;
            }

            ServerObject? missile = RequiredSystem.Find(guided.GetId());
            if (missile != null)
            {
                int chance = GameRandom.Next(100);
                if (chance <= archetype.DiversionPercentage)
                {
                    missile.SetTarget(this, SubObjectIds.None, ClientId.None);
                }
            }
        }
    }

    public override bool ObjectDestroyed(DestroyType type, ObjectId killer)
    {
        base.ObjectDestroyed(type, killer);

        Archetype.Root? archetype = CommonSimpleObject().GetArchetype();
        if (type == DestroyType.Fuse && !archetype.ExplosionArchetype.IsEmpty())
        {
            Archetype.Explosion? explosion = Archetype.GetExplosion(archetype.ExplosionArchetype);
            if (IsDamagingExplosion(explosion))
            {
                ExplosionDamageEvent @event = new ExplosionDamageEvent { Explosion = explosion };
                @event.SourceId = GetId();
                @event.AttackerId = ((Projectile)CommonSimpleObject()).GetOwner();
                @event.Cause = DamageCause.Explosion;
                @event.Position = GetPosition();
                RequiredSystem.Explosion(@event);
            }
        }
        return true;
    }

    public override void ProcessDamageHit(in DamageHit hit, DamageList damage)
    {
        damage.SetDestroyed(true);
    }

    public override void ProcessMunitionImpact(MunitionImpact impact, DamageList damage)
    {
        damage.SetDestroyed(true);
    }

    internal const int MaxObjectsInRange = 30;
}
