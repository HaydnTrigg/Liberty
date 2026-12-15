using System.Collections.Generic;
using Liberty.Game.Common.Ai;
using Liberty.Game.Content.Directives;
using Liberty.Game.Content.Missions;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.RandomMissions;
using Liberty.Game.Content.Space;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Players;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.Encounters;

public abstract class EncounterGroup : TriggerGroup, IEncounterTextParameters
{
    protected override void Destruct()
    {
        Description.Delete();
        Tasks.Delete();
        base.Destruct();
    }

    public EncounterSolarMachine Solars;
    public EncounterShipMachine Ships;
    public EncounterLootMachine Loot;
    public ObjectiveList Tasks = new();
    public List<EncounterObjective> Objectives = new();
    public RandomMission Mission;
    public EncounterDescriptionReference Description;
    public Vector Position;
    public float Radius;
    public bool DefensiveSpawned;
    public bool BigShipSpawned;
    public bool FriendlySpawned;
    public bool Engaged;
    public MissionFailureReason FailureReason;

    public abstract bool AppendParameter(EncounterTextParameter parameter, FormattedText text);

    public EncounterGroup(EncounterDescription description) : base(ContentModule.Current.RequiredMessageRouter)
    {
        Mission = description.Mission;
        Description = new EncounterDescriptionReference(description);
        Position = new Vector(0.0f, 0.0f, 0.0f);
        Radius = BattleEncounter.BattleRadius;
        DefensiveSpawned = false;
        BigShipSpawned = false;
        FriendlySpawned = false;
        Engaged = false;
        FailureReason = MissionFailureReason.None;

        if (!GameApi.SinglePlayer())
        {
            ContentModule.Current._battleReturnTime = BattleEncounter.ReturnTimeMultiplayer;
        }

        Solars = new EncounterSolarMachine(GetId());
        IStateMachineGroup.AddStateMachine(this, Solars);
        Ships = new EncounterShipMachine(GetId());
        IStateMachineGroup.AddStateMachine(this, Ships);
        Loot = new EncounterLootMachine(GetId());
        IStateMachineGroup.AddStateMachine(this, Loot);
    }

    public EncounterState State => (EncounterState)GetState();

    public void SetState(EncounterState state) => SetState((int)state);

    public sealed override bool HandleEvent(StateMachineEvent @event, int state) =>
        HandleEvent(@event, (EncounterState)state);

    public virtual bool HandleEvent(StateMachineEvent @event, EncounterState state)
    {
        switch (state)
        {
            case EncounterState.Start:
                OnStart(@event, state);
                break;
            case EncounterState.Wait:
                OnWait(@event, state);
                break;
            case EncounterState.Ready:
                OnReady(@event, state);
                break;
        }
        return false;
    }

    public virtual void CleanUp()
    {
    }

    public virtual bool IsRunning()
    {
        return State is not (EncounterState.Success or EncounterState.Failed or EncounterState.Done);
    }

    public virtual void OnStart(StateMachineEvent @event, EncounterState state)
    {
        if (state == EncounterState.Start && StateMachineEvents.IsEnterEvent(@event))
        {
            SetState(EncounterState.Wait);
            return;
        }
    }

    public virtual void OnWait(StateMachineEvent @event, EncounterState state)
    {
        if (state == EncounterState.Wait && StateMachineEvents.GetStateMessage<EncounterStartMessage>(@event, GetState()) != null)
        {
            SetState(EncounterState.Ready);
            return;
        }
    }

    public virtual void OnReady(StateMachineEvent @event, EncounterState state)
    {
        if (state == EncounterState.Ready && StateMachineEvents.IsEnterEvent(@event))
        {
            SetState(EncounterState.Begin);
            return;
        }
    }

    public virtual SystemId GetSystem()
    {
        if (Tasks.Count > 0)
        {
            SystemId system = SystemId.None;
            foreach (EncounterObjective? objective in Objectives)
            {
                if (objective.GetSystem(ref system))
                {
                    return system;
                }
            }
        }
        return Description.Description.RequiredSystem.GetId();
    }

    public List<ContentPlayer> GetPlayers()
    {
        return Mission.GetPlayers();
    }

    public SortedDictionary<ClientId, ContentPlayer> GetPlayerMap()
    {
        return Mission.GetPlayerMap();
    }

    public virtual bool TestRule(bool forSpeaker, EncounterCommLine rule, ContentPlayer? player)
    {
        if (forSpeaker)
        {
            switch (rule.Speaker)
            {
                case EncounterCommReceiver.Base:
                    rule.Sender = ObjectId.None;
                    rule.CostumeId = Description.Description.McCostume;
                    rule.Voice = Description.Description.Voice;
                    rule.SenderNameId = IdsMissionCommission;
                    return true;

                case EncounterCommReceiver.BigSolar:
                {
                    EncounterObjectList objects = Solars.Find(SolarKind.Big, EncounterObjectState.Alive);
                    if (objects.Count == 0)
                    {
                        return false;
                    }
                    rule.Sender = objects[0].GetObject();
                    return true;
                }

                case EncounterCommReceiver.BigShip:
                    foreach (EncounterObject? ship in Ships.Ships)
                    {
                        if (((EncounterShip)ship).Role == EncounterShipRole.Big)
                        {
                            rule.Sender = ship.GetObject();
                            return true;
                        }
                    }
                    return false;

                case EncounterCommReceiver.DefensiveShip:
                    foreach (EncounterObject? ship in Ships.Ships)
                    {
                        if (((EncounterShip)ship).Role == EncounterShipRole.Defensive && ship.State == EncounterObjectState.Alive)
                        {
                            rule.Sender = ship.GetObject();
                            return true;
                        }
                    }
                    return false;

                case EncounterCommReceiver.FriendlyShip:
                    foreach (EncounterObject? ship in Ships.Ships)
                    {
                        if (ship.Attitude > ReputationScale.Neutral && ship.State == EncounterObjectState.Alive)
                        {
                            rule.Sender = ship.GetObject();
                            return true;
                        }
                    }
                    return false;
            }
            return false;
        }

        switch (rule.Audience)
        {
            case EncounterCommReceiver.Player:
                rule.Clients.Add((player ?? throw new global::System.InvalidOperationException("The rule has no player.")).GetClient());
                return true;

            case EncounterCommReceiver.AllPlayers:
                foreach (ContentPlayer otherPlayer in GetPlayers())
                {
                    rule.Clients.Add(otherPlayer.GetClient());
                }
                return true;

            case EncounterCommReceiver.PlayersInSystem:
            case EncounterCommReceiver.PlayersOutOfSystem:
            {
                bool inSystem = rule.Audience == EncounterCommReceiver.PlayersInSystem;
                foreach (ContentPlayer otherPlayer in GetPlayers())
                {
                    if (otherPlayer.HasShip() && (otherPlayer.RequiredSystem.GetId() == GetSystem()) == inSystem)
                    {
                        rule.Clients.Add(otherPlayer.GetClient());
                    }
                }
                return true;
            }

            case EncounterCommReceiver.PlayersInRange:
            case EncounterCommReceiver.PlayersOutOfRange:
            {
                bool inRange = rule.Audience == EncounterCommReceiver.PlayersInRange;
                Vector center = player != null ? player.RequiredShip.GetPosition() : Position;
                foreach (ContentPlayer otherPlayer in GetPlayers())
                {
                    if (otherPlayer.HasShip())
                    {
                        float distance = (otherPlayer.RequiredShip.GetPosition() - center).MagnitudeSquared();
                        if (inRange ? distance <= BattleEncounter.CommRangeSquared : distance > BattleEncounter.CommRangeSquared)
                        {
                            rule.Clients.Add(otherPlayer.GetClient());
                        }
                    }
                }
                return true;
            }
        }
        return false;
    }

    public void AddObjective(EncounterObjectiveKind type, EncounterObjective objective)
    {
        objective.ObjectiveKind = type;

        MissionObjective task = objective.Create(Mission, this);
        task.UpdateText();
        Objectives.Add(objective);
        Tasks.Add(task);
        UpdateObjectives();
    }

    public void InsertObjective(EncounterObjectiveKind type, EncounterObjective objective, int objectiveIndex)
    {
        objective.ObjectiveKind = type;

        MissionObjective task = objective.Create(Mission, this);
        task.UpdateText();

        int taskIndex = FindTask(Tasks, objectiveIndex);
        Objectives.Insert(objectiveIndex, objective);
        Tasks.Insert(taskIndex, task);
        UpdateObjectives();
    }

    public void RestartObjective(EncounterObjectiveKind type)
    {
        int index = FindObjectiveIndex(type);
        if (index < 0)
        {
            return;
        }

        int taskIndex = FindTask(Tasks, index);
        EncounterObjective? objective = Objectives[index];
        Objectives.RemoveAt(index);
        Tasks.DeleteRange(taskIndex, taskIndex + 1);
        InsertObjective(type, objective, index);
    }

    public void RemoveObjective(EncounterObjectiveKind type)
    {
        int index = FindObjectiveIndex(type);
        if (index < 0)
        {
            return;
        }

        int taskIndex = FindTask(Tasks, index);
        Objectives.RemoveAt(index);
        Tasks.DeleteRange(taskIndex, taskIndex + 1);
        UpdateObjectives();
    }

    public int FindObjectiveIndex(EncounterObjectiveKind type)
    {
        return Objectives.FindIndex(objective => objective.GetObjectiveKind() == type);
    }

    public EncounterObjective? FindObjective(EncounterObjectiveKind type)
    {
        int index = FindObjectiveIndex(type);
        return index < 0 ? null : Objectives[index];
    }

    public bool HasObjective(EncounterObjectiveKind type)
    {
        return FindObjectiveIndex(type) >= 0;
    }

    public bool HasShipObjectives()
    {
        return HasObjective(EncounterObjectiveKind.KillBigShips) ||
            HasObjective(EncounterObjectiveKind.KillBigSolar) ||
            HasObjective(EncounterObjectiveKind.KillShips) ||
            HasObjective(EncounterObjectiveKind.KillOtherSolars);
    }

    public bool HasLootObjectives()
    {
        return HasObjective(EncounterObjectiveKind.DestroyLoot) ||
            HasObjective(EncounterObjectiveKind.TractorLoot) ||
            HasObjective(EncounterObjectiveKind.ReturnLoot) ||
            HasObjective(EncounterObjectiveKind.JettisonLoot);
    }

    public virtual void UpdateObjectives()
    {
        List<ContentPlayer> players = new(GetPlayers());
        foreach (ContentPlayer? player in players)
        {
            if (player.GetSystemId() == GetSystem())
            {
                UpdatePlayer(player.GetClient());
            }
        }
    }

    public virtual void SendTemporaryObjectives()
    {
        List<ContentPlayer> players = new(GetPlayers());
        foreach (ContentPlayer? player in players)
        {
            Mission.RequirePlayer(player.GetClient()).SendTemporaryObjective();
        }
    }

    public virtual void UpdatePlayer(ClientId client)
    {
        MissionPlayer? player = Mission.GetPlayer(client);
        if (player == null)
        {
            return;
        }

        OwnedObjectiveList objectives = player.Objectives;
        ContentPlayer owner = player.RequiredRecord;
        bool changed = false;

        int first = 0;
        if (!owner.HasShip() && first != objectives.Count)
        {
            ++first;
        }
        while (first != objectives.Count && objectives[first].GetObjectiveType() == MissionObjectiveType.Object)
        {
            ++first;
        }

        int last = first;
        while (last != objectives.Count && objectives[last].GetObjectiveType() != MissionObjectiveType.Number && objectives[last].GetObjectiveType() != MissionObjectiveType.Object)
        {
            ++last;
        }

        if (!EqualObjectives(objectives, first, last, Tasks))
        {
            objectives.DeleteRange(first, last);
            objectives.InsertClones(first, Tasks, Mission);
            changed = true;
        }

        if (owner.RequiredSystem.GetId() != GetSystem())
        {
            return;
        }

        bool pathChanged = false;
        if (owner.HasShip() && owner.RequiredShip.InTradeLane())
        {
            if (!player.InTradeLane)
            {
                player.InTradeLane = true;
                if (objectives.Count > 0)
                {
                    MissionObjective objective = objectives[0];
                    if (objective.GetObjectiveType() == MissionObjectiveType.Object &&
                        (owner.GetPosition() - ((ObjectObjective)objective).Marker.Position).MagnitudeSquared() < 1000000.0f)
                    {
                        objectives.DeleteFront();
                        pathChanged = true;
                    }
                }
            }
        }
        else
        {
            player.InTradeLane = false;
            UpdatePath(player, ref pathChanged);
            if (pathChanged)
            {
                int pathPointCount = 0;
                while (pathPointCount < objectives.Count && objectives[pathPointCount].GetObjectiveType() == MissionObjectiveType.Object)
                {
                    ++pathPointCount;
                }
                if (pathPointCount == 1 && pathPointCount < objectives.Count)
                {
                    Player.MissionObjective next = objectives[pathPointCount].Objective;
                    next.State = next.State with { Queued = true, QueueAgain = true };
                }
            }
        }

        bool missionChanged = false;
        if (!GameApi.SinglePlayer())
        {
            Mission.UpdatePlayersLeftObjective(player, ref missionChanged);
        }
        if (changed || pathChanged || missionChanged)
        {
            player.SendObjectives();
        }
    }

    public virtual void UpdatePath(MissionPlayer player, ref bool changed)
    {
        ObjectiveList objectives = player.Objectives;

        Vector target = default;
        if (Objectives.Count == 0 || !Objectives[0].GetPosition(ref target))
        {
            if (objectives.Count > 0)
            {
                DropPathObjectives(objectives, ref changed);
            }
            return;
        }

        EncounterObjective? objective = Objectives[0];
        SystemInfo system = SystemInfo.Require(GetSystem());
        ContentPlayer owner = player.RequiredRecord;
        if (owner.GetPosition().Equal(new Vector(0.0f, 0.0f, 0.0f), 1.0f))
        {
            return;
        }

        List<GuideWaypoint> waypoints = new();
        RoutePlanning.PlanWaypoints(system, owner.GetPosition(), target, waypoints, 0.1f);

        StringId firstIds = StringId.None;
        switch (Description.Description.Kind)
        {
            case EncounterKind.DestroySolars:
                firstIds = IdsDestroySolarsRouteFirst + (uint)GameRandom.Index(RouteTexts);
                break;
            case EncounterKind.AssassinateShip:
                firstIds = IdsAssassinateShipRouteFirst + (uint)GameRandom.Index(RouteTexts);
                break;
            case EncounterKind.AssassinateSolar:
                firstIds = IdsAssassinateSolarRouteFirst + (uint)GameRandom.Index(RouteTexts);
                break;
        }

        bool afterFirst = !owner.HasShip() && objectives.Count > 0;

        ObjectId nearestDockObject = ObjectId.None;
        if (objective.ObjectiveKind == EncounterObjectiveKind.ReturnLoot)
        {
            const int MaxObjects = 32;
            global::System.Span<ObjectId> dockObjects = stackalloc ObjectId[MaxObjects];
            uint dockObjectCount = 0;
            StarSystems.ScanObjects(system.GetId(), dockObjects, MaxObjects, target, 0.0f, ObjectTypeSet.Dockable, ref dockObjectCount);
            nearestDockObject = dockObjects[0];
        }

        ObjectiveState firstState = new() { Kind = ObjectiveKind.Step, Queued = owner.HasShip(), QueueAgain = owner.HasShip() };
        changed = Mission.SetRouteObjectives(system, waypoints, objectives, firstIds, FormattedStringIds.IdsSpace,
            FormattedStringIds.IdsSpace, nearestDockObject, firstState,
            new() { Kind = ObjectiveKind.Hidden }, new() { Kind = ObjectiveKind.Step }, afterFirst);
    }

    public virtual void OnPlayer(ContentPlayer player)
    {
        EncounterObjectList shipList = Ships.Find(null, EncounterObjectState.Alive);
        foreach (EncounterObject ship in shipList)
        {
            if (ship.Attitude != NoAttitude)
            {
                Reputations.SetAttitude(ship.Npc.GetReputation(), player.GetReputation(), ship.Attitude);
            }
        }

        EncounterObjectList solarList = Solars.Find(SolarKind.None, EncounterObjectState.Alive);
        foreach (EncounterObject? solar in solarList)
        {
            if (solar.Attitude != NoAttitude)
            {
                Reputations.SetAttitude(((EncounterSolar)solar).Reputation, player.GetReputation(), solar.Attitude);
            }
        }
    }

    public virtual void OnPlayerShip(ClientId client)
    {
        OnPlayer(ContentPlayer.Require(client));

        for (int objectiveIndex = 0; objectiveIndex < Objectives.Count; objectiveIndex++)
        {
            if (Objectives[objectiveIndex].GetKind() == EncounterObjectiveClass.Objects)
            {
                EncounterObjectsObjective objective = (EncounterObjectsObjective)Objectives[objectiveIndex];
                SystemId system = SystemId.None;
                Vector position = default;
                objective.GetSystem(ref system);
                objective.GetPosition(ref position);
                objective.SetObjectIds(objective.MarkedObjectIds, GetPlayers(), system, position);
                RestartObjective(objective.ObjectiveKind);
            }
        }
        UpdateObjectives();
    }

    public void StartMainBattle()
    {
        RemoveObjective(EncounterObjectiveKind.KillShips);
        RemoveObjective(EncounterObjectiveKind.KillBigShips);

        EncounterObjectList objects = Ships.Find(null, EncounterObjectState.Alive, targetsOnly: true);
        foreach (EncounterObject? encounterObject in objects)
        {
            EncounterObject ship = Ships.Get(encounterObject.Object);
            ship.IsTarget = false;
            foreach (ContentPlayer? player in GetPlayers())
            {
                Player.MarkObject(player.GetClient(), ship.Object, false);
            }
        }
    }

    public void StartSolars()
    {
        RemoveObjective(EncounterObjectiveKind.KillBigSolar);
        RemoveObjective(EncounterObjectiveKind.KillOtherSolars);

        EncounterObjectList objects = Solars.Find(SolarKind.None, EncounterObjectState.Alive, targetsOnly: true);
        foreach (EncounterObject? encounterObject in objects)
        {
            EncounterObject solar = Solars.Get(encounterObject.Object);
            solar.IsTarget = false;
            foreach (ContentPlayer? player in GetPlayers())
            {
                Player.MarkObject(player.GetClient(), solar.Object, false);
            }
        }
    }

    public void OnShipGroupDestroyed(ObjectId ship)
    {
        EncounterShipRole role = ((EncounterShip)Ships.Get(ship)).Role;
        if (role == EncounterShipRole.Big)
        {
            if (Ships.Find(EncounterShipRole.Big, EncounterObjectState.Alive, targetsOnly: true).Count == 0)
            {
                RemoveObjective(EncounterObjectiveKind.KillBigShips);
            }
        }
        else if (role == EncounterShipRole.Defensive)
        {
            if (Ships.Find(EncounterShipRole.Defensive, EncounterObjectState.Alive, targetsOnly: true).Count == 0)
            {
                RemoveObjective(EncounterObjectiveKind.KillShips);
            }
        }
    }

    public void AddShipObjectives(EncounterObjectList ships, EncounterRuleTable table)
    {
        bool hasTarget = false;
        SystemId system = Description.Description.RequiredSystem.GetId();

        foreach (EncounterObject? encounterObject in ships)
        {
            if (!encounterObject.IsTarget)
            {
                continue;
            }

            EncounterShip ship = (EncounterShip)encounterObject;
            EncounterObjectiveKind type = ship.Role == EncounterShipRole.Defensive ? EncounterObjectiveKind.KillShips : EncounterObjectiveKind.KillBigShips;
            EncounterObjective? objective = FindObjective(type);
            if (objective == null)
            {
                if (table.ContainsKey(type))
                {
                    EncounterObjective rule = table.Require(type);
                    ((EncounterObjectsObjective)rule).SetObjects(ships, GetPlayers(), system, Position);
                    AddObjective(type, rule);
                }
            }
            else
            {
                EncounterObjectList objects = this.Ships.Find(ship.Role, EncounterObjectState.Alive, targetsOnly: true);
                ((EncounterObjectsObjective)objective).SetObjects(objects, GetPlayers(), system, Position);
                RestartObjective(objective.GetObjectiveKind());
            }

            RemoveObjective(EncounterObjectiveKind.DontKillShips);
            hasTarget = true;
            break;
        }

        if (ships.Count > 0 && ships[0].Attitude < ReputationScale.Neutral && table.ContainsKey(EncounterObjectiveKind.DontKillShips) && !hasTarget &&
            !HasObjective(EncounterObjectiveKind.DontKillShips) &&
            !HasObjective(EncounterObjectiveKind.KillShips) &&
            !HasObjective(EncounterObjectiveKind.KillBigShips))
        {
            AddObjective(EncounterObjectiveKind.DontKillShips, table.Require(EncounterObjectiveKind.DontKillShips));
        }
    }

    public virtual void OnShipDestroyed(EncounterObject ship)
    {
        foreach (EncounterObjectPart part in ship.Parts)
        {
            part.Loot.Owner = ship.Object;
            SpawnLoot(part);
        }
    }

    public virtual void SpawnLoot(EncounterObjectPart part)
    {
        if (Description.Description.System is not { } system)
        {
            return;
        }

        part.Loot.System = system.GetId();
        if (part.Kind == EncounterPartKind.CriticalLoot)
        {
            part.Loot.IsMissionLoot = true;
        }
        if (part.CriticalLoot != null)
        {
            part.Loot.Infocard = FormattedStringIds.IdsLoot + (uint)part.CriticalLoot.DescriptionIndex;
        }

        if (!part.RelativePosition)
        {
            SpaceObjects.CreateLoot(ref part.Id, part.Loot);
        }
        else if (part.Loot.Owner.IsValid)
        {
            Vector position = default;
            Matrix3 orientation = default;
            Vector velocity = default;
            Vector angularVelocity = default;
            SpaceObjects.GetLocation(part.Loot.Owner, ref position, ref orientation);
            SpaceObjects.GetMotion(part.Loot.Owner, ref velocity, ref angularVelocity);
            part.Loot.Position = position + part.RelativeOffset;
            part.Loot.Velocity = velocity;
            part.Loot.AngularVelocity = angularVelocity;
            part.Loot.Orientation = Matrix3.Identity;
            SpaceObjects.CreateLoot(ref part.Id, part.Loot);
        }

        EncounterLoot record = new();
        record.Object = part.Id;
        record.Owner = part.Loot.Owner;
        record.Count = (int)part.Loot.Count;
        record.Goal = part.Goal;
        record.Kind = part.Kind;
        if (record.Kind == EncounterPartKind.CriticalLoot)
        {
            record.IsTarget = true;
            if (record.Goal != LootGoal.Destroy)
            {
                SpaceObjects.SetInvulnerability(record.Object, false, true, 1.0f);
            }
            Loot.Add(record);
        }
    }

    public virtual void SpawnShips(EncounterShipGroup group, bool mainBattle)
    {
        group.Spawned = true;

        List<NpcShipInfo> created = new();
        List<EncounterShip> records = new(group.Ships.Count);

        SystemId systemId = group.System.GetId();
        Vector formationPosition = default;
        if (!mainBattle)
        {
            SpaceObjects.PositionSelectionType selectionType = SpaceObjects.PositionSelectionType.Box;
            if (!SpaceObjects.GetEmptyPosition(systemId, new Transform(group.Transform.Translation), 350.0f, 50.0f, selectionType, ref formationPosition))
            {
                SpaceObjects.GetEmptyPosition(systemId, new Transform(group.Transform.Translation + new Vector(0.0f, 250.0f, 0.0f)),
                    350.0f, 50.0f, selectionType, ref formationPosition);
            }
        }
        else
        {
            SpaceObjects.PositionSelectionType selectionType = SpaceObjects.PositionSelectionType.CircleXZ;
            if (!SpaceObjects.GetEmptyPosition(systemId, new Transform(group.Transform.Translation), 2625.0f, 1000.0f, selectionType,
                ref formationPosition))
            {
                SpaceObjects.GetEmptyPosition(systemId, new Transform(group.Transform.Translation + new Vector(0.0f, 150.0f, 0.0f)),
                    2625.0f, 250.0f, selectionType, ref formationPosition);
            }
        }

        for (int index = 0; index < group.Ships.Count; index++)
        {
            EncounterShipSpawn spawn = group.Ships[index];
            NpcShipInfo info = new();
            created.Add(info);
            EncounterShip ship = new();
            records.Add(ship);

            SpaceNpc npc = spawn.Npc;

            NpcReputationInfo name = new();
            if (spawn.Name != null)
            {
                name.CopyFrom(spawn.Name);
                info.Reputation.Release();
                NpcReputation.Create(name, ref info.Reputation.Object);
            }
            else if (spawn.RandomName)
            {
                NpcNames.PickGender(npc.Affiliation, name);
                NpcNames.Create(npc.Affiliation, new NpcNameInfo(), name, true);
                info.Reputation.Release();
                NpcReputation.Create(name, ref info.Reputation.Object);
            }
            else
            {
                info.Reputation.Release();
                NpcReputation.Create(npc, ref info.Reputation.Object);
            }

            info.Nickname = spawn.Nickname;
            NpcShipInfo.SetArchetype(info, npc.NpcShipArchetype.Id);
            NpcShipInfo.PickLooks(npc.Affiliation, name.Gender, info);
            info.CreationType = NpcCreationType.Encounter;
            info.Orientation = group.Transform.Orientation;
            info.Controller = Mission.Id;
            info.Labels.Clear();
            info.Labels.AddRange(spawn.Labels);
            info.Cargo.Clear();
            info.Cargo.AddRange(spawn.Cargo);
            info.Priority = spawn.ObjectListPriority;
            info.HitPoints = spawn.HitPoints;

            ship.State = EncounterObjectState.Alive;
            EncounterObject.CopyParts(ship.Parts, spawn.Parts);
            ship.GroupId = group.GetId();
            ship.IsTarget = spawn.IsTarget;
            ship.Attitude = group.Attitude;
            ship.Role = spawn.Role;
            ship.Hostile = npc.Affiliation == Description.Description.EnemyGroup;

            NpcStayInRangeDirective stayDirective = new();
            stayDirective.SetTarget(group.Transform.Translation, BattleEncounter.StayRange);
            info.Directives.Add(stayDirective);

            if (index == 0)
            {
                NpcGotoPositionDirective gotoDirective = new();
                gotoDirective.SetTarget(group.Transform.Translation, 500.0f, ContentTime.NotSet, ObjectId.None, false, false);
                gotoDirective.Operation.FireWeapons = ShipAi.DirectivePriority.MayFight;
                info.Directives.Add(gotoDirective);
            }
        }

        if (!group.Formation.IsEmpty())
        {
            NpcGroups.FormUpShips(created, Formation.Require(group.Formation.Id), new Transform(formationPosition));
        }

        List<NpcShip> spawned = new();
        group.System.CreateShips(created, ObjectId.None, spawned);

        for (int recordIndex = 0; recordIndex < records.Count; recordIndex++)
        {
            EncounterShip record = records[recordIndex];
            NpcShip spawnedShip = spawned[recordIndex];
            record.Object = spawnedShip.GetId();
            record.Npc = spawnedShip;

            ShipAi.Personality personality = spawnedShip.GetPersonality().Clone();
            float attackRange = 2.0f * BattleEncounter.StayRange;
            personality.Job.FleeSceneThreatStyle = ShipAi.Personality.ToughnessType.Hardest;
            personality.Job.SceneToughnessThreshold = ShipAi.Personality.ToughnessType.Hardest;
            personality.Job.FleeWhenHullDamagedPercent = 0.0f;
            personality.Job.FleeWhenLeaderFleesStyle = false;
            personality.Job.FleeNoWeaponsStyle = false;
            personality.Job.RangeThreshold = 0;
            personality.Job.AttackOrders[0].Type = AttackTarget.Fighter;
            personality.Job.AttackOrders[0].Distance = attackRange;
            personality.Job.AttackOrders[0].Weapons = new AttackWeapons { Guns = true };
            personality.Job.AttackOrders[1].Type = AttackTarget.WeaponsPlatform;
            personality.Job.AttackOrders[1].Distance = attackRange;
            personality.Job.AttackOrders[1].Weapons = AttackWeapons.All;
            personality.Job.AttackOrders[2].Type = AttackTarget.Solar;
            personality.Job.AttackOrders[2].Distance = attackRange;
            personality.Job.AttackOrders[2].Weapons = AttackWeapons.All;
            personality.Job.AttackOrders[3].Type = AttackTarget.Anything;
            personality.Job.AttackOrders[3].Distance = attackRange;
            personality.Job.AttackOrders[3].Weapons = AttackWeapons.All;
            personality.Job.AttackOrders[4].Type = AttackTarget.End;

            ShipAi.SetPersonalityParameters parameters = new();
            parameters.PersonalityValid = true;
            parameters.Personality.CopyFrom(personality);
            parameters.StateGraph = ShipAi.GetStateGraphId(spawnedShip.GetId());
            ShipAi.SubmitState(spawnedShip.GetId(), parameters);

            Ships.Add(record);
        }

        List<ContentPlayer> players = GetPlayers();
        foreach (EncounterShip ship in records)
        {
            if (ship.Attitude == NoAttitude)
            {
                continue;
            }

            foreach (ContentPlayer? player in players)
            {
                Reputations.SetAttitude(ship.Npc.GetReputation(), player.GetReputation(), ship.Attitude);
            }

            foreach (EncounterObject other in Ships.Ships)
            {
                if (other.State == EncounterObjectState.Alive && other.GetObject() != ship.GetObject() &&
                    other.Attitude != ship.Attitude)
                {
                    Reputations.SetAttitude(ship.Npc.GetReputation(), other.Npc.GetReputation(), HostileAttitude);
                    Reputations.SetAttitude(other.Npc.GetReputation(), ship.Npc.GetReputation(), HostileAttitude);
                }
            }
        }

        foreach (NpcShipInfo createdInfo in created)
        {
            createdInfo.Delete();
        }
    }

    public virtual void SpawnSolars(List<EncounterSolarGroup> groups)
    {
        foreach (EncounterSolarGroup group in groups)
        {
            SpawnSolar(group);
        }
    }

    public virtual void SpawnSolar(EncounterSolarGroup group)
    {
        if (Description.Description.System == null)
        {
            return;
        }

        SpaceObjects.SolarInfo info = new();
        SystemInfo? system = SystemInfo.Get(group.System);
        info.Nickname = group.Name;
        info.ArchetypeId = group.Archetype;
        info.HitPoints = group.HitPoints;
        info.System = system != null ? system.GetId() : SystemId.None;
        info.Position = group.Transform.Translation;
        info.Orientation = group.Transform.Orientation;
        info.Loadout = group.Loadout;
        info.Base = group.Base;
        info.VoiceId = group.Voice;
        info.Visit = default;

        FormattedText name = new();
        name.BeginMadLib(FormattedStringIds.IdsInstallations + (uint)group.Solar.DescriptionIndex);
        Reputations.Alloc(ref info.Vibe, name, new FormattedText());

        EncounterSolar solar = new();
        solar.State = EncounterObjectState.Alive;
        EncounterObject.CopyParts(solar.Parts, group.Parts);
        solar.Kind = group.Kind;
        solar.IsTarget = group.IsTarget;
        solar.Attitude = group.Attitude;
        solar.Reputation = info.Vibe;
        solar.Hostile = true;
        Reputations.SetAffiliation(info.Vibe, group.Faction);

        if (!SpaceObjects.CreateSolar(ref solar.Object, info))
        {
            return;
        }

        ShipAi.SetPersonalityParameters parameters = new();
        parameters.StateGraph = StateGraphs.GetStateGraph("NOTHING", StateGraphs.GraphType.Leader);
        parameters.DirectiveCallback = null;
        parameters.ContentCallback = null;
        if (group.HasPilot)
        {
            parameters.PersonalityValid = true;
            parameters.Personality.CopyFrom(group.Personality);
        }
        ShipAi.SubmitState(solar.Object, parameters);

        if (solar.Attitude != NoAttitude)
        {
            foreach (ContentPlayer? player in GetPlayers())
            {
                Reputations.SetAttitude(info.Vibe, player.GetReputation(), solar.Attitude);
            }
        }

        Solars.Add(solar);
        SystemInfo.Require(group.System).AddSolar(solar.Object);
    }

    public const float NoAttitude = -2.0f;
    public const float HostileAttitude = -0.9f;
    public static EncounterGroup CreateEncounter(EncounterDescription description)
    {
        return new BattleEncounter(description);
    }
    internal static void DropPathObjectives(ObjectiveList objectives, ref bool changed)
    {
        if (objectives.FrontType() == MissionObjectiveType.Object)
        {
            changed = true;
        }
        while (objectives.Count > 0 && objectives.FrontType() == MissionObjectiveType.Object)
        {
            objectives.DeleteFront();
        }
    }

    internal static bool EqualObjectives(ObjectiveList objectives, int first, int last, ObjectiveList tasks)
    {
        if (last - first != tasks.Count)
        {
            return false;
        }
        for (int index = 0; index < tasks.Count; index++)
        {
            if (!objectives[first + index].IsSameObjective(tasks[index]))
            {
                return false;
            }
        }
        return true;
    }

    internal static int FindTask(ObjectiveList tasks, int index)
    {
        foreach (MissionObjective? task in tasks)
        {
            if (task.GetObjectiveType() == MissionObjectiveType.Object)
            {
                index++;
                break;
            }
        }
        return index;
    }

    private const StringId IdsDestroySolarsRouteFirst = (StringId)13063;

    private const StringId IdsAssassinateShipRouteFirst = (StringId)13060;

    private const StringId IdsAssassinateSolarRouteFirst = (StringId)13066;

    private const int RouteTexts = 3;

    private const StringId IdsMissionCommission = (StringId)13015;
}
