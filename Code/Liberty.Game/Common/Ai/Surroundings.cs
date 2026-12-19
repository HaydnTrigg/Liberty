using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace Liberty.Game.Common.Ai;

public class Surroundings
{
    public readonly PilotState Pilot;
    public ushort Scanner;
    public List<ShipInfo> Ships = [];
    private readonly List<Watcher<SpaceObject>> _shipWatchers = [];
    private readonly List<Watcher<SpaceObject>> _obstacles = [];
    private readonly List<(float Distance, ShipInfo Info, SpaceObject Ship)> _found = [];
    private readonly Stack<ShipInfo> _spareShips = new();
    private readonly Stack<Watcher<SpaceObject>> _spareWatchers = new();
    private ShipInfo? _candidate;
    public bool ShipsValid;
    private bool _obstaclesValid;
    private int _goneCount;
    public bool ScanListHeld;
    public float MaxHitPoints;
    public float RecentDamage;
    public DamageTrigger EvadeBreak = new();
    public DamageTrigger EvadeDodgeMore = new();
    public DamageTrigger BrakeReverse = new();
    public DamageTrigger EngineKillFace = new();
    public DamageTrigger Afterburner = new();
    public DamageTrigger Roll = new();
    public DamageTrigger FireGuns = new();
    public DamageTrigger DropMines = new();
    public DamageTrigger FireMissiles = new();
    public DamageTrigger BreakFormation = new();
    public DamageTrigger BreakApartFormation = new();
    public float DamageFade;
    public List<Watcher<SpaceObject>> Missiles = [];
    public Watcher<SpaceObject> ClosestMissile = new();
    public float TimeUntilMissileHit;

    protected virtual void Destruct()
    {
        ClosestMissile.Delete();
        foreach (Watcher<SpaceObject> watcher in Missiles)
        {
            watcher.Delete();
        }
        ForgetShips();
        Forget(_obstacles);
    }

    private Watcher<SpaceObject> Watch(SpaceObject watched)
    {
        if (_spareWatchers.TryPop(out Watcher<SpaceObject>? watcher))
        {
            watcher.Set(watched);
            return watcher;
        }
        return new Watcher<SpaceObject>(watched);
    }

    private void Unwatch(Watcher<SpaceObject> watcher)
    {
        watcher.Clear();
        _spareWatchers.Push(watcher);
    }

    private void Forget(List<Watcher<SpaceObject>> watchers)
    {
        foreach (Watcher<SpaceObject> watcher in watchers)
        {
            Unwatch(watcher);
        }
        watchers.Clear();
    }

    private void ForgetShips()
    {
        Forget(_shipWatchers);
        foreach (ShipInfo ship in Ships)
        {
            _spareShips.Push(ship);
        }
        Ships.Clear();
    }

    private void ForgetDestroyed()
    {
        if (_goneCount == WatchableState.GoneCount)
        {
            return;
        }
        _goneCount = WatchableState.GoneCount;
        for (int index = Ships.Count - 1; index >= 0; index--)
        {
            if (_shipWatchers[index].Get() == null)
            {
                Unwatch(_shipWatchers[index]);
                _shipWatchers.RemoveAt(index);
                _spareShips.Push(Ships[index]);
                Ships.RemoveAt(index);
            }
        }
        for (int index = _obstacles.Count - 1; index >= 0; index--)
        {
            if (_obstacles[index].Get() == null)
            {
                Unwatch(_obstacles[index]);
                _obstacles.RemoveAt(index);
            }
        }
    }

    public void Delete() => Destruct();

    public Surroundings(PilotState pilot)
    {
        Pilot = pilot;
        DamageFade = 0.5f;
        TimeUntilMissileHit = float.MaxValue;
    }

    public void Initialize()
    {
        if (Pilot.RequiredShip.FindEquipment(new Span<ushort>(ref Scanner), 1, EquipType.Scanner) != ObjectResult.Ok)
        {
            return;
        }

        float currentLevel = 0.0f;
        float hullMaximum = 0.0f;
        Pilot.RequiredShip.GetStatus(ref currentLevel, ref hullMaximum);
        float shieldMaximum = 0.0f;
        Pilot.RequiredShip.GetShieldStatus(ref currentLevel, ref shieldMaximum);
        ShipsValid = false;
        ScanListHeld = false;
        MaxHitPoints = shieldMaximum + hullMaximum;
    }

    public void UpdateMissiles()
    {
        ClosestMissile.Set(null);
        bool found = false;
        float closestDistance = float.MaxValue;
        Vector velocity = default;

        for (int index = 0; index < Missiles.Count;)
        {
            SpaceObject? missile = Missiles[index].Get();
            if (missile == null)
            {
                Missiles.RemoveAt(index);
                continue;
            }
            Vector fromMissile = Pilot.OwnShip.GetCenter() - missile.GetPosition();
            if (Vector.Dot(fromMissile, missile.GetVelocity()) > 0.0f)
            {
                float distance = fromMissile.Magnitude();
                if (distance < Pilot.Personality.MissileReaction.EvadeMissileDistance && distance < closestDistance)
                {
                    closestDistance = distance;
                    velocity = missile.GetVelocity();
                    ClosestMissile.Set(missile);
                    found = true;
                }
            }
            ++index;
        }

        if (found)
        {
            Vector ownDirection = TurnHelper.Normalized(Pilot.OwnShip.GetVelocity());
            Vector missileDirection = TurnHelper.Normalized(velocity);
            float cosine = TurnHelper.ClampedDot(ownDirection, missileDirection);
            float time = closestDistance / (velocity.Magnitude() - Pilot.OwnShip.GetVelocity().Magnitude() * cosine);
            if (time < TimeUntilMissileHit && time > 0.0f)
            {
                TimeUntilMissileHit = time;
            }
        }
        else
        {
            TimeUntilMissileHit = float.MaxValue;
        }
    }

    public void Update(float deltaTime)
    {
        UpdateMissiles();
        EvadeBreak.Update(deltaTime, RecentDamage);
        EvadeDodgeMore.Update(deltaTime, RecentDamage);
        BrakeReverse.Update(deltaTime, RecentDamage);
        EngineKillFace.Update(deltaTime, RecentDamage);
        Afterburner.Update(deltaTime, RecentDamage);
        Roll.Update(deltaTime, RecentDamage);
        FireGuns.Update(deltaTime, RecentDamage);
        DropMines.Update(deltaTime, RecentDamage);
        FireMissiles.Update(deltaTime, RecentDamage);
        BreakFormation.Update(deltaTime, RecentDamage);
        BreakApartFormation.Update(deltaTime, RecentDamage);
        if (RecentDamage > 0.0f)
        {
            RecentDamage -= DamageFade * MaxHitPoints * deltaTime;
            if (RecentDamage < 0.0f)
            {
                RecentDamage = 0.0f;
            }
        }
    }

    public void SetPersonality()
    {
        ShipAi.Personality personality = Pilot.Personality;
        EvadeBreak.Set(personality.DamageReaction.EvadeBreakDamageTriggerPercent * MaxHitPoints, 1.0f);
        EvadeDodgeMore.Set(personality.DamageReaction.EvadeDodgeMoreDamageTriggerPercent * MaxHitPoints, 1.0f);
        BrakeReverse.Set(personality.DamageReaction.BrakeReverseDamageTriggerPercent * MaxHitPoints, 1.0f);
        EngineKillFace.Set(personality.DamageReaction.EngineKillFaceDamageTriggerPercent * MaxHitPoints,
            personality.DamageReaction.EngineKillFaceDamageTriggerTime);
        Afterburner.Set(personality.DamageReaction.AfterburnerDamageTriggerPercent * MaxHitPoints,
            personality.DamageReaction.AfterburnerDamageTriggerTime);
        Roll.Set(personality.DamageReaction.RollDamageTriggerPercent * MaxHitPoints, personality.DamageReaction.RollDamageTriggerTime);
        FireGuns.Set(personality.DamageReaction.FireGunsDamageTriggerPercent * MaxHitPoints,
            personality.DamageReaction.FireGunsDamageTriggerTime);
        DropMines.Set(personality.DamageReaction.DropMinesDamageTriggerPercent * MaxHitPoints,
            personality.DamageReaction.DropMinesDamageTriggerTime);
        FireMissiles.Set(personality.DamageReaction.FireMissilesDamageTriggerPercent * MaxHitPoints,
            personality.DamageReaction.FireMissilesDamageTriggerTime);
        BreakFormation.Set(personality.Formation.BreakFormationDamageTriggerPercent * MaxHitPoints,
            personality.Formation.BreakFormationDamageTriggerTime);
        BreakApartFormation.Set(personality.Formation.BreakApartFormationDamageTriggerPercent * MaxHitPoints,
            personality.Formation.BreakApartFormationDamageTriggerTime);
    }

    public SpaceObject? GetDockParent(SpaceObject? planet)
    {
        if (planet == null || TurnHelper.GetObjectType(planet) is not (ObjectType.Moon or ObjectType.Planet))
        {
            return null;
        }

        BaseId @base = BaseId.None;
        planet.GetBase(ref @base);
        SpaceObjectDatabase.Iterator iterator = new SpaceObjectDatabase.Iterator();
        iterator.List = null;
        iterator.Node = null;
        iterator.Types = [ObjectType.DockingRing];
        SpaceObjectDatabase database = Pilot.Manager.RequiredDatabase;
        for (SpaceObject? parent = database.Traverse(iterator); parent != null; parent = database.Traverse(iterator))
        {
            BaseId target = BaseId.None;
            parent.GetDockTarget(ref target);
            if (target == @base)
            {
                return parent;
            }
        }
        return null;
    }

    public SpaceObject? Find(ObjectId objectId)
    {
        if (objectId != ObjectId.None && Pilot.Manager.Database is SpaceObjectDatabase database)
        {
            SpaceObject? found = database.FindObject(objectId);
            if (found != null && found.GetId() == objectId)
            {
                return found;
            }
        }
        return null;
    }

    public bool GetScanList([NotNullWhen(true)] ref ScanList? list, ObjectTypeSet types)
    {
        if (Pilot.Ship.Get() == null)
        {
            return false;
        }
        EquipStatus status = new EquipStatus();
        Pilot.RequiredShip.GetEquipmentStatus(ref status, Scanner);
        if (status.Destroyed)
        {
            return false;
        }
        return Pilot.RequiredShip.GetScanlist(ref list, types, ScanListHeld) == ObjectResult.Ok && list != null;
    }

    public List<ShipInfo> GetShips()
    {
        if (!ShipsValid)
        {
            ShipsValid = true;
            ForgetShips();
            ScanList? list = null;
            if (GetScanList(ref list, s_scanTypes))
            {
                Vector position = Pilot.RequiredShip.GetPosition();
                for (int entryIndex = 0; entryIndex < list.Count; entryIndex++)
                {
                    if (list.Objects[entryIndex].Get() is SpaceObject ship)
                    {
                        ShipInfo shipInfo;
                        if (_spareShips.TryPop(out ShipInfo? spare))
                        {
                            shipInfo = spare;
                            shipInfo.Set(Pilot.Ship.Get(), ship);
                        }
                        else
                        {
                            shipInfo = new ShipInfo(Pilot.Ship.Get(), ship);
                        }
                        if (s_scanTypes.Contains(shipInfo.GetObjectType()))
                        {
                            _found.Add(((ship.GetPosition() - position).MagnitudeSquared(), shipInfo, ship));
                        }
                        else
                        {
                            _spareShips.Push(shipInfo);
                        }
                    }
                }
                _found.Sort((first, second) => first.Distance.CompareTo(second.Distance));
                foreach ((_, ShipInfo shipInfo, SpaceObject ship) in _found)
                {
                    Ships.Add(shipInfo);
                    _shipWatchers.Add(Watch(ship));
                }
                _found.Clear();
            }
        }
        ForgetDestroyed();
        return Ships;
    }

    private List<Watcher<SpaceObject>> GetObstacles()
    {
        if (!_obstaclesValid)
        {
            _obstaclesValid = true;
            Forget(_obstacles);
            ScanList? list = null;
            if (GetScanList(ref list, s_obstacleTypes))
            {
                for (int entryIndex = 0; entryIndex < list.Count; entryIndex++)
                {
                    if (list.Objects[entryIndex].Get() is SpaceObject obstacle)
                    {
                        _obstacles.Add(Watch(obstacle));
                    }
                }
            }
        }
        ForgetDestroyed();
        return _obstacles;
    }

    public void Invalidate()
    {
        ShipsValid = false;
        _obstaclesValid = false;
        ForgetShips();
    }

    public float GetClosestTrailingShip()
    {
        float closest = float.MaxValue;
        foreach (ShipInfo other in Pilot.Surroundings.GetShips())
        {
            if (!other.GetObjectType().IsShip || other.IsPlayer())
            {
                continue;
            }
            SpaceObject? target = other.GetTarget();
            if (target != null && target.GetId() == Pilot.OwnShip.GetId() && TurnHelper.IsClosing(other, Pilot.OwnShip, 0.0f) &&
                other.GetMyAttitude() <= TrailingAttitude)
            {
                Vector ownCenter = Pilot.OwnShip.GetCenter();
                Vector otherCenter = other.GetCenter();
                float length = FastMath.Length(otherCenter - ownCenter);
                closest = length < closest ? length : closest;
            }
        }
        return closest;
    }

    public SpaceObject? FindObstacle(ObjectId ignoredId, ObjectTypeSet types)
    {
        float speed = Pilot.OwnShip.GetSpeed();
        if (speed < 5.0f)
        {
            return null;
        }

        SpaceObject? obstacle = null;
        float closest = 1.0e12f;
        ref readonly Transform transform = ref Pilot.OwnShip.GetTransform();
        ref readonly Vector position = ref transform.Translation;
        float radius = Pilot.OwnShip.GetRadius();
        Vector forward = TurnHelper.GetHeading(Pilot.Ship.Get());
        if (TurnHelper.GetSpeed(Pilot.Ship.Get(), 1.0f, MotionEstimate.ThrustEquipType.Nudge) * 0.5f <= 1.0f)
        {
            return null;
        }

        float time = TurnHelper.GetAccelerationDistance(Pilot.Ship.Get(), 0.0f, MotionEstimate.ThrustEquipType.Nudge) / speed + 6.0f;
        float range = time * speed;
        float rangeSquared = range * range;

        BoxExtents box = default;
        Vector boxMin = default, boxMax = default;
        if (Pilot.RequiredShip.GetArchetypeExtents(ref boxMin, ref boxMax) == ObjectResult.Ok)
        {
            box.LowX = boxMin.X * 1.5f;
            box.LowY = boxMin.Y * 1.5f;
            box.LowZ = boxMin.Z * 1.5f;
            box.HighX = boxMax.X * 1.5f;
            box.HighY = boxMax.Y * 1.5f;
            box.HighZ = boxMax.Z * 1.5f;
        }

        SpaceObject? leader = null;
        Pilot.RequiredShip.GetFormationLeader(ref leader);
        foreach (Watcher<SpaceObject> watcher in GetObstacles())
        {
            if (watcher.Get() is not SpaceObject candidate)
            {
                continue;
            }

            ShipInfo other = _candidate ??= new ShipInfo(Pilot.Ship.Get(), candidate);
            other.Set(Pilot.Ship.Get(), candidate);
            if (!types.Contains(other.GetObjectType()))
            {
                continue;
            }
            Vector toOther = other.GetCenter() - position;
            if (Vector.Dot(toOther, forward) < 0.0f || toOther.MagnitudeSquared() > rangeSquared || other.GetId() == ignoredId ||
                other.GetId() == Pilot.OwnShip.GetId())
            {
                continue;
            }
            if (!s_obstacleTypes.Contains(other.GetObjectType()) || other.GetRadius() > 1000.0f)
            {
                continue;
            }

            float lookAheadTime = time;
            bool compareBoxes = other.GetObjectType() == ObjectType.Asteroid;
            SpaceObject? otherLeader = null;
            other.GetShip().GetFormationLeader(ref otherLeader);
            if (otherLeader != null && leader != null && otherLeader.GetId() == leader.GetId())
            {
                compareBoxes = true;
                lookAheadTime = 0.3f;
            }

            Vector center = other.GetCenter();
            float ahead = lookAheadTime * speed;
            float otherAhead = other.GetSpeed() * lookAheadTime;
            bool hit = false;
            if (compareBoxes)
            {
                Vector otherMin = default, otherMax = default;
                if (other.GetShip().GetArchetypeExtents(ref otherMin, ref otherMax) != ObjectResult.Ok)
                {
                    continue;
                }
                BoxExtents swept = box;
                swept.LowZ -= ahead;
                BoxExtents otherBox = default;
                otherBox.LowX = otherMin.X;
                otherBox.LowY = otherMin.Y;
                otherBox.LowZ = otherMin.Z - otherAhead;
                otherBox.HighX = otherMax.X;
                otherBox.HighY = otherMax.Y;
                otherBox.HighZ = otherMax.Z;
                hit = IntersectionTests.BoxesCollide(transform, swept, other.GetTransform(), otherBox);
            }
            else
            {
                float collisionTime = 0.0f;
                float otherRadius = TurnHelper.GetRadius(other);
                Vector otherEnd = center + other.GetHeading() * otherAhead;
                Vector end = forward * ahead + position;
                hit = TurnHelper.GetCollisionTime(radius, position, end, otherRadius, center, otherEnd, ref collisionTime);
            }

            if (hit)
            {
                float distance = FastMath.Length(center - position);
                if (distance < closest)
                {
                    closest = distance;
                    obstacle = other.GetShip();
                }
            }
        }
        return obstacle;
    }

    public SpaceObject? FindThreat(float range)
    {
        SpaceObject? threat = null;
        float closest = 100000.0f;
        Vector position = TurnHelper.GetCenter(Pilot.Ship.Get());
        foreach (ShipInfo other in GetShips())
        {
            if (!other.GetObjectType().IsShip)
            {
                continue;
            }
            if (other.GetMyAttitude() <= Reputation.HostileReputation &&
                (range < 0.0f || TurnHelper.GetDistance(Pilot.OwnShip, other) < range))
            {
                float distance = TurnHelper.GetDistance(position, other.GetCenter());
                if (distance < closest)
                {
                    closest = distance;
                    threat = other.Ship;
                }
            }
        }
        return threat;
    }

    public bool IsEnemyBehind(float angle, float range)
    {
        foreach (ShipInfo other in GetShips())
        {
            if (!other.GetObjectType().IsShip)
            {
                continue;
            }
            Vector otherCenter = other.GetCenter();
            Vector fromOther = Pilot.OwnShip.GetCenter() - otherCenter;
            float along = Vector.Dot(fromOther, Pilot.OwnShip.GetHeading());
            if (along > 0.0f && fromOther.MagnitudeSquared() < range * range && other.GetVelocity().MagnitudeSquared() > 100.0f &&
                Vector.Dot(other.GetHeading(), Pilot.OwnShip.GetHeading()) > 0.95f &&
                other.GetMyAttitude() <= Reputation.HostileReputation)
            {
                float ratio = along / fromOther.Magnitude();
                float cosine = 1.0f < ratio ? 1.0f : ratio;
                if (MathF.Acos(cosine) <= angle)
                {
                    return true;
                }
            }
        }
        return false;
    }

    public void OnDamage(DamageEvent damageEvent)
    {
        if (damageEvent.Ship == Pilot.OwnShip.GetId() && damageEvent.Cause >= DamageCause.Gun && damageEvent.Cause <= DamageCause.Mine)
        {
            RecentDamage += damageEvent.Amount;
        }
    }

    public void AddMissile(MissileEvent missileEvent)
    {
        Missiles.Add(new Watcher<SpaceObject>(Pilot.Manager.RequiredDatabase.FindObject(missileEvent.Missile)));
    }

    public bool EvadeBreakActive()
    {
        return EvadeBreak.Active;
    }

    public bool EvadeDodgeMoreActive()
    {
        return EvadeDodgeMore.Active;
    }

    public bool EngineKillFaceActive()
    {
        return EngineKillFace.Active;
    }

    public bool RollActive()
    {
        return Roll.Active;
    }

    public bool AfterburnerActive()
    {
        return Afterburner.Active;
    }

    public bool BrakeReverseActive()
    {
        return BrakeReverse.Active;
    }

    public bool IsMissileNear()
    {
        return TimeUntilMissileHit > 0.0f && (IsMissileBreakTime() || IsMissileSlideTime() || IsMissileAfterburnTime());
    }

    public bool IsMissileBreakTime()
    {
        return TimeUntilMissileHit > 0.0f && TimeUntilMissileHit <= Pilot.Personality.MissileReaction.EvadeBreakMissileReactionTime;
    }

    public bool IsMissileSlideTime()
    {
        return TimeUntilMissileHit > 0.0f && TimeUntilMissileHit <= Pilot.Personality.MissileReaction.EvadeSlideMissileReactionTime;
    }

    public bool IsMissileAfterburnTime()
    {
        return TimeUntilMissileHit > 0.0f && TimeUntilMissileHit <= Pilot.Personality.MissileReaction.EvadeAfterburnMissileReactionTime;
    }

    public bool IsMissileBreakFormationTime()
    {
        return TimeUntilMissileHit > 0.0f && TimeUntilMissileHit <= Pilot.Personality.Formation.BreakFormationMissileReactionTime;
    }

    public bool IsMissileBreakApartFormationTime()
    {
        return TimeUntilMissileHit > 0.0f && TimeUntilMissileHit <= Pilot.Personality.Formation.BreakApartFormationMissileReactionTime;
    }

    internal const float TrailingAttitude = -0.2f;

    internal static readonly ObjectTypeSet s_scanTypes = [.. ObjectTypeSet.Ships, .. ObjectTypeSet.Solars];

    internal static readonly ObjectTypeSet s_obstacleTypes = [.. ObjectTypeSet.Ships, ObjectType.Satellite, ObjectType.MissionSatellite, ObjectType.Asteroid];
}
