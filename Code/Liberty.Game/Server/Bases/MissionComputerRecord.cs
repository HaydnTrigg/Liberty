namespace Liberty.Game.Server.Bases;

public class MissionComputerRecord : BroadcastRecord, IBroadcastRecord
{
    public uint GetId()
    {
        return Properties.Id;
    }

    public MissionVendorProperties Properties = new();

    protected virtual void Destruct()
    {
        Properties.Delete();
    }

    public void Delete() => Destruct();

    public void Send(uint recipient)
    {
        ServerModule.Current._client.SendUpdateMissionComputer(recipient, Properties);
    }

    public void Unsend(uint recipient)
    {
        ServerModule.Current._client.SendDestroyMissionComputer(recipient, Properties.Base, Properties.Id);
    }

    public static void SendComplete(uint recipient, uint @base)
    {
        ServerModule.Current._client.SendCompleteMissionComputerList(recipient, @base);
    }
}
