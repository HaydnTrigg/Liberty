
using System;
namespace Liberty.Client;

public partial class RoomCameraState
{
    public Quaternion orient;
    public Vector pos;
    public float fov;
    public float znear;
    public float zfar;
}

public partial class RoomScriptList
{
    public string?[] names = new string?[16];
    public bool[] loop = new bool[16];
    public int count;
}

public delegate void RoomCameraCallback(bool aborted);

public partial class RoomObject : SupportObject, Event.Handler
{
    public BaseCamera? get_camera()
    {
        return camera;
    }

    public RoomCameraInfo? find_camera(string? name)
    {
        for (int i = 0; i < room_data!.cameras.count(); i++)
        {
            RoomCameraInfo? info = room_data.cameras[i];
            if (string.Equals(name, info!.name, StringComparison.OrdinalIgnoreCase))
            {
                return info;
            }
        }
        return null;
    }

    public int find_character_index(uint key)
    {
        for (int i = 0; i < 64; i++)
        {
            if (characters[i] != null && characters[i]!.properties.get_key() == key)
            {
                return i;
            }
        }
        return -1;
    }

    public int find_character_index(CharacterProperties properties)
    {
        return find_character_index(properties.get_key());
    }

    public int find_free_character_index()
    {
        for (int i = 0; i < 64; i++)
        {
            if (characters[i] == null)
            {
                return i;
            }
        }
        return -1;
    }

    public uint @base;
    public new uint room;
    public RoomData? room_data;
    public int instance;
    public Liberty.Engine.Scene.Animation.ScriptSet? script_set;
    public ModelAnimations animations = new();
    public int[] scripts = new int[32];
    public SceneLight?[] lights = new SceneLight?[128];
    public int light_count;
    public SceneLight?[] active_lights = new SceneLight?[128];
    public int active_light_count;
    public Vector ambient;
    public int single_light;
    public bool use_single_light;
    public BaseCamera? camera;
    public CharacterPlacements character_slots = new();
    public bool behavior_started;
    public bool scripts_started;
    public bool sequence_ended;
    public bool character_selected;
    public CharacterObject?[] characters = new CharacterObject?[64];
    public PropObject?[] props = new PropObject?[128];
    public int prop_count;
    public LightBulb?[] bulbs = new LightBulb?[512];
    public int bulb_count;
    public RoomShips ships = new();
    public RoomScriptList ambient_scripts = new();
    public RoomScriptList ambient_scripts2 = new();
    public RoomScriptList ambient_scripts3 = new();
    public RoomButton?[] buttons = new RoomButton?[128];
    public int button_count;
    public bool moving;
    public float duration;
    public bool skippable_move;
    public float time;
    public RoomCameraState target = new();
    public RoomCameraState start = new();
    public RoomCameraCallback? callback;
    public int track;
}

public partial class RoomShips
{
    public void create_slots(RoomObject? room)
    {
        OwnerVector<ShipPlaceInfo> placements = room!.room_data!.shipPlacements;
        count = placements.count();
        if (ships.Count > count)
        {
            ships.RemoveRange(count, ships.Count - count);
        }
        while (ships.Count < count)
        {
            ships.Add(new RoomShip());
        }
        for (int i = 0; i < count; i++)
        {
            ships[i].init(room, placements[i]);
        }
    }
}
