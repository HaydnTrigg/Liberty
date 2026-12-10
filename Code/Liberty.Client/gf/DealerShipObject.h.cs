
namespace Liberty.Client;

public partial class DealerShipDesc
{
    public Archetype.Ship? ship;
    public Vector position;
    public Matrix3 orientation;
    public bool casts_shadow;
    public float floor_height;
    public EquipDescList? equipment;
}

public partial class DealerShipObject : SupportObject
{
    public override bool is_ambient_lit()
    {
        return false;
    }

    public override int get_instance()
    {
        return instance;
    }

    public int instance = -1;
    public bool casts_shadow;
    public ShipEquipmentModels equipment = new();
}
