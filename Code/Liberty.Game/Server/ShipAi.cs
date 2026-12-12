using Liberty.Game.Common.Ai;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Server;

public static class ShipAi
{
    public enum OperationType
    {
        SetPersonality = 0,
        SetZoneBehavior = 1,
        SetFlag = 2,
        DirectiveGoto = 3,
        DirectiveFollow = 4,
        DirectiveTrail = 5,
        DirectiveStrafe = 6,
        DirectiveFace = 7,
        DirectiveTractorBeam = 9,
        DirectiveDelay = 12,
        DirectiveDock = 13,
        DirectiveLaunch = 14,
        DirectiveInstantTradelane = 15,
        DirectiveFormation = 16,
        DirectiveGuide = 17,
        DirectiveWaitForPlayerManeuver = 19,
        DirectiveIdle = 20,
        DirectiveCancel = 21,
    }

    public enum OperationResult
    {
    }

    public enum ScanResponse
    {
    }

    public enum DirectivePriority
    {
    }

    public abstract class Operation
    {
        public abstract bool Validate();

        public Operation(ShipAi.OperationType operationType)
        {
            Type = operationType;
            FireWeapons = 0;
        }

        public ShipAi.OperationType Type;
        public int FireWeapons;
    }

    public interface IDirectiveCallback
    {
        void DirectiveEvent();
    }

    public interface IContentCallback
    {
        public enum CombatState
        {
        }

        public enum CreationType
        {
        }

        public enum FleeReason
        {
        }

        public enum LeadProgressType
        {
        }

        public enum TetherStatusType
        {
        }

        void TetherObjectEvent(uint ship, uint objectId, ShipAi.IContentCallback.TetherStatusType status, in Vector position)
        {
        }

        void LeadObjectEvent(uint objectId, ShipAi.IContentCallback.LeadProgressType status, float distance, in Vector position)
        {
        }

        void ShipInSightsEvent(uint objectId)
        {
        }

        bool RequestFleeDestination(ShipAi.IContentCallback.FleeReason reason, ref int destinationType, ref Vector position, ref uint objectId, ref float distance)
        {
            return false;
        }

        void ScanStateChange(bool scanning)
        {
        }

        void CombatStateNotification(ShipAi.IContentCallback.CombatState state, uint sender, uint receiver)
        {
        }

        void CombatDriftEvent()
        {
        }

        ShipAi.IContentCallback.CreationType GetCreationType()
        {
            return (ShipAi.IContentCallback.CreationType)3;
        }
    }

    public class SetPersonalityParameters : ShipAi.Operation
    {
        public int StateGraph;
        public ShipAi.IContentCallback? ContentCallback;
        public ShipAi.IDirectiveCallback? DirectiveCallback;
        public bool PersonalityValid;
        public ShipAi.Personality Personality = new();

        public static readonly KeepCallback Keep = new KeepCallback();

        public sealed class KeepCallback : ShipAi.IContentCallback, ShipAi.IDirectiveCallback
        {
            public void DirectiveEvent()
            {
                throw new global::System.InvalidOperationException("the -1 directive callback was called");
            }
        }

        public SetPersonalityParameters() : base(OperationType.SetPersonality)
        {
            StateGraph = -1;
            ContentCallback = Keep;
            DirectiveCallback = Keep;
            PersonalityValid = false;
        }

        public override bool Validate()
        {
            return StateGraph != -1;
        }
    }

    public class SetZoneBehaviorParameters : ShipAi.Operation
    {
        public int ZoneType;
        public int Mode;
        public Vector Position;
        public uint Object;
        public Vector Corner;
        public Vector OppositeCorner;
        public float Radius;

        public SetZoneBehaviorParameters() : base(OperationType.SetZoneBehavior)
        {
            ZoneType = 0;
            Mode = 2;
            Position = new Vector(0.0f, 0.0f, 0.0f);
            Object = 0;
            Corner = new Vector(0.0f, 0.0f, 0.0f);
            OppositeCorner = new Vector(0.0f, 0.0f, 0.0f);
            Radius = 0.0f;
        }

        public override bool Validate()
        {
            if (Mode != 2)
            {
                if (Radius == 0.0f)
                {
                    return false;
                }
                if (Object == 0)
                {
                    return Position.MagnitudeSquared() > 0.0f;
                }
            }
            return true;
        }
    }

    public class SetFlagParameters : ShipAi.Operation
    {
        public int Flag;
        public bool Value;

        public SetFlagParameters() : base(OperationType.SetFlag)
        {
            Flag = 2;
            Value = false;
        }

        public override bool Validate()
        {
            return Flag != 2;
        }
    }

    public class PathSpline
    {
        public PathSpline()
        {
        }

        public Vector[] Points = new Vector[4];
    }

    public class GotoDirective : ShipAi.Operation
    {
        public int GotoType;
        public Vector Position;
        public uint Target;
        public ShipAi.PathSpline Spline = new();
        public float Range;
        public float Thrust;
        public bool KeepMoving;
        public bool ForceCruise;
        public bool NoCruise;
        public uint PaceObject;
        public float PaceNearDistance;
        public float PaceFarDistance;
        public float PaceSpeedRatio;
        public bool NoAvoidance;

        public GotoDirective() : base(OperationType.DirectiveGoto)
        {
            Target = 0;
            GotoType = 3;
            Position = new Vector(0.0f, 0.0f, 0.0f);
            Thrust = -1.0f;
            KeepMoving = false;
            ForceCruise = false;
            NoCruise = false;
            PaceObject = 0;
            PaceNearDistance = 200.0f;
            PaceSpeedRatio = 0.0f;
            NoAvoidance = false;
            Range = 500.0f;
            PaceFarDistance = 500.0f;
            Spline.Points[0] = new Vector(0.0f, 0.0f, 0.0f);
            Spline.Points[1] = new Vector(0.0f, 0.0f, 0.0f);
            Spline.Points[2] = new Vector(0.0f, 0.0f, 0.0f);
            Spline.Points[3] = new Vector(0.0f, 0.0f, 0.0f);
        }

        public override bool Validate()
        {
            if (Target != 0 &&
                !(Position.X * Position.X <= 0.0f && Position.Y * Position.Y <= 0.0f && Position.Z * Position.Z <= 0.0f))
            {
                return false;
            }
            if (Range < 0.0f)
            {
                return false;
            }
            if (ForceCruise && NoCruise)
            {
                return false;
            }
            if (PaceNearDistance > PaceFarDistance)
            {
                return false;
            }
            return true;
        }
    }

    public class FollowDirective : ShipAi.Operation
    {
        public uint Target;
        public float Distance;
        public Vector Offset;
        public float MaxRange;

        public FollowDirective() : base(OperationType.DirectiveFollow)
        {
            Target = 0;
            Distance = 150.0f;
            Offset = new Vector(0.0f, 0.0f, 0.0f);
            MaxRange = 400.0f;
        }

        public override bool Validate()
        {
            return Target != 0;
        }
    }

    public class TrailDirective : ShipAi.Operation
    {
        public uint Target;
        public float Distance;

        public TrailDirective() : base(OperationType.DirectiveTrail)
        {
            Target = 0;
            Distance = 150.0f;
        }

        public override bool Validate()
        {
            return Target != 0;
        }
    }

    public class StrafeDirective : ShipAi.Operation
    {
        public uint Target;

        public StrafeDirective() : base(OperationType.DirectiveStrafe)
        {
            Target = 0;
        }

        public override bool Validate()
        {
            return Target != 0;
        }
    }

    public class FaceDirective : ShipAi.Operation
    {
        public int FaceType;
        public uint Target;
        public Vector Position;
        public Matrix3 Orientation;
        public bool EngineKill;

        public FaceDirective() : base(OperationType.DirectiveFace)
        {
            FaceType = 0;
            Target = 0;
            Position = new Vector(0.0f, 0.0f, 0.0f);
            EngineKill = true;
        }

        public override bool Validate()
        {
            if (FaceType == 0)
            {
                return false;
            }
            if (FaceType == 1 && Target == 0)
            {
                return false;
            }
            return true;
        }
    }

    public class TractorBeamDirective : ShipAi.Operation
    {
        public uint Target;

        public TractorBeamDirective() : base(OperationType.DirectiveTractorBeam)
        {
            Target = 0;
        }

        public override bool Validate()
        {
            return Target != 0;
        }
    }

    public class FormationDirective : ShipAi.Operation
    {
        public FormationDirective() : base(OperationType.DirectiveFormation)
        {
        }

        public override bool Validate()
        {
            return true;
        }
    }

    public class DockDirective : ShipAi.Operation
    {
        public uint Target;
        public uint DirectionRing;
        public bool UseIndex;
        public int Index;
        public uint PaceObject;
        public float PaceNearDistance;
        public float PaceFarDistance;
        public float PaceSpeedRatio;

        public DockDirective Clone()
        {
            DockDirective copy = new DockDirective();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(DockDirective other)
        {
            FireWeapons = other.FireWeapons;
            Target = other.Target;
            DirectionRing = other.DirectionRing;
            UseIndex = other.UseIndex;
            Index = other.Index;
            PaceObject = other.PaceObject;
            PaceNearDistance = other.PaceNearDistance;
            PaceFarDistance = other.PaceFarDistance;
            PaceSpeedRatio = other.PaceSpeedRatio;
        }

        public DockDirective() : base(OperationType.DirectiveDock)
        {
            Target = 0;
            DirectionRing = 0;
            UseIndex = false;
            Index = -1;
            PaceObject = 0;
            PaceNearDistance = 200.0f;
            PaceFarDistance = 500.0f;
            PaceSpeedRatio = 0.0f;
        }

        public override bool Validate()
        {
            if (Target == 0)
            {
                return false;
            }
            if (UseIndex && Index == -1)
            {
                return false;
            }
            if (PaceNearDistance > PaceFarDistance)
            {
                return false;
            }
            return true;
        }
    }

    public class LaunchDirective : ShipAi.Operation
    {
        public uint Target;
        public int Index;
        public uint Terminal;

        public LaunchDirective() : base(OperationType.DirectiveLaunch)
        {
            Target = 0;
            Index = -1;
            Terminal = 0;
        }

        public override bool Validate()
        {
            if (Target == 0)
            {
                return false;
            }
            if (Index == -1)
            {
                return false;
            }
            if (Terminal == 0)
            {
                return false;
            }
            return true;
        }
    }

    public class InstantTradelaneDirective : ShipAi.Operation
    {
        public uint Target;
        public uint NextRing;

        public InstantTradelaneDirective() : base(OperationType.DirectiveInstantTradelane)
        {
            Target = 0;
            NextRing = 0;
        }

        public override bool Validate()
        {
            return Target != 0;
        }
    }

    public class DelayDirective : ShipAi.Operation
    {
        public float Time;

        public DelayDirective() : base(OperationType.DirectiveDelay)
        {
            Time = 0.0f;
        }

        public override bool Validate()
        {
            return Time != 0.0f;
        }
    }

    public class CancelDirective : ShipAi.Operation
    {
        public CancelDirective() : base(OperationType.DirectiveCancel)
        {
        }

        public override bool Validate()
        {
            return true;
        }
    }

    public class WaitForPlayerManeuverDirective : ShipAi.Operation
    {
        public string? Maneuver;

        public WaitForPlayerManeuverDirective() :
            base(OperationType.DirectiveWaitForPlayerManeuver)
        {
        }

        public override bool Validate()
        {
            int behavior = BehaviorTypes.GetBehaviorId(Maneuver);
            return behavior < 21 && behavior != -1;
        }
    }

    public class IdleDirective : ShipAi.Operation
    {
        public IdleDirective() : base(OperationType.DirectiveIdle)
        {
        }

        public override bool Validate()
        {
            return true;
        }
    }

    public class GuideDirective : ShipAi.Operation
    {
        public ShipAi.GotoDirective Goto = new();
        public ShipAi.FollowDirective Follow = new();
        public bool Lead;
        public float Period;
        public float MaxAngle;
        public float MaxClosing;
        public float MinClosing;
        public float Range;

        public GuideDirective() : base(OperationType.DirectiveGuide)
        {
            Lead = true;
            Period = 10.0f;
            MaxAngle = MathConstants.Pi / 8;
            MaxClosing = 10.0f;
            MinClosing = -10.0f;
            Range = 400.0f;
        }

        public override bool Validate()
        {
            return Goto.Validate() && Follow.Validate();
        }
    }

    public class Personality
    {
        public enum ToughnessType
        {
            Easiest = 0,
            Easy = 1,
            Equal = 2,
            Hard = 3,
            Hardest = 4,
        }

        public class BuzzHeadTowardUse
        {
            public float BuzzMaxTimeToHeadAway;
            public float[] BuzzHeadTowardStyleWeight = new float[3];
            public float BuzzMinDistanceToHeadToward;
            public float BuzzMinDistanceToHeadTowardVariancePercent;
            public float BuzzHeadTowardEngineThrottle;
            public float BuzzHeadTowardTurnThrottle;
            public float BuzzHeadTowardRollThrottle;
            public bool BuzzHeadTowardRollFlipDirection;
            public float[] BuzzDodgeDirectionWeight = new float[4];
            public float BuzzDodgeTurnThrottle;
            public float BuzzDodgeConeAngle;
            public float BuzzDodgeConeAngleVariancePercent;
            public float BuzzDodgeWaggleAxisConeAngle;
            public float BuzzDodgeRollAngle;
            public float BuzzDodgeIntervalTime;
            public float BuzzDodgeIntervalTimeVariancePercent;
            public float BuzzSlideThrottle;
            public float BuzzSlideIntervalTime;
            public float BuzzSlideIntervalTimeVariancePercent;

            public void CopyFrom(BuzzHeadTowardUse other)
            {
                BuzzMaxTimeToHeadAway = other.BuzzMaxTimeToHeadAway;
                global::System.Array.Copy(other.BuzzHeadTowardStyleWeight, BuzzHeadTowardStyleWeight, 3);
                BuzzMinDistanceToHeadToward = other.BuzzMinDistanceToHeadToward;
                BuzzMinDistanceToHeadTowardVariancePercent = other.BuzzMinDistanceToHeadTowardVariancePercent;
                BuzzHeadTowardEngineThrottle = other.BuzzHeadTowardEngineThrottle;
                BuzzHeadTowardTurnThrottle = other.BuzzHeadTowardTurnThrottle;
                BuzzHeadTowardRollThrottle = other.BuzzHeadTowardRollThrottle;
                BuzzHeadTowardRollFlipDirection = other.BuzzHeadTowardRollFlipDirection;
                global::System.Array.Copy(other.BuzzDodgeDirectionWeight, BuzzDodgeDirectionWeight, 4);
                BuzzDodgeTurnThrottle = other.BuzzDodgeTurnThrottle;
                BuzzDodgeConeAngle = other.BuzzDodgeConeAngle;
                BuzzDodgeConeAngleVariancePercent = other.BuzzDodgeConeAngleVariancePercent;
                BuzzDodgeWaggleAxisConeAngle = other.BuzzDodgeWaggleAxisConeAngle;
                BuzzDodgeRollAngle = other.BuzzDodgeRollAngle;
                BuzzDodgeIntervalTime = other.BuzzDodgeIntervalTime;
                BuzzDodgeIntervalTimeVariancePercent = other.BuzzDodgeIntervalTimeVariancePercent;
                BuzzSlideThrottle = other.BuzzSlideThrottle;
                BuzzSlideIntervalTime = other.BuzzSlideIntervalTime;
                BuzzSlideIntervalTimeVariancePercent = other.BuzzSlideIntervalTimeVariancePercent;
            }

            public BuzzHeadTowardUse()
            {
                BuzzHeadTowardStyleWeight[0] = 0.0f;
                BuzzHeadTowardStyleWeight[1] = 0.0f;
                BuzzHeadTowardStyleWeight[2] = 0.0f;
                BuzzHeadTowardEngineThrottle = 1.0f;
                BuzzHeadTowardTurnThrottle = 1.0f;
                BuzzHeadTowardRollThrottle = 0.0f;
                BuzzHeadTowardRollFlipDirection = false;
                BuzzDodgeTurnThrottle = 1.0f;
                BuzzDodgeDirectionWeight[0] = 0.0f;
                BuzzDodgeDirectionWeight[1] = 0.0f;
                BuzzDodgeDirectionWeight[2] = 0.0f;
                BuzzDodgeDirectionWeight[3] = 0.0f;
                BuzzDodgeConeAngle = 0.7853982f;
                BuzzDodgeConeAngleVariancePercent = 0.0f;
                BuzzDodgeWaggleAxisConeAngle = 0.0f;
                BuzzDodgeRollAngle = 0.0f;
                BuzzDodgeIntervalTime = 2.0f;
                BuzzDodgeIntervalTimeVariancePercent = 0.0f;
                BuzzSlideThrottle = 1.0f;
                BuzzSlideIntervalTime = 2.0f;
                BuzzSlideIntervalTimeVariancePercent = 0.4f;
                BuzzMinDistanceToHeadToward = 400.0f;
                BuzzMinDistanceToHeadTowardVariancePercent = 1.0f;
                BuzzMaxTimeToHeadAway = 4.0f;
            }
        }

        public class BuzzPassByUse
        {
            public float[] BuzzPassByStyleWeight = new float[3];
            public float BuzzDistanceToPassBy;
            public float BuzzPassByTime;
            public bool BuzzDropBombOnPassBy;
            public float[] BuzzBreakDirectionWeight = new float[4];
            public float BuzzBreakTurnThrottle;
            public float BuzzPassByRollThrottle;

            public void CopyFrom(BuzzPassByUse other)
            {
                global::System.Array.Copy(other.BuzzPassByStyleWeight, BuzzPassByStyleWeight, 3);
                BuzzDistanceToPassBy = other.BuzzDistanceToPassBy;
                BuzzPassByTime = other.BuzzPassByTime;
                BuzzDropBombOnPassBy = other.BuzzDropBombOnPassBy;
                global::System.Array.Copy(other.BuzzBreakDirectionWeight, BuzzBreakDirectionWeight, 4);
                BuzzBreakTurnThrottle = other.BuzzBreakTurnThrottle;
                BuzzPassByRollThrottle = other.BuzzPassByRollThrottle;
            }

            public BuzzPassByUse()
            {
                BuzzPassByStyleWeight[0] = 0.0f;
                BuzzPassByStyleWeight[1] = 0.0f;
                BuzzPassByStyleWeight[2] = 0.0f;
                BuzzDistanceToPassBy = 100.0f;
                BuzzPassByTime = 3.0f;
                BuzzBreakDirectionWeight[0] = 0.0f;
                BuzzBreakDirectionWeight[1] = 0.0f;
                BuzzBreakDirectionWeight[2] = 0.0f;
                BuzzBreakDirectionWeight[3] = 0.0f;
                BuzzBreakTurnThrottle = 1.0f;
                BuzzPassByRollThrottle = 0.0f;
                BuzzDropBombOnPassBy = false;
            }
        }

        public class CountermeasureUse
        {
            public float CountermeasureActiveTime;
            public float CountermeasureUnactiveTime;

            public void CopyFrom(CountermeasureUse other)
            {
                CountermeasureActiveTime = other.CountermeasureActiveTime;
                CountermeasureUnactiveTime = other.CountermeasureUnactiveTime;
            }

            public CountermeasureUse()
            {
                CountermeasureActiveTime = 1.0f;
                CountermeasureUnactiveTime = 0.0f;
            }
        }

        public class DamageReactionSettings
        {
            public float EvadeBreakDamageTriggerPercent;
            public float EvadeDodgeMoreDamageTriggerPercent;
            public float DropMinesDamageTriggerPercent;
            public float DropMinesDamageTriggerTime;
            public float EngineKillFaceDamageTriggerPercent;
            public float EngineKillFaceDamageTriggerTime;
            public float RollDamageTriggerPercent;
            public float RollDamageTriggerTime;
            public float AfterburnerDamageTriggerPercent;
            public float AfterburnerDamageTriggerTime;
            public float BrakeReverseDamageTriggerPercent;
            public float FireMissilesDamageTriggerPercent;
            public float FireMissilesDamageTriggerTime;
            public float FireGunsDamageTriggerPercent;
            public float FireGunsDamageTriggerTime;

            public void CopyFrom(DamageReactionSettings other)
            {
                EvadeBreakDamageTriggerPercent = other.EvadeBreakDamageTriggerPercent;
                EvadeDodgeMoreDamageTriggerPercent = other.EvadeDodgeMoreDamageTriggerPercent;
                DropMinesDamageTriggerPercent = other.DropMinesDamageTriggerPercent;
                DropMinesDamageTriggerTime = other.DropMinesDamageTriggerTime;
                EngineKillFaceDamageTriggerPercent = other.EngineKillFaceDamageTriggerPercent;
                EngineKillFaceDamageTriggerTime = other.EngineKillFaceDamageTriggerTime;
                RollDamageTriggerPercent = other.RollDamageTriggerPercent;
                RollDamageTriggerTime = other.RollDamageTriggerTime;
                AfterburnerDamageTriggerPercent = other.AfterburnerDamageTriggerPercent;
                AfterburnerDamageTriggerTime = other.AfterburnerDamageTriggerTime;
                BrakeReverseDamageTriggerPercent = other.BrakeReverseDamageTriggerPercent;
                FireMissilesDamageTriggerPercent = other.FireMissilesDamageTriggerPercent;
                FireMissilesDamageTriggerTime = other.FireMissilesDamageTriggerTime;
                FireGunsDamageTriggerPercent = other.FireGunsDamageTriggerPercent;
                FireGunsDamageTriggerTime = other.FireGunsDamageTriggerTime;
            }

            public DamageReactionSettings()
            {
                EvadeBreakDamageTriggerPercent = 1.0f;
                EvadeDodgeMoreDamageTriggerPercent = 0.2f;
                DropMinesDamageTriggerPercent = 1.0f;
                DropMinesDamageTriggerTime = 1.0f;
                EngineKillFaceDamageTriggerPercent = 1.0f;
                EngineKillFaceDamageTriggerTime = 2.0f;
                RollDamageTriggerPercent = 1.0f;
                RollDamageTriggerTime = 1.0f;
                AfterburnerDamageTriggerPercent = 1.0f;
                AfterburnerDamageTriggerTime = 1.5f;
                BrakeReverseDamageTriggerPercent = 1.0f;
                FireMissilesDamageTriggerPercent = 1.0f;
                FireMissilesDamageTriggerTime = 0.5f;
                FireGunsDamageTriggerPercent = 1.0f;
                FireGunsDamageTriggerTime = 1.0f;
            }
        }

        public class EngineKillUse
        {
            public float EngineKillSearchTime;
            public float EngineKillFaceTime;
            public float EngineKillUseAfterburner;
            public float EngineKillAfterburnerTime;
            public float EngineKillMaxTargetDistance;

            public void CopyFrom(EngineKillUse other)
            {
                EngineKillSearchTime = other.EngineKillSearchTime;
                EngineKillFaceTime = other.EngineKillFaceTime;
                EngineKillUseAfterburner = other.EngineKillUseAfterburner;
                EngineKillAfterburnerTime = other.EngineKillAfterburnerTime;
                EngineKillMaxTargetDistance = other.EngineKillMaxTargetDistance;
            }

            public EngineKillUse()
            {
                EngineKillSearchTime = 6.0f;
                EngineKillFaceTime = 3.0f;
                EngineKillUseAfterburner = 0.0f;
                EngineKillAfterburnerTime = 0.5f;
                EngineKillMaxTargetDistance = 700.0f;
            }
        }

        public class EvadeBreakUse
        {
            public float EvadeBreakTime;
            public float EvadeBreakIntervalTime;
            public float EvadeBreakAfterburnerDelay;
            public float EvadeBreakAfterburnerDelayVariancePercent;
            public float[] EvadeBreakDirectionWeight = new float[4];
            public float EvadeBreakRollThrottle;
            public float EvadeBreakTurnThrottle;
            public float[] EvadeBreakStyleWeight = new float[3];
            public float EvadeBreakAttemptReverseTime;
            public float EvadeBreakReverseDistance;

            public void CopyFrom(EvadeBreakUse other)
            {
                EvadeBreakTime = other.EvadeBreakTime;
                EvadeBreakIntervalTime = other.EvadeBreakIntervalTime;
                EvadeBreakAfterburnerDelay = other.EvadeBreakAfterburnerDelay;
                EvadeBreakAfterburnerDelayVariancePercent = other.EvadeBreakAfterburnerDelayVariancePercent;
                global::System.Array.Copy(other.EvadeBreakDirectionWeight, EvadeBreakDirectionWeight, 4);
                EvadeBreakRollThrottle = other.EvadeBreakRollThrottle;
                EvadeBreakTurnThrottle = other.EvadeBreakTurnThrottle;
                global::System.Array.Copy(other.EvadeBreakStyleWeight, EvadeBreakStyleWeight, 3);
                EvadeBreakAttemptReverseTime = other.EvadeBreakAttemptReverseTime;
                EvadeBreakReverseDistance = other.EvadeBreakReverseDistance;
            }

            public EvadeBreakUse()
            {
                EvadeBreakDirectionWeight[0] = 0.0f;
                EvadeBreakDirectionWeight[1] = 0.0f;
                EvadeBreakDirectionWeight[2] = 0.0f;
                EvadeBreakDirectionWeight[3] = 0.0f;
                EvadeBreakTime = 3.0f;
                EvadeBreakIntervalTime = 100000.0f;
                EvadeBreakAfterburnerDelay = 0.0f;
                EvadeBreakAfterburnerDelayVariancePercent = 0.0f;
                EvadeBreakRollThrottle = 0.0f;
                EvadeBreakTurnThrottle = 1.0f;
                EvadeBreakAttemptReverseTime = 4.0f;
                EvadeBreakReverseDistance = 150.0f;
                EvadeBreakStyleWeight[0] = 0.0f;
                EvadeBreakStyleWeight[1] = 0.0f;
                EvadeBreakStyleWeight[2] = 0.0f;
            }
        }

        public class EvadeDodgeUse
        {
            public float EvadeActivateRange;
            public float[] EvadeDodgeStyleWeight = new float[4];
            public float EvadeDodgeConeAngle;
            public float EvadeDodgeConeAngleVariancePercent;
            public float EvadeDodgeWaggleAxisConeAngle;
            public float EvadeDodgeRollAngle;
            public float EvadeDodgeIntervalTime;
            public float EvadeDodgeIntervalTimeVariancePercent;
            public float EvadeDodgeDistance;
            public float EvadeDodgeTime;
            public float EvadeDodgeSlideThrottle;
            public float EvadeDodgeTurnThrottle;
            public float EvadeDodgeCorkscrewTurnThrottle;
            public float EvadeDodgeCorkscrewRollThrottle;
            public bool EvadeDodgeCorkscrewRollFlipDirection;
            public float[] EvadeDodgeDirectionWeight = new float[4];

            public void CopyFrom(EvadeDodgeUse other)
            {
                EvadeActivateRange = other.EvadeActivateRange;
                global::System.Array.Copy(other.EvadeDodgeStyleWeight, EvadeDodgeStyleWeight, 4);
                EvadeDodgeConeAngle = other.EvadeDodgeConeAngle;
                EvadeDodgeConeAngleVariancePercent = other.EvadeDodgeConeAngleVariancePercent;
                EvadeDodgeWaggleAxisConeAngle = other.EvadeDodgeWaggleAxisConeAngle;
                EvadeDodgeRollAngle = other.EvadeDodgeRollAngle;
                EvadeDodgeIntervalTime = other.EvadeDodgeIntervalTime;
                EvadeDodgeIntervalTimeVariancePercent = other.EvadeDodgeIntervalTimeVariancePercent;
                EvadeDodgeDistance = other.EvadeDodgeDistance;
                EvadeDodgeTime = other.EvadeDodgeTime;
                EvadeDodgeSlideThrottle = other.EvadeDodgeSlideThrottle;
                EvadeDodgeTurnThrottle = other.EvadeDodgeTurnThrottle;
                EvadeDodgeCorkscrewTurnThrottle = other.EvadeDodgeCorkscrewTurnThrottle;
                EvadeDodgeCorkscrewRollThrottle = other.EvadeDodgeCorkscrewRollThrottle;
                EvadeDodgeCorkscrewRollFlipDirection = other.EvadeDodgeCorkscrewRollFlipDirection;
                global::System.Array.Copy(other.EvadeDodgeDirectionWeight, EvadeDodgeDirectionWeight, 4);
            }

            public EvadeDodgeUse()
            {
                EvadeActivateRange = 500.0f;
                EvadeDodgeStyleWeight[0] = 0.0f;
                EvadeDodgeStyleWeight[1] = 0.0f;
                EvadeDodgeStyleWeight[2] = 0.0f;
                EvadeDodgeStyleWeight[3] = 0.0f;
                EvadeDodgeConeAngle = 0.7853982f;
                EvadeDodgeConeAngleVariancePercent = 0.0f;
                EvadeDodgeWaggleAxisConeAngle = 0.0f;
                EvadeDodgeRollAngle = 0.0f;
                EvadeDodgeIntervalTime = 1.0f;
                EvadeDodgeIntervalTimeVariancePercent = 0.0f;
                EvadeDodgeDistance = 100.0f;
                EvadeDodgeTime = 10.0f;
                EvadeDodgeSlideThrottle = 0.6f;
                EvadeDodgeTurnThrottle = 0.6f;
                EvadeDodgeCorkscrewTurnThrottle = 0.15f;
                EvadeDodgeCorkscrewRollThrottle = 1.0f;
                EvadeDodgeCorkscrewRollFlipDirection = false;
                EvadeDodgeDirectionWeight[0] = 0.0f;
                EvadeDodgeDirectionWeight[1] = 0.0f;
                EvadeDodgeDirectionWeight[2] = 0.0f;
                EvadeDodgeDirectionWeight[3] = 0.0f;
            }
        }

        public class FormationUse
        {
            public float ForceAttackFormationActiveTime;
            public float ForceAttackFormationUnactiveTime;
            public float BreakFormationDamageTriggerPercent;
            public float BreakFormationDamageTriggerTime;
            public float BreakApartFormationDamageTriggerPercent;
            public float BreakApartFormationDamageTriggerTime;
            public float BreakFormationMissileReactionTime;
            public float BreakApartFormationMissileReactionTime;
            public bool BreakApartFormationOnBuzzHeadToward;
            public float BreakFormationOnBuzzHeadTowardTime;
            public bool RegroupFormationOnBuzzHeadToward;
            public bool BreakApartFormationOnBuzzPassBy;
            public float BreakFormationOnBuzzPassByTime;
            public bool RegroupFormationOnBuzzPassBy;
            public bool BreakApartFormationOnEvadeDodge;
            public float BreakFormationOnEvadeDodgeTime;
            public bool RegroupFormationOnEvadeDodge;
            public bool BreakApartFormationOnEvadeBreak;
            public float BreakFormationOnEvadeBreakTime;
            public bool RegroupFormationOnEvadeBreak;
            public int FormationExitMode;
            public float FormationExitTopTurnBreakAwayThrottle;
            public float FormationExitRollOutrunThrottle;
            public float FormationExitMaxTime;
            public bool LeaderMakesMeTougher;

            public void CopyFrom(FormationUse other)
            {
                ForceAttackFormationActiveTime = other.ForceAttackFormationActiveTime;
                ForceAttackFormationUnactiveTime = other.ForceAttackFormationUnactiveTime;
                BreakFormationDamageTriggerPercent = other.BreakFormationDamageTriggerPercent;
                BreakFormationDamageTriggerTime = other.BreakFormationDamageTriggerTime;
                BreakApartFormationDamageTriggerPercent = other.BreakApartFormationDamageTriggerPercent;
                BreakApartFormationDamageTriggerTime = other.BreakApartFormationDamageTriggerTime;
                BreakFormationMissileReactionTime = other.BreakFormationMissileReactionTime;
                BreakApartFormationMissileReactionTime = other.BreakApartFormationMissileReactionTime;
                BreakApartFormationOnBuzzHeadToward = other.BreakApartFormationOnBuzzHeadToward;
                BreakFormationOnBuzzHeadTowardTime = other.BreakFormationOnBuzzHeadTowardTime;
                RegroupFormationOnBuzzHeadToward = other.RegroupFormationOnBuzzHeadToward;
                BreakApartFormationOnBuzzPassBy = other.BreakApartFormationOnBuzzPassBy;
                BreakFormationOnBuzzPassByTime = other.BreakFormationOnBuzzPassByTime;
                RegroupFormationOnBuzzPassBy = other.RegroupFormationOnBuzzPassBy;
                BreakApartFormationOnEvadeDodge = other.BreakApartFormationOnEvadeDodge;
                BreakFormationOnEvadeDodgeTime = other.BreakFormationOnEvadeDodgeTime;
                RegroupFormationOnEvadeDodge = other.RegroupFormationOnEvadeDodge;
                BreakApartFormationOnEvadeBreak = other.BreakApartFormationOnEvadeBreak;
                BreakFormationOnEvadeBreakTime = other.BreakFormationOnEvadeBreakTime;
                RegroupFormationOnEvadeBreak = other.RegroupFormationOnEvadeBreak;
                FormationExitMode = other.FormationExitMode;
                FormationExitTopTurnBreakAwayThrottle = other.FormationExitTopTurnBreakAwayThrottle;
                FormationExitRollOutrunThrottle = other.FormationExitRollOutrunThrottle;
                FormationExitMaxTime = other.FormationExitMaxTime;
                LeaderMakesMeTougher = other.LeaderMakesMeTougher;
            }

            public FormationUse()
            {
                ForceAttackFormationActiveTime = 1.0f;
                ForceAttackFormationUnactiveTime = 0.0f;
                BreakFormationDamageTriggerPercent = 1.0f;
                BreakFormationDamageTriggerTime = 4.0f;
                BreakApartFormationDamageTriggerPercent = 1.0f;
                BreakApartFormationDamageTriggerTime = 4.0f;
                BreakFormationMissileReactionTime = 0.0f;
                BreakApartFormationMissileReactionTime = 4.0f;
                BreakApartFormationOnBuzzHeadToward = false;
                BreakFormationOnBuzzHeadTowardTime = 4.0f;
                RegroupFormationOnBuzzHeadToward = false;
                BreakApartFormationOnBuzzPassBy = false;
                BreakFormationOnBuzzPassByTime = 4.0f;
                RegroupFormationOnBuzzPassBy = false;
                BreakApartFormationOnEvadeDodge = false;
                BreakFormationOnEvadeDodgeTime = 4.0f;
                RegroupFormationOnEvadeDodge = false;
                BreakApartFormationOnEvadeBreak = false;
                BreakFormationOnEvadeBreakTime = 4.0f;
                RegroupFormationOnEvadeBreak = false;
                FormationExitMode = 5;
                FormationExitMaxTime = 0.0f;
                FormationExitTopTurnBreakAwayThrottle = 1.0f;
                FormationExitRollOutrunThrottle = 0.0f;
                LeaderMakesMeTougher = false;
            }
        }

        public class GunUse
        {
            public int FireStyle;
            public float GunFireIntervalTime;
            public float GunFireIntervalVariancePercent;
            public float GunFireBurstIntervalTime;
            public float GunFireBurstIntervalVariancePercent;
            public float GunFireNoBurstIntervalTime;
            public float GunFireAccuracyConeAngle;
            public float GunFireAccuracyPower;
            public float GunFireAccuracyPowerNpc;
            public float GunRangeThreshold;
            public float GunRangeThresholdVariancePercent;
            public float GunTargetPointSwitchTime;
            public float AutoTurretIntervalTime;
            public float AutoTurretBurstIntervalTime;
            public float AutoTurretNoBurstIntervalTime;
            public float AutoTurretBurstIntervalVariancePercent;

            public void CopyFrom(GunUse other)
            {
                FireStyle = other.FireStyle;
                GunFireIntervalTime = other.GunFireIntervalTime;
                GunFireIntervalVariancePercent = other.GunFireIntervalVariancePercent;
                GunFireBurstIntervalTime = other.GunFireBurstIntervalTime;
                GunFireBurstIntervalVariancePercent = other.GunFireBurstIntervalVariancePercent;
                GunFireNoBurstIntervalTime = other.GunFireNoBurstIntervalTime;
                GunFireAccuracyConeAngle = other.GunFireAccuracyConeAngle;
                GunFireAccuracyPower = other.GunFireAccuracyPower;
                GunFireAccuracyPowerNpc = other.GunFireAccuracyPowerNpc;
                GunRangeThreshold = other.GunRangeThreshold;
                GunRangeThresholdVariancePercent = other.GunRangeThresholdVariancePercent;
                GunTargetPointSwitchTime = other.GunTargetPointSwitchTime;
                AutoTurretIntervalTime = other.AutoTurretIntervalTime;
                AutoTurretBurstIntervalTime = other.AutoTurretBurstIntervalTime;
                AutoTurretNoBurstIntervalTime = other.AutoTurretNoBurstIntervalTime;
                AutoTurretBurstIntervalVariancePercent = other.AutoTurretBurstIntervalVariancePercent;
            }

            public GunUse()
            {
                GunFireIntervalTime = 0.0f;
                GunFireIntervalVariancePercent = 0.5f;
                GunFireBurstIntervalTime = 1.5f;
                GunFireBurstIntervalVariancePercent = 0.1f;
                GunFireNoBurstIntervalTime = 0.1f;
                GunFireAccuracyConeAngle = 0.0f;
                GunFireAccuracyPower = 1.0f;
                GunFireAccuracyPowerNpc = 6.0f;
                GunRangeThreshold = 1.0f;
                GunRangeThresholdVariancePercent = 0.2f;
                GunTargetPointSwitchTime = 1.5f;
                FireStyle = 0;
                AutoTurretIntervalTime = 0.0f;
                AutoTurretBurstIntervalTime = 1.0f;
                AutoTurretNoBurstIntervalTime = 0.0f;
                AutoTurretBurstIntervalVariancePercent = 0.1f;
            }
        }

        public class JobSettings
        {
            public struct AttackOrder
            {
                public int Type;
                public float Distance;
                public AttackWeapons Weapons;
            }

            public int RangeThreshold;
            public ShipAi.Personality.ToughnessType SceneToughnessThreshold;
            public float CombatDriftDistance;
            public ShipAi.Personality.JobSettings.AttackOrder[] AttackOrders = new ShipAi.Personality.JobSettings.AttackOrder[13];
            public int[] AttackSubtargetOrder = new int[8];
            public bool WaitForLeaderTarget;
            public float MaximumLeaderTargetDistance;
            public int FieldTargeting;
            public LootPreference LootPreference;
            public ShipAi.Personality.ToughnessType LootFleeThreshold;
            public int WantedGoodCount;
            public uint[] WantedGoods = new uint[16];
            public ShipAi.Personality.ToughnessType FleeSceneThreatStyle;
            public float FleeWhenHullDamagedPercent;
            public bool FleeWhenLeaderFleesStyle;
            public bool FleeNoWeaponsStyle;
            public bool AllowPlayerTargeting;
            public float ScanChance;
            public bool ForceAttackFormation;
            public bool ForceAttackFormationUsed;

            public void CopyFrom(JobSettings other)
            {
                RangeThreshold = other.RangeThreshold;
                SceneToughnessThreshold = other.SceneToughnessThreshold;
                CombatDriftDistance = other.CombatDriftDistance;
                global::System.Array.Copy(other.AttackOrders, AttackOrders, 13);
                global::System.Array.Copy(other.AttackSubtargetOrder, AttackSubtargetOrder, 8);
                WaitForLeaderTarget = other.WaitForLeaderTarget;
                MaximumLeaderTargetDistance = other.MaximumLeaderTargetDistance;
                FieldTargeting = other.FieldTargeting;
                LootPreference = other.LootPreference;
                LootFleeThreshold = other.LootFleeThreshold;
                WantedGoodCount = other.WantedGoodCount;
                global::System.Array.Copy(other.WantedGoods, WantedGoods, 16);
                FleeSceneThreatStyle = other.FleeSceneThreatStyle;
                FleeWhenHullDamagedPercent = other.FleeWhenHullDamagedPercent;
                FleeWhenLeaderFleesStyle = other.FleeWhenLeaderFleesStyle;
                FleeNoWeaponsStyle = other.FleeNoWeaponsStyle;
                AllowPlayerTargeting = other.AllowPlayerTargeting;
                ScanChance = other.ScanChance;
                ForceAttackFormation = other.ForceAttackFormation;
                ForceAttackFormationUsed = other.ForceAttackFormationUsed;
            }

            public JobSettings()
            {
                FleeSceneThreatStyle = ToughnessType.Hard;
                FleeWhenHullDamagedPercent = 0.0f;
                FleeWhenLeaderFleesStyle = true;
                FleeNoWeaponsStyle = true;
                MaximumLeaderTargetDistance = 5000.0f;
                CombatDriftDistance = 10000.0f;
                RangeThreshold = 0;
                SceneToughnessThreshold = ToughnessType.Equal;
                ScanChance = ScanChanceDefault;
                AttackOrders[0].Type = 11;
                AttackOrders[0].Distance = 5000.0f;
                AttackOrders[0].Weapons = AttackWeapons.All;
                AttackOrders[1].Type = 12;
                AttackSubtargetOrder[0] = 6;
                AttackSubtargetOrder[1] = 7;
                FieldTargeting = 3;
                AllowPlayerTargeting = true;
                LootPreference = LootPreference.None;
                LootFleeThreshold = ToughnessType.Equal;
                WantedGoodCount = 0;
                ForceAttackFormation = false;
                ForceAttackFormationUsed = false;
            }
        }

        public class MineUse
        {
            public float MineLaunchConeAngle;
            public float MineLaunchRange;

            public void CopyFrom(MineUse other)
            {
                MineLaunchConeAngle = other.MineLaunchConeAngle;
                MineLaunchRange = other.MineLaunchRange;
            }

            public MineUse()
            {
                MineLaunchConeAngle = 0.3926991f;
                MineLaunchRange = 400.0f;
            }
        }

        public class MissileReactionSettings
        {
            public float EvadeBreakMissileReactionTime;
            public float EvadeSlideMissileReactionTime;
            public float EvadeAfterburnMissileReactionTime;
            public float EvadeMissileDistance;

            public void CopyFrom(MissileReactionSettings other)
            {
                EvadeBreakMissileReactionTime = other.EvadeBreakMissileReactionTime;
                EvadeSlideMissileReactionTime = other.EvadeSlideMissileReactionTime;
                EvadeAfterburnMissileReactionTime = other.EvadeAfterburnMissileReactionTime;
                EvadeMissileDistance = other.EvadeMissileDistance;
            }

            public MissileReactionSettings()
            {
                EvadeBreakMissileReactionTime = 0.0f;
                EvadeSlideMissileReactionTime = 0.0f;
                EvadeAfterburnMissileReactionTime = 0.0f;
                EvadeMissileDistance = 250.0f;
            }
        }

        public class MissileUse
        {
            public float MissileLaunchRange;
            public float MissileLaunchIntervalTime;
            public float MissileLaunchIntervalVariancePercent;
            public float MissileLaunchConeAngle;
            public float AntiCruiseMissileMinDistance;
            public float AntiCruiseMissileMaxDistance;
            public float AntiCruiseMissilePreFireDelay;
            public float AntiCruiseMissileIntervalTime;

            public void CopyFrom(MissileUse other)
            {
                MissileLaunchRange = other.MissileLaunchRange;
                MissileLaunchIntervalTime = other.MissileLaunchIntervalTime;
                MissileLaunchIntervalVariancePercent = other.MissileLaunchIntervalVariancePercent;
                MissileLaunchConeAngle = other.MissileLaunchConeAngle;
                AntiCruiseMissileMinDistance = other.AntiCruiseMissileMinDistance;
                AntiCruiseMissileMaxDistance = other.AntiCruiseMissileMaxDistance;
                AntiCruiseMissilePreFireDelay = other.AntiCruiseMissilePreFireDelay;
                AntiCruiseMissileIntervalTime = other.AntiCruiseMissileIntervalTime;
            }

            public MissileUse()
            {
                MissileLaunchIntervalTime = 5.0f;
                MissileLaunchIntervalVariancePercent = 0.4f;
                MissileLaunchConeAngle = 0.3926991f;
                MissileLaunchRange = -1.0f;
                AntiCruiseMissileMinDistance = 300.0f;
                AntiCruiseMissileMaxDistance = 2500.0f;
                AntiCruiseMissilePreFireDelay = 2.0f;
                AntiCruiseMissileIntervalTime = 5.0f;
            }
        }

        public class RepairUse
        {
            public float UseShieldRepairPreDelay;
            public float UseShieldRepairAtDamagePercent;
            public float UseShieldRepairPostDelay;
            public float UseHullRepairPreDelay;
            public float UseHullRepairAtDamagePercent;
            public float UseHullRepairPostDelay;

            public void CopyFrom(RepairUse other)
            {
                UseShieldRepairPreDelay = other.UseShieldRepairPreDelay;
                UseShieldRepairAtDamagePercent = other.UseShieldRepairAtDamagePercent;
                UseShieldRepairPostDelay = other.UseShieldRepairPostDelay;
                UseHullRepairPreDelay = other.UseHullRepairPreDelay;
                UseHullRepairAtDamagePercent = other.UseHullRepairAtDamagePercent;
                UseHullRepairPostDelay = other.UseHullRepairPostDelay;
            }

            public RepairUse()
            {
                UseShieldRepairPreDelay = 2.0f;
                UseShieldRepairAtDamagePercent = 0.5f;
                UseShieldRepairPostDelay = 3.0f;
                UseHullRepairPreDelay = 1.0f;
                UseHullRepairPostDelay = 1.0f;
                UseHullRepairAtDamagePercent = 0.5f;
            }
        }

        public class StrafeUse
        {
            public float StrafeRunAwayDistance;
            public float StrafeAttackThrottle;
            public float StrafeTurnThrottle;

            public void CopyFrom(StrafeUse other)
            {
                StrafeRunAwayDistance = other.StrafeRunAwayDistance;
                StrafeAttackThrottle = other.StrafeAttackThrottle;
                StrafeTurnThrottle = other.StrafeTurnThrottle;
            }

            public StrafeUse()
            {
                StrafeRunAwayDistance = 300.0f;
                StrafeAttackThrottle = 1.0f;
                StrafeTurnThrottle = 1.0f;
            }
        }

        public class TrailUse
        {
            public float TrailLockConeAngle;
            public float TrailBreakTime;
            public float TrailMinNoLockTime;
            public float TrailBreakRollThrottle;
            public bool TrailBreakAfterburner;
            public float TrailMaxTurnThrottle;
            public float TrailDistance;

            public void CopyFrom(TrailUse other)
            {
                TrailLockConeAngle = other.TrailLockConeAngle;
                TrailBreakTime = other.TrailBreakTime;
                TrailMinNoLockTime = other.TrailMinNoLockTime;
                TrailBreakRollThrottle = other.TrailBreakRollThrottle;
                TrailBreakAfterburner = other.TrailBreakAfterburner;
                TrailMaxTurnThrottle = other.TrailMaxTurnThrottle;
                TrailDistance = other.TrailDistance;
            }

            public TrailUse()
            {
                TrailLockConeAngle = 0.5235988f;
                TrailBreakTime = 2.5f;
                TrailMinNoLockTime = 4.0f;
                TrailBreakRollThrottle = 0.0f;
                TrailBreakAfterburner = false;
                TrailMaxTurnThrottle = 1.0f;
                TrailDistance = 150.0f;
            }
        }

        public float GetRangeThresholdValue()
        {
            if (Job.RangeThreshold == 1)
            {
                return (float)(RangeThreshold * (2.0 / 3.0));
            }
            if (Job.RangeThreshold == 2)
            {
                return (float)(RangeThreshold * (1.0 / 3.0));
            }
            return RangeThreshold;
        }

        public float GetToughnessRatio(ShipAi.Personality.ToughnessType toughness)
        {
            switch (toughness)
            {
                case ToughnessType.Easiest:
                    return 0.15f;
                case ToughnessType.Easy:
                    return 0.35f;
                case ToughnessType.Equal:
                    return 0.65f;
                case ToughnessType.Hard:
                    return 0.85f;
                case ToughnessType.Hardest:
                    return 1.0f;
            }
            return 0.5f;
        }

        public const float ScanChanceDefault = -1.0f;
        public ShipAi.Personality.EvadeDodgeUse EvadeDodge = new();
        public ShipAi.Personality.EvadeBreakUse EvadeBreak = new();
        public ShipAi.Personality.BuzzHeadTowardUse BuzzHeadToward = new();
        public ShipAi.Personality.BuzzPassByUse BuzzPassBy = new();
        public ShipAi.Personality.TrailUse Trail = new();
        public ShipAi.Personality.StrafeUse Strafe = new();
        public ShipAi.Personality.EngineKillUse EngineKill = new();
        public ShipAi.Personality.RepairUse Repair = new();
        public ShipAi.Personality.GunUse Gun = new();
        public ShipAi.Personality.MineUse Mine = new();
        public ShipAi.Personality.MissileUse Missile = new();
        public ShipAi.Personality.DamageReactionSettings DamageReaction = new();
        public ShipAi.Personality.MissileReactionSettings MissileReaction = new();
        public ShipAi.Personality.CountermeasureUse Countermeasure = new();
        public ShipAi.Personality.FormationUse Formation = new();
        public ShipAi.Personality.JobSettings Job = new();

        public Personality Clone()
        {
            Personality copy = new Personality();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(Personality other)
        {
            EvadeDodge.CopyFrom(other.EvadeDodge);
            EvadeBreak.CopyFrom(other.EvadeBreak);
            BuzzHeadToward.CopyFrom(other.BuzzHeadToward);
            BuzzPassBy.CopyFrom(other.BuzzPassBy);
            Trail.CopyFrom(other.Trail);
            Strafe.CopyFrom(other.Strafe);
            EngineKill.CopyFrom(other.EngineKill);
            Repair.CopyFrom(other.Repair);
            Gun.CopyFrom(other.Gun);
            Mine.CopyFrom(other.Mine);
            Missile.CopyFrom(other.Missile);
            DamageReaction.CopyFrom(other.DamageReaction);
            MissileReaction.CopyFrom(other.MissileReaction);
            Countermeasure.CopyFrom(other.Countermeasure);
            Formation.CopyFrom(other.Formation);
            Job.CopyFrom(other.Job);
        }

        public Personality()
        {
        }
    }

    public const float RangeThreshold = 5000.0f;

    public static void SubmitState(uint ship, ShipAi.Operation? operation)
    {
        if ((ship & 0x3FFFFFFF) == 0)
        {
            return;
        }
        SpaceObject? @object = ServerSpace.GetLiveObject(ship);
        if (@object == null)
        {
            return;
        }

        BehaviorManager? manager = BehaviorManager.GetOrCreate(@object);
        if (manager == null)
        {
            return;
        }

        switch (operation.Type)
        {
            case OperationType.SetPersonality:
            {
                SetPersonalityParameters parameters = (SetPersonalityParameters)operation;
                manager.SetStateGraph(parameters.StateGraph, false);
                if (parameters.DirectiveCallback != SetPersonalityParameters.Keep)
                {
                    manager.SetDirectiveCallback(parameters.DirectiveCallback);
                }
                if (parameters.ContentCallback != SetPersonalityParameters.Keep)
                {
                    manager.SetContentCallback(parameters.ContentCallback);
                }
                if (parameters.PersonalityValid)
                {
                    manager.SetPersonality(parameters.Personality);
                }
                return;
            }

            case OperationType.SetZoneBehavior:
            {
                SetZoneBehaviorParameters parameters = (SetZoneBehaviorParameters)operation;
                PathfindManager? pathfind = manager.PathfindManager;
                PathfindManager.UserZone zone = new();

                switch (parameters.Mode)
                {
                    case 0:
                        zone.Exclude = 0;
                        break;

                    case 1:
                        zone.Exclude = 1;
                        break;

                    case 2:
                        pathfind.ClearUserZone();
                        return;
                }

                switch (parameters.ZoneType)
                {
                    case 0:
                        zone.Type = 0;
                        zone.Sphere.Center = parameters.Position;
                        zone.Sphere.Radius = parameters.Radius;
                        break;

                    case 1:
                    {
                        zone.Type = 1;
                        Vector center = (parameters.Corner + parameters.OppositeCorner) * 0.5f;
                        Vector half = new Vector(global::System.MathF.Abs(parameters.Corner.X - center.X), global::System.MathF.Abs(parameters.Corner.Y - center.Y),
                            global::System.MathF.Abs(parameters.Corner.Z - center.Z));
                        zone.Box.Transform = new Transform(center);
                        zone.Box.HalfExtents = half;
                        break;
                    }

                    case 2:
                        zone.Type = 2;
                        zone.Object = parameters.Object;
                        zone.Sphere.Radius = parameters.Radius;
                        break;
                }

                pathfind.SubmitUserZone(zone);
                break;
            }

            case OperationType.SetFlag:
            {
                SetFlagParameters parameters = (SetFlagParameters)operation;
                switch (parameters.Flag)
                {
                    case 0:
                        manager.PathfindManager.Enabled = parameters.Value;
                        break;

                    case 1:
                        manager.Pilot.SetManeuversEnabled(parameters.Value);
                        break;
                }
                break;
            }

            default:
                break;
        }
    }

    public static ShipAi.OperationResult SubmitDirective(uint ship, ShipAi.Operation? operation)
    {
        if ((ship & 0x3FFFFFFF) == 0)
        {
            return OperationNoShip;
        }
        if (!operation.Validate())
        {
            return OperationFailed;
        }

        SpaceObject? @object = ServerSpace.GetLiveObject(ship);
        if (@object == null)
        {
            return OperationFailed;
        }
        SimpleObject? simple = ObjectCast.To<SimpleObject>(@object.GetCommonObject());
        if (simple == null || simple.ObjectDatabase == null)
        {
            return OperationFailed;
        }

        uint client = simple.GetOwnerPlayer();
        if (ServerModule.Current.Players.IsLoggedInShipOwner(client, ship))
        {
            return SubmitPlayerDirective(client, operation);
        }

        BehaviorManager? manager = BehaviorManager.GetOrCreate(@object);
        if (manager == null)
        {
            return OperationFailed;
        }

        DirectiveInfo directive = new();
        directive.Kind = 0;
        directive.FireWeapons = operation.FireWeapons;
        directive.Behavior = -1;

        switch (operation.Type)
        {
            case OperationType.DirectiveWaitForPlayerManeuver:
            {
                WaitForPlayerManeuverDirective wait = (WaitForPlayerManeuverDirective)operation;
                int behavior = BehaviorTypes.GetBehaviorId(wait.Maneuver);
                if (behavior == -1)
                {
                    return OperationFailed;
                }
                directive.Kind = 2;
                directive.Behavior = behavior;
                manager.SetCurrentDirective(directive, operation);
                return OperationAccepted;
            }

            case OperationType.DirectiveCancel:
                manager.SetCurrentDirective(directive, operation);
                return OperationAccepted;

            default:
                break;
        }

        if (manager.GetCurrentDirective().Kind != 0)
        {
            return OperationBusy;
        }

        int directiveBehavior = DirectiveBehavior((int)operation.Type);
        if (directiveBehavior == -1)
        {
            return OperationFailed;
        }
        directive.Kind = 1;
        directive.Behavior = directiveBehavior;
        return manager.SetCurrentDirective(directive, operation) ? OperationAccepted : OperationFailed;
    }

    public static void UpdateFormationState(uint ship, uint leader, in Vector offset)
    {
        SpaceObject? @object = ServerSpace.GetLiveObject(ship);
        if (@object == null)
        {
            return;
        }

        SpaceObject? oldLeader = null;
        @object.GetFormationLeader(ref oldLeader);
        SpaceObject? newLeader = ServerSpace.GetLiveObject(leader);

        if (!GameApi.SinglePlayer())
        {
            if (newLeader == oldLeader)
            {
                return;
            }

            if (oldLeader != null)
            {
                SendFormation(oldLeader, @object);
            }
        }

        if (oldLeader != null && oldLeader.GetId() != @object.GetId())
        {
            oldLeader.RemoveFormationFollower(@object);
        }

        @object.SetFormationLeader(newLeader);
        @object.SetFormationOffset(offset);
        if (newLeader != null && newLeader != @object)
        {
            newLeader.AddFormationFollower(@object);
        }

        if (!GameApi.SinglePlayer() && newLeader != null)
        {
            SendFormation(newLeader, null);
        }
    }

    public static void SetDirectivePriority(uint ship, ShipAi.DirectivePriority priority)
    {
        SpaceObject? @object = ServerSpace.GetLiveObject(ship);
        if (@object == null)
        {
            return;
        }
        BehaviorManager? manager = BehaviorManager.GetOrCreate(@object);
        if (manager == null)
        {
            return;
        }
        manager.SetDirectivePriority(priority);
    }

    public static int GetBehaviorId(uint ship)
    {
        SpaceObject? @object = ServerSpace.GetLiveObject(ship);
        if (@object == null)
        {
            return -1;
        }
        BehaviorManager? manager = BehaviorManager.GetOrCreate(@object);
        if (manager == null)
        {
            return -1;
        }
        return manager.CurrentBehavior;
    }

    public static int GetStateGraphId(uint ship)
    {
        SpaceObject? @object = ServerSpace.GetLiveObject(ship);
        if (@object == null)
        {
            return -1;
        }
        BehaviorManager? manager = BehaviorManager.GetOrCreate(@object);
        if (manager == null || manager.StateGraph == null)
        {
            return -1;
        }
        return manager.StateGraph.Id;
    }

    public static bool GetPersonality(uint ship, ShipAi.Personality personality)
    {
        SpaceObject? @object = ServerSpace.GetLiveObject(ship);
        if (@object == null)
        {
            return false;
        }
        BehaviorManager? manager = BehaviorManager.GetOrCreate(@object);
        if (manager == null)
        {
            return false;
        }
        manager.GetPersonality(personality);
        return true;
    }

    public static bool EnableManeuver(uint ship, int maneuver, bool enable)
    {
        SpaceObject? @object = ServerSpace.GetLiveObject(ship);
        if (@object == null)
        {
            return false;
        }
        BehaviorManager? manager = BehaviorManager.GetOrCreate(@object);
        if (manager == null)
        {
            return false;
        }
        manager.EnableManeuver(maneuver, enable);
        return true;
    }

    public static bool LockManeuvers(uint ship, bool @lock)
    {
        SpaceObject? @object = ServerSpace.GetLiveObject(ship);
        if (@object == null)
        {
            return false;
        }
        BehaviorManager? manager = BehaviorManager.GetOrCreate(@object);
        if (manager == null)
        {
            return false;
        }
        manager.LockManeuvers(@lock);
        return true;
    }

    public static ShipAi.ScanResponse GetScanResponse(uint scanner, uint ship, uint good)
    {
        SpaceObject? @object = ServerSpace.GetLiveObject(ship);
        if (@object == null)
        {
            return (ShipAi.ScanResponse)0;
        }

        SimpleObject? simple = ObjectCast.To<SimpleObject>(@object.GetCommonObject());
        uint client = simple != null ? simple.GetOwnerPlayer() : 0;
        if (ServerModule.Current.Players.IsLoggedInShipOwner(client, ship))
        {
            ServerModule.Current._client.SendScanNotify(client, scanner, good);
            return (ShipAi.ScanResponse)3;
        }

        BehaviorManager? manager = BehaviorManager.GetOrCreate(@object);
        if (manager == null)
        {
            return (ShipAi.ScanResponse)0;
        }
        return manager.GetScanResponse();
    }

    public static void SubmitForcedTarget(uint ship, uint target)
    {
        SpaceObject? @object = ServerSpace.GetLiveObject(ship);
        if (@object == null)
        {
            return;
        }
        BehaviorManager? manager = BehaviorManager.GetOrCreate(@object);
        if (manager == null || manager.Pilot == null)
        {
            return;
        }
        manager.Pilot.GetTargetManager().SubmitForcedTarget(target);
    }

    public static void SetPlayerEnemyClamp(uint ship, int minimum, int max)
    {
        SpaceObject? @object = ServerSpace.GetLiveObject(ship);
        if (@object == null)
        {
            return;
        }
        BehaviorManager? manager = BehaviorManager.GetOrCreate(@object);
        if (manager == null || manager.Pilot == null)
        {
            return;
        }
        manager.Pilot.GetTargetManager().SetPlayerEnemyClamp(minimum, max);
    }

    internal const ShipAi.OperationResult OperationAccepted = (ShipAi.OperationResult)1;

    internal const ShipAi.OperationResult OperationBusy = (ShipAi.OperationResult)2;

    internal const ShipAi.OperationResult OperationNoShip = (ShipAi.OperationResult)4;

    internal const ShipAi.OperationResult OperationFailed = (ShipAi.OperationResult)5;

    internal static int DirectiveBehavior(int type)
    {
        switch (type)
        {
            case 3: return 2;
            case 4: return 17;
            case 5: return 3;
            case 7: return 15;
            case 9: return 16;
            case 12: return 20;
            case 13: return 7;
            case 14: return 8;
            case 15: return 9;
            case 17: return 14;
            case 20: return 6;
            default: return -1;
        }
    }

    internal static Ship? PlayerShip(SpaceObject? @object)
    {
        Ship? ship = ObjectCast.To<Ship>(@object.GetCommonObject());
        return ship != null && ship.IsPlayer() ? ship : null;
    }

    internal static void SendFormation(SpaceObject? leader, SpaceObject? leavingShip)
    {
        SpaceObject?[] followers = new SpaceObject?[16];
        uint count = (uint)leader.GetFormationFollowerCount();
        leader.GetFormationFollowers(followers, 16);
        if (count > 16)
        {
            count = 16;
        }

        global::System.Collections.Generic.List<uint> formation = new();
        if (leavingShip == null || count != 0)
        {
            formation.Add(leader.GetId());
        }
        for (uint followerIndex = 0; followerIndex < count; followerIndex++)
        {
            if (leavingShip == null || followers[followerIndex].GetId() != leavingShip.GetId())
            {
                formation.Add(followers[followerIndex].GetId());
            }
        }

        for (uint followerIndex = 0; followerIndex < count; followerIndex++)
        {
            Ship? ship = PlayerShip(followers[followerIndex]);
            if (ship != null)
            {
                ServerModule.Current._client.SendFormationMembers(ship.GetOwnerPlayer(), formation);
            }
        }
        Ship? leaderShip = PlayerShip(leader);
        if (leaderShip != null)
        {
            ServerModule.Current._client.SendFormationMembers(leaderShip.GetOwnerPlayer(), formation);
        }
    }

    internal static ShipAi.OperationResult SubmitPlayerDirective(uint client, ShipAi.Operation? operation)
    {
        SetDirectivePacket directive = new();

        switch ((int)operation.Type)
        {
            case 21:
                directive.Kind = (uint)DirectiveKind.DirectiveCancel;
                break;

            case 12:
            {
                ShipAi.DelayDirective delay = (ShipAi.DelayDirective)operation;
                directive.Kind = (uint)DirectiveKind.DirectiveDelay;
                directive.DelayTime = delay.Time;
                break;
            }

            case 13:
            {
                ShipAi.DockDirective dock = (ShipAi.DockDirective)operation;
                directive.Kind = (uint)DirectiveKind.DirectiveDock;
                directive.DockTarget = dock.Target;
                directive.DockDirectionRing = dock.DirectionRing;
                directive.DockUseIndex = dock.UseIndex;
                directive.DockIndex = dock.Index;
                directive.PaceObject = dock.PaceObject;
                directive.PaceNearDistance = dock.PaceNearDistance;
                directive.PaceFarDistance = dock.PaceFarDistance;
                break;
            }

            case 4:
            {
                ShipAi.FollowDirective follow = (ShipAi.FollowDirective)operation;
                directive.Kind = (uint)DirectiveKind.DirectiveFollow;
                directive.FollowTarget = follow.Target;
                directive.FollowDistance = follow.Distance;
                directive.FollowOffset = follow.Offset;
                directive.FollowMaxRange = follow.MaxRange;
                break;
            }

            case 20:
                directive.Kind = (uint)DirectiveKind.DirectiveIdle;
                break;

            case 3:
            {
                ShipAi.GotoDirective gotoOperation = (ShipAi.GotoDirective)operation;
                directive.Kind = (uint)DirectiveKind.DirectiveGoto;
                directive.GotoType = (uint)gotoOperation.GotoType;
                directive.GotoPosition = gotoOperation.Position;
                directive.GotoTarget = gotoOperation.Target;
                directive.GotoSpline0 = gotoOperation.Spline.Points[0];
                directive.GotoSpline1 = gotoOperation.Spline.Points[1];
                directive.GotoSpline2 = gotoOperation.Spline.Points[2];
                directive.GotoSpline3 = gotoOperation.Spline.Points[3];
                directive.GotoRange = gotoOperation.Range;
                directive.GotoThrust = gotoOperation.Thrust;
                directive.GotoKeepMoving = gotoOperation.KeepMoving;
                directive.GotoForceCruise = gotoOperation.ForceCruise;
                directive.GotoNoCruise = gotoOperation.NoCruise;
                directive.PaceObject = gotoOperation.PaceObject;
                directive.PaceNearDistance = gotoOperation.PaceNearDistance;
                directive.PaceFarDistance = gotoOperation.PaceFarDistance;
                directive.GotoNoAvoidance = gotoOperation.NoAvoidance;
                break;
            }

            default:
                return OperationFailed;
        }

        ServerModule.Current._client.SendSetDirective(client, directive);
        return OperationAccepted;
    }
}
