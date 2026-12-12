namespace Liberty.Game.Server.Space;

public class ServerCounterMeasure : ServerProjectile
{
    public override ObjectType GetObjectType()
    {
        return ObjectType.Countermeasure;
    }

    public override void CreateCommonObject(Archetype.Root? archetype)
    {
        Link.CommonObject = GameObject.Alloc(GameObject.Class.Countermeasure);
        archetype.CreateInstance(Link.CommonObject);
        EngineHost.Engine.UpdateInstance(Link.CommonObject.Index, global::Liberty.Engine.Scene.EngineFlags.None, 0.0f);
        Link.CommonObject.Open(archetype);
    }

    public override void LinkCommonObject(uint id)
    {
    }

    public override bool Update(float delta)
    {
        if (!base.Update(delta))
        {
            return false;
        }

        CounterMeasure? counterMeasure = ObjectCast.To<CounterMeasure>(Link.CommonObject);
        counterMeasure.Update(delta, UpdateFlags.Default);
        if (!counterMeasure.IsAlive())
        {
            ObjectDestroyed(DestroyType.Vanish, 0);
        }
        return !IsDead();
    }

    public void Start()
    {
        Archetype.CounterMeasure archetype = (Archetype.CounterMeasure)Link.CommonObject.GetArchetype();
        GameObject?[] objects = new GameObject?[MaxObjectsInRange];
        int count = PhysicsSystem.FindSphereCollisions(StarSystem.GetId(), GetPosition(), archetype.Range, objects);
        for (int objectIndex = 0; objectIndex < count; objectIndex++)
        {
            Guided? guided = ObjectCast.To<Guided>(objects[objectIndex]);
            if (guided == null || guided.GetOwner() == ObjectCast.To<CounterMeasure>(Link.CommonObject).GetOwner())
            {
                continue;
            }

            ServerObject? missile = StarSystem.Find(guided.GetId());
            if (missile != null)
            {
                int chance = GameRandom.Next(100);
                if (chance <= archetype.DiversionPercentage)
                {
                    missile.SetTarget(this, SubObjectIds.None, 0);
                }
            }
        }
    }

    public override bool ObjectDestroyed(DestroyType type, uint killer)
    {
        base.ObjectDestroyed(type, killer);

        Archetype.Root? archetype = Link.CommonObject.GetArchetype();
        if (type == DestroyType.Fuse && !archetype.ExplosionArchetype.IsEmpty())
        {
            Archetype.Explosion? explosion = Archetype.GetExplosion(archetype.ExplosionArchetype);
            if (IsDamagingExplosion(explosion))
            {
                ExplosionDamageEvent @event = new ExplosionDamageEvent();
                @event.SourceId = GetId();
                @event.AttackerId = ObjectCast.To<Projectile>(Link.CommonObject).GetOwner();
                @event.Cause = DamageCause.Explosion;
                @event.Position = GetPosition();
                @event.Explosion = explosion;
                StarSystem.Explosion(@event);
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
