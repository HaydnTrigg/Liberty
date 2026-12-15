namespace Liberty.Game.Common.Ai;

public class PathfindManager
{
    public class Box
    {
        public bool GetClosestPoint(in Vector point, ref Vector closest)
        {
            bool outside = false;

            float excessX = global::System.MathF.Abs(point.X) - HalfExtents.X;
            if (excessX >= 0.0f)
            {
                closest.X = (float)global::System.Math.CopySign((double)HalfExtents.X, (double)point.X);
                outside = true;
            }
            else
            {
                closest.X = point.X;
            }

            float excessY = global::System.MathF.Abs(point.Y) - HalfExtents.Y;
            if (excessY >= 0.0f)
            {
                closest.Y = (float)global::System.Math.CopySign((double)HalfExtents.Y, (double)point.Y);
                outside = true;
            }
            else
            {
                closest.Y = point.Y;
            }

            float excessZ = global::System.MathF.Abs(point.Z) - HalfExtents.Z;
            if (excessZ >= 0.0f)
            {
                closest.Z = (float)global::System.Math.CopySign((double)HalfExtents.Z, (double)point.Z);
                outside = true;
            }
            else
            {
                closest.Z = point.Z;
            }

            if (!outside)
            {
                if (excessX >= excessY)
                {
                    if (excessX >= excessZ)
                    {
                        closest.X = (float)global::System.Math.CopySign((double)HalfExtents.X, (double)point.X);
                    }
                    else
                    {
                        closest.Z = (float)global::System.Math.CopySign((double)HalfExtents.Z, (double)point.Z);
                    }
                }
                else if (excessY >= excessZ)
                {
                    closest.Y = (float)global::System.Math.CopySign((double)HalfExtents.Y, (double)point.Y);
                }
                else
                {
                    closest.Z = (float)global::System.Math.CopySign((double)HalfExtents.Z, (double)point.Z);
                }
            }
            return outside;
        }

        public float GetDistanceSquared(in Vector point)
        {
            Vector localPoint = Matrix3.TransposeMultiply(Transform.Orientation, point - Transform.Translation);
            Vector closest = default;
            bool outside = GetClosestPoint(localPoint, ref closest);
            Vector delta = localPoint - closest;
            float distance = delta.MagnitudeSquared();
            if (!outside)
            {
                distance = -distance;
            }
            return distance;
        }

        public bool Contains(in Vector point)
        {
            return GetDistanceSquared(point) < 0.0f;
        }

        public Transform Transform = Transform.Identity;
        public Vector HalfExtents;
    }

    public class Sphere
    {
        public float GetDistance(in Vector point)
        {
            Vector offset = point - Center;
            return offset.Magnitude() - Radius;
        }

        public Vector Center;
        public float Radius;
    }

    public class UserZone
    {
        public UserZoneType Type;
        public int Exclude;
        public PathfindManager.Sphere Sphere = new();
        public PathfindManager.Box Box = new();
        public ObjectId Object;

        public void CopyFrom(UserZone other)
        {
            Type = other.Type;
            Exclude = other.Exclude;
            Sphere.Center = other.Sphere.Center;
            Sphere.Radius = other.Sphere.Radius;
            Box.Transform = other.Box.Transform;
            Box.HalfExtents = other.Box.HalfExtents;
            Object = other.Object;
        }
    }

    public class Segment
    {
        public Segment()
        {
        }

        public Vector Start;
        public Vector Delta;
    }

    public class Capsule
    {
        public Vector GetCenter()
        {
            return Axis.Start + Axis.Delta * 0.5f;
        }

        public float Radius;
        public PathfindManager.Segment Axis = new();

        public void CopyFrom(Capsule other)
        {
            Radius = other.Radius;
            Axis.Start = other.Axis.Start;
            Axis.Delta = other.Axis.Delta;
        }
    }

    public class Avoidance
    {
        public Avoidance()
        {
            Reset();
        }

        public void Reset()
        {
            State = WayRoundState.None;
            Direction = new Vector(0.0f, 0.0f, 0.0f);
            SharpTurn = false;
            InAtmosphere = false;
        }

        public WayRoundState State;
        public Vector Direction;
        public bool SharpTurn;
        public bool InAtmosphere;
    }

    public struct Timer
    {
        public Timer()
        {
            Time = 0.0f;
            Period = 1.0f;
        }

        public void Set(float period)
        {
            Period = period;
            Time = GameRandom.NextSingle() * Period;
        }

        public bool Update(float interval)
        {
            Time += interval;
            if (Time > Period)
            {
                Time = Time % Period;
                return true;
            }
            return false;
        }

        public float Time;
        public float Period;
    }

    public class Goal
    {
        public Goal()
        {
            Mode = SteeringMode.None;
            Object.Set(null);
            Nudge = new Vector(0.0f, 0.0f, 0.0f);
            Point = new Vector(0.0f, 0.0f, 0.0f);
            Throttle = 1.0f;
            Kind = SteeringKind.None;
        }

        public SteeringMode Mode;
        public Watcher<SpaceObject> Object = new();
        public Vector Nudge;
        public Vector Point;
        public float Throttle;
        public SteeringKind Kind;

        protected virtual void Destruct()
        {
            Object.Delete();
        }

        public void Delete() => Destruct();
    }

    public bool IsAvoidingObstacle()
    {
        if (Obstacle == ObjectId.None)
        {
            return false;
        }
        return Avoiding;
    }

    public bool HasUserZone;
    public PathfindManager.UserZone Zone = new();
    public ObjectId Target;
    public PathfindManager.Avoidance WayRound = new();
    public float AvoidTime;
    public Vector AvoidDirection;
    public bool PathValid;
    public Vector Destination;
    public readonly BehaviorManager Owner;
    public ObjectType ShipType;
    public PathfindManager.Timer RaysTimer = new();
    public float StopDistanceFrom300;
    public Vector GoalPosition;
    public PathfindManager.Timer GoalTimer = new();
    public PathfindManager.Goal SteeringGoal = new();
    public bool RampNudge;
    public bool Enabled;
    public ObjectTypeSet ObstacleTypes;
    public bool GiveWay;
    public bool AvoidObstacles;
    public ObjectId Obstacle;
    public bool Avoiding;
    public readonly PathfindRay Rays;

    protected virtual void Destruct()
    {
        SteeringGoal.Delete();
    }

    public void Delete() => Destruct();

    public PathfindManager(BehaviorManager manager)
    {
        HasUserZone = false;
        Obstacle = ObjectId.None;
        Avoiding = false;
        Owner = manager;
        Enabled = true;
        ObstacleTypes = ObjectTypeSet.All;
        GiveWay = true;
        AvoidObstacles = true;
        Target = ObjectId.None;
        StopDistanceFrom300 = 0.0f;
        Owner.RequiredOwner.QueryObjectType(ref ShipType);
        Rays = new PathfindRay(Owner);
        Rays.System = SystemId.None;
        GoalPosition = new Vector(0.0f, 0.0f, 0.0f);
        RaysTimer.Set(0.5f);
        GoalTimer.Set(0.1f);
        RampNudge = false;
        AvoidTime = 0.0f;
        PathValid = false;
        MeasureStopDistance();
        AvoidDirection = new Vector(0.0f, 1.0f, 0.0f);
    }

    public void MeasureStopDistance()
    {
        SpaceObject ship = Owner.RequiredOwner;
        float speed = ship.GetSpeed(1.0f, MotionEstimate.ThrustEquipType.Normal);
        if (speed == -1.0f)
        {
            StopDistanceFrom300 = 0.0f;
        }
        else
        {
            StopDistanceFrom300 = ship.GetDistanceTraveled(0.0f, 300.0f, StopMeasureTime, MotionEstimate.ThrustEquipType.Normal);
        }
    }

    public void Connect(SpaceObjectDatabase? database)
    {
        Rays.System = database != null ? database.RequiredSystem.GetId() : SystemId.None;
    }

    public void SubmitUserZone(PathfindManager.UserZone zone)
    {
        HasUserZone = true;
        Zone.CopyFrom(zone);
    }

    public void ClearUserZone()
    {
        HasUserZone = false;
    }

    public bool InUserZone(in Vector position)
    {
        if (!HasUserZone)
        {
            return true;
        }

        Vector shipCenter = TurnHelper.GetCenter(Owner.RequiredOwner);
        float radiusSquared = Zone.Sphere.Radius * Zone.Sphere.Radius;
        bool inside = false;
        switch (Zone.Type)
        {
            case UserZoneType.Sphere:
                inside = (shipCenter - Zone.Sphere.Center).MagnitudeSquared() < radiusSquared;
                break;

            case UserZoneType.Box:
                inside = Zone.Box.Contains(position);
                break;

            case UserZoneType.ObjectSphere:
            {
                SpaceObjectDatabase? database = Owner.Database;
                if (database == null)
                {
                    return false;
                }
                SpaceObject? zoneObject = database.FindObject(Zone.Object);
                if (zoneObject == null)
                {
                    return false;
                }
                inside = (shipCenter - zoneObject.GetPosition()).MagnitudeSquared() < radiusSquared;
                break;
            }
        }

        return Zone.Exclude != 0 ? !inside : inside;
    }

    public void GetObstacleCapsule(SpaceObject obstacle, PathfindManager.Capsule capsule)
    {
        ref readonly Transform transform = ref obstacle.GetTransform();
        Vector lowCorner = default;
        Vector highCorner = default;
        if (obstacle.GetArchetypeExtents(ref lowCorner, ref highCorner) != ObjectResult.Ok)
        {
            float radius = 0.0f;
            Vector center = default;
            obstacle.GetPhysicalRadius(ref radius, ref center);
            capsule.Axis.Start = center;
            capsule.Axis.Delta = new Vector(0.0f, 1.0f, 0.0f);
            capsule.Radius = radius;

            float atmosphere = 0.0f;
            obstacle.GetAtmosphereRange(ref atmosphere);
            if (atmosphere > radius)
            {
                capsule.Radius = atmosphere;
            }
            return;
        }

        Vector boxCenter = (lowCorner + highCorner) * 0.5f;
        float sizeX = highCorner.X - lowCorner.X;
        float sizeY = highCorner.Y - lowCorner.Y;
        float sizeZ = highCorner.Z - lowCorner.Z;
        if (sizeX > sizeY && sizeX > sizeZ)
        {
            capsule.Axis.Start = new Vector(lowCorner.X, boxCenter.Y, boxCenter.Z);
            capsule.Axis.Delta = new Vector(highCorner.X, boxCenter.Y, boxCenter.Z) - capsule.Axis.Start;
            capsule.Radius = (sizeY < sizeZ ? sizeZ : sizeY) * 0.5f;
        }
        else if (sizeY > sizeX && sizeY > sizeZ)
        {
            capsule.Axis.Start = new Vector(boxCenter.X, lowCorner.Y, boxCenter.Z);
            capsule.Axis.Delta = new Vector(boxCenter.X, highCorner.Y, boxCenter.Z) - capsule.Axis.Start;
            capsule.Radius = (sizeX < sizeZ ? sizeZ : sizeX) * 0.5f;
        }
        else
        {
            capsule.Axis.Start = new Vector(boxCenter.X, boxCenter.Y, lowCorner.Z);
            capsule.Axis.Delta = new Vector(boxCenter.X, boxCenter.Y, highCorner.Z) - capsule.Axis.Start;
            capsule.Radius = (sizeX < sizeY ? sizeY : sizeX) * 0.5f;
        }
        capsule.Axis.Start = transform.RotateTranslate(capsule.Axis.Start);
        capsule.Axis.Delta = transform.Rotate(capsule.Axis.Delta);
    }

    public WayResult GetWayRound(PathfindManager.Capsule capsule, in Vector goal, in Transform shipTransform, ref Vector way, bool facing)
    {
        Vector capsuleCenter = capsule.GetCenter();
        Vector fromCenter = shipTransform.Translation - capsuleCenter;
        fromCenter.Normalize();
        Vector hit = default;
        if (!IntersectionTests.IntersectCapsule(capsuleCenter, fromCenter, capsule, ref hit))
        {
            return WayResult.NoWay;
        }

        Vector toShip = shipTransform.Translation - capsuleCenter;
        float shipDistance = toShip.Magnitude();
        if (shipDistance < 1.0f)
        {
            return WayResult.Clear;
        }
        toShip /= shipDistance;

        Vector toGoal = goal - capsuleCenter;
        float goalDistance = toGoal.Magnitude();
        if (goalDistance < 1.0f)
        {
            return WayResult.Clear;
        }
        toGoal /= goalDistance;

        Vector ahead = goal - shipTransform.Translation;
        float aheadDistance = ahead.Magnitude();
        if (aheadDistance < 1.0f)
        {
            return WayResult.Clear;
        }
        ahead /= aheadDistance;

        if (Vector.Dot(toShip, toGoal) > 0.9f)
        {
            if (!facing || !(Vector.Dot(ahead, -shipTransform.Orientation.GetK()) < 0.85f))
            {
                return WayResult.Clear;
            }
        }

        if (FastMath.Length(shipTransform.Translation - capsuleCenter) > FastMath.Length(hit - capsuleCenter) * 1.2f)
        {
            return WayResult.Outside;
        }

        if (FastMath.Length(goal - shipTransform.Translation) > 100.0f)
        {
            Vector side = RotateToward(toShip, toGoal, 0.3f);
            if (!IntersectionTests.IntersectCapsule(capsuleCenter, side, capsule, ref way))
            {
                return WayResult.NoWay;
            }
        }
        else
        {
            way = goal;
        }
        return WayResult.Found;
    }

    public void UpdateAvoidance(float interval)
    {
        WayResult found = FindPath();
        ref readonly Transform transform = ref Owner.RequiredOwner.GetTransform();
        if (found == WayResult.Found)
        {
            AvoidDirection = WayRound.Direction;
            AvoidTime = AvoidanceDuration;
        }
        else if (found == WayResult.Clear || (AvoidTime -= interval) < 0.0f || !PathValid)
        {
            AvoidTime = 0.0f;
            WayRound.Reset();
        }
        else
        {
            Vector toDestination = Destination - transform.Translation;
            toDestination.Normalize();
            float turnFraction = (AvoidanceDuration - AvoidTime) * (1.0f / AvoidanceDuration);
            WayRound.SharpTurn = false;
            WayRound.State = WayRoundState.TurningBack;
            WayRound.Direction = TurnToward(AvoidDirection, toDestination, turnFraction);
        }
    }

    public WayResult FindPath()
    {
        WayRound.Reset();
        Obstacle = ObjectId.None;
        Avoiding = false;

        Vector destination = GoalPosition;
        Destination = destination;
        BehaviorType behavior = Owner.CurrentBehavior;
        if (behavior == BehaviorType.Formation)
        {
            return WayResult.NothingToAvoid;
        }

        bool freeFlight = global::System.Array.IndexOf(s_freeFlightBehaviors, behavior) != -1;

        ref readonly Transform transform = ref Owner.RequiredOwner.GetTransform();
        if (destination.MagnitudeSquared() < 1.0f)
        {
            if (!freeFlight)
            {
                PathValid = false;
                return WayResult.NothingToAvoid;
            }
            destination = transform.RotateTranslate(new Vector(0.0f, 0.0f, -2000.0f));
        }
        PathValid = true;

        float throttle = 1.0f;
        Owner.RequiredOwner.GetThrottle(ref throttle);
        if (throttle < 0.1f)
        {
            return WayResult.NothingToAvoid;
        }

        ScanList? scan = null;
        Owner.Pilot.Surroundings.GetScanList(ref scan, [ObjectType.BlackHole, ObjectType.Satellite, ObjectType.JumpGate, ObjectType.Station, ObjectType.AirlockGate, ObjectType.JumpHole, ObjectType.WeaponsPlatform, ObjectType.DestroyableDepot, ObjectType.NonTargetable, ObjectType.MissionSatellite]);
        if (scan == null)
        {
            return WayResult.NothingToAvoid;
        }

        SpatialPartition<SpaceObject>.QueryResult nearby = new SpatialPartition<SpaceObject>.QueryResult();
        SpatialPartition<SpaceObject>? spatial = Owner.RequiredDatabase.GetSpatial([ObjectType.Moon, ObjectType.Planet, ObjectType.Sun]);
        if (spatial != null)
        {
            spatial.Query(new Geometry.Sphere(transform.Translation, 20000.0f), nearby);
        }

        float bestDistance = float.MaxValue;
        SpaceObject? bestObstacle = null;
        Capsule bestCapsule = new Capsule();
        for (int pass = 0; pass < 2; pass++)
        {
            uint objectCount = pass == 0 ? (uint)scan.Count : nearby.Count;
            ObjectTypeSet types = pass == 0 ? [ObjectType.BlackHole, ObjectType.Satellite, ObjectType.JumpGate, ObjectType.Station, ObjectType.AirlockGate, ObjectType.JumpHole, ObjectType.WeaponsPlatform, ObjectType.DestroyableDepot, ObjectType.NonTargetable, ObjectType.MissionSatellite] : [ObjectType.Moon, ObjectType.Planet, ObjectType.Sun];
            for (uint objectIndex = 0; objectIndex < objectCount; objectIndex++)
            {
                SpaceObject? candidate = pass == 0 ? scan.Objects[objectIndex].Get() : nearby[objectIndex];
                if (candidate == null)
                {
                    continue;
                }
                ObjectType objectType = ObjectType.None;
                candidate.QueryObjectType(ref objectType);
                if (!types.Contains(objectType))
                {
                    continue;
                }
                bool isPlanetary = objectType.IsPlanetary;

                Capsule capsule = new Capsule();
                GetObstacleCapsule(candidate, capsule);
                if (capsule.Radius < 100.0f || capsule.Radius > 20000.0f)
                {
                    continue;
                }

                float clearance = capsule.Radius * 0.15f;
                float minimumMargin = isPlanetary && freeFlight ? 750.0f : 250.0f;
                float margin = minimumMargin < clearance ? clearance : minimumMargin;
                capsule.Radius += margin;
                capsule.Radius += StopDistanceFrom300 * 0.5f;
                if (IntersectionTests.InCapsule(transform.Translation, capsule))
                {
                    float distanceToDestination = FastMath.Length(capsule.GetCenter() - destination);
                    if (distanceToDestination < bestDistance)
                    {
                        bestDistance = distanceToDestination;
                        bestCapsule.CopyFrom(capsule);
                        bestObstacle = candidate;
                    }
                }
            }
        }

        if (bestObstacle == null)
        {
            return WayResult.NothingToAvoid;
        }

        if (behavior == BehaviorType.Goto && FastMath.Length(bestObstacle.GetPosition() - destination) <= 1.0f)
        {
            return WayResult.NothingToAvoid;
        }

        Obstacle = bestObstacle.GetId();
        Avoiding = true;

        ObjectType obstacleType = ObjectType.None;
        bestObstacle.QueryObjectType(ref obstacleType);
        bool obstacleIsPlanetary = obstacleType.IsPlanetary;
        if (obstacleIsPlanetary)
        {
            float obstacleDistance = FastMath.Length(bestObstacle.GetPosition() - transform.Translation);
            float atmosphere = 0.0f;
            bestObstacle.GetAtmosphereRange(ref atmosphere);
            if (obstacleDistance <= atmosphere)
            {
                WayRound.InAtmosphere = true;
            }

            if (freeFlight)
            {
                SpaceObject? targetObject = null;
                Owner.RequiredOwner.GetTarget(ref targetObject);
                if (targetObject != null)
                {
                    ref readonly Vector targetPosition = ref targetObject.GetPosition();
                    if (FastMath.Length(targetPosition - transform.Translation) > 500.0f)
                    {
                        destination = targetPosition;
                    }
                    else
                    {
                        WayRound.State = WayRoundState.AwayFromPlanet;
                        WayRound.SharpTurn = true;
                        Vector away = bestCapsule.GetCenter() - transform.Translation;
                        away.Normalize();
                        WayRound.Direction = -away;
                        return WayResult.Found;
                    }
                }
            }
        }

        Vector way = default;
        if (IntersectionTests.InCapsule(destination, bestCapsule))
        {
            WayResult result = GetWayRound(bestCapsule, destination, transform, ref way, WayRound.InAtmosphere);
            if (result != WayResult.Found)
            {
                return result;
            }
        }
        else
        {
            if (obstacleIsPlanetary)
            {
                float radius = 0.0f;
                float atmosphere = 0.0f;
                Vector center = default;
                bestObstacle.GetPhysicalRadius(ref radius, ref center);
                bestObstacle.GetAtmosphereRange(ref atmosphere);
                radius = (radius < atmosphere ? atmosphere : radius) + 200.0f;
                Vector direction = destination - transform.Translation;
                direction.Normalize();
                if (!IntersectionTests.IntersectSphere(transform.Translation, direction, center, radius, out _))
                {
                    return WayResult.NothingToAvoid;
                }
            }
            else
            {
                PhysicsSystem.RayHit[] rayHits = Arrays.New<PhysicsSystem.RayHit>(1);
                SimpleObject simple = bestObstacle.RequireCommonObject<SimpleObject>();
                if (PhysicsSystem.FindRayIntersect(simple, transform.Translation, destination, rayHits) == 0)
                {
                    return WayResult.NothingToAvoid;
                }
            }

            WayResult result = GetWayRound(bestCapsule, destination, transform, ref way, false);
            if (result != WayResult.Found)
            {
                return result;
            }
        }

        WayRound.State = WayRoundState.Found;
        WayRound.SharpTurn = false;
        WayRound.Direction = way - transform.Translation;
        WayRound.Direction.Normalize();
        if (Vector.Dot(-transform.Orientation.GetK(), WayRound.Direction) < 0.5f)
        {
            WayRound.SharpTurn = true;
        }
        return WayResult.Found;
    }

    public void SetAvoidance(bool enable)
    {
        AvoidObstacles = enable;
        GiveWay = enable;
        if (!enable)
        {
            if (SteeringGoal.Mode == SteeringMode.GiveWay)
            {
                Owner.Pilot.Thrust.SetNudgeVector(new Vector(0.0f, 0.0f, 0.0f));
            }
            SteeringGoal.Mode = SteeringMode.None;
            SteeringGoal.Object.Set(null);
            SteeringGoal.Nudge = new Vector(0.0f, 0.0f, 0.0f);
            SteeringGoal.Point = new Vector(0.0f, 0.0f, 0.0f);
            SteeringGoal.Throttle = 1.0f;
            SteeringGoal.Kind = SteeringKind.None;
        }
    }

    public void UpdateGoal()
    {
        SteeringGoal.Object.CopyFrom((SpaceObject?)null);
        SteeringGoal.Mode = SteeringMode.None;
        SteeringGoal.Point = new Vector(0.0f, 0.0f, 0.0f);
        SteeringGoal.Nudge = new Vector(0.0f, 0.0f, 0.0f);
        SteeringGoal.Throttle = 1.0f;
        SteeringGoal.Kind = SteeringKind.None;

        SteeringKind kind = SteeringKind.None;
        if (GetSteering(ref SteeringGoal.Point, ref SteeringGoal.Throttle, ref kind))
        {
            SteeringGoal.Object.CopyFrom((SpaceObject?)null);
            SteeringGoal.Mode = SteeringMode.Point;
            SteeringGoal.Kind = kind;
        }
        else if (ShipType is ObjectType.Fighter or ObjectType.Freighter or ObjectType.Transport)
        {
            SpaceObject? giveWayObject = null;
            Vector nudge = default;
            if (FindObjectToGiveWayTo(ref nudge, ref giveWayObject, Target))
            {
                SteeringGoal.Object.CopyFrom(giveWayObject);
                SteeringGoal.Kind = SteeringKind.GiveWay;
                bool cruise = false;
                Owner.RequiredOwner.IsCruiseActive(ref cruise);
                ObjectType type = ObjectType.None;
                if (SteeringGoal.Object.Get() is SpaceObject blocker)
                {
                    blocker.QueryObjectType(ref type);
                }

                RampNudge = !cruise || type.IsShip;
                if (!RampNudge)
                {
                    Owner.Pilot.Thrust.SetNudgeVector(nudge);
                }
                SteeringGoal.Mode = SteeringMode.GiveWay;
                SteeringGoal.Nudge = nudge;
            }
        }
    }

    public void Update(float interval)
    {
        if (!ShipType.IsShip)
        {
            return;
        }

        BehaviorType behavior = Owner.CurrentBehavior;
        if (WithoutPathfinding(behavior))
        {
            Rays.Blockage.Reset();
            WayRound.Reset();
            return;
        }

        SteeringMode previousMode = SteeringGoal.Mode;
        if (GoalTimer.Update(interval))
        {
            UpdateGoal();
        }
        if (SteeringGoal.Mode == SteeringMode.GiveWay)
        {
            if (RampNudge)
            {
                Owner.Pilot.Thrust.RampNudgeVector(SteeringGoal.Nudge, interval);
            }
        }
        else if (previousMode == SteeringMode.GiveWay)
        {
            Owner.Pilot.Thrust.SetNudgeVector(new Vector(0.0f, 0.0f, 0.0f));
        }

        if (Enabled && AvoidObstacles)
        {
            UpdateAvoidance(interval);
            if (RaysTimer.Update(interval))
            {
                Rays.Update(RaysTimer.Period);
                RaysTimer.Period = Rays.IsBlocked() ? 0.1f : 0.5f;
            }
        }
    }

    public bool GetSteering(ref Vector position, ref float throttle, ref SteeringKind kind)
    {
        if (!Enabled || !AvoidObstacles)
        {
            return false;
        }

        SpaceObject ship = Owner.RequiredOwner;
        Vector zoneDirection = default;
        if (GetUserZoneDirection(ref zoneDirection))
        {
            kind = SteeringKind.UserZone;
            position = zoneDirection * 100.0f + ship.GetTransform().Translation;
            return true;
        }

        if (WayRound.State != WayRoundState.None)
        {
            ref readonly Transform transform = ref ship.GetTransform();
            position = WayRound.Direction * 100.0f + transform.Translation;
            throttle = TurnHelper.GetApproachThrottle(ship, position, 0.0f, 0.0f);

            if (WayRound.InAtmosphere && Vector.Dot(-transform.Orientation.GetK(), WayRound.Direction) < 0.93f)
            {
                throttle = 0.0f;
            }
            kind = SteeringKind.WayRound;
            if (position.MagnitudeSquared() > 1.0f)
            {
                return true;
            }
        }
        else
        {
            Vector escape = default;
            ObjectId obstacle = ObjectId.None;
            if (Rays.GetPoint(ref escape, ref obstacle) && obstacle != Target)
            {
                position = escape;
                throttle = Rays.GetThrottle();
                kind = SteeringKind.ProbeRays;
                return true;
            }
            kind = SteeringKind.None;
        }
        return false;
    }

    public bool GetUserZoneDirection(ref Vector direction)
    {
        if (!HasUserZone)
        {
            return false;
        }

        Vector shipCenter = TurnHelper.GetCenter(Owner.RequiredOwner);
        float distance = 0.0f;
        Vector toZone = default;
        switch (Zone.Type)
        {
            case UserZoneType.Box:
            {
                float distanceSquared = Zone.Box.GetDistanceSquared(shipCenter);
                distance = distanceSquared < 0.0f ? -global::System.MathF.Sqrt(-distanceSquared) : global::System.MathF.Sqrt(distanceSquared);
                toZone = Zone.Box.Transform.Translation - shipCenter;
                toZone.Normalize();
                break;
            }

            case UserZoneType.Sphere:
            case UserZoneType.ObjectSphere:
                if (Zone.Type == UserZoneType.ObjectSphere)
                {
                    SpaceObjectDatabase? database = Owner.Database;
                    if (database == null)
                    {
                        return false;
                    }
                    SpaceObject? zoneObject = database.FindObject(Zone.Object);
                    if (zoneObject == null)
                    {
                        return false;
                    }
                    Zone.Sphere.Center = zoneObject.GetPosition();
                }
                distance = Zone.Sphere.GetDistance(shipCenter);
                toZone = Zone.Sphere.Center - shipCenter;
                toZone.Normalize();
                break;

            default:
                break;
        }

        if (Zone.Exclude == 0)
        {
            if (distance > 0.0f)
            {
                direction = toZone;
                return true;
            }
        }
        else if (distance < 0.0f)
        {
            direction = -toZone;
            return true;
        }
        return false;
    }

    public bool GetZoneDirection(ref Vector direction)
    {
        return GetUserZoneDirection(ref direction);
    }

    public bool FindObjectToGiveWayTo(ref Vector awayDirection, ref SpaceObject? giveWayObject, ObjectId ignoredId)
    {
        if (!Enabled || !GiveWay)
        {
            return false;
        }

        PilotState state = Owner.Pilot;
        awayDirection = new Vector(0.0f, 0.0f, 0.0f);
        SpaceObject? obstacle = state.Surroundings.FindObstacle(ignoredId, ObstacleTypes);
        if (obstacle != null)
        {
            awayDirection = TurnHelper.GetAwayDirection(state.OwnShip, obstacle);
            giveWayObject = obstacle;
            return true;
        }

        ObjectId blockerId = ObjectId.None;
        if (Rays.GetDirection(ref awayDirection, ref blockerId))
        {
            giveWayObject = Owner.RequiredDatabase.FindObject(blockerId);
            return true;
        }
        return false;
    }

    public bool IsClear()
    {
        if (Rays.Blockage.Blocked)
        {
            return false;
        }
        return !(WayRound.State != WayRoundState.None && WayRound.SharpTurn);
    }

    internal const float StopMeasureTime = 1000.0f;

    internal const float AvoidanceDuration = 4.0f;

    internal static readonly BehaviorType[] s_freeFlightBehaviors = { BehaviorType.Buzz, BehaviorType.Trail, BehaviorType.Evade, BehaviorType.LargeShip, BehaviorType.Strafe, BehaviorType.DrasticEvade };

    internal static Vector TurnToward(in Vector from, in Vector target, float fraction)
    {
        float cosine = global::System.Math.Clamp(Vector.Dot(from, target), -1.0f, 1.0f);
        if (cosine > 0.999f)
        {
            return target;
        }
        Quaternion rotation = new Quaternion(TurnAxis(from, target), global::System.MathF.Acos(cosine) * fraction);
        return new Matrix3(rotation) * from;
    }

    internal static Vector RotateToward(in Vector vector, in Vector target, float angle)
    {
        if (Vector.Dot(vector, target) > 0.999f)
        {
            return target;
        }
        Quaternion rotation = new Quaternion(TurnAxis(vector, target), angle);
        return new Matrix3(rotation) * vector;
    }

    private static Vector TurnAxis(in Vector from, in Vector target)
    {
        Vector axis = Vector.Cross(from, target);
        if (axis.MagnitudeSquared() > 1e-12f)
        {
            return axis;
        }
        Vector other = global::System.MathF.Abs(from.X) < 0.9f ? new Vector(1.0f, 0.0f, 0.0f) : new Vector(0.0f, 1.0f, 0.0f);
        return Vector.Cross(from, other);
    }

    internal static bool WithoutPathfinding(BehaviorType behavior)
    {
        return behavior == BehaviorType.Idle || behavior == BehaviorType.Launch || behavior == BehaviorType.FreeFlight ||
            behavior == BehaviorType.None;
    }
}
