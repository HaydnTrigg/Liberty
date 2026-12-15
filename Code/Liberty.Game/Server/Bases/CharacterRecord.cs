namespace Liberty.Game.Server.Bases;

public class CharacterRecord : BroadcastRecord, IBroadcastRecord
{
    public uint GetId()
    {
        return Properties.Id;
    }

    public CharacterProperties Properties = new();

    public void Send(ClientId recipient)
    {
        ServerModule.Current.Client.SendUpdateCharacter(recipient, Properties);
    }

    public void Unsend(ClientId recipient)
    {
        ServerModule.Current.Client.SendDestroyCharacter(recipient, Properties.Room, Properties.Id);
    }
}
