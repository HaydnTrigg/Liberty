namespace Liberty.Client.Interface;

public class UIWindowObject : WindowObject
{
    public float BoxWidth;

    public float BoxHeight;

    public float Distance;

    public override bool Setup(Window3D? parent, object? argument)
    {
        UIPage.WindowObjectParameters? objectParameters = (UIPage.WindowObjectParameters?)argument;
        if (objectParameters == null)
        {
            return false;
        }

        BoxWidth = objectParameters.Width;
        BoxHeight = objectParameters.Height;
        Distance = objectParameters.Distance;

        if (!Object.Load(objectParameters.File, null, false))
        {
            return false;
        }
        return base.Setup(parent, argument);
    }

    public override void Place(in Transform transform)
    {
        Vector position = transform.Translation;
        Vector center = transform.Orientation * new Vector(BoxWidth * 0.5f, BoxHeight * -0.5f, 0.0f) + position;
        float scale = Distance / position.Z;
        position.Z = Distance;
        position.X = center.X * scale;
        position.Y = center.Y * scale;

        Transform placed = Transform.Identity;
        placed.Translation = position;
        base.Place(placed);
    }

    public override void MoveTo(in Vector position)
    {
        base.MoveTo(position);
        Object.UpdateInstance();
    }
}
