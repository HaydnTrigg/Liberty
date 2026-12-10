
namespace Liberty.Game.Server;

public static partial class SrvAsteroid
{
    public partial class MedAsteroid : GameObject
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

        public override void apply_damage_list(DamageList arg0)
        {
        }
    }
}
