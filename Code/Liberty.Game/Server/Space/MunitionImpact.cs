namespace Liberty.Game.Server.Space;

public class MunitionImpact
{
    public MunitionImpact()
    {
        AttackerId = ObjectId.None;
        SubObject = SubObjectIds.None;
    }

    public ObjectId AttackerId;
    public required Archetype.Munition Munition;
    public ushort SubObject;
}
