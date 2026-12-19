using System;
using System.Collections.Generic;
using System.Globalization;
using Liberty.Client.Common;
using Liberty.Client.Flight;
using Liberty.Client.Screens;
using Liberty.Game;
using static Liberty.Client.Test.Autopilot;

namespace Liberty.Client.Test;

public static class SolarFireRoute
{
    public static readonly TestRoute Route = new() { Name = "solar-fire", SkipsMenu = true, Start = Start, Update = Update };

    private const double DefaultWatchSeconds = 60.0;

    private const ushort FirstShieldSubObject = 0xFFF0;
    private static ObjectId s_playerId;
    private static bool s_summarised;
    private static float s_radius;

    private sealed class Shot
    {
        public int Number;
        public ObjectId Owner;
        public Vector Start;
        public Vector Velocity;
        public Vector Last;
        public double Fired;
        public float Closest = float.MaxValue;
        public bool CrossedHull;
        public uint CrossedPart;
        public bool Collided;
        public ObjectId CollidedWith;
        public ushort CollidedSubObject;
        public int Collisions;
        public int HullCollisions;
    }

    private static readonly Dictionary<ClientGameObject, Shot> s_flying = new(ReferenceEqualityComparer.Instance);
    private static int s_shotCount;
    private static readonly List<Shot> s_ended = [];
    private static readonly List<(ObjectId Attacker, ObjectId Target, ushort SubObject)> s_munitionHits = [];
    private static readonly PhysicsSystem.RayHit[] s_hits = Arrays.New<PhysicsSystem.RayHit>(8);
    private static double s_watchSeconds;
    private static double s_startTime = -1.0;
    private static int s_collisionsWithPlayer;
    private static int s_untrackedCollisions;

    private static void Start()
    {
        s_watchSeconds = double.TryParse(Environment.GetEnvironmentVariable("LIBERTY_TEST_WATCH"), NumberStyles.Float,
            CultureInfo.InvariantCulture, out double seconds) && seconds > 0 ? seconds : DefaultWatchSeconds;
        ClientMunition.Collided += (munition, other, subObject) =>
        {
            if (other.IsPlayer())
            {
                s_collisionsWithPlayer++;
                if (!s_flying.ContainsKey(munition))
                {
                    s_untrackedCollisions++;
                }
            }
            if (s_flying.TryGetValue(munition, out Shot? shot))
            {
                shot.Collisions++;
                if (other.IsPlayer() && subObject < FirstShieldSubObject)
                {
                    shot.HullCollisions++;
                }
            }
            if (shot != null && !shot.Collided)
            {
                shot.Collided = true;
                shot.CollidedWith = other.GetId();
                shot.CollidedSubObject = subObject;
            }
        };
        TestHooks.MunitionHit += (attacker, target, subObject) => s_munitionHits.Add((attacker, target, subObject));
    }

    private static void Update()
    {
        if (s_startTime >= 0.0 && Space.GetPlayer() == null)
        {
            TestDriver.Report("the player's ship was destroyed");
            Summarise(s_playerId);
            return;
        }
        if (!TestDriver.InControlInSpace())
        {
            return;
        }
        ClientGameObject player = PlayerObject();
        Ship ship = PlayerShip();
        PlayerControls.SetThrottle(0.0f);
        double now = FrameTiming.TotalTime;
        if (s_startTime < 0.0)
        {
            s_playerId = player.GetId();
            s_radius = ship.GetRadius();
            s_startTime = now;
            Vector at = player.GetPosition();
            Matrix3 orientation = player.GetOrientation();
            TestDriver.Report(string.Create(CultureInfo.InvariantCulture,
                $"in space at {at.X:F2} {at.Y:F2} {at.Z:F2} ({ship.GetPosition().X:F2} {ship.GetPosition().Y:F2} {ship.GetPosition().Z:F2} on the common ship), orientation {orientation.M00:F4} {orientation.M01:F4} {orientation.M02:F4} / {orientation.M10:F4} {orientation.M11:F4} {orientation.M12:F4} / {orientation.M20:F4} {orientation.M21:F4} {orientation.M22:F4}, radius {ship.GetRadius():F1} m, archetype {ship.GetArchetype().Nickname.GetString()}"));
        }

        if (now == s_startTime)
        {
            ReportTurrets(ship);
        }
        Track(player.GetId(), ship, now);

        if (now - s_startTime >= s_watchSeconds)
        {
            Summarise(player.GetId());
        }
    }

    private static void ReportTurrets(Ship ship)
    {
        for (ClientGameObject? @object = ObjectDatabase.First(ObjectKind.Solar); @object != null; @object = @object.Next)
        {
            if (Solar.Cast(@object.Link.CommonObject) is not Solar solar)
            {
                continue;
            }
            foreach (GunEquip gun in solar.EquipManager.Equipment(EquipType.Gun))
            {
                Vector origin = gun.GetTurretOrigin();
                float distance = (origin - ship.GetPosition()).Magnitude();
                if (distance < 3000.0f)
                {
                    TestDriver.Report(string.Create(CultureInfo.InvariantCulture,
                        $"turret {gun.GetId()} of {solar.GetId()} at {origin.X:F1} {origin.Y:F1} {origin.Z:F1}, {distance:F1} m from the ship, muzzle velocity {gun.GunArchetype().MuzzleVelocity:F0} m/s"));
                }
            }
        }
    }

    private static void Track(ObjectId playerId, Ship ship, double now)
    {
        Vector center = ship.GetPosition();
        HashSet<ClientGameObject> seen = new(ReferenceEqualityComparer.Instance);
        for (ClientGameObject? @object = ObjectDatabase.First(ObjectKind.Beam); @object != null; @object = @object.Next)
        {
            if (Beam.Cast(@object.Link.CommonObject) is not Beam beam || beam.GetOwner() == playerId)
            {
                continue;
            }
            seen.Add(@object);
            Vector position = beam.GetPosition();
            if (!s_flying.TryGetValue(@object, out Shot? shot))
            {
                shot = new Shot { Number = ++s_shotCount, Owner = beam.GetOwner(), Start = position, Velocity = beam.Velocity, Last = position, Fired = now };
                s_flying.Add(@object, shot);
            }
            Step(shot, ship, center, shot.Last, position);
            shot.Last = position;
        }
        List<ClientGameObject> gone = [];
        foreach ((ClientGameObject @object, Shot _) in s_flying)
        {
            if (!seen.Contains(@object))
            {
                gone.Add(@object);
            }
        }
        gone.Sort((first, second) => s_flying[first].Number.CompareTo(s_flying[second].Number));
        foreach (ClientGameObject @object in gone)
        {
            s_flying.Remove(@object, out Shot? shot);
            Shot ended = shot!;
            s_ended.Add(ended);
            Describe(ended, playerId);
        }
    }

    private static void Step(Shot shot, Ship ship, in Vector center, in Vector from, in Vector to)
    {
        Vector along = to - from;
        float length = along.Magnitude();
        float closest;
        if (length < 0.001f)
        {
            closest = (from - center).Magnitude();
        }
        else
        {
            Vector direction = along * (1.0f / length);
            float t = Math.Clamp(Vector.Dot(center - from, direction), 0.0f, length);
            closest = (from + direction * t - center).Magnitude();
            if (!shot.CrossedHull && closest < ship.GetRadius() * 2.0f && PhysicsSystem.FindRayIntersect(ship, from, to, s_hits) > 0)
            {
                shot.CrossedHull = true;
                shot.CrossedPart = s_hits[0].Part;
            }
        }
        if (closest < shot.Closest)
        {
            shot.Closest = closest;
        }
    }

    private static void Describe(Shot shot, ObjectId playerId)
    {
        string outcome = shot.Collided
            ? (shot.CollidedWith == playerId ? $"hit the player, sub-object {shot.CollidedSubObject}" : $"hit {shot.CollidedWith}")
            : shot.CrossedHull ? $"CROSSED THE HULL (part {shot.CrossedPart:X}) WITHOUT A COLLISION"
            : shot.Closest < s_radius ? "PASSED THROUGH THE SHIP WITHOUT A COLLISION" : "missed";
        outcome += $", {shot.Collisions} collisions ({shot.HullCollisions} on the hull)";
        TestDriver.Report(string.Create(CultureInfo.InvariantCulture,
            $"shot {shot.Number} from {shot.Owner} at {shot.Fired:F2} s, start {shot.Start.X:F1} {shot.Start.Y:F1} {shot.Start.Z:F1}, velocity {shot.Velocity.X:F1} {shot.Velocity.Y:F1} {shot.Velocity.Z:F1}, closest {shot.Closest:F1} m: {outcome}"));
    }

    private static void Summarise(ObjectId playerId)
    {
        if (s_summarised)
        {
            return;
        }
        s_summarised = true;
        int hitPlayer = 0, crossed = 0, passedThrough = 0, missed = 0, hitOther = 0;
        foreach (Shot shot in s_ended)
        {
            if (shot.Collided && shot.CollidedWith == playerId)
            {
                hitPlayer++;
            }
            else if (shot.Collided)
            {
                hitOther++;
            }
            else if (shot.CrossedHull)
            {
                crossed++;
            }
            else if (shot.Closest < s_radius)
            {
                passedThrough++;
            }
            else
            {
                missed++;
            }
        }
        int munitionHits = s_munitionHits.FindAll(hit => hit.Target == playerId).Count;
        TestDriver.Report($"{s_ended.Count} client shots ended: {hitPlayer} hit the player, {crossed} crossed the hull without a collision, {passedThrough} passed within the ship's {s_radius:F1} m radius without a collision, {missed} missed, {hitOther} hit something else; {s_collisionsWithPlayer} client munition collisions with the player ({s_untrackedCollisions} by shots never seen in flight); {munitionHits} munition hits on the player reported to the server");
        SortedDictionary<string, int> byAttacker = [];
        foreach ((ObjectId attacker, ObjectId target, ushort subObject) in s_munitionHits)
        {
            if (target == playerId)
            {
                string key = $"attacker {attacker} sub-object {subObject}";
                byAttacker[key] = byAttacker.GetValueOrDefault(key) + 1;
            }
        }
        foreach ((string key, int count) in byAttacker)
        {
            TestDriver.Report($"  {count} munition hits from {key}");
        }
        if (s_ended.Count == 0)
        {
            TestDriver.Finish(false, "no shots were fired at the player");
            return;
        }
        int through = crossed + passedThrough;
        TestDriver.Finish(through == 0, through == 0 ? null : $"{through} of {s_ended.Count} shots went through the ship without a collision");
    }
}
