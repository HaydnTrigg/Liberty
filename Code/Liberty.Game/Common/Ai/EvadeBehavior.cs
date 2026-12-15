using System;

namespace Liberty.Game.Common.Ai;

public class EvadeBehavior : Behavior
{
    public override void ObjectDestroyed(ObjectId id)
    {
        if (Threat.Get() is SpaceObject threat && threat.GetId() == id)
        {
            Threat.Set(null);
        }
    }

    public EvadeMode Mode;
    public readonly DodgeIdea Dodge;
    public readonly BreakAwayIdea BreakAway;
    public readonly DodgeMissileIdea DodgeMissile;
    public readonly AfterburnerIdea Afterburner;
    public Watcher<SpaceObject> Threat = new();
    public float DodgeTime;
    public float BreakTime;
    public float EvadeTimer;
    public bool ForcedBreak;
    public bool DodgeMore;
    public bool NoDodge;
    public bool NoBreak;
    public float DodgeAheadCosine;
    public float ThreatAheadCosine;

    private SpaceObject RequiredThreat => Threat.Get() ?? throw new InvalidOperationException("The evade has no threat.");

    protected override void Destruct()
    {
        Threat.Delete();
        DodgeMissile.Delete();
        BreakAway.Delete();
        Dodge.Delete();
        base.Destruct();
    }

    public EvadeBehavior(SpaceObject owner, BehaviorManager manager, PilotState pilot) : base(owner, manager, pilot)
    {
        Threat.Set(null);
        ForcedBreak = false;
        DodgeMore = false;
        Mode = EvadeMode.None;
        NoDodge = false;
        NoBreak = false;
        DodgeAheadCosine = 0.0f;
        BreakTime = 3.0f;
        ThreatAheadCosine = 0.707f;
        Dodge = new(owner, pilot, manager);
        Dodge.SetConeAngle(MathConstants.Pi / 2);
        Dodge.SetHoldDistance(50.0f);
        Dodge.SetIntervalTime(6.0f);
        BreakAway = new(owner, pilot, manager);
        DodgeMissile = new(owner, pilot, manager);
        Afterburner = new(owner, pilot, manager);
        DodgeTime = 10.0f;
        EvadeTimer = 0.0f;
    }

    public override EvaluateResult Evaluate()
    {
        EvaluateResult status = EvaluateResult.Refused;
        if (Pilot.Personality.Job.ForceAttackFormation && Pilot.Surroundings.EvadeBreakActive())
        {
            ForcedBreak = true;
            EvadeTimer = DodgeTime;
            status = EvaluateResult.Required;
        }
        if (Pilot.Surroundings.IsMissileNear())
        {
            return EvaluateResult.Required;
        }
        if (Pilot.Formation.IsFollowing())
        {
            return EvaluateResult.Refused;
        }

        Threat.Set(Pilot.Surroundings.FindThreat(Pilot.Personality.EvadeDodge.EvadeActivateRange));
        if (Threat.Get() != null)
        {
            SpaceObject? target = null;
            RequiredThreat.GetTarget(ref target);
            if (target != null)
            {
                if (TurnHelper.GetCurrentSpeed(Threat.Get()) > 1.0f &&
                    TurnHelper.IsClear(RequiredThreat.GetPosition(), Owner, ThreatAheadCosine) &&
                    target.GetId() == Pilot.OwnShip.GetId())
                {
                    return EvaluateResult.Allowed;
                }
                SpaceObject?[] followers = new SpaceObject?[Formation.ListedFollowers];
                int count = Owner.GetFormationFollowers(followers, Formation.ListedFollowers);
                for (int followerIndex = 0; followerIndex < count; followerIndex++)
                {
                    if (followers[followerIndex] is SpaceObject follower && TurnHelper.IsClear(RequiredThreat.GetPosition(), follower, ThreatAheadCosine) &&
                        target.GetId() == follower.GetId())
                    {
                        return EvaluateResult.Allowed;
                    }
                }
            }
        }
        return status;
    }

    public override void FrameUpdate()
    {
        ForcedBreak = false;
        if (Pilot.Personality.Job.ForceAttackFormation)
        {
            ForcedBreak = Pilot.Surroundings.EvadeBreakActive();
        }
        if (ForcedBreak)
        {
            EvadeTimer = DodgeTime;
        }
        if (!DodgeMore)
        {
            DodgeMore = Pilot.Surroundings.EvadeDodgeMoreActive();
        }
    }

    public override BehaviorStatus Update()
    {
        if (!Pilot.OwnShip.IsPlayer() &&
            (Threat.Get() == null || !TurnHelper.IsClear(RequiredThreat.GetPosition(), Owner, ThreatAheadCosine)))
        {
            return Result = BehaviorStatus.Finished;
        }

        EvadeMode oldMode = Mode;
        if (Pilot.Surroundings.IsMissileNear())
        {
            Mode = EvadeMode.Missile;
        }
        else if (Pilot.Surroundings.BrakeReverseActive())
        {
            Mode = EvadeMode.BrakeReverse;
        }
        else if (!NoDodge && EvadeTimer < DodgeTime)
        {
            Mode = EvadeMode.Dodge;
        }
        else if (!NoBreak && BreakTime + DodgeTime > EvadeTimer)
        {
            Mode = EvadeMode.Break;
        }
        else
        {
            return Result = BehaviorStatus.Finished;
        }

        if (oldMode != Mode)
        {
            ShipAi.Personality.FormationUse formation = Pilot.Personality.Formation;
            if (Mode == EvadeMode.Dodge)
            {
                if (formation.BreakApartFormationOnEvadeDodge)
                {
                    Pilot.Formation.BreakFormation(formation.BreakFormationOnEvadeDodgeTime);
                }
                if (formation.RegroupFormationOnEvadeDodge)
                {
                    Pilot.Formation.Regroup();
                }
            }
            if (Mode == EvadeMode.Break)
            {
                if (formation.BreakApartFormationOnEvadeBreak)
                {
                    Pilot.Formation.BreakFormation(formation.BreakFormationOnEvadeBreakTime);
                }
                if (formation.RegroupFormationOnEvadeBreak)
                {
                    Pilot.Formation.Regroup();
                }
            }
            Deactivate();
        }

        EvadeTimer += DeltaTime;
        switch (Mode)
        {
            case EvadeMode.Missile:
            {
                DodgeMissileStyle style = DodgeMissileStyle.None;
                if (Pilot.Surroundings.IsMissileBreakTime())
                {
                    style = DodgeMissileStyle.Turn;
                }
                else if (Pilot.Surroundings.IsMissileSlideTime())
                {
                    style = DodgeMissileStyle.Nudge;
                }
                else if (Pilot.Surroundings.IsMissileAfterburnTime())
                {
                    style = DodgeMissileStyle.Afterburner;
                }
                if (style >= DodgeMissileStyle.Afterburner)
                {
                    DodgeMissile.SetMissile(Pilot.Surroundings.ClosestMissile.Get());
                    DodgeMissile.SetStyle(style);
                    DodgeMissile.Update(DeltaTime);
                }
                return Result = BehaviorStatus.Running;
            }

            case EvadeMode.BrakeReverse:
                if (Threat.Get() != null && !TurnHelper.IsClear(RequiredThreat.GetPosition(), Owner, 0.7f))
                {
                    return Result = BehaviorStatus.Finished;
                }
                BreakAway.SetStyle(BreakAwayStyle.Reverse);
                return Result = BreakAway.Update(DeltaTime) != IdeaStatus.Running ? BehaviorStatus.Finished : BehaviorStatus.Committed;

            case EvadeMode.Dodge:
                if (Threat.Get() != null && !TurnHelper.IsClear(RequiredThreat.GetPosition(), Owner, DodgeAheadCosine))
                {
                    Pilot.Thrust.SetAxisThrottle(new Vector(0.0f, 0.0f, 0.0f));
                    Pilot.Thrust.SetNudgeVector(new Vector(0.0f, 0.0f, 0.0f));
                    Pilot.Thrust.SetThrottle(1.0f, ThrottleType.Engine);
                    return Result = BehaviorStatus.Committed;
                }
                if (DodgeMore)
                {
                    ShipAi.Personality.EvadeDodgeUse evade = Pilot.Personality.EvadeDodge;
                    Dodge.SetConeAngle((MathConstants.Pi / 2 < evade.EvadeDodgeConeAngle * 3.0f) ? MathConstants.Pi / 2 : evade.EvadeDodgeConeAngle * 3.0f);
                    Dodge.SetWaggleAxisConeAngle((MathConstants.Pi / 2 < evade.EvadeDodgeWaggleAxisConeAngle * 3.0f) ? MathConstants.Pi / 2 : evade.EvadeDodgeWaggleAxisConeAngle * 3.0f);
                    float interval = evade.EvadeDodgeIntervalTime;
                    Dodge.SetIntervalTime(interval > 1.0f ? interval * 0.5f : interval * 2.0f);
                    Dodge.SetTurnThrottle(1.0f);
                    Dodge.SetSlideThrottle(1.0f);
                }
                Dodge.Update(DeltaTime);
                if (TurnHelper.IsReachable(Pilot.OwnShip, RequiredThreat, 50.0f))
                {
                    Afterburner.Update(DeltaTime);
                }
                else
                {
                    Afterburner.Stop();
                }
                return Result = BehaviorStatus.Committed;

            case EvadeMode.Break:
                return Result = BreakAway.Update(DeltaTime) != IdeaStatus.Running ? BehaviorStatus.Finished : BehaviorStatus.Committed;
        }
        return Result = BehaviorStatus.Finished;
    }

    public override void Activate()
    {
        base.Activate();
        Mode = EvadeMode.None;
        SetAvoidance(true);
        EvadeTimer = 0.0f;
        Dodge.SetThreat(Threat.Get());
        BreakAway.SetThreat(Threat.Get());
        if (Pilot.OwnShip.IsPlayer())
        {
            float throttle = 1.0f;
            Owner.GetThrottle(ref throttle);
            Dodge.SetThrottle(throttle);
            BreakAway.SetThrottle(throttle);
        }

        ShipAi.Personality.EvadeDodgeUse evade = Pilot.Personality.EvadeDodge;
        ShipAi.Personality.EvadeBreakUse evadeBreak = Pilot.Personality.EvadeBreak;
        Dodge.SetConeAngle(evade.EvadeDodgeConeAngle);
        Dodge.SetConeAngleVariance(evade.EvadeDodgeConeAngleVariancePercent);
        Dodge.SetWaggleAxisConeAngle(evade.EvadeDodgeWaggleAxisConeAngle);
        Dodge.SetRollAngle(evade.EvadeDodgeRollAngle);
        Dodge.SetIntervalTime(evade.EvadeDodgeIntervalTime);
        Dodge.SetIntervalVariance(evade.EvadeDodgeIntervalTimeVariancePercent);
        Dodge.SetHoldDistance(evade.EvadeDodgeDistance);
        DodgeTime = evade.EvadeDodgeTime;
        BreakTime = evadeBreak.EvadeBreakTime;
        Dodge.SetTurnThrottle(evade.EvadeDodgeTurnThrottle);
        Dodge.SetSlideThrottle(evade.EvadeDodgeSlideThrottle);
        Dodge.SetCorkscrewTurnThrottle(evade.EvadeDodgeCorkscrewTurnThrottle);
        Dodge.SetRollThrottle(evade.EvadeDodgeCorkscrewRollThrottle);
        Dodge.SetRollFlip(evade.EvadeDodgeCorkscrewRollFlipDirection);
        ((IDirectionPicker)Dodge).Weights = evade.EvadeDodgeDirectionWeight;
        DodgeStyle dodgeStyle = PickDodgeStyle();
        Dodge.SetStyle(dodgeStyle);
        if (dodgeStyle == DodgeStyle.Slide)
        {
            DodgeAheadCosine = (float)(-global::System.Math.Cos(MathConstants.Pi / 3));
        }

        float total = evadeBreak.EvadeBreakStyleWeight[(int)BreakAwayStyle.Outrun];
        total += evadeBreak.EvadeBreakStyleWeight[(int)BreakAwayStyle.Sideways];
        total += evadeBreak.EvadeBreakStyleWeight[(int)BreakAwayStyle.Reverse];
        float pick = GameRandom.NextSingle() * total;
        BreakAwayStyle breakStyle;
        if (pick < evadeBreak.EvadeBreakStyleWeight[(int)BreakAwayStyle.Reverse])
        {
            breakStyle = BreakAwayStyle.Reverse;
        }
        else if (pick < evadeBreak.EvadeBreakStyleWeight[(int)BreakAwayStyle.Outrun] + evadeBreak.EvadeBreakStyleWeight[(int)BreakAwayStyle.Reverse])
        {
            breakStyle = BreakAwayStyle.Sideways;
        }
        else
        {
            breakStyle = BreakAwayStyle.Outrun;
        }
        BreakAway.SetStyle(breakStyle);
        BreakAway.SetAttemptReverseTime(evadeBreak.EvadeBreakAttemptReverseTime);
        BreakAway.SetReverseDistance(evadeBreak.EvadeBreakReverseDistance);
        BreakAway.SetTurnThrottle(evadeBreak.EvadeBreakTurnThrottle);
        BreakAway.SetRollThrottle(evadeBreak.EvadeBreakRollThrottle);
        BreakAway.SetIntervalTime(evadeBreak.EvadeBreakIntervalTime);
        ((IDirectionPicker)BreakAway).Weights = evadeBreak.EvadeBreakDirectionWeight;
        float spread = evadeBreak.EvadeBreakAfterburnerDelay;
        spread *= evadeBreak.EvadeBreakAfterburnerDelayVariancePercent;
        float jitter = GameRandom.NextSingle() * spread;
        BreakAway.SetAfterburnerDelay(evadeBreak.EvadeBreakAfterburnerDelay - jitter);
        if (Pilot.OwnShip.IsPlayer())
        {
            Dodge.SetDirection(-Pilot.OwnShip.GetOrientation().GetK());
        }
    }

    public override void Deactivate()
    {
        DodgeMore = false;
        Dodge.Stop();
        BreakAway.Stop();
        DodgeMissile.Stop();
        Afterburner.Stop();
        base.Deactivate();
    }

    protected DodgeStyle PickDodgeStyle()
    {
        float[] weights = Pilot.Personality.EvadeDodge.EvadeDodgeStyleWeight;
        float total = weights[(int)DodgeStyle.Waggle];
        total += weights[(int)DodgeStyle.RandomTurn];
        total += weights[(int)DodgeStyle.Slide];
        total += weights[(int)DodgeStyle.Corkscrew];
        float pick = GameRandom.NextSingle() * total;
        float sum = weights[(int)DodgeStyle.Waggle];
        if (pick < sum)
        {
            return DodgeStyle.Waggle;
        }
        sum += weights[(int)DodgeStyle.RandomTurn];
        if (pick < sum)
        {
            return DodgeStyle.RandomTurn;
        }
        sum += weights[(int)DodgeStyle.Slide];
        if (pick < sum)
        {
            return DodgeStyle.Slide;
        }
        return DodgeStyle.Corkscrew;
    }
}
