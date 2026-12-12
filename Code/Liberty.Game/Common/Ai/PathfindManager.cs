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
        public int Type;
        public int Exclude;
        public PathfindManager.Sphere Sphere = new();
        public PathfindManager.Box Box = new();
        public uint Object;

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
            State = 3;
            Direction = new Vector(0.0f, 0.0f, 0.0f);
            SharpTurn = false;
            InAtmosphere = false;
        }

        public int State;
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
            Flags = 0;
            Object.Set(null);
            Nudge = new Vector(0.0f, 0.0f, 0.0f);
            Point = new Vector(0.0f, 0.0f, 0.0f);
            Throttle = 1.0f;
            Kind = 0;
        }

        public int Flags;
        public Watcher<SpaceObject> Object = new();
        public Vector Nudge;
        public Vector Point;
        public float Throttle;
        public int Kind;

        protected virtual void Destruct()
        {
            Object.Delete();
        }

        public void Delete() => Destruct();
    }

    public bool IsAvoidingObstacle()
    {
        if (Obstacle == 0)
        {
            return false;
        }
        return Avoiding;
    }

    public bool HasUserZone;
    public PathfindManager.UserZone Zone = new();
    public uint Target;
    public PathfindManager.Avoidance WayRound = new();
    public float AvoidTime;
    public Vector AvoidDirection;
    public bool PathValid;
    public Vector Destination;
    public BehaviorManager? Owner;
    public ObjectType ShipType;
    public PathfindManager.Timer RaysTimer = new();
    public float StopDistanceFrom300;
    public Vector GoalPosition;
    public PathfindManager.Timer GoalTimer = new();
    public PathfindManager.Goal SteeringGoal = new();
    public bool RampNudge;
    public bool Enabled;
    public ObjectType ObstacleTypes;
    public bool GiveWay;
    public bool AvoidObstacles;
    public uint Obstacle;
    public bool Avoiding;
    public PathfindRay Rays = new();

    protected virtual void Destruct()
    {
        SteeringGoal.Delete();
    }

    public void Delete() => Destruct();

    public PathfindManager(BehaviorManager? manager)
    {
        HasUserZone = false;
        Obstacle = 0;
        Avoiding = false;
        Owner = manager;
        Enabled = true;
        ObstacleTypes = ObjectType.All;
        GiveWay = true;
        AvoidObstacles = true;
        Target = 0;
        StopDistanceFrom300 = 0.0f;
        Owner.Owner.Get().QueryObjectType(ref ShipType);
        Rays.Initialize(Owner);
        Rays.System = 0;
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
        SpaceObject? ship = Owner.Owner.Get();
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
        Rays.System = database != null ? database.GetSystem().GetId() : 0;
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

        Vector shipCenter = TurnHelper.GetCenter(Owner.Owner.Get());
        float radiusSquared = Zone.Sphere.Radius * Zone.Sphere.Radius;
        bool inside = false;
        switch (Zone.Type)
        {
            case 0:
                inside = (shipCenter - Zone.Sphere.Center).MagnitudeSquared() < radiusSquared;
                break;

            case 1:
                inside = Zone.Box.Contains(position);
                break;

            case 2:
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

    public void GetObstacleCapsule(SpaceObject? obstacle, PathfindManager.Capsule capsule)
    {
        ref readonly Transform transform = ref obstacle.GetTransform();
        Vector lowCorner = default;
        Vector highCorner = default;
        if (obstacle.GetArchetypeExtents(ref lowCorner, ref highCorner) != 0)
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

    public int GetWayRound(PathfindManager.Capsule capsule, in Vector goal, in Transform shipTransform, ref Vector way, bool facing)
    {
        Vector capsuleCenter = capsule.GetCenter();
        Vector fromCenter = shipTransform.Translation - capsuleCenter;
        fromCenter.Normalize();
        Vector hit = default;
        if (!IntersectionTests.IntersectCapsule(capsuleCenter, fromCenter, capsule, ref hit))
        {
            return 3;
        }

        Vector toShip = shipTransform.Translation - capsuleCenter;
        float shipDistance = toShip.Magnitude();
        if (shipDistance < 1.0f)
        {
            return 1;
        }
        toShip /= shipDistance;

        Vector toGoal = goal - capsuleCenter;
        float goalDistance = toGoal.Magnitude();
        if (goalDistance < 1.0f)
        {
            return 1;
        }
        toGoal /= goalDistance;

        Vector ahead = goal - shipTransform.Translation;
        float aheadDistance = ahead.Magnitude();
        if (aheadDistance < 1.0f)
        {
            return 1;
        }
        ahead /= aheadDistance;

        if (Vector.Dot(toShip, toGoal) > 0.9f)
        {
            if (!facing || !(Vector.Dot(ahead, -shipTransform.Orientation.GetK()) < 0.85f))
            {
                return 1;
            }
        }

        if (FastMath.Length(shipTransform.Translation - capsuleCenter) > FastMath.Length(hit - capsuleCenter) * 1.2f)
        {
            return 2;
        }

        if (FastMath.Length(goal - shipTransform.Translation) > 100.0f)
        {
            Vector side = RotateToward(toShip, toGoal, 0.3f);
            if (!IntersectionTests.IntersectCapsule(capsuleCenter, side, capsule, ref way))
            {
                return 3;
            }
        }
        else
        {
            way = goal;
        }
        return 0;
    }

    public void UpdateAvoidance(float interval)
    {
        int found = FindPath();
        ref readonly Transform transform = ref Owner.Owner.Get().GetTransform();
        if (found == 0)
        {
            AvoidDirection = WayRound.Direction;
            AvoidTime = AvoidanceDuration;
        }
        else if (found == 1 || (AvoidTime -= interval) < 0.0f || !PathValid)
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
            WayRound.State = 2;
            WayRound.Direction = TurnToward(AvoidDirection, toDestination, turnFraction);
        }
    }

    public int FindPath()
    {
        WayRound.Reset();
        Obstacle = 0;
        Avoiding = false;

        Vector destination = GoalPosition;
        Destination = destination;
        int behavior = Owner.CurrentBehavior;
        if (behavior == BehaviorTypes.Formation)
        {
            return 4;
        }

        bool freeFlight = global::System.Array.IndexOf(s_freeFlightBehaviors, behavior) != -1;

        ref readonly Transform transform = ref Owner.Owner.Get().GetTransform();
        if (destination.MagnitudeSquared() < 1.0f)
        {
            if (!freeFlight)
            {
                PathValid = false;
                return 4;
            }
            destination = transform.RotateTranslate(new Vector(0.0f, 0.0f, -2000.0f));
        }
        PathValid = true;

        float throttle = 1.0f;
        Owner.Owner.Get().GetThrottle(ref throttle);
        if (throttle < 0.1f)
        {
            return 4;
        }

        ScanList? scan = null;
        BehaviorManager.GetPilotState(Owner).Surroundings.GetScanList(ref scan, ObjectType.BlackHole | ObjectType.Satellite | ObjectType.JumpGate | ObjectType.Station | ObjectType.AirlockGate | ObjectType.JumpHole | ObjectType.WeaponsPlatform | ObjectType.DestroyableDepot | ObjectType.NonTargetable | ObjectType.MissionSatellite);
        if (scan == null)
        {
            return 4;
        }

        SpatialPartition.QueryResult nearby = new SpatialPartition.QueryResult();
        SpatialPartition? spatial = Owner.Database.GetSpatial(ObjectType.Moon | ObjectType.Planet | ObjectType.Sun);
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
            ObjectType types = pass == 0 ? (ObjectType.BlackHole | ObjectType.Satellite | ObjectType.JumpGate | ObjectType.Station | ObjectType.AirlockGate | ObjectType.JumpHole | ObjectType.WeaponsPlatform | ObjectType.DestroyableDepot | ObjectType.NonTargetable | ObjectType.MissionSatellite) : (ObjectType.Moon | ObjectType.Planet | ObjectType.Sun);
            for (uint objectIndex = 0; objectIndex < objectCount; objectIndex++)
            {
                SpaceObject? candidate = pass == 0 ? scan.Objects[objectIndex].Get() : (SpaceObject?)nearby[objectIndex];
                if (candidate == null)
                {
                    continue;
                }
                ObjectType objectType = ObjectType.None;
                candidate.QueryObjectType(ref objectType);
                if ((objectType & types) == 0)
                {
                    continue;
                }
                bool isPlanetary = (objectType & (ObjectType.Moon | ObjectType.Planet | ObjectType.Sun)) != 0;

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
            return 4;
        }

        if (behavior == BehaviorTypes.Goto && FastMath.Length(bestObstacle.GetPosition() - destination) <= 1.0f)
        {
            return 4;
        }

        Obstacle = bestObstacle.GetId();
        Avoiding = true;

        ObjectType obstacleType = ObjectType.None;
        bestObstacle.QueryObjectType(ref obstacleType);
        bool obstacleIsPlanetary = (obstacleType & (ObjectType.Moon | ObjectType.Planet | ObjectType.Sun)) != 0;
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
                Owner.Owner.Get().GetTarget(ref targetObject);
                if (targetObject != null)
                {
                    ref readonly Vector targetPosition = ref targetObject.GetPosition();
                    if (FastMath.Length(targetPosition - transform.Translation) > 500.0f)
                    {
                        destination = targetPosition;
                    }
                    else
                    {
                        WayRound.State = 1;
                        WayRound.SharpTurn = true;
                        Vector away = bestCapsule.GetCenter() - transform.Translation;
                        away.Normalize();
                        WayRound.Direction = -away;
                        return 0;
                    }
                }
            }
        }

        Vector way = default;
        if (IntersectionTests.InCapsule(destination, bestCapsule))
        {
            int result = GetWayRound(bestCapsule, destination, transform, ref way, WayRound.InAtmosphere);
            if (result != 0)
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
                    return 4;
                }
            }
            else
            {
                PhysicsSystem.RayHit[] rayHits = Arrays.New<PhysicsSystem.RayHit>(1);
                SimpleObject? simple = SimpleObject.Cast(bestObstacle.GetCommonObject());
                if (PhysicsSystem.FindRayIntersect(simple, transform.Translation, destination, rayHits) == 0)
                {
                    return 4;
                }
            }

            int result = GetWayRound(bestCapsule, destination, transform, ref way, false);
            if (result != 0)
            {
                return result;
            }
        }

        WayRound.State = 0;
        WayRound.SharpTurn = false;
        WayRound.Direction = way - transform.Translation;
        WayRound.Direction.Normalize();
        if (Vector.Dot(-transform.Orientation.GetK(), WayRound.Direction) < 0.5f)
        {
            WayRound.SharpTurn = true;
        }
        return 0;
    }

    public void SetAvoidance(bool enable, int switches)
    {
        if ((switches & 2) != 0)
        {
            AvoidObstacles = enable;
        }
        if ((switches & 1) != 0)
        {
            GiveWay = enable;
        }
        if (!enable)
        {
            if ((switches & 1) != 0 && (SteeringGoal.Flags & 1) != 0)
            {
                BehaviorManager.GetPilotState(Owner).Thrust.SetNudgeVector(new Vector(0.0f, 0.0f, 0.0f));
            }
            SteeringGoal.Flags = 0;
            SteeringGoal.Object.Set(null);
            SteeringGoal.Nudge = new Vector(0.0f, 0.0f, 0.0f);
            SteeringGoal.Point = new Vector(0.0f, 0.0f, 0.0f);
            SteeringGoal.Throttle = 1.0f;
            SteeringGoal.Kind = 0;
        }
    }

    public void UpdateGoal()
    {
        SteeringGoal.Object.CopyFrom((SpaceObject?)null);
        SteeringGoal.Flags = 0;
        SteeringGoal.Point = new Vector(0.0f, 0.0f, 0.0f);
        SteeringGoal.Nudge = new Vector(0.0f, 0.0f, 0.0f);
        SteeringGoal.Throttle = 1.0f;
        SteeringGoal.Kind = 0;

        int kind = 0;
        if (GetSteering(ref SteeringGoal.Point, ref SteeringGoal.Throttle, ref kind) == 0)
        {
            SteeringGoal.Object.CopyFrom((SpaceObject?)null);
            SteeringGoal.Flags = 2;
            SteeringGoal.Kind = kind;
        }
        else if ((ShipType & (ObjectType.Fighter | ObjectType.Freighter | ObjectType.Transport)) != 0)
        {
            SpaceObject? giveWayObject = null;
            Vector nudge = default;
            if (FindObjectToGiveWayTo(ref nudge, ref giveWayObject, Target) == 0)
            {
                SteeringGoal.Object.CopyFrom(giveWayObject);
                SteeringGoal.Kind = 4;
                bool cruise = false;
                Owner.Owner.Get().IsCruiseActive(ref cruise);
                ObjectType type = ObjectType.None;
                if (SteeringGoal.Object.Get() != null)
                {
                    SteeringGoal.Object.Get().QueryObjectType(ref type);
                }

                RampNudge = !cruise || (type & ObjectType.Ships) != 0;
                if (!RampNudge)
                {
                    BehaviorManager.GetPilotState(Owner).Thrust.SetNudgeVector(nudge);
                }
                SteeringGoal.Flags = 1;
                SteeringGoal.Nudge = nudge;
            }
        }
    }

    public void Update(float interval)
    {
        if ((ShipType & ObjectType.Ships) == 0)
        {
            return;
        }

        int behavior = Owner.CurrentBehavior;
        if (WithoutPathfinding(behavior))
        {
            Rays.Blockage.Reset();
            WayRound.Reset();
            return;
        }

        int previousType = SteeringGoal.Flags;
        if (GoalTimer.Update(interval))
        {
            UpdateGoal();
        }
        if ((SteeringGoal.Flags & 1) != 0)
        {
            if (RampNudge)
            {
                BehaviorManager.GetPilotState(Owner).Thrust.RampNudgeVector(SteeringGoal.Nudge, interval);
            }
        }
        else if ((previousType & 1) != 0)
        {
            BehaviorManager.GetPilotState(Owner).Thrust.SetNudgeVector(new Vector(0.0f, 0.0f, 0.0f));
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

    public int GetSteering(ref Vector position, ref float throttle, ref int kind)
    {
        if (!Enabled || !AvoidObstacles)
        {
            return 2;
        }

        SpaceObject? ship = Owner.Owner.Get();
        Vector zoneDirection = default;
        if (GetUserZoneDirection(ref zoneDirection) == 0)
        {
            kind = 2;
            position = zoneDirection * 100.0f + ship.GetTransform().Translation;
            return 0;
        }

        if (WayRound.State != 3)
        {
            ref readonly Transform transform = ref ship.GetTransform();
            position = WayRound.Direction * 100.0f + transform.Translation;
            throttle = TurnHelper.GetApproachThrottle(ship, position, 0.0f, 0.0f);

            if (WayRound.InAtmosphere && Vector.Dot(-transform.Orientation.GetK(), WayRound.Direction) < 0.93f)
            {
                throttle = 0.0f;
            }
            kind = 3;
            if (position.MagnitudeSquared() > 1.0f)
            {
                return 0;
            }
        }
        else
        {
            Vector escape = default;
            uint obstacle = 0;
            if (Rays.GetPoint(ref escape, ref obstacle) && obstacle != Target)
            {
                position = escape;
                throttle = Rays.GetThrottle();
                kind = 1;
                return 0;
            }
            kind = 0;
        }
        return 2;
    }

    public int GetUserZoneDirection(ref Vector direction)
    {
        if (!HasUserZone)
        {
            return 2;
        }

        Vector shipCenter = TurnHelper.GetCenter(Owner.Owner.Get());
        float distance = 0.0f;
        Vector toZone = default;
        switch (Zone.Type)
        {
            case 1:
            {
                float distanceSquared = Zone.Box.GetDistanceSquared(shipCenter);
                distance = distanceSquared < 0.0f ? -global::System.MathF.Sqrt(-distanceSquared) : global::System.MathF.Sqrt(distanceSquared);
                toZone = Zone.Box.Transform.Translation - shipCenter;
                toZone.Normalize();
                break;
            }

            case 0:
            case 2:
                if (Zone.Type == 2)
                {
                    SpaceObjectDatabase? database = Owner.Database;
                    if (database == null)
                    {
                        return 2;
                    }
                    SpaceObject? zoneObject = database.FindObject(Zone.Object);
                    if (zoneObject == null)
                    {
                        return 2;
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
                return 0;
            }
        }
        else if (distance < 0.0f)
        {
            direction = -toZone;
            return 0;
        }
        return 2;
    }

    public int GetZoneDirection(ref Vector direction)
    {
        return GetUserZoneDirection(ref direction);
    }

    public int FindObjectToGiveWayTo(ref Vector awayDirection, ref SpaceObject? giveWayObject, uint ignoredId)
    {
        if (!Enabled || !GiveWay)
        {
            return 2;
        }

        PilotState? state = BehaviorManager.GetPilotState(Owner);
        awayDirection = new Vector(0.0f, 0.0f, 0.0f);
        SpaceObject? obstacle = state.Surroundings.FindObstacle(ignoredId, ObstacleTypes);
        if (obstacle != null)
        {
            awayDirection = TurnHelper.GetAwayDirection(state.OwnShip, obstacle);
            giveWayObject = obstacle;
            return 0;
        }

        uint blockerId = 0;
        if (Rays.GetDirection(ref awayDirection, ref blockerId))
        {
            giveWayObject = Owner.Database.FindObject(blockerId);
            return 0;
        }
        return 2;
    }

    public bool IsClear()
    {
        if (Rays.Blockage.Blocked)
        {
            return false;
        }
        return !(WayRound.State != 3 && WayRound.SharpTurn);
    }

    internal const float StopMeasureTime = 1000.0f;

    internal const float AvoidanceDuration = 4.0f;

    internal static readonly int[] s_freeFlightBehaviors = { BehaviorTypes.Buzz, BehaviorTypes.Trail, BehaviorTypes.Evade, BehaviorTypes.LargeShip, BehaviorTypes.Strafe, BehaviorTypes.DrasticEvade };

    internal static Vector TurnToward(in Vector from, in Vector target, float fraction)
    {
        float cosine = Vector.Dot(from, target);
        if (cosine > 0.999f)
        {
            return target;
        }
        Quaternion rotation = new Quaternion(Vector.Cross(from, target), global::System.MathF.Acos(cosine) * fraction);
        return new Matrix3(rotation) * from;
    }

    internal static Vector RotateToward(in Vector vector, in Vector target, float angle)
    {
        if (Vector.Dot(vector, target) > 0.999f)
        {
            return target;
        }
        Quaternion rotation = new Quaternion(Vector.Cross(vector, target), angle);
        return new Matrix3(rotation) * vector;
    }

    internal static bool WithoutPathfinding(int behavior)
    {
        return behavior == BehaviorTypes.Idle || behavior == BehaviorTypes.Launch || behavior == BehaviorTypes.FreeFlight ||
            behavior == BehaviorTypes.None;
    }
}
