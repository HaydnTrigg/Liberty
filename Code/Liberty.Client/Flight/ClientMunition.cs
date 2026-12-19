using System;
using Liberty.Client.Screens;

namespace Liberty.Client.Flight;

public abstract class ClientMunition : ClientProjectile
{
    public ClientMunition(ObjectKind kind) : base(kind)
    {
    }

    internal static event Action<ClientMunition, ClientGameObject, ushort>? Collided;

    protected void RaiseCollided(ClientGameObject other, ushort otherSubObject) => Collided?.Invoke(this, other, otherSubObject);

    public override void Collide(CollisionContact collision, ClientGameObject other, ushort otherSubObject)
    {
        RaiseCollided(other, otherSubObject);
        other.HitByMunition(collision, otherSubObject, this);
        HitObject(other, otherSubObject);
    }

    internal static void ReportHit(Projectile projectile, ClientGameObject other, ushort otherSubObject)
    {
        MunitionCollisionInfo hit = new MunitionCollisionInfo();
        hit.Attacker = projectile.Owner;
        hit.Munition = projectile.GetArchetype().GetId();
        hit.Target = other.GetId();
        hit.TargetSubObject = otherSubObject;
        ClientMain.Server.MunitionCollision(hit, Player.ClientId);
    }
}
