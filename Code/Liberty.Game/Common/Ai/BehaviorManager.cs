using System;
using System.Collections.Generic;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Common.Ai;

public class BehaviorManager
{
    public enum CameraView
    {
        FirstPerson,
        ThirdPerson,
    }

    public class FollowerEvent
    {
        public FollowerEvent()
        {
            Leader.CopyFrom((SpaceObject?)null);
            Follower.CopyFrom((SpaceObject?)null);
            Delay = 0.0f;
        }

        public FollowerEventType Type;
        public Watcher<SpaceObject> Leader = new();
        public Watcher<SpaceObject> Follower = new();
        public FollowerOrder Event;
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
            Kind = DockingPortKind.None;
        }

        public void Reset()
        {
            Steerable = true;
            Valid = false;
            Kind = DockingPortKind.None;
        }

        public bool Steerable;
        public bool Valid;
        public DockingPortKind Kind;
    }

    public struct Candidate
    {
        public float Weight;
        public BehaviorType Behavior;
    }

    public BehaviorStateGraph? StateGraph;
    public readonly PilotState Pilot;
    public readonly PathfindManager PathfindManager;
    public BehaviorManager.Candidate[] Candidates = new BehaviorManager.Candidate[BehaviorTypes.Count];
    public HashSet<BehaviorType> DisabledManeuvers = [];
    public bool ManeuversLocked;
    public BehaviorType CurrentBehavior;
    public DirectiveInfo Directive = new();
    public float TimeSinceEvaluation;
    public float TimeSinceUpdate;
    public bool UpdateNow;
    public float TimeSinceTargetChoice;
    public float TargetPeriod;
    public ObjectId TargetInSights;
    public SpaceObjectDatabase? Database;
    public Watcher<SpaceObject> Owner = new();
    public bool Scanning;
    public bool LevelCamera;
    public ShipAi.IDirectiveCallback?[] DirectiveCallbacks = new ShipAi.IDirectiveCallback?[5];
    public ShipAi.IContentCallback? ContentCallback;
    public NpcCreationType CreationType;
    public BehaviorType ResultBehavior;
    public BehaviorType DefaultBehavior;
    public Vector Direction;
    public Vector ShipUp;
    public Vector CameraUp;
    public bool UserTurningInput;
    public BehaviorManager.CameraView CameraMode;
    public List<BehaviorManager.FollowerEvent> Events = [];
    public float TurnSensitivity;
    public BehaviorManager.DockingPort Port = new();
    public bool Stopped;
    private readonly Behavior[] _behaviors = new Behavior[BehaviorTypes.Count];
    public bool Targeting { get; set; }

    public SpaceObject RequiredOwner => Owner.Get() ?? throw new InvalidOperationException("The behavior manager's ship is gone.");

    public SpaceObjectDatabase RequiredDatabase => Database ?? throw new InvalidOperationException("The behavior manager has no object database.");

    public Behavior this[BehaviorType type] => _behaviors[(int)type];

    public DockBehavior Dock => (DockBehavior)this[BehaviorType.Dock];

    public GotoBehavior Goto => (GotoBehavior)this[BehaviorType.Goto];

    public BehaviorManager(SpaceObject ship)
    {
        TimeSinceTargetChoice = 0.0f;
        TargetPeriod = 1.0f;
        Stopped = false;
        StateGraph = null;
        Owner.CopyFrom(ship);
        Database = null;
        UpdateNow = false;
        Scanning = true;
        Targeting = true;
        for (int callbackIndex = 0; callbackIndex < DirectiveCallbackCount; callbackIndex++)
        {
            DirectiveCallbacks[callbackIndex] = null;
        }
        ContentCallback = null;
        ResultBehavior = BehaviorType.None;
        PathfindManager = new PathfindManager(this);
        PilotState state = new PilotState(ship, this);
        Pilot = state;
        state.Initialize();
        for (int behaviorIndex = 0; behaviorIndex < BehaviorTypes.Count; behaviorIndex++)
        {
            _behaviors[behaviorIndex] = BehaviorTypes.CreateBehavior((BehaviorType)behaviorIndex, ship, this, state);
        }
        CurrentBehavior = BehaviorType.Null;
        TimeSinceEvaluation = RandomPhase(EvaluateInterval);
        TimeSinceUpdate = RandomPhase(UpdateInterval);
        TimeSinceTargetChoice = RandomPhase(TargetPeriod);
        TargetPeriod = TargetInterval;
        DefaultBehavior = ship.IsPlayer() ? BehaviorType.FreeFlight : BehaviorType.Idle;
        LevelCamera = true;
        Direction = new Vector(0.0f, 0.0f, 0.0f);
        ShipUp = new Vector(0.0f, 1.0f, 0.0f);
        CameraUp = new Vector(0.0f, 1.0f, 0.0f);
        UserTurningInput = false;
        CameraMode = BehaviorManager.CameraView.FirstPerson;
        ManeuversLocked = false;
        TargetInSights = ObjectId.None;
        TurnSensitivity = 0.75f;
        CreationType = NpcCreationType.Other;
    }

    protected virtual void Destruct()
    {
        CurrentBehavior = BehaviorType.None;
        PathfindManager.Delete();
        Pilot.Delete();
        foreach (Behavior behavior in _behaviors)
        {
            behavior.Delete();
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
        if (objects != null && Pilot.Ship.Get() != null)
        {
            Pilot.Surroundings.Invalidate();
        }
        PathfindManager.Connect(objects);
    }

    public void SetStateGraph(int id, bool reset)
    {
        if (StateGraph != null && StateGraph.Id == id && !reset)
        {
            return;
        }
        if (RequiredOwner.IsPlayer())
        {
            id = 0;
            Targeting = false;
        }
        ObjectType type = ObjectType.None;
        RequiredOwner.QueryObjectType(ref type);
        if (type.IsSolar)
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
        noDirective.Kind = DirectiveInfoKind.None;
        SetCurrentDirective(noDirective, null);
    }

    public void SetBehaviorResult(BehaviorType behavior)
    {
        ResultBehavior = behavior;
    }

    public void PaceEvent(ObjectId shipId, ObjectId objectId, ShipAi.IContentCallback.TetherStatusType tetherStatus, in Vector position)
    {
        if (Pilot.Targets.Mode != CombatState.Attacking && (CurrentBehavior == BehaviorType.Goto || CurrentBehavior == BehaviorType.Dock) && ContentCallback != null)
        {
            ContentCallback.TetherObjectEvent(shipId, objectId, tetherStatus, position);
            return;
        }
    }

    public void LeadObjectEvent(ObjectId objectId, ShipAi.IContentCallback.LeadProgressType progress, float distance, in Vector position)
    {
        if (Pilot.Targets.Mode != CombatState.Attacking && CurrentBehavior == BehaviorType.Guide && ContentCallback != null)
        {
            ContentCallback.LeadObjectEvent(objectId, progress, distance, position);
            return;
        }
    }

    public bool RequestFleeDestination(ShipAi.IContentCallback.FleeReason reason, ref FleeDestinationType type, ref Vector position, ref ObjectId objectId, ref float range)
    {
        if (ContentCallback != null)
        {
            return ContentCallback.RequestFleeDestination(reason,
                ref type, ref position, ref objectId, ref range);
        }
        return false;
    }

    public ShipAi.ScanResponse GetScanResponse()
    {
        return Pilot.Targets.GetScanResponse();
    }

    public void CheckDirectiveResult()
    {
        if (ResultBehavior != BehaviorType.None && (ResultBehavior == CurrentBehavior || ResultBehavior == BehaviorType.Launch))
        {
            Directive.Kind = DirectiveInfoKind.None;
            SetBehavior(DefaultBehavior, true, null);
            for (int callbackIndex = 0; callbackIndex < DirectiveCallbackCount; callbackIndex++)
            {
                if (DirectiveCallbacks[callbackIndex] is ShipAi.IDirectiveCallback callback)
                {
                    callback.DirectiveEvent();
                }
            }
        }
        ResultBehavior = BehaviorType.None;
    }

    public void Update(float deltaTime)
    {
        if (Stopped || Owner.Get() == null)
        {
            return;
        }

        using ScanListLock scanListLock = new ScanListLock(Pilot.Surroundings);
        UpdateEvents(deltaTime);
        if (StateGraph == null)
        {
            return;
        }

        Pilot.Update(deltaTime);
        Pilot.Formation.UpdateLeader();
        bool player = Pilot.OwnShip.IsPlayer();

        if (Targeting)
        {
            TimeSinceTargetChoice += deltaTime;
            if (TimeSinceTargetChoice > TargetPeriod)
            {
                TimeSinceTargetChoice = TimeSinceTargetChoice % TargetPeriod;
                Pilot.Targets.ChooseTarget();
            }
            SpaceObject? target = Pilot.Targets.GetTarget();
            if (target != null)
            {
                Pilot.Weapons.UpdateWeapons(target);
                if (ContentCallback != null && !Pilot.OwnShip.IsPlayer() && TurnHelper.IsFacing(Pilot.OwnShip, target, -0.7f) &&
                    TurnHelper.IsReachable(Pilot.OwnShip, target, SightsRange))
                {
                    if (TargetInSights != target.GetId())
                    {
                        TargetInSights = target.GetId();
                        ContentCallback.ShipInSightsEvent(TargetInSights);
                    }
                }
                else
                {
                    TargetInSights = ObjectId.None;
                }
            }
        }
        if (!player)
        {
            Pilot.Weapons.UpdateTurrets(deltaTime);
            Pilot.Weapons.FireTurrets();
        }
        PathfindManager.Update(deltaTime);
        if (RequiredOwner.IsPlayer() && Direction.MagnitudeSquared() != 0.0f)
        {
            UpdateCurrentBehaviorDirection(Direction);
        }

        if (ContentCallback != null)
        {
            bool scanning = Pilot.Targets.Mode == CombatState.NoTarget && CurrentBehavior == BehaviorType.Goto &&
                !(Directive.Kind != DirectiveInfoKind.None && Directive.FireWeapons != ShipAi.DirectivePriority.MayFight);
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
        bool directed = Directive.Kind != DirectiveInfoKind.None && Directive.FireWeapons == ShipAi.DirectivePriority.HoldFire;
        bool idle = CurrentBehavior == BehaviorType.Idle;
        if (idle)
        {
            TimeSinceEvaluation = 0.0f;
            choose = evaluate = true;
        }
        if (CurrentBehavior == BehaviorType.None)
        {
            return;
        }

        Behavior behavior = this[CurrentBehavior];
        if (evaluate)
        {
            EvaluateResult status = behavior.Evaluate();
            if (!idle && directed)
            {
                choose = false;
            }
            if (status == EvaluateResult.Done)
            {
                SetBehaviorResult(CurrentBehavior);
                CheckDirectiveResult();
                return;
            }
        }

        BehaviorStatus result = behavior.GetUpdateResult();
        if (result == BehaviorStatus.Finished || result == BehaviorStatus.Failed)
        {
            choose = true;
        }
        if (result == BehaviorStatus.Committed)
        {
            choose = false;
        }
        if (!directed)
        {
            if (Pilot.Surroundings.EngineKillFaceActive() && CurrentBehavior != BehaviorType.Face)
            {
                choose = true;
            }
            if (Pilot.Surroundings.IsMissileNear() && CurrentBehavior != BehaviorType.Evade)
            {
                choose = true;
            }
        }

        if (RequiredOwner.IsPlayer())
        {
            if (result == BehaviorStatus.Finished || result == BehaviorStatus.Failed)
            {
                SetBehavior(DefaultBehavior, true, null);
            }
            Port.Reset();
            choose = false;
            if (CurrentBehavior != BehaviorType.None && CurrentBehavior != BehaviorType.FreeFlight)
            {
                Behavior current = this[CurrentBehavior];
                Port.Steerable = current.AllowSteering();
                if (result == BehaviorStatus.Committed || ManeuversLocked)
                {
                    Port.Valid = true;
                }
                Port.Kind = DockingPortKind.None;
                SpaceObject? dockTarget = null;
                bool follower = false;
                if (CurrentBehavior == BehaviorType.Dock)
                {
                    dockTarget = current.GetDockTarget();
                }
                else if (CurrentBehavior == BehaviorType.Formation)
                {
                    follower = true;
                    SpaceObject? leader = Pilot.Formation.GetFormationLeader();
                    if (leader != null)
                    {
                        if (GameMode.IsSinglePlayer())
                        {
                            Ship? ship = Ship.Cast(leader.GetCommonObject());
                            if (ship != null)
                            {
                                BehaviorManager? leaderManager = ship.GetBehaviorInterface();
                                if (leaderManager != null && leaderManager.CurrentBehavior == BehaviorType.Dock)
                                {
                                    dockTarget = leaderManager.Dock.GetDockTarget();
                                }
                            }
                        }
                        else if (leader.GetBehaviorId() == BehaviorType.Dock)
                        {
                            leader.GetTarget(ref dockTarget);
                        }
                    }
                }
                if (dockTarget != null)
                {
                    ObjectType type = ObjectType.None;
                    dockTarget.QueryObjectType(ref type);
                    if (!follower || (dockTarget.GetPosition() - RequiredOwner.GetPosition()).MagnitudeSquared() < 1000000.0f)
                    {
                        Port.Kind = type == ObjectType.TradelaneRing ? DockingPortKind.TradeLaneRing : DockingPortKind.Dock;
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
                float weight = StateGraph.Weights[(int)CurrentBehavior][behaviorIndex];
                if (Directive.Kind == DirectiveInfoKind.Behavior && Directive.Behavior == (BehaviorType)behaviorIndex)
                {
                    weight = 0.001f;
                }
                if (weight == 0.0f)
                {
                    continue;
                }
                switch (_behaviors[behaviorIndex].Evaluate())
                {
                    case EvaluateResult.Required:
                        weight = 1.0f;
                        break;

                    case EvaluateResult.Refused:
                    case EvaluateResult.Unavailable:
                    case EvaluateResult.Done:
                        weight = 0.0f;
                        break;
                }
                if (weight > 0.0f)
                {
                    Candidates[count].Weight = weight;
                    Candidates[count].Behavior = (BehaviorType)behaviorIndex;
                    if (weight == 1.0f)
                    {
                        forced = true;
                    }
                    count++;
                }
            }

            if (count == 0)
            {
                if (Directive.Kind == DirectiveInfoKind.Behavior)
                {
                    SetBehaviorResult(Directive.Behavior);
                    Directive.Kind = DirectiveInfoKind.None;
                }
                if (CurrentBehavior != DefaultBehavior)
                {
                    SetBehavior(DefaultBehavior, false, null);
                }
            }
            else
            {
                BehaviorType choice = BehaviorType.None;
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

        behavior = this[CurrentBehavior];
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

    public bool SetBehavior(BehaviorType behavior, bool force, ShipAi.Operation? operation)
    {
        BehaviorType nextBehavior = behavior;
        if (Pilot.OwnShip.IsPlayer())
        {
            if (DisabledManeuvers.Contains(behavior) || ManeuversLocked)
            {
                return false;
            }

            if (behavior == BehaviorType.Idle)
            {
                nextBehavior = DefaultBehavior;
                Pilot.Thrust.SetThrottle(0.0f, ThrottleType.Cruise);
                Pilot.Thrust.SetThrottle(0.0f, ThrottleType.Engine);
                Pilot.Thrust.SetAxisThrottle(new Vector(0.0f, 0.0f, 0.0f));
                Pilot.Thrust.SetNudgeVector(new Vector(0.0f, 0.0f, 0.0f));
                Pilot.Thrust.SetStrafeDirection(StrafeDirection.None);
                Pilot.Thrust.EngageAfterburner(false);
            }
        }
        if (CurrentBehavior == nextBehavior && !force)
        {
            return true;
        }

        Behavior? old = CurrentBehavior != BehaviorType.None ? this[CurrentBehavior] : null;
        Behavior? next = nextBehavior != BehaviorType.None ? this[nextBehavior] : null;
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
        EquippedObject? equippedObject = EquippedObject.Cast(RequiredOwner.GetCommonObject());
        if (equippedObject != null)
        {
            equippedObject.OwnBehavior = nextBehavior;
        }
        return result;
    }

    public void LevelShipUp(bool force)
    {
        if (!LevelCamera)
        {
            return;
        }
        Matrix3 orientation = RequiredOwner.GetOrientation();
        if (force && global::System.MathF.Abs(Vector.Dot(orientation.GetK(), new Vector(0.0f, 1.0f, 0.0f))) < TurnHelper.LevelCosine)
        {
            LevelCamera = false;
            if (Pilot.Thrust.GetLevelStatus())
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

        if (CurrentBehavior != BehaviorType.None)
        {
            Behavior behavior = this[CurrentBehavior];
            UpdateNow = true;
            if (CameraMode == CameraView.ThirdPerson && LevelCamera)
            {
                Matrix3 orientation = RequiredOwner.GetOrientation();
                Matrix3 level = Matrix3.Identity;
                LevelShipUp(noInput);
                if (!noInput)
                {
                    ShipUp = CameraUp;
                }
                Vector upDirection = ShipUp;
                if (TurnHelper.TryBuildLevelOrientation(-orientation.GetK(), ref level, TurnHelper.LevelCosine + LevelMargin, upDirection))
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
        if (CurrentBehavior != BehaviorType.None)
        {
            this[CurrentBehavior].UpdateDirection(new Vector(0.0f, 0.0f, 0.0f));
        }
        Direction = default;
    }

    public void UpdateCurrentBehaviorThrottle(float throttle)
    {
        if (CurrentBehavior != BehaviorType.None)
        {
            UpdateNow = true;
            this[CurrentBehavior].UpdateThrottle(throttle);
        }
    }

    public void UpdateCurrentBehaviorEngageEngine(bool engage)
    {
        if (CurrentBehavior != BehaviorType.None)
        {
            this[CurrentBehavior].UpdateEngageEngine(engage);
        }
    }

    public void UpdateCurrentBehaviorCruise(bool cruise)
    {
        if (CurrentBehavior != BehaviorType.None)
        {
            if (PathfindManager.IsClear())
            {
                UpdateNow = true;
                this[CurrentBehavior].UpdateCruise(cruise);
            }
            else
            {
                RequiredOwner.RequestDockCancel(DockCancelReason.CruiseBlocked);
            }
        }
    }

    public void UpdateCurrentBehaviorAfterburner(bool engage)
    {
        if (CurrentBehavior != BehaviorType.None)
        {
            UpdateNow = true;
            this[CurrentBehavior].UpdateAfterburner(engage);
        }
    }

    public void UpdateCurrentBehaviorSlideStrafeBurst(StrafeDirection direction)
    {
        if (CurrentBehavior != BehaviorType.None)
        {
            UpdateNow = true;
            this[CurrentBehavior].UpdateSlideStrafeBurst(direction);
        }
    }

    public void UpdateCurrentBehaviorBrakeReverse(bool brake)
    {
        if (CurrentBehavior != BehaviorType.None)
        {
            UpdateNow = true;
            this[CurrentBehavior].UpdateBrakeReverse(brake);
        }
    }

    public void UpdateCurrentBehaviorAutoLevel(bool autoLevel)
    {
        Pilot.Thrust.SetAutoLevel(autoLevel);
        UpdateCurrentBehaviorDirection(new Vector(0.0f, 0.0f, 0.0f));
    }

    public void UpdateCurrentBehaviorAutoAvoidance(bool autoAvoidance)
    {
        Pilot.Thrust.SetAutoAvoidance(autoAvoidance);
    }

    public void UpdateLevelCamera(bool level)
    {
        LevelCamera = level;
    }

    public bool SetCurrentDirective(DirectiveInfo newDirective, ShipAi.Operation? operation)
    {
        bool result = true;
        Directive.CopyFrom(newDirective);
        if (newDirective.Kind == DirectiveInfoKind.None)
        {
            Directive.Behavior = BehaviorType.Null;
            if (CurrentBehavior != BehaviorType.None)
            {
                this[CurrentBehavior].ClearDirected();
            }
            SetBehavior(DefaultBehavior, false, null);
            Pilot.Formation.SetFollowLeader(null);
            return result;
        }
        if (Directive.FireWeapons == ShipAi.DirectivePriority.MayFight && newDirective.Kind == DirectiveInfoKind.Behavior)
        {
            SetBehavior(newDirective.Behavior, false, operation);
            return result;
        }
        foreach (Behavior behavior in _behaviors)
        {
            behavior.ClearDirected();
        }
        if (newDirective.Kind == DirectiveInfoKind.Behavior)
        {
            result = SetBehavior(Directive.Behavior, true, operation);
        }
        else
        {
            SetBehavior(DefaultBehavior, false, null);
        }
        return result;
    }

    public DirectiveInfo GetCurrentDirective()
    {
        return Directive;
    }

    public ShipAi.OperationResult SetDirectivePriority(ShipAi.DirectivePriority priority)
    {
        if (Directive.Kind != DirectiveInfoKind.None)
        {
            Directive.FireWeapons = priority;
            return ShipAi.OperationResult.Accepted;
        }
        return ShipAi.OperationResult.NoDirective;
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
            CreationType = callback.GetCreationType();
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

    public EvaluateResult ExternalPlayerEvaluate(BehaviorType behavior)
    {
        if ((!ManeuversLocked || behavior == CurrentBehavior) && !DisabledManeuvers.Contains(behavior))
        {
            return this[behavior].EvaluateForPlayer();
        }
        return EvaluateResult.Refused;
    }

    public virtual void Receive(BehaviorEvent message)
    {
        if (CurrentBehavior == BehaviorType.None)
        {
            return;
        }

        switch (message)
        {
            case ObjectGoneEvent gone:
            {
                Pilot.Weapons.ClearGunTargets();
                Ship? ship = Ship.Cast(RequiredOwner.GetCommonObject());
                if (ship != null)
                {
                    ObjectId id = gone.Ship;
                    ship.LeavingSystemUpdate(ref id);
                }
                if (gone.Ship == Pilot.OwnShip.GetId())
                {
                    Pilot.Formation.LeaderGone = false;
                }
                Pilot.ObjectDestroyed(gone.Ship);
                foreach (Behavior behavior in _behaviors)
                {
                    behavior.ObjectDestroyed(gone.Ship);
                }
                if (gone.GateType.IsGate)
                {
                    SpaceObject? leader = null;
                    RequiredOwner.GetFormationLeader(ref leader);
                    if (leader != null && leader.GetId() == gone.Ship && leader.GetId() != RequiredOwner.GetId())
                    {
                        Pilot.Formation.LeaderGone = gone.Gate != ObjectId.None;
                    }
                    this[CurrentBehavior].Notify(message);
                }
                if (gone.GateType is ObjectType.JumpGate or ObjectType.JumpHole && Pilot.OwnShip.IsPlayer() && CurrentBehavior == BehaviorType.Formation &&
                    gone.Ship == Pilot.OwnShip.GetId())
                {
                    SetBehavior(DefaultBehavior, true, null);
                }
                break;
            }

            case ManeuverEvent maneuver:
            {
                if (Directive.Kind == DirectiveInfoKind.Maneuver && maneuver.Maneuver == Directive.Behavior)
                {
                    BehaviorType behavior = Directive.Behavior;
                    Directive.Kind = DirectiveInfoKind.None;
                    Directive.Behavior = BehaviorType.None;
                    SetBehaviorResult(behavior);
                }
                break;
            }

            case TradelaneEvent laneEvent:
            {
                SpaceObject? leader = Pilot.Formation.GetFormationLeader();
                if (leader != null && leader.GetId() == laneEvent.Ship)
                {
                    Pilot.Formation.SetFormationInfo(laneEvent.Enter, laneEvent.EntryRing, laneEvent.NextRing,
                        laneEvent.Instant);
                }
                this[CurrentBehavior].Notify(message);
                break;
            }

            case FormationEvent formationEvent:
            {
                SpaceObject? leader = Pilot.Formation.GetFormationLeader();
                if (leader != null && leader.GetId() == formationEvent.Leader && formationEvent.DockHostType is ObjectType.DockingRing or ObjectType.Station)
                {
                    Pilot.Formation.LeaderDocking = formationEvent.Docking;
                }
                break;
            }

            case DamageEvent damage:
                Pilot.Surroundings.OnDamage(damage);
                break;

            case MissileEvent missile:
                Pilot.Surroundings.AddMissile(missile);
                break;

            case DyingEvent dying:
                if (dying.Ship == Pilot.OwnShip.GetId())
                {
                    SetBehavior(DefaultBehavior, false, null);
                    Stopped = true;
                }
                else
                {
                    Pilot.Formation.SetLeaderDying();
                }
                break;
        }
    }

    public bool GetCameraLevelStatus()
    {
        return CameraMode == CameraView.ThirdPerson && LevelCamera;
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
        Pilot.Personality.CopyFrom(personality);
        Pilot.UpdatePersonality();
    }

    public void GetPersonality(ShipAi.Personality personality)
    {
        personality.CopyFrom(Pilot.Personality);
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
                    case FollowerEventType.AllFollowers:
                        NotifyFollowers(followerEvent.Leader.Get(), followerEvent.Event, 0.0f);
                        break;

                    case FollowerEventType.OneFollower:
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

    public void NotifyFollowers(SpaceObject? leader, FollowerOrder @event, float delay)
    {
        if (delay > 0.0f)
        {
            BehaviorManager.FollowerEvent delayedEvent = new BehaviorManager.FollowerEvent();
            delayedEvent.Type = FollowerEventType.AllFollowers;
            delayedEvent.Leader.CopyFrom(leader);
            delayedEvent.Follower.CopyFrom((SpaceObject?)null);
            delayedEvent.Event = @event;
            delayedEvent.Delay = delay;
            Events.Add(delayedEvent);
        }
        else if (leader != null)
        {
            SpaceObject?[] followers = new SpaceObject?[Formation.ListedFollowers];
            int count = leader.GetFormationFollowers(followers, Formation.ListedFollowers);
            for (int followerIndex = 0; followerIndex < count; followerIndex++)
            {
                if (followers[followerIndex] != null)
                {
                    NotifyFollower(followers[followerIndex], @event, 0.0f);
                }
            }
        }
    }

    public void NotifyFollower(SpaceObject? follower, FollowerOrder @event, float delay)
    {
        if (delay > 0.0f)
        {
            BehaviorManager.FollowerEvent delayedEvent = new BehaviorManager.FollowerEvent();
            delayedEvent.Type = FollowerEventType.OneFollower;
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
            case FollowerOrder.Regroup:
            case FollowerOrder.EndForceAttack:
                if (@event == FollowerOrder.Regroup && followerManager.CurrentBehavior == BehaviorType.Formation)
                {
                    followerManager[BehaviorType.Formation].Update();
                }
                followerManager.Pilot.Formation.SetForceAttack(false);
                break;

            case FollowerOrder.ForceAttack:
                followerManager.Pilot.Formation.SetForceAttack(true);
                break;

            case FollowerOrder.RelayEndForceAttack:
                followerManager.NotifyFollowers(followerManager.Owner.Get(), FollowerOrder.EndForceAttack, 0.0f);
                break;
        }
    }

    public float GetClosestTrailingShip()
    {
        return Pilot.Surroundings.GetClosestTrailingShip();
    }

    public void EnableManeuver(BehaviorType maneuver, bool enable)
    {
        if (maneuver == BehaviorType.None)
        {
            return;
        }
        if (enable)
        {
            DisabledManeuvers.Remove(maneuver);
        }
        else
        {
            DisabledManeuvers.Add(maneuver);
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
        if (CurrentBehavior == BehaviorType.Dock && Port.Valid && Port.Kind == DockingPortKind.Dock)
        {
            DockBehavior dock = Dock;
            portObject = dock.Target.Get();
            portIndex = dock.DockIndex;
            return true;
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
        public ScanListLock(Surroundings surroundings)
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

        private readonly Surroundings _surroundings;
    }

    public static BehaviorManager Require(SpaceObject gameObject) =>
        GetOrCreate(gameObject) ?? throw new InvalidOperationException("The object takes no behavior manager.");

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
