namespace Liberty.Client.Flight;

public class GameObjectGeoTransformControl : GeoTransformControl
{
    public override void SetPosition(Vector value)
    {
    }

    public override void SetOrientation(Matrix3 value)
    {
    }

    public override void GetPosition(ref Vector value)
    {
        SpaceObject? watched = Object.Get();
        if (watched != null)
        {
            World.Translation = watched.GetPosition();
        }
        value = Frame.InverseRotateTranslate(World.Translation);
    }

    public override void GetOrientation(ref Matrix3 value)
    {
        SpaceObject? watched = Object.Get();
        if (watched != null)
        {
            World.Orientation = watched.GetOrientation();
        }
        value = Frame.Orientation.Transpose() * World.Orientation;
    }

    public Watcher<SpaceObject> Object = new();
    public Transform Frame = Transform.Identity;
    public Transform World = Transform.Identity;

    protected virtual void Destruct()
    {
        Object.Delete();
    }

    public void Delete() => Destruct();
}
