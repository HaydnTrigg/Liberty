namespace Liberty.Game.Server.Space;

public class ExplosionDamageEvent
{
    public ExplosionDamageEvent()
    {
        SourceId = ObjectId.None;
        AttackerId = ObjectId.None;
        Cause = DamageCause.Explosion;
        CollisionGroup = null;
    }

    public ObjectId SourceId;

    public ObjectId AttackerId;
    public DamageCause Cause;
    public Vector Position;
    public required Archetype.Explosion Explosion;

    public string? CollisionGroup;
}
