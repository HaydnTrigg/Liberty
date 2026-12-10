
namespace Liberty.Game.Common
{
}

namespace Liberty.Game.Server
{
    public static partial class Pub
    {
        public static partial class AI
        {
            public enum OP_TYPE
            {
                OP_SET_PERSONALITY = 0,
                OP_SET_ZONE_BEHAVIOR = 1,
                OP_SET_FLAG = 2,
                OP_DIRECTIVE_GOTO = 3,
                OP_DIRECTIVE_FOLLOW = 4,
                OP_DIRECTIVE_TRAIL = 5,
                OP_DIRECTIVE_STRAFE = 6,
                OP_DIRECTIVE_FACE = 7,
                OP_DIRECTIVE_RAM = 8,
                OP_DIRECTIVE_TRACTOR_BEAM = 9,
                OP_DIRECTIVE_EVADE = 10,
                OP_DIRECTIVE_DRASTIC_EVADE = 11,
                OP_DIRECTIVE_DELAY = 12,
                OP_DIRECTIVE_DOCK = 13,
                OP_DIRECTIVE_LAUNCH = 14,
                OP_DIRECTIVE_INSTANT_TRADELANE = 15,
                OP_DIRECTIVE_FORMATION = 16,
                OP_DIRECTIVE_GUIDE = 17,
                OP_DIRECTIVE_WAIT_FOR_SHIP = 18,
                OP_DIRECTIVE_WAIT_FOR_PLAYER_MANEUVER = 19,
                OP_DIRECTIVE_IDLE = 20,
                OP_DIRECTIVE_CANCEL = 21,
            }

            public enum OP_RTYPE
            {
            }

            public enum ScanResponse
            {
            }

            public enum DirectivePriority
            {
            }

            public abstract partial class BaseOp
            {
                public abstract bool validate();

                public BaseOp(Pub.AI.OP_TYPE op_type)
                {
                    type = op_type;
                    fireWeapons = 0;
                }

                public Pub.AI.OP_TYPE type;
                public int fireWeapons;
            }

            public partial interface DirectiveCallback
            {
                void directive_event(uint arg0, uint arg1);
            }

            public partial interface ContentCallback
            {
                public enum CSNType
                {
                }

                public enum CreationType
                {
                }

                public enum FleeReason
                {
                }

                public enum FollowStatusType
                {
                }

                public enum InformationType
                {
                }

                public enum LeadProgressType
                {
                }

                public enum TetherStatusType
                {
                }

                void follow_event(uint arg0, uint arg1, Pub.AI.ContentCallback.FollowStatusType arg2, float arg3)
                {
                }

                void tether_object_event(uint arg0, uint arg1, Pub.AI.ContentCallback.TetherStatusType arg2, in Vector arg3)
                {
                }

                void lead_object_event(uint arg0, uint arg1, Pub.AI.ContentCallback.LeadProgressType arg2, float arg3, in Vector arg4)
                {
                }

                void ship_in_sights_event(uint arg0)
                {
                }

                bool request_flee_destination(uint arg0, Pub.AI.ContentCallback.FleeReason arg1, ref int arg2, ref Vector arg3, ref uint arg4, ref float arg5)
                {
                    return false;
                }

                bool information_request(Pub.AI.ContentCallback.InformationType arg0, int arg1, ref string arg2)
                {
                    return false;
                }

                void scan_state_change(bool arg0)
                {
                }

                void combat_state_notification(Pub.AI.ContentCallback.CSNType arg0, uint arg1, uint arg2)
                {
                }

                void combat_drift_event()
                {
                }

                Pub.AI.ContentCallback.CreationType get_creation_type()
                {
                    return (Pub.AI.ContentCallback.CreationType)3;
                }
            }

            public partial class SetPersonalityParams : Pub.AI.BaseOp
            {
                public int stateGraph;
                public Pub.AI.ContentCallback? contentCallback;
                public Pub.AI.DirectiveCallback? directiveCallback;
                public bool personalityValid;
                public Pub.AI.Personality personality = new();

                public static readonly KeepCallback KEEP = new KeepCallback();

                public sealed class KeepCallback : Pub.AI.ContentCallback, Pub.AI.DirectiveCallback
                {
                    public void directive_event(uint arg0, uint arg1)
                    {
                        throw new global::System.InvalidOperationException("the -1 directive callback was called");
                    }
                }
            }

            public partial class SetZoneBehaviorParams : Pub.AI.BaseOp
            {
                public int zoneType;
                public int mode;
                public Vector position;
                public uint @object;
                public Vector corner1;
                public Vector corner2;
                public float radius;
            }

            public partial class SetFlagParams : Pub.AI.BaseOp
            {
                public int flag;
                public bool value;
            }

            public partial class GSplinePath
            {
                public GSplinePath()
                {
                }

                public Vector[] points = new Vector[4];
            }

            public partial class DirectiveGotoOp : Pub.AI.BaseOp
            {
                public int gotoType;
                public Vector position;
                public uint target;
                public Pub.AI.GSplinePath spline = new();
                public float range;
                public float thrust;
                public bool keepMoving;
                public bool unknown59;
                public bool forceCruise;
                public bool noCruise;
                public uint paceObject;
                public float paceNearDistance;
                public float paceFarDistance;
                public float paceSpeedRatio;
                public bool noAvoidance;
            }

            public partial class DirectiveFollowOp : Pub.AI.BaseOp
            {
                public uint target;
                public float distance;
                public Vector offset;
                public float maxRange;
            }

            public partial class DirectiveTrailOp : Pub.AI.BaseOp
            {
                public uint target;
                public float distance;
                public int unknown14;
                public int unknown18;
            }

            public partial class DirectiveStrafeOp : Pub.AI.BaseOp
            {
                public uint target;
            }

            public partial class DirectiveFaceOp : Pub.AI.BaseOp
            {
                public int faceType;
                public uint target;
                public Vector position;
                public Matrix3 orientation;
                public bool engineKill;
            }

            public partial class DirectiveRamOp : Pub.AI.BaseOp
            {
                public uint target;
            }

            public partial class DirectiveTractorBeamOp : Pub.AI.BaseOp
            {
                public uint target;
                public bool unknown10;
            }

            public partial class DirectiveFormationOp : Pub.AI.BaseOp
            {
            }

            public partial class DirectiveEvadeOp : Pub.AI.BaseOp
            {
                public uint target;
            }

            public partial class DirectiveDrasticEvadeOp : Pub.AI.BaseOp
            {
                public int evadeType;
                public Vector nudge;
                public float time;
                public int unknown20;
                public Vector unknown24;
            }

            public partial class DirectiveDockOp : Pub.AI.BaseOp, IClone<DirectiveDockOp>
            {
                public uint target;
                public uint directionRing;
                public bool useIndex;
                public int index;
                public uint paceObject;
                public float paceNearDistance;
                public float paceFarDistance;
                public float paceSpeedRatio;

                public DirectiveDockOp Clone()
                {
                    DirectiveDockOp copy = new DirectiveDockOp();
                    copy.CopyFrom(this);
                    return copy;
                }

                public void CopyFrom(DirectiveDockOp other)
                {
                    fireWeapons = other.fireWeapons;
                    target = other.target;
                    directionRing = other.directionRing;
                    useIndex = other.useIndex;
                    index = other.index;
                    paceObject = other.paceObject;
                    paceNearDistance = other.paceNearDistance;
                    paceFarDistance = other.paceFarDistance;
                    paceSpeedRatio = other.paceSpeedRatio;
                }
            }

            public partial class DirectiveLaunchOp : Pub.AI.BaseOp
            {
                public uint target;
                public int index;
                public uint terminal;
            }

            public partial class DirectiveInstantTradelaneOp : Pub.AI.BaseOp
            {
                public uint target;
                public uint nextRing;
                public float position;
            }

            public partial class DirectiveDelayOp : Pub.AI.BaseOp
            {
                public float time;
            }

            public partial class DirectiveCancelOp : Pub.AI.BaseOp
            {
            }

            public partial class DirectiveWaitForShip : Pub.AI.BaseOp
            {
                public uint target;
                public int unknown10;
            }

            public partial class DirectiveWaitForPlayerManeuverOp : Pub.AI.BaseOp
            {
                public string? maneuver;
            }

            public partial class DirectiveIdleOp : Pub.AI.BaseOp
            {
            }

            public partial class DirectiveGuideOp : Pub.AI.BaseOp
            {
                public Pub.AI.DirectiveGotoOp gotoOp = new();
                public Pub.AI.DirectiveFollowOp followOp = new();
                public bool lead;
                public float period;
                public float maxAngle;
                public int unknownAC;
                public float maxClosing;
                public float minClosing;
                public float range;
            }
        }
    }
}
