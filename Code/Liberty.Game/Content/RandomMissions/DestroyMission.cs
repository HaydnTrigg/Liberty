using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using Liberty.Game.Content.Encounters;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Players;
using static System.FormattableString;

namespace Liberty.Game.Content.RandomMissions;

public class DestroyMission : RandomMission
{
    public const string Name = "DestroyMission";

    public override bool FailOnShipLost()
    {
        return false;
    }

    public new CountedReference<DestroyMissionInfo> Info = new();

    [AllowNull]
    public SystemInfo System
    {
        get => field ?? throw new InvalidOperationException("The mission's system is not known.");
        set;
    }

    public VectorSet<uint> PendingMachines = new();

    public VectorSet<uint> StartingMachines = new();

    public VectorSet<uint> RunningMachines = new();

    public DestroyMission(uint id, Controllers.CreateParameters? parameters) : base(id, parameters)
    {
        Info = new CountedReference<DestroyMissionInfo>((DestroyMissionInfo?)parameters);
        System = SystemInfo.Get(Info.Required.System);

        MissionType = Info.Required.Encounters[0].Required.MissionType;
        Start();
    }

    protected override void Destruct()
    {
        foreach (uint machine in RunningMachines)
        {
            RemoveStateMachineById(machine);
        }
        RemoveDyingMachines();
        Info.Release();
        base.Destruct();
    }

    public override SystemId GetMissionSystem()
    {
        if (RunningMachines.Count == 0)
        {
            return System.GetId();
        }
        return FindEncounter(RunningMachines[0]).GetSystem();
    }

    public override ConnectionType GetJumpPref()
    {
        return Info.Required.JumpPreference;
    }

    private void SetState(State state) => SetState((int)state);

    public override bool HandleEvent(StateMachineEvent @event, int state) => HandleEvent(@event, (State)state);

    private bool HandleEvent(StateMachineEvent @event, State state)
    {
        switch (state)
        {
            case State.StateAny:
                break;

            case State.StateStart:
                if (StateMachineEvents.IsEnterEvent(@event))
                {
                    MissionTitle.Clear();
                    MissionOffer.Clear();
                    MissionTitle.BeginMadLib(FormattedStringIds.IdsMissionTitle + (uint)Info.Required.Encounters[0].Required.MissionType);
                    MissionOffer.CopyFrom(Info.Required.Text);

                    TimeoutStateMessage timeout = new();
                    SendDelayedMessageToSelf(timeout, StartDelay, SmMessageScope.CurrentState, 0);
                    return true;
                }
                if (StateMachineEvents.GetStateMessage<TimeoutStateMessage>(@event, GetState()) != null)
                {
                    SetState(State.StateMakeEncounters);
                    return true;
                }
                return false;

            case State.StateMakeEncounters:
                if (StateMachineEvents.IsEnterEvent(@event))
                {
                    StartEncounters();
                    StartNextEncounter();
                    return true;
                }
                return false;

            case State.StateRunning:
            {
                EncounterTimerMessage? failed = StateMachineEvents.GetStateMessage<EncounterTimerMessage>(@event, GetState());
                if (failed != null)
                {
                    uint machine = failed.GetSender();
                    RunningMachines.Remove(machine);
                    RemoveStateMachineById(machine);
                    FailureReason = failed.Value;
                    SetState(State.StateFailed);
                    return true;
                }
                EncounterDoneMessage? done = StateMachineEvents.GetStateMessage<EncounterDoneMessage>(@event, GetState());
                if (done != null)
                {
                    EndEncounter(done.GetSender());
                    if (RunningMachines.Count == 0 && StartingMachines.Count == 0)
                    {
                        if (PendingMachines.Count == 0)
                        {
                            SetState(State.StateSucceeded);
                        }
                        else
                        {
                            StartNextEncounter();
                        }
                    }
                    return true;
                }
                return false;
            }

            case State.StateSucceeded:
                if (StateMachineEvents.IsEnterEvent(@event))
                {
                    Succeed();
                    return true;
                }
                return false;

            case State.StateFailed:
                if (StateMachineEvents.IsEnterEvent(@event))
                {
                    MissionFailed(FailureReason);
                    return true;
                }
                return false;

            default:
                return false;
        }

        EncounterStartedMessage? started = StateMachineEvents.GetStateMessage<EncounterStartedMessage>(@event, GetState());
        if (started != null)
        {
            if (RunningMachines.Count == 0)
            {
                SetState(State.StateRunning);
            }
            StartingMachines.Remove(started.GetSender());
            RunningMachines.AddUnique(started.GetSender());
            return true;
        }

        ControllerMessage? controller = StateMachineEvents.GetControllerMessage<ControllerMessage>(@event);

        if (controller == null)

        {

            return false;

        }


        switch (controller)
        {
            case HeartbeatMessage:
                RefreshObjectives();
                break;

            case ObjectDestroyedMessage:
                if (RunningMachines.Count != 0)
                {
                    return true;
                }
                break;

            case GroupMemberRemovedMessage removed:
            {
                EncounterEventMessage message = new() { Client = removed.Client };
                foreach (uint machine in RunningMachines)
                {
                    SendImmediateMessage(message, machine);
                }
                break;
            }

            case WriteSaveMessage save:
            {
                if (GameApi.SinglePlayer() && save.Client == RequiredOwnerPlayer.GetClient() &&
                    (RunningMachines.Count == 0 || FindEncounter(RunningMachines[0]).IsRunning()))
                {
                    TextWriter file = save.File;
                    file.WriteLine("[RandomMission]");
                    file.WriteLine(Invariant($"type = {Name}"));
                    Info.Required.Save(file);
                }
                break;
            }

            default:
                break;
        }

        base.HandleEvent(@event, IStateMachine.AnyState);
        return true;
    }

    public void StartEncounters()
    {
        foreach (CountedReference<EncounterDescription> encounter in Info.Required.Encounters)
        {
            encounter.Required.Mission = this;
            EncounterGroup group = EncounterGroup.CreateEncounter(encounter.Required);

            AddStateMachine(group);
            PendingMachines.AddUnique(group.GetId());
        }
    }

    public void StartNextEncounter()
    {
        if (PendingMachines.Count == 0)
        {
            return;
        }

        uint machine = PendingMachines[0];
        StartingMachines.AddUnique(machine);
        PendingMachines.Remove(machine);

        EncounterStartMessage message = new();
        SendDelayedMessage(message, NextEncounterDelay, machine);
    }

    public void EndEncounter(uint id)
    {
        RunningMachines.Remove(id);
        RemoveStateMachineById(id);
    }

    public virtual StringId GetFailureText(MissionFailureReason reason)
    {
        switch (reason)
        {
            case MissionFailureReason.None:
                return (StringId)13085;
            case MissionFailureReason.Aborted:
                return (StringId)13086;
            case MissionFailureReason.PlayerDied:
                return (StringId)13087;
            case MissionFailureReason.GroupLivesExhausted:
                return (StringId)13088;
            case MissionFailureReason.CargoDestroyed:
                return (StringId)13089;
            case MissionFailureReason.EscapePodDestroyed:
                return (StringId)13090;
            case MissionFailureReason.DestroyTargetAbandoned:
                return (StringId)13096;
            case MissionFailureReason.TractorTargetAbandoned:
                return (StringId)13097;
            case MissionFailureReason.EscapePodAbandoned:
                return (StringId)13098;
            case MissionFailureReason.EscapePodDestroyedInTransit:
                return (StringId)13091;
            case MissionFailureReason.EscapePodAtWrongBase:
                return (StringId)13092;
            case MissionFailureReason.RanFromBattle:
            case MissionFailureReason.DockedDuringBattle:
                return (StringId)13093;
            case MissionFailureReason.GroupRanFromBattle:
                return (StringId)13094;
            case MissionFailureReason.LeftGame:
                return (StringId)13095;
            default:
                return FormattedStringIds.IdsSpace;
        }
    }

    public override void MissionFailed(MissionFailureReason reason)
    {
        FormattedText text = new();
        text.BeginMadLib(GetFailureText(reason));
        if (PlayerList.Count != 0)
        {
            Player.DisplayMissionMessage(PlayerList[0].GetClient(), text, MissionMessageType.Failure, true);
        }

        base.MissionFailed(reason);
    }

    public override void PlayerFailed(ClientId player, MissionFailureReason reason)
    {
        FormattedText text = new();
        text.BeginMadLib(GetFailureText(reason));
        Player.DisplayMissionMessage(player, text, MissionMessageType.Failure, false);

        base.PlayerFailed(player, reason);
    }

    public override void Succeed()
    {
        Reward = Info.Required.Reward;
        base.Succeed();
    }

    public override void EndMission()
    {
        foreach (uint machine in RunningMachines)
        {
            FindEncounter(machine).CleanUp();
        }

        base.EndMission();
    }

    public enum State
    {
        StateAny = IStateMachine.AnyState,

        StateStart,

        StateMakeEncounters,

        StateRunning,

        StateSucceeded,

        StateFailed,
    }

    internal const float StartDelay = 1.1f;

    internal const float NextEncounterDelay = 0.01f;

    internal static EncounterGroup FindEncounter(uint id)
    {
        return (EncounterGroup?)ContentModule.Current.RequiredMessageRouter.FindHandler(id)
            ?? throw new InvalidOperationException($"There is no encounter {id}.");
    }
}
