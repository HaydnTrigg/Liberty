namespace Liberty.Game.Content;

public class MissionCreateParameters : Controllers.CreateParameters
{
    public ClientId Client;

    public IMissionOwner? Owner;
}
