using Liberty.Game.Content.Players;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.MissionScripts;

public class MissionDistanceNag : MissionNag
{
    public readonly MissionBase Mission;

    public ObjectId Target;

    public float Distance;

    public StringId FailureText;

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

    public MissionDistanceNag(MissionBase mission)
    {
        Mission = mission;
        Target = ObjectId.None;
        Distance = 2000.0f;
        FailureText = MissionBase.DefaultResultText;
        TargetPosition = new Vector(0.0f, 0.0f, 0.0f);
        LastPlayerPosition = new Vector(0.0f, 0.0f, 0.0f);
        HasPosition = false;
        InCombat = false;
        OutOfCombat = true;
        IsMissionAreaNag = false;
        TimerId = 0;
        IsTimerRunning = false;
        NagsLeft = MissionNags.NagCount;

        Events.Add(typeof(HeartbeatMessage));
        Events.Add(typeof(CommCompleteMessage));
        Events.Add(typeof(TimerExpiredMessage));
        Events.Add(typeof(TradelaneEnterMessage));
        Events.Add(typeof(JumpOutMessage));
        Events.Add(typeof(DockedMessage));
    }

    public override void Say(string lineName)
    {
        ContentPlayer? player = ContentPlayer.Find(Client);
        NpcShip? npc = Speaker.IsValid ? Mission.FindShip(Speaker) : null;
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

        if (!Speaker.IsValid)
        {
            CountNag();
        }
    }

    public virtual bool CountNag()
    {
        if (--NagsLeft == 0)
        {
            Mission.SetResult(MissionState.Failed, FailureText);
            return false;
        }
        return true;
    }

    public override void HandleEvent(ControllerMessage message)
    {
        SystemInfo? info = SystemInfo.Get(System);
        if (info == null)
        {
            return;
        }

        ContentPlayer? player = ContentPlayer.Find(Client);
        if (player == null || !player.GetShipId().IsValid)
        {
            return;
        }

        switch (message)
        {
        case HeartbeatMessage:
            if (Target.IsValid)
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
                GameApi.SetTimer(Mission.Id, new TimerExpiredMessage { Id = TimerId }, MissionNags.NagTime);
            }
            break;

        case CommCompleteMessage comm:
        {
            if ((Speaker == comm.Sender || !comm.Sender.IsValid) && LastLine == comm.Line && comm.Result == CommResult.Said)
            {
                if (!CountNag())
                {
                    return;
                }
            }
            break;
        }

        case TimerExpiredMessage expired:
        {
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

            if (Target.IsValid)
            {
                ObjectType type = ObjectType.None;
                if (SpaceObjects.GetType(Target, ref type))
                {
                    if (type.IsShip)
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
                    else if (type is ObjectType.Station or ObjectType.DockingRing)
                    {
                        Say("nag_dst_base");
                    }
                    else if (type == ObjectType.JumpHole)
                    {
                        Say("nag_dst_hole");
                    }
                    else if (type.IsGate)
                    {
                        Say("nag_dst_gate");
                    }
                    else if (type == ObjectType.TradelaneRing)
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
                GameApi.SetTimer(Mission.Id, new TimerExpiredMessage { Id = TimerId }, MissionNags.NagTime);
            }
            break;
        }

        case JumpOutMessage jump:
        {
            ObjectType type = ObjectType.None;
            if (SpaceObjects.GetType(Target, ref type) && type.IsGate && Target == jump.Gate &&
                player.GetShipId() == jump.Ship)
            {
                Done = true;
            }
            break;
        }

        case TradelaneEnterMessage lane:
        {
            if (Target == lane.FirstRing && player.GetShipId() == lane.Ship)
            {
                Done = true;
            }
            break;
        }

        case DockedMessage dock:
        {
            ObjectType type = ObjectType.None;
            if (dock.Ship == player.GetShipId() && dock.Ship.IsValid && SpaceObjects.GetType(Target, ref type))
            {
                BaseId dockingTarget = BaseId.None;
                SpaceObjects.GetDockingTarget(Target, ref dockingTarget);
                if ((type == ObjectType.Station && dock.Target.IsValid && dockingTarget == dock.Target) ||
                    (type == ObjectType.DockingRing && Target == dock.Host))
                {
                    Done = true;
                }
            }
            break;
        }
        }
    }
}
