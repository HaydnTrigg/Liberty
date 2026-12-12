using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Client.Screens;
using Liberty.Game.Common.Ai;

namespace Liberty.Client.Flight;

public class FirstPersonCamera : HudCamera
{
    public override void DrawStars()
    {
    }

    public Vector CockpitPosition;
    public Matrix3 CockpitOrientation;
    public Vector CameraPartPosition;
    public Matrix3 CameraPartOrientation;
    public Vector EyePosition;
    public ObjectHandle CockpitModel = new();
    public bool CameraModePending;

    protected override void Destruct()
    {
        CockpitModel.Delete();
        base.Destruct();
    }

    public FirstPersonCamera()
    {
        CockpitPosition = new Vector(0.0f, 0.0f, 0.0f);
        CockpitOrientation = Matrix3.Identity;
        CameraPartPosition = new Vector(0.0f, 0.0f, 0.0f);
        CameraPartOrientation = Matrix3.Identity;
        EyePosition = new Vector(0.0f, 0.0f, 0.0f);
        CameraModePending = true;
    }

    public void Load(string? file)
    {
        IniFileReader ini = new();
        string mesh = "";
        string materials = "";
        if (!ini.Open(file))
        {
            GameLog.Warning($"cockpit file not found '{file}'");
        }
        while (ini.ReadHeader())
        {
            if (ini.IsHeader("Cockpit"))
            {
                while (ini.ReadValue())
                {
                    if (ini.IsValue("mesh"))
                    {
                        mesh = ini.GetValueString() ?? "";
                    }
                    else if (ini.IsValue("material_library"))
                    {
                        materials = ini.GetValueString() ?? "";
                    }
                }
            }
            else if (ini.IsHeader("Camera"))
            {
                GameLog.Warning(
                    $"header [Camera] is no longer supported, found in file ({file})");
            }
        }
        if (mesh.Length != 0)
        {
            CockpitModel.LoadModel(mesh, materials);
        }
        CockpitModel.SetPosition(new Vector(0.0f, 0.0f, 0.0f));
        CockpitModel.UpdateInstance();

        global::System.Runtime.CompilerServices.StrongBox<int> cameraPart = new(-1);
        CompoundInstances.ForEach(CockpitModel.Instance, FindCameraPart, cameraPart);
        if (cameraPart.Value != -1)
        {
            CameraPartOrientation = EngineHost.Engine.GetOrientation(cameraPart.Value);
            CameraPartPosition = EngineHost.Engine.GetPosition(cameraPart.Value);
        }

        CheckAspect(this);
    }

    public override void SetTarget(SpaceObject? @object)
    {
        base.SetTarget(@object);
        SpaceObject? ship = Target.Get();
        if (ship != null)
        {
            SetTransform(ship.GetTransform());
            FindCockpit(ship, ref CockpitPosition, ref CockpitOrientation);

            Matrix3 orientation = Transform.Orientation * CockpitOrientation;
            Vector position = ship.GetPosition();
            position += Transform.Orientation * CockpitPosition;
            position += orientation * CameraPartPosition;
            EyePosition = position;
            SetTransform(new Transform(orientation, position));
        }
        CameraModePending = true;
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

    private static float s_lastForwardSpeed = 0.0f;

    private static float s_sway = 0.0f;

    public override void Update(float delta)
    {
        if (TargetShip(Target.Get()) != null)
        {
            SpaceObject? ship = Target.Get();
            ref readonly Matrix3 orientation = ref ship!.GetOrientation();
            Matrix3 frame = orientation * CockpitOrientation;
            Vector position = ship.GetPosition();
            BehaviorManager? behavior = BehaviorManager.GetOrCreate(ship);
            if (CameraModePending && behavior != null)
            {
                behavior.SetCameraMode(BehaviorManager.CameraView.FirstPerson);
            }
            position += orientation * CockpitPosition;
            EyePosition = position;
            CockpitModel.SetPosition(position);
            CockpitModel.SetOrientation(frame);
            CockpitModel.UpdateInstance();

            Vector velocity = Matrix3.TransposeMultiply(orientation, ship.GetVelocity());
            float acceleration = 0.0f;
            if (delta > 0.0)
            {
                acceleration = (velocity.Z - s_lastForwardSpeed) / delta;
            }
            float targetSway = (float)((1.0 - 1.0 / (global::System.MathF.Abs(acceleration) + 1.0)) * CockpitSwayMax);
            if (acceleration < 0.0f)
            {
                targetSway = -targetSway;
            }
            s_lastForwardSpeed = velocity.Z;
            float step = (float)((targetSway - s_sway) * 0.01);
            float limit = (float)(delta * 3.0);
            if (step < -limit)
            {
                step = -limit;
            }
            else if (step > limit)
            {
                step = limit;
            }
            s_sway += step;

            frame = CockpitModel.GetOrientation();
            position = CockpitModel.GetPosition() + frame * CameraPartPosition;

            Vector turn = Matrix3.TransposeMultiply(orientation, ship.GetAngularVelocity());
            float angle = turn.Y * CockpitRollPerTurnRate;
            if (angle < -CockpitRollMax)
            {
                angle = -CockpitRollMax;
            }
            else if (angle > CockpitRollMax)
            {
                angle = CockpitRollMax;
            }
            Matrix3 roll = OrientationMatrices.FromYawPitchRoll(new Vector(0.0f, 0.0f, angle));

            Vector pivot = new Vector(0.0f, CockpitPivotHeight, 0.0f);
            Vector offset = CameraPartPosition - CameraPartOrientation * pivot;
            Vector eye = roll * (pivot + new Vector(0.0f, 0.0f, -s_sway)) + offset;
            EyePosition = frame * eye + CockpitModel.GetPosition();

            if (PerformanceOptions.FindCallback("cockpit")!.Applied < 0.999)
            {
                EyePosition = position;
                frame = frame * CameraPartOrientation;
            }
            else
            {
                frame = frame * CameraPartOrientation * roll;
            }
            Shake(ref frame);
            SetTransform(new Transform(frame, EyePosition));
        }
        base.Update(delta);
        CameraModePending = false;
    }

    public override bool Handle(int @event)
    {
        if (NeuroNet.IsUnavailable())
        {
            return false;
        }
        return base.Handle(@event);
    }

    public void ReleaseCockpit()
    {
        CockpitModel.Unload();
    }

    public override void FilterKeyCommand()
    {
        base.FilterKeyCommand();
    }

    public override void Render(SceneParts parts)
    {
        if (Target.Get() == null)
        {
            return;
        }

        RenderOwn(parts);
        float shown = PerformanceOptions.FindCallback("cockpit")!.Applied;
        if (shown > 0.999 || ClientConfig.IsOptionOn(ConfigOption.Hud))
        {
            OpenGl.Clear(global::Liberty.Graphics.ClearFlags.Depth);
        }
        DrawStarsFirst();
        if (shown > 0.999)
        {
            float nearClip = ZNear;
            float farClip = ZFar;
            SetClip(CameraDistances.CockpitZNear, CameraDistances.CockpitZFar);
            OpenGl.SetCamera(this);
            ClientShip? player = (ClientShip?)Space.GetPlayer();
            if (player != null && InJumpTunnel(player))
            {
                EngineLight.DisableAll();
                if (player.JumpEffect != null)
                {
                    Rgb? ambient = player.JumpEffect.GetAmbient();
                    if (ambient != null)
                    {
                        EngineLight.SetAmbient(ambient.Value);
                    }
                }
            }
            else
            {
                Vector center = default;
                float radius = CockpitModel.GetBoundingSphere(ref center);
                bool allLightKinds = EffectSystem.GetGenericEffectPerformance() >= 0.999;
                float immersion = 0.0f;
                INebula? nebula = player != null ? player.GetZone(ref immersion) : null;
                CurrentSystem.LightObject(center, radius, this, nebula, immersion, allLightKinds);
            }
            RenderHost.Pipeline.SetDepthRange(0.75f, 1.0f);
            if (CockpitModel.IsValid())
            {
                CockpitModel.DrawInstance(this, global::Liberty.Rendering.Meshes.RenderFlags.DontCullFrustum);
            }
            RenderHost.Pipeline.SetDepthRange(0.0f, 0.75f);
            SetClip(nearClip, farClip);
        }
        base.Render(parts);
        DrawStarsSecond();
    }

    internal const float CockpitSwayMax = 0.3f;
    internal const float CockpitPivotHeight = 1.5f;
    internal const float CockpitRollPerTurnRate = -4.0f;
    internal const float CockpitRollMax = 4.0f;

    internal static void FindCameraPart(int part, object? found)
    {
        string? name = EngineHost.Engine.GetInstancePartName(part).Name;
        if (name == null)
        {
            name = "";
        }
        if (name.IndexOf("cam", global::System.StringComparison.Ordinal) != -1)
        {
            ((global::System.Runtime.CompilerServices.StrongBox<int>)found!).Value = part;
        }
    }
}
