
namespace Liberty.Client;

public partial class ShipDesc
{
    public Archetype.Ship? ship;
    public Vector position;
    public Matrix3 orientation;
    public string? launch_script;
    public bool casts_shadow;
    public float floor_height;
    public EquipDescList? equipment;
}

public partial class ShipObject : SupportObject
{
    public override bool is_ambient_lit()
    {
        return false;
    }

    public override int get_instance()
    {
        return instance;
    }

    public Archetype.Ship? ship;
    public Vector position;
    public Matrix3 orientation;
    public string? launch_script;
    public bool casts_shadow;
    public EquipDescList? equipment_list;
    public int instance;
    public ShipEquipmentModels equipment = new();
    public EngineEffect[]? engines;
    public EngineSound[]? engine_sounds;
    public EngineSound[]? rumble_sounds;
    public int script_state;
}
