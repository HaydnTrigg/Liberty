using Liberty.Game.Common.Ai;

namespace Liberty.Game.Common;

public class LaneAction : ObjectAction, PhysicsSystem.IController
{
    public class Ring
    {
        public ReadOnlySpaceObject? RingObject;
        public Transform Hardpoint = Transform.Identity;

        public void CopyFrom(Ring other)
        {
            RingObject = other.RingObject;
            Hardpoint = other.Hardpoint;
        }
    }

    public const int Finished = 0;

    public const int Accelerating = 1;

    public const int Cruising = 2;

    public const int Arriving = 3;

    public const int Leaving = 4;

    public const int Left = 5;

    public override bool Update(float deltaTime)
    {
        return State != Finished;
    }

    public Watcher<SpaceObject> Ship = new();
    public ReadOnlySpaceObject? EntranceRing;
    public LaneAction.Ring LastPassedRing = new();
    public LaneAction.Ring NextRing = new();
    public int State;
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

    public LaneAction(ReadOnlySpaceObject? entranceRing, ReadOnlySpaceObject? secondRing, SpaceObject? ship, bool instant)
    {
        Ship.Set(ship);
        EntranceRing = entranceRing;

        Forward = true;
        uint id = 0;
        entranceRing!.TraverseRings(ref id, true);
        if (id != secondRing!.GetId())
        {
            Forward = false;
        }

        GetRing(entranceRing, LastPassedRing);
        GetRing(secondRing, NextRing);
        this.Instant = instant;
        State = Finished;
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
            State = Cruising;
            uint id = 0;
            NextRing.RingObject!.TraverseRings(ref id, Forward);
            if (id == 0)
            {
                State = Arriving;
            }
            MinimumSpeedFraction = 80.0f / LaneSpeed;
            SpeedFraction = 1.0f;
            ElapsedTime = 3.0f;
        }
        else
        {
            State = Accelerating;
            float squared = Ship.Get()!.GetVelocity().MagnitudeSquared();
            SpeedFraction = MinimumSpeedFraction = squared * FastMath.InverseSquareRoot(squared) / LaneSpeed;
        }

        GameObject? shipObject = Ship.Get()!.GetCommonObject();
        shipObject!.EnableCollisions(false);
        EquippedObjectOf(Ship.Get())!.SetControlExclusion(ControlExclusion.Behavior | ControlExclusion.Reserved);
        PhysicsSystem.IController.Register(this, shipObject);
        StartOrientation = new Quaternion(Ship.Get()!.GetOrientation());
        LanePosition = Ship.Get()!.GetPosition();
    }

    protected void Advance(LaneAction.Ring fromRing, LaneAction.Ring toRing, ref float progress, ref Transform placement)
    {
        Vector start = fromRing.Hardpoint.Translation;
        Vector end = toRing.Hardpoint.Translation;
        Vector shipPosition = Ship.Get()!.GetPosition();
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

    protected void GetRing(ReadOnlySpaceObject? ring, LaneAction.Ring laneRing)
    {
        laneRing.RingObject = ring;
        Vector hardpointPosition = default;
        Matrix3 orientation = new Matrix3();
        ring!.GetHardpoint("HpRightLane", ref hardpointPosition, ref orientation);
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
        if (Ship.Get() == null || State == Left)
        {
            Finish(false);
            return;
        }

        Transform shipTransform = Ship.Get()!.GetTransform();
        float deltaTime = delta;
        ElapsedTime += deltaTime;
        float progress = 0.0f;
        LaneAction.Ring nextRing = NextRing;

        if (State == Leaving)
        {
            ShipTransform = Ship.Get()!.GetTransform();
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
                State = Left;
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
                if (Ship.Get()!.IsPlayer())
                {
                    Ship.Get()!.RequestDockCancel(1);
                }
                Disrupted = true;
                State = Leaving;
                return;
            }
        }

        if (State == Accelerating || State == Cruising || State == Arriving)
        {
            if (progress >= 1.0f)
            {
                SpaceObjectDatabase? objectDatabase = SimpleObject.Cast(Ship.Get()!.GetCommonObject())!.ObjectDatabase;
                if (objectDatabase != null)
                {
                    uint id = 0;
                    nextRing.RingObject!.TraverseRings(ref id, Forward);
                    LastPassedRing.CopyFrom(nextRing);
                    if (id != 0)
                    {
                        ReadOnlySpaceObject? found = objectDatabase.FindObject(id);
                        GetRing(found, nextRing);
                        progress = (float)(progress % 1.0);
                        if (State != Arriving)
                        {
                            uint after = id;
                            nextRing.RingObject!.TraverseRings(ref after, Forward);
                            if (after == 0)
                            {
                                State = Arriving;
                            }
                        }
                    }
                    else
                    {
                        nextRing.RingObject = null;
                        State = Leaving;
                    }
                }
            }

            SpaceObject? leader = null;
            Ship.Get()!.GetFormationLeader(ref leader);
            if (leader != null && leader != Ship.Get())
            {
                Vector offset = default;
                Ship.Get()!.GetFormationOffset(ref offset);
                offset.Z = 0.0f;
                ShipTransform.Translation += ShipTransform.Rotate(offset);
            }
            else if (!Ship.Get()!.IsPlayer())
            {
                SpaceObject? followed = null;
                Ship.Get()!.GetFollowLeader(ref followed);
                if (followed != null)
                {
                    Vector offset = default;
                    Ship.Get()!.GetFollowOffset(ref offset);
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
                        State = Leaving;
                        return;
                    }
                }
            }
        }

        switch (State)
        {
            case Accelerating:
                SpeedFraction += (float)(deltaTime * 0.125);
                if (SpeedFraction >= 1.0f)
                {
                    State = Cruising;
                    SpeedFraction = 1.0f;
                }
                break;

            case Cruising:
                SpeedFraction = 1.0f;
                break;

            case Arriving:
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

        if (State == Accelerating && ElapsedTime < 3.0)
        {
            float turnFraction = (float)(ElapsedTime * (1.0 / 3.0));
            ShipTransform.Orientation = new Matrix3(Quaternion.Slerp(StartOrientation, new Quaternion(ShipTransform.Orientation), turnFraction));
            ShipTransform.Translation = LanePosition * (1.0f - turnFraction) + ShipTransform.Translation * turnFraction;
        }

        GameObject? shipObject = Ship.Get()!.GetCommonObject();
        if (shipObject != null && (shipObject.ObjectClass & GameObject.Class.Ship) == GameObject.Class.Ship)
        {
            ((Ship)shipObject).SetTradelaneSpeed(laneSpeed);
        }
        shipObject!.BeamObject(ShipTransform.Translation, ShipTransform.Orientation, true);
    }

    public void RequestExit()
    {
        Disrupted = true;
        State = Leaving;
    }

    public uint GetEntranceRing()
    {
        return EntranceRing != null ? EntranceRing.GetId() : 0;
    }

    public uint GetExitRing()
    {
        return LastPassedRing.RingObject != null ? LastPassedRing.RingObject.GetId() : 0;
    }

    public override string? GetId()
    {
        return "LaneAction";
    }

    public void Finish(bool stopped)
    {
        if (State == Finished)
        {
            return;
        }

        State = Finished;
        PhysicsSystem.IController.UnRegister(this);
        if (Ship.Get() != null)
        {
            EquippedObject? eqobj = EquippedObjectOf(Ship.Get());
            eqobj!.SetControlExclusion(ControlExclusion.None);
            eqobj.EnableCollisions(true);
            if (!stopped)
            {
                Ship.Get()!.StopTradelane();
            }
            Ship.Get()!.SetThrottle(1.0f);
        }
    }

    public static int GetLaneStart(ReadOnlySpaceObject? self, ReadOnlySpaceObject? ring, ref ReadOnlySpaceObject? start, ref Vector position, ref Vector direction, SpaceObjectDatabase? objectDatabase)
    {
        if (self == null || ring == null)
        {
            return -4;
        }

        bool forward = false;
        int result = start != null ? start.GetLaneDirection(ring.GetTransform(), ref forward)
            : ring.GetLaneDirection(self.GetTransform(), ref forward);
        if (result != 0)
        {
            return -4;
        }

        uint id = 0;
        ring.TraverseRings(ref id, forward);
        start = objectDatabase!.FindObject(id);
        if (start == null)
        {
            forward = !forward;
            ring.TraverseRings(ref id, forward);
            start = objectDatabase.FindObject(id);
            if (start == null)
            {
                return -4;
            }
        }

        Vector hardpointPosition = default;
        Matrix3 hardpointOrientation = new Matrix3();
        if (ring.GetHardpoint(forward ? "HpRightLane" : "HpLeftLane", ref hardpointPosition, ref hardpointOrientation) != 0)
        {
            return -5;
        }
        position = hardpointPosition;
        direction = TurnHelper.Normalized(start.GetPosition() - ring.GetPosition());
        return 0;
    }

    internal const float LaneSpeed = 2500.0f;

    internal static EquippedObject? EquippedObjectOf(SpaceObject? ship)
    {
        GameObject? @object = ship!.GetCommonObject();
        return @object != null && (@object.ObjectClass & GameObject.Class.EquippedObjectMask) == GameObject.Class.EquippedObjectMask ? (EquippedObject)@object : null;
    }
}
