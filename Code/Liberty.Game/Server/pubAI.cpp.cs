
namespace Liberty.Game.Server;
using static Liberty.Game.Server.pubAI_cpp;

public static partial class Pub
{
    public static partial class AI
    {
        public static void SubmitState(uint ship, Pub.AI.BaseOp? op)
        {
            if ((ship & 0x3FFFFFFF) == 0)
            {
                return;
            }
            IObjRW? @object = GetObjRW(ship);
            if (@object == null)
            {
                return;
            }

            IBehaviorManager? manager = GetBehaviorManager(@object);
            if (manager == null)
            {
                return;
            }

            switch (op.type)
            {
                case OP_TYPE.OP_SET_PERSONALITY:
                {
                    SetPersonalityParams @params = (SetPersonalityParams)op;
                    manager.set_state_graph(@params.stateGraph, false);
                    if (@params.directiveCallback != SetPersonalityParams.KEEP)
                    {
                        manager.set_directive_callback(@params.directiveCallback);
                    }
                    if (@params.contentCallback != SetPersonalityParams.KEEP)
                    {
                        manager.set_content_callback(@params.contentCallback);
                    }
                    if (@params.personalityValid)
                    {
                        manager.set_personality(@params.personality);
                    }
                    return;
                }

                case OP_TYPE.OP_SET_ZONE_BEHAVIOR:
                {
                    SetZoneBehaviorParams @params = (SetZoneBehaviorParams)op;
                    PathfindManager? pathfind = manager.pathfindManager;
                    PathfindManager.UserZone zone = new();

                    switch (@params.mode)
                    {
                        case 0:
                            zone.exclude = 0;
                            break;

                        case 1:
                            zone.exclude = 1;
                            break;

                        case 2:
                            pathfind.clear_user_zone();
                            return;
                    }

                    switch (@params.zoneType)
                    {
                        case 0:
                            zone.type = 0;
                            zone.sphere.center = @params.position;
                            zone.sphere.radius = @params.radius;
                            break;

                        case 1:
                        {
                            zone.type = 1;
                            Vector center = (@params.corner1 + @params.corner2) * 0.5f;
                            Vector half = new Vector(global::System.MathF.Abs(@params.corner1.X - center.X), global::System.MathF.Abs(@params.corner1.Y - center.Y),
                                global::System.MathF.Abs(@params.corner1.Z - center.Z));
                            zone.box.xform = new Transform(center);
                            zone.box.extent = half;
                            break;
                        }

                        case 2:
                            zone.type = 2;
                            zone.@object = @params.@object;
                            zone.sphere.radius = @params.radius;
                            break;
                    }

                    pathfind.submit_user_zone(zone);
                    break;
                }

                case OP_TYPE.OP_SET_FLAG:
                {
                    SetFlagParams @params = (SetFlagParams)op;
                    switch (@params.flag)
                    {
                        case 0:
                            manager.pathfindManager.enabled = @params.value;
                            break;

                        case 1:
                            manager.sys.set_maneuvers_enabled(@params.value);
                            break;
                    }
                    break;
                }

                default:
                    break;
            }

        }

        public static Pub.AI.OP_RTYPE SubmitDirective(uint ship, Pub.AI.BaseOp? op)
        {
            if ((ship & 0x3FFFFFFF) == 0)
            {
                return OP_NO_SHIP;
            }
            if (!op.validate())
            {
                return OP_FAILED;
            }

            IObjRW? @object = GetObjRW(ship);
            if (@object == null)
            {
                return OP_FAILED;
            }
            CSimple? simple = CObjectCast<CSimple>(@object.cobject());
            if (simple == null || simple.objectDB == null)
            {
                return OP_FAILED;
            }

            uint client = simple.GetOwnerPlayer();
            if (ServerModule.Current.Players.is_valid_ship_owner(client, ship))
            {
                return SubmitPlayerDirective(client, op);
            }

            IBehaviorManager? manager = GetBehaviorManager(@object);
            if (manager == null)
            {
                return OP_FAILED;
            }

            IDirectiveInfo info = new();
            info.kind = 0;
            info.fireWeapons = op.fireWeapons;
            info.behavior = -1;

            switch (op.type)
            {
                case OP_TYPE.OP_DIRECTIVE_WAIT_FOR_PLAYER_MANEUVER:
                {
                    DirectiveWaitForPlayerManeuverOp wait = (DirectiveWaitForPlayerManeuverOp)op;
                    int behavior = BehaviorTypes.get_behavior_id(wait.maneuver);
                    if (behavior == -1)
                    {
                        return OP_FAILED;
                    }
                    info.kind = 2;
                    info.behavior = behavior;
                    manager.set_current_directive(info, op);
                    return OP_ACCEPTED;
                }

                case OP_TYPE.OP_DIRECTIVE_CANCEL:
                    manager.set_current_directive(info, op);
                    return OP_ACCEPTED;

                default:
                    break;
            }

            if (manager.get_current_directive().kind != 0)
            {
                return OP_BUSY;
            }

            int behavior2 = DirectiveBehavior((int)op.type);
            if (behavior2 == -1)
            {
                return OP_FAILED;
            }
            info.kind = 1;
            info.behavior = behavior2;
            return manager.set_current_directive(info, op) ? OP_ACCEPTED : OP_FAILED;
        }

        public static void update_formation_state(uint ship, uint leader, in Vector offset)
        {
            IObjRW? @object = GetObjRW(ship);
            if (@object == null)
            {
                return;
            }

            IObjRW? oldLeader = null;
            @object.get_formation_leader(ref oldLeader);
            IObjRW? newLeader = GetObjRW(leader);

            if (!Pub.SinglePlayer())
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

            if (oldLeader != null && oldLeader.get_id() != @object.get_id())
            {
                oldLeader.remove_formation_follower(@object);
            }

            @object.set_formation_leader(newLeader);
            @object.set_formation_offset(offset);
            if (newLeader != null && newLeader != @object)
            {
                newLeader.add_formation_follower(@object);
            }

            if (!Pub.SinglePlayer() && newLeader != null)
            {
                SendFormation(newLeader, null);
            }

        }

        public static void set_directive_priority(uint ship, Pub.AI.DirectivePriority priority)
        {
            IObjRW? @object = GetObjRW(ship);
            if (@object == null)
            {
                return;
            }
            IBehaviorManager? manager = GetBehaviorManager(@object);
            if (manager == null)
            {
                return;
            }
            manager.set_directive_priority(priority);
        }

        public static int get_behavior_id(uint ship)
        {
            IObjRW? @object = GetObjRW(ship);
            if (@object == null)
            {
                return -1;
            }
            IBehaviorManager? manager = GetBehaviorManager(@object);
            if (manager == null)
            {
                return -1;
            }
            return manager.behaviorID;
        }

        public static int get_state_graph_id(uint ship)
        {
            IObjRW? @object = GetObjRW(ship);
            if (@object == null)
            {
                return -1;
            }
            IBehaviorManager? manager = GetBehaviorManager(@object);
            if (manager == null || manager.stateGraph == null)
            {
                return -1;
            }
            return manager.stateGraph.id;
        }

        public static bool get_personality(uint ship, Pub.AI.Personality personality)
        {
            IObjRW? @object = GetObjRW(ship);
            if (@object == null)
            {
                return false;
            }
            IBehaviorManager? manager = GetBehaviorManager(@object);
            if (manager == null)
            {
                return false;
            }
            manager.get_personality(personality);
            return true;
        }

        public static bool enable_maneuver(uint ship, int maneuver, bool enable)
        {
            IObjRW? @object = GetObjRW(ship);
            if (@object == null)
            {
                return false;
            }
            IBehaviorManager? manager = GetBehaviorManager(@object);
            if (manager == null)
            {
                return false;
            }
            manager.enable_maneuver(maneuver, enable);
            return true;
        }

        public static bool lock_maneuvers(uint ship, bool @lock)
        {
            IObjRW? @object = GetObjRW(ship);
            if (@object == null)
            {
                return false;
            }
            IBehaviorManager? manager = GetBehaviorManager(@object);
            if (manager == null)
            {
                return false;
            }
            manager.lock_maneuvers(@lock);
            return true;
        }

        public static Pub.AI.ScanResponse get_scan_response(uint scanner, uint ship, uint good)
        {
            IObjRW? @object = GetObjRW(ship);
            if (@object == null)
            {
                return (Pub.AI.ScanResponse)0;
            }

            CSimple? simple = CObjectCast<CSimple>(@object.cobject());
            uint client = simple != null ? simple.GetOwnerPlayer() : 0;
            if (ServerModule.Current.Players.is_valid_ship_owner(client, ship))
            {
                ServerModule.Current.pClient.Send_FLPACKET_SERVER_SCANNOTIFY(client, scanner, good);
                return (Pub.AI.ScanResponse)3;
            }

            IBehaviorManager? manager = GetBehaviorManager(@object);
            if (manager == null)
            {
                return (Pub.AI.ScanResponse)0;
            }
            return manager.get_scan_response();
        }

        public static void submit_forced_target(uint ship, uint target)
        {
            IObjRW? @object = GetObjRW(ship);
            if (@object == null)
            {
                return;
            }
            IBehaviorManager? manager = GetBehaviorManager(@object);
            if (manager == null || manager.sys == null)
            {
                return;
            }
            manager.sys.get_target_manager().submit_forced_target(target);
        }

        public static void set_player_enemy_clamp(uint ship, int min, int max)
        {
            IObjRW? @object = GetObjRW(ship);
            if (@object == null)
            {
                return;
            }
            IBehaviorManager? manager = GetBehaviorManager(@object);
            if (manager == null || manager.sys == null)
            {
                return;
            }
            manager.sys.get_target_manager().set_player_enemy_clamp(min, max);
        }
    }
}

internal static partial class pubAI_cpp
{
    internal const Pub.AI.OP_RTYPE OP_ACCEPTED = (Pub.AI.OP_RTYPE)1;
    internal const Pub.AI.OP_RTYPE OP_BUSY = (Pub.AI.OP_RTYPE)2;
    internal const Pub.AI.OP_RTYPE OP_NO_SHIP = (Pub.AI.OP_RTYPE)4;
    internal const Pub.AI.OP_RTYPE OP_FAILED = (Pub.AI.OP_RTYPE)5;

    public enum DirectiveKind : uint
    {
        DIRECTIVE_CANCEL = 0,
        DIRECTIVE_DELAY = 1,
        DIRECTIVE_DOCK = 2,
        DIRECTIVE_FOLLOW = 3,
        DIRECTIVE_GOTO = 4,
        DIRECTIVE_IDLE = 5,
    }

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

    internal static CShip? PlayerShip(IObjRW? @object)
    {
        CShip? ship = CObjectCast<CShip>(@object.cobject());
        return ship != null && ship.is_player() ? ship : null;
    }

    internal static void SendFormation(IObjRW? leader, IObjRW? without)
    {
        IObjRW?[] followers = new IObjRW?[16];
        uint count = (uint)leader.get_formation_follower_count();
        leader.get_formation_followers(followers, 16);
        if (count > 16)
        {
            count = 16;
        }

        global::System.Collections.Generic.List<uint> formation = new();
        if (without == null || count != 0)
        {
            formation.Add(leader.get_id());
        }
        for (uint i = 0; i < count; i++)
        {
            if (without == null || followers[i].get_id() != without.get_id())
            {
                formation.Add(followers[i].get_id());
            }
        }

        for (uint i = 0; i < count; i++)
        {
            CShip? ship = PlayerShip(followers[i]);
            if (ship != null)
            {
                ServerModule.Current.pClient.Send_FLPACKET_SERVER_MISCOBJUPDATE_FORMATION(ship.GetOwnerPlayer(), formation);
            }
        }
        CShip? ship2 = PlayerShip(leader);
        if (ship2 != null)
        {
            ServerModule.Current.pClient.Send_FLPACKET_SERVER_MISCOBJUPDATE_FORMATION(ship2.GetOwnerPlayer(), formation);
        }
    }

    internal static Pub.AI.OP_RTYPE SubmitPlayerDirective(uint client, Pub.AI.BaseOp? op)
    {
        FLPACKET_SETDIRECTIVE directive = new();

        switch ((int)op.type)
        {
            case 21:
                directive.kind = (uint)DirectiveKind.DIRECTIVE_CANCEL;
                break;

            case 12:
            {
                Pub.AI.DirectiveDelayOp delay = (Pub.AI.DirectiveDelayOp)op;
                directive.kind = (uint)DirectiveKind.DIRECTIVE_DELAY;
                directive.delayTime = delay.time;
                break;
            }

            case 13:
            {
                Pub.AI.DirectiveDockOp dock = (Pub.AI.DirectiveDockOp)op;
                directive.kind = (uint)DirectiveKind.DIRECTIVE_DOCK;
                directive.dockTarget = dock.target;
                directive.dockDirectionRing = dock.directionRing;
                directive.dockUseIndex = dock.useIndex;
                directive.dockIndex = dock.index;
                directive.paceObject = dock.paceObject;
                directive.paceNearDistance = dock.paceNearDistance;
                directive.paceFarDistance = dock.paceFarDistance;
                break;
            }

            case 4:
            {
                Pub.AI.DirectiveFollowOp follow = (Pub.AI.DirectiveFollowOp)op;
                directive.kind = (uint)DirectiveKind.DIRECTIVE_FOLLOW;
                directive.followTarget = follow.target;
                directive.followDistance = follow.distance;
                directive.followOffset = follow.offset;
                directive.followMaxRange = follow.maxRange;
                break;
            }

            case 20:
                directive.kind = (uint)DirectiveKind.DIRECTIVE_IDLE;
                break;

            case 3:
            {
                Pub.AI.DirectiveGotoOp go = (Pub.AI.DirectiveGotoOp)op;
                directive.kind = (uint)DirectiveKind.DIRECTIVE_GOTO;
                directive.gotoType = (uint)go.gotoType;
                directive.gotoPosition = go.position;
                directive.gotoTarget = go.target;
                directive.gotoSpline0 = go.spline.points[0];
                directive.gotoSpline1 = go.spline.points[1];
                directive.gotoSpline2 = go.spline.points[2];
                directive.gotoSpline3 = go.spline.points[3];
                directive.gotoRange = go.range;
                directive.gotoThrust = go.thrust;
                directive.gotoKeepMoving = go.keepMoving;
                directive.gotoForceCruise = go.forceCruise;
                directive.gotoNoCruise = go.noCruise;
                directive.paceObject = go.paceObject;
                directive.paceNearDistance = go.paceNearDistance;
                directive.paceFarDistance = go.paceFarDistance;
                directive.gotoNoAvoidance = go.noAvoidance;
                break;
            }

            default:
                return OP_FAILED;
        }

        ServerModule.Current.pClient.Send_FLPACKET_SERVER_SETDIRECTIVE(client, directive);
        return OP_ACCEPTED;
    }
}
