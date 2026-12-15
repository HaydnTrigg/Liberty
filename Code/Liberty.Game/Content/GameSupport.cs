using System.Collections.Generic;
using System.IO;
using Liberty.Files.Ini;
using Liberty.Game.Content.Bases;
using Liberty.Game.Content.Docking;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.Space;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Players;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content;

public class GameSupport : ContentObject
{
    public const string Name = "GameSupport";

    private uint _controller;

    public GameSupport(uint id)
    {
        _controller = id;
        Controllers.SetHeartbeatInterval(_controller, 1.0f);

        new TimerMessageRouter();
        ContentData.Load();
    }

    protected override void Destruct()
    {
        ContentData.Clear();
        ((TimerMessageRouter?)ContentModule.Current._messageRouter)?.Delete();
        base.Destruct();
    }

    public override void HandleMessage(ControllerMessage message)
    {
        switch (message)
        {
            case HeartbeatMessage heartbeat:
            {
                float frameTime = heartbeat.Seconds;
                ContentModule.Current._gameTime += frameTime;
                foreach (KeyValuePair<ClientId, ContentPlayer> player in ContentModule.Current._players)
                {
                    player.Value.AddTime(frameTime);
                }
                break;
            }

            case ObjectDestroyedMessage destroyed:
            {
                ContentPlayer? player = ContentPlayer.FindByShip(destroyed.Object);
                if (player != null)
                {
                    player.SetShip(null);
                }
                break;
            }

            case TradelaneLeaveMessage lane:
                LeaveTradeLane(lane);
                break;

            case TradelaneEnterMessage lane:
                EnterTradeLane(lane);
                break;

            case ShipJumpedMessage jumped:
            {
                ContentPlayer? player = ContentPlayer.FindByShip(jumped.Ship);
                if (player != null)
                {
                    player.RequiredShip.SetLastJumpObject(jumped.Gate);
                }
                break;
            }

            case PlayerLaunchedMessage launched:
                CreatePlayerShip(launched.Client);
                break;

            case ShipDestroyedMessage destroyed:
                ContentPlayer.Require(destroyed.Client).SetShip(null);
                break;

            case SystemEnterMessage enter:
            {
                ContentPlayer.Require(enter.Client).SetSystem(enter.System);
                break;
            }

            case SystemExitMessage exit:
                ContentPlayer.Require(exit.Client).SetSystem(SystemId.None);
                break;

            case BaseEnterMessage arguments:
            {
                ContentPlayer.Require(arguments.Client).SetBase(arguments.Base);

                BaseInfo? @base = BaseInfo.Find(arguments.Base);
                if (@base != null)
                {
                    @base.Load(null);
                    @base.AddClient(arguments.Client);
                }
                break;
            }

            case BaseExitMessage arguments:
            {
                BaseInfo? @base = BaseInfo.Find(arguments.Base);
                ContentPlayer? player = ContentPlayer.Find(arguments.Client);
                if (player != null)
                {
                    if (@base != null)
                    {
                        @base.RemoveClient(arguments.Client);
                    }
                    player.SetBase(BaseId.None);
                }
                break;
            }

            case BestPathMessage request:
            {
                if (request.FromSystem == request.ToSystem)
                {
                    SendSystemPath(request);
                }
                else
                {
                    SendGatePath(request);
                }
                break;
            }

            case PlayerStatsMessage statistics:
            {
                ClientId client = statistics.Client;
                ContentPlayer? player = ContentPlayer.Find(client);
                if (player != null)
                {
                    SendPlayerStats(client, player);
                }
                break;
            }

            case LocationExitMessage arguments:
                ContentPlayer.Require(arguments.Client).SetRoomId(RoomId.None);
                break;

            case LocationEnterMessage arguments:
            {
                ContentPlayer.Require(arguments.Client).SetRoomId(arguments.Location);
                break;
            }

            case PlayerChangedMessage changed:
                ContentPlayer.Require(changed.Client).UpdateRank();
                break;

            case WriteSaveMessage save:
            {
                ContentPlayer.Require(save.Client).Save(save.File);
                break;
            }

            case CharacterLoadedMessage loaded:
                LoadPlayer(loaded);
                break;

            case LogoutMessage logout:
                RemovePlayer(logout.Client);
                break;

            case LoadGameMessage load:
            {
                IniFileReader ini = load.Ini;
                BaseInfo.LoadAll();
                ini.Reset();
                GateLocks.Load(ini);
                ini.Reset();
                SystemInfo.LoadAll();
                SystemPaths.Initialize();
                break;
            }

            case SaveGameMessage save:
            {
                GateLocks.Save(save.File);
                break;
            }
        }
    }

    private void LoadPlayer(CharacterLoadedMessage message)
    {
        RemovePlayer(message.Client);

        ContentPlayer player = new ContentPlayer(message.Client);
        ContentModule.Current._players[message.Client] = player;
        message.Ini.Reset();
        player.Load(message.Ini);
    }

    public static uint NextSerialNumber()
    {
        return ++ContentModule.Current._serialNumber;
    }

    public static double GetGameTime()
    {
        return ContentModule.Current._gameTime;
    }

    public static double GetTimeDifference(double first, double second)
    {
        if (first == -1.0 || second == -1.0)
        {
            return -1.0;
        }
        return global::System.Math.Abs(first - second);
    }

    private const int MaxPathPoints = 99;
    private const float PlayerPathRadius = 500.0f;
    private const float PathRadius = 1.0f;

    private static void SendSystemPath(BestPathMessage request)
    {
        BestPath answer = new();
        answer.Id = request.Id;
        SystemInfo? system = SystemInfo.Get(request.FromSystem);
        if (system == null)
        {
            answer.Failed = true;
            Player.ReturnBestPath(request.Client, answer);
            return;
        }
        system.Load(false);

        List<GuideWaypoint> path = new();
        bool found = RoutePlanning.FindPlayerPath(system, request.From, request.To, path, PlayerPathRadius);

        answer.Failed = !found;

        Vector last = new Vector(0.0f, 0.0f, 0.0f);
        foreach (GuideWaypoint waypoint in path)
        {
            if (last != waypoint.Start && (answer.Waypoints.Count != 0 || waypoint.StartRing != ObjectId.None))
            {
                answer.Waypoints.Add(new BestPathWaypoint { Position = waypoint.Start, Object = waypoint.StartRing, System = request.FromSystem });
            }
            answer.Waypoints.Add(new BestPathWaypoint { Position = waypoint.End, Object = waypoint.EndRing, System = request.FromSystem });
            last = waypoint.End;
        }
        Player.ReturnBestPath(request.Client, answer);
        system.Unload();
    }

    private static void SendGatePath(BestPathMessage request)
    {
        BestPath answer = new();
        answer.Id = request.Id;
        List<SystemId> systems = SystemPaths.GetPath(request.FromSystem, request.ToSystem, ConnectionType.JumpGate);
        VectorSet<ObjectId> lockedGates = new();
        GateLocks.GetLockedGates(request.Client, lockedGates);

        if (systems.Count < 2)
        {
            answer.Failed = true;
            Player.ReturnBestPath(request.Client, answer);
            return;
        }

        bool failed = false;
        int nextSystemIndex = 1;
        SystemId currentSystem = request.FromSystem;
        SystemId previousSystem = currentSystem;
        do
        {
            SystemId nextSystem;
            if (nextSystemIndex < systems.Count)
            {
                nextSystem = systems[nextSystemIndex];
                nextSystemIndex++;
            }
            else
            {
                nextSystem = request.ToSystem;
            }

            SystemInfo? system = SystemInfo.Get(currentSystem);
            if (system == null)
            {
                failed = true;
                break;
            }
            system.Load(false);

            Vector startPosition = new Vector(0.0f, 0.0f, 0.0f);
            if (currentSystem == request.FromSystem)
            {
                startPosition = request.From;
            }
            else
            {
                ObjectId entryGate = SystemPaths.GetNextJump(currentSystem, previousSystem, ConnectionType.JumpGate);
                SystemPaths.GetJumpPosition(currentSystem, entryGate, ref startPosition);
                if (lockedGates.Contains(entryGate))
                {
                    system.Unload();
                    failed = true;
                    break;
                }
            }

            Vector destination = new Vector(0.0f, 0.0f, 0.0f);
            bool endsAtGate = false;
            ObjectId exitGate = ObjectId.None;
            if (currentSystem == request.ToSystem)
            {
                destination = request.To;
            }
            else
            {
                exitGate = SystemPaths.GetNextJump(currentSystem, nextSystem, ConnectionType.JumpGate);
                SystemPaths.GetJumpPosition(currentSystem, exitGate, ref destination);
                endsAtGate = true;
            }

            List<GuideWaypoint> path = new();
            if (!RoutePlanning.PlanWaypoints(system, startPosition, destination, path, PathRadius))
            {
                system.Unload();
                failed = true;
                break;
            }

            global::System.Collections.Generic.List<BestPathWaypoint> points = answer.Waypoints;
            int firstNewPoint = points.Count;

            Vector last = new Vector(0.0f, 0.0f, 0.0f);
            foreach (GuideWaypoint waypoint in path)
            {
                if (points.Count >= MaxPathPoints - 1)
                {
                    break;
                }

                if (last != waypoint.Start && (points.Count != 0 || waypoint.StartRing != ObjectId.None))
                {
                    points.Add(new BestPathWaypoint { Position = waypoint.Start, Object = waypoint.StartRing, System = currentSystem });
                }
                points.Add(new BestPathWaypoint { Position = waypoint.End, Object = waypoint.EndRing, System = currentSystem });
                last = waypoint.End;
            }

            if (points.Count > firstNewPoint && endsAtGate)
            {
                global::System.Runtime.InteropServices.CollectionsMarshal.AsSpan(points)[^1].Object = exitGate;
            }

            system.Unload();

            if (currentSystem == nextSystem)
            {
                break;
            }
            previousSystem = currentSystem;
            currentSystem = nextSystem;
        }
        while (answer.Waypoints.Count < MaxPathPoints - 1);

        answer.Failed = failed;
        if (failed)
        {
            answer.Waypoints.Clear();
        }
        Player.ReturnBestPath(request.Client, answer);
    }

    public class GroupFeelings : Reputations.Enumerator
    {
        public GroupFeelings(int reputation)
        {
            this.Reputation = reputation;
        }

        public override bool Process(ReputationGroupId group)
        {
            ReputationRelation entry = default;
            entry.Group = group;
            Reputations.GetGroupFeelingsTowards(Reputation, group, ref entry.Feeling);
            Feelings.Add(entry);
            return true;
        }

        public List<ReputationRelation> Feelings = new();
        public int Reputation;
    }

    private static void SendPlayerStats(ClientId client, ContentPlayer player)
    {
        int reputation = -1;
        Player.GetReputation(client, ref reputation);
        GroupFeelings reputations = new(reputation);
        Reputations.EnumerateGroups(reputations);

        PlayerStats stats = new();

        global::System.Runtime.InteropServices.CollectionsMarshal.SetCount(stats.Kills, player.GetShipKillTypes());
        player.GetShipKills(global::System.Runtime.InteropServices.CollectionsMarshal.AsSpan(stats.Kills));
        stats.MissionsCompleted = player.GetRmCompleted(MissionKind.Story);
        for (MissionKind missionType = MissionKind.KillShips; missionType <= MissionKind.TractorLoot; missionType++)
        {
            stats.MissionsCompleted += player.GetRmCompleted(missionType);
        }
        stats.BasesVisited = player.GetBasesVisited();
        stats.HolesVisited = player.GetHolesVisited();
        stats.SystemsVisited = player.GetSystemsVisited();
        stats.TimePlayed = (float)player.GetTimePlayed();

        if (GameApi.SinglePlayer())
        {
            Player.GetRank(client, ref stats.Rank);
        }
        else
        {
            float rank = 0.0f;
            Reputations.GetRank(reputation, ref rank);
            stats.Rank = Numbers.TruncateToInt(rank);
        }

        int cash = 0;
        Player.InspectCash(client, ref cash);
        float assets = 0.0f;
        Player.GetAssetValue(client, ref assets);
        stats.Worth = cash + Numbers.TruncateToInt(assets);
        Player.GetMoneyNeededToNextRank(client, ref stats.MoneyToNextRank);

        stats.Feelings.AddRange(reputations.Feelings);
        Player.ReturnPlayerStats(client, stats);
    }

    private static void CreatePlayerShip(ClientId client)
    {
        PlayerShipInfo info = new();
        Player.GetShip(client, ref info.Ship);
        ArchetypeId archetype = ArchetypeId.None;
        Player.GetShipId(client, ref archetype);
        info.ShipArchetype = archetype;
        ShipClasses.Get(archetype, info.Members);

        ContentPlayer player = ContentPlayer.Require(client);
        info.Reputation.CopyFrom(player);
        info.System = player.GetSystem();

        ObjectType type = ObjectType.None;
        SpaceObjects.GetType(info.Ship, ref type);
        if (type == ObjectType.Fighter)
        {
            info.Members.AddUnique(ShipClasses.Fighter);
        }
        else if (type == ObjectType.Freighter)
        {
            info.Members.AddUnique(ShipClasses.Freighter);
        }

        player.SetShip(new PlayerShip(info));

        info.Delete();
    }

    private static void EnterTradeLane(TradelaneMessage message)
    {
        SystemInfo? system = SystemInfo.Get(message.System);
        if (system == null)
        {
            return;
        }
        NpcDirectives? ship = system.FindShip(message.Ship);
        TradeLane? lane = null;
        if (ship == null || !system.FindTradeLane(message.FirstRing, ref lane))
        {
            return;
        }

        const uint None = unchecked((uint)-1);
        uint entryRingIndex = None;
        uint targetRingIndex = None;
        for (uint ringIndex = 0; ringIndex < (uint)lane.Rings.Count; ringIndex++)
        {
            if (lane.Rings[(int)ringIndex].Ring == message.FirstRing)
            {
                entryRingIndex = ringIndex;
                if (targetRingIndex != None)
                {
                    break;
                }
            }
            else if (lane.Rings[(int)ringIndex].Ring == message.SecondRing)
            {
                targetRingIndex = ringIndex;
                if (entryRingIndex != None)
                {
                    break;
                }
            }
        }

        if (entryRingIndex < targetRingIndex)
        {
            ship.SetLaneRings(message.FirstRing, lane.Rings[^1].Ring);
            system.EnterTradeLane(message.FirstRing, PathDirection.Forward, ship.GetId());
        }
        else
        {
            ship.SetLaneRings(message.FirstRing, lane.Rings[0].Ring);
            system.EnterTradeLane(message.FirstRing, PathDirection.Backward, ship.GetId());
        }
    }

    private static void LeaveTradeLane(TradelaneMessage message)
    {
        SystemInfo? system = SystemInfo.Get(message.System);
        if (system != null && system.FindShip(message.Ship) is NpcDirectives ship)
        {
            ship.SetLaneRings(ObjectId.None, ObjectId.None);
            system.LeaveTradeLane(message.Ship, message.FirstRing);
        }
    }

    private static void RemovePlayer(ClientId client)
    {
        if (ContentModule.Current._players.TryGetValue(client, out ContentPlayer? player))
        {
            player.Delete();
            ContentModule.Current._players.Remove(client);
        }
    }
}
