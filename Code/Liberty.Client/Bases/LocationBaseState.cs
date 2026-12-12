namespace Liberty.Client.Bases;

public class LocationBaseState
{
    public MirrorDatabase<MissionVendorProperties> Missions = new();

    public MirrorDatabase<NewsBroadcastProperties> News = new();

    public LocationMarket Market = new();

    public uint StartRoom = 0;
}
