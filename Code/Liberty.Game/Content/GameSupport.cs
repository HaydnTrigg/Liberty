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

    public override void HandleMessage(int message, object? data)
    {
        switch (message)
        {
            case (int)ControllerMessage.Heartbeat:
            {
                float frameTime = (float)data!;
                ContentModule.Current._gameTime += frameTime;
                foreach (KeyValuePair<uint, ContentPlayer?> player in ContentModule.Current._players)
                {
                    player.Value!.AddTime(frameTime);
                }
                break;
            }

            case (int)ControllerMessage.ObjectDestroyed:
            {
                ContentPlayer? player = ContentPlayer.FindByShip(((ObjectDestroyedMessage)data!).Object);
                if (player != null)
                {
                    player.SetShip(null);
                }
                break;
            }

            case (int)ControllerMessage.TradelaneLeave:
                LeaveTradeLane((TradelaneMessage)data!);
                break;

            case (int)ControllerMessage.TradelaneEnter:
                EnterTradeLane((TradelaneMessage)data!);
                break;

            case (int)ControllerMessage.ShipJumped:
            {
                ShipJumpedMessage jumped = (ShipJumpedMessage)data!;
                ContentPlayer? player = ContentPlayer.FindByShip(jumped.Ship);
                if (player != null)
                {
                    player.Ship!.SetLastJumpObject(jumped.Gate);
                }
                break;
            }

            case (int)ControllerMessage.PlayerLaunched:
                CreatePlayerShip(((PlayerLaunchedMessage)data!).Client);
                break;

            case (int)ControllerMessage.PlayerShipDestroyed:
                ContentPlayer.Find(((ShipDestroyedMessage)data!).Client)!.SetShip(null);
                break;

            case (int)ControllerMessage.SystemEnter:
            {
                SystemEnterMessage enter = (SystemEnterMessage)data!;
                ContentPlayer.Find(enter.Client)!.SetSystem(enter.System);
                break;
            }

            case (int)ControllerMessage.SystemExit:
                ContentPlayer.Find(((SystemExitMessage)data!).Client)!.SetSystem(0);
                break;

            case (int)ControllerMessage.BaseEnter:
            {
                ControllerArguments arguments = (ControllerArguments)data!;
                ContentPlayer.Find(arguments.Client)!.SetBase(arguments.Id);

                BaseInfo? @base = BaseInfo.Find(arguments.Id);
                if (@base != null)
                {
                    @base.Load(null);
                    @base.AddClient(arguments.Client);
                }
                break;
            }

            case (int)ControllerMessage.BaseExit:
            {
                ControllerArguments arguments = (ControllerArguments)data!;
                BaseInfo? @base = BaseInfo.Find(arguments.Id);
                ContentPlayer? player = ContentPlayer.Find(arguments.Client);
                if (player != null)
                {
                    if (@base != null)
                    {
                        @base.RemoveClient(arguments.Client);
                    }
                    player.SetBase(0);
                }
                break;
            }

            case (int)ControllerMessage.BestPath:
            {
                BestPathMessage request = (BestPathMessage)data!;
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

            case (int)ControllerMessage.PlayerStats:
            {
                uint client = (uint)data!;
                ContentPlayer? player = ContentPlayer.Find(client);
                if (player != null)
                {
                    SendPlayerStats(client, player);
                }
                break;
            }

            case (int)ControllerMessage.LocationExit:
                ContentPlayer.Find(((ControllerArguments)data!).Client)!.SetRoomId(0);
                break;

            case (int)ControllerMessage.LocationEnter:
            {
                ControllerArguments arguments = (ControllerArguments)data!;
                ContentPlayer.Find(arguments.Client)!.SetRoomId(arguments.Id);
                break;
            }

            case (int)ControllerMessage.PlayerChanged:
                ContentPlayer.Find((uint)data!)!.UpdateRank();
                break;

            case (int)ControllerMessage.WriteSave:
            {
                ContentSaveData save = (ContentSaveData)data!;
                ContentPlayer.Find(save.Client)!.Save(save.File);
                break;
            }

            case (int)ControllerMessage.CharacterLoaded:

                LoadPlayer((ContentLoadData)data!);
                break;

            case (int)ControllerMessage.Logout:
                RemovePlayer((uint)data!);
                break;

            case (int)ControllerMessage.LoadGame:
            {
                IniFileReader ini = (IniFileReader)data!;
                BaseInfo.LoadAll();
                ini.Reset();
                GateLocks.Load(ini);
                ini.Reset();
                SystemInfo.LoadAll();
                SystemPaths.Initialize();
                break;
            }

            case (int)ControllerMessage.SaveGame:
            {
                TextWriter? file = (TextWriter?)data;
                GateLocks.Save(file);
                break;
            }
        }
    }

    private void LoadPlayer(ContentLoadData? message)
    {
        RemovePlayer(message!.Client);

        ContentPlayer player = new ContentPlayer(message.Client);
        ContentModule.Current._players[message.Client] = player;
        message.Ini!.Reset();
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

    private static void SendSystemPath(BestPathMessage? request)
    {
        BestPath answer = new();
        answer.Id = request!.Id;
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
            if (last != waypoint.Start && (answer.Waypoints.Count != 0 || waypoint.StartRing != 0))
            {
                answer.Waypoints.Add(new BestPathWaypoint { Position = waypoint.Start, Object = waypoint.StartRing, System = request.FromSystem });
            }
            answer.Waypoints.Add(new BestPathWaypoint { Position = waypoint.End, Object = waypoint.EndRing, System = request.FromSystem });
            last = waypoint.End;
        }
        Player.ReturnBestPath(request.Client, answer);
        system.Unload();
    }

    private static void SendGatePath(BestPathMessage? request)
    {
        BestPath answer = new();
        answer.Id = request!.Id;
        List<uint> systems = SystemPaths.GetPath(request.FromSystem, request.ToSystem, (int)ConnectionType.JumpGate);
        VectorSet<uint> lockedGates = new();
        GateLocks.GetLockedGates(request.Client, lockedGates);

        if (systems.Count < 2)
        {
            answer.Failed = true;
            Player.ReturnBestPath(request.Client, answer);
            return;
        }

        bool failed = false;
        int nextSystemIndex = 1;
        uint currentSystem = request.FromSystem;
        uint previousSystem = currentSystem;
        do
        {
            uint nextSystem;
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
                uint entryGate = SystemPaths.GetNextJump(currentSystem, previousSystem, (int)ConnectionType.JumpGate);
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
            uint exitGate = 0;
            if (currentSystem == request.ToSystem)
            {
                destination = request.To;
            }
            else
            {
                exitGate = SystemPaths.GetNextJump(currentSystem, nextSystem, (int)ConnectionType.JumpGate);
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

                if (last != waypoint.Start && (points.Count != 0 || waypoint.StartRing != 0))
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

        public override bool Process(uint group)
        {
            ReputationRelation entry = default;
            entry.Group = group;
            if (!Reputations.GetGroupFeelingsTowards(Reputation, group, ref entry.Feeling))
            {
                entry.Feeling = 0.0f;
            }
            Feelings.Add(entry);
            return true;
        }

        public List<ReputationRelation> Feelings = new();
        public int Reputation;
    }

    private const byte RandomMissionTypeCount = 6;
    private const byte RandomMissionTypeCompletedOnly = 7;

    private static void SendPlayerStats(uint client, ContentPlayer? player)
    {
        int reputation = -1;
        Player.GetReputation(client, ref reputation);
        GroupFeelings reputations = new(reputation);
        Reputations.EnumerateGroups(reputations);

        PlayerStats stats = new();

        global::System.Runtime.InteropServices.CollectionsMarshal.SetCount(stats.Kills, player!.GetShipKillTypes());
        player.GetShipKills(global::System.Runtime.InteropServices.CollectionsMarshal.AsSpan(stats.Kills));
        stats.MissionsCompleted = player.GetRmCompleted(RandomMissionTypeCompletedOnly);
        for (byte missionType = 0; missionType < RandomMissionTypeCount; missionType++)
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

    private static void CreatePlayerShip(uint client)
    {
        PlayerShipInfo info = new();
        Player.GetShip(client, ref info.Ship);
        uint archetype = 0;
        Player.GetShipId(client, ref archetype);
        info.ShipArchetype = archetype;
        ShipClasses.Get(archetype, info.Members);

        ContentPlayer? player = ContentPlayer.Find(client);
        info.Reputation.CopyFrom(player);
        info.System = player!.GetSystem();

        ObjectType type = ObjectType.None;
        SpaceObjects.GetType(info.Ship, ref type);
        if ((type & ObjectType.Fighter) != 0)
        {
            info.Members.AddUnique(ShipClasses.Fighter);
        }
        else if ((type & ObjectType.Freighter) != 0)
        {
            info.Members.AddUnique(ShipClasses.Freighter);
        }

        player.SetShip(new PlayerShip(info));

        info.Delete();
    }

    private static void EnterTradeLane(TradelaneMessage? message)
    {
        SystemInfo? system = SystemInfo.Get(message!.System);
        NpcDirectives? ship = system != null ? system.FindShip(message.Ship) : null;
        TradeLane? lane = null;
        if (ship == null || !system!.FindTradeLane(message.FirstRing, ref lane))
        {
            return;
        }

        const uint None = unchecked((uint)-1);
        uint entryRingIndex = None;
        uint targetRingIndex = None;
        for (uint ringIndex = 0; ringIndex < (uint)lane!.Rings.Count; ringIndex++)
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
            system.EnterTradeLane(message.FirstRing, 1, ship.GetId());
        }
        else
        {
            ship.SetLaneRings(message.FirstRing, lane.Rings[0].Ring);
            system.EnterTradeLane(message.FirstRing, -1, ship.GetId());
        }
    }

    private static void LeaveTradeLane(TradelaneMessage? message)
    {
        SystemInfo? system = SystemInfo.Get(message!.System);
        NpcDirectives? ship = system != null ? system.FindShip(message.Ship) : null;
        if (ship != null)
        {
            ship.SetLaneRings(0, 0);
            system!.LeaveTradeLane(message.Ship, message.FirstRing);
        }
    }

    private static void RemovePlayer(uint client)
    {
        if (ContentModule.Current._players.TryGetValue(client, out ContentPlayer? player))
        {
            player!.Delete();
            ContentModule.Current._players.Remove(client);
        }
    }
}
