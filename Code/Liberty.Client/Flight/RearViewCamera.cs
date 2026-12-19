using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Engine.Cameras;

namespace Liberty.Client.Flight;

public class RearViewCamera : HudCamera
{
    public Vector Offset;

    public RearViewCamera() => Offset = new Vector(0.0f, 5.0f, 20.0f);

    public void Load(string file)
    {
        IniFileReader ini = new();
        if (!ini.Open(file))
        {
            Log.Warning($"rearview camera file not found '{file}'");
        }
        while (ini.ReadHeader())
        {
            if (ini.IsHeader("RearView"))
            {
                Log.Warning($"[RearView] is obsolete in file {file}");
            }
            else if (ini.IsHeader("RearViewCamera"))
            {
                while (ini.ReadValue())
                {
                    if (ini.IsValue("view_position"))
                    {
                        float z = ini.GetValueFloat(2);
                        float y = ini.GetValueFloat(1);
                        float x = ini.GetValueFloat(0);
                        Offset = new Vector(x, y, z);
                    }
                }
            }
        }
    }

    public override bool Activate(ViewPane pane) => base.Activate(pane);

    public override void Update(float delta)
    {
        if (TargetShip(Target.Get()) != null)
        {
            Matrix3 orientation = RequiredTarget.GetOrientation();
            orientation.YRotateRight(MathConstants.Pi);
            Shake(ref orientation);
            Vector place = orientation * Offset;
            place += RequiredTarget.GetPosition();
            SetTransform(new Transform(orientation, place));
        }
        base.Update(delta);
    }
}
