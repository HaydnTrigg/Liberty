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
    public HashSet<(string Player, int Faction)> ReputationChanges = new();

    public CountedReference<RandomMissionInfo> Info = new();

    public List<ContentPlayer?> PlayerList = new();

    public SortedDictionary<uint, ContentPlayer?> PlayerMap = new();

    public int PlayersLeft;

    public VectorSet<string> PlayerNames = new();

    public float Elapsed;

    public int FailureReason;

    public StateMachineGroupState StateMachineGroupState { get; } = new();

    public StateMachineState StateMachineState { get; } = new();

    public MessageHandlerState MessageHandlerState { get; } = new();

    public virtual void Process(StateMachineEvent? @event) => IStateMachineGroup.Process(this, @event);

    public virtual void HandleStateChange() => IStateMachine.HandleStateChange(this);

    public int GetState() => IStateMachine.GetState(this);

    public void Start() => IStateMachine.Start(this);

    public void SetState(int state) => IStateMachine.SetState(this, state);

    public virtual void SendImmediateMessage(StateMachineMessage? message, uint receiver) =>
        IMessageHandler.SendImmediateMessage(this, message, receiver);

    public virtual void SendDelayedMessage(StateMachineMessage? message, float delay, uint receiver) =>
        IMessageHandler.SendDelayedMessage(this, message, delay, receiver);

    public uint GetId() => IMessageHandler.GetId(this);

    public virtual void ReceiveMessage(StateMachineMessage? message) =>
        IStateMachineMessageHandler.ReceiveMessage(this, message);

    public void SendDelayedMessageToSelf(StateMachineMessage? message, float delay, SmMessageScope scope, int state) =>
        IStateMachineMessageHandler.SendDelayedMessageToMe(this, message, delay, scope, state);

    public virtual void AddStateMachine(IStateMachineMessageHandler? machine) =>
        IStateMachineGroup.AddStateMachine(this, machine);

    public virtual void RemoveStateMachine(IStateMachineMessageHandler? machine) =>
        IStateMachineGroup.RemoveStateMachine(this, machine);

    public virtual void RemoveStateMachineById(uint id) => IStateMachineGroup.RemoveStateMachine(this, id);

    public void RemoveDyingMachines() => IStateMachineGroup.RemoveDyingMachines(this);

    public RandomMission(uint id, Controllers.CreateParameters? parameters) : base(id)
    {
        IStateMachineGroup.Construct(this, ContentModule.Current._messageRouter);
        Info = new CountedReference<RandomMissionInfo>((RandomMissionInfo?)parameters);
        PlayersLeft = 0;
        Elapsed = 0.0f;
        FailureReason = 0;

        RandomMissionInfo? description = (RandomMissionInfo?)parameters;

        MissionOffer.CopyFrom(Info.Object!.Text);
        HeartbeatSeconds = 1.0f;
        Controllers.SetHeartbeatInterval(this.Id, HeartbeatSeconds);
        SetClient(description!.Player);

        foreach (ContentPlayer? player in PlayerList)
        {
            GetPlayer(player!.Client)!.SendTemporaryObjective();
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

    public override MissionPlayer? GetPlayer(uint id)
    {
        MissionPlayer? player = base.GetPlayer(id);
        if (player != null && player.IsResending())
        {
            player.SetResending(false);
        }
        return player;
    }

    public override void OnMessage(int message, object? data)
    {
        ControllerEvent @event = new(message, data);
        Process(@event);
    }

    public virtual List<ContentPlayer?> GetPlayers()
    {
        return PlayerList;
    }

    public virtual SortedDictionary<uint, ContentPlayer?> GetPlayerMap()
    {
        return PlayerMap;
    }

    public virtual void RefreshObjectives()
    {
        foreach (ContentPlayer? player in PlayerList)
        {
            RefreshPlayerObjectives(player!.Client);
        }
    }

    public virtual void RefreshPlayerObjectives(uint client)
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

    public virtual void UpdatePlayersLeftObjective(MissionPlayer? player, ref bool changed)
    {
        if (PlayerNames.Count == 1)
        {
            return;
        }

        bool found = false;
        foreach (MissionObjective? objective in player!.Objectives)
        {
            if (objective!.GetObjectiveType() == 8)
            {
                NumberObjective number = (NumberObjective)objective;
                if (PlayersLeft > 0 && number.Number != (uint)(PlayersLeft - 1))
                {
                    number.Number = (uint)(PlayersLeft - 1);
                    number.Objective.Changes |= StateChanged;
                    number.UpdateText();
                    changed = true;
                }
                found = true;
                break;
            }
        }

        if (!found)
        {
            NumberObjective objective = (NumberObjective)player.Objectives.Create(8, this)!;
            objective.Objective.State = StatePlayersLeft;
            objective.Hidden = false;
            objective.TextId = IdsPlayersLeft;
            objective.Number = (uint)(PlayersLeft - 1);
            objective.UpdateText();
            changed = true;
        }
    }

    public virtual void UpdatePositionObjective(MissionPlayer? player, ref bool changed)
    {
        changed = false;

        MissionObjective? front = player!.Objectives.Front();

        if (player.Record!.Ship == null)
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

                MissionObjective? objective = null;
                MissionObjective.Create(2, this, ref objective);

                NavMarkerObjective marker = (NavMarkerObjective)objective!;
                marker.Hidden = false;
                marker.TextId = IdsGoToPosition;
                marker.Objective.State = StateGoToPosition;
                marker.Marker.System = record.GetSystemId();
                marker.Marker.IdsName = 0;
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

    public virtual void UpdateRouteObjectives(MissionPlayer? player, ref bool changed)
    {
        uint target = (uint)GetMissionSystem();
        if (target == 0)
        {
            changed = false;
            return;
        }

        ContentPlayer? record = ContentPlayer.Find(player!.Id);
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

        if (record.HasShip() && record.Ship!.InTradeLane())
        {
            if (!player.InTradeLane)
            {
                player.InTradeLane = true;
                if (objectives.Count > 0)
                {
                    MissionObjective? first = objectives.Front();
                    if (first!.GetObjectiveType() == 5 &&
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

            uint jump = SystemPaths.GetNextJump(system.GetId(), target, GetJumpPref());
            Vector destination = default;
            SystemPaths.GetJumpPosition(system.GetId(), jump, ref destination);

            List<GuideWaypoint> route = new();
            RoutePlanning.PlanWaypoints(system, position, destination, route, 0.0f);
            changed = SetRouteObjectives(system, route, objectives, GameRandom.Index(IdsRouteFirstCount) + IdsRouteFirst,
                IdsRouteLane, IdsRoutePoint, jump, StateRouteFirst, StateRouteLane, StateRoutePoint, false);
        }
    }

    public virtual int DecrementPlayersLeft()
    {
        return --PlayersLeft;
    }

    public void AddPlayer(uint client)
    {
        ContentPlayer? player = ContentPlayer.Find(client);

        if (OwnerClient == client)
        {
            OwnerPlayer = player;
        }

        player!.SetMission(Id, player.Client, false, 0);
        PlayerMap[client] = player;

        PlayerList.Clear();
        foreach (KeyValuePair<uint, ContentPlayer?> entry in PlayerMap)
        {
            PlayerList.Add(ContentPlayer.Find(entry.Key));
        }

        MissionPlayer? record = FindPlayer(client);
        if (record != null)
        {
            record.Record = player;
            RemovePlayer(record);
        }
    }

    public void UpdateLocation(uint client, uint system)
    {
        bool found = PlayerMap.TryGetValue(client, out ContentPlayer? player);
        if (!found)
        {
            return;
        }

        if (system == Info.Object!.System)
        {
            if (player!.HasShip())
            {
                player.SetFlags(player.GetFlags() | PlayerFlags.ClampAttitudes | PlayerFlags.NoTradeLaneAttacks);
            }
            return;
        }

        uint baseSystem = 0;
        GameApi.GetSystem(ref baseSystem, Info.Object.OfferBase);
        if (player!.HasShip())
        {
            if (system == baseSystem)
            {
                player.SetFlags(player.GetFlags() | PlayerFlags.ClampAttitudes);
            }
            else
            {
                player.SetFlags(player.GetFlags() & ~(PlayerFlags.ClampAttitudes | PlayerFlags.NoTradeLaneAttacks));
            }
        }
    }

    public void PlayerLeaves(uint client, int reason)
    {
        if (PlayerMap.ContainsKey(client))
        {
            PlayerFailed(client, reason);
        }
    }

    public virtual bool HandleEvent(StateMachineEvent? @event, int state)
    {
        if (PlayerList.Count == 0 || state >= 0 || @event!.GetEventType() != StateMachineEventType.User)
        {
            return false;
        }

        ControllerEvent controller = (ControllerEvent)@event;
        object? data = controller.Data;

        switch (controller.Event)
        {
            case (int)ControllerMessage.SystemEnter:
            {
                SystemEnterMessage enter = (SystemEnterMessage)data!;
                if (Elapsed <= Info.Object!.TimeLimit)
                {
                    UpdateLocation(enter.Client, enter.System);
                }
                return true;
            }

            case (int)ControllerMessage.PlayerLaunched:
            {
                PlayerLaunchedMessage launched = (PlayerLaunchedMessage)data!;
                uint client = launched.Client;

                if (PlayerMap.ContainsKey(client))
                {
                    GetPlayer(client)!.ClearObjectives();
                    RefreshPlayerObjectives(client);
                }

                if (Elapsed <= Info.Object!.TimeLimit)
                {
                    UpdateLocation(client, launched.System);
                }
                return true;
            }

            case (int)ControllerMessage.Heartbeat:
                if ((!GameApi.SinglePlayer() || OwnerPlayer!.Ship != null) && Elapsed != -1.0f)
                {
                    if (Elapsed >= Info.Object!.TimeLimit)
                    {
                        Elapsed = -1.0f;
                        foreach (ContentPlayer? player in PlayerList)
                        {
                            player!.SetFlags(player.GetFlags() & ~PlayerFlags.ClampAttitudes);
                        }
                    }
                    else
                    {
                        Elapsed += (float)data!;
                    }
                }
                base.OnMessage(controller.Event, data);
                break;

            case (int)ControllerMessage.AbortMission:
                GroupLeft((uint)data!);
                break;

            case (int)ControllerMessage.ObjectDestroyed:
            {
                ObjectDestroyedMessage destroyed = (ObjectDestroyedMessage)data!;
                if (PlayerMap.ContainsKey(destroyed.OwnerPlayer) && DecrementPlayersLeft() <= 0)
                {
                    MissionFailed(GameApi.SinglePlayer() ? ResultShipDestroyedSinglePlayer : ResultShipDestroyedMultiplayer);
                }
                break;
            }

            case ContentMessage.NewLeader:
                break;

            case (int)ControllerMessage.CharacterLoaded:
            {
                uint client = ((ContentLoadData)data!).Client;
                if (PlayerMap.ContainsKey(client))
                {
                    AddPlayer(client);
                }
                break;
            }

            case (int)ControllerMessage.GroupMemberAdded:
                Join((uint)data!);
                break;

            case (int)ControllerMessage.Logout:
                PlayerLeaves((uint)data!, ResultLeftGame);
                base.OnMessage(controller.Event, data);
                break;

            case (int)ControllerMessage.GroupMemberRemoved:
                PlayerLeaves((uint)data!, ResultAborted);
                base.OnMessage(controller.Event, data);
                break;

            default:
                base.OnMessage(controller.Event, data);
                break;
        }

        return true;
    }

    public override void SetClient(uint client)
    {
        PlayerMap.Clear();
        PlayerList.Clear();
        base.SetClient(client);

        if (client == 0)
        {
            OwnerClient = 0;
            OwnerPlayer = null;
            return;
        }

        foreach (uint member in OwnerPlayer!.GetGroupMemberClients())
        {
            ContentPlayer? player = ContentPlayer.Find(member);
            PlayerMap.TryAdd(member, player);
            PlayerList.Add(player);

            string name = player!.GetName();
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

    public void GroupLeft(uint client)
    {
        bool found = PlayerMap.TryGetValue(client, out ContentPlayer? player);
        if (!found)
        {
            return;
        }

        if (player!.GetGroupMemberClients().Count > 1)
        {
            Player.RemoveFromGroup(client);
        }
        else
        {
            MissionFailed(ResultAborted);
        }
    }

    public virtual void MissionFailed(int result)
    {
        ClientAudio.MusicSet music = EndMusic("music_failure");

        foreach (ContentPlayer? player in PlayerList)
        {
            player!.SetFlags(PlayerFlags.None);
            if (player.Ship != null)
            {
                ClientAudio.SetMusic(player.Client, music);
            }
        }

        float amount = Empathy.GetForEvent(Info.Object!.OfferGroup, result == ResultAborted ? EmpathyEvent.Abortion : EmpathyEvent.Failure);
        ChangeAllPlayersReputationOnce(Info.Object.OfferGroup, amount, result != ResultAborted);

        ClearObjectives();
        EndMission();

        ContentPlayer? owner = ContentPlayer.Find(OwnerClient);
        if (owner != null && owner.GetMission() == Id)
        {
            owner.EndMission(VisitedNpc.MissionFailed, true);
        }
    }

    public virtual void PlayerFailed(uint client, int reason)
    {
        float amount = Empathy.GetForEvent(Info.Object!.OfferGroup, reason == ResultAborted ? EmpathyEvent.Abortion : EmpathyEvent.Failure);
        ChangePlayerReputationOnce(client, Info.Object.OfferGroup, amount, false, true);
        RemovePlayerId(client);

        PlayerMap.Remove(client);
        PlayerList.Clear();
        foreach (KeyValuePair<uint, ContentPlayer?> entry in PlayerMap)
        {
            PlayerList.Add(entry.Value);
        }

        base.SetClient(PlayerMap.Count == 0 ? 0 : PlayerMap.Keys.First());

        ContentPlayer? player = ContentPlayer.Find(client);
        if (player == null)
        {
            return;
        }
        player.SetFlags(PlayerFlags.None);

        switch (reason)
        {
            case ResultAborted:
                player.EndMission(VisitedNpc.MissionAborted, false);
                break;

            case ResultLeftGame:
                break;

            default:
                player.EndMission(VisitedNpc.MissionFailed, false);
                break;
        }
    }

    public override void Succeed()
    {
        ClientAudio.MusicSet music = EndMusic("music_victory");

        foreach (ContentPlayer? player in PlayerList)
        {
            player!.AddRmCompleted(MissionType);
            if (player.Ship != null)
            {
                ClientAudio.SetMusic(player.Client, music);
            }
        }

        ChangeAllPlayersReputation(Info.Object!.OfferGroup, Empathy.GetForEvent(Info.Object.OfferGroup, EmpathyEvent.Success));
        base.Succeed();
    }

    public void Join(uint client)
    {
        if (PlayerMap.ContainsKey(client) || PlayerList.Count == 0 || !PlayerList[0]!.IsGroupMember(client))
        {
            return;
        }

        ContentPlayer? player = ContentPlayer.Find(client);
        PlayerMap.Add(client, player);
        PlayerList.Add(player);

        string name = player!.GetName();
        if (!PlayerNames.Contains(name))
        {
            if ((uint)PlayerNames.Count < MaxCountedPlayers)
            {
                ++PlayersLeft;
            }
            PlayerNames.AddUnique(name);
        }

        player.SetMission(Id, 0, false, 0);

        GetPlayer(player.GetClient())!.SendTemporaryObjective();
        Player.DisplayMissionMessage(player.GetClient(), new FormattedText(), MissionMessageType.Start, false);
        Player.DisplayMissionMessage(player.GetClient(), MissionOffer, MissionMessageType.History, false);
    }

    public virtual void ChangePlayerReputationOnce(uint client, uint faction, float amount, bool always, bool empathy)
    {
        if (!always && HasReputationChange(client, faction))
        {
            return;
        }

        ReputationChanges.Add((GetPlayerName(client), (int)faction));

        int reputation = 0;
        Player.GetReputation(client, ref reputation);
        Empathy.ApplyBribe(reputation, amount, faction, empathy);
    }

    public virtual void ChangePlayerReputation(uint client, uint faction, float amount)
    {
        int reputation = 0;
        Player.GetReputation(client, ref reputation);
        Empathy.ApplyBribe(reputation, amount, faction, true);
    }

    public virtual void ChangeAllPlayersReputationOnce(uint faction, float amount, bool empathy)
    {
        foreach (KeyValuePair<uint, ContentPlayer?> entry in PlayerMap)
        {
            ChangePlayerReputationOnce(entry.Key, faction, amount, false, empathy);
        }
    }

    public virtual void ChangeAllPlayersReputation(uint faction, float amount)
    {
        foreach (KeyValuePair<uint, ContentPlayer?> entry in PlayerMap)
        {
            ChangePlayerReputation(entry.Key, faction, amount);
        }
    }

    public bool HasReputationChange(uint client, uint faction)
    {
        return ReputationChanges.Contains((GetPlayerName(client), (int)faction));
    }

    internal const float MusicCrossfade = 0.25f;

    internal const uint MaxCountedPlayers = 8;

    internal const int ResultAborted = 1;

    internal const int ResultShipDestroyedSinglePlayer = 2;

    internal const int ResultShipDestroyedMultiplayer = 3;

    internal const int ResultLeftGame = 14;

    internal const uint IdsPlayersLeft = 13082;

    internal const uint IdsGoToPosition = 13081;

    internal const int IdsRouteFirst = 13070;

    internal const int IdsRouteFirstCount = 5;

    internal const int IdsRouteLane = 1;

    internal const int IdsRoutePoint = 13080;

    internal const uint StatePlayersLeft = 0x58;

    internal const Player.ObjectiveChanges StateChanged = Player.ObjectiveChanges.Queued | Player.ObjectiveChanges.QueueAgain;

    internal const uint StateGoToPosition = 0x10;

    internal const int StateRouteFirst = 90;

    internal const int StateRouteLane = 9;

    internal const int StateRoutePoint = 26;

    internal const float WaypointReachedSquared = 1000000.0f;

    internal static bool IsKnownPosition(in Vector position)
    {
        return !position.Equal(new Vector(0.0f, 0.0f, 0.0f), 1.0f);
    }

    internal static string GetPlayerName(uint client)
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
