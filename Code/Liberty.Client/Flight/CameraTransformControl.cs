using Liberty.Engine.Thorn;

namespace Liberty.Client.Flight;

public class CameraTransformControl : ThornControl
{
    public override void SetPosition(Vector value) => Position = value;

    public override void SetOrientation(Matrix3 value) => Orientation = value;

    public override Vector GetPosition(Vector value) => Position;

    public override Matrix3 GetOrientation(Matrix3 value) => Orientation;

    public Vector Position;
    public Matrix3 Orientation;
}
