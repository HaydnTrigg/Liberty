namespace Liberty.Client.Bases;

public class DealerShipDescription
{
    public required Archetype.Ship Ship;
    public Vector Position;
    public Matrix3 Orientation;
    public bool CastsShadow;
    public float FloorHeight;
    public required EquipmentItemList Equipment;

    public DealerShipDescription() => Orientation = Matrix3.Identity;
}
