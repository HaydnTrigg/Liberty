
namespace Liberty.Game.Server;

public static partial class SrvAsteroid
{
    public partial class MedMine : GameObject, PhySys.CObjectCB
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

        public object? phantom;
        public uint ships;
        public Vector direction;
        public Archetype.Explosion? explosion;
        public float timer;
        public float interval;
        public float scale;
    }
}
