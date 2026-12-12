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

    public SystemInfo? System;

    public VectorSet<uint> PendingMachines = new();

    public VectorSet<uint> StartingMachines = new();

    public VectorSet<uint> RunningMachines = new();

    public DestroyMission(uint id, Controllers.CreateParameters? parameters) : base(id, parameters)
    {
        Info = new CountedReference<DestroyMissionInfo>((DestroyMissionInfo?)parameters);
        System = SystemInfo.Get(Info.Object!.System);

        MissionType = Info.Object.Encounters[0].Object!.MissionType;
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

    public override int GetMissionSystem()
    {
        if (RunningMachines.Count == 0)
        {
            return (int)System!.GetId();
        }
        return (int)FindEncounter(RunningMachines[0])!.GetSystem();
    }

    public override int GetJumpPref()
    {
        return Info.Object!.JumpPreference;
    }

    public override bool HandleEvent(StateMachineEvent? @event, int state)
    {
        switch (state)
        {
            case IStateMachine.AnyState:
                break;

            case (int)State.StateStart:
                if (StateMachineEvents.IsEnterEvent(@event))
                {
                    MissionTitle.Clear();
                    MissionOffer.Clear();
                    MissionTitle.BeginMadLib(IdsMissionTitle + Info.Object!.Encounters[0].Object!.MissionType);
                    MissionOffer.CopyFrom(Info.Object.Text);

                    StateMachineMessage timeout = new(IStateMachine.TimeoutMessage);
                    SendDelayedMessageToSelf(timeout, StartDelay, SmMessageScope.CurrentState, 0);
                    return true;
                }
                if (StateMachineEvents.GetStateMessage(@event, GetState(), IStateMachine.TimeoutMessage) != null)
                {
                    SetState((int)State.StateMakeEncounters);
                    return true;
                }
                return false;

            case (int)State.StateMakeEncounters:
                if (StateMachineEvents.IsEnterEvent(@event))
                {
                    StartEncounters();
                    StartNextEncounter();
                    return true;
                }
                return false;

            case (int)State.StateRunning:
            {
                StateMachineMessage? failed = StateMachineEvents.GetStateMessage(@event, GetState(), EncounterMessageId.EncounterTimer);
                if (failed != null)
                {
                    uint machine = failed.GetSender();
                    RunningMachines.Remove(machine);
                    RemoveStateMachineById(machine);
                    FailureReason = (int)((EncounterTimerMessage)failed).Value;
                    SetState((int)State.StateFailed);
                    return true;
                }
                StateMachineMessage? done = StateMachineEvents.GetStateMessage(@event, GetState(), EncounterMessageId.EncounterDone);
                if (done != null)
                {
                    EndEncounter(done.GetSender());
                    if (RunningMachines.Count == 0 && StartingMachines.Count == 0)
                    {
                        if (PendingMachines.Count == 0)
                        {
                            SetState((int)State.StateSucceeded);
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

            case (int)State.StateSucceeded:
                if (StateMachineEvents.IsEnterEvent(@event))
                {
                    Succeed();
                    return true;
                }
                return false;

            case (int)State.StateFailed:
                if (StateMachineEvents.IsEnterEvent(@event))
                {
                    MissionFailed(FailureReason);
                    return true;
                }
                return false;

            default:
                return false;
        }

        StateMachineMessage? started = StateMachineEvents.GetStateMessage(@event, GetState(), EncounterMessageId.EncounterStarted);
        if (started != null)
        {
            if (RunningMachines.Count == 0)
            {
                SetState((int)State.StateRunning);
            }
            StartingMachines.Remove(started.GetSender());
            RunningMachines.AddUnique(started.GetSender());
            return true;
        }

        if (@event!.GetEventType() != StateMachineEventType.User)
        {
            return false;
        }

        ControllerEvent controller = (ControllerEvent)@event;

        switch (controller.Event)
        {
            case (int)ControllerMessage.Heartbeat:
                RefreshObjectives();
                break;

            case (int)ControllerMessage.ObjectDestroyed:
                if (RunningMachines.Count != 0)
                {
                    return true;
                }
                break;

            case (int)ControllerMessage.GroupMemberRemoved:
            {
                EncounterEventMessage message = new((uint)controller.Data!);
                foreach (uint machine in RunningMachines)
                {
                    SendImmediateMessage(message, machine);
                }
                break;
            }

            case (int)ControllerMessage.WriteSave:
            {
                ContentSaveData save = (ContentSaveData)controller.Data!;
                if (GameApi.SinglePlayer() && save.Client == OwnerPlayer!.GetClient() &&
                    (RunningMachines.Count == 0 || FindEncounter(RunningMachines[0])!.IsRunning()))
                {
                    save.File!.WriteLine("[RandomMission]");
                    save.File!.WriteLine(Invariant($"type = {Name}"));
                    Info.Object!.Save(save.File);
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
        foreach (CountedReference<EncounterDescription> encounter in Info.Object!.Encounters)
        {
            EncounterGroup? group = null;

            encounter.Object!.Mission = this;
            EncounterGroup.CreateEncounter(encounter.Object, ref group);

            AddStateMachine(group);
            PendingMachines.AddUnique(group!.GetId());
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

        StateMachineMessage message = new(EncounterMessageId.EncounterStart);
        SendDelayedMessage(message, NextEncounterDelay, machine);
    }

    public void EndEncounter(uint id)
    {
        RunningMachines.Remove(id);
        RemoveStateMachineById(id);
    }

    public virtual uint GetFailureText(int reason)
    {
        switch (reason)
        {
            case 0:
                return 13085;
            case 1:
                return 13086;
            case 2:
                return 13087;
            case 3:
                return 13088;
            case 4:
                return 13089;
            case 5:
                return 13090;
            case 6:
                return 13096;
            case 7:
                return 13097;
            case 8:
                return 13098;
            case 9:
                return 13091;
            case 10:
                return 13092;
            case 11:
            case 13:
                return 13093;
            case 12:
                return 13094;
            case 14:
                return 13095;
            default:
                return 1;
        }
    }

    public override void MissionFailed(int reason)
    {
        FormattedText text = new();
        text.BeginMadLib(GetFailureText(reason));
        if (PlayerList.Count != 0)
        {
            Player.DisplayMissionMessage(PlayerList[0]!.GetClient(), text, MissionMessageType.Failure, true);
        }

        base.MissionFailed(reason);
    }

    public override void PlayerFailed(uint player, int reason)
    {
        FormattedText text = new();
        text.BeginMadLib(GetFailureText(reason));
        Player.DisplayMissionMessage(player, text, MissionMessageType.Failure, false);

        base.PlayerFailed(player, reason);
    }

    public override void Succeed()
    {
        Reward = Info.Object!.Reward;
        base.Succeed();
    }

    public override void EndMission()
    {
        foreach (uint machine in RunningMachines)
        {
            FindEncounter(machine)!.CleanUp();
        }

        base.EndMission();
    }

    public enum State
    {
        StateStart = 0,

        StateMakeEncounters = 1,

        StateRunning = 2,

        StateSucceeded = 3,

        StateFailed = 4,
    }

    internal const float StartDelay = 1.1f;

    internal const float NextEncounterDelay = 0.01f;

    internal const uint IdsMissionTitle = 13050;

    internal static EncounterGroup? FindEncounter(uint id)
    {
        return (EncounterGroup?)ContentModule.Current._messageRouter!.FindHandler(id);
    }
}
