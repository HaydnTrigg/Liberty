namespace Liberty.Game.Common.Ai;

public class BuzzBehavior : Behavior
{
    public const int StateHeadToward = 0;
    public const int StatePassBy = 1;
    public const int StateHeadAway = 2;

    public MoveIdea Move = new();
    public FaceIdea Face = new();
    public AfterburnerIdea Afterburner = new();
    public DodgeIdea Dodge = new();
    public BreakAwayIdea BreakAway = new();
    public float FlyAlongTimer;
    public float FlyAlongTime;
    public float AlignedTimer;
    public float AfterburnerDelay;
    public int BuzzState;
    public int HeadTowardStyle;
    public int PassByStyle;
    public float HeadTowardDistance;
    public float PassByDistance;
    public float PassByTime;
    public float PassByTimer;
    public float HeadAwayTime;
    public float HeadAwayTimer;
    public float FlyAlongDistance;
    public float PassByRollThrottle;
    public float EngineThrottle;
    public float TurnThrottle;

    protected override void Destruct()
    {
        BreakAway.Delete();
        Dodge.Delete();
        Face.Delete();
        Move.Delete();
        base.Destruct();
    }

    public BuzzBehavior() : base()
    {
        AfterburnerDelay = 1.5f;
        BuzzState = StateHeadToward;
        HeadTowardStyle = 0;
        PassByStyle = 0;
        PassByTimer = 0.0f;
        HeadAwayTimer = 0.0f;
        PassByRollThrottle = 0.0f;
        EngineThrottle = 1.0f;
        TurnThrottle = 1.0f;
        HeadTowardDistance = 500.0f;
        PassByDistance = 100.0f;
        PassByTime = 3.0f;
        HeadAwayTime = 6.0f;
    }

    public override bool Initialize(SpaceObject? ship, BehaviorManager? manager, PilotState? pilotState)
    {
        bool initialized = base.Initialize(ship, manager, pilotState);
        if (initialized)
        {
            Move.Initialize(Owner, Pilot, manager);
            Move.SetArrivalStyle(2);
            Move.SetThrustAngle(MathConstants.Pi);
            Move.SetEngineMode(0);
            Move.SetArriveDistance(0.0f);
            Face.Initialize(Owner, Pilot, manager);
            Afterburner.Initialize(Owner, Pilot, manager);
            Dodge.Initialize(Owner, Pilot, manager);
            BreakAway.Initialize(Owner, Pilot, manager);
        }
        return initialized;
    }

    public override void Activate()
    {
        base.Activate();
        SetAvoidance(true, 3);
        FlyAlongDistance = 300.0f;
        FlyAlongTimer = 0.0f;
        RandomPoints.VectorOfLength(1.0f);
        FlyAlongTime = 5.0f;
        AlignedTimer = 0.0f;
        BuzzState = StateHeadToward;
        PassByTimer = 0.0f;
        HeadAwayTimer = 0.0f;

        ShipAi.Personality.BuzzHeadTowardUse head = Pilot.Personality.BuzzHeadToward;
        ShipAi.Personality.BuzzPassByUse pass = Pilot.Personality.BuzzPassBy;

        float total = head.BuzzHeadTowardStyleWeight[1];
        total += head.BuzzHeadTowardStyleWeight[2];
        total += head.BuzzHeadTowardStyleWeight[0];
        float pick = GameRandom.NextSingle() * total;
        if (pick < head.BuzzHeadTowardStyleWeight[1])
        {
            HeadTowardStyle = 1;
        }
        else if (pick < head.BuzzHeadTowardStyleWeight[2] + head.BuzzHeadTowardStyleWeight[1])
        {
            HeadTowardStyle = 2;
        }
        else
        {
            HeadTowardStyle = 0;
        }

        total = pass.BuzzPassByStyleWeight[0];
        total += pass.BuzzPassByStyleWeight[2];
        total += pass.BuzzPassByStyleWeight[1];
        pick = GameRandom.NextSingle() * total;
        if (pick < pass.BuzzPassByStyleWeight[0])
        {
            PassByStyle = 1;
        }
        else if (pick < pass.BuzzPassByStyleWeight[2] + pass.BuzzPassByStyleWeight[0])
        {
            PassByStyle = 2;
        }
        else
        {
            PassByStyle = 0;
        }

        HeadTowardDistance = head.BuzzMinDistanceToHeadToward;
        pick = GameRandom.NextSingle();
        float spread = pick * 2.0f - 1.0f;
        HeadTowardDistance *= spread * head.BuzzMinDistanceToHeadTowardVariancePercent + 1.0f;
        HeadAwayTime = head.BuzzMaxTimeToHeadAway;
        PassByDistance = pass.BuzzDistanceToPassBy;
        PassByTime = pass.BuzzPassByTime;
        EngineThrottle = head.BuzzHeadTowardEngineThrottle;
        TurnThrottle = head.BuzzHeadTowardTurnThrottle;

        Dodge.SetThrottle(EngineThrottle);
        Dodge.SetConeAngle(head.BuzzDodgeConeAngle);
        Dodge.SetConeAngleVariance(head.BuzzDodgeConeAngleVariancePercent);
        Dodge.SetWaggleAxisConeAngle(head.BuzzDodgeWaggleAxisConeAngle);
        Dodge.SetRollAngle(head.BuzzDodgeRollAngle);
        Dodge.SetTurnThrottle(head.BuzzDodgeTurnThrottle);
        ((IDirectionPicker)Dodge).SetWeights(head.BuzzDodgeDirectionWeight[0], head.BuzzDodgeDirectionWeight[1],
            head.BuzzDodgeDirectionWeight[2], head.BuzzDodgeDirectionWeight[3]);
        Dodge.SetRollThrottle(head.BuzzHeadTowardRollThrottle);
        Dodge.SetRollFlip(head.BuzzHeadTowardRollFlipDirection);
        Dodge.SetSlideThrottle(head.BuzzSlideThrottle);
        ((IDirectionPicker)BreakAway).SetWeights(pass.BuzzBreakDirectionWeight[0], pass.BuzzBreakDirectionWeight[1],
            pass.BuzzBreakDirectionWeight[2], pass.BuzzBreakDirectionWeight[3]);
        PassByRollThrottle = pass.BuzzPassByRollThrottle;
    }

    public override void Deactivate()
    {
        Face.Stop();
        Move.Stop();
        Afterburner.Stop();
        Dodge.Stop();
        BreakAway.Stop();
        base.Deactivate();
    }

    public override int Evaluate()
    {
        int status = 2;
        if (HeadAwayTimer >= HeadAwayTime)
        {
            HeadAwayTimer = 0.0f;
        }
        else if (!Pilot.Formation.IsFollowing())
        {
            SpaceObject? target = Pilot.Targets.GetTarget();
            if (target != null && (TurnHelper.GetObjectType(target) & (ObjectType.Fighter | ObjectType.Freighter)) != 0)
            {
                status = 1;
            }
        }
        return status;
    }

    protected void HeadAway()
    {
        SpaceObject? target = Pilot.Targets.GetTarget();
        Face.SetTargetObject(target.GetId());
        Face.SetThrottle(TurnThrottle);
        Face.FaceObject(target);
        if (Pilot.Surroundings.RollActive())
        {
            Face.SetUpDirection(new Vector(0.0f, 0.0f, 1.0f));
        }
        Face.Update(DeltaTime);
        if (TurnHelper.IsFacing(Pilot.OwnShip, target, 0.0f))
        {
            Afterburner.Update(DeltaTime);
            Move.SetThrottle(1.0f);
        }
        else
        {
            Afterburner.Stop();
            Move.SetThrottle(EngineThrottle);
        }
        Move.SetTargetObject(target.GetId());
        Move.SetDirection(-Pilot.OwnShip.GetOrientation().GetK());
        Move.Update(DeltaTime);
    }

    public override int Update()
    {
        ShipInfo targetInfo = new ShipInfo(Owner, Pilot.Targets.GetTarget());
        if (Owner == null || targetInfo.Ship == null)
        {
            return Result = 3;
        }

        ShipAi.Personality.BuzzHeadTowardUse head = Pilot.Personality.BuzzHeadToward;
        ShipAi.Personality.FormationUse formation = Pilot.Personality.Formation;
        int result = 1;
        if (BuzzState != StateHeadAway && TurnHelper.IsClosing(Pilot.OwnShip, targetInfo, 0.0f) &&
            TurnHelper.GetDistance(Pilot.OwnShip, targetInfo) < FlyAlongDistance)
        {
            ref readonly Matrix3 targetOrientation = ref targetInfo.GetOrientation();
            Face.FaceOrientation(targetOrientation);
            Face.SetTolerance(MathConstants.Pi / 8);
            Face.SetThrottle(1.0f);
            if (Face.Update(DeltaTime) == 1)
            {
                if (AlignedTimer > AfterburnerDelay)
                {
                    Afterburner.Update(DeltaTime);
                }
                AlignedTimer += DeltaTime;
            }
            else
            {
                AlignedTimer = 0.0f;
            }
            Move.SetDirection(targetOrientation);
            Move.SetThrottle(1.0f);
            Move.Update(DeltaTime);
            FlyAlongTimer += DeltaTime;
            result = FlyAlongTimer > FlyAlongTime ? 0 : 1;
        }
        else
        {
            FlyAlongTimer = 0.0f;
            Vector targetCenter = targetInfo.GetCenter();

            if (BuzzState == StateHeadToward)
            {
                if (!TurnHelper.IsWithin(Pilot.OwnShip, targetInfo, HeadTowardDistance))
                {
                    Afterburner.Stop();
                    Face.Stop();
                    Move.Stop();
                    BuzzState = StatePassBy;
                    if (formation.BreakApartFormationOnBuzzHeadToward)
                    {
                        Pilot.Formation.BreakFormation(formation.BreakFormationOnBuzzHeadTowardTime);
                    }
                    if (formation.RegroupFormationOnBuzzHeadToward)
                    {
                        Pilot.Formation.Regroup();
                    }
                }
                else
                {
                    switch (HeadTowardStyle)
                    {
                        case 0:
                            if (head.BuzzHeadTowardRollThrottle == 0.0f)
                            {
                                Afterburner.Update(DeltaTime);
                                Move.SetThrottle(1.0f);
                                Move.SetDirection(-Pilot.OwnShip.GetOrientation().GetK());
                                Move.Update(DeltaTime);
                                Face.FaceDirection(Pilot.OwnShip.GetCenter() - targetCenter);
                                Face.SetThrottle(1.0f);
                                if (Pilot.Surroundings.RollActive())
                                {
                                    Face.SetUpDirection(new Vector(0.0f, 0.0f, 1.0f));
                                }
                                Face.Update(DeltaTime);
                            }
                            else
                            {
                                Afterburner.Update(DeltaTime);
                                Dodge.SetStyle(3);
                                Dodge.SetIntervalTime(head.BuzzDodgeIntervalTime);
                                Dodge.SetIntervalVariance(head.BuzzDodgeIntervalTimeVariancePercent);
                                Dodge.Update(DeltaTime);
                            }
                            break;

                        case 1:
                            Afterburner.Update(DeltaTime);
                            Dodge.SetStyle(2);
                            Dodge.SetIntervalTime(head.BuzzSlideIntervalTime);
                            Dodge.SetIntervalVariance(head.BuzzSlideIntervalTimeVariancePercent);
                            Dodge.Update(DeltaTime);
                            break;

                        case 2:
                            Afterburner.Update(DeltaTime);
                            Dodge.SetStyle(0);
                            Dodge.SetIntervalTime(head.BuzzDodgeIntervalTime);
                            Dodge.SetIntervalVariance(head.BuzzDodgeIntervalTimeVariancePercent);
                            Dodge.Update(DeltaTime);
                            break;
                    }
                    HeadAwayTimer += DeltaTime;
                    result = HeadAwayTimer < HeadAwayTime ? 1 : 2;
                }
            }

            if (BuzzState == StatePassBy)
            {
                if (TurnHelper.IsWithin(Pilot.OwnShip, targetInfo, PassByDistance))
                {
                    Face.Stop();
                    Move.Stop();
                    if (Pilot.Surroundings.AfterburnerActive())
                    {
                        Afterburner.Update(DeltaTime);
                    }
                    else
                    {
                        Afterburner.Stop();
                    }
                    BuzzState = StateHeadAway;
                    if (formation.BreakApartFormationOnBuzzPassBy)
                    {
                        Pilot.Formation.BreakFormation(formation.BreakFormationOnBuzzPassByTime);
                    }
                    if (formation.RegroupFormationOnBuzzPassBy)
                    {
                        Pilot.Formation.Regroup();
                    }
                    if (Pilot.Personality.BuzzPassBy.BuzzDropBombOnPassBy)
                    {
                        Pilot.Weapons.DropMines();
                    }
                }
                else if (!TurnHelper.IsWithin(Pilot.OwnShip, targetInfo, HeadTowardDistance))
                {
                    EngineThrottle = 1.0f;
                    TurnThrottle = 1.0f;
                    HeadAway();
                    EngineThrottle = head.BuzzHeadTowardEngineThrottle;
                    TurnThrottle = head.BuzzHeadTowardTurnThrottle;
                    result = 0;
                }
                else
                {
                    float angle = TurnHelper.GetAngle(Pilot.OwnShip.GetOrientation(), Pilot.OwnShip.GetCenter(),
                        targetInfo.GetCenter());
                    switch (HeadTowardStyle)
                    {
                        case 0:
                            if (angle < MathConstants.Pi / 8 && head.BuzzHeadTowardRollThrottle != 0.0f)
                            {
                                Dodge.SetStyle(3);
                                Dodge.SetIntervalTime(head.BuzzDodgeIntervalTime);
                                Dodge.SetIntervalVariance(head.BuzzDodgeIntervalTimeVariancePercent);
                                Dodge.Update(DeltaTime);
                            }
                            else
                            {
                                HeadAway();
                            }
                            break;

                        case 1:
                            if (angle < MathConstants.Pi / 16)
                            {
                                Dodge.SetStyle(2);
                                Dodge.SetIntervalTime(head.BuzzSlideIntervalTime);
                                Dodge.SetIntervalVariance(head.BuzzSlideIntervalTimeVariancePercent);
                                Dodge.Update(DeltaTime);
                            }
                            else
                            {
                                HeadAway();
                            }
                            break;

                        case 2:
                            if (angle < MathConstants.Pi / 2)
                            {
                                Dodge.SetStyle(0);
                                Dodge.SetIntervalTime(head.BuzzDodgeIntervalTime);
                                Dodge.SetIntervalVariance(head.BuzzDodgeIntervalTimeVariancePercent);
                                Dodge.SetDirection(targetInfo.GetCenter() - Pilot.OwnShip.GetCenter());
                                Dodge.Update(DeltaTime);
                            }
                            else
                            {
                                HeadAway();
                            }
                            break;
                    }
                    result = 0;
                }
            }

            if (BuzzState == StateHeadAway)
            {
                PassByTimer += DeltaTime;
                if (PassByTimer < PassByTime)
                {
                    switch (PassByStyle)
                    {
                        case 0:
                            BreakAway.SetTurnThrottle(Pilot.Personality.BuzzPassBy.BuzzBreakTurnThrottle);
                            BreakAway.SetStyle(1);
                            BreakAway.SetTarget(targetInfo.Ship);
                            BreakAway.Update(DeltaTime);
                            break;

                        case 1:
                            Face.SetTargetObject(0);
                            Face.Turn(new Vector(0.0f, 0.0f, PassByRollThrottle));
                            Face.Update(DeltaTime);
                            Move.SetTargetObject(0);
                            Move.SetThrottle(1.0f);
                            Move.SetDirection(-Pilot.OwnShip.GetOrientation().GetK());
                            Move.Update(DeltaTime);
                            break;

                        case 2:
                            Pilot.Thrust.SetEngine(false);
                            Face.FaceObject(targetInfo.Ship);
                            Face.SetThrottle(1.0f);
                            Face.Update(DeltaTime);
                            break;
                    }
                    result = 0;
                }
                else
                {
                    PassByTimer = 0.0f;
                    HeadAwayTimer = 0.0f;
                    BuzzState = StateHeadToward;
                    result = 2;
                }
            }
        }

        if (Pilot.Surroundings.EvadeBreakActive())
        {
            result = 2;
        }
        return Result = result;
    }
}
