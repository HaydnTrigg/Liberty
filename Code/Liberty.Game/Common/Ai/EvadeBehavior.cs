namespace Liberty.Game.Common.Ai;

public class EvadeBehavior : Behavior
{
    public const int ModeNone = 0;
    public const int ModeDodge = 1;
    public const int ModeBreak = 2;
    public const int ModeBrakeReverse = 3;
    public const int ModeMissile = 4;

    public override void ObjectDestroyed(uint id)
    {
        if (Threat.Get() != null && Threat.Get().GetId() == id)
        {
            Threat.Set(null);
        }
    }

    public int Mode;
    public DodgeIdea Dodge = new();
    public BreakAwayIdea BreakAway = new();
    public DodgeMissileIdea DodgeMissile = new();
    public AfterburnerIdea Afterburner = new();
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

    protected override void Destruct()
    {
        Threat.Delete();
        DodgeMissile.Delete();
        BreakAway.Delete();
        Dodge.Delete();
        base.Destruct();
    }

    public EvadeBehavior() : base()
    {
        Threat.Set(null);
        ForcedBreak = false;
        DodgeMore = false;
        Mode = ModeNone;
        NoDodge = false;
        NoBreak = false;
        DodgeAheadCosine = 0.0f;
        BreakTime = 3.0f;
        ThreatAheadCosine = 0.707f;
    }

    public override bool Initialize(SpaceObject? ship, BehaviorManager? manager, PilotState? pilotState)
    {
        bool initialized = base.Initialize(ship, manager, pilotState);
        if (initialized)
        {
            Dodge.Initialize(Owner, Pilot, manager);
            Dodge.SetConeAngle(MathConstants.Pi / 2);
            Dodge.SetHoldDistance(50.0f);
            Dodge.SetIntervalTime(6.0f);
            BreakAway.Initialize(Owner, Pilot, manager);
            DodgeMissile.Initialize(Owner, Pilot, manager);
            Afterburner.Initialize(Owner, Pilot, manager);
            DodgeTime = 10.0f;
            EvadeTimer = 0.0f;
        }
        return initialized;
    }

    public override int Evaluate()
    {
        int status = 2;
        if (Pilot.Personality.Job.ForceAttackFormation && Pilot.Surroundings.EvadeBreakActive())
        {
            ForcedBreak = true;
            EvadeTimer = DodgeTime;
            status = 0;
        }
        if (Pilot.Surroundings.IsMissileNear())
        {
            return 0;
        }
        if (Pilot.Formation.IsFollowing())
        {
            return 2;
        }

        Threat.Set(Pilot.Surroundings.FindThreat(Pilot.Personality.EvadeDodge.EvadeActivateRange));
        if (Threat.Get() != null)
        {
            SpaceObject? target = null;
            Threat.Get().GetTarget(ref target);
            if (target != null)
            {
                if (TurnHelper.GetCurrentSpeed(Threat.Get()) > 1.0f &&
                    TurnHelper.IsClear(Threat.Get().GetPosition(), Owner, ThreatAheadCosine) &&
                    target.GetId() == Pilot.OwnShip.GetId())
                {
                    return 1;
                }
                SpaceObject?[] followers = new SpaceObject?[16];
                int count = Owner.GetFormationFollowers(followers, 16);
                for (int followerIndex = 0; followerIndex < count; followerIndex++)
                {
                    if (followers[followerIndex] != null && TurnHelper.IsClear(Threat.Get().GetPosition(), followers[followerIndex], ThreatAheadCosine) &&
                        target.GetId() == followers[followerIndex].GetId())
                    {
                        return 1;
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

    public override int Update()
    {
        if (!Pilot.OwnShip.IsPlayer() &&
            (Threat.Get() == null || !TurnHelper.IsClear(Threat.Get().GetPosition(), Owner, ThreatAheadCosine)))
        {
            return Result = 2;
        }

        int oldMode = Mode;
        if (Pilot.Surroundings.IsMissileNear())
        {
            Mode = ModeMissile;
        }
        else if (Pilot.Surroundings.BrakeReverseActive())
        {
            Mode = ModeBrakeReverse;
        }
        else if (!NoDodge && EvadeTimer < DodgeTime)
        {
            Mode = ModeDodge;
        }
        else if (!NoBreak && BreakTime + DodgeTime > EvadeTimer)
        {
            Mode = ModeBreak;
        }
        else
        {
            return Result = 2;
        }

        if (oldMode != Mode)
        {
            ShipAi.Personality.FormationUse formation = Pilot.Personality.Formation;
            if (Mode == ModeDodge)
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
            if (Mode == ModeBreak)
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
            case ModeMissile:
            {
                int style = -1;
                if (Pilot.Surroundings.IsMissileBreakTime())
                {
                    style = 1;
                }
                else if (Pilot.Surroundings.IsMissileSlideTime())
                {
                    style = 2;
                }
                else if (Pilot.Surroundings.IsMissileAfterburnTime())
                {
                    style = 0;
                }
                if (style >= 0)
                {
                    DodgeMissile.SetMissile(Pilot.Surroundings.ClosestMissile.Get());
                    DodgeMissile.SetStyle(style);
                    DodgeMissile.Update(DeltaTime);
                }
                return Result = 1;
            }

            case ModeBrakeReverse:
                if (Threat.Get() != null && !TurnHelper.IsClear(Threat.Get().GetPosition(), Owner, 0.7f))
                {
                    return Result = 2;
                }
                BreakAway.SetStyle(2);
                return Result = BreakAway.Update(DeltaTime) != 0 ? 2 : 0;

            case ModeDodge:
                if (Threat.Get() != null && !TurnHelper.IsClear(Threat.Get().GetPosition(), Owner, DodgeAheadCosine))
                {
                    Pilot.Thrust.SetAxisThrottle(new Vector(0.0f, 0.0f, 0.0f));
                    Pilot.Thrust.SetNudgeVector(new Vector(0.0f, 0.0f, 0.0f));
                    Pilot.Thrust.SetThrottle(1.0f, ThrustManager.EngineThrottle);
                    return Result = 0;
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
                if (TurnHelper.IsReachable(Pilot.OwnShip, Threat.Get(), 50.0f))
                {
                    Afterburner.Update(DeltaTime);
                }
                else
                {
                    Afterburner.Stop();
                }
                return Result = 0;

            case ModeBreak:
                return Result = BreakAway.Update(DeltaTime) != 0 ? 2 : 0;
        }
        return Result = 2;
    }

    public override void Activate()
    {
        base.Activate();
        Mode = ModeNone;
        SetAvoidance(true, 3);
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
        ((IDirectionPicker)Dodge).SetWeights(evade.EvadeDodgeDirectionWeight[0], evade.EvadeDodgeDirectionWeight[1],
            evade.EvadeDodgeDirectionWeight[2], evade.EvadeDodgeDirectionWeight[3]);
        int dodgeStyle = PickDodgeStyle();
        Dodge.SetStyle(dodgeStyle);
        if (dodgeStyle == 2)
        {
            DodgeAheadCosine = (float)(-global::System.Math.Cos(MathConstants.Pi / 3));
        }

        float total = evadeBreak.EvadeBreakStyleWeight[1];
        total += evadeBreak.EvadeBreakStyleWeight[0];
        total += evadeBreak.EvadeBreakStyleWeight[2];
        float pick = GameRandom.NextSingle() * total;
        int breakStyle;
        if (pick < evadeBreak.EvadeBreakStyleWeight[2])
        {
            breakStyle = 2;
        }
        else if (pick < evadeBreak.EvadeBreakStyleWeight[1] + evadeBreak.EvadeBreakStyleWeight[2])
        {
            breakStyle = 0;
        }
        else
        {
            breakStyle = 1;
        }
        BreakAway.SetStyle(breakStyle);
        BreakAway.SetAttemptReverseTime(evadeBreak.EvadeBreakAttemptReverseTime);
        BreakAway.SetReverseDistance(evadeBreak.EvadeBreakReverseDistance);
        BreakAway.SetTurnThrottle(evadeBreak.EvadeBreakTurnThrottle);
        BreakAway.SetRollThrottle(evadeBreak.EvadeBreakRollThrottle);
        BreakAway.SetIntervalTime(evadeBreak.EvadeBreakIntervalTime);
        ((IDirectionPicker)BreakAway).SetWeights(evadeBreak.EvadeBreakDirectionWeight[0], evadeBreak.EvadeBreakDirectionWeight[1],
            evadeBreak.EvadeBreakDirectionWeight[2], evadeBreak.EvadeBreakDirectionWeight[3]);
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

    protected int PickDodgeStyle()
    {
        float[] weights = Pilot.Personality.EvadeDodge.EvadeDodgeStyleWeight;
        float total = weights[0];
        total += weights[1];
        total += weights[2];
        total += weights[3];
        float pick = GameRandom.NextSingle() * total;
        float sum = weights[0];
        if (pick < sum)
        {
            return 0;
        }
        sum += weights[1];
        if (pick < sum)
        {
            return 1;
        }
        sum += weights[2];
        if (pick < sum)
        {
            return 2;
        }
        return 3;
    }
}
