namespace Liberty.Game.Common;

public class AmbientScriptDescription
{
    public AmbientScriptDescription()
    {
        Type = AmbientScriptType.Ambient;
        Client = ClientId.All;
    }

    public RoomId Room;
    public AmbientScriptType Type;
    public string? Name;
    public ClientId Client;
}
