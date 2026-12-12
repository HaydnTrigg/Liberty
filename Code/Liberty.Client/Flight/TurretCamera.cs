using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Client.Screens;

namespace Liberty.Client.Flight;

public class TurretCamera : HudCamera
{
    public Vector Offset;
    public float ViewYaw;
    public float Yaw;
    public float ViewPitch;
    public float Pitch;
    public float YawKey;
    public float PitchKey;
    public float KeySpeed;
    public float YawRotateSpeed;
    public float PitchRotateSpeed;
    public float AccelerationSpeed;
    public float ButtonHeldSeconds;

    public TurretCamera()
    {
        Offset = new Vector(0.0f, 5.0f, 25.0f);
        ViewYaw = 0.0f;
        Yaw = 0.0f;
        ViewPitch = 0.0f;
        Pitch = 0.0f;
        YawKey = 0.0f;
        PitchKey = 0.0f;
        KeySpeed = 0.75f;
        YawRotateSpeed = 2.0f;
        PitchRotateSpeed = 1.5f;
        AccelerationSpeed = 5.0f;
        ButtonHeldSeconds = 0.0f;
    }

    public void Load(string? file)
    {
        IniFileReader ini = new();
        if (!ini.Open(file))
        {
            GameLog.Warning($"turret camera file not found '{file}'");
        }
        while (ini.ReadHeader())
        {
            if (ini.IsHeader("Turret"))
            {
                GameLog.Warning($"[Turret] is obsolete in file {file}");
            }
            else if (ini.IsHeader("TurretCamera"))
            {
                while (ini.ReadValue())
                {
                    if (ini.IsValue("tether"))
                    {
                        float z = ini.GetValueFloat(2);
                        float y = ini.GetValueFloat(1);
                        float x = ini.GetValueFloat(0);
                        Offset = new Vector(x, y, z);
                    }
                    else if (ini.IsValue("yaw_rotate_speed"))
                    {
                        YawRotateSpeed = ini.GetValueFloat(0);
                    }
                    else if (ini.IsValue("pitch_rotate_speed"))
                    {
                        PitchRotateSpeed = ini.GetValueFloat(0);
                    }
                    else if (ini.IsValue("accel_speed"))
                    {
                        AccelerationSpeed = ini.GetValueFloat(0);
                    }
                }
            }
        }
    }

    public override bool Activate(global::Liberty.Engine.Cameras.ViewPane? pane)
    {
        ((Event.IHandler)this).Add(UserCommand.LookRotateCameraLeft);
        ((Event.IHandler)this).Add(UserCommand.LookRotateCameraRight);
        ((Event.IHandler)this).Add(UserCommand.LookRotateCameraUp);
        ((Event.IHandler)this).Add(UserCommand.LookRotateCameraDown);
        ((Event.IHandler)this).Add(UserCommand.LookRotateCameraReset);
        return base.Activate(pane);
    }

    public override void SetTarget(SpaceObject? @object)
    {
        ViewYaw = 0.0f;
        ViewPitch = 0.0f;
        Yaw = 0.0f;
        Pitch = 0.0f;
        base.SetTarget(@object);
        Transform view = Transform.Identity;
        ComputeView(ref view, 0.0f);
        SetTransform(view);
    }

    public override void Deactivate()
    {
        ((Event.IHandler)this).RemoveAll();
        base.Deactivate();
    }

    public override void Update(float delta)
    {
        Transform view = Transform.Identity;
        ComputeView(ref view, delta);
        SetTransform(view);
        base.Update(delta);
    }

    public void ComputeView(ref Transform view, float deltaTime)
    {
        SpaceObject? ship = Target.Get();
        if (TargetShip(ship) == null)
        {
            return;
        }

        ref readonly Matrix3 frame = ref ship!.GetOrientation();
        float yawStep = 0.0f;
        float pitchStep = 0.0f;
        if ((Mouse.Buttons & 1) == 1 || Hud.IsHidden())
        {
            ButtonHeldSeconds += (float)FrameTiming.GetDelta();
            if (ButtonHeldSeconds >= 0.25f)
            {
                float centerX = DisplayManager.ScreenWidth * 0.5f;
                float centerY = DisplayManager.ScreenHeight * 0.5f;
                yawStep = (Mouse.Position.X - centerX) / centerX * YawRotateSpeed * deltaTime;
                pitchStep = (Mouse.Position.Y - centerY) / centerY * PitchRotateSpeed * deltaTime;
            }
        }
        else
        {
            ButtonHeldSeconds = 0.0f;
            if (YawKey != 0.0f)
            {
                yawStep = YawRotateSpeed * YawKey * deltaTime;
            }
            if (PitchKey != 0.0f)
            {
                pitchStep = PitchRotateSpeed * PitchKey * deltaTime;
            }
        }

        if (yawStep != 0.0f || pitchStep != 0.0f)
        {
            Yaw += yawStep;
            if (Yaw > 2 * MathConstants.Pi)
            {
                Yaw -= 2 * MathConstants.Pi;
                ViewYaw -= 2 * MathConstants.Pi;
            }
            else if (Yaw < 0.0f)
            {
                Yaw += 2 * MathConstants.Pi;
                ViewYaw += 2 * MathConstants.Pi;
            }

            Pitch += pitchStep;
            if (Pitch > MathConstants.Pi / 3)
            {
                Pitch = MathConstants.Pi / 3;
            }
            else if (Pitch < -MathConstants.Pi / 3)
            {
                Pitch = -MathConstants.Pi / 3;
            }
        }

        float rate = deltaTime * AccelerationSpeed;
        if (rate > 1.0f)
        {
            ViewYaw = Yaw;
            ViewPitch = Pitch;
        }
        else
        {
            ViewYaw += (Yaw - ViewYaw) * rate;
            ViewPitch += (Pitch - ViewPitch) * rate;
        }

        Matrix3 orientation = frame;
        orientation.YRotateRight(-ViewYaw);
        orientation.XRotateRight(-ViewPitch);
        Shake(ref orientation);
        Vector place = orientation * Offset;
        place += ship.GetPosition();
        view = new Transform(orientation, place);
    }

    public override bool Handle(int @event)
    {
        if (NeuroNet.IsUnavailable())
        {
            return false;
        }
        if (base.Handle(@event))
        {
            return true;
        }

        bool down = KeyMap.GetState()!.Down;
        switch (@event)
        {
            case UserCommand.LookRotateCameraLeft:
                YawKey = down ? -KeySpeed : 0.0f;
                break;

            case UserCommand.LookRotateCameraRight:
                YawKey = down ? KeySpeed : 0.0f;
                break;

            case UserCommand.LookRotateCameraUp:
                PitchKey = down ? -KeySpeed : 0.0f;
                break;

            case UserCommand.LookRotateCameraDown:
                PitchKey = down ? KeySpeed : 0.0f;
                break;

            case UserCommand.LookRotateCameraReset:
                ViewYaw = 0.0f;
                ViewPitch = 0.0f;
                Yaw = 0.0f;
                Pitch = 0.0f;
                break;

            default:
                return false;
        }
        return true;
    }

    public override void FilterKeyCommand()
    {
        base.FilterKeyCommand();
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
