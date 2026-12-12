using System.Collections.Generic;

namespace Liberty.Game.Common.Ai;

public class Surroundings
{
    public SpaceObjectDatabase? Database;
    public PilotState? Pilot;
    public ushort Scanner;
    public List<ShipInfo> Ships = [];
    public bool ShipsValid;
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
    }

    public void Delete() => Destruct();

    public Surroundings()
    {
        ScanListHeld = false;
        Pilot = null;
        Database = null;
        RecentDamage = 0.0f;
        MaxHitPoints = 0.0f;
        DamageFade = 0.5f;
        TimeUntilMissileHit = float.MaxValue;
    }

    public void Initialize(PilotState? pilot)
    {
        if (pilot == null || pilot.Ship.Get() == null)
        {
            return;
        }
        Pilot = pilot;
        if (Pilot.Ship.Get().FindEquipment(new global::System.Span<ushort>(ref Scanner), 1, EquipType.Scanner) != 0)
        {
            return;
        }

        float currentLevel = 0.0f;
        float hullMaximum = 0.0f;
        Pilot.Ship.Get().GetStatus(ref currentLevel, ref hullMaximum);
        float shieldMaximum = 0.0f;
        Pilot.Ship.Get().GetShieldStatus(ref currentLevel, ref shieldMaximum);
        ShipsValid = false;
        ScanListHeld = false;
        MaxHitPoints = shieldMaximum + hullMaximum;
    }

    public void SetDatabase(SpaceObjectDatabase? database)
    {
        Database = database;
        if (Pilot.Ship.Get() != null && database != null)
        {
            Invalidate();
        }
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
        if (Pilot != null)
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
    }

    public SpaceObject? GetDockParent(SpaceObject? planet)
    {
        if (planet == null || (TurnHelper.GetObjectType(planet) & (ObjectType.Moon | ObjectType.Planet)) == 0)
        {
            return null;
        }

        uint @base = 0;
        planet.GetBase(ref @base);
        SpaceObjectDatabase.Iterator iterator = new SpaceObjectDatabase.Iterator();
        iterator.List = null;
        iterator.Node = null;
        iterator.Types = ObjectType.DockingRing;
        for (SpaceObject? parent = Database.Traverse(iterator); parent != null; parent = Database.Traverse(iterator))
        {
            uint target = 0;
            parent.GetDockTarget(ref target);
            if (target == @base)
            {
                return parent;
            }
        }
        return null;
    }

    public SpaceObject? Find(uint objectId)
    {
        if (objectId != 0 && Database != null)
        {
            SpaceObject? found = Database.FindObject(objectId);
            if (found != null && found.GetId() == objectId)
            {
                return found;
            }
        }
        return null;
    }

    public bool GetScanList(ref ScanList? list, ObjectType types)
    {
        if (Pilot.Ship.Get() == null)
        {
            return false;
        }
        EquipStatus status = new EquipStatus();
        Pilot.Ship.Get().GetEquipmentStatus(status, Scanner);
        if (status.Destroyed)
        {
            return false;
        }
        return Pilot.Ship.Get().GetScanlist(ref list, types, ScanListHeld) == 0;
    }

    public List<ShipInfo> GetShips()
    {
        if (!ScanListHeld)
        {
            Ships.Clear();
        }
        if (!ShipsValid || !ScanListHeld)
        {
            ShipsValid = true;
            ScanList? list = null;
            if (GetScanList(ref list, ScanTypes))
            {
                for (int entryIndex = 0; entryIndex < list.Count; entryIndex++)
                {
                    if (list.Objects[entryIndex].Get() is SpaceObject ship)
                    {
                        ShipInfo shipInfo = new ShipInfo(Pilot.Ship.Get(), ship);
                        if ((shipInfo.GetObjectType() & ScanTypes) != 0)
                        {
                            Ships.Add(shipInfo);
                        }
                    }
                }
            }
        }
        return Ships;
    }

    public void Invalidate()
    {
        ShipsValid = false;
        Ships.Clear();
    }

    public float GetClosestTrailingShip()
    {
        float closest = float.MaxValue;
        foreach (ShipInfo other in Pilot.Surroundings.GetShips())
        {
            if ((other.GetObjectType() & ObjectType.Ships) == 0 || other.IsPlayer())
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

    public SpaceObject? FindObstacle(uint ignoredId, ObjectType types)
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
        if (TurnHelper.GetSpeed(Pilot.Ship.Get(), 1.0f, (int)MotionEstimate.ThrustEquipType.Nudge) * 0.5f <= 1.0f)
        {
            return null;
        }

        float time = TurnHelper.GetAccelerationDistance(Pilot.Ship.Get(), 0.0f, (int)MotionEstimate.ThrustEquipType.Nudge) / speed + 6.0f;
        float range = time * speed;
        float rangeSquared = range * range;

        BoxExtents box = default;
        Vector boxMin = default, boxMax = default;
        if (Pilot.Ship.Get().GetArchetypeExtents(ref boxMin, ref boxMax) == 0)
        {
            box.LowX = boxMin.X * 1.5f;
            box.LowY = boxMin.Y * 1.5f;
            box.LowZ = boxMin.Z * 1.5f;
            box.HighX = boxMax.X * 1.5f;
            box.HighY = boxMax.Y * 1.5f;
            box.HighZ = boxMax.Z * 1.5f;
        }

        SpaceObject? leader = null;
        Pilot.Ship.Get().GetFormationLeader(ref leader);
        ScanList? list = null;
        GetScanList(ref list, ObstacleTypes);
        if (list == null)
        {
            return null;
        }

        for (int entryIndex = 0; entryIndex < list.Count; entryIndex++)
        {
            if (list.Objects[entryIndex].Get() == null)
            {
                continue;
            }

            ShipInfo other = new ShipInfo(Pilot.Ship.Get(), list.Objects[entryIndex].Get());
            if ((other.GetObjectType() & types) == 0)
            {
                continue;
            }
            Vector toOther = other.GetCenter() - position;
            if (Vector.Dot(toOther, forward) < 0.0f || toOther.MagnitudeSquared() > rangeSquared || other.GetId() == ignoredId ||
                other.GetId() == Pilot.OwnShip.GetId())
            {
                continue;
            }
            if ((other.GetObjectType() & ObstacleTypes) == 0 || other.GetRadius() > 1000.0f)
            {
                continue;
            }

            float lookAheadTime = time;
            bool compareBoxes = (other.GetObjectType() & ObjectType.Asteroid) != 0;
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
                if (other.GetShip().GetArchetypeExtents(ref otherMin, ref otherMax) != 0)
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
            if ((other.GetObjectType() & ObjectType.Ships) == 0)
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
            if ((other.GetObjectType() & ObjectType.Ships) == 0)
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
                if (global::System.MathF.Acos(cosine) <= angle)
                {
                    return true;
                }
            }
        }
        return false;
    }

    public void OnDamage(DamageEvent? damageEvent)
    {
        if (damageEvent != null && damageEvent.Ship == Pilot.OwnShip.GetId() && damageEvent.Cause >= 2 && damageEvent.Cause <= 7)
        {
            RecentDamage += damageEvent.Amount;
        }
    }

    public void AddMissile(MissileEvent? missileEvent)
    {
        if (missileEvent != null)
        {
            Missiles.Add(new Watcher<SpaceObject>(Database.FindObject(missileEvent.Missile)));
        }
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

    internal const ObjectType ScanTypes = ObjectType.Ships | ObjectType.Solars;

    internal const ObjectType ObstacleTypes = ObjectType.Ships | ObjectType.Satellite | ObjectType.MissionSatellite | ObjectType.Asteroid;
}
