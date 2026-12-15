namespace Liberty.Game.Server;

public class NewCharacterRequest
{
    public const int MaxNameLength = 23;

    public string Name = "";
    public uint Nickname;
    public BaseId Base;
    public uint Package;
    public uint Pilot;
}
