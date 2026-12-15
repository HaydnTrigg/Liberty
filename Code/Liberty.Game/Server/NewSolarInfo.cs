namespace Liberty.Game.Server;

public class NewSolarInfo
{
    public NewSolarInfo()
    {
        Visit = VisitState.Seen;
        FlaggedClient = ClientId.None;
    }

    public SolarCreateInfo Info = new();
    public VisitState Visit;
    public IdString Nickname = new();
    public ClientId FlaggedClient;
}
