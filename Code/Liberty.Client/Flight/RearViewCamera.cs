using Liberty.Client.Common;
using Liberty.Client.Interface;

namespace Liberty.Client.Flight;

public class RearViewCamera : HudCamera
{
    public Vector Offset;

    public RearViewCamera()
    {
        Offset = new Vector(0.0f, 5.0f, 20.0f);
    }

    public void Load(string? file)
    {
        IniFileReader ini = new();
        if (!ini.Open(file))
        {
            GameLog.Warning($"rearview camera file not found '{file}'");
        }
        while (ini.ReadHeader())
        {
            if (ini.IsHeader("RearView"))
            {
                GameLog.Warning($"[RearView] is obsolete in file {file}");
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

    public override bool Activate(global::Liberty.Engine.Cameras.ViewPane? pane)
    {
        return base.Activate(pane);
    }

    public override void Deactivate()
    {
        ((Event.IHandler)this).RemoveAll();
        base.Deactivate();
    }

    public override void FilterKeyCommand()
    {
        base.FilterKeyCommand();
    }

    public override void Update(float delta)
    {
        if (TargetShip(Target.Get()) != null)
        {
            Matrix3 orientation = Target.Get()!.GetOrientation();
            orientation.YRotateRight(MathConstants.Pi);
            Shake(ref orientation);
            Vector place = orientation * Offset;
            place += Target.Get()!.GetPosition();
            SetTransform(new Transform(orientation, place));
        }
        base.Update(delta);
    }

    public override void Render(SceneParts parts)
    {
        if (Target.Get() != null)
        {
            RenderOwn(parts);
            if (ClientConfig.IsOptionOn(ConfigOption.Hud))
            {
                OpenGl.Clear(global::Liberty.Graphics.ClearFlags.Depth);
            }
            base.Render(parts);
        }
    }
}
