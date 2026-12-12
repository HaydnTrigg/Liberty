namespace Liberty.Client.Bases;

public class DealerShipDescription
{
    public Archetype.Ship? Ship;
    public Vector Position;
    public Matrix3 Orientation;
    public bool CastsShadow;
    public float FloorHeight;
    public EquipmentItemList? Equipment;

    public DealerShipDescription()
    {
        Ship = null;
        Position = new Vector(0.0f, 0.0f, 0.0f);
        Orientation = Matrix3.Identity;
        CastsShadow = false;
        FloorHeight = 0.0f;
        Equipment = null;
    }
}
