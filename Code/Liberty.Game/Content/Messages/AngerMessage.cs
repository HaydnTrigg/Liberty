namespace Liberty.Game.Content.Messages;

public sealed class AngerMessage : ControllerMessage
{
    public bool Hostile;
    public ObjectId PlayerShip;
    public ObjectId Object;
    public SystemId System;
}
