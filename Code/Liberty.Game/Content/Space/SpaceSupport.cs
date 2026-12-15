using System.Collections.Generic;
using System.Linq;
using Liberty.Game.Common.Ai;
using Liberty.Game.Content.Comms;
using Liberty.Game.Content.Docking;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.RandomMissions;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Players;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.Space;

public class SpaceSupport : ContentObject
{
    public const string Name = "SpaceSupport";

    public void HandleDockRequest(DockRequestMessage request)
    {
        ObjectType type = ObjectType.None;
        SpaceObjects.GetType(request.Target, ref type);

        int index = type == ObjectType.DockingRing ? 0 : -1;
        DockHostResponse result = DockRequests.RequestDock(request.System, request.Ship, request.Target, ref index, request.NoTimeout);
        SystemInfo? system = SystemInfo.Get(request.System);

        if (result != DockHostResponse.Dock)
        {
            GcsDockEvent @event = new(system);
            if (index != -1)
            {
                SpaceObjects.TerminalInfo terminal = new();
                SpaceObjects.GetTerminalInfo(request.Target, index, terminal);
                @event.DockType = terminal.Type;
            }
            else
            {
                VectorSet<uint> classes = DockPoints.GetClassSet(SystemInfo.Require(request.System).RequireShip(request.Ship));
                @event.DockType = DockPoints.GetDockType(request.Target, classes);
            }
            @event.Sender = request.Target;
            @event.Receiver = request.Ship;
            @event.DockIndex = index;
            @event.Response = result;
            ContentModule.Current._gcsManager.Handle(@event);
        }

        switch (result)
        {
            case DockHostResponse.ProceedDock:
            {
                ObjectType targetType = ObjectType.None;
                SpaceObjects.GetType(request.Target, ref targetType);
                SpaceObjects.Dock(request.Ship, request.Target, index, DockHostResponse.ProceedDock);
                if (!targetType.IsGate)
                {
                    bool players = targetType is ObjectType.DockingRing or ObjectType.Station;
                    WingDocking.DockFollowers(request.System, request.Ship, false, players);
                }
                else
                {
                    WingDocking.DockFollowersAtOnce(request.System, request.Ship, request.Target, index);
                }
                break;
            }

            case DockHostResponse.DockInUse:
            {
                DockReservation waiting = new();
                waiting.System = request.System;
                waiting.Target = request.Target;
                waiting.Scripted = false;
                waiting.DockPointIndex = index;
                waiting.Ship = request.Ship;
                waiting.AtPoint = false;

                bool behindPlayers = true;
                if (ContentPlayer.FindByShip(waiting.Ship) == null && !WingDocking.HasPlayerInGroup(SystemInfo.Require(request.System), waiting.Ship))
                {
                    NpcShip? npc = SystemInfo.Require(request.System).FindNpcShip(waiting.Ship);
                    behindPlayers = npc != null && (npc.CreationType == NpcCreationType.Mission || npc.CreationType == NpcCreationType.Encounter);
                }

                LinkedListNode<DockReservation>? before = null;
                if (behindPlayers)
                {
                    before = ContentModule.Current._dockQueue.First;
                    while (before != null && ContentPlayer.FindByShip(before.Value.Ship) != null)
                    {
                        before = before.Next;
                    }
                }
                if (before != null)
                {
                    ContentModule.Current._dockQueue.AddBefore(before, waiting);
                }
                else
                {
                    ContentModule.Current._dockQueue.AddLast(waiting);
                }

                index = -1;
                SpaceObjects.Dock(request.Ship, request.Target, -1, DockHostResponse.DockInUse);
                break;
            }

            case DockHostResponse.DockDenied:
            case DockHostResponse.AccessDenied:
            case DockHostResponse.Hostile:
            case DockHostResponse.Dock:
                SpaceObjects.Dock(request.Ship, request.Target, index, result);
                break;
        }
    }

    public void OnDamage(DamageMessage info)
    {
        ReactToDamage(info);
    }

    public void OnKill(ControlledObject npc, ObjectId killer)
    {
        if (ContentModule.Current._attackClamp)
        {
            return;
        }

        ContentPlayer? player = ContentPlayer.FindByShip(killer);
        if (player == null)
        {
            return;
        }

        int reputation = 0;
        SpaceObjects.GetReputation(npc.Id, ref reputation);
        ReputationGroupId faction = default;
        Reputations.GetAffiliation(reputation, ref faction);

        float change = Empathy.GetForEvent(faction, EmpathyEvent.ObjectDestruction);
        if (change != ReputationScale.Neutral)
        {
            Empathy.ApplyBribe(player.GetReputation(), change, faction, true);
        }
    }

    public static void UpdateAttitudes()
    {
        bool multiplayer = !GameApi.SinglePlayer();
        foreach (SystemInfo system in SystemInfo.GetAll().Values)
        {
            foreach (ContentPlayer player in system.GetPlayers())
            {
                if (player.Ship != null)
                {
                    UpdatePlayerAttitudes(system, player, multiplayer);
                }
            }
        }
    }

    private const float AngerPerSecond = 10.0f;
    private const float AngerPerDamage = 50.0f;
    private const float AngerWarn = 25.0f;
    private const float AngerHostile = 50.0f;
    private const double AttitudeEpsilon = 0.01;
    private static readonly ObjectTypeSet s_attitudeTypes = [.. ObjectTypeSet.Ships, ObjectType.DockingRing, ObjectType.JumpGate, ObjectType.TradelaneRing, ObjectType.Station, ObjectType.WeaponsPlatform, ObjectType.DestroyableDepot];
    private const float AttitudeRange = 5000.0f;
    private const uint MaxObjects = 32;
    private const float HostileAttitude = -0.6000000238418579f;

    private static void ReactToDamage(DamageMessage info)
    {
        DamageMessage hit = info.Clone();
        if (hit.Cause < DamageCause.Gun || hit.Cause > DamageCause.Mine)
        {
            return;
        }
        if (ContentPlayer.FindByShip(hit.Inflictor) == null || hit.Inflictor == hit.Object)
        {
            return;
        }

        ObjectId parent = ObjectId.None;
        if (SpaceObjects.GetSolarParent(hit.Object, ref parent))
        {
            hit.Object = parent;
        }

        ObjectType type = ObjectType.None;
        if (hit.Object != ObjectId.None)
        {
            SpaceObjects.GetType(hit.Object, ref type);
            if (!type.IsShip && type is not (ObjectType.Satellite or ObjectType.Station or ObjectType.WeaponsPlatform or ObjectType.DestroyableDepot or ObjectType.MissionSatellite))
            {
                return;
            }
        }

        int inflictorReputation = -1;
        SpaceObjects.GetReputation(hit.Inflictor, ref inflictorReputation);
        ReputationGroupId inflictorFaction = ReputationGroupId.None;
        Reputations.GetAffiliation(inflictorReputation, ref inflictorFaction);
        int victimReputation = -1;
        SpaceObjects.GetReputation(hit.Object, ref victimReputation);
        ReputationGroupId victimFaction = ReputationGroupId.None;
        Reputations.GetAffiliation(victimReputation, ref victimFaction);

        if (type == ObjectType.DestroyableDepot && hit.RelativeHealth <= 0.0f && hit.EquipmentType == EquipType.CargoPod)
        {
            Empathy.ApplyBribe(inflictorReputation, -0.1f, victimFaction, true);
        }

        if (inflictorReputation == -1 || victimReputation == -1 ||
            (inflictorFaction == ReputationGroupId.None && victimFaction == ReputationGroupId.None))
        {
            return;
        }

        float playerAttitude = 0.0f;
        Reputations.GetAttitude(inflictorReputation, victimReputation, ref playerAttitude);
        float attitude = 0.0f;
        Reputations.GetAttitude(victimReputation, inflictorReputation, ref attitude);
        if (playerAttitude <= ReputationScale.Hostile || attitude <= ReputationScale.Hostile || attitude >= ReputationScale.FriendlyMaximum)
        {
            return;
        }

        double now = 0.0;
        GameApi.GetGameTime(ref now);

        SystemInfo system = SystemInfo.Require(hit.System);
        ControlledObject? npc = system.FindObject(hit.Inflictor);
        if (npc == null)
        {
            return;
        }

        if (GameApi.SinglePlayer())
        {
            ContentPlayer? player = ContentPlayer.GetFirst();
            if (player != null && player.GetMission() != 0 && player.Ship != null && player.Ship.IsInCombat())
            {
                return;
            }
        }

        ControlledObject.Attacker? attacker = null;
        if (!npc.GetAttacker(hit.Object, ref attacker))
        {
            return;
        }

        AngerMessage message = new();
        message.PlayerShip = hit.Inflictor;
        message.Object = hit.Object;
        message.System = system.GetId();

        if (hit.Cause == DamageCause.Missile || hit.Cause == DamageCause.CruiseDisruptor)
        {
            message.Hostile = true;
            Controllers.SendMessage(ObjectIds.All, message);
            Reputations.SetAttitude(victimReputation, inflictorReputation, ReputationScale.HostileMaximum);
            return;
        }

        float elapsed = (float)(now - attacker.LastAttackTime);
        attacker.LastAttackTime = (float)now;
        if (attacker.Ship != hit.Object)
        {
            attacker.Ship = hit.Object;
            attacker.AngerTime = (float)now;
            elapsed = 0.0f;
        }

        if (elapsed > 1.0)
        {
            attacker.AngerTime = (float)now;
        }
        if ((float)(now - attacker.AngerTime) > 1.0f)
        {
            attacker.AngerTime = (float)now;
            attacker.Anger += AngerPerSecond;
        }
        attacker.Anger += hit.RelativeDamage * AngerPerDamage;

        if (attacker.Anger >= AngerHostile && !attacker.Hostile)
        {
            attacker.Hostile = true;
            message.Hostile = true;
            Controllers.SendMessage(ObjectIds.All, message);
            Reputations.SetAttitude(victimReputation, inflictorReputation, ReputationScale.HostileMaximum);

            NpcShip? ship = system.FindNpcShip(hit.Object);
            if (ship != null && ship.Leader != -1)
            {
                foreach (NpcShip? member in system.Ships)
                {
                    if (member.Leader == ship.Leader)
                    {
                        int reputation = -1;
                        SpaceObjects.GetReputation(member.GetId(), ref reputation);
                        Reputations.SetAttitude(reputation, inflictorReputation, ReputationScale.HostileMaximum);
                    }
                }
            }
        }
        else if (attacker.Anger > AngerWarn && !attacker.Warned)
        {
            attacker.Warned = true;
            message.Hostile = false;
            Controllers.SendMessage(ObjectIds.All, message);
        }
    }

    public class ReputationObject
    {
        public void Clear()
        {
            Valid = true;
            Object = ObjectId.None;
            Type = ObjectType.None;
            Affiliation = ReputationGroupId.None;
            Reputation = -1;
            IsPlayer = false;
            global::System.Array.Clear(Attitudes);
        }

        public bool Valid;
        public ObjectId Object;
        public Vector Position;
        public ObjectType Type;
        public ReputationGroupId Affiliation;
        public int Reputation;
        public bool IsPlayer;
        public float[] Attitudes = new float[32];
    }

    private static void ReadReputationObject(SystemInfo system, VectorSet<ContentPlayer> players, bool multiplayer, ObjectId id, ReputationObject @object)
    {
        @object.Clear();
        @object.Object = id;
        foreach (ContentPlayer player in players)
        {
            if (player.Ship != null && player.Ship.GetId() == id)
            {
                @object.IsPlayer = true;
            }
        }
        if (@object.Object == ObjectId.None)
        {
            return;
        }

        bool skip = false;
        NpcShip? npc = system.FindNpcShip(id);
        if (npc != null)
        {
            if (!multiplayer && (npc.CreationType == NpcCreationType.Mission || npc.CreationType == NpcCreationType.Encounter))
            {
                skip = true;
            }
            if (npc.InTradeLane())
            {
                skip = true;
            }
        }

        List<ObjectId> leftAlone = system.GetSolars();
        if ((!multiplayer && leftAlone.Contains(id)) || skip)
        {
            @object.Valid = false;
            return;
        }

        Matrix3 orientation = default;
        bool located = SpaceObjects.GetLocation(@object.Object, ref @object.Position, ref orientation);
        @object.Type = ObjectType.None;
        SpaceObjects.GetType(@object.Object, ref @object.Type);
        bool hasReputation = true;
        if (!@object.Type.IsSolar || !(hasReputation = SpaceObjects.GetSolarReputation(@object.Object, ref @object.Reputation)))
        {
            hasReputation = SpaceObjects.GetReputation(@object.Object, ref @object.Reputation);
        }
        bool affiliated = Reputations.GetAffiliation(@object.Reputation, ref @object.Affiliation);
        if (!located || !hasReputation || !affiliated)
        {
            @object.Object = ObjectId.None;
            @object.Valid = false;
        }
    }

    private static bool IsUsable(ReputationObject @object)
    {
        return @object.Valid && @object.Object != ObjectId.None;
    }

    private static bool IsNear(ReputationObject first, ReputationObject second)
    {
        return global::System.MathF.Sqrt((first.Position - second.Position).MagnitudeSquared()) <= AttitudeRange;
    }

    private static void TakeSides(ReputationObject taker, ReputationObject enemy, ReputationObject friendObject, SystemId system)
    {
        Reputations.SetAttitude(taker.Reputation, enemy.Reputation, HostileAttitude);

        HelpMessage message = new();
        message.System = system;
        message.Ship = taker.Object;
        message.Object = friendObject.Object;
        Controllers.SendMessage(ContentModule.Current._spaceSupportId, message);
    }

    private static void UpdatePlayerAttitudes(SystemInfo system, ContentPlayer player, bool multiplayer)
    {
        VectorSet<ContentPlayer> players = system.GetPlayers();
        Vector position = player.RequiredShip.GetPosition();
        global::System.Span<ObjectId> ids = stackalloc ObjectId[(int)MaxObjects];
        uint count = 0;
        StarSystems.ScanObjects(system.GetId(), ids, MaxObjects, position, AttitudeRange, s_attitudeTypes, ref count);
        ReputationObject[] objects = ContentModule.Current._reputationObjects;

        for (uint objectIndex = 0; objectIndex < count; objectIndex++)
        {
            ReadReputationObject(system, players, multiplayer, ids[(int)objectIndex], objects[objectIndex]);
        }

        for (uint fromIndex = 0; fromIndex < count; fromIndex++)
        {
            if (!IsUsable(objects[fromIndex]))
            {
                continue;
            }
            for (uint toIndex = 0; toIndex < count; toIndex++)
            {
                if (!IsUsable(objects[toIndex]))
                {
                    continue;
                }
                if (fromIndex == toIndex)
                {
                    objects[fromIndex].Attitudes[toIndex] = 0.0f;
                }
                else
                {
                    Reputations.GetAttitude(objects[fromIndex].Reputation, objects[toIndex].Reputation, ref objects[fromIndex].Attitudes[toIndex]);
                }
            }
        }

        for (uint observerIndex = 0; observerIndex < count; observerIndex++)
        {
            ReputationObject observer = objects[observerIndex];
            if (!IsUsable(observer) || observer.Affiliation == ReputationGroupId.None)
            {
                continue;
            }

            for (uint likedIndex = 0; likedIndex < count; likedIndex++)
            {
                ReputationObject liked = objects[likedIndex];
                if (observerIndex == likedIndex || !IsUsable(liked) || !IsNear(observer, liked))
                {
                    continue;
                }

                float observerToLiked = observer.Attitudes[likedIndex];
                if (observerToLiked < ReputationScale.Friendly)
                {
                    continue;
                }

                for (uint rivalIndex = 0; rivalIndex < count; rivalIndex++)
                {
                    ReputationObject rival = objects[rivalIndex];
                    if (likedIndex == rivalIndex || !IsUsable(rival))
                    {
                        continue;
                    }
                    if ((liked.IsPlayer && rival.IsPlayer) ||
                        (liked.Affiliation == ReputationGroupId.None && rival.Affiliation == ReputationGroupId.None))
                    {
                        continue;
                    }
                    if (observer.Type == ObjectType.TradelaneRing &&
                        (liked.Type == ObjectType.TradelaneRing || rival.Type == ObjectType.TradelaneRing))
                    {
                        continue;
                    }
                    if (!IsNear(liked, rival))
                    {
                        continue;
                    }

                    float observerToRival = observer.Attitudes[rivalIndex];
                    if (observerToRival < ReputationScale.Hostile)
                    {
                        continue;
                    }

                    bool hostile = rival.Affiliation == ReputationGroupId.None ? liked.Attitudes[rivalIndex] <= ReputationScale.Hostile :
                        rival.Attitudes[likedIndex] <= ReputationScale.Hostile;
                    if (!hostile)
                    {
                        continue;
                    }

                    bool observerLikesRival = observerToRival >= ReputationScale.Friendly;
                    if (liked.Affiliation == ReputationGroupId.None)
                    {
                        if (!observerLikesRival)
                        {
                            continue;
                        }

                        float reputation = 0.0f;
                        Reputations.GetReputation(liked.Reputation, rival.Affiliation, ref reputation);
                        bool unchanged = global::System.MathF.Abs(reputation - rival.Attitudes[likedIndex]) < AttitudeEpsilon + AttitudeEpsilon;
                        if (!unchanged)
                        {
                            if (observerToLiked < ReputationScale.FriendlyMaximum)
                            {
                                TakeSides(observer, liked, rival, system.GetId());
                            }
                        }
                        else if (observerToRival < ReputationScale.FriendlyMaximum)
                        {
                            TakeSides(observer, rival, liked, system.GetId());
                        }
                    }
                    else if (!observerLikesRival && observerToRival < ReputationScale.FriendlyMaximum && observerToRival > ReputationScale.Hostile)
                    {
                        TakeSides(observer, rival, liked, system.GetId());
                    }
                }
            }
        }
    }

    public NpcShip PickLeader(List<NpcDirectives> wing)
    {
        uint largeShips = NicknameId.Create("LARGE_SHIPS");
        int bestIndex = -1;
        NpcShip? best = null;

        for (int index = 0; index < wing.Count; index++)
        {
            if (!wing[index].IsNpcShip())
            {
                continue;
            }

            NpcShip ship = (NpcShip)wing[index];

            if (best != null)
            {
                bool large = ship.IsClassMember(largeShips);
                bool bestLarge = best.IsClassMember(largeShips);

                if (large != bestLarge ? !large : best.GetRank() >= ship.GetRank())
                {
                    continue;
                }
            }
            best = ship;
            bestIndex = index;
        }

        NpcShip leader = (NpcShip)wing[bestIndex];
        wing.RemoveAt(bestIndex);
        wing.Insert(0, leader);
        return leader;
    }

    public bool ReplaceLeader(NpcShip? leader)
    {
        if (leader == null || NpcDirectives.IsFollower(leader))
        {
            return false;
        }

        List<NpcDirectives> followers = NpcGroups.CollectFollowers(leader.GetLeaderId());
        List<NpcDirectives> npcs = new();
        List<NpcDirectives> players = new();

        foreach (NpcDirectives? follower in followers)
        {
            if (NpcDirectives.IsFollower(follower))
            {
                if (ContentPlayer.FindByShip(follower.GetId()) == null)
                {
                    npcs.Add(follower);
                }
                else
                {
                    players.Add(follower);
                }
            }
        }

        if (npcs.Count == 0)
        {
            foreach (NpcDirectives? player in players)
            {
                NpcGroups.LeaveGroup(player);
            }
            return false;
        }

        npcs.AddRange(players);

        NpcShip newLeader = PickLeader(npcs);

        NpcGroups.FormShips(npcs, leader.RequiredFormation, false);
        newLeader.CopyDirectives(leader);
        newLeader.SetBehavior(leader.Behavior.Object, true, false);

        Controllers.SendMessage(ObjectIds.All, new NewLeaderMessage { Ships = [newLeader, leader] });
        return true;
    }
    public const int LaunchHailDelay = 30;
    public const Phantom.Listener? AnyPhantom = null;

    public static void LeaveLeader(NpcDirectives? ship)
    {
        if (ship != null && ship.Leader != -1)
        {
            WingDocking.CancelLeaderDock(ship, ship.Leader);
            ship.SetLeader(-1, 0, null);
        }
    }

    public void UpdateSolarAttitudes(SystemId system, ClientId client)
    {
        ObjectId ship = ObjectId.None;

        Player.GetShip(client, ref ship);
        if (ship == ObjectId.None)
        {
            return;
        }

        ObjectId[] objects = new ObjectId[1000];
        uint count = 0;

        StarSystems.ScanObjects(system, objects, 1000, new Vector(0.0f, 0.0f, 0.0f), float.MaxValue, ObjectTypeSet.Solars, ref count);

        int playerReputation = -1;

        if (!SpaceObjects.GetReputation(ship, ref playerReputation) || playerReputation == -1)
        {
            return;
        }

        for (uint solarIndex = 0; solarIndex < count; solarIndex++)
        {
            int solarReputation = -1;
            ReputationGroupId affiliation = ReputationGroupId.None;

            if (SpaceObjects.GetSolarReputation(objects[solarIndex], ref solarReputation) &&
                Reputations.GetAffiliation(solarReputation, ref affiliation))
            {
                float attitude = 0.0f;
                float reputation = 0.0f;

                Reputations.GetAttitude(solarReputation, playerReputation, ref attitude);
                Reputations.GetReputation(playerReputation, affiliation, ref reputation);
                if (global::System.MathF.Abs(attitude - reputation) > 0.01)
                {
                    Reputations.SetAttitude(solarReputation, playerReputation, reputation);
                }
            }
        }
    }

    public SpaceSupport(uint id)
    {
        ContentModule.Current._spaceSupportId = id;
        Controllers.SetHeartbeatInterval(ContentModule.Current._spaceSupportId, HeartbeatInterval);
        InitGcs();
    }

    private static global::System.ReadOnlySpan<GcsEventKind> InitGcsMissionKinds =>
    [
        GcsEventKind.Damage, GcsEventKind.Kill, GcsEventKind.Insights,
        GcsEventKind.AllClear, GcsEventKind.NoEngagement, GcsEventKind.CombatDrift,
        GcsEventKind.Flight, GcsEventKind.FriendlyFire, GcsEventKind.NewLeader,
    ];

    public void InitGcs()
    {
        ContentModule.Current._gcsHandlers.Add(GcsHandlerKind.Phantom);
        ContentModule.Current._gcsHandlers.Add(GcsHandlerKind.Combat);
        ContentModule.Current._gcsHandlers.Add(GcsHandlerKind.Chatter);

        GcsSettings.SetInterval(GcsEventKind.Docking, GcsDockInterval);
        GcsSettings.SetInterval(GcsEventKind.Chatter, GcsChatterInterval);
        GcsSettings.SetDefaultInterval(GcsDefaultInterval);
        GcsSettings.SetChance(GcsEventKind.Kill, 0.4f);
        GcsSettings.SetChance(GcsEventKind.Damage, 0.05f);
        GcsSettings.SetInterval(GcsEventKind.Damage, GcsCombatInterval * 2);
        GcsSettings.SetInterval(GcsEventKind.Kill, 0.0f);
        GcsSettings.SetInterval(GcsEventKind.Insights, GcsCombatInterval * 2);
        GcsSettings.SetInterval(GcsEventKind.Engage, GcsCombatInterval);
        GcsSettings.SetInterval(GcsEventKind.AllClear, GcsCombatInterval);
        GcsSettings.SetInterval(GcsEventKind.NoEngagement, GcsCombatInterval);
        GcsSettings.SetInterval(GcsEventKind.CombatDrift, GcsCombatInterval);
        GcsSettings.SetInterval(GcsEventKind.Flight, GcsCombatInterval);
        GcsSettings.SetInterval(GcsEventKind.FriendlyFire, GcsCombatInterval);
        GcsSettings.SetInterval(GcsEventKind.NewLeader, GcsCombatInterval);

        foreach (GcsEventKind kind in InitGcsMissionKinds)
        {
            GcsSettings.AddSenderKind(kind);
            GcsSettings.AddReceiverKind(kind);
        }
    }

    public override void HandleMessage(ControllerMessage message)
    {
        if (message is DamageMessage or HailMessage or HeartbeatMessage or PhantomMessage or DeathFuseMessage or
            ObjectDestroyedMessage or TimerExpiredMessage or CombatStateMessage or CombatDriftMessage or ShipObjectMessage or FleeMessage or
            AngerMessage or NewLeaderMessage)
        {
            ContentModule.Current._gcsHandlers.Receive(message);
        }

        if (message is CommCompleteMessage or ObjectDestroyedMessage or TimerExpiredMessage)
        {
            ContentModule.Current._npcShipEvents.Receive(message);
        }

        switch (message)
        {
        case HeartbeatMessage heartbeat:
            UpdateSpace(heartbeat.Seconds);
            break;

        case TimerExpiredMessage timer:
        {
            FactionNames.ReleaseNames(timer);
            ((TimerMessageRouter)ContentModule.Current.RequiredMessageRouter).TimerExpired(timer);
            break;
        }

        case DamageMessage damage:
        {
            OnDamage(damage);

            NpcDirectives? victim = SystemInfo.Require(damage.System).FindShip(damage.Object);

            if (victim != null)
            {
                victim.AddThreat(damage.Inflictor, damage.Damage);
            }
            break;
        }

        case EquipmentLootMessage loot:
            PlayerLoot(loot);
            break;

        case ObjectDestroyedMessage destroyed:
            ShipDestroyed(this, destroyed);
            break;

        case CommCompleteMessage done:
        {
            SystemInfo? system = SystemInfo.Get(done.System);

            if (system != null)
            {
                system.CancelComm(done.Line);
            }
            ContentModule.Current._gcsManager.CommDone(done);
            break;
        }

        case FormationRequestMessage request:
        {
            SystemInfo system = SystemInfo.Require(request.System);
            FormationRequestResult response = NpcGroups.JoinFormation(request.Ship, request.Target, system);

            if (response == FormationRequestResult.Joined)
            {
                NpcDirectives npc = system.RequireShip(request.Ship);

                NpcGroups.UpdateFormation(npc);
                SpaceObjects.FormationResponse(request.Ship, FormationRequestResult.Joined);
                WingDocking.FollowLeaderDock(npc);
            }
            else
            {
                SpaceObjects.FormationResponse(request.Ship, response);
            }
            break;
        }

        case FormationCancelMessage request:
        {
            SystemInfo system = SystemInfo.Require(request.System);

            LeaveLeader(system.FindShip(request.Ship));
            NpcGroups.UpdateFormation(system.RequireShip(request.Ship));
            if (GameApi.SinglePlayer())
            {
                ContentPlayer? player = ContentPlayer.FindByShip(request.Ship);

                if (player != null && player.GetManeuver() == BehaviorType.Formation)
                {
                    player.SetManeuver(BehaviorType.Null);
                }
            }
            break;
        }

        case DockedMessage docked:
        {
            if (docked.Landed)
            {
                DockRequests.CancelDock(docked.Ship, false);
            }
            else
            {
                LinkedListNode<DockReservation>? entry = ShipQueue.FindDockEntry(ContentModule.Current._dockRequests, docked.Ship);

                if (entry != null)
                {
                    entry.Value.AtPoint = true;
                    DockRequests.SetDockActivation(entry.Value.Target, entry.Value.DockPointIndex, false);
                    DockRequests.UpdateDockReservations();
                }
            }
            break;
        }

        case JumpOutMessage jump:
        {
            SystemInfo? system = SystemInfo.Get(jump.System);

            if (system == null)
            {
                break;
            }
            WingDocking.DockFollowers(system.GetId(), jump.Ship, true, false);
            WingDocking.SetShipLights(jump.Ship, false);

            LinkedListNode<DockReservation>? entry = ShipQueue.FindDockEntry(ContentModule.Current._dockRequests, jump.Ship);

            if (entry != null)
            {
                DockRequests.ReleaseDockReservation(entry);
                DockRequests.UpdateDockReservations();
            }
            break;
        }

        case ShipJumpedMessage jumped:
        {
            SystemInfo? system = SystemInfo.Get(jumped.System);

            if (system != null && system.FindNpcShip(jumped.Ship) != null)
            {
                SpaceObjects.Destroy(jumped.Ship, DestroyType.Vanish);
            }
            break;
        }

        case SystemExitMessage exit:
            PlayerLeft(exit);
            break;

        case SystemEnterMessage enter:
            PlayerEntered(enter);
            break;

        case DockRequestMessage request:
        {
            LinkedListNode<DockReservation>? entry = ShipQueue.FindDockEntry(ContentModule.Current._dockRequests, request.Ship);

            if (entry != null)
            {
                DockRequests.ReleaseDockReservation(entry);
            }
            HandleDockRequest(request);
            break;
        }

        case DockCancelMessage request:
        {
            DockRequests.CancelDock(request.Ship, true);
            break;
        }

        case LaunchCompleteMessage launch:
        {
            LinkedListNode<DockReservation>? entry = ShipQueue.FindDockEntry(ContentModule.Current._dockRequests, launch.Ship);

            if (entry != null)
            {
                DockRequests.ReleaseDockReservation(entry);
            }
            break;
        }

        case LaneRequestMessage request:
            RequestLane(request);
            break;

        case LaneCancelMessage cancel:
            DeactivateLane(cancel);
            break;

        case ShipDestroyedMessage destroyed:
        {
            if (!destroyed.System.IsValid || !ContentPlayer.AnyInSystem(destroyed.System))
            {
                ClearShipQueue();
            }

            SystemInfo? system = SystemInfo.Get(destroyed.System);

            if (system != null)
            {
                system.PlayerChanged();
            }
            break;
        }

        case PlayerLaunchedMessage launched:
            PlayerLaunched(this, launched);
            break;

        case FreeTerminalMessage request:
        {
            ArchetypeId ship = ArchetypeId.None;

            Player.GetShipId(request.Client, ref ship);

            VectorSet<uint> classes = new();

            if (ShipClasses.Get(ship, classes))
            {
                int terminal = GameApi.SinglePlayer() ? 0 : -1;

                if (DockPoints.PickDockPoint(classes, request.Object, null, ref terminal) == DockHostResponse.ProceedDock)
                {
                    GameApi.ReportFreeTerminal(terminal);
                }
            }
            break;
        }

        case SystemUnloadedMessage unloaded:
            SystemInfo.Require(unloaded.System).Deactivate();
            ContentModule.Current._dockActivations.Clear();
            break;

        case SystemLoadedMessage loaded:
            SystemInfo.Require(loaded.System).Activate();
            break;

        case ManeuverMessage maneuver:
        {
            ContentPlayer? player = ContentPlayer.Find(maneuver.Client);

            if (player != null)
            {
                player.SetManeuver(maneuver.Maneuver);
                player.SetManeuverTarget(maneuver.Ship);
            }
            break;
        }

        case AngerMessage anger:
        {
            SystemInfo? system = SystemInfo.Get(anger.System);

            if (system != null && anger.Hostile)
            {
                NpcDirectives? playerShip = system.FindShip(anger.PlayerShip);
                NpcDirectives? target = system.FindShip(anger.Object);

                if (playerShip != null && target != null && ContentPlayer.FindByShip(anger.PlayerShip) != null &&
                    playerShip.Leader == target.Leader)
                {
                    NpcGroups.BreakFormation(playerShip);
                }
            }
            break;
        }

        case NpcCreatedMessage created:
            NpcGroups.UpdateFormation(created.Ship);
            break;
        }

        if (message is SystemLoadedMessage or SystemUnloadedMessage)
        {
            ContentModule.Current._gcsHandlers.Receive(message);
        }
        if (message is not JumpgateActivatedMessage)
        {
            DockRequests.UpdateDockActivations();
        }

        for (LinkedListNode<NpcShip?>? node = ContentModule.Current._behaviorShips.First; node != null; node = node.Next)
        {
            node.Value?.UpdateBehavior(message);
        }
        for (LinkedListNode<NpcShip?>? node = ContentModule.Current._behaviorShips.First; node != null;)
        {
            LinkedListNode<NpcShip?>? next = node.Next;
            if (node.Value == null)
            {
                ContentModule.Current._behaviorShips.Remove(node);
            }
            node = next;
        }
    }

    internal const float HeartbeatInterval = 1.0f;
    internal const float GcsDockInterval = 12.0f;
    internal const float GcsChatterInterval = 30.0f;
    internal const float GcsCombatInterval = 3.0f;
    internal const float GcsDefaultInterval = 15.0f;
    internal const string DeathMusicNickname = "music_death";

    internal static void UpdateSpace(float delta)
    {
        SortedDictionary<SystemId, SystemInfo> systems = SystemInfo.GetAll();

        foreach (SystemInfo system in systems.Values)
        {
            system.UpdateShips(HeartbeatInterval);
        }
        foreach (SystemInfo system in systems.Values)
        {
            system.DespawnFarSolars();
        }

        DockRequests.UpdateDockReservations();
        ShipQueue.CreateQueuedShips();
        UpdateAttitudes();

        foreach (KeyValuePair<ClientId, ContentPlayer> playerEntry in ContentModule.Current._players)
        {
            if (playerEntry.Value.Ship != null)
            {
                playerEntry.Value.Ship.Update(delta);
            }
        }
        ContentModule.Current._gcsManager.Update(delta);
    }

    internal static void ClearShipQueue()
    {
        foreach (LinkedList<NpcShipInfo> waiting in ContentModule.Current._queuedNpcShips.Values.Reverse())
        {
            foreach (NpcShipInfo info in waiting)
            {
                info.Delete();
            }
        }
        ContentModule.Current._queuedNpcShips.Clear();
    }

    internal static void ShipDestroyed(SpaceSupport support, ObjectDestroyedMessage destroyed)
    {
        ObjectId ship = destroyed.Object;

        foreach (KeyValuePair<ClientId, ContentPlayer> playerEntry in ContentModule.Current._players)
        {
            if (playerEntry.Value.GetManeuverTarget() == ship)
            {
                playerEntry.Value.SetManeuverTarget(ObjectId.None);
            }
        }

        SystemInfo? system = SystemInfo.Get(destroyed.System);

        if (system != null)
        {
            NpcDirectives? npc = system.FindShip(ship);

            if (npc != null)
            {
                if (npc.InTradeLane())
                {
                    ObjectId ring = ObjectId.None;
                    ObjectId lane = ObjectId.None;

                    npc.GetLaneRings(ref ring, ref lane);
                    system.LeaveTradeLane(ship, ring);
                }

                NpcShip? npcShip = npc.IsNpcShip() ? (NpcShip)npc : null;
                bool replaced = false;

                if (destroyed.Type == DestroyType.Fuse)
                {
                    ObjectId player = ObjectId.None;
                    ObjectId any = ObjectId.None;

                    npc.GetTopThreats(ref player, ref any);
                    if (player != ObjectId.None && player == any)
                    {
                        support.MakeLoot(system, npc.Id, destroyed.Loot, true);
                    }
                    else
                    {
                        destroyed.Loot.Equip.Clear();
                    }

                    support.OnKill(npc, player != ObjectId.None ? player : destroyed.Killer);
                    if (npcShip != null)
                    {
                        replaced = support.ReplaceLeader(npcShip);
                    }

                    ContentPlayer? killer = ContentPlayer.FindByShip(destroyed.Killer);

                    if (killer != null)
                    {
                        killer.AddShipKill(npc.ShipArchetype);
                    }
                }

                if (npcShip != null && !replaced && npcShip.GetBehavior() != null)
                {
                    npcShip.Behavior.Required.SetOwner(null);
                }
            }
        }

        if (destroyed.OwnerPlayer != ClientId.None && destroyed.Type == DestroyType.Fuse)
        {
            ClientAudio.MusicSet music = new();

            music.OverrideMusic = GameApi.GetNicknameId(DeathMusicNickname);
            music.PlayOnce = true;
            ClientAudio.SetMusic(destroyed.OwnerPlayer, music);
        }

        if (ContentModule.Current._queuedNpcShips.TryGetValue(ship, out LinkedList<NpcShipInfo>? queued))
        {
            foreach (NpcShipInfo info in queued)
            {
                info.Delete();
            }
        }
        ContentModule.Current._queuedNpcShips.Remove(ship);
        GateLocks.UnlockGateForNpcs(ship);
        GateLocks.UnlockGate(ClientId.All, ship);
        if (system != null)
        {
            system.RemoveShip(ship, true);
            system.RemoveSolar(ship);
        }
        DockRequests.CancelDock(ship, false);

        int pending = ContentModule.Current._pendingDockActivations.FindIndex(activation => activation.Object == ship);
        if (pending >= 0)
        {
            ContentModule.Current._pendingDockActivations.RemoveAt(pending);
        }
        int active = ContentModule.Current._dockActivations.FindIndex(activation => activation.Object == ship);
        if (active >= 0)
        {
            ContentModule.Current._dockActivations.RemoveAt(active);
        }
    }

    internal static void PlayerLaunched(SpaceSupport support, PlayerLaunchedMessage launched)
    {
        if (!GameApi.SinglePlayer())
        {
            support.UpdateSolarAttitudes(launched.System, launched.Client);
        }

        ObjectType type = ObjectType.None;

        if (!SpaceObjects.GetType(launched.DockObject, ref type) || !type.IsDockable)
        {
            return;
        }

        DockReservation reservation = new();

        reservation.System = launched.System;
        reservation.Target = launched.DockObject;
        reservation.DockPointIndex = launched.DockIndex;
        Player.GetShip(launched.Client, ref reservation.Ship);
        reservation.AtPoint = true;
        ContentModule.Current._dockRequests.AddLast(reservation.Clone());

        if (type is ObjectType.Station or ObjectType.Capital)
        {
            ((GcsPhantomHandler)GcsHandlers.Require(GcsHandlerKind.Phantom)).AddPendingHail(reservation.Ship, AnyPhantom, LaunchHailDelay);
        }

        GcsLaunchEvent @event = new(SystemInfo.Get(launched.System));
        SpaceObjects.TerminalInfo terminal = new();

        SpaceObjects.GetTerminalInfo(reservation.Target, reservation.DockPointIndex, terminal);
        @event.DockType = terminal.Type;
        @event.Sender = reservation.Target;
        @event.Receiver = reservation.Ship;
        ContentModule.Current._gcsManager.Handle(@event);
    }

    internal static void PlayerEntered(SystemEnterMessage entered)
    {
        SystemInfo? system = SystemInfo.Get(entered.System);

        if (system != null)
        {
            ContentPlayer player = ContentPlayer.Require(entered.Client);

            system.AddPlayer(player);
            if (player.Ship != null)
            {
                player.Ship.BeingScanned = false;
                player.Ship.ResetThreats();
            }
        }

        ObjectType type = ObjectType.None;

        if (entered.Gate != ObjectId.None && SpaceObjects.GetType(entered.Gate, ref type) && type == ObjectType.AirlockGate)
        {
            DockReservation reservation = new();

            reservation.System = entered.System;
            reservation.Target = entered.Gate;
            reservation.DockPointIndex = 0;
            Player.GetShip(entered.Client, ref reservation.Ship);
            reservation.AtPoint = true;
            ContentModule.Current._dockRequests.AddLast(reservation);
        }
    }

    internal static void PlayerLeft(SystemExitMessage left)
    {
        if (!left.System.IsValid || !ContentPlayer.AnyInSystem(left.System))
        {
            ClearShipQueue();
        }

        SystemInfo? system = SystemInfo.Get(left.System);

        if (system == null)
        {
            return;
        }

        ContentPlayer player = ContentPlayer.Require(left.Client);

        if (player.Ship != null)
        {
            LinkedListNode<DockReservation>? entry = ShipQueue.FindDockEntry(ContentModule.Current._dockRequests, player.Ship.Id);

            if (entry != null && entry.Value.System != left.ToSystem)
            {
                DockRequests.ReleaseDockReservation(entry);
            }
        }
        system.RemovePlayer(player);
    }

    public void MakeLoot(SystemInfo system, ObjectId ship, EquipmentItemVector loot, bool phantom)
    {
        List<EquipmentItem> items = loot.Equip;

        items.SortAsVisualCpp((first, second) => first.GetArchetypeId().CompareTo(second.GetArchetypeId()) < 0);
        for (int index = 0; index < items.Count; index++)
        {
            EquipmentItem equipment = items[index];
            while (index + 1 < items.Count && items[index + 1].GetArchetypeId() == equipment.GetArchetypeId())
            {
                equipment.SetCount(equipment.GetCount() + items[index + 1].GetCount());
                items.RemoveAt(index + 1);
            }
        }

        NpcDirectives? npc = system.FindShip(ship);

        if (npc == null)
        {
            return;
        }

        List<ContentPlayer> players = new();
        float worth = 0.0f;

        system.GetPlayersNear(npc.GetPosition(), LootPlayerRange, players);
        foreach (ContentPlayer? player in players)
        {
            worth += player.GetWorth();
        }

        foreach (EquipmentItem equipment in items)
        {
            int totalWorth = FloatToInt(worth);
            GoodId good = GoodId.None;
            bool commodity = false;

            GameApi.TranslateArchetypeToGood(equipment.GetArchetypeId(), ref good);
            GameApi.IsCommodity(good, ref commodity);

            LootProperties? properties = LootProperties.Find(good);

            if (properties == null)
            {
                properties = commodity ? LootProperties.FindDefaultCommodityLoot() : LootProperties.FindDefaultEquipmentLoot();
            }

            int itemCount = equipment.GetCount();
            int count = 0;

            if (totalWorth >= properties.MinWorth)
            {
                int excess = totalWorth - properties.MinWorth;
                int droppable = 0;

                if (excess > 0)
                {
                    droppable = itemCount;
                    if (properties.WorthMultiplier != 0)
                    {
                        droppable = DoubleToInt(global::System.Math.Floor((itemCount < excess / properties.WorthMultiplier ? itemCount : excess / properties.WorthMultiplier) + 0.5));
                    }
                }

                droppable = properties.MaxDrop < properties.MinDrop + droppable ? properties.MaxDrop : properties.MinDrop + droppable;

                float amount = (itemCount < droppable ? itemCount : droppable) * properties.DropChance;
                int drop = DoubleToInt(global::System.Math.Floor((double)amount));

                if (GameRandom.Chance((float)(amount - global::System.Math.Floor((double)amount))))
                {
                    drop++;
                }
                count = properties.MaxDropLarge < drop ? properties.MaxDropLarge : drop;
            }

            equipment.SetStatus((float)(GameRandom.Fraction() * 0.3f + 0.5));
            equipment.SetCount(count);
        }

        if (phantom && npc.IsNpcShip() && npc.GetAffiliation() != ReputationGroupId.Nomads)
        {
            List<PhantomLoot> phantoms = new();

            PhantomLoot.Get(((NpcShip)npc).GetRank(), phantoms);
            foreach (PhantomLoot? lootType in phantoms)
            {
                if (GameRandom.Chance(lootType.Chance))
                {
                    EquipmentItem equipment = new();

                    equipment.SetArchetypeId(new ArchetypeId(lootType.Nickname.GetId()));
                    equipment.SetCount((int)GameRandom.Range(lootType.MinDrop, lootType.MaxDrop));
                    items.Add(equipment);
                }
            }
        }
    }

    public void PlayerLoot(EquipmentLootMessage message)
    {
        if (ContentPlayer.FindByShip(message.Inflictor) == null)
        {
            message.Item.SetCount(0);
            return;
        }

        EquipmentItemVector loot = new();

        loot.Equip.Add(message.Item.Clone());
        MakeLoot(SystemInfo.Require(message.System), message.Object, loot, false);
        message.Item.CopyFrom(loot.Equip[0]);
    }

    internal const float LootPlayerRange = 5000.0f;

    public void DeactivateLane(ShipRequestMessage request)
    {
        SpaceObjects.ActivateLaneRing(request.Target, false, request.Ship);
    }

    public void RequestLane(LaneRequestMessage request)
    {
        ObjectType type = ObjectType.None;
        SpaceObjects.GetType(request.Target, ref type);

        DockHostResponse response = DockHostResponse.Dock;
        if (type == ObjectType.TradelaneRing)
        {
            ContentPlayer? player = ContentPlayer.FindByShip(request.Ship);
            if (player != null)
            {
                TradeLaneAccess result = player.CheckTradeLane(request.Target, request.NextRing);
                if (result == TradeLaneAccess.Denied || result == TradeLaneAccess.OutsideException)
                {
                    response = DockHostResponse.AccessDenied;
                }
            }

            if (response == DockHostResponse.Dock)
            {
                response = DockHostResponse.ProceedDock;
                GcsDockEvent @event = new(SystemInfo.Get(request.System), request.Target, request.Ship, response);
                ContentModule.Current._gcsManager.Handle(@event);
            }
        }

        SpaceObjects.LaneResponse(request.Ship, response);
        if (response == DockHostResponse.ProceedDock)
        {
            SpaceObjects.ActivateLaneRing(request.Target, true, request.Ship);
        }
    }
}
