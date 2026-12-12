using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Client.Screens;
using Liberty.Game.Common.Ai;

namespace Liberty.Client.Flight;

public class ThirdPersonCamera : HudCamera
{
    public Vector CockpitPosition;
    public Matrix3 CockpitOrientation;
    public Vector EyePosition;
    public bool LevelCamera;
    public Vector Offset;
    public Vector ExtraOffset;
    public Matrix3 LastViewOrientation;
    public Vector ViewDirection;
    public float AngularSpeed;
    public Matrix3 TargetOrientation;
    public float AngularAcceleration;
    public float AngularSlerpMultiplier;
    public float HorizontalTurnAngle;
    public float VerticalTurnUpAngle;
    public float VerticalTurnDownAngle;
    public float TurnLookAheadSlerpAmount;
    public float LastSpeed;
    public float DistancePerSpeed;
    public float CatchUpRate;
    public float LaggedSpeed;
    public float LagDistance;
    public float LevelRate;
    public Vector UpDirection;
    public bool ViewKept;

    internal const float PitchYawGain = 0.8f;

    internal static Matrix3 Upright(in Matrix3 orientation, in Vector upAxis)
    {
        Vector zAxis = orientation.GetK();
        Vector xAxis;
        if (global::System.MathF.Abs(Vector.Dot(upAxis, zAxis)) < 0.999)
        {
            xAxis = Vector.Cross(upAxis, zAxis);
            xAxis.Normalize();
        }
        else
        {
            xAxis = orientation.GetI();
        }
        Vector yAxis = Vector.Cross(zAxis, xAxis);
        Matrix3 result = default;
        result.SetI(xAxis);
        result.SetJ(yAxis);
        result.SetK(zAxis);
        return result;
    }

    internal static Matrix3 Facing(in Vector upAxis, in Vector direction, in Matrix3 orientation)
    {
        if (global::System.MathF.Abs(Vector.Dot(upAxis, direction)) >= 0.9999)
        {
            return orientation;
        }
        Vector side = Vector.Cross(direction, upAxis);
        side.Normalize();
        Vector top = Vector.Cross(side, direction);
        top.Normalize();
        Matrix3 result = default;
        result.SetI(side);
        result.SetJ(top);
        result.SetK(-direction);
        return result;
    }

    public ThirdPersonCamera()
    {
        CockpitPosition = new Vector(0.0f, 0.0f, 0.0f);
        CockpitOrientation = Matrix3.Identity;
        Offset = new Vector(0.0f, 7.0f, 60.0f);
        ExtraOffset = new Vector(0.0f, 0.0f, 0.0f);
        LastSpeed = 0.0f;
        LaggedSpeed = 0.0f;
        LagDistance = 0.0f;
        LevelCamera = true;
        DistancePerSpeed = 0.05f;
        CatchUpRate = 40.0f;
        LastViewOrientation = Matrix3.Identity;
        HorizontalTurnAngle = 0.2f;
        VerticalTurnUpAngle = 0.1f;
        VerticalTurnDownAngle = 0.2f;
        TurnLookAheadSlerpAmount = 0.5f;
        UpDirection = new Vector(0.0f, 1.0f, 0.0f);
        LevelRate = 2.0f;
        ViewDirection = new Vector(0.0f, 0.0f, -1.0f);
        AngularSpeed = 0.0f;
        ViewKept = false;
        AngularSlerpMultiplier = 2.0f;
        AngularAcceleration = MathConstants.Pi / 64;
    }

    public void Load(string? file)
    {
        IniFileReader ini = new();
        if (!ini.Open(file))
        {
            GameLog.Warning($"third person cockpit file not found '{file}'");
        }
        while (ini.ReadHeader())
        {
            if (ini.IsHeader("ThirdPerson"))
            {
                GameLog.Warning($"[ThirdPerson] is obsolete in file {file}");
            }
        }

        CheckAspect(this);
    }

    public override bool Activate(global::Liberty.Engine.Cameras.ViewPane? pane)
    {
        ((Event.IHandler)this).Add(UserCommand.ToggleLevelCamera);
        return base.Activate(pane);
    }

    public override void SetTarget(SpaceObject? @object)
    {
        base.SetTarget(@object);
        ExtraOffset = new Vector(0.0f, 0.0f, 0.0f);
        SpaceObject? ship = Target.Get();
        if (ship != null)
        {
            Ship? commonShip = TargetShip(ship);
            if (commonShip != null)
            {
                ArchetypeClient.Ship? clientArchetype = (ArchetypeClient.Ship?)commonShip.GetArchetype()!.ClientObject;
                if (clientArchetype != null)
                {
                    AngularSlerpMultiplier = clientArchetype.CameraAngularSlerpMultiplier;
                    AngularAcceleration = clientArchetype.CameraAngularAcceleration;
                    HorizontalTurnAngle = clientArchetype.CameraHorizontalTurnAngle;
                    VerticalTurnUpAngle = clientArchetype.CameraVerticalTurnUpAngle;
                    VerticalTurnDownAngle = clientArchetype.CameraVerticalTurnDownAngle;
                    TurnLookAheadSlerpAmount = clientArchetype.CameraTurnLookAheadSlerpAmount;
                    Offset = new Vector(0.0f, clientArchetype.CameraOffsetUp, clientArchetype.CameraOffsetBack);
                }
            }

            TargetOrientation = ship.GetOrientation();
            UpDirection = TargetOrientation.GetJ();
            SetTransform(ship.GetTransform());
            FindCockpit(ship, ref CockpitPosition, ref CockpitOrientation);

            Transform view = Transform.Identity;
            ComputeView(ref view, 0.0f, true);
            EyePosition = view.Translation;
            SetTransform(view);
        }
        else
        {
            GameLog.Error("no object linked to third person camera");
        }
        ViewKept = true;
    }

    public override void Update(float delta)
    {
        if (!ViewKept)
        {
            Transform view = Transform.Identity;
            if (ComputeView(ref view, delta, false))
            {
                SetTransform(view);
            }
            else
            {
                GameLog.Warning("third person camera unable to calculate viewer transform, missing linked ship");
            }
        }
        base.Update(delta);
        ViewKept = false;
    }

    public bool ComputeView(ref Transform view, float deltaTime, bool reset)
    {
        if (TargetShip(Target.Get()) == null)
        {
            return false;
        }

        ClientGameObject ship = (ClientGameObject)Target.Get()!;
        ref readonly Matrix3 orientation = ref ship.GetOrientation();
        Matrix3 viewOrientation = orientation;
        Vector position = ship.GetPosition();
        float speed = ship.GetVelocity().Magnitude();
        BehaviorManager? behavior = BehaviorManager.GetOrCreate(ship);
        if (reset)
        {
            LastSpeed = speed;
            LaggedSpeed = speed;
            LagDistance = 0.0f;
            ViewDirection = new Vector(0.0f, 0.0f, -1.0f);
            LastViewOrientation = ship.GetOrientation();
            UpDirection = LastViewOrientation.GetJ();
            if (behavior != null)
            {
                behavior.SetCameraMode(BehaviorManager.CameraView.ThirdPerson);
                behavior.SubmitCameraUp(LastViewOrientation.GetJ());
            }
        }

        float distance = speed * DistancePerSpeed;
        float acceleration = deltaTime > 0.00001f ? (speed - LastSpeed) / deltaTime : 0.0f;
        LagDistance += (speed - LaggedSpeed) * deltaTime;
        if (LagDistance < 0.0f)
        {
            LagDistance = 0.0f;
        }
        float catchUp = (LagDistance * LagDistance * 0.02f + 1.0f) * CatchUpRate;
        if (LagDistance > 0.01 || acceleration > catchUp)
        {
            LaggedSpeed += catchUp * deltaTime;
            float maxLaggedSpeed = LagDistance * 0.04f;
            maxLaggedSpeed = maxLaggedSpeed * maxLaggedSpeed * speed + speed;
            if (LaggedSpeed > maxLaggedSpeed)
            {
                LaggedSpeed = maxLaggedSpeed;
            }
        }
        else
        {
            LaggedSpeed = speed;
        }
        distance += LagDistance;
        Vector eyeOffset = CockpitPosition;
        eyeOffset += Offset + ExtraOffset + new Vector(0.0f, 0.0f, distance);

        if (LevelCamera && behavior != null && behavior.GetCameraLevelStatus())
        {
            if (behavior.GetUserTurningInputState())
            {
                behavior.SubmitCameraUp(LastViewOrientation.GetJ());
                Quaternion from = new Quaternion(Upright(viewOrientation, UpDirection));
                Quaternion toward = new Quaternion(Upright(viewOrientation, LastViewOrientation.GetJ()));
                Matrix3 turned = new Matrix3(Quaternion.Slerp(from, toward, deltaTime * LevelRate));
                viewOrientation = turned;
                UpDirection = turned.GetJ();
            }
            else
            {
                Vector shipUp = behavior.GetShipUpDirection();
                ClientShip clientShip = (ClientShip)ship;
                if (InJumpTunnel(clientShip) && (shipUp.X != 0.0f || shipUp.Y != 1.0f || shipUp.Z != 0.0f))
                {
                    shipUp = new Vector(0.0f, 1.0f, 0.0f);
                    behavior.SetShipUpDirection(new Vector(0.0f, 1.0f, 0.0f));
                }
                Matrix3 level = Upright(viewOrientation, shipUp);
                float tilt = Vector.Dot(shipUp, UpDirection);
                float agreement = Vector.Dot(level.GetJ(), orientation.GetJ());
                if (tilt > -0.99f)
                {
                    if (global::System.MathF.Abs(tilt) < 0.9999f)
                    {
                        Quaternion toward = new Quaternion(level);
                        Quaternion from = new Quaternion(Upright(viewOrientation, UpDirection));
                        if (tilt < 0.0f)
                        {
                            tilt = 0.0f;
                        }
                        level = new Matrix3(Quaternion.Slerp(from, toward, (tilt + 1.0f) * LevelRate * deltaTime * 0.5f));
                        shipUp = level.GetJ();
                    }
                    UpDirection = shipUp;
                    viewOrientation = level;
                    behavior.SubmitCameraUp(level.GetJ());
                }
                else if (agreement > 0.995)
                {
                    UpDirection = shipUp;
                }
            }
        }

        if (reset)
        {
            LastViewOrientation = viewOrientation;
            position += viewOrientation * eyeOffset;
        }
        else
        {
            Quaternion previous = new Quaternion(viewOrientation);
            Vector axis = default;
            ship.GetAxisThrottle(ref axis);
            axis = Matrix3.TransposeMultiply(viewOrientation, axis);
            Matrix3 turn;
            turn = Matrix3.Identity;
            if (axis.X > 0.0f)
            {
                turn.XRotateRight(-(axis.X * VerticalTurnUpAngle));
                turn.YRotateRight(-(axis.Y * HorizontalTurnAngle));
            }
            else
            {
                turn.XRotateRight(-(axis.X * VerticalTurnDownAngle));
                turn.YRotateRight((float)(-(axis.Y * HorizontalTurnAngle) * (global::System.MathF.Abs(axis.X) * PitchYawGain + 1.0)));
            }
            viewOrientation = viewOrientation * turn;

            Matrix3 aim = Facing(viewOrientation.GetJ(), orientation * ViewDirection, viewOrientation);
            Quaternion aimed = new Quaternion(aim);
            Quaternion turned = new Quaternion(viewOrientation);
            float cosine = Vector.Dot(aim.GetK(), viewOrientation.GetK());
            if (cosine < 0.0)
            {
                cosine = 0.0f;
            }
            else if (cosine > 1.0)
            {
                cosine = 1.0f;
            }
            float angle = global::System.MathF.Acos(cosine);
            float spin = (1.0f / deltaTime) * angle;
            if (spin - AngularSpeed > AngularAcceleration)
            {
                spin = AngularAcceleration + AngularSpeed;
            }
            float slerpAmount = 1.0f;
            if (angle > 0.0001)
            {
                slerpAmount = (deltaTime / angle) * spin;
            }
            if (slerpAmount > AngularSlerpMultiplier)
            {
                slerpAmount = AngularSlerpMultiplier;
                spin = (1.0f / deltaTime) * slerpAmount * angle;
            }
            AngularSpeed = spin;
            viewOrientation = new Matrix3(Quaternion.Slerp(aimed, turned, slerpAmount));
            position += viewOrientation * eyeOffset;
            ViewDirection = -Matrix3.TransposeMultiply(orientation, viewOrientation.GetK());
            LastViewOrientation = viewOrientation;
            Quaternion now = new Quaternion(viewOrientation);
            viewOrientation = new Matrix3(Quaternion.Slerp(now, previous, TurnLookAheadSlerpAmount));
        }

        EyePosition = position;
        LastSpeed = speed;
        Shake(ref viewOrientation);
        view.Orientation = viewOrientation;
        view.Translation = EyePosition;
        return true;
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

        if (@event != UserCommand.ToggleLevelCamera)
        {
            return false;
        }
        LevelCamera = !LevelCamera;
        BehaviorManager? behavior = BehaviorManager.GetOrCreate(Target.Get());
        if (behavior != null)
        {
            behavior.UpdateLevelCamera(LevelCamera);
        }
        return true;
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
