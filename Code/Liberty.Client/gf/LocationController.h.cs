
using System.Collections.Generic;
namespace Liberty.Client;

public partial class LocationRoomEntry
{
    public RoomData? roomData;
    public LocationRoomState? state;
    public RoomObject? control;
    public int refs;
}

public partial class LocationBaseEntry
{
    public BaseData? baseData;
    public LocationBaseState? state;
    public int refs;
    public List<LocationRoomEntry> rooms = [];
}

public partial class LocationController
{
    public List<LocationBaseEntry> bases = [];
    public Dictionary<uint, LocationRoomEntry> room_map = [];
    public Dictionary<uint, LocationBaseEntry> base_map = [];
    public uint @base;
    public uint room;
    public LocationRoomEntry? current;
    public uint pending_location;
    public bool pending_sounds;
    public float elapsed;
    public float delay;
    public uint base_object;
    public bool base_entered;
    public bool changing_location;
    public bool offline;
}

public static partial class Globals
{
    public static LocationController locationController = LocationController_cpp.MakeLocationController();
}
