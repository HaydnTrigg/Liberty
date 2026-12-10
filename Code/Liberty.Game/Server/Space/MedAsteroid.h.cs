
namespace Liberty.Game.Server;

public static partial class SrvAsteroid
{
    public partial class MedAsteroid : GameObject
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

        public override void apply_damage_list(DamageList damage)
        {
        }
    }
}
