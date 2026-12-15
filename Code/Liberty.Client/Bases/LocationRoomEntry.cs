namespace Liberty.Client.Bases;

public class LocationRoomEntry
{
    public required RoomData RoomData;

    public LocationRoomState? State;

    public RoomObject? Control;

    public int ReferenceCount;
}
