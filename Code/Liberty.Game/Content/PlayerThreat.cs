namespace Liberty.Game.Content;

public class PlayerThreat
{
    public PlayerThreat(ControlledObject npc)
    {
        this.Npc = npc;
    }

    public ControlledObject? Npc;

    public float TimeUnseen;
}
