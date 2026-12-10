
namespace Liberty.Client;

public partial class LocationRoomEntry
{
    public RoomData? data;
    public LocationRoomState? state;
    public RoomObject? control;
    public int refs;
}

public partial class LocationBaseEntry
{
    public BaseData? data;
    public LocationBaseState? state;
    public int refs;
    public StdList<LocationRoomEntry> rooms = new(() => new LocationRoomEntry());
}

public partial class LocationController
{
    public StdList<LocationBaseEntry> bases = new(() => new LocationBaseEntry());
    public StdMap<uint, LocationRoomEntry?> room_map = new();
    public StdMap<uint, LocationBaseEntry?> base_map = new();
    public uint @base;
    public uint room;
    public LocationBaseEntry? current_base;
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
