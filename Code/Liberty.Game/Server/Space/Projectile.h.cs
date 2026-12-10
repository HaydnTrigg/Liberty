
namespace Liberty.Game.Server;

public abstract partial class Projectile : GameObject
{
}

public abstract partial class Munition : Projectile
{
}

public partial class Bullet : Munition
{
    public override void process_damage_hit(in DamageHit hit, DamageList damage)
    {
    }

    public override void process_munition_impact(MunitionImpact impact, DamageList damage)
    {
    }

    public override void process_explosion_damage(ExplosionDamageEvent explosion, DamageList damage)
    {
    }
}
