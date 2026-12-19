using System.Globalization;
using Liberty.Client.Flight;
using Liberty.Game.Common.Ai;
using static Liberty.Client.Test.Autopilot;

namespace Liberty.Client.Test;

public static class CollideRoute
{
    public static readonly TestRoute Route = new() { Name = "collide", Start = Start, Update = Update };
    internal const float Facing = 0.9995f;
    internal const float RayBeyond = 1000.0f;

    public enum Step
    {
        StepFly,
        StepFace,
        StepRam,
    }

    internal static Step s_step;
    internal static Vector s_aim;
    internal static bool s_collided;
    internal static Vector s_lastVelocity;
    internal static Vector s_velocityBefore;
    internal static Vector s_normal;

    internal static Ship? PlayerShip()
    {
        ClientGameObject? player = Space.GetPlayer();
        return player != null ? Ship.Cast(player.Link.CommonObject) : null;
    }

    internal static bool SetDirective(Ship ship, BehaviorType behavior, ShipAi.Operation? operation)
    {
        DirectiveInfo directive = new DirectiveInfo();
        directive.Behavior = behavior;
        directive.FireWeapons = ShipAi.DirectivePriority.HoldFire;
        directive.Kind = DirectiveInfoKind.Behavior;
        return Require(ship.GetBehaviorInterface()).SetCurrentDirective(directive, operation);
    }

    internal static bool FindTarget(Ship ship, ref Vector center)
    {
        Vector position = ship.GetPosition();
        float nearestDistance = 0.0f;
        bool found = false;
        for (ClientGameObject? @object = ObjectDatabase.First(ObjectKind.Solar); @object != null; @object = @object.Next)
        {
            Solar? solar = Solar.Cast(@object.Link.CommonObject);
            Vector min = default;
            Vector max = default;
            if (solar == null || !solar.GetSurfaceExtents(ref min, ref max))
            {
                continue;
            }
            Vector offset = solar.GetPosition() - position;
            float distance = offset.Magnitude();
            if (found && distance >= nearestDistance)
            {
                continue;
            }
            PhysicsSystem.RayHit[] hit = Arrays.New<PhysicsSystem.RayHit>(1);
            Vector end = position + offset * ((distance + RayBeyond) / distance);
            if (PhysicsSystem.FindRayIntersect(solar, position, end, hit) > 0)
            {
                center = solar.GetPosition();
                nearestDistance = distance;
                found = true;
            }
        }
        return found;
    }

    internal static bool ShipCollided(Ship? ship, ref Vector normal)
    {
        foreach (CollisionLog.Contact contact in CollisionLog.Contacts)
        {
            if (contact.FirstRoot == ship || contact.SecondRoot == ship)
            {
                normal = contact.Normal;
                return true;
            }
        }
        return false;
    }

    internal static void Start()
    {
        if (TestDriver.LoadSave())
        {
            TestDriver.Report("save loaded");
        }
    }

    internal static void FaceTarget()
    {
        Ship ship = Require(PlayerShip());
        if (!FindTarget(ship, ref s_aim))
        {
            TestDriver.Finish(false, "no solar with a surface in line");
            return;
        }
        ShipAi.FaceDirective face = new ShipAi.FaceDirective();
        face.FaceType = FaceType.Position;
        face.Target = ObjectId.None;
        face.Position = s_aim;
        face.EngineKill = true;
        if (!SetDirective(ship, BehaviorType.Face, face))
        {
            TestDriver.Finish(false, "the ship did not take the face maneuver");
            return;
        }
        s_step = Step.StepFace;
        TestDriver.Report(string.Create(CultureInfo.InvariantCulture, $"turning to a solar {((double)(s_aim - ship.GetPosition()).Magnitude()):F0} m away"));
    }

    internal static void Update()
    {
        if (s_step == Step.StepFly)
        {
            if (TestDriver.LaunchAndFly())
            {
                FaceTarget();
            }
            return;
        }

        if (PlayerShip() is not { } ship)
        {
            TestDriver.Finish(false, "the ship is gone");
            return;
        }
        Vector velocity = ship.GetVelocity();
        if (s_step == Step.StepFace)
        {
            Vector toAim = s_aim - ship.GetPosition();
            toAim.Normalize();
            if (Vector.Dot(-ship.GetOrientation().GetK(), toAim) > Facing)
            {
                SetDirective(ship, BehaviorType.FreeFlight, null);
                PlayerControls.SetThrottle(1.0f);
                s_lastVelocity = velocity;
                s_step = Step.StepRam;
                TestDriver.Report("facing it, full throttle");
            }
            return;
        }
        Vector hitNormal = default;
        if (ShipCollided(ship, ref hitNormal))
        {
            if (!s_collided)
            {
                TestDriver.Report(string.Create(CultureInfo.InvariantCulture, $"collided at {(double)s_lastVelocity.Magnitude():F1} m/s"));
            }
            s_collided = true;
            s_velocityBefore = s_lastVelocity;
            s_normal = hitNormal;
        }
        s_lastVelocity = velocity;
        if (s_collided && (velocity.Magnitude() < 0.5f * s_velocityBefore.Magnitude() ||
            Vector.Dot(velocity, s_normal) * Vector.Dot(s_velocityBefore, s_normal) < 0.0f))
        {
            TestDriver.Report(string.Create(CultureInfo.InvariantCulture, $"{(double)velocity.Magnitude():F1} m/s after the collision"));
            TestDriver.Finish(true, null);
        }
    }
}
