namespace Liberty.Client.Bases;

public class DealerShipDescription
{
    public required Archetype.Ship Ship;
    public Vector Position;
    public Matrix3 Orientation;
    public bool CastsShadow;
    public float FloorHeight;
    public required EquipmentItemList Equipment;

    public DealerShipDescription()
    {
        Position = new Vector(0.0f, 0.0f, 0.0f);
        Orientation = Matrix3.Identity;
        CastsShadow = false;
        FloorHeight = 0.0f;
    }
}
