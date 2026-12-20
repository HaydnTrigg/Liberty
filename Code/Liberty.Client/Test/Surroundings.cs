using System;
using System.Collections.Generic;
using System.Globalization;
using Liberty.Client.Common;
using Liberty.Client.Flight;
using Liberty.Client.Screens;
using Liberty.Game.Common.Ai;

namespace Liberty.Client.Test;

internal static class Surroundings
{
    private const float Near = 50.0f;

    private const float Ahead = 5000.0f;

    internal static void Report()
    {
        ClientGameObject? player = Space.GetPlayer();
        Ship? ship = player != null ? Ship.Cast(player.Link.CommonObject) : null;
        if (player == null || ship == null)
        {
            return;
        }
        Vector at = player.GetPosition();
        BehaviorManager? behavior = ship.GetBehaviorInterface();
        string doing = string.Create(CultureInfo.InvariantCulture,
            $"ship at {at.X:F0} {at.Y:F0} {at.Z:F0}, {ship.GetVelocity().Magnitude():F0} m/s, behavior {behavior?.CurrentBehavior}");
        if (behavior?.CurrentBehavior == BehaviorType.Dock && behavior.Dock.Target.Get()?.GetCommonObject() is GameObject target)
        {
            DockBehavior dock = behavior.Dock;
            Vector toEntry = dock.EntryPoint.Position - at;
            float facing = Vector.Dot(-ship.GetOrientation().GetK(), toEntry) / Math.Max(toEntry.Magnitude(), 1.0f);
            doing += string.Create(CultureInfo.InvariantCulture,
                $", dock step {dock.DockState} with {Describe(target, at)}; entry point {toEntry.Magnitude():F0} m away, facing {facing:F2}, steering {behavior.PathfindManager.SteeringGoal.Mode}");
        }
        TestDriver.Report(doing + (ship.ControlExclusion.Player ? ", out of the player's control" : ""));

        foreach (CollisionLog.Contact contact in CollisionLog.Contacts)
        {
            if (contact.Other != null)
            {
                TestDriver.Report($"colliding with {contact.Other}");
            }
        }

        foreach (ObjectKind kind in (ReadOnlySpan<ObjectKind>)[ObjectKind.Ship, ObjectKind.Solar,
            ObjectKind.Guided, ObjectKind.Mine, ObjectKind.Countermeasure, ObjectKind.Loot])
        {
            for (ClientGameObject? @object = ObjectDatabase.First(kind); @object != null; @object = @object.Next)
            {
                if (@object != player && @object.Link.CommonObject is GameObject near &&
                    (@object.GetPosition() - at).Magnitude() - ship.GetRadius() - near.GetRadius() < Near)
                {
                    TestDriver.Report($"near {Describe(near, at)}");
                }
            }
        }

        Vector toward = Autopilot.SystemWaypoint(0) is PlayerWaypoint next ? next.Position - at : -ship.GetOrientation().GetK() * Ahead;
        float length = toward.Magnitude();
        if (length < 1.0f)
        {
            return;
        }
        PhysicsSystem.RayHit[] hits = Arrays.New<PhysicsSystem.RayHit>(16);
        int count = PhysicsSystem.FindRayCollisions(Player.System, at, at + toward * (Math.Min(length, Ahead) / length), hits);
        HashSet<GameObject> seen = [ship];
        for (int hit = 0; hit < count; hit++)
        {
            if (hits[hit].Object is GameObject found && seen.Add(Hierarchy.GetRoot(found) ?? found))
            {
                TestDriver.Report($"in the way: {Describe(Hierarchy.GetRoot(found) ?? found, at)}");
            }
        }
    }

    internal static string Describe(GameObject @object, in Vector from)
    {
        SimpleObject? simple = SimpleObject.Cast(@object);
        string name = "";
        Universe.StarSystem? system = Universe.GetSystem(Player.System);
        Universe.StarSystem.SystemObject entry = new();
        for (int index = 0; simple != null && system != null && index < system.GetObjectCount(); index++)
        {
            if (system.GetObject(index, entry) && ObjectId.FromNickname(entry.Nickname) == simple.GetId())
            {
                name = $" {entry.Nickname}";
                break;
            }
        }
        return string.Create(CultureInfo.InvariantCulture,
            $"{simple?.GetObjectType() ?? ObjectType.None}{name} ({@object.GetArchetype().Nickname.GetString()}, radius {@object.GetRadius():F0} m, {(@object.GetPosition() - from).Magnitude():F0} m away, {@object.GetVelocity().Magnitude():F0} m/s)");
    }
}
