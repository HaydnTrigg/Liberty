namespace Liberty.Game.Content.MetaBehaviors;

public class MetaBehaviorInfo
{
    public MetaBehaviorInfo(int type, NpcShip? owner)
    {
        this.Type = type;
        this.Owner = owner;
    }

    public int Type;
    public NpcShip? Owner;
}
