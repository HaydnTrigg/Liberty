using Liberty.Engine.Thorn;

namespace Liberty.Client.Flight;

public class GameObjectGeoTransformControl : ThornControl
{
    public override void SetPosition(Vector value)
    {
    }

    public override void SetOrientation(Matrix3 value)
    {
    }

    public override Vector GetPosition(Vector value)
    {
        if (Object.Get() is { } watched)
        {
            World.Translation = watched.GetPosition();
        }
        value = Frame.InverseRotateTranslate(World.Translation);
        return value;
    }

    public override Matrix3 GetOrientation(Matrix3 value)
    {
        if (Object.Get() is { } watched)
        {
            World.Orientation = watched.GetOrientation();
        }
        value = Frame.Orientation.Transpose() * World.Orientation;
        return value;
    }

    public readonly Watcher<SpaceObject> Object = new();
    public Transform Frame = Transform.Identity;
    public Transform World = Transform.Identity;

    public virtual void Delete() => Object.Delete();
}
