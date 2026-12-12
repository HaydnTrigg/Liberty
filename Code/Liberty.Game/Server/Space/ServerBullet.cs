namespace Liberty.Game.Server.Space;

public class ServerBullet : ServerMunition
{
    public override void ProcessDamageHit(in DamageHit hit, DamageList damage)
    {
    }

    public override void ProcessMunitionImpact(MunitionImpact impact, DamageList damage)
    {
    }

    public override void ProcessExplosionDamage(ExplosionDamageEvent explosion, DamageList damage)
    {
    }

    public override ObjectType GetObjectType()
    {
        return ObjectType.Bullet;
    }

    public override void CreateCommonObject(Archetype.Root? archetype)
    {
        Link.CommonObject = GameObject.Alloc(GameObject.Class.Beam);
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

        Beam? beam = ObjectCast.To<Beam>(Link.CommonObject);
        beam.Update(delta, UpdateFlags.Default);
        if (!beam.IsAlive())
        {
            ObjectDestroyed(DestroyType.Vanish, 0);
        }
        return !IsDead();
    }

    public override void ProcessCollision(ObjectCollision collision)
    {
        MunitionCollisionInfo collisionInfo = new MunitionCollisionInfo();
        collisionInfo.Munition = Link.CommonObject.GetArchetype().GetId();
        collisionInfo.Attacker = ObjectCast.To<Beam>(Link.CommonObject).GetOwner();
        collisionInfo.Target = collision.Other.GetId();
        collisionInfo.TargetSubObject = collision.OtherSubObject;
        StarSystem.MunitionCollision(collisionInfo);
        ObjectDestroyed(DestroyType.Fuse, collision.Other.GetId());
    }
}
