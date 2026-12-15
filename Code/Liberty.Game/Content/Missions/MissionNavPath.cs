using System;
using System.Collections.Generic;
using System.IO;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.Space;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Players;
using Liberty.Game.Server.Space;
using static System.FormattableString;

namespace Liberty.Game.Content.Missions;

public class MissionNavPath
{
    public MissionNavPath(Mission owner)
    {
        Owner = owner;
        TargetPosition = new Vector(0.0f, 0.0f, 0.0f);
        TargetId = ObjectId.None;
        TargetRadius = 0;
        PathIds = FormattedStringIds.IdsSpace;
        ArrivalIds = FormattedStringIds.IdsSpace;
        TargetSystem = SystemId.None;
        Active = false;
        PathState = MissionNavPathState.None;
        TimerId = 0;
        HasArrived = false;
    }

    public void ClearPath()
    {
        Objectives.DeleteAll();
        Legs.Clear();
    }

    public OwnedObjectiveList Objectives = new();

    public Vector TargetPosition;

    public ObjectId TargetId;

    public float TargetRadius;

    public string TargetName { get; set => field = NameLimits.Cut(value ?? "", NameLimits.Nickname); } = "";

    public List<GuideWaypoint> Legs = new();

    public StringId PathIds;

    public StringId ArrivalIds;

    public SystemId TargetSystem;

    public bool Active;

    public MissionNavPathState PathState;

    public uint TimerId;

    public readonly Mission Owner;

    public bool HasArrived;

    protected virtual void Destruct()
    {
        Objectives.Delete();
    }

    public void Delete() => Destruct();

    public void HandleMessage(ControllerMessage message)
    {
        if (!Active)
        {
            return;
        }

        void StartTimer()
        {
            TimerId = ContentModule.NextTimerId();
            GameApi.SetTimer(Owner.Id, new TimerExpiredMessage { Id = TimerId }, Interval);
        }

        switch (message)
        {
        case HeartbeatMessage:
            if (PathState == MissionNavPathState.Loaded)
            {
                StartTimer();
                PathState = MissionNavPathState.New;
            }
            break;

        case TradelaneEnterMessage lane:
            if (PathState == MissionNavPathState.Sent && ContentPlayer.Find(Owner.OwnerClient) != null)
            {
                ObjectId ship = lane.Ship;
                if (ship == Owner.RequiredOwnerPlayer.GetShipId() && ship.IsValid)
                {
                    PathState = MissionNavPathState.Waiting;
                    SendPathObjectives(true, false);
                }
            }
            break;

        case BaseExitMessage arguments:
        {
            if (PathState == MissionNavPathState.Sent && Owner.OwnerClient == arguments.Client && Owner.OwnerClient != ClientId.None)
            {
                PathState = MissionNavPathState.Waiting;
            }
            break;
        }

        case TradelaneLeaveMessage lane:
            if (PathState == MissionNavPathState.Waiting && ContentPlayer.Find(Owner.OwnerClient) != null)
            {
                ObjectId ship = lane.Ship;
                if (ship == Owner.RequiredOwnerPlayer.GetShipId() && ship.IsValid)
                {
                    StartTimer();
                    PathState = MissionNavPathState.Sent;
                }
            }
            break;

        case PlayerLaunchedMessage launched:
            if (Owner.OwnerClient == launched.Client &&
                Owner.OwnerClient != ClientId.None)
            {
                if (PathState == MissionNavPathState.Waiting)
                {
                    StartTimer();
                    PathState = MissionNavPathState.Sent;
                }
                if (Owner.RequiredOwnerPlayer.GetSystemId() == TargetSystem)
                {
                    TargetId = Owner.FindObjectId(TargetName);
                }

                PlanPath();
                SendPathObjectives(false, true);
                StartTimer();
            }
            break;

        case ShipDestroyedMessage destroyed:
            if (Owner.OwnerClient == destroyed.Client &&
                Owner.OwnerClient != ClientId.None)
            {
                TargetId = ObjectId.None;
            }
            break;

        case SystemExitMessage:
            ClearPath();
            SendPathObjectives(false, false);
            break;

        case SystemEnterMessage enter:
        {
            if (Owner.OwnerClient == enter.Client && ContentPlayer.Find(Owner.OwnerClient) != null)
            {
                if (enter.System != TargetSystem)
                {
                    TargetId = ObjectId.None;
                    break;
                }
                if (TargetName.Length != 0)
                {
                    TargetId = Owner.FindObjectId(TargetName);
                }

                PlanPath();
                SendPathObjectives(false, true);
                StartTimer();
            }
            break;
        }

        case TimerExpiredMessage expired:
            if (expired.Id == TimerId && PathState != MissionNavPathState.Waiting)
            {
                PlanPath();
                SendPathObjectives(false, false);
                StartTimer();
            }
            break;

        case MissionStartedMessage arguments:
        {
            if (arguments.Client == Owner.OwnerClient && (arguments.Mission == Owner.Id || NicknameId.IsNull(arguments.Mission)))
            {
                PlanPath();
                SendPathObjectives(false, false);
                StartTimer();
            }
            break;
        }
        }
    }

    public void Save(TextWriter file)
    {
        file.WriteLine(Invariant($"nnpath = {(uint)PathIds}, {(uint)ArrivalIds}, {TargetPosition.X:F6}, {TargetPosition.Y:F6}, {TargetPosition.Z:F6}, {TargetName}, {TargetSystem}"));
    }

    public void LoadPath(IniFileReader ini)
    {
        PathIds = (StringId)ini.GetValueInt(0);
        ArrivalIds = (StringId)ini.GetValueInt(1);
        float z = ini.GetValueFloat(4);
        float y = ini.GetValueFloat(3);
        float x = ini.GetValueFloat(2);
        TargetPosition = new Vector(x, y, z);
        if (!ini.IsValueEmpty(5))
        {
            TargetName = ini.GetValueString(5);
        }
        TargetSystem = new SystemId((uint)ini.GetValueInt(6));
        PathState = MissionNavPathState.Loaded;
        Active = true;
    }

    public void PlanPath()
    {
        if (ContentPlayer.Find(Owner.OwnerClient) == null)
        {
            return;
        }

        SystemInfo? system = Owner.RequiredOwnerPlayer.GetSystem();
        if (system == null)
        {
            return;
        }

        ObjectId target = ObjectId.None;
        Vector position = default;

        if (system.GetId() == TargetSystem)
        {
            if (Owner.RequiredOwnerPlayer.Ship != null && TargetName.Length != 0)
            {
                if (!TargetId.IsValid)
                {
                    TargetId = Owner.FindObjectId(TargetName);
                    if (TargetId.IsValid)
                    {
                        Vector center = default;
                        SpaceObjects.GetRadius(TargetId, ref TargetRadius, ref center);
                    }
                }
                target = TargetId;

                Matrix3 orientation = default;
                SpaceObjects.GetLocation(target, ref TargetPosition, ref orientation);
            }
            position = TargetPosition;
        }
        else
        {
            target = SystemPaths.GetNextJump(system.GetId(), TargetSystem, ConnectionType.JumpGate);
            if (!target.IsValid)
            {
                target = SystemPaths.GetNextJump(system.GetId(), TargetSystem, ConnectionType.Any);
            }
            SystemPaths.GetJumpPosition(system.GetId(), target, ref position);
        }

        ClearPath();
        RoutePlanning.PlanWaypoints(system, Owner.RequiredOwnerPlayer.GetPosition(), position, Legs, TargetRadius + TargetMargin);

        StringId ids = PathIds;
        if (Legs.Count <= 1 && system.GetId() == TargetSystem)
        {
            ids = ArrivalIds;
            if (!HasArrived)
            {
                HasArrived = true;
                PathState = MissionNavPathState.Arrived;
            }
        }

        Owner.SetRouteObjectives(system, Legs, Objectives, PathIds, ids, ids, target, NavPathState.First, NavPathState.Next,
            NavPathState.First, false);
    }

    public void SendPathObjectives(bool skipFirst, bool arrived)
    {
        int count = Objectives.Count - (skipFirst ? 1 : 0);
        if (count <= 0)
        {
            return;
        }

        Player.MissionObjective[] objectives = MissionObjective.NewMissionObjectives(count);
        int shown = 0;

        for (int index = skipFirst ? 1 : 0; index < Objectives.Count; index++)
        {
            MissionObjective objective = Objectives[index];
            if (!objective.UpdateText())
            {
                continue;
            }

            ObjectiveState state;
            if (PathState == MissionNavPathState.New || PathState == MissionNavPathState.Arrived)
            {
                state = shown == 0 ? NavPathState.NewPath : NavPathState.Next;
                PathState = MissionNavPathState.Sent;
            }
            else if (arrived)
            {
                state = shown == 0 ? NavPathState.Arrived : NavPathState.Next;
                PathState = MissionNavPathState.Sent;
            }
            else
            {
                state = shown == 0 ? NavPathState.Current : NavPathState.Next;
            }
            objective.Objective.State = state;

            objectives[shown].CopyFrom(objective.Objective);
            shown++;
        }

        Player.SetMissionObjectives(Owner.OwnerClient, Owner.Id, objectives, (uint)count, Owner.MissionTitle,
            Owner.MissionType, Owner.MissionOffer);
    }

    public void Reset()
    {
        Active = false;
        ClearPath();
        TargetId = ObjectId.None;
        TargetName = "";
        TargetRadius = 0.0f;
        PathIds = FormattedStringIds.IdsSpace;
        ArrivalIds = FormattedStringIds.IdsSpace;
        TargetPosition = new Vector(0.0f, 0.0f, 0.0f);
        TargetSystem = SystemId.None;
        PathState = MissionNavPathState.None;
        HasArrived = false;
        TimerId = 0;
    }

    internal const float Interval = 1.0f;

    internal const float TargetMargin = 200.0f;
}
