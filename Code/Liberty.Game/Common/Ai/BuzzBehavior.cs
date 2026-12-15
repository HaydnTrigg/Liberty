using System;

namespace Liberty.Game.Common.Ai;

public class BuzzBehavior : Behavior
{
    public readonly MoveIdea Move;
    public readonly FaceIdea Face;
    public readonly AfterburnerIdea Afterburner;
    public readonly DodgeIdea Dodge;
    public readonly BreakAwayIdea BreakAway;
    public float FlyAlongTimer;
    public float FlyAlongTime;
    public float AlignedTimer;
    public float AfterburnerDelay;
    public BuzzState BuzzState;
    public HeadTowardStyle HeadTowardStyle;
    public PassByStyle PassByStyle;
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

    public BuzzBehavior(SpaceObject owner, BehaviorManager manager, PilotState pilot) : base(owner, manager, pilot)
    {
        AfterburnerDelay = 1.5f;
        BuzzState = BuzzState.HeadToward;
        HeadTowardStyle = HeadTowardStyle.Straight;
        PassByStyle = PassByStyle.BreakAway;
        PassByTimer = 0.0f;
        HeadAwayTimer = 0.0f;
        PassByRollThrottle = 0.0f;
        EngineThrottle = 1.0f;
        TurnThrottle = 1.0f;
        HeadTowardDistance = 500.0f;
        PassByDistance = 100.0f;
        PassByTime = 3.0f;
        HeadAwayTime = 6.0f;
        Move = new(owner, pilot, manager);
        Move.SetArrivalStyle(ArrivalStyle.KeepMoving);
        Move.SetThrustAngle(MathConstants.Pi);
        Move.SetEngineMode(MoveEngine.Main);
        Move.SetArriveDistance(0.0f);
        Face = new(owner, pilot, manager);
        Afterburner = new(owner, pilot, manager);
        Dodge = new(owner, pilot, manager);
        BreakAway = new(owner, pilot, manager);
    }

    public override void Activate()
    {
        base.Activate();
        SetAvoidance(true);
        FlyAlongDistance = 300.0f;
        FlyAlongTimer = 0.0f;
        RandomPoints.VectorOfLength(1.0f);
        FlyAlongTime = 5.0f;
        AlignedTimer = 0.0f;
        BuzzState = BuzzState.HeadToward;
        PassByTimer = 0.0f;
        HeadAwayTimer = 0.0f;

        ShipAi.Personality.BuzzHeadTowardUse head = Pilot.Personality.BuzzHeadToward;
        ShipAi.Personality.BuzzPassByUse pass = Pilot.Personality.BuzzPassBy;

        float total = head.BuzzHeadTowardStyleWeight[(int)HeadTowardStyle.Slide];
        total += head.BuzzHeadTowardStyleWeight[(int)HeadTowardStyle.Waggle];
        total += head.BuzzHeadTowardStyleWeight[(int)HeadTowardStyle.Straight];
        float pick = GameRandom.NextSingle() * total;
        if (pick < head.BuzzHeadTowardStyleWeight[(int)HeadTowardStyle.Slide])
        {
            HeadTowardStyle = HeadTowardStyle.Slide;
        }
        else if (pick < head.BuzzHeadTowardStyleWeight[(int)HeadTowardStyle.Waggle] + head.BuzzHeadTowardStyleWeight[(int)HeadTowardStyle.Slide])
        {
            HeadTowardStyle = HeadTowardStyle.Waggle;
        }
        else
        {
            HeadTowardStyle = HeadTowardStyle.Straight;
        }

        total = pass.BuzzPassByStyleWeight[(int)PassByStyle.FlyStraight];
        total += pass.BuzzPassByStyleWeight[(int)PassByStyle.EngineKill];
        total += pass.BuzzPassByStyleWeight[(int)PassByStyle.BreakAway];
        pick = GameRandom.NextSingle() * total;
        if (pick < pass.BuzzPassByStyleWeight[(int)PassByStyle.FlyStraight])
        {
            PassByStyle = PassByStyle.FlyStraight;
        }
        else if (pick < pass.BuzzPassByStyleWeight[(int)PassByStyle.EngineKill] + pass.BuzzPassByStyleWeight[(int)PassByStyle.FlyStraight])
        {
            PassByStyle = PassByStyle.EngineKill;
        }
        else
        {
            PassByStyle = PassByStyle.BreakAway;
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
        ((IDirectionPicker)Dodge).Weights = head.BuzzDodgeDirectionWeight;
        Dodge.SetRollThrottle(head.BuzzHeadTowardRollThrottle);
        Dodge.SetRollFlip(head.BuzzHeadTowardRollFlipDirection);
        Dodge.SetSlideThrottle(head.BuzzSlideThrottle);
        ((IDirectionPicker)BreakAway).Weights = pass.BuzzBreakDirectionWeight;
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

    public override EvaluateResult Evaluate()
    {
        EvaluateResult status = EvaluateResult.Refused;
        if (HeadAwayTimer >= HeadAwayTime)
        {
            HeadAwayTimer = 0.0f;
        }
        else if (!Pilot.Formation.IsFollowing())
        {
            SpaceObject? target = Pilot.Targets.GetTarget();
            if (target != null && TurnHelper.GetObjectType(target).IsFighterOrFreighter)
            {
                status = EvaluateResult.Allowed;
            }
        }
        return status;
    }

    protected void HeadAway()
    {
        SpaceObject target = Pilot.Targets.GetTarget() ?? throw new InvalidOperationException("The pilot has no target.");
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

    public override BehaviorStatus Update()
    {
        SpaceObject? target = Pilot.Targets.GetTarget();
        if (target == null)
        {
            return Result = BehaviorStatus.Failed;
        }
        ShipInfo targetInfo = new ShipInfo(Owner, target);

        ShipAi.Personality.BuzzHeadTowardUse head = Pilot.Personality.BuzzHeadToward;
        ShipAi.Personality.FormationUse formation = Pilot.Personality.Formation;
        BehaviorStatus result = BehaviorStatus.Running;
        if (BuzzState != BuzzState.HeadAway && TurnHelper.IsClosing(Pilot.OwnShip, targetInfo, 0.0f) &&
            TurnHelper.GetDistance(Pilot.OwnShip, targetInfo) < FlyAlongDistance)
        {
            ref readonly Matrix3 targetOrientation = ref targetInfo.GetOrientation();
            Face.FaceOrientation(targetOrientation);
            Face.SetTolerance(MathConstants.Pi / 8);
            Face.SetThrottle(1.0f);
            if (Face.Update(DeltaTime) == IdeaStatus.Done)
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
            result = FlyAlongTimer > FlyAlongTime ? BehaviorStatus.Committed : BehaviorStatus.Running;
        }
        else
        {
            FlyAlongTimer = 0.0f;
            Vector targetCenter = targetInfo.GetCenter();

            if (BuzzState == BuzzState.HeadToward)
            {
                if (!TurnHelper.IsWithin(Pilot.OwnShip, targetInfo, HeadTowardDistance))
                {
                    Afterburner.Stop();
                    Face.Stop();
                    Move.Stop();
                    BuzzState = BuzzState.PassBy;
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
                        case HeadTowardStyle.Straight:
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
                                Dodge.SetStyle(DodgeStyle.Corkscrew);
                                Dodge.SetIntervalTime(head.BuzzDodgeIntervalTime);
                                Dodge.SetIntervalVariance(head.BuzzDodgeIntervalTimeVariancePercent);
                                Dodge.Update(DeltaTime);
                            }
                            break;

                        case HeadTowardStyle.Slide:
                            Afterburner.Update(DeltaTime);
                            Dodge.SetStyle(DodgeStyle.Slide);
                            Dodge.SetIntervalTime(head.BuzzSlideIntervalTime);
                            Dodge.SetIntervalVariance(head.BuzzSlideIntervalTimeVariancePercent);
                            Dodge.Update(DeltaTime);
                            break;

                        case HeadTowardStyle.Waggle:
                            Afterburner.Update(DeltaTime);
                            Dodge.SetStyle(DodgeStyle.Waggle);
                            Dodge.SetIntervalTime(head.BuzzDodgeIntervalTime);
                            Dodge.SetIntervalVariance(head.BuzzDodgeIntervalTimeVariancePercent);
                            Dodge.Update(DeltaTime);
                            break;
                    }
                    HeadAwayTimer += DeltaTime;
                    result = HeadAwayTimer < HeadAwayTime ? BehaviorStatus.Running : BehaviorStatus.Finished;
                }
            }

            if (BuzzState == BuzzState.PassBy)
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
                    BuzzState = BuzzState.HeadAway;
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
                    result = BehaviorStatus.Committed;
                }
                else
                {
                    float angle = TurnHelper.GetAngle(Pilot.OwnShip.GetOrientation(), Pilot.OwnShip.GetCenter(),
                        targetInfo.GetCenter());
                    switch (HeadTowardStyle)
                    {
                        case HeadTowardStyle.Straight:
                            if (angle < MathConstants.Pi / 8 && head.BuzzHeadTowardRollThrottle != 0.0f)
                            {
                                Dodge.SetStyle(DodgeStyle.Corkscrew);
                                Dodge.SetIntervalTime(head.BuzzDodgeIntervalTime);
                                Dodge.SetIntervalVariance(head.BuzzDodgeIntervalTimeVariancePercent);
                                Dodge.Update(DeltaTime);
                            }
                            else
                            {
                                HeadAway();
                            }
                            break;

                        case HeadTowardStyle.Slide:
                            if (angle < MathConstants.Pi / 16)
                            {
                                Dodge.SetStyle(DodgeStyle.Slide);
                                Dodge.SetIntervalTime(head.BuzzSlideIntervalTime);
                                Dodge.SetIntervalVariance(head.BuzzSlideIntervalTimeVariancePercent);
                                Dodge.Update(DeltaTime);
                            }
                            else
                            {
                                HeadAway();
                            }
                            break;

                        case HeadTowardStyle.Waggle:
                            if (angle < MathConstants.Pi / 2)
                            {
                                Dodge.SetStyle(DodgeStyle.Waggle);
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
                    result = BehaviorStatus.Committed;
                }
            }

            if (BuzzState == BuzzState.HeadAway)
            {
                PassByTimer += DeltaTime;
                if (PassByTimer < PassByTime)
                {
                    switch (PassByStyle)
                    {
                        case PassByStyle.BreakAway:
                            BreakAway.SetTurnThrottle(Pilot.Personality.BuzzPassBy.BuzzBreakTurnThrottle);
                            BreakAway.SetStyle(BreakAwayStyle.Outrun);
                            BreakAway.SetTarget(targetInfo.Ship);
                            BreakAway.Update(DeltaTime);
                            break;

                        case PassByStyle.FlyStraight:
                            Face.SetTargetObject(ObjectId.None);
                            Face.Turn(new Vector(0.0f, 0.0f, PassByRollThrottle));
                            Face.Update(DeltaTime);
                            Move.SetTargetObject(ObjectId.None);
                            Move.SetThrottle(1.0f);
                            Move.SetDirection(-Pilot.OwnShip.GetOrientation().GetK());
                            Move.Update(DeltaTime);
                            break;

                        case PassByStyle.EngineKill:
                            Pilot.Thrust.SetEngine(false);
                            Face.FaceObject(targetInfo.Ship);
                            Face.SetThrottle(1.0f);
                            Face.Update(DeltaTime);
                            break;
                    }
                    result = BehaviorStatus.Committed;
                }
                else
                {
                    PassByTimer = 0.0f;
                    HeadAwayTimer = 0.0f;
                    BuzzState = BuzzState.HeadToward;
                    result = BehaviorStatus.Finished;
                }
            }
        }

        if (Pilot.Surroundings.EvadeBreakActive())
        {
            result = BehaviorStatus.Finished;
        }
        return Result = result;
    }
}
