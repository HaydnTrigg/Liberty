namespace Liberty.Game.Content;

public class PlayerThreat
{
    public PlayerThreat(ControlledObject? npc)
    {
        this.Npc = npc;
        TimeUnseen = 0.0f;
    }

    public ControlledObject? Npc;

    public float TimeUnseen;
}
