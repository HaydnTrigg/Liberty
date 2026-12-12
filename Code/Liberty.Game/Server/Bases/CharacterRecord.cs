namespace Liberty.Game.Server.Bases;

public class CharacterRecord : BroadcastRecord, IBroadcastRecord
{
    public uint GetId()
    {
        return Properties.Id;
    }

    public CharacterProperties Properties = new();

    public void Send(uint recipient)
    {
        ServerModule.Current._client.SendUpdateCharacter(recipient, Properties);
    }

    public void Unsend(uint recipient)
    {
        ServerModule.Current._client.SendDestroyCharacter(recipient, Properties.Room, Properties.Id);
    }

    public static void SendComplete(uint recipient, uint room)
    {
        ServerModule.Current._client.SendCompleteCharacterList(recipient, room);
    }
}
