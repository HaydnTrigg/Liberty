using System.Collections.Generic;

namespace Liberty.Game.Common.Ai;

public class BehaviorManager
{
    public enum CameraView
    {
        FirstPerson = 0,
        ThirdPerson = 1,
    }

    public class FollowerEvent
    {
        public FollowerEvent()
        {
            Leader.CopyFrom((SpaceObject?)null);
            Follower.CopyFrom((SpaceObject?)null);
            Delay = 0.0f;
        }

        public int Type;
        public Watcher<SpaceObject> Leader = new();
        public Watcher<SpaceObject> Follower = new();
        public int Event;
        public float Delay;

        protected virtual void Destruct()
        {
            Follower.Delete();
            Leader.Delete();
        }

        public void Delete() => Destruct();
    }

    public struct DockingPort
    {
        public DockingPort()
        {
            Steerable = true;
            Valid = false;
            Kind = 0;
        }

        public void Reset()
        {
            Steerable = true;
            Valid = false;
            Kind = 0;
        }

        public bool Steerable;
        public bool Valid;
        public int Kind;
    }

    public struct Candidate
    {
        public float Weight;
        public int Behavior;
    }

    public BehaviorStateGraph? StateGraph;
    public SystemManager? Pilot;
    public PathfindManager? PathfindManager;
    public BehaviorManager.Candidate[] Candidates = new BehaviorManager.Candidate[21];
    public uint DisabledManeuvers;
    public bool ManeuversLocked;
    public int CurrentBehavior;
    public DirectiveInfo Directive = new();
    public float TimeSinceEvaluation;
    public float TimeSinceUpdate;
    public bool UpdateNow;
    public float TimeSinceTargetChoice;
    public float TargetPeriod;
    public uint TargetInSights;
    public SpaceObjectDatabase? Database;
    public Watcher<SpaceObject> Owner = new();
    public bool Scanning;
    public bool LevelCamera;
    public ShipAi.IDirectiveCallback?[] DirectiveCallbacks = new ShipAi.IDirectiveCallback?[5];
    public ShipAi.IContentCallback? ContentCallback;
    public int CreationType;
    public int ResultBehavior;
    public int DefaultBehavior;
    public Vector Direction;
    public Vector ShipUp;
    public Vector CameraUp;
    public bool UserTurningInput;
    public BehaviorManager.CameraView CameraMode;
    public List<BehaviorManager.FollowerEvent> Events = [];
    public float TurnSensitivity;
    public BehaviorManager.DockingPort Port = new();
    public bool Stopped;
    public Behavior?[] Behaviors = new Behavior?[21];
    private byte _flags;
    public bool Targeting { get => ((_flags >> 0) & 0x1) != 0; set => _flags = (byte)((_flags & ~(0x1 << 0)) | ((value ? 1 : 0) << 0)); }

    public BehaviorManager(SpaceObject? ship)
    {
        TimeSinceTargetChoice = 0.0f;
        TargetPeriod = 1.0f;
        Stopped = false;
        StateGraph = null;
        Owner.CopyFrom(ship);
        Database = null;
        PathfindManager = null;
        UpdateNow = false;
        Scanning = true;
        Targeting = true;
        for (int callbackIndex = 0; callbackIndex < DirectiveCallbackCount; callbackIndex++)
        {
            DirectiveCallbacks[callbackIndex] = null;
        }
        ContentCallback = null;
        ResultBehavior = -1;
        PathfindManager = new PathfindManager(this);
        PilotState state = new PilotState();
        Pilot = state;
        state.Initialize(ship, this);
        for (int behaviorIndex = 0; behaviorIndex < BehaviorTypes.Count; behaviorIndex++)
        {
            Behaviors[behaviorIndex] = BehaviorTypes.CreateBehavior(behaviorIndex);
            Behaviors[behaviorIndex].Initialize(ship, this, state);
        }
        CurrentBehavior = 0;
        TimeSinceEvaluation = RandomPhase(EvaluateInterval);
        TimeSinceUpdate = RandomPhase(UpdateInterval);
        TimeSinceTargetChoice = RandomPhase(TargetPeriod);
        TargetPeriod = TargetInterval;
        DefaultBehavior = ship != null && ship.IsPlayer() ? BehaviorTypes.FreeFlight : BehaviorTypes.Idle;
        LevelCamera = true;
        Direction = new Vector(0.0f, 0.0f, 0.0f);
        ShipUp = new Vector(0.0f, 1.0f, 0.0f);
        CameraUp = new Vector(0.0f, 1.0f, 0.0f);
        UserTurningInput = false;
        CameraMode = (BehaviorManager.CameraView)0;
        DisabledManeuvers = 0;
        ManeuversLocked = false;
        TargetInSights = 0;
        TurnSensitivity = 0.75f;
        CreationType = 3;
    }

    protected virtual void Destruct()
    {
        CurrentBehavior = -1;
        PathfindManager?.Delete();
        PathfindManager = null;
        GetPilotState(this)?.Delete();
        Pilot = null;
        for (int behaviorIndex = 0; behaviorIndex < BehaviorTypes.Count; behaviorIndex++)
        {
            Behaviors[behaviorIndex]?.Delete();
            Behaviors[behaviorIndex] = null;
        }

        foreach (BehaviorManager.FollowerEvent followerEvent in Events)
        {
            followerEvent.Delete();
        }
        Owner.Delete();
    }

    public void Delete() => Destruct();

    public void Connect(SpaceObjectDatabase? objects)
    {
        Database = objects;
        for (int behaviorIndex = 0; behaviorIndex < BehaviorTypes.Count && Behaviors[behaviorIndex] != null; behaviorIndex++)
        {
            Behaviors[behaviorIndex].SetDatabase(Database);
        }
        GetPilotState(this).SetDatabase(objects);
        PathfindManager.Connect(objects);
    }

    public void SetStateGraph(int id, bool reset)
    {
        if (StateGraph != null && StateGraph.Id == id && !reset)
        {
            return;
        }
        if (Owner.Get().IsPlayer())
        {
            id = 0;
            Targeting = false;
        }
        ObjectType type = ObjectType.None;
        Owner.Get().QueryObjectType(ref type);
        if ((type & ObjectType.Solars) != 0)
        {
            Targeting = false;
        }
        BehaviorStateGraph? graph = StateGraphs.FindStateGraph(id);
        if (graph == StateGraph)
        {
            return;
        }
        StateGraph = graph;
        if (graph == null)
        {
            GameLog.Warning("BehaviorManager: state graph not found in database!");
            return;
        }
        DirectiveInfo noDirective = new DirectiveInfo();
        noDirective.Kind = 0;
        SetCurrentDirective(noDirective, null);
    }

    public void SetBehaviorResult(int behavior)
    {
        ResultBehavior = behavior;
    }

    public void PaceEvent(uint shipId, uint objectId, int tetherStatus, in Vector position)
    {
        if (GetPilotState(this).Targets.Mode != 0 && (CurrentBehavior == BehaviorTypes.Goto || CurrentBehavior == BehaviorTypes.Dock) && ContentCallback != null)
        {
            ContentCallback.TetherObjectEvent(shipId, objectId, (ShipAi.IContentCallback.TetherStatusType)tetherStatus, position);
            return;
        }
    }

    public void LeadObjectEvent(uint objectId, int progress, float distance, in Vector position)
    {
        if (GetPilotState(this).Targets.Mode != 0 && CurrentBehavior == BehaviorTypes.Guide && ContentCallback != null)
        {
            ContentCallback.LeadObjectEvent(objectId, (ShipAi.IContentCallback.LeadProgressType)progress,
                distance, position);
            return;
        }
    }

    public bool RequestFleeDestination(int reason, ref int type, ref Vector position, ref uint objectId, ref float range)
    {
        if (ContentCallback != null)
        {
            return ContentCallback.RequestFleeDestination((ShipAi.IContentCallback.FleeReason)reason,
                ref type, ref position, ref objectId, ref range);
        }
        return false;
    }

    public ShipAi.ScanResponse GetScanResponse()
    {
        return GetPilotState(this).Targets.GetScanResponse();
    }

    public void CheckDirectiveResult()
    {
        if (ResultBehavior != -1 && (ResultBehavior == CurrentBehavior || ResultBehavior == BehaviorTypes.Launch))
        {
            Directive.Kind = 0;
            SetBehavior(DefaultBehavior, true, null);
            for (int callbackIndex = 0; callbackIndex < DirectiveCallbackCount; callbackIndex++)
            {
                if (DirectiveCallbacks[callbackIndex] != null)
                {
                    DirectiveCallbacks[callbackIndex].DirectiveEvent();
                }
            }
        }
        ResultBehavior = -1;
    }

    public void Update(float deltaTime)
    {
        if (Stopped || Owner.Get() == null)
        {
            return;
        }

        PilotState state = GetPilotState(this);
        using ScanListLock scanListLock = new ScanListLock(state.Surroundings);
        UpdateEvents(deltaTime);
        if (StateGraph == null)
        {
            return;
        }

        state.Update(deltaTime);
        state.Formation.UpdateLeader();
        bool player = state.OwnShip.IsPlayer();

        if (Targeting)
        {
            TimeSinceTargetChoice += deltaTime;
            if (TimeSinceTargetChoice > TargetPeriod)
            {
                TimeSinceTargetChoice = TimeSinceTargetChoice % TargetPeriod;
                state.Targets.ChooseTarget();
            }
            SpaceObject? target = state.Targets.GetTarget();
            if (target != null)
            {
                state.Weapons.UpdateWeapons(target);
                if (ContentCallback != null && !state.OwnShip.IsPlayer() && TurnHelper.IsFacing(state.OwnShip, target, -0.7f) &&
                    TurnHelper.IsReachable(state.OwnShip, target, SightsRange))
                {
                    if (TargetInSights != target.GetId())
                    {
                        TargetInSights = target.GetId();
                        ContentCallback.ShipInSightsEvent(TargetInSights);
                    }
                }
                else
                {
                    TargetInSights = 0;
                }
            }
        }
        if (!player)
        {
            state.Weapons.UpdateTurrets(deltaTime);
            state.Weapons.FireTurrets();
        }
        PathfindManager.Update(deltaTime);
        if (Owner.Get().IsPlayer() && Direction.MagnitudeSquared() != 0.0f)
        {
            UpdateCurrentBehaviorDirection(Direction);
        }

        if (ContentCallback != null)
        {
            bool scanning = state.Targets.Mode == 2 && CurrentBehavior == BehaviorTypes.Goto &&
                !(Directive.Kind != 0 && Directive.FireWeapons != 1);
            if (scanning != Scanning)
            {
                Scanning = scanning;
                ContentCallback.ScanStateChange(scanning);
            }
        }

        bool choose = false;
        bool evaluate = false;
        TimeSinceEvaluation += deltaTime;
        TimeSinceUpdate += deltaTime;
        if (TimeSinceEvaluation >= EvaluateInterval)
        {
            TimeSinceEvaluation = TimeSinceEvaluation % EvaluateInterval;
            choose = evaluate = true;
        }
        bool directed = Directive.Kind != 0 && Directive.FireWeapons == 0;
        bool idle = CurrentBehavior == BehaviorTypes.Idle;
        if (idle)
        {
            TimeSinceEvaluation = 0.0f;
            choose = evaluate = true;
        }
        if (CurrentBehavior == -1 || Behaviors[CurrentBehavior] == null)
        {
            return;
        }

        Behavior? behavior = Behaviors[CurrentBehavior];
        if (evaluate)
        {
            int status = behavior.Evaluate();
            if (!idle && directed)
            {
                choose = false;
            }
            if (status == 4)
            {
                SetBehaviorResult(CurrentBehavior);
                CheckDirectiveResult();
                return;
            }
        }

        int result = behavior.GetUpdateResult();
        if (result == 2 || result == 3)
        {
            choose = true;
        }
        if (result == 0)
        {
            choose = false;
        }
        if (!directed)
        {
            if (state.Surroundings.EngineKillFaceActive() && CurrentBehavior != BehaviorTypes.Face)
            {
                choose = true;
            }
            if (state.Surroundings.IsMissileNear() && CurrentBehavior != BehaviorTypes.Evade)
            {
                choose = true;
            }
        }

        if (Owner.Get().IsPlayer())
        {
            if (result == 2 || result == 3)
            {
                SetBehavior(DefaultBehavior, true, null);
            }
            Port.Reset();
            choose = false;
            if (CurrentBehavior != -1 && CurrentBehavior != BehaviorTypes.FreeFlight)
            {
                Behavior? current = Behaviors[CurrentBehavior];
                Port.Steerable = current.AllowSteering();
                if (result == 0 || ManeuversLocked)
                {
                    Port.Valid = true;
                }
                Port.Kind = 0;
                SpaceObject? dockTarget = null;
                bool follower = false;
                if (CurrentBehavior == BehaviorTypes.Dock)
                {
                    dockTarget = current.GetDockTarget();
                }
                else if (CurrentBehavior == BehaviorTypes.Formation)
                {
                    follower = true;
                    SpaceObject? leader = state.Formation.GetFormationLeader();
                    if (leader != null)
                    {
                        if (GameMode.IsSinglePlayer())
                        {
                            Ship? ship = Ship.Cast(leader.GetCommonObject());
                            if (ship != null)
                            {
                                BehaviorManager? leaderManager = ship.GetBehaviorInterface();
                                if (leaderManager != null && leaderManager.CurrentBehavior == BehaviorTypes.Dock)
                                {
                                    dockTarget = leaderManager.Behaviors[BehaviorTypes.Dock].GetDockTarget();
                                }
                            }
                        }
                        else if (leader.GetBehaviorId() == BehaviorTypes.Dock)
                        {
                            leader.GetTarget(ref dockTarget);
                        }
                    }
                }
                if (dockTarget != null)
                {
                    ObjectType type = ObjectType.None;
                    dockTarget.QueryObjectType(ref type);
                    if (!follower || (dockTarget.GetPosition() - Owner.Get().GetPosition()).MagnitudeSquared() < 1000000.0f)
                    {
                        Port.Kind = (type & ObjectType.TradelaneRing) != 0 ? 2 : 1;
                    }
                }
            }
        }

        if (ManeuversLocked)
        {
            choose = false;
        }
        else if (choose)
        {
            int count = 0;
            bool forced = false;
            for (int behaviorIndex = 0; behaviorIndex < BehaviorTypes.Count; behaviorIndex++)
            {
                float weight = StateGraph.Weights[CurrentBehavior][behaviorIndex];
                if (Directive.Kind == 1 && Directive.Behavior == behaviorIndex)
                {
                    weight = 0.001f;
                }
                if (weight == 0.0f)
                {
                    continue;
                }
                switch (Behaviors[behaviorIndex].Evaluate())
                {
                    case 0:
                        weight = 1.0f;
                        break;

                    case 2:
                    case 3:
                    case 4:
                        weight = 0.0f;
                        break;
                }
                if (weight > 0.0f)
                {
                    Candidates[count].Weight = weight;
                    Candidates[count].Behavior = behaviorIndex;
                    if (weight == 1.0f)
                    {
                        forced = true;
                    }
                    count++;
                }
            }

            if (count == 0)
            {
                if (Directive.Kind == 1)
                {
                    SetBehaviorResult(Directive.Behavior);
                    Directive.Kind = 0;
                }
                if (CurrentBehavior != DefaultBehavior)
                {
                    SetBehavior(DefaultBehavior, false, null);
                }
            }
            else
            {
                int choice = -1;
                if (!forced)
                {
                    float total = 0.0f;
                    for (int candidateIndex = 0; candidateIndex < count; candidateIndex++)
                    {
                        float candidateWeight = Candidates[candidateIndex].Weight;
                        Candidates[candidateIndex].Weight += total;
                        total += candidateWeight;
                    }
                    float pick = GameRandom.NextSingle() * (total - 0.00001f) + 0.00001f;
                    int pickedIndex = 0;
                    while (pickedIndex < count - 1 && !(Candidates[pickedIndex].Weight > pick))
                    {
                        pickedIndex++;
                    }
                    choice = Candidates[pickedIndex].Behavior;
                }
                else
                {
                    for (int insistingIndex = 0; insistingIndex < count; insistingIndex++)
                    {
                        if (Candidates[insistingIndex].Weight == 1.0f)
                        {
                            choice = Candidates[insistingIndex].Behavior;
                        }
                    }
                }
                SetBehavior(choice, false, null);
            }
        }

        behavior = Behaviors[CurrentBehavior];
        if (TimeSinceUpdate >= UpdateInterval || UpdateNow || choose)
        {
            behavior.SetDeltaTime(TimeSinceUpdate);
            behavior.Update();
            TimeSinceUpdate = 0.0f;
            UpdateNow = false;
        }
        behavior.FrameUpdate();
        CheckDirectiveResult();
    }

    public bool SetBehavior(int behavior, bool force, ShipAi.Operation? operation)
    {
        int nextBehavior = behavior;
        PilotState state = GetPilotState(this);
        if (state.OwnShip.IsPlayer())
        {
            if ((DisabledManeuvers & (uint)(2 << behavior)) != 0 || ManeuversLocked)
            {
                return false;
            }

            if (behavior == BehaviorTypes.Idle)
            {
                nextBehavior = DefaultBehavior;
                state.Thrust.SetThrottle(0.0f, ThrustManager.CruiseThrottle);
                state.Thrust.SetThrottle(0.0f, ThrustManager.EngineThrottle);
                state.Thrust.SetAxisThrottle(new Vector(0.0f, 0.0f, 0.0f));
                state.Thrust.SetNudgeVector(new Vector(0.0f, 0.0f, 0.0f));
                state.Thrust.SetStrafeDirection((StrafeDirection)0);
                state.Thrust.EngageAfterburner(false);
            }
        }
        if (CurrentBehavior == nextBehavior && !force)
        {
            return true;
        }

        Behavior? old = CurrentBehavior != -1 ? Behaviors[CurrentBehavior] : null;
        Behavior? next = nextBehavior != -1 ? Behaviors[nextBehavior] : null;
        bool result = true;
        if (old != null)
        {
            old.Deactivate();
        }
        if (next != null)
        {
            if (operation != null)
            {
                result = next.SetDirective(operation);
            }
            next.Activate();
        }
        CurrentBehavior = nextBehavior;
        EquippedObject? equippedObject = EquippedObject.Cast(Owner.Get().GetCommonObject());
        if (equippedObject != null)
        {
            equippedObject.OwnBehavior = new EquippedObject.BehaviorId(nextBehavior);
        }
        return result;
    }

    public void LevelShipUp(bool force)
    {
        if (!LevelCamera)
        {
            return;
        }
        Matrix3 orientation = Owner.Get().GetOrientation();
        if (force && global::System.MathF.Abs(Vector.Dot(orientation.GetK(), new Vector(0.0f, 1.0f, 0.0f))) < LevelCosine)
        {
            LevelCamera = false;
            if (GetPilotState(this).Thrust.GetLevelStatus())
            {
                ShipUp = new Vector(0.0f, 1.0f, 0.0f);
            }
            LevelCamera = true;
        }
    }

    public void UpdateCurrentBehaviorDirection(in Vector direction)
    {
        Vector turnInput = direction;
        turnInput.X = global::System.Math.Clamp(turnInput.X, -1.0f, 1.0f);
        turnInput.Y = global::System.Math.Clamp(turnInput.Y, -1.0f, 1.0f);
        bool noInput = turnInput.MagnitudeSquared() == 0.0f;
        UserTurningInput = !noInput;

        Behavior? behavior;
        if (CurrentBehavior != -1 && (behavior = Behaviors[CurrentBehavior]) != null)
        {
            UpdateNow = true;
            if ((int)CameraMode == 1 && LevelCamera)
            {
                Matrix3 orientation = Owner.Get().GetOrientation();
                Matrix3 level = Matrix3.Identity;
                LevelShipUp(noInput);
                if (!noInput)
                {
                    ShipUp = CameraUp;
                }
                Vector upDirection = ShipUp;
                if (TurnHelper.TryBuildLevelOrientation(-orientation.GetK(), ref level, LevelCosine + LevelMargin, upDirection))
                {
                    Vector right = Matrix3.TransposeMultiply(orientation, level.GetI());
                    Vector top = Matrix3.TransposeMultiply(orientation, level.GetJ());
                    right.X *= turnInput.X;
                    right.Y *= -turnInput.X;
                    top.X *= -turnInput.Y;
                    top.Y *= turnInput.Y;
                    Vector turn = right + top;
                    turn.Z = turnInput.Z;
                    behavior.UpdateDirection(turn);
                }
                else
                {
                    behavior.UpdateDirection(new Vector(0.0f, 0.0f, 0.0f));
                }
            }
            else
            {
                behavior.UpdateDirection(turnInput);
            }
        }
        Direction = turnInput;
    }

    public void ResetCurrentBehaviorDirection()
    {
        UpdateNow = true;
        if (CurrentBehavior != -1 && Behaviors[CurrentBehavior] != null)
        {
            Behaviors[CurrentBehavior].UpdateDirection(new Vector(0.0f, 0.0f, 0.0f));
        }
        Direction = default;
    }

    public void UpdateCurrentBehaviorThrottle(float throttle)
    {
        if (CurrentBehavior != -1 && Behaviors[CurrentBehavior] != null)
        {
            UpdateNow = true;
            Behaviors[CurrentBehavior].UpdateThrottle(throttle);
        }
    }

    public void UpdateCurrentBehaviorEngageEngine(bool engage)
    {
        if (CurrentBehavior != -1 && Behaviors[CurrentBehavior] != null)
        {
            Behaviors[CurrentBehavior].UpdateEngageEngine(engage);
        }
    }

    public void UpdateCurrentBehaviorCruise(bool cruise)
    {
        if (CurrentBehavior != -1 && Behaviors[CurrentBehavior] != null)
        {
            if (PathfindManager != null && PathfindManager.IsClear())
            {
                UpdateNow = true;
                Behaviors[CurrentBehavior].UpdateCruise(cruise);
            }
            else
            {
                Owner.Get().RequestDockCancel(4);
            }
        }
    }

    public void UpdateCurrentBehaviorAfterburner(bool engage)
    {
        if (CurrentBehavior != -1 && Behaviors[CurrentBehavior] != null)
        {
            UpdateNow = true;
            Behaviors[CurrentBehavior].UpdateAfterburner(engage);
        }
    }

    public void UpdateCurrentBehaviorSlideStrafeBurst(StrafeDirection direction)
    {
        if (CurrentBehavior != -1 && Behaviors[CurrentBehavior] != null)
        {
            UpdateNow = true;
            Behaviors[CurrentBehavior].UpdateSlideStrafeBurst(direction);
        }
    }

    public void UpdateCurrentBehaviorBrakeReverse(bool brake)
    {
        if (CurrentBehavior != -1 && Behaviors[CurrentBehavior] != null)
        {
            UpdateNow = true;
            Behaviors[CurrentBehavior].UpdateBrakeReverse(brake);
        }
    }

    public void UpdateCurrentBehaviorAutoLevel(bool autoLevel)
    {
        GetPilotState(this).Thrust.SetAutoLevel(autoLevel);
        UpdateCurrentBehaviorDirection(new Vector(0.0f, 0.0f, 0.0f));
    }

    public void UpdateCurrentBehaviorAutoAvoidance(bool autoAvoidance)
    {
        GetPilotState(this).Thrust.SetAutoAvoidance(autoAvoidance);
    }

    public void UpdateLevelCamera(bool level)
    {
        LevelCamera = level;
    }

    public bool SetCurrentDirective(DirectiveInfo newDirective, ShipAi.Operation? operation)
    {
        bool result = true;
        Directive.CopyFrom(newDirective);
        if (newDirective.Kind == 0)
        {
            Directive.Behavior = 0;
            if (CurrentBehavior != -1)
            {
                Behaviors[CurrentBehavior].ClearDirected();
            }
            SetBehavior(DefaultBehavior, false, null);
            GetPilotState(this).Formation.SetFollowLeader(null);
            return result;
        }
        if (Directive.FireWeapons == 1 && newDirective.Kind == 1)
        {
            SetBehavior(newDirective.Behavior, false, operation);
            return result;
        }
        for (int behaviorIndex = 0; behaviorIndex < BehaviorTypes.Count; behaviorIndex++)
        {
            Behaviors[behaviorIndex].ClearDirected();
        }
        if (newDirective.Kind == 1)
        {
            result = SetBehavior(Directive.Behavior, true, operation);
        }
        else
        {
            SetBehavior(DefaultBehavior, false, null);
        }
        return result;
    }

    public DirectiveInfo? GetCurrentDirective()
    {
        return Directive;
    }

    public ShipAi.OperationResult SetDirectivePriority(ShipAi.DirectivePriority priority)
    {
        if (Directive.Kind != 0)
        {
            Directive.FireWeapons = (int)priority;
            return (ShipAi.OperationResult)1;
        }
        return (ShipAi.OperationResult)3;
    }

    public void SetDirectiveCallback(ShipAi.IDirectiveCallback? callback)
    {
        for (int slotIndex = 0; slotIndex < DirectiveCallbackCount; slotIndex++)
        {
            if (DirectiveCallbacks[slotIndex] == null || DirectiveCallbacks[slotIndex] == callback)
            {
                DirectiveCallbacks[slotIndex] = callback;
                return;
            }
        }
    }

    public void SetContentCallback(ShipAi.IContentCallback? callback)
    {
        ContentCallback = callback;
        if (callback != null)
        {
            CreationType = (int)callback.GetCreationType();
        }
    }

    public void RemoveDirectiveCallback(ShipAi.IDirectiveCallback? callback)
    {
        for (int slotIndex = 0; slotIndex < DirectiveCallbackCount; slotIndex++)
        {
            if (DirectiveCallbacks[slotIndex] == callback)
            {
                DirectiveCallbacks[slotIndex] = null;
            }
        }
    }

    public EvaluateResult ExternalPlayerEvaluate(int behavior)
    {
        if ((!ManeuversLocked || behavior == CurrentBehavior) && (DisabledManeuvers & (uint)(2 << behavior)) == 0)
        {
            return (EvaluateResult)Behaviors[behavior].EvaluateForPlayer();
        }
        return EvaluateResult.Refused;
    }

    public virtual void Receive(BehaviorEvent message)
    {
        if (CurrentBehavior == -1)
        {
            return;
        }

        PilotState state = GetPilotState(this);
        switch (message.Type)
        {
            case 3:
            {
                ObjectGoneEvent gone = (ObjectGoneEvent)message.Data;
                state.Weapons.ClearGunTargets();
                Ship? ship = Ship.Cast(Owner.Get().GetCommonObject());
                if (ship != null)
                {
                    uint id = gone.Ship;
                    ship.LeavingSystemUpdate(ref id);
                }
                if (gone.Ship == state.OwnShip.GetId())
                {
                    state.Formation.LeaderGone = false;
                }
                state.ObjectDestroyed(gone.Ship);
                for (int behaviorIndex = 0; behaviorIndex < BehaviorTypes.Count; behaviorIndex++)
                {
                    if (Behaviors[behaviorIndex] != null)
                    {
                        Behaviors[behaviorIndex].ObjectDestroyed(gone.Ship);
                    }
                }
                if ((gone.GateType & (ObjectType.JumpGate | ObjectType.AirlockGate | ObjectType.JumpHole)) != 0)
                {
                    SpaceObject? leader = null;
                    Owner.Get().GetFormationLeader(ref leader);
                    if (leader != null && leader.GetId() == gone.Ship && leader.GetId() != Owner.Get().GetId())
                    {
                        state.Formation.LeaderGone = gone.Gate != 0;
                    }
                    Behaviors[CurrentBehavior].Notify(message);
                }
                if ((gone.GateType & (ObjectType.JumpGate | ObjectType.JumpHole)) != 0 && state.OwnShip.IsPlayer() && CurrentBehavior == BehaviorTypes.Formation &&
                    gone.Ship == state.OwnShip.GetId())
                {
                    SetBehavior(DefaultBehavior, true, null);
                }
                break;
            }

            case 2:
            {
                if (Directive.Kind == 2 && ((ManeuverEvent)message.Data).Maneuver == (uint)Directive.Behavior)
                {
                    int behavior = Directive.Behavior;
                    Directive.Kind = 0;
                    Directive.Behavior = -1;
                    SetBehaviorResult(behavior);
                }
                break;
            }

            case 4:
            {
                TradelaneEvent laneEvent = (TradelaneEvent)message.Data;
                SpaceObject? leader = state.Formation.GetFormationLeader();
                if (leader != null && leader.GetId() == laneEvent.Ship)
                {
                    state.Formation.SetFormationInfo(laneEvent.Enter, (int)laneEvent.EntryRing, laneEvent.NextRing,
                        laneEvent.Instant);
                }
                Behaviors[CurrentBehavior].Notify(message);
                break;
            }

            case 5:
            {
                FormationEvent formationEvent = (FormationEvent)message.Data;
                SpaceObject? leader = state.Formation.GetFormationLeader();
                if (leader != null && leader.GetId() == formationEvent.Leader && (formationEvent.DockHostType & (ObjectType.DockingRing | ObjectType.Station)) != 0)
                {
                    state.Formation.LeaderDocking = formationEvent.Docking;
                }
                break;
            }

            case 1:
                break;

            case 0:
                state.Surroundings.OnDamage((DamageEvent)message.Data);
                break;

            case 6:
                state.Surroundings.AddMissile((MissileEvent)message.Data);
                break;

            case 7:
                if ((uint)message.Data == state.OwnShip.GetId())
                {
                    SetBehavior(DefaultBehavior, false, null);
                    Stopped = true;
                }
                else
                {
                    state.Formation.SetLeaderDying();
                }
                break;
        }
    }

    public bool GetCameraLevelStatus()
    {
        return (int)CameraMode == 1 && LevelCamera;
    }

    public void SubmitCameraUp(in Vector cameraUp)
    {
        CameraUp = cameraUp;
    }

    public void SetShipUpDirection(in Vector shipUp)
    {
        ShipUp = shipUp;
    }

    public Vector GetShipUpDirection()
    {
        return ShipUp;
    }

    public bool GetUserTurningInputState()
    {
        return UserTurningInput;
    }

    public void SetPersonality(ShipAi.Personality personality)
    {
        PilotState state = GetPilotState(this);
        state.Personality.CopyFrom(personality);
        state.UpdatePersonality();
    }

    public void GetPersonality(ShipAi.Personality personality)
    {
        personality.CopyFrom(GetPilotState(this).Personality);
    }

    public void UpdateEvents(float deltaTime)
    {
        for (int index = 0; index < Events.Count;)
        {
            BehaviorManager.FollowerEvent followerEvent = Events[index];
            followerEvent.Delay -= deltaTime;
            if (followerEvent.Delay <= 0.0f)
            {
                switch (followerEvent.Type)
                {
                    case 0:
                        NotifyFollowers(followerEvent.Leader.Get(), followerEvent.Event, 0.0f);
                        break;

                    case 1:
                        NotifyFollower(followerEvent.Follower.Get(), followerEvent.Event, 0.0f);
                        break;
                }
                followerEvent.Delete();
                Events.RemoveAt(index);
            }
            else
            {
                ++index;
            }
        }
    }

    public void NotifyFollowers(SpaceObject? leader, int @event, float delay)
    {
        if (delay > 0.0f)
        {
            BehaviorManager.FollowerEvent delayedEvent = new BehaviorManager.FollowerEvent();
            delayedEvent.Type = 0;
            delayedEvent.Leader.CopyFrom(leader);
            delayedEvent.Follower.CopyFrom((SpaceObject?)null);
            delayedEvent.Event = @event;
            delayedEvent.Delay = delay;
            Events.Add(delayedEvent);
        }
        else if (leader != null)
        {
            SpaceObject?[] followers = new SpaceObject?[16];
            int count = leader.GetFormationFollowers(followers, 16);
            for (int followerIndex = 0; followerIndex < count; followerIndex++)
            {
                if (followers[followerIndex] != null)
                {
                    NotifyFollower(followers[followerIndex], @event, 0.0f);
                }
            }
        }
    }

    public void NotifyFollower(SpaceObject? follower, int @event, float delay)
    {
        if (delay > 0.0f)
        {
            BehaviorManager.FollowerEvent delayedEvent = new BehaviorManager.FollowerEvent();
            delayedEvent.Type = 1;
            delayedEvent.Leader.CopyFrom(Owner.Get());
            delayedEvent.Follower.CopyFrom(follower);
            delayedEvent.Event = @event;
            delayedEvent.Delay = delay;
            Events.Add(delayedEvent);
            return;
        }
        if (follower == null)
        {
            return;
        }

        EquippedObject? equippedObject = EquippedObject.Cast(follower.GetCommonObject());
        if (equippedObject == null)
        {
            return;
        }
        BehaviorManager? followerManager = equippedObject.GetBehaviorInterface();
        if (followerManager == null)
        {
            return;
        }

        switch (@event)
        {
            case 0:
            case 1:
                if (@event == 0 && followerManager.CurrentBehavior == BehaviorTypes.Formation && followerManager.Behaviors[BehaviorTypes.Formation] != null)
                {
                    followerManager.Behaviors[BehaviorTypes.Formation].Update();
                }
                GetPilotState(followerManager).Formation.SetForceAttack(false);
                break;

            case 2:
                GetPilotState(followerManager).Formation.SetForceAttack(true);
                break;

            case 3:
                followerManager.NotifyFollowers(followerManager.Owner.Get(), 1, 0.0f);
                break;
        }
    }

    public float GetClosestTrailingShip()
    {
        return GetPilotState(this).Surroundings.GetClosestTrailingShip();
    }

    public void EnableManeuver(int maneuver, bool enable)
    {
        if (maneuver == -1)
        {
            return;
        }
        uint bit = (uint)(2 << maneuver);
        if (enable)
        {
            DisabledManeuvers &= ~bit;
        }
        else
        {
            DisabledManeuvers |= bit;
        }
    }

    public void SetTurnSensitivity(float sensitivity)
    {
        TurnSensitivity = 1.0f - global::System.Math.Clamp(sensitivity, 0.0f, 0.9f);
    }

    public float GetTurnSensitivity()
    {
        return TurnSensitivity;
    }

    public bool GetDockingPort(ref SpaceObject? portObject, ref int portIndex)
    {
        if (CurrentBehavior == BehaviorTypes.Dock && Port.Valid && Port.Kind == 1)
        {
            DockBehavior? dock = (DockBehavior?)Behaviors[BehaviorTypes.Dock];
            if (dock != null)
            {
                portObject = dock.Target.Get();
                portIndex = dock.DockIndex;
                return true;
            }
        }
        return false;
    }

    public void LockManeuvers(bool locked)
    {
        ManeuversLocked = locked;
    }

    public void SetCameraMode(BehaviorManager.CameraView mode)
    {
        CameraMode = mode;
    }

    public static PilotState? GetPilotState(BehaviorManager? manager)
    {
        return (PilotState?)manager.Pilot;
    }

    internal const float LevelCosine = 0.707f;

    internal const float LevelMargin = 0.1f;

    internal const float EvaluateInterval = 3.0f;

    internal const float UpdateInterval = 0.2f;

    internal const float TargetInterval = 1.0f;

    internal const float SightsRange = 600.0f;

    internal const int DirectiveCallbackCount = 5;

    internal static float RandomPhase(float interval)
    {
        return GameRandom.NextSingle() * interval;
    }

    internal class ScanListLock : global::System.IDisposable
    {
        public ScanListLock(Surroundings? surroundings)
        {
            _surroundings = surroundings;
            _surroundings.ScanListHeld = true;
        }

        protected virtual void Destruct()
        {
            _surroundings.ScanListHeld = false;
        }

        public void Delete() => Destruct();

        public void Dispose() => Delete();

        private Surroundings? _surroundings;
    }

    public static BehaviorManager? GetOrCreate(SpaceObject? gameObject)
    {
        if (gameObject == null)
        {
            return null;
        }
        EquippedObject? equippedObject = EquippedObject.Cast(gameObject.GetCommonObject());
        if (equippedObject == null)
        {
            return null;
        }
        BehaviorManager? manager = equippedObject.GetBehaviorInterface();
        if (manager == null)
        {
            manager = equippedObject.CreateBehaviorInterface(gameObject, 0);
        }
        return manager;
    }
}
