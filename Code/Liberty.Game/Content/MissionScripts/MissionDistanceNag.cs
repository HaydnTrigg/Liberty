using Liberty.Game.Content.Players;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.MissionScripts;

public class MissionDistanceNag : MissionNag
{
    public MissionBase? Mission;

    public uint Target;

    public float Distance;

    public int FailureText;

    public Vector TargetPosition;

    public Vector LastPlayerPosition;

    public float Approach;

    public bool HasPosition;

    public bool InCombat;

    public bool OutOfCombat;

    public bool IsMissionAreaNag;

    public uint TimerId;

    public bool IsTimerRunning;

    public int NagsLeft;

    public MissionDistanceNag()
    {
        Mission = null;
        Target = 0;
        Distance = 2000.0f;
        FailureText = 1;
        TargetPosition = new Vector(0.0f, 0.0f, 0.0f);
        LastPlayerPosition = new Vector(0.0f, 0.0f, 0.0f);
        HasPosition = false;
        InCombat = false;
        OutOfCombat = true;
        IsMissionAreaNag = false;
        TimerId = 0;
        IsTimerRunning = false;
        NagsLeft = MissionNags.NagCount;

        Events.Add((uint)ControllerMessage.Heartbeat);
        Events.Add((uint)ControllerMessage.CommComplete);
        Events.Add((uint)ControllerMessage.TimerExpired);
        Events.Add((uint)ControllerMessage.TradelaneEnter);
        Events.Add((uint)ControllerMessage.JumpOut);
        Events.Add((uint)ControllerMessage.Docked);
    }

    public override void Say(string? lineName)
    {
        ContentPlayer? player = ContentPlayer.Find(Client);
        NpcShip? npc = !NicknameId.IsNull(Speaker) ? Mission!.FindShip(Speaker) : null;
        PlayerShip? ship = player != null ? player.Ship : null;

        if (npc == null || ship == null || npc.Leader != ship.Leader || npc.Leader == -1)
        {
            if (!HasPosition)
            {
                base.Say(lineName);
            }
            else if (!IsMissionAreaNag)
            {
                base.Say("nag_pos");
            }
            else
            {
                base.Say("nag_leaving_mission_area");
            }
        }

        if (NicknameId.IsNull(Speaker))
        {
            CountNag();
        }
    }

    public virtual bool CountNag()
    {
        if (--NagsLeft == 0)
        {
            Mission!.SetResult(0, FailureText);
            return false;
        }
        return true;
    }

    public override void HandleEvent(int @event, object? data)
    {
        SystemInfo? info = SystemInfo.Get(System);
        if (info == null)
        {
            return;
        }

        ContentPlayer? player = ContentPlayer.Find(Client);
        if (player == null || NicknameId.IsNull(player.GetShipId()))
        {
            return;
        }

        switch (@event)
        {
        case (int)ControllerMessage.Heartbeat:
            if (!NicknameId.IsNull(Target))
            {
                Matrix3 orientation = default;
                SpaceObjects.GetLocation(Target, ref TargetPosition, ref orientation);
            }

            if (!IsTimerRunning && (TargetPosition - player.GetPosition()).MagnitudeSquared() > Distance * Distance)
            {
                LastPlayerPosition = player.GetPosition();
                IsTimerRunning = true;
                Approach = MissionNags.NagApproach;
                TimerId = ContentModule.NextTimerId();
                GameApi.SetTimer(Mission!.Id, new Controllers.TimerExpired(TimerId), MissionNags.NagTime);
            }
            break;

        case (int)ControllerMessage.CommComplete:
        {
            CommCompleteMessage comm = (CommCompleteMessage)data!;
            if ((Speaker == comm.Sender || NicknameId.IsNull(comm.Sender)) && LastLine == comm.Line && comm.Result == 0)
            {
                if (!CountNag())
                {
                    return;
                }
            }
            break;
        }

        case (int)ControllerMessage.TimerExpired:
        {
            Controllers.TimerExpired expired = (Controllers.TimerExpired)data!;
            if (!IsTimerRunning || expired.Id != TimerId)
            {
                break;
            }

            float moved = (LastPlayerPosition - TargetPosition).Magnitude();
            float current = (player.GetPosition() - TargetPosition).Magnitude();
            if (moved - current >= Approach || current <= Distance)
            {
                TimerId = 0;
                IsTimerRunning = false;
                NagsLeft = MissionNags.NagCount;
                break;
            }

            LastPlayerPosition = player.GetPosition();

            if (!NicknameId.IsNull(Target))
            {
                ObjectType type = ObjectType.None;
                if (SpaceObjects.GetType(Target, ref type))
                {
                    if ((type & ObjectType.Ships) != 0)
                    {
                        NpcShip? npc = info.FindNpcShip(Target);
                        if (npc != null)
                        {
                            if (npc.IsInCombat() && InCombat)
                            {
                                Say("nag_dst_ship");
                            }
                            else if (!npc.IsInCombat() && OutOfCombat)
                            {
                                Say("nag_pos");
                            }
                            else
                            {
                                IsTimerRunning = false;
                            }
                        }
                    }
                    else if ((type & ObjectType.Station) != 0 || (type & ObjectType.DockingRing) != 0)
                    {
                        Say("nag_dst_base");
                    }
                    else if ((type & ObjectType.JumpHole) != 0)
                    {
                        Say("nag_dst_hole");
                    }
                    else if ((type & ObjectType.Gates) != 0)
                    {
                        Say("nag_dst_gate");
                    }
                    else if ((type & ObjectType.TradelaneRing) != 0)
                    {
                        Say("nag_dst_tl");
                    }
                }
            }
            else
            {
                Say("nag_pos");
            }

            if (IsTimerRunning)
            {
                LastPlayerPosition = player.GetPosition();
                Approach = MissionNags.NagApproach;
                TimerId = ContentModule.NextTimerId();
                GameApi.SetTimer(Mission!.Id, new Controllers.TimerExpired(TimerId), MissionNags.NagTime);
            }
            break;
        }

        case (int)ControllerMessage.JumpOut:
        {
            JumpOutMessage jump = (JumpOutMessage)data!;
            ObjectType type = ObjectType.None;
            if (SpaceObjects.GetType(Target, ref type) && (type & ObjectType.Gates) != 0 && Target == jump.Gate &&
                player.GetShipId() == jump.Ship)
            {
                Done = true;
            }
            break;
        }

        case (int)ControllerMessage.TradelaneEnter:
        {
            TradelaneMessage lane = (TradelaneMessage)data!;
            if (Target == lane.FirstRing && player.GetShipId() == lane.Ship)
            {
                Done = true;
            }
            break;
        }

        case (int)ControllerMessage.Docked:
        {
            DockedMessage dock = (DockedMessage)data!;
            ObjectType type = ObjectType.None;
            if (dock.Ship == player.GetShipId() && !NicknameId.IsNull(dock.Ship) && SpaceObjects.GetType(Target, ref type))
            {
                uint dockingTarget = 0;
                SpaceObjects.GetDockingTarget(Target, ref dockingTarget);
                if (((type & ObjectType.Station) != 0 && !NicknameId.IsNull(dock.Target) && dockingTarget == dock.Target) ||
                    ((type & ObjectType.DockingRing) != 0 && Target == dock.Host))
                {
                    Done = true;
                }
            }
            break;
        }
        }
    }
}
