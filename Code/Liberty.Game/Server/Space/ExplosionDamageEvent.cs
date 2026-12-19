using Liberty.Physics.World;

namespace Liberty.Game.Server.Space;

public class ExplosionDamageEvent
{
    public ExplosionDamageEvent()
    {
        Cause = DamageCause.Explosion;
    }

    public ObjectId SourceId;

    public ObjectId AttackerId;
    public DamageCause Cause;
    public Vector Position;
    public required Archetype.Explosion Explosion;

    public CollisionGroup CollisionGroup;
}
