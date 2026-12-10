
namespace Liberty.Game.Server;

public abstract partial class Projectile : GameObject
{
}

public abstract partial class Munition : Projectile
{
}

public partial class Bullet : Munition
{
    public override void process_damage_hit(in DamageHit arg0, DamageList arg1)
    {
    }

    public override void process_munition_impact(MunitionImpact arg0, DamageList arg1)
    {
    }

    public override void process_explosion_damage(ExplosionDamageEvent arg0, DamageList arg1)
    {
    }
}
