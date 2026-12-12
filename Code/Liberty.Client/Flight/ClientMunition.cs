using Liberty.Client.Screens;

namespace Liberty.Client.Flight;

public abstract class ClientMunition : ClientProjectile
{
    public ClientMunition(uint kind) : base(kind)
    {
    }

    public override void Collide(CollisionContact collision, ClientGameObject? other, ushort otherSubObject)
    {
        other!.HitByMunition(collision, otherSubObject, this);
        HitObject(other, otherSubObject);
    }

    internal static void ReportHit(Projectile? projectile, ClientGameObject? other, ushort otherSubObject)
    {
        MunitionCollisionInfo hit = new MunitionCollisionInfo();
        hit.Attacker = projectile!.Owner;
        hit.Munition = projectile.archetype!.Nickname.Id;
        hit.Target = other!.GetId();
        hit.TargetSubObject = otherSubObject;
        ClientMain.Server!.MunitionCollision(hit, Player.ClientId);
    }
}
