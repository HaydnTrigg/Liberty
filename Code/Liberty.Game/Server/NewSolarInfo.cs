namespace Liberty.Game.Server;

public class NewSolarInfo
{
    public NewSolarInfo()
    {
        Visit = VisitFlags.Seen;
        FlaggedClient = 0;
    }

    public SolarCreateInfo Info = new();
    public VisitFlags Visit;
    public IdString Nickname = new();
    public uint FlaggedClient;
}
