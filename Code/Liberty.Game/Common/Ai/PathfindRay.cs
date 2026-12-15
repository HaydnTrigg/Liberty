namespace Liberty.Game.Common.Ai;

public class PathfindRay
{
    public class Hit
    {
        public Hit()
        {
            SecondsLeft = 0.0f;
        }

        public float SecondsLeft;
        public Vector Position;
        public Vector Normal;
    }

    public class Memory
    {
        public Memory()
        {
            SearchStart = 0;
        }

        public PathfindRay.Hit[] Hits = Arrays.New<PathfindRay.Hit>(25);
        public int SearchStart;

        public bool GetDirection(in Transform transform, ref Vector direction)
        {
            Vector sum = new Vector(0.0f, 0.0f, 0.0f);
            int count = 0;
            for (int hitIndex = 0; hitIndex < 25; hitIndex++)
            {
                if (Hits[hitIndex].SecondsLeft > 0.0f)
                {
                    Vector away = transform.Translation - Hits[hitIndex].Position;
                    away.Normalize();
                    sum += away + away + Hits[hitIndex].Normal;
                    count++;
                }
            }
            if (count > 0)
            {
                direction = sum / (float)count;
                if (direction.MagnitudeSquared() > 0.00001f)
                {
                    direction /= direction.Magnitude();
                }
                return true;
            }
            return false;
        }

        public void Update(float deltaTime)
        {
            for (int hitIndex = 0; hitIndex < 25; hitIndex++)
            {
                if (Hits[hitIndex].SecondsLeft > 0.0f)
                {
                    Hits[hitIndex].SecondsLeft -= deltaTime;
                    if (Hits[hitIndex].SecondsLeft < 0.0f)
                    {
                        Hits[hitIndex].SecondsLeft = 0.0f;
                    }
                }
            }
        }

        public PathfindRay.Hit ClaimHit()
        {
            float shortestLife = 1e+08f;
            int soonestIndex = -1;
            for (int step = 0; step < 25; step++)
            {
                int index = (SearchStart + step) % 25;
                Hit hit = Hits[index];
                if (hit.SecondsLeft <= 0.0f)
                {
                    SearchStart = index;
                    return hit;
                }
                if (shortestLife > hit.SecondsLeft)
                {
                    soonestIndex = index;
                    shortestLife = hit.SecondsLeft;
                }
            }
            return Hits[soonestIndex];
        }
    }

    public class Blocker
    {
        public Blocker()
        {
            Reset();
        }

        public void Reset()
        {
            Avoiding = false;
            Blocked = false;
            Obstacle = ObjectId.None;
            SpeedRatio = 0.0f;
            HoldTime = 0.0f;
        }

        public bool Avoiding;
        public Vector HitPosition;
        public ObjectId Obstacle;
        public Vector Direction;
        public Vector Point;
        public bool Blocked;
        public float HoldTime;
        public float SpeedRatio;
    }

    public bool IsBlocked()
    {
        return Blockage.Avoiding || Blockage.Blocked;
    }

    public readonly BehaviorManager Manager;
    public SystemId System;
    public float NoseDistance;
    public float Width;
    public float SpinTime;
    public PathfindRay.Memory HitMemory = new();
    public PathfindRay.Blocker Blockage = new();

    public PathfindRay(BehaviorManager manager)
    {
        Manager = manager;
        SpinTime = 0.0f;
        Vector lowCorner = default;
        Vector highCorner = default;
        manager.RequiredOwner.GetArchetypeExtents(ref lowCorner, ref highCorner);
        NoseDistance = -lowCorner.Z;
        float widthX = global::System.MathF.Abs(highCorner.X - lowCorner.X);
        float widthY = global::System.MathF.Abs(highCorner.Y - lowCorner.Y);
        Width = widthX < widthY ? widthY : widthX;
    }

    public void Update(float deltaTime)
    {
        SpaceObject ship = Manager.RequiredOwner;

        HitMemory.Update(deltaTime);
        SpinTime += deltaTime;
        Blockage.HoldTime -= deltaTime;
        if (Blockage.HoldTime < 0.0f)
        {
            Blockage.HoldTime = 0.0f;
        }

        if (System == SystemId.None)
        {
            Blockage.Reset();
            return;
        }

        float speed = FastMath.Length(ship.GetVelocity());
        if (speed < 1.0f)
        {
            Blockage.Reset();
            return;
        }

        float angle = (SpinRate * SpinTime) % (2.0f * MathConstants.Pi);
        ref readonly Transform transform = ref ship.GetTransform();
        Vector heading = -transform.Orientation.GetK();
        Vector origin = transform.Translation + heading * NoseDistance;
        ref readonly Matrix3 orientation = ref transform.Orientation;

        float range = RangePerLength * NoseDistance;
        if (range == 0.0f)
        {
            Blockage.Reset();
            return;
        }
        if (range > MaxRange)
        {
            range = MaxRange;
        }

        float spread = RayLength / range * Width;
        Vector rayEnd = origin + orientation * new Vector(global::System.MathF.Cos(angle) * spread, spread * global::System.MathF.Sin(angle), -RayLength);
        PhysicsSystem.RayHit[] hits = Arrays.New<PhysicsSystem.RayHit>(8);
        int hitCount = PhysicsSystem.FindRayCollisions(System, origin, rayEnd, hits);
        ObjectType ownType = ObjectType.None;
        ship.QueryObjectType(ref ownType);

        Vector destination = Manager.PathfindManager.GoalPosition;
        bool hasDestination = destination.MagnitudeSquared() > 1.0f;
        bool inRange = false;
        Blockage.Blocked = false;
        for (int hitIndex = 0; hitIndex < hitCount; hitIndex++)
        {
            SimpleObject? simple = SimpleObject.Cast(hits[hitIndex].Object);
            if (simple != null && simple.Type is ObjectType.Satellite or ObjectType.JumpGate or ObjectType.Station
                    or ObjectType.NonTargetable or ObjectType.MissionSatellite or ObjectType.Capital && simple.Type != ownType)
            {
                float distance = FastMath.Length(hits[hitIndex].Position - origin);

                if (hasDestination && FastMath.Length(destination - origin) < distance)
                {
                    Blockage.Reset();
                    return;
                }
                Blockage.Blocked = true;
                Blockage.Obstacle = simple.GetId();
                if (distance < range)
                {
                    inRange = true;
                    Blockage.HitPosition = hits[hitIndex].Position;
                }
            }
        }

        if (!inRange)
        {
            if (Blockage.HoldTime <= 0.0f && hasDestination &&
                PhysicsSystem.FindRayCollisions(System, origin, destination, Arrays.New<PhysicsSystem.RayHit>(1)) > 0)
            {
                Vector forward = -orientation.GetK();
                Vector toDestination = destination - origin;
                toDestination.Normalize();
                float cosine = Vector.Dot(toDestination, forward);
                Vector direction = toDestination;
                if (global::System.MathF.Abs(cosine) <= 0.98f)
                {
                    direction = new Matrix3(GetRotation(Vector.Cross(forward, toDestination), (1.0f - cosine) * DestinationTurnPerCosine)) * forward;
                }
                Blockage.Direction = direction;
                Blockage.Point = direction * 1000.0f + origin;
                return;
            }
            Blockage.Avoiding = false;
            return;
        }

        Blockage.Avoiding = true;
        float probeSpread = range * 0.5f;
        for (int probe = 0; probe < 3; probe++)
        {
            float probeRadius = probeSpread * GameRandom.NextSingle();
            float probeAngle = GameRandom.NextSingle() * (2.0f * MathConstants.Pi);
            Vector point = orientation * new Vector(global::System.MathF.Cos(probeAngle) * probeRadius, global::System.MathF.Sin(probeAngle) * probeRadius, -range) + origin;
            PhysicsSystem.RayHit[] probeHits = Arrays.New<PhysicsSystem.RayHit>(1);
            if (PhysicsSystem.FindRayCollisions(System, origin, point, probeHits) > 0)
            {
                Hit slot = HitMemory.ClaimHit();
                slot.Position = probeHits[0].Position;
                slot.Normal = probeHits[0].Normal;
                slot.SecondsLeft = 1.0f;
            }
        }

        Vector away = default;
        if (!HitMemory.GetDirection(transform, ref away))
        {
            Blockage.Reset();
            return;
        }

        Blockage.Direction = away;
        Blockage.HoldTime = AvoidanceHoldTime;
        if (speed > 1.0f)
        {
            Blockage.SpeedRatio = FastMath.Length(Blockage.HitPosition - origin) / speed;
        }
        else
        {
            Blockage.SpeedRatio = 0.0f;
        }

        float awayCosine = Vector.Dot(heading, Blockage.Direction);
        Vector steering = heading;
        if (global::System.MathF.Abs(awayCosine) <= 0.999f)
        {
            float turn = (1.0f - awayCosine) * TurnPerCosine;
            if (awayCosine > 0.0f)
            {
                turn = 0.0f;
            }
            steering = new Matrix3(GetRotation(Vector.Cross(heading, Blockage.Direction), turn)) * heading;
        }
        Blockage.Direction = steering;
        Blockage.Point = steering * range * 10.0f + origin;
    }

    public float GetThrottle()
    {
        if (Blockage.Avoiding && Manager.Owner.Get() != null)
        {
            if (Blockage.SpeedRatio > 5.0f)
            {
                return 0.8f;
            }
            if (Blockage.SpeedRatio < 1.0f)
            {
                return 0.4f;
            }
            float ramp = (Blockage.SpeedRatio - 1.0f) * 0.25f;
            return ramp * ramp * 0.4f + 0.4f;
        }
        return 1.0f;
    }

    public bool GetDirection(ref Vector direction, ref ObjectId obstacle)
    {
        if (Blockage.Avoiding)
        {
            direction = Blockage.Direction;
            obstacle = Blockage.Obstacle;
            return true;
        }
        return false;
    }

    public bool GetPoint(ref Vector point, ref ObjectId obstacle)
    {
        if (Blockage.Avoiding)
        {
            point = Blockage.Point;
            obstacle = Blockage.Obstacle;
            return true;
        }
        return false;
    }

    internal const float RayLength = 900.0f;

    internal const float RangePerLength = 50.0f;

    internal const float MaxRange = 750.0f;

    internal const float SpinRate = 6.89f;

    internal const float AvoidanceHoldTime = 1.0f;

    internal const float TurnPerCosine = 0.2f;

    internal const float DestinationTurnPerCosine = 2.0f;

    internal static Quaternion GetRotation(in Vector axis, float angle)
    {
        Quaternion rotation = new Quaternion();
        float halfAngle = angle * 0.5f;
        rotation.W = global::System.MathF.Cos(halfAngle);
        Vector vectorPart = axis * (global::System.MathF.Sin(halfAngle) / axis.Magnitude());
        rotation.X = vectorPart.X;
        rotation.Y = vectorPart.Y;
        rotation.Z = vectorPart.Z;
        return rotation;
    }
}
