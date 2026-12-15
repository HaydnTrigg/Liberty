namespace Liberty.Game.Content.Encounters;

public abstract class LootStateMessage : StateMachineMessage
{
    public ObjectId Object;
    public ObjectId Ship;
}
