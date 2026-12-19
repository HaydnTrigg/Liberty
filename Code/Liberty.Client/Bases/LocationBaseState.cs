namespace Liberty.Client.Bases;

public class LocationBaseState
{
    public readonly MirrorDatabase<MissionVendorProperties> Missions = new();

    public readonly MirrorDatabase<NewsBroadcastProperties> News = new();

    public readonly LocationMarket Market = new();

    public RoomId StartRoom;
}
