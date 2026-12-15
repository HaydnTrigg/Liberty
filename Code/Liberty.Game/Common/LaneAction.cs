using System;
using Liberty.Game.Common.Ai;

namespace Liberty.Game.Common;

public class LaneAction : ObjectAction, PhysicsSystem.IController
{
    public class Ring
    {
        public ReadOnlySpaceObject? RingObject;
        public Transform Hardpoint = Transform.Identity;

        public ReadOnlySpaceObject RequiredRingObject => RingObject ?? throw new InvalidOperationException("The trade lane has no such ring.");

        public void CopyFrom(Ring other)
        {
            RingObject = other.RingObject;
            Hardpoint = other.Hardpoint;
        }
    }

    public override bool Update(float deltaTime)
    {
        return State != LaneState.Finished;
    }

    public Watcher<SpaceObject> Ship = new();

    private SpaceObject RequiredShip => Ship.Get() ?? throw new InvalidOperationException("The ship in the trade lane is gone.");
    public ReadOnlySpaceObject? EntranceRing;
    public LaneAction.Ring LastPassedRing = new();
    public LaneAction.Ring NextRing = new();
    public LaneState State;
    public bool Disrupted;
    public bool Forward;
    public bool Instant;
    public Transform ShipTransform = Transform.Identity;
    public Vector LanePosition;
    public Quaternion StartOrientation;
    public float ElapsedTime;
    public float SpeedFraction;
    public float MinimumSpeedFraction;
    public float ExitSpeedFraction;

    public PhysicsSystem.ControllerState ControllerState { get; } = new();

    protected override void Destruct()
    {
        Ship.Delete();
        base.Destruct();
        ControllerState.Delete();
    }

    public LaneAction(ReadOnlySpaceObject entranceRing, ReadOnlySpaceObject secondRing, SpaceObject? ship, bool instant)
    {
        Ship.Set(ship);
        EntranceRing = entranceRing;

        Forward = true;
        ObjectId id = ObjectId.None;
        entranceRing.TraverseRings(ref id, true);
        if (id != secondRing.GetId())
        {
            Forward = false;
        }

        GetRing(entranceRing, LastPassedRing);
        GetRing(secondRing, NextRing);
        this.Instant = instant;
        State = LaneState.Finished;
        Disrupted = false;
        ElapsedTime = 0.0f;
        SpeedFraction = 0.0f;
        MinimumSpeedFraction = 0.0f;
        ExitSpeedFraction = 0.0f;
        Start();
    }

    protected void Start()
    {
        if (Instant)
        {
            State = LaneState.Cruising;
            ObjectId id = ObjectId.None;
            NextRing.RequiredRingObject.TraverseRings(ref id, Forward);
            if (id == ObjectId.None)
            {
                State = LaneState.Arriving;
            }
            MinimumSpeedFraction = 80.0f / LaneSpeed;
            SpeedFraction = 1.0f;
            ElapsedTime = 3.0f;
        }
        else
        {
            State = LaneState.Accelerating;
            float squared = RequiredShip.GetVelocity().MagnitudeSquared();
            SpeedFraction = MinimumSpeedFraction = squared * FastMath.InverseSquareRoot(squared) / LaneSpeed;
        }

        GameObject shipObject = RequiredShip.RequiredCommonObject;
        shipObject.EnableCollisions(false);
        EquippedObjectOf(RequiredShip).SetControlExclusion(new ControlExclusion { Behavior = true, Scripted = true });
        PhysicsSystem.IController.Register(this, shipObject);
        StartOrientation = new Quaternion(RequiredShip.GetOrientation());
        LanePosition = RequiredShip.GetPosition();
    }

    protected void Advance(LaneAction.Ring fromRing, LaneAction.Ring toRing, ref float progress, ref Transform placement)
    {
        Vector start = fromRing.Hardpoint.Translation;
        Vector end = toRing.Hardpoint.Translation;
        Vector shipPosition = RequiredShip.GetPosition();
        float length = (end - start).Magnitude();
        if (length > 0.00001)
        {
            Vector direction = end - start;
            direction.Normalize();
            float along = Vector.Dot(shipPosition - start, direction) / Vector.Dot(direction, direction);
            progress = along / length;
            placement.Translation = direction * along + start;
        }
        else
        {
            progress = 0.0f;
            placement.Translation = start;
        }
        placement.Orientation = fromRing.Hardpoint.Orientation;
    }

    protected void GetRing(ReadOnlySpaceObject ring, LaneAction.Ring laneRing)
    {
        laneRing.RingObject = ring;
        Vector hardpointPosition = default;
        Matrix3 orientation = new Matrix3();
        ring.GetHardpoint("HpRightLane", ref hardpointPosition, ref orientation);
        laneRing.Hardpoint.Translation = hardpointPosition;
        if (Forward)
        {
            laneRing.Hardpoint.Orientation = orientation;
        }
        else
        {
            Matrix3 left = new Matrix3();
            ring.GetHardpoint("HpLeftLane", ref hardpointPosition, ref left);
            laneRing.Hardpoint.Translation = hardpointPosition;
            Matrix3 turn = new Matrix3();
            turn.SetYRotation(MathConstants.Pi);
            laneRing.Hardpoint.Orientation = turn * orientation;
        }
    }

    public virtual void Simulate(float delta)
    {
        if (Ship.Get() == null || State == LaneState.Left)
        {
            Finish(false);
            return;
        }

        Transform shipTransform = RequiredShip.GetTransform();
        float deltaTime = delta;
        ElapsedTime += deltaTime;
        float progress = 0.0f;
        LaneAction.Ring nextRing = NextRing;

        if (State == LaneState.Leaving)
        {
            ShipTransform = RequiredShip.GetTransform();
            if (ExitSpeedFraction == 0.0f)
            {
                ExitSpeedFraction = SpeedFraction;
            }
            if (Disrupted)
            {
                Matrix3 turn = new Matrix3();
                turn = Matrix3.Identity;
                turn.YRotateRight((float)(deltaTime * -0.56));
                ShipTransform.Orientation = turn * ShipTransform.Orientation;
            }
            float rate = (float)(ExitSpeedFraction - MinimumSpeedFraction * 0.4);
            SpeedFraction -= rate * deltaTime;
            if (SpeedFraction <= MinimumSpeedFraction)
            {
                SpeedFraction = MinimumSpeedFraction;
                State = LaneState.Left;
                Finish(false);
                return;
            }
        }
        else
        {
            Advance(LastPassedRing, nextRing, ref progress, ref ShipTransform);
        }

        ReadOnlySpaceObject? ring = nextRing.RingObject;
        if (ring != null)
        {
            float hitPoints = 1.0f;
            ring.GetStatus(ref hitPoints);
            if (hitPoints != 1.0f && progress >= 0.5)
            {
                if (RequiredShip.IsPlayer())
                {
                    RequiredShip.RequestDockCancel(DockCancelReason.LaneDisrupted);
                }
                Disrupted = true;
                State = LaneState.Leaving;
                return;
            }
        }

        if (State == LaneState.Accelerating || State == LaneState.Cruising || State == LaneState.Arriving)
        {
            if (progress >= 1.0f)
            {
                SpaceObjectDatabase? objectDatabase = ((SimpleObject)RequiredShip.RequiredCommonObject).ObjectDatabase;
                if (objectDatabase != null)
                {
                    ObjectId id = ObjectId.None;
                    nextRing.RequiredRingObject.TraverseRings(ref id, Forward);
                    LastPassedRing.CopyFrom(nextRing);
                    if (id != ObjectId.None)
                    {
                        GetRing(objectDatabase.RequireObject(id), nextRing);
                        progress = (float)(progress % 1.0);
                        if (State != LaneState.Arriving)
                        {
                            ObjectId after = id;
                            nextRing.RequiredRingObject.TraverseRings(ref after, Forward);
                            if (after == ObjectId.None)
                            {
                                State = LaneState.Arriving;
                            }
                        }
                    }
                    else
                    {
                        nextRing.RingObject = null;
                        State = LaneState.Leaving;
                    }
                }
            }

            SpaceObject? leader = null;
            RequiredShip.GetFormationLeader(ref leader);
            if (leader != null && leader != Ship.Get())
            {
                Vector offset = default;
                RequiredShip.GetFormationOffset(ref offset);
                offset.Z = 0.0f;
                ShipTransform.Translation += ShipTransform.Rotate(offset);
            }
            else if (!RequiredShip.IsPlayer())
            {
                SpaceObject? followed = null;
                RequiredShip.GetFollowLeader(ref followed);
                if (followed != null)
                {
                    Vector offset = default;
                    RequiredShip.GetFollowOffset(ref offset);
                    offset.Z = 0.0f;
                    ShipTransform.Translation += ShipTransform.Rotate(offset);
                }
            }

            if (!GameMode.IsSinglePlayer() && leader != null && leader != Ship.Get())
            {
                bool inLane = true;
                leader.IsUsingTradelane(ref inLane);
                if (!inLane)
                {
                    Vector normal = -shipTransform.Orientation.GetK();
                    normal.Normalize();
                    float distance = Vector.Dot(normal, shipTransform.Translation) - Vector.Dot(normal, leader.GetPosition());
                    if (distance > -500.0)
                    {
                        State = LaneState.Leaving;
                        return;
                    }
                }
            }
        }

        switch (State)
        {
            case LaneState.Accelerating:
                SpeedFraction += (float)(deltaTime * 0.125);
                if (SpeedFraction >= 1.0f)
                {
                    State = LaneState.Cruising;
                    SpeedFraction = 1.0f;
                }
                break;

            case LaneState.Cruising:
                SpeedFraction = 1.0f;
                break;

            case LaneState.Arriving:
            {
                float endSpeed = (float)(400.0 / LaneSpeed);
                SpeedFraction = 1.0f - (1.0f - endSpeed) * progress;
                break;
            }
        }

        float laneSpeed = LaneSpeed * SpeedFraction;
        Vector step = -ShipTransform.Orientation.GetK() * (laneSpeed * deltaTime);
        ShipTransform.Translation += step;
        LanePosition += step;

        if (State == LaneState.Accelerating && ElapsedTime < 3.0)
        {
            float turnFraction = (float)(ElapsedTime * (1.0 / 3.0));
            ShipTransform.Orientation = new Matrix3(Quaternion.Slerp(StartOrientation, new Quaternion(ShipTransform.Orientation), turnFraction));
            ShipTransform.Translation = LanePosition * (1.0f - turnFraction) + ShipTransform.Translation * turnFraction;
        }

        GameObject shipObject = RequiredShip.RequiredCommonObject;
        if (shipObject is Ship)
        {
            ((Ship)shipObject).SetTradelaneSpeed(laneSpeed);
        }
        shipObject.BeamObject(ShipTransform.Translation, ShipTransform.Orientation, true);
    }

    public void RequestExit()
    {
        Disrupted = true;
        State = LaneState.Leaving;
    }

    public ObjectId GetEntranceRing()
    {
        return EntranceRing != null ? EntranceRing.GetId() : ObjectId.None;
    }

    public ObjectId GetExitRing()
    {
        return LastPassedRing.RingObject != null ? LastPassedRing.RingObject.GetId() : ObjectId.None;
    }

    public override string? GetId()
    {
        return "LaneAction";
    }

    public void Finish(bool stopped)
    {
        if (State == LaneState.Finished)
        {
            return;
        }

        State = LaneState.Finished;
        PhysicsSystem.IController.UnRegister(this);
        if (Ship.Get() != null)
        {
            EquippedObject eqobj = EquippedObjectOf(RequiredShip);
            eqobj.SetControlExclusion(ControlExclusion.None);
            eqobj.EnableCollisions(true);
            if (!stopped)
            {
                RequiredShip.StopTradelane();
            }
            RequiredShip.SetThrottle(1.0f);
        }
    }

    public static ObjectResult GetLaneStart(ReadOnlySpaceObject? self, ReadOnlySpaceObject? ring, ref ReadOnlySpaceObject? start, ref Vector position, ref Vector direction, SpaceObjectDatabase objectDatabase)
    {
        if (self == null || ring == null)
        {
            return ObjectResult.Invalid;
        }

        bool forward = false;
        ObjectResult result = start != null ? start.GetLaneDirection(ring.GetTransform(), ref forward)
            : ring.GetLaneDirection(self.GetTransform(), ref forward);
        if (result != ObjectResult.Ok)
        {
            return ObjectResult.Invalid;
        }

        ObjectId id = ObjectId.None;
        ring.TraverseRings(ref id, forward);
        start = objectDatabase.FindObject(id);
        if (start == null)
        {
            forward = !forward;
            ring.TraverseRings(ref id, forward);
            start = objectDatabase.FindObject(id);
            if (start == null)
            {
                return ObjectResult.Invalid;
            }
        }

        Vector hardpointPosition = default;
        Matrix3 hardpointOrientation = new Matrix3();
        if (ring.GetHardpoint(forward ? "HpRightLane" : "HpLeftLane", ref hardpointPosition, ref hardpointOrientation) != ObjectResult.Ok)
        {
            return ObjectResult.Failed;
        }
        position = hardpointPosition;
        direction = TurnHelper.Normalized(start.GetPosition() - ring.GetPosition());
        return ObjectResult.Ok;
    }

    internal const float LaneSpeed = 2500.0f;

    internal static EquippedObject EquippedObjectOf(SpaceObject ship)
    {
        return (EquippedObject)ship.RequiredCommonObject;
    }
}
