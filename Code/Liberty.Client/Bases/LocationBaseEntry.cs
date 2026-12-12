using System.Collections.Generic;

namespace Liberty.Client.Bases;

public class LocationBaseEntry
{
    public BaseData? BaseData;

    public LocationBaseState? State;

    public int ReferenceCount;

    public List<LocationRoomEntry> Rooms = [];
}
