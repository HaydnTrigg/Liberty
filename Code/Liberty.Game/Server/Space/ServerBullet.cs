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

    public override void CreateCommonObject(Archetype.Root archetype)
    {
        Link.CommonObject = GameObject.Alloc(GameObject.Class.Beam);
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

        Beam beam = (Beam)CommonSimpleObject();
        beam.Update(delta, UpdateLevel.Full);
        if (!beam.IsAlive())
        {
            ObjectDestroyed(DestroyType.Vanish, ObjectId.None);
        }
        return !IsDead();
    }

    public override void ProcessCollision(ObjectCollision collision)
    {
        MunitionCollisionInfo collisionInfo = new MunitionCollisionInfo();
        collisionInfo.Munition = CommonSimpleObject().GetArchetype().GetId();
        collisionInfo.Attacker = ((Beam)CommonSimpleObject()).GetOwner();
        collisionInfo.Target = collision.Other.GetId();
        collisionInfo.TargetSubObject = collision.OtherSubObject;
        RequiredSystem.MunitionCollision(collisionInfo);
        ObjectDestroyed(DestroyType.Fuse, collision.Other.GetId());
    }
}
