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

    public ShipDescription()
    {
        Position = new Vector(0.0f, 0.0f, 0.0f);
        Orientation = Matrix3.Identity;
        LaunchScript = null;
        CastsShadow = false;
        FloorHeight = 0.0f;
    }
}
