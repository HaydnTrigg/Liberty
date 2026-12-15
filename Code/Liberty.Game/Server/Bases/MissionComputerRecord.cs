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

    public void Send(ClientId recipient)
    {
        ServerModule.Current.Client.SendUpdateMissionComputer(recipient, Properties);
    }

    public void Unsend(ClientId recipient)
    {
        ServerModule.Current.Client.SendDestroyMissionComputer(recipient, Properties.Base, Properties.Id);
    }
}
