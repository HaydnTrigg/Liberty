namespace Liberty.Game.Content;

public class MissionCreateParameters : Controllers.CreateParameters
{
    public uint Client;

    public IMissionOwner? Owner;
}
