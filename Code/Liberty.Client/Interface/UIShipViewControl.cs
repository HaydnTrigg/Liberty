namespace Liberty.Client.Interface;

public class UIShipViewControl : ShipViewControl
{
    public Vector Half = new(0.0f, 0.0f, 0.0f);

    public UIShipViewControl()
    {
    }

    protected override void Destruct()
    {
        base.Destruct();
    }

    public override bool Setup(Window3D? parent, object? argument)
    {
        UIPage.SizeParameters? sizeParameters = (UIPage.SizeParameters?)argument;

        bool result = base.Setup(parent, null);
        if (result)
        {
            if (sizeParameters != null)
            {
                Half = new Vector(sizeParameters.Width * 0.5f, sizeParameters.Height * -0.5f, 0.0f);
            }
            SetRotationSpeed(new Vector(0.0f, 0.0f, 30.0f));
            SetYpr(new Vector(0.0f, 270.0f, 0.0f));
            SetHardpointPosition(new Vector(0.0f, 0.0f, 0.0f));
            SetRectangleColor(s_rectangleColor);
            SetWireColor(s_wireColor);
        }
        return result;
    }

    public override void Place(in Transform transform)
    {
        Transform placed = transform;
        Vector toMiddle = transform.Orientation * Half;
        placed.Translation = transform.Translation + toMiddle;
        base.Place(placed);
        SetViewSize(toMiddle);
    }

    internal static readonly float[] s_rectangleColor = new float[] { 0.529412f, 0.764706f, 0.87451f, 0.486275f };

    internal static readonly float[] s_wireColor = new float[] { 0.529412f, 0.764706f, 0.87451f, 0.486275f };
}
