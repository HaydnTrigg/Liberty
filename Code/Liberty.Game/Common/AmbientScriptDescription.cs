namespace Liberty.Game.Common;

public class AmbientScriptDescription
{
    public AmbientScriptDescription()
    {
        Type = 1;
        Client = 0;
    }

    public uint Room;
    public uint Type;
    public string? Name;
    public uint Client;
}
