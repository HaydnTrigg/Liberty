namespace Liberty.Game.Server.Space;

public class MunitionImpact
{
    public MunitionImpact()
    {
        AttackerId = 0;
        Munition = null;
        SubObject = SubObjectIds.None;
    }

    public uint AttackerId;
    public Archetype.Munition? Munition;
    public ushort SubObject;
}
