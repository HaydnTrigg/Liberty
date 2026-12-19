using System;
using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Client.Screens;
using Liberty.Client.Test;
using Liberty.Engine.Cameras;
using Liberty.Engine.Scene;
using Liberty.Platform;

namespace Liberty.Client.Flight;

public class HudCamera : GameCamera, Event.IHandler
{
    public override bool IsFinished() => Target.Get() == null;

    public override SoundViewMode GetSoundViewMode() => SoundViewMode.Cockpit;

    public override void Delete()
    {
        Event.IHandler.Destruct(this);
        base.Delete();
    }

    public override void SetTarget(SpaceObject? @object)
    {
        Target.CopyFrom(@object);
        ClientGameObject? ship = (ClientGameObject?)Target.Get();
        Hud.SetTarget(ship != null && ship.Kind == ObjectKind.Ship ? ship : null);
    }

    public override bool Activate(ViewPane pane)
    {
        Hud.SetButtonsShown(true);
        KeyMap.ActivateMap("IDR_COCKPIT");
        UserCommand[] events = { UserCommand.Radio, UserCommand.XRotate, UserCommand.XUnrotate, UserCommand.YRotate, UserCommand.YUnrotate, UserCommand.ZRotate,
            UserCommand.ZUnrotate, UserCommand.FireWeapons, UserCommand.TurnShip };
        foreach (UserCommand @event in events)
            ((Event.IHandler)this).Add(@event);
        return base.Activate(pane);
    }

    public override void Deactivate()
    {
        ((Event.IHandler)this).RemoveAll();
        KeyMap.DeactivateMap("IDR_COCKPIT");
        Hud.SetButtonsShown(false);
        base.Deactivate();
    }

    public override void Update(float delta)
    {
        Ship? ship = Ship.Cast((ClientGameObject?)Target.Get());
        if (ship != null)
        {
            if (ship.ControlExclusion.Player)
            {
                if (!FrameTiming.IsSuspended())
                {
                    Mouse.IsEnabled = false;
                    if (!Letterbox.IsOn())
                        Letterbox.Set(1.0f, 3.0f);
                }
            }
            else
            {
                Mouse.IsEnabled = true;
                if (Letterbox.IsOn())
                    Letterbox.Set(0.0f, 3.0f);
            }
        }

        if (s_firing && (ship == null || !KeyMap.IsCommandKeyDown(UserCommand.FireWeapons) || ship.ControlExclusion.Player ||
            WindowManager.NeuroNetDialogOpen))
            s_firing = false;

        Vector aim = TestDriver.GunAim ?? HudTargetableObjects.Required.Aim;
        if (ship != null)
        {
            foreach (GunEquip gun in ship.EquipManager.Equipment(EquipType.Gun))
                gun.SetTargetPoint(aim);
        }

        if (s_firing && ship != null)
        {
            if (s_firingStarted)
            {
                s_firingStarted = false;
                RequiredTarget.FireWeapons(default, 0, aim, Player.ClientId);
            }
            else
            {
                Span<ushort> guns = stackalloc ushort[MaxAimGuns];
                uint count = 0;
                foreach (GunEquip gun in ship.EquipManager.Equipment(EquipType.Gun))
                {
                    if (count < MaxAimGuns && gun.MunitionArchetype().Seeker == Archetype.Munition.SeekerType.None && gun.IsActive())
                        guns[(int)count++] = gun.GetId();
                }
                if (count != 0)
                    RequiredTarget.FireWeapons(guns, count, aim, Player.ClientId);
            }
        }

        UpdateVisited();
        HudWarnings.Update(delta);

        Vector look = s_lookKeysPositive + s_lookKeysNegative;
        if (FastMath.Length(look - s_lastLookKeys) > 0.5f)
            s_lookRamp = 0.0f;
        s_lastLookKeys = look;
        look.X = 1.0f < look.X ? 1.0f : look.X < -1.0f ? -1.0f : look.X;
        look.Y = 1.0f < look.Y ? 1.0f : look.Y < -1.0f ? -1.0f : look.Y;
        look.Z = 1.0f < look.Z ? 1.0f : look.Z < -1.0f ? -1.0f : look.Z;
        if (look.MagnitudeSquared() < 0.01)
            s_lookRamp = 0.0f;
        else
        {
            float ramp = s_lookRamp + LookRampPerSecond * delta;
            s_lookRamp = 1.0f < ramp ? 1.0f : ramp;
        }

        if (Keyboard.IsDown(VirtualKey.Shift))
        {
            SpaceObject? other = null;
            RequiredTarget.GetTarget(ref other);
            if (other != null)
            {
                Vector direction = other.GetPosition() - RequiredTarget.GetPosition();
                direction.Normalize();
                Vector back = -RequiredTarget.GetOrientation().GetK();
                float scale = (float)((1.0 - MathF.Pow(Vector.Dot(back, direction), LookTargetExponent)) * 1.5);
                look *= 1.0f < scale ? 1.0f : scale < 0.1f ? 0.1f : scale;
            }
        }
        else
            look *= s_lookRamp;

        if (!look.Equal(s_lastLook, 0.001f))
        {
            PlayerControls.SetDirection(-look.Y, -look.X, -look.Z);
            s_lastLook = look;
        }
        base.Update(delta);
    }

    public virtual bool Handle(UserCommand @event)
    {
        if (NeuroNet.IsUnavailable())
            return false;

        ShipKeyCommand command = new ShipKeyCommand();
        switch (@event)
        {
            case UserCommand.Radio:
                command.Event = @event;
                break;
            case UserCommand.XRotate:
                s_lookKeysPositive.X = KeyMap.State.Down ? 1.0f : 0.0f;
                break;
            case UserCommand.XUnrotate:
                s_lookKeysNegative.X = KeyMap.State.Down ? -1.0f : 0.0f;
                break;
            case UserCommand.YRotate:
                s_lookKeysPositive.Y = KeyMap.State.Down ? 1.0f : 0.0f;
                break;
            case UserCommand.YUnrotate:
                s_lookKeysNegative.Y = KeyMap.State.Down ? -1.0f : 0.0f;
                break;
            case UserCommand.ZRotate:
                s_lookKeysPositive.Z = KeyMap.State.Down ? 1.0f : 0.0f;
                break;
            case UserCommand.ZUnrotate:
                s_lookKeysNegative.Z = KeyMap.State.Down ? -1.0f : 0.0f;
                break;
            case UserCommand.FireWeapons:
                if (!Mouse.IsArrowCursor())
                {
                    s_firing = KeyMap.State.Down;
                    s_firingStarted = true;
                }
                break;
            case UserCommand.TurnShip:
                Hud.ToggleHidden();
                break;
            default:
                return false;
        }

        if (command.Event == UserCommand.None)
            return false;
        ClientGameObject? @object = (ClientGameObject?)Target.Get();
        if ((@object != null && @object.Kind == ObjectKind.Ship ? (ClientShip)@object : null) is not { } ship)
            return false;
        ship.KeyCommand(command);
        return true;
    }

    public override void Render()
    {
        if (Target.Get() != null)
        {
            RenderOwn();
            if (ClientConfig.IsOptionOn(ConfigOption.Hud))
            {
                OpenGl.Clear(color: false, depth: true);
            }
            RenderHud();
        }
    }

    protected void RenderHud()
    {
        if (Target.Get() != null && ClientConfig.IsOptionOn(ConfigOption.Interface) && ClientConfig.IsOptionOn(ConfigOption.Hud))
        {
            OpenGl.SetCamera(this);
            Hud.Render((float)FrameTiming.GetDelta());
        }
    }

    public void UpdateShake()
    {
        if (ShakeAngle > 0.0f)
        {
            ShakeAngle -= ShakeDecayPerFrame;
            if (ShakeAngle < 0.0001f)
                ShakeAngle = 0.0f;
        }

        if ((ClientShip?)(ClientGameObject?)Target.Get() is { } ship)
        {
            if (ship.HullHit)
            {
                ShakeAngle = HullHitShake;
                ship.HullHit = false;
            }
            if (ship.ShieldHit)
            {
                ShakeAngle = ShakeAngle < ShieldHitShake ? ShieldHitShake : ShakeAngle;
                ship.ShieldHit = false;
            }
            if (ship.JumpState != JumpState.None && ship.JumpEffect != null)
            {
                float jumpShake = ship.JumpEffect.GetShake();
                ShakeAngle = ShakeAngle < jumpShake ? jumpShake : ShakeAngle;
            }
        }
    }

    public void Shake(ref Matrix3 orientation)
    {
        UpdateShake();
        if (ShakeAngle > 0.0f)
        {
            orientation.YRotateLeft(SpaceRandom.Range(-ShakeAngle, ShakeAngle));
            orientation.ZRotateLeft(SpaceRandom.Range(-ShakeAngle, ShakeAngle));
        }
    }

    internal const int MaxAimGuns = 32;
    internal const float SolarQueryRange = 20000.0f;
    internal const float SolarMinSeenRange = 10000.0f;
    internal const float WreckSeenRange = 7000.0f;
    internal const float ZoneRange = 7500.0f;
    internal const float ShakeDecayPerFrame = 0.001f;
    internal const float HullHitShake = 0.02f;
    internal const float ShieldHitShake = 0.005f;
    internal const float LookRampPerSecond = 2.0f;
    internal const float LookTargetExponent = 2.0f;
    internal static float s_visitTimer;
    internal static bool s_firing;
    internal static bool s_firingStarted;
    internal static float s_lookRamp;
    internal static Vector s_lookKeysPositive;
    internal static Vector s_lookKeysNegative;
    internal static Vector s_lastLookKeys;
    internal static Vector s_lastLook;

    internal static void UpdateVisited()
    {
        if (Letterbox.IsOn())
            return;
        s_visitTimer += (float)FrameTiming.GetDelta();
        if (s_visitTimer < 1.0f)
            return;
        s_visitTimer -= 1.0f;

        if (Space.GetPlayer() is not { } player)
            return;
        Vector position = player.GetPosition();

        SpatialPartition<SpaceObject> spatial = ObjectDatabase.Instance.RequireSpatial(ObjectTypeSet.Solars);
        SpatialPartition<SpaceObject>.QueryResult found = new SpatialPartition<SpaceObject>.QueryResult();
        if (spatial.Query(new Geometry.Sphere(position, SolarQueryRange), found) > 0)
        {
            for (uint foundIndex = 0; foundIndex < found.Size(); foundIndex++)
            {
                Solar solar = (Solar)((ClientGameObject)found.Require(foundIndex)).RequiredCommonObject;
                VisitState visit = solar.VisitValue;
                if (visit.HasFlag(VisitState.Seen) || visit.HasFlag(VisitState.Never))
                    continue;
                float radius = solar.GetRadius();
                float distance = (solar.GetPosition() - position).Magnitude() - radius;
                float sevenRadii = radius * 7.0f;
                float seenRange = sevenRadii < SolarMinSeenRange ? SolarMinSeenRange : sevenRadii;
                if (visit.HasFlag(VisitState.Wreck))
                    seenRange = WreckSeenRange;
                if (distance < seenRange)
                    Player.SetVisitedState(solar.GetId().Value, visit | VisitState.Seen, true);
            }
        }

        if (Universe.RequireSystem(Player.System).GetZoneTree() is { } tree)
        {
            SpatialPartition<Universe.Zone>.QueryResult zones = new SpatialPartition<Universe.Zone>.QueryResult();
            if (tree.Query(new Geometry.Sphere(position, ZoneRange), zones) > 0)
            {
                for (uint zoneIndex = 0; zoneIndex < zones.Size(); zoneIndex++)
                {
                    Universe.Zone zone = zones.Require(zoneIndex);
                    VisitState visit = zone.GetVisit();
                    if (!visit.HasFlag(VisitState.Seen) && !visit.HasFlag(VisitState.Never) && zone.InZone(position, ZoneRange))
                        Player.SetVisitedState(zone.GetId(), visit | VisitState.Seen | VisitState.ZoneDescribed | VisitState.Zone, true);
                }
            }
        }

        Ship ship = (Ship)player.RequiredCommonObject;
        float range = HudContactList.DefaultScannerRange;
        if (ship.EquipManager.FindFirst(EquipType.Scanner) is { } scanner)
            range = ((ScannerEquip)scanner).GetRadarRange();
        for (ClientGameObject? @object = ObjectDatabase.First(ObjectKind.Ship); @object != null; @object = @object.Next)
        {
            if (@object.Scanned || @object == player)
                continue;
            Ship other = (Ship)@object.RequiredCommonObject;
            if (other.IsCloaked())
                continue;
            if ((other.GetPosition() - position).MagnitudeSquared() < range * range)
            {
                @object.Scanned = true;
                ReputationGroupId affiliation = default;
                if (Reputation.Vibe.GetAffiliation(other.GetVibe(), ref affiliation, false))
                {
                    VisitState state = default;
                    Player.GetVisitedState(affiliation.Value, ref state);
                    if (!state.HasFlag(VisitState.Seen))
                        Player.SetVisitedState(affiliation.Value, state | VisitState.Faction | VisitState.Seen, true);
                }
            }
        }
    }

    public static float ShakeAngle;

    internal const double CockpitAspect = 1.333;

    internal static void FindCockpit(SpaceObject ship, ref Vector position, ref Matrix3 orientation)
    {
        EngineInstance? part = null;
        HardpointInfo hardpoint = default;
        if (Hierarchy.FindHardpointInParentSpace(ship.GetInstance(), "HpCockpit", ref part, ref hardpoint))
        {
            position = hardpoint.Point;
            orientation = hardpoint.Orientation;
        }
        else
        {
            position = new Vector(0.0f, 0.0f, -4.0f);
            orientation = Matrix3.Identity;
        }
    }

    internal static void CheckAspect(EngineCamera camera)
    {
        float aspect = MathF.Tan(camera.FovX * MathConstants.DegreesToRadians) / MathF.Tan(camera.FovY * MathConstants.DegreesToRadians);
        if (Math.Abs(aspect - CockpitAspect) >= 0.05)
        {
            Log.Warning(System.FormattableString.Invariant($"cockpit aspect ({aspect:F6}) is not PC-compatible?"));
        }
    }

    internal static Ship? TargetShip(SpaceObject? target) => target != null ? Ship.Cast((ClientGameObject)target) : null;

    internal static bool InJumpTunnel(ClientShip ship) => ship.JumpState == JumpState.OutTunnel || ship.JumpState == JumpState.InTunnel;
}
