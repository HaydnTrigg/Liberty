namespace Liberty.Client.Flight;

public class CameraTransformControl : GeoTransformControl
{
    public override void SetPosition(Vector value)
    {
        Position = value;
    }

    public override void SetOrientation(Matrix3 value)
    {
        Orientation = value;
    }

    public override void GetPosition(ref Vector value)
    {
        value = Position;
    }

    public override void GetOrientation(ref Matrix3 value)
    {
        value = Orientation;
    }

    public Vector Position;
    public Matrix3 Orientation;
}
