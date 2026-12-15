namespace Liberty.Game.Content.MetaBehaviors;

public class MetaBehaviorInfo
{
    public MetaBehaviorInfo(MetaBehaviorType type, NpcShip? owner)
    {
        this.Type = type;
        this.Owner = owner;
    }

    public MetaBehaviorType Type;
    public NpcShip? Owner;
}
