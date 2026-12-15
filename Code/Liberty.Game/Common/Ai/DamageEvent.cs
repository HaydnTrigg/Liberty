namespace Liberty.Game.Common.Ai;

public class DamageEvent : BehaviorEvent
{
    public ObjectId Ship;
    public DamageCause Cause;
    public float Amount;
}
