namespace Liberty.Client.Flight;

public abstract class GeoTransformControl : global::Liberty.Engine.Thorn.IGeoTransformControl
{
    public abstract void SetPosition(Vector position);

    public abstract void SetOrientation(Matrix3 orientation);

    public abstract void GetPosition(ref Vector position);

    public abstract void GetOrientation(ref Matrix3 orientation);
}
