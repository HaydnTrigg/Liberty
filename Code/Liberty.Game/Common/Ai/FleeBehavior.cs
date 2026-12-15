namespace Liberty.Game.Common.Ai;

public class FleeBehavior : Behavior
{
    public bool Started;
    public ShipAi.IContentCallback.FleeReason Reason;
    public FleeDestinationType DestinationType;
    public bool FleeingWithLeader;
    public Behavior Formation => Manager[BehaviorType.Formation];
    public bool ResumeSavedDirective;
    public ShipAi.GotoDirective SavedGoto = new();
    public ShipAi.DockDirective SavedDock = new();

    public FleeBehavior(SpaceObject owner, BehaviorManager manager, PilotState pilot) : base(owner, manager, pilot)
    {
        Started = false;
        FleeingWithLeader = false;
        DestinationType = FleeDestinationType.None;
        Reason = ShipAi.IContentCallback.FleeReason.Other;
    }

    public override EvaluateResult Evaluate()
    {
        FleeingWithLeader = false;
        EvaluateResult status = EvaluateResult.Refused;
        if (Pilot.Personality.Job.FleeWhenLeaderFleesStyle)
        {
            SpaceObject? leader = Pilot.Formation.GetFormationLeader();
            if (leader != null && BehaviorManager.Require(leader).CurrentBehavior == BehaviorType.Flee)
            {
                FleeingWithLeader = true;
                Started = true;
                Reason = ShipAi.IContentCallback.FleeReason.LeaderFled;
            }
        }
        if (Started)
        {
            return EvaluateResult.Required;
        }

        float shield = 0.0f;
        float maxShield = 0.0f;
        Pilot.RequiredShip.GetShieldStatus(ref shield, ref maxShield);
        bool flee = (Pilot.OwnShip.GetHitPoints() + shield) / (Pilot.OwnShip.GetMaxHitPoints() + maxShield) <
            Pilot.Personality.Job.FleeWhenHullDamagedPercent;
        if (flee)
        {
            Reason = ShipAi.IContentCallback.FleeReason.Damaged;
        }
        if (Pilot.Targets.Threat > Pilot.Personality.GetToughnessRatio(Pilot.Personality.Job.FleeSceneThreatStyle))
        {
            flee = true;
            Reason = ShipAi.IContentCallback.FleeReason.SceneTooTough;
        }
        if (Pilot.Personality.Job.FleeNoWeaponsStyle && !Pilot.Weapons.HasWeapons())
        {
            flee = true;
            Reason = ShipAi.IContentCallback.FleeReason.NoWeapons;
        }
        if (flee)
        {
            status = EvaluateResult.Required;
        }
        return status;
    }

    public override BehaviorStatus Update()
    {
        if (!Started)
        {
            Started = true;
            float range = 500.0f;
            FleeDestinationType destinationType = FleeDestinationType.None;
            ObjectId destinationObject = ObjectId.None;
            Vector destinationPosition = default;
            if (!Manager.RequestFleeDestination(Reason, ref destinationType, ref destinationPosition, ref destinationObject, ref range))
            {
                destinationType = FleeDestinationType.Position;
                ref readonly Vector center = ref Pilot.OwnShip.GetCenter();
                destinationPosition = new Vector(center.X + 10000.0f, center.Y, center.Z);
                range = 500.0f;
            }
            DestinationType = destinationType;
            switch (destinationType)
            {
                case FleeDestinationType.Object:
                case FleeDestinationType.Position:
                {
                    ShipAi.GotoDirective directive = new ShipAi.GotoDirective();
                    if (destinationType == FleeDestinationType.Position)
                    {
                        directive.GotoType = GotoType.Position;
                        directive.Position = destinationPosition;
                    }
                    else
                    {
                        directive.GotoType = GotoType.Object;
                        directive.Target = destinationObject;
                    }
                    directive.Range = range;
                    ResumeSavedDirective = false;
                    DirectiveInfo current = Manager.GetCurrentDirective();
                    if (current.Behavior == BehaviorType.Goto && Manager.Goto.GetDirective(SavedGoto))
                    {
                        ResumeSavedDirective = true;
                    }
                    Manager.Goto.SetDirective(directive);
                    Manager.Goto.Activate();
                    break;
                }

                case FleeDestinationType.Dock:
                {
                    ShipAi.DockDirective directive = new ShipAi.DockDirective();
                    directive.Target = destinationObject;
                    ResumeSavedDirective = false;
                    DirectiveInfo current = Manager.GetCurrentDirective();
                    if (current.Behavior == BehaviorType.Dock && Manager.Dock.GetDirective(SavedDock))
                    {
                        ResumeSavedDirective = true;
                    }
                    Manager.Dock.SetDirective(directive);
                    Manager.Dock.Activate();
                    break;
                }

                default:
                    GameLog.Error("FleeBehavior.Update has an uninitialized flee type from the callback.");
                    break;
            }
        }

        if (FleeingWithLeader)
        {
            Formation.Activate();
            Formation.SetDeltaTime(DeltaTime);
            Formation.Update();
        }
        else
        {
            BehaviorStatus result;
            switch (DestinationType)
            {
                case FleeDestinationType.Object:
                case FleeDestinationType.Position:
                    Manager.Goto.SetDeltaTime(DeltaTime);
                    result = Manager.Goto.Update();
                    break;

                case FleeDestinationType.Dock:
                    Manager.Dock.SetDeltaTime(DeltaTime);
                    result = Manager.Dock.Update();
                    break;

                default:
                    result = BehaviorStatus.Finished;
                    break;
            }
            if (result == BehaviorStatus.Finished || result == BehaviorStatus.Failed)
            {
                Started = false;
                Manager.SetBehaviorResult(BehaviorType.Flee);
                return Result = BehaviorStatus.Finished;
            }
        }
        return Result = BehaviorStatus.Running;
    }

    public override void Activate()
    {
        if (Started)
        {
            if (FleeingWithLeader)
            {
                Formation.Activate();
            }
            else if (DestinationType == FleeDestinationType.Object || DestinationType == FleeDestinationType.Position)
            {
                Manager.Goto.Activate();
            }
            else if (DestinationType == FleeDestinationType.Dock)
            {
                Manager.Dock.Activate();
            }
        }
    }

    public override void Deactivate()
    {
        if (FleeingWithLeader)
        {
            Formation.Deactivate();
            return;
        }
        switch (DestinationType)
        {
            case FleeDestinationType.Object:
            case FleeDestinationType.Position:
            {
                Manager.Goto.Deactivate();
                DirectiveInfo current = Manager.GetCurrentDirective();
                if (current.Behavior == BehaviorType.Goto && ResumeSavedDirective)
                {
                    Manager.Goto.SetDirective(SavedGoto);
                }
                break;
            }

            case FleeDestinationType.Dock:
            {
                Manager.Dock.Deactivate();
                Manager.Dock.Finish();
                DirectiveInfo current = Manager.GetCurrentDirective();
                if (current.Behavior == BehaviorType.Dock && ResumeSavedDirective)
                {
                    Manager.Dock.SetDirective(SavedDock);
                }
                break;
            }
        }
    }

    public override void Notify(BehaviorEvent @event)
    {
        if (FleeingWithLeader)
        {
            Formation.Notify(@event);
            return;
        }
        switch (DestinationType)
        {
            case FleeDestinationType.Object:
            case FleeDestinationType.Position:
                Manager.Goto.Notify(@event);
                break;

            case FleeDestinationType.Dock:
                Manager.Dock.Notify(@event);
                break;

            default:
                GameLog.Error("FleeBehavior.Notify failed because of uninitialized values.");
                break;
        }
    }
}
