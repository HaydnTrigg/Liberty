namespace Liberty.Client.Bases;

public class ShipDescription
{
    public required Archetype.Ship Ship;
    public Vector Position;
    public Matrix3 Orientation;
    public string? LaunchScript;
    public bool CastsShadow;
    public float FloorHeight;
    public required EquipmentItemList Equipment;

    public ShipDescription() => Orientation = Matrix3.Identity;
}
