
namespace Liberty.Game.Server;

public static partial class SrvAsteroid
{
    public partial class MedMine : GameObject, PhySys.CObjectCB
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

        public object? phantom;
        public uint ships;
        public Vector direction;
        public Archetype.Explosion? explosion;
        public float timer;
        public float interval;
        public float scale;
    }
}
