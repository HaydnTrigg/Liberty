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
    internal const int PathLoaded = 1;

    internal const int PathNew = 2;

    internal const int PathSent = 3;

    internal const int PathWaiting = 4;

    internal const int PathArrived = 5;

    public MissionNavPath()
    {
        TargetPosition = new Vector(0.0f, 0.0f, 0.0f);
        TargetId = 0;
        TargetRadius = 0;
        PathIds = 1;
        ArrivalIds = 1;
        TargetSystem = 0;
        Active = false;
        PathState = 0;
        TimerId = 0;
        Owner = null;
        HasArrived = false;
    }

    public void ClearPath()
    {
        Objectives.DeleteAll();
        Legs.Clear();
    }

    public OwnedObjectiveList Objectives = new();

    public Vector TargetPosition;

    public uint TargetId;

    public float TargetRadius;

    public string TargetName { get; set => field = NameLimits.Cut(value ?? "", NameLimits.Nickname); } = "";

    public List<GuideWaypoint> Legs = new();

    public int PathIds;

    public int ArrivalIds;

    public uint TargetSystem;

    public bool Active;

    public int PathState;

    public uint TimerId;

    public Mission? Owner;

    public bool HasArrived;

    protected virtual void Destruct()
    {
        Objectives.Delete();
    }

    public void Delete() => Destruct();

    public void HandleMessage(int message, object? data)
    {
        if (!Active)
        {
            return;
        }

        void StartTimer()
        {
            TimerId = ContentModule.NextTimerId();
            Controllers.TimerExpired timer = new(TimerId);
            GameApi.SetTimer(Owner!.Id, timer, Interval);
        }

        switch (message)
        {
        case (int)ControllerMessage.Heartbeat:
            if (PathState == PathLoaded)
            {
                StartTimer();
                PathState = PathNew;
            }
            break;

        case (int)ControllerMessage.TradelaneEnter:
            if (PathState == PathSent && ContentPlayer.Find(Owner!.OwnerClient) != null)
            {
                uint ship = ((TradelaneMessage)data!).Ship;
                if (ship == Owner.OwnerPlayer!.GetShipId() && !NicknameId.IsNull(ship))
                {
                    PathState = PathWaiting;
                    SendPathObjectives(true, false);
                }
            }
            break;

        case (int)ControllerMessage.BaseExit:
        {
            ControllerArguments arguments = (ControllerArguments)data!;
            if (PathState == PathSent && Owner!.OwnerClient == arguments.Client && !NicknameId.IsNull(Owner.OwnerClient))
            {
                PathState = PathWaiting;
            }
            break;
        }

        case (int)ControllerMessage.TradelaneLeave:
            if (PathState == PathWaiting && ContentPlayer.Find(Owner!.OwnerClient) != null)
            {
                uint ship = ((TradelaneMessage)data!).Ship;
                if (ship == Owner.OwnerPlayer!.GetShipId() && !NicknameId.IsNull(ship))
                {
                    StartTimer();
                    PathState = PathSent;
                }
            }
            break;

        case (int)ControllerMessage.PlayerLaunched:
            if (Owner!.OwnerClient == ((PlayerLaunchedMessage)data!).Client &&
                !NicknameId.IsNull(Owner.OwnerClient))
            {
                if (PathState == PathWaiting)
                {
                    StartTimer();
                    PathState = PathSent;
                }
                if (Owner.OwnerPlayer!.GetSystemId() == TargetSystem)
                {
                    TargetId = Owner.FindObjectId(TargetName);
                }

                PlanPath();
                SendPathObjectives(false, true);
                StartTimer();
            }
            break;

        case (int)ControllerMessage.PlayerShipDestroyed:
            if (Owner!.OwnerClient == ((ShipDestroyedMessage)data!).Client &&
                !NicknameId.IsNull(Owner.OwnerClient))
            {
                TargetId = 0;
            }
            break;

        case (int)ControllerMessage.SystemExit:
            ClearPath();
            SendPathObjectives(false, false);
            break;

        case (int)ControllerMessage.SystemEnter:
        {
            SystemEnterMessage enter = (SystemEnterMessage)data!;
            if (Owner!.OwnerClient == enter.Client && ContentPlayer.Find(Owner.OwnerClient) != null)
            {
                if (enter.System != TargetSystem)
                {
                    TargetId = 0;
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

        case (int)ControllerMessage.TimerExpired:
            if (((Controllers.TimerExpired)data!).Id == TimerId && PathState != PathWaiting)
            {
                PlanPath();
                SendPathObjectives(false, false);
                StartTimer();
            }
            break;

        case ContentMessage.MissionStarted:
        {
            ControllerArguments arguments = (ControllerArguments)data!;
            if (arguments.Client == Owner!.OwnerClient && (arguments.Id == Owner.Id || NicknameId.IsNull(arguments.Id)))
            {
                PlanPath();
                SendPathObjectives(false, false);
                StartTimer();
            }
            break;
        }
        }
    }

    public void Save(TextWriter? file)
    {
        file!.WriteLine(Invariant($"nnpath = {(uint)PathIds}, {(uint)ArrivalIds}, {TargetPosition.X:F6}, {TargetPosition.Y:F6}, {TargetPosition.Z:F6}, {TargetName}, {TargetSystem}"));
    }

    public void LoadPath(IniFileReader ini, Mission? mission)
    {
        PathIds = ini.GetValueInt(0);
        ArrivalIds = ini.GetValueInt(1);
        float z = ini.GetValueFloat(4);
        float y = ini.GetValueFloat(3);
        float x = ini.GetValueFloat(2);
        TargetPosition = new Vector(x, y, z);
        if (!ini.IsValueEmpty(5))
        {
            TargetName = ini.GetValueString(5);
        }
        TargetSystem = (uint)ini.GetValueInt(6);
        PathState = PathLoaded;
        Active = true;
        Owner = mission;
    }

    public void PlanPath()
    {
        if (ContentPlayer.Find(Owner!.OwnerClient) == null)
        {
            return;
        }

        SystemInfo? system = Owner.OwnerPlayer!.GetSystem();
        if (system == null)
        {
            return;
        }

        uint target = 0;
        Vector position = default;

        if (system.GetId() == TargetSystem)
        {
            if (Owner.OwnerPlayer.Ship != null && TargetName.Length != 0)
            {
                if (NicknameId.IsNull(TargetId))
                {
                    TargetId = Owner.FindObjectId(TargetName);
                    if (!NicknameId.IsNull(TargetId))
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
            target = SystemPaths.GetNextJump(system.GetId(), TargetSystem, 1);
            if (NicknameId.IsNull(target))
            {
                target = SystemPaths.GetNextJump(system.GetId(), TargetSystem, 0);
            }
            SystemPaths.GetJumpPosition(system.GetId(), target, ref position);
        }

        ClearPath();
        RoutePlanning.PlanWaypoints(system, Owner.OwnerPlayer.GetPosition(), position, Legs, TargetRadius + TargetMargin);

        int ids = PathIds;
        if (Legs.Count <= 1 && system.GetId() == TargetSystem)
        {
            ids = ArrivalIds;
            if (!HasArrived)
            {
                HasArrived = true;
                PathState = PathArrived;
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
            MissionObjective objective = Objectives[index]!;
            if (!objective.UpdateText())
            {
                continue;
            }

            int state;
            if (PathState == PathNew || PathState == PathArrived)
            {
                state = shown == 0 ? NavPathState.NewPath : NavPathState.Next;
                PathState = PathSent;
            }
            else if (arrived)
            {
                state = shown == 0 ? NavPathState.Arrived : NavPathState.Next;
                PathState = PathSent;
            }
            else
            {
                state = shown == 0 ? NavPathState.Current : NavPathState.Next;
            }
            objective.Objective.State = (uint)state;

            objectives[shown].CopyFrom(objective.Objective);
            shown++;
        }

        Player.SetMissionObjectives(Owner!.OwnerClient, Owner.Id, objectives, (uint)count, Owner.MissionTitle,
            Owner.MissionType, Owner.MissionOffer);
    }

    public void Reset()
    {
        Active = false;
        ClearPath();
        TargetId = 0;
        TargetName = "";
        TargetRadius = 0.0f;
        PathIds = 1;
        ArrivalIds = 1;
        TargetPosition = new Vector(0.0f, 0.0f, 0.0f);
        TargetSystem = 0;
        PathState = 0;
        HasArrived = false;
        TimerId = 0;
        Owner = null;
    }

    internal const float Interval = 1.0f;

    internal const float TargetMargin = 200.0f;
}
