using System;
using System.Collections.Generic;
using System.Linq;
using Liberty.Game.Content.Missions;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.Space;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Players;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.RandomMissions;

public abstract class RandomMission : Mission, IStateMachineGroup
{
    public HashSet<(string Player, ReputationGroupId Faction)> ReputationChanges = new();

    public CountedReference<RandomMissionInfo> Info = new();

    public List<ContentPlayer> PlayerList = new();

    public SortedDictionary<ClientId, ContentPlayer> PlayerMap = new();

    public int PlayersLeft;

    public VectorSet<string> PlayerNames = new();

    public float Elapsed;

    public MissionFailureReason FailureReason;

    public StateMachineGroupState StateMachineGroupState { get; } = new();

    public StateMachineState StateMachineState { get; } = new();

    public MessageHandlerState MessageHandlerState { get; }

    public virtual void Process(StateMachineEvent @event) => IStateMachineGroup.Process(this, @event);

    public virtual void HandleStateChange() => IStateMachine.HandleStateChange(this);

    public int GetState() => IStateMachine.GetState(this);

    public void Start() => IStateMachine.Start(this);

    public void SetState(int state) => IStateMachine.SetState(this, state);

    public virtual void SendImmediateMessage(StateMachineMessage message, uint receiver) =>
        IMessageHandler.SendImmediateMessage(this, message, receiver);

    public virtual void SendDelayedMessage(StateMachineMessage message, float delay, uint receiver) =>
        IMessageHandler.SendDelayedMessage(this, message, delay, receiver);

    public uint GetId() => IMessageHandler.GetId(this);

    public virtual void ReceiveMessage(StateMachineMessage? message) =>
        IStateMachineMessageHandler.ReceiveMessage(this, message);

    public void SendDelayedMessageToSelf(StateMachineMessage message, float delay, SmMessageScope scope, int state) =>
        IStateMachineMessageHandler.SendDelayedMessageToMe(this, message, delay, scope, state);

    public virtual void AddStateMachine(IStateMachineMessageHandler machine) =>
        IStateMachineGroup.AddStateMachine(this, machine);

    public virtual void RemoveStateMachine(IStateMachineMessageHandler? machine) =>
        IStateMachineGroup.RemoveStateMachine(this, machine);

    public virtual void RemoveStateMachineById(uint id) => IStateMachineGroup.RemoveStateMachine(this, id);

    public void RemoveDyingMachines() => IStateMachineGroup.RemoveDyingMachines(this);

    public RandomMission(uint id, Controllers.CreateParameters? parameters) : base(id)
    {
        MessageHandlerState = new(ContentModule.Current.RequiredMessageRouter);
        IStateMachineGroup.Construct(this);
        Info = new CountedReference<RandomMissionInfo>((RandomMissionInfo?)parameters);
        PlayersLeft = 0;
        Elapsed = 0.0f;
        FailureReason = MissionFailureReason.None;

        RandomMissionInfo description = Info.Required;

        MissionOffer.CopyFrom(description.Text);
        HeartbeatSeconds = 1.0f;
        Controllers.SetHeartbeatInterval(this.Id, HeartbeatSeconds);
        SetClient(description.Player);

        foreach (ContentPlayer? player in PlayerList)
        {
            RequirePlayer(player.Client).SendTemporaryObjective();
        }

        Player.DisplayMissionMessage(description.Player, new FormattedText(), MissionMessageType.Start, true);
        Player.DisplayMissionMessage(description.Player, MissionOffer, MissionMessageType.History, true);
    }

    protected override void Destruct()
    {
        Info.Release();
        IStateMachineGroup.Destruct(this);
        base.Destruct();
    }

    public override MissionPlayer? GetPlayer(ClientId id)
    {
        MissionPlayer? player = base.GetPlayer(id);
        if (player != null && player.IsResending())
        {
            player.SetResending(false);
        }
        return player;
    }

    public MissionPlayer RequirePlayer(ClientId id) =>
        GetPlayer(id) ?? throw new InvalidOperationException($"The mission has no player of client {id}.");

    public override void OnMessage(ControllerMessage message)
    {
        ControllerEvent @event = new(message);
        Process(@event);
    }

    public virtual List<ContentPlayer> GetPlayers()
    {
        return PlayerList;
    }

    public virtual SortedDictionary<ClientId, ContentPlayer> GetPlayerMap()
    {
        return PlayerMap;
    }

    public virtual void RefreshObjectives()
    {
        foreach (ContentPlayer? player in PlayerList)
        {
            RefreshPlayerObjectives(player.Client);
        }
    }

    public virtual void RefreshPlayerObjectives(ClientId client)
    {
        MissionPlayer? player = GetPlayer(client);
        if (player == null)
        {
            return;
        }

        bool routeChanged = false;
        bool positionChanged = false;
        bool playersLeftChanged = false;

        UpdateRouteObjectives(player, ref routeChanged);
        UpdatePositionObjective(player, ref positionChanged);
        if (!GameApi.SinglePlayer())
        {
            UpdatePlayersLeftObjective(player, ref playersLeftChanged);
        }

        if (positionChanged || routeChanged || playersLeftChanged)
        {
            player.SendObjectives();
        }
    }

    public virtual void UpdatePlayersLeftObjective(MissionPlayer player, ref bool changed)
    {
        if (PlayerNames.Count == 1)
        {
            return;
        }

        bool found = false;
        foreach (MissionObjective objective in player.Objectives)
        {
            if (objective.GetObjectiveType() == MissionObjectiveType.Number)
            {
                NumberObjective number = (NumberObjective)objective;
                if (PlayersLeft > 0 && number.Number != (uint)(PlayersLeft - 1))
                {
                    number.Number = (uint)(PlayersLeft - 1);
                    number.Objective.State = number.Objective.State with { Queued = true, QueueAgain = true };
                    number.UpdateText();
                    changed = true;
                }
                found = true;
                break;
            }
        }

        if (!found)
        {
            NumberObjective objective = new(this);
            player.Objectives.Add(objective);
            objective.Objective.State = StatePlayersLeft;
            objective.Hidden = false;
            objective.TextId = IdsPlayersLeft;
            objective.Number = (uint)(PlayersLeft - 1);
            objective.UpdateText();
            changed = true;
        }
    }

    public virtual void UpdatePositionObjective(MissionPlayer player, ref bool changed)
    {
        changed = false;

        MissionObjective? front = player.Objectives.Front();

        if (player.RequiredRecord.Ship == null)
        {
            if (front == null || front.TextId != IdsGoToPosition)
            {
                ContentPlayer? record = ContentPlayer.Find(player.Id);
                if (record == null)
                {
                    return;
                }

                Vector position = record.GetPosition();
                if (!IsKnownPosition(position))
                {
                    return;
                }

                NavMarkerObjective marker = new(this);
                marker.Hidden = false;
                marker.TextId = IdsGoToPosition;
                marker.Objective.State = StateGoToPosition;
                marker.Marker.System = record.GetSystemId();
                marker.Marker.IdsName = StringId.None;
                marker.Marker.Position = position;
                player.Objectives.Insert(0, marker);
                changed = true;
            }
        }
        else if (front != null && front.TextId == IdsGoToPosition)
        {
            player.Objectives.DeleteFront();
            changed = true;
        }
    }

    public virtual void UpdateRouteObjectives(MissionPlayer player, ref bool changed)
    {
        SystemId target = GetMissionSystem();
        if (target == SystemId.None)
        {
            changed = false;
            return;
        }

        ContentPlayer? record = ContentPlayer.Find(player.Id);
        if (record == null)
        {
            return;
        }

        Vector position = record.GetPosition();
        if (!IsKnownPosition(position))
        {
            return;
        }

        SystemInfo? system = record.GetSystem();
        if (system == null || system.GetId() == target)
        {
            changed = false;
            return;
        }

        OwnedObjectiveList objectives = player.Objectives;

        if (record.HasShip() && record.RequiredShip.InTradeLane())
        {
            if (!player.InTradeLane)
            {
                player.InTradeLane = true;
                if (objectives.Count > 0)
                {
                    MissionObjective first = objectives[0];
                    if (first.GetObjectiveType() == MissionObjectiveType.Object &&
                        (record.GetPosition() - ((ObjectObjective)first).Marker.Position).MagnitudeSquared() < WaypointReachedSquared)
                    {
                        objectives.DeleteFront();
                        changed = true;
                    }
                }
            }
        }
        else
        {
            player.InTradeLane = false;

            ObjectId jump = SystemPaths.GetNextJump(system.GetId(), target, GetJumpPref());
            Vector destination = default;
            SystemPaths.GetJumpPosition(system.GetId(), jump, ref destination);

            List<GuideWaypoint> route = new();
            RoutePlanning.PlanWaypoints(system, position, destination, route, 0.0f);
            changed = SetRouteObjectives(system, route, objectives, IdsRouteFirst + (uint)GameRandom.Index(IdsRouteFirstCount),
                FormattedStringIds.IdsSpace, IdsRoutePoint, jump, StateRouteFirst, StateRouteLane, StateRoutePoint, false);
        }
    }

    public virtual int DecrementPlayersLeft()
    {
        return --PlayersLeft;
    }

    public void AddPlayer(ClientId client)
    {
        ContentPlayer player = ContentPlayer.Require(client);

        if (OwnerClient == client)
        {
            OwnerPlayer = player;
        }

        player.SetMission(Id, player.Client, false, StringId.None);
        PlayerMap[client] = player;

        PlayerList.Clear();
        foreach (KeyValuePair<ClientId, ContentPlayer> entry in PlayerMap)
        {
            PlayerList.Add(ContentPlayer.Require(entry.Key));
        }

        MissionPlayer? record = FindPlayer(client);
        if (record != null)
        {
            record.Record = player;
            RemovePlayer(record);
        }
    }

    public void UpdateLocation(ClientId client, SystemId system)
    {
        if (!PlayerMap.TryGetValue(client, out ContentPlayer? player))
        {
            return;
        }

        if (system == Info.Required.System)
        {
            if (player.HasShip())
            {
                player.ClampAttitudes = true;
                player.NoTradeLaneAttacks = true;
            }
            return;
        }

        SystemId baseSystem = SystemId.None;
        GameApi.GetSystem(ref baseSystem, Info.Required.OfferBase);
        if (player.HasShip())
        {
            if (system == baseSystem)
            {
                player.ClampAttitudes = true;
            }
            else
            {
                player.ClearRestrictions();
            }
        }
    }

    public void PlayerLeaves(ClientId client, MissionFailureReason reason)
    {
        if (PlayerMap.ContainsKey(client))
        {
            PlayerFailed(client, reason);
        }
    }

    public virtual bool HandleEvent(StateMachineEvent @event, int state)
    {
        if (PlayerList.Count == 0 || state != IStateMachine.AnyState)
        {
            return false;
        }

        ControllerMessage? message = StateMachineEvents.GetControllerMessage<ControllerMessage>(@event);
        if (message == null)
        {
            return false;
        }

        switch (message)
        {
            case SystemEnterMessage enter:
            {
                if (Elapsed <= Info.Required.TimeLimit)
                {
                    UpdateLocation(enter.Client, enter.System);
                }
                return true;
            }

            case PlayerLaunchedMessage launched:
            {
                ClientId client = launched.Client;

                if (PlayerMap.ContainsKey(client))
                {
                    RequirePlayer(client).ClearObjectives();
                    RefreshPlayerObjectives(client);
                }

                if (Elapsed <= Info.Required.TimeLimit)
                {
                    UpdateLocation(client, launched.System);
                }
                return true;
            }

            case HeartbeatMessage heartbeat:
                if ((!GameApi.SinglePlayer() || RequiredOwnerPlayer.Ship != null) && Elapsed != -1.0f)
                {
                    if (Elapsed >= Info.Required.TimeLimit)
                    {
                        Elapsed = -1.0f;
                        foreach (ContentPlayer? player in PlayerList)
                        {
                            player.ClampAttitudes = false;
                        }
                    }
                    else
                    {
                        Elapsed += heartbeat.Seconds;
                    }
                }
                base.OnMessage(message);
                break;

            case AbortMissionMessage abort:
                GroupLeft(abort.Client);
                break;

            case ObjectDestroyedMessage destroyed:
            {
                if (PlayerMap.ContainsKey(destroyed.OwnerPlayer) && DecrementPlayersLeft() <= 0)
                {
                    MissionFailed(GameApi.SinglePlayer() ? MissionFailureReason.PlayerDied : MissionFailureReason.GroupLivesExhausted);
                }
                break;
            }

            case NewLeaderMessage:
                break;

            case CharacterLoadedMessage loaded:
            {
                ClientId client = loaded.Client;
                if (PlayerMap.ContainsKey(client))
                {
                    AddPlayer(client);
                }
                break;
            }

            case GroupMemberAddedMessage joined:
                Join(joined.Client);
                break;

            case LogoutMessage logout:
                PlayerLeaves(logout.Client, MissionFailureReason.LeftGame);
                base.OnMessage(message);
                break;

            case GroupMemberRemovedMessage removed:
                PlayerLeaves(removed.Client, MissionFailureReason.Aborted);
                base.OnMessage(message);
                break;

            default:
                base.OnMessage(message);
                break;
        }

        return true;
    }

    public override void SetClient(ClientId client)
    {
        PlayerMap.Clear();
        PlayerList.Clear();
        base.SetClient(client);

        if (client == ClientId.None)
        {
            OwnerClient = ClientId.None;
            OwnerPlayer = null;
            return;
        }

        foreach (ClientId member in RequiredOwnerPlayer.GetGroupMemberClients())
        {
            ContentPlayer player = ContentPlayer.Require(member);
            PlayerMap.TryAdd(member, player);
            PlayerList.Add(player);

            string name = player.GetName();
            if (!PlayerNames.Contains(name))
            {
                if ((uint)PlayerNames.Count < MaxCountedPlayers)
                {
                    ++PlayersLeft;
                }
                PlayerNames.AddUnique(name);
            }
        }
    }

    public void GroupLeft(ClientId client)
    {
        if (!PlayerMap.TryGetValue(client, out ContentPlayer? player))
        {
            return;
        }

        if (player.GetGroupMemberClients().Count > 1)
        {
            Player.RemoveFromGroup(client);
        }
        else
        {
            MissionFailed(MissionFailureReason.Aborted);
        }
    }

    public virtual void MissionFailed(MissionFailureReason result)
    {
        ClientAudio.MusicSet music = EndMusic("music_failure");

        foreach (ContentPlayer? player in PlayerList)
        {
            player.ClearRestrictions();
            if (player.Ship != null)
            {
                ClientAudio.SetMusic(player.Client, music);
            }
        }

        float amount = Empathy.GetForEvent(Info.Required.OfferGroup, result == MissionFailureReason.Aborted ? EmpathyEvent.Abortion : EmpathyEvent.Failure);
        ChangeAllPlayersReputationOnce(Info.Required.OfferGroup, amount, result != MissionFailureReason.Aborted);

        ClearObjectives();
        EndMission();

        ContentPlayer? owner = ContentPlayer.Find(OwnerClient);
        if (owner != null && owner.GetMission() == Id)
        {
            owner.EndMission(VisitedMissionState.Failed, true);
        }
    }

    public virtual void PlayerFailed(ClientId client, MissionFailureReason reason)
    {
        float amount = Empathy.GetForEvent(Info.Required.OfferGroup, reason == MissionFailureReason.Aborted ? EmpathyEvent.Abortion : EmpathyEvent.Failure);
        ChangePlayerReputationOnce(client, Info.Required.OfferGroup, amount, false, true);
        RemovePlayerId(client);

        PlayerMap.Remove(client);
        PlayerList.Clear();
        foreach (KeyValuePair<ClientId, ContentPlayer> entry in PlayerMap)
        {
            PlayerList.Add(entry.Value);
        }

        base.SetClient(PlayerMap.Count == 0 ? ClientId.None : PlayerMap.Keys.First());

        ContentPlayer? player = ContentPlayer.Find(client);
        if (player == null)
        {
            return;
        }
        player.ClearRestrictions();

        switch (reason)
        {
            case MissionFailureReason.Aborted:
                player.EndMission(VisitedMissionState.Aborted, false);
                break;

            case MissionFailureReason.LeftGame:
                break;

            default:
                player.EndMission(VisitedMissionState.Failed, false);
                break;
        }
    }

    public override void Succeed()
    {
        ClientAudio.MusicSet music = EndMusic("music_victory");

        foreach (ContentPlayer? player in PlayerList)
        {
            player.AddRmCompleted(MissionType);
            if (player.Ship != null)
            {
                ClientAudio.SetMusic(player.Client, music);
            }
        }

        ChangeAllPlayersReputation(Info.Required.OfferGroup, Empathy.GetForEvent(Info.Required.OfferGroup, EmpathyEvent.Success));
        base.Succeed();
    }

    public void Join(ClientId client)
    {
        if (PlayerMap.ContainsKey(client) || PlayerList.Count == 0 || !PlayerList[0].IsGroupMember(client))
        {
            return;
        }

        ContentPlayer player = ContentPlayer.Require(client);
        PlayerMap.Add(client, player);
        PlayerList.Add(player);

        string name = player.GetName();
        if (!PlayerNames.Contains(name))
        {
            if ((uint)PlayerNames.Count < MaxCountedPlayers)
            {
                ++PlayersLeft;
            }
            PlayerNames.AddUnique(name);
        }

        player.SetMission(Id, ClientId.None, false, StringId.None);

        RequirePlayer(player.GetClient()).SendTemporaryObjective();
        Player.DisplayMissionMessage(player.GetClient(), new FormattedText(), MissionMessageType.Start, false);
        Player.DisplayMissionMessage(player.GetClient(), MissionOffer, MissionMessageType.History, false);
    }

    public virtual void ChangePlayerReputationOnce(ClientId client, ReputationGroupId faction, float amount, bool always, bool empathy)
    {
        if (!always && HasReputationChange(client, faction))
        {
            return;
        }

        ReputationChanges.Add((GetPlayerName(client), faction));

        int reputation = 0;
        Player.GetReputation(client, ref reputation);
        Empathy.ApplyBribe(reputation, amount, faction, empathy);
    }

    public virtual void ChangePlayerReputation(ClientId client, ReputationGroupId faction, float amount)
    {
        int reputation = 0;
        Player.GetReputation(client, ref reputation);
        Empathy.ApplyBribe(reputation, amount, faction, true);
    }

    public virtual void ChangeAllPlayersReputationOnce(ReputationGroupId faction, float amount, bool empathy)
    {
        foreach (KeyValuePair<ClientId, ContentPlayer> entry in PlayerMap)
        {
            ChangePlayerReputationOnce(entry.Key, faction, amount, false, empathy);
        }
    }

    public virtual void ChangeAllPlayersReputation(ReputationGroupId faction, float amount)
    {
        foreach (KeyValuePair<ClientId, ContentPlayer> entry in PlayerMap)
        {
            ChangePlayerReputation(entry.Key, faction, amount);
        }
    }

    public bool HasReputationChange(ClientId client, ReputationGroupId faction)
    {
        return ReputationChanges.Contains((GetPlayerName(client), faction));
    }

    internal const float MusicCrossfade = 0.25f;

    internal const uint MaxCountedPlayers = 8;

    internal const StringId IdsPlayersLeft = (StringId)13082;

    internal const StringId IdsGoToPosition = (StringId)13081;

    internal const StringId IdsRouteFirst = (StringId)13070;

    internal const int IdsRouteFirstCount = 5;

    internal const StringId IdsRoutePoint = (StringId)13080;

    internal static readonly ObjectiveState StatePlayersLeft = new() { Kind = ObjectiveKind.Listed, Queued = true, QueueAgain = true };

    internal static readonly ObjectiveState StateGoToPosition = new() { Queued = true };

    internal static readonly ObjectiveState StateRouteFirst = new() { Kind = ObjectiveKind.Step, Queued = true, QueueAgain = true };

    internal static readonly ObjectiveState StateRouteLane = new() { Kind = ObjectiveKind.Hidden };

    internal static readonly ObjectiveState StateRoutePoint = new() { Kind = ObjectiveKind.Step, Queued = true };

    internal const float WaypointReachedSquared = 1000000.0f;

    internal static bool IsKnownPosition(in Vector position)
    {
        return !position.Equal(new Vector(0.0f, 0.0f, 0.0f), 1.0f);
    }

    internal static string GetPlayerName(ClientId client)
    {
        string name = "";
        Player.GetName(client, ref name);
        return name;
    }

    internal static ClientAudio.MusicSet EndMusic(string? music)
    {
        ClientAudio.MusicSet musicSet = new();
        musicSet.OverrideMusic = GameApi.GetNicknameId(music);
        musicSet.CrossFadeDuration = MusicCrossfade;
        musicSet.PlayOnce = true;
        return musicSet;
    }
}
