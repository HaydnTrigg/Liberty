using System;
using System.Collections.Generic;

namespace Liberty.Client.Bases;

public class LocationBaseEntry
{
    public required BaseData BaseData;

    public LocationBaseState? State;

    public int ReferenceCount;

    public List<LocationRoomEntry> Rooms = [];
}
