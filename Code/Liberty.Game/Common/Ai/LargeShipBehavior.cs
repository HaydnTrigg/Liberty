using System.Collections.Generic;

namespace Liberty.Game.Common.Ai;

public class LargeShipBehavior : Behavior
{
    public readonly MoveIdea Move;
    public readonly FaceIdea Face;
    public float MoveTimer;
    public float HoldTimer;
    public Vector Goal;

    protected override void Destruct()
    {
        Face.Delete();
        Move.Delete();
        base.Destruct();
    }

    public LargeShipBehavior(SpaceObject owner, BehaviorManager manager, PilotState pilot) : base(owner, manager, pilot)
    {
        MoveTimer = 0.0f;
        HoldTimer = 0.0f;
        Move = new(owner, pilot, manager);
        Face = new(owner, pilot, manager);
    }

    public override void Activate()
    {
        base.Activate();
        Move.SetThrustAngle(MathConstants.Pi);
        SetAvoidance(false);
    }

    public override EvaluateResult Evaluate()
    {
        EvaluateResult status = EvaluateResult.Refused;
        ObjectType type = ObjectType.None;
        Owner.QueryObjectType(ref type);
        if (type == ObjectType.Cruiser && Pilot.Targets.GetTarget() != null)
        {
            status = EvaluateResult.Allowed;
        }
        return status;
    }

    public override BehaviorStatus Update()
    {
        SpaceObject? target = Pilot.Targets.GetTarget();
        if (target == null)
        {
            return Result = BehaviorStatus.Finished;
        }

        ShipInfo targetInfo = new ShipInfo(Owner, target);
        bool holdOver = false;
        HoldTimer -= DeltaTime;
        if (HoldTimer <= 0.0)
        {
            HoldTimer = 0.0f;
            holdOver = true;
        }

        if (targetInfo.GetObjectType() is ObjectType.Capital or ObjectType.Cruiser or ObjectType.Station)
        {
            Vector center = targetInfo.GetCenter();
            Move.SetArriveDistance(TargetDistance);
            Move.SetEngineMode(MoveEngine.Main);
            Move.SetThrottle(Throttle);
            Face.FacePosition(center);
            Move.SetTargetPosition(center);
            HoldTimer = HoldTime;
            return Result = BehaviorStatus.Running;
        }

        MoveTimer -= DeltaTime;
        if (MoveTimer < 0.0f)
        {
            MoveTimer = MoveInterval;
            Vector shipPosition = Pilot.RequiredShip.GetPosition();
            ObjectId ownId = Pilot.RequiredShip.GetId();
            Vector hostileCenter;
            hostileCenter = default;
            int count = 0;
            List<ShipInfo> ships = Pilot.Surroundings.GetShips();
            foreach (ShipInfo ship in ships)
            {
                float attitude = 0.0f, reverse = 0.0f;
                ship.GetAttitude(ref attitude, ref reverse);
                if (attitude <= Reputation.HostileReputation)
                {
                    hostileCenter += ship.GetTransform().Translation;
                    count++;
                }
            }

            bool stop = count <= 0 || !holdOver;
            if (!stop)
            {
                hostileCenter *= 1.0f / count;
                int clusterCount = 0;
                Vector cluster;
                cluster = default;
                foreach (ShipInfo ship in ships)
                {
                    if (ship.GetId() != ownId &&
                        (ship.GetObjectType() == ObjectType.Cruiser || ship.GetObjectType() == ObjectType.Transport || ship.GetObjectType() == ObjectType.Capital))
                    {
                        float distanceSquared = (ship.GetTransform().Translation - shipPosition).MagnitudeSquared();
                        if (distanceSquared * FastMath.InverseSquareRoot(distanceSquared) < 1500.0f)
                        {
                            clusterCount++;
                            cluster += ship.GetCenter();
                        }
                    }
                }
                if (clusterCount > 1)
                {
                    Vector away = cluster * (1.0f / clusterCount) - shipPosition;
                    away.Normalize();
                    Goal = hostileCenter - away * 500.0f;
                }
                else
                {
                    Goal = hostileCenter;
                }

                if (shipPosition.Y + 50.0f < Goal.Y)
                {
                    Goal.Y = shipPosition.Y + 50.0f;
                }
                if (shipPosition.Y - 50.0f > Goal.Y)
                {
                    Goal.Y = shipPosition.Y - 50.0f;
                }

                float goalDistanceSquared = (Goal - shipPosition).MagnitudeSquared();
                if (goalDistanceSquared * FastMath.InverseSquareRoot(goalDistanceSquared) >= 100.0f)
                {
                    float nearestHitDistance = 0.0f;
                    Vector goalDirection = Goal - shipPosition;
                    foreach (ShipInfo ship in ships)
                    {
                        if (ship.GetId() != ownId && (ship.GetObjectType().IsSolar || ship.GetObjectType() == ObjectType.Capital))
                        {
                            goalDirection.Normalize();
                            float radius = ship.GetRadius() + 500.0f;
                            float centerDistanceSquared = (shipPosition - ship.GetCenter()).MagnitudeSquared();
                            if (centerDistanceSquared * FastMath.InverseSquareRoot(centerDistanceSquared) < radius)
                            {
                                stop = true;
                            }
                            else if (IntersectionTests.IntersectSphere(shipPosition, goalDirection, ship.GetCenter(), radius, out float hitDistance) &&
                                (nearestHitDistance == 0.0 || hitDistance < nearestHitDistance))
                            {
                                nearestHitDistance = hitDistance;
                            }
                        }
                    }
                    if (nearestHitDistance != 0.0f)
                    {
                        Goal = goalDirection * nearestHitDistance + shipPosition;
                    }

                    if (!stop)
                    {
                        Move.SetArriveDistance(ArriveDistance);
                        Move.SetEngineMode(MoveEngine.Main);
                        Move.SetThrottle(Throttle);
                        Face.FacePosition(Goal);
                        Move.SetTargetPosition(Goal);
                        HoldTimer = HoldTime;
                    }
                }
            }
            if (stop)
            {
                Move.Stop();
                Face.Stop();
            }
        }
        Face.Update(DeltaTime);
        Move.Update(DeltaTime);
        return Result = BehaviorStatus.Running;
    }

    public override void Deactivate()
    {
        Face.Stop();
        Move.Stop();
        base.Deactivate();
    }

    internal const float MoveInterval = 5.0f;

    internal const float HoldTime = 30.0f;

    internal const float Throttle = 0.6f;

    internal const float ArriveDistance = 250.0f;

    internal const float TargetDistance = 500.0f;
}
