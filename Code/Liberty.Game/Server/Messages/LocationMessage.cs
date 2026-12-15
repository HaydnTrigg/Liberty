namespace Liberty.Game.Server.Messages;

public abstract class LocationMessage : ClientMessage
{
    public RoomId Location;
}
