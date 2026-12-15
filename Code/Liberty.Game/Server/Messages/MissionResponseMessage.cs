namespace Liberty.Game.Server.Messages;

public sealed class MissionResponseMessage : ControllerMessage
{
    public uint Id;
    public OfferResponseType Type;
    public bool Accepted;
    public ClientId Client;
}
