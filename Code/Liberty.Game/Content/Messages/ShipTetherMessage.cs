namespace Liberty.Game.Content.Messages;

public sealed class ShipTetherMessage : ControllerMessage
{
    public ObjectId Ship;
    public ObjectId Object;
}
