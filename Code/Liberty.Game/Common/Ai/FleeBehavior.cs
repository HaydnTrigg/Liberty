namespace Liberty.Game.Common.Ai;

public class FleeBehavior : Behavior
{
    public override bool Initialize(SpaceObject? owner, BehaviorManager? manager, PilotState? state)
    {
        return base.Initialize(owner, manager, state);
    }

    public bool Started;
    public int Reason;
    public int DestinationType;
    public bool FleeingWithLeader;
    public GotoBehavior? Goto;
    public DockBehavior? Dock;
    public Behavior? Formation;
    public bool ResumeSavedDirective;
    public ShipAi.GotoDirective SavedGoto = new();
    public ShipAi.DockDirective SavedDock = new();

    public FleeBehavior() : base()
    {
        Started = false;
        FleeingWithLeader = false;
        DestinationType = 0;
        Reason = 4;
    }

    public override int Evaluate()
    {
        FleeingWithLeader = false;
        int status = 2;
        if (Pilot.Personality.Job.FleeWhenLeaderFleesStyle)
        {
            SpaceObject? leader = Pilot.Formation.GetFormationLeader();
            if (leader != null && BehaviorManager.GetOrCreate(leader).CurrentBehavior == 4)
            {
                FleeingWithLeader = true;
                Started = true;
                Reason = 1;
            }
        }
        if (Started)
        {
            return 0;
        }

        Goto = (GotoBehavior?)Manager.Behaviors[2];
        Dock = (DockBehavior?)Manager.Behaviors[7];
        Formation = Manager.Behaviors[10];

        float shield = 0.0f;
        float maxShield = 0.0f;
        Pilot.Ship.Get().GetShieldStatus(ref shield, ref maxShield);
        bool flee = (Pilot.OwnShip.GetHitPoints() + shield) / (Pilot.OwnShip.GetMaxHitPoints() + maxShield) <
            Pilot.Personality.Job.FleeWhenHullDamagedPercent;
        if (flee)
        {
            Reason = 2;
        }
        if (Pilot.Targets.Threat > Pilot.Personality.GetToughnessRatio(Pilot.Personality.Job.FleeSceneThreatStyle))
        {
            flee = true;
            Reason = 0;
        }
        if (Pilot.Personality.Job.FleeNoWeaponsStyle && !Pilot.Weapons.HasWeapons())
        {
            flee = true;
            Reason = 3;
        }
        if (flee)
        {
            status = 0;
        }
        return status;
    }

    public override int Update()
    {
        if (!Started)
        {
            Started = true;
            float range = 500.0f;
            int destinationType = 0;
            uint destinationObject = 0;
            Vector destinationPosition = default;
            if (!Manager.RequestFleeDestination(Reason, ref destinationType, ref destinationPosition, ref destinationObject, ref range))
            {
                destinationType = 3;
                ref readonly Vector center = ref Pilot.OwnShip.GetCenter();
                destinationPosition = new Vector(center.X + 10000.0f, center.Y, center.Z);
                range = 500.0f;
            }
            DestinationType = destinationType;
            switch (destinationType)
            {
                case 1:
                case 3:
                {
                    ShipAi.GotoDirective directive = new ShipAi.GotoDirective();
                    if (destinationType == 3)
                    {
                        directive.GotoType = 1;
                        directive.Position = destinationPosition;
                    }
                    else
                    {
                        directive.GotoType = 0;
                        directive.Target = destinationObject;
                    }
                    directive.Range = range;
                    ResumeSavedDirective = false;
                    DirectiveInfo? current = Manager.GetCurrentDirective();
                    if (current != null && current.Behavior == BehaviorTypes.Goto && Goto.GetDirective(SavedGoto))
                    {
                        ResumeSavedDirective = true;
                    }
                    Goto.SetDirective(directive);
                    Goto.Activate();
                    break;
                }

                case 2:
                {
                    ShipAi.DockDirective directive = new ShipAi.DockDirective();
                    directive.Target = destinationObject;
                    ResumeSavedDirective = false;
                    DirectiveInfo? current = Manager.GetCurrentDirective();
                    if (current != null && current.Behavior == BehaviorTypes.Dock && Dock.GetDirective(SavedDock))
                    {
                        ResumeSavedDirective = true;
                    }
                    Dock.SetDirective(directive);
                    Dock.Activate();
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
            int result;
            switch (DestinationType)
            {
                case 1:
                case 3:
                    Goto.SetDeltaTime(DeltaTime);
                    result = Goto.Update();
                    break;

                case 2:
                    Dock.SetDeltaTime(DeltaTime);
                    result = Dock.Update();
                    break;

                default:
                    result = 2;
                    break;
            }
            if (result == 2 || result == 3)
            {
                Started = false;
                Manager.SetBehaviorResult(4);
                return Result = 2;
            }
        }
        return Result = 1;
    }

    public override void Activate()
    {
        Goto = (GotoBehavior?)Manager.Behaviors[2];
        Dock = (DockBehavior?)Manager.Behaviors[7];
        Formation = Manager.Behaviors[10];
        if (Started)
        {
            if (FleeingWithLeader)
            {
                Formation.Activate();
            }
            else if (DestinationType == 1 || DestinationType == 3)
            {
                Goto.Activate();
            }
            else if (DestinationType == 2)
            {
                Dock.Activate();
            }
        }
    }

    public override void Deactivate()
    {
        Goto = (GotoBehavior?)Manager.Behaviors[2];
        Dock = (DockBehavior?)Manager.Behaviors[7];
        Formation = Manager.Behaviors[10];
        if (FleeingWithLeader)
        {
            Formation.Deactivate();
            return;
        }
        switch (DestinationType)
        {
            case 1:
            case 3:
                if (Goto != null)
                {
                    Goto.Deactivate();
                    DirectiveInfo? current = Manager.GetCurrentDirective();
                    if (current != null && current.Behavior == BehaviorTypes.Goto && ResumeSavedDirective)
                    {
                        Goto.SetDirective(SavedGoto);
                    }
                }
                break;

            case 2:
                if (Dock != null)
                {
                    Dock.Deactivate();
                    Dock.Finish();
                    DirectiveInfo? current = Manager.GetCurrentDirective();
                    if (current != null && current.Behavior == BehaviorTypes.Dock && ResumeSavedDirective)
                    {
                        Dock.SetDirective(SavedDock);
                    }
                }
                break;
        }
    }

    public override void Notify(BehaviorEvent @event)
    {
        Goto = (GotoBehavior?)Manager.Behaviors[2];
        Dock = (DockBehavior?)Manager.Behaviors[7];
        Formation = Manager.Behaviors[10];
        if (FleeingWithLeader)
        {
            if (Formation != null)
            {
                Formation.Notify(@event);
            }
            return;
        }
        switch (DestinationType)
        {
            case 1:
            case 3:
                if (Goto != null)
                {
                    Goto.Notify(@event);
                }
                break;

            case 2:
                if (Dock != null)
                {
                    Dock.Notify(@event);
                }
                break;

            default:
                GameLog.Error("FleeBehavior.Notify failed because of uninitialized values.");
                break;
        }
    }
}
