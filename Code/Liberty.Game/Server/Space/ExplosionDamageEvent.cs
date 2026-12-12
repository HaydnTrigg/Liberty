namespace Liberty.Game.Server.Space;

public class ExplosionDamageEvent
{
    public ExplosionDamageEvent()
    {
        SourceId = 0;
        AttackerId = 0;
        Cause = DamageCause.Explosion;
        Explosion = null;
        CollisionGroup = null;
    }

    public uint SourceId;

    public uint AttackerId;
    public DamageCause Cause;
    public Vector Position;
    public Archetype.Explosion? Explosion;

    public string? CollisionGroup;
}
