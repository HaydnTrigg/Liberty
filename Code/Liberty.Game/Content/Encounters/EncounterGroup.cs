using System.Collections.Generic;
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

    public EncounterSolarMachine? Solars;
    public EncounterShipMachine? Ships;
    public EncounterLootMachine? Loot;
    public ObjectiveList Tasks = new();
    public List<EncounterObjective?> Objectives = new();
    public RandomMission? Mission;
    public EncounterDescriptionReference Description;
    public Vector Position;
    public float Radius;
    public bool DefensiveSpawned;
    public bool BigShipSpawned;
    public bool FriendlySpawned;
    public bool Engaged;
    public int FailureReason;

    public abstract bool AppendParameter(int parameter, FormattedText? text);

    public EncounterGroup(EncounterDescription? description) : base(ContentModule.Current._messageRouter)
    {
        Mission = description!.Mission;
        Description = new EncounterDescriptionReference(description);
        Position = new Vector(0.0f, 0.0f, 0.0f);
        Radius = BattleEncounter.BattleRadius;
        DefensiveSpawned = false;
        BigShipSpawned = false;
        FriendlySpawned = false;
        Engaged = false;
        FailureReason = 0;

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

    public override bool HandleEvent(StateMachineEvent? @event, int state)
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
        return GetState() != EncounterState.Success && GetState() != EncounterState.Failed && GetState() != EncounterState.Done;
    }

    public virtual void OnStart(StateMachineEvent? @event, int state)
    {
        if (state == EncounterState.Start && StateMachineEvents.IsEnterEvent(@event))
        {
            SetState(EncounterState.Wait);
            return;
        }
    }

    public virtual void OnWait(StateMachineEvent? @event, int state)
    {
        if (state == EncounterState.Wait && StateMachineEvents.GetStateMessage(@event, GetState(), EncounterMessageId.EncounterStart) != null)
        {
            SetState(EncounterState.Ready);
            return;
        }
    }

    public virtual void OnReady(StateMachineEvent? @event, int state)
    {
        if (state == EncounterState.Ready && StateMachineEvents.IsEnterEvent(@event))
        {
            SetState(EncounterState.Begin);
            return;
        }
    }

    public virtual uint GetSystem()
    {
        if (Tasks.Count > 0)
        {
            uint system = 0;
            foreach (EncounterObjective? objective in Objectives)
            {
                if (objective!.GetSystem(ref system))
                {
                    return system;
                }
            }
        }
        return Description.Description!.System!.GetId();
    }

    public List<ContentPlayer?> GetPlayers()
    {
        return Mission!.GetPlayers();
    }

    public SortedDictionary<uint, ContentPlayer?> GetPlayerMap()
    {
        return Mission!.GetPlayerMap();
    }

    public virtual bool TestRule(bool forSpeaker, EncounterCommLine? rule, ContentPlayer? player)
    {
        if (forSpeaker)
        {
            switch (rule!.Speaker)
            {
                case EncounterCommReceiver.Base:
                    rule.Sender = 0;
                    rule.CostumeId = Description.Description!.McCostume;
                    rule.Voice = Description.Description.Voice;
                    rule.SenderNameId = 13015;
                    return true;

                case EncounterCommReceiver.BigSolar:
                {
                    EncounterObjectList objects = Solars!.Find(0, EncounterObjectState.Alive, EncounterObjectFlags.None);
                    if (objects.Count == 0)
                    {
                        return false;
                    }
                    rule.Sender = objects[0]!.GetObject();
                    return true;
                }

                case EncounterCommReceiver.BigShip:
                    foreach (EncounterObject? ship in Ships!.Ships)
                    {
                        if (((EncounterShip)ship!).Role == EncounterShipRole.Big)
                        {
                            rule.Sender = ship.GetObject();
                            return true;
                        }
                    }
                    return false;

                case EncounterCommReceiver.DefensiveShip:
                    foreach (EncounterObject? ship in Ships!.Ships)
                    {
                        if (((EncounterShip)ship!).Role == EncounterShipRole.Defensive && ship.State == EncounterObjectState.Alive)
                        {
                            rule.Sender = ship.GetObject();
                            return true;
                        }
                    }
                    return false;

                case EncounterCommReceiver.FriendlyShip:
                    foreach (EncounterObject? ship in Ships!.Ships)
                    {
                        if (ship!.Attitude > ReputationScale.Neutral && ship.State == EncounterObjectState.Alive)
                        {
                            rule.Sender = ship.GetObject();
                            return true;
                        }
                    }
                    return false;
            }
            return false;
        }

        switch (rule!.Audience)
        {
            case EncounterCommReceiver.Player:
                rule.Clients.Add(player!.GetClient());
                return true;

            case EncounterCommReceiver.AllPlayers:
                foreach (ContentPlayer? otherPlayer in GetPlayers())
                {
                    rule.Clients.Add(otherPlayer!.GetClient());
                }
                return true;

            case EncounterCommReceiver.PlayersInSystem:
            case EncounterCommReceiver.PlayersOutOfSystem:
            {
                bool inSystem = rule.Audience == EncounterCommReceiver.PlayersInSystem;
                foreach (ContentPlayer? otherPlayer in GetPlayers())
                {
                    if (otherPlayer!.HasShip() && (otherPlayer.GetSystem()!.GetId() == GetSystem()) == inSystem)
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
                Vector center = player != null ? player.GetShip()!.GetPosition() : Position;
                foreach (ContentPlayer? otherPlayer in GetPlayers())
                {
                    if (otherPlayer!.HasShip())
                    {
                        float distance = (otherPlayer.GetShip()!.GetPosition() - center).MagnitudeSquared();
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

    public void AddObjective(int type, EncounterObjective? objective)
    {
        objective!.ObjectiveKind = type;

        MissionObjective? task = objective.Create(Mission, this);
        task!.UpdateText();
        Objectives.Add(objective);
        Tasks.Add(task);
        UpdateObjectives();
    }

    public void InsertObjective(int type, EncounterObjective? objective, int objectiveIndex)
    {
        objective!.ObjectiveKind = type;

        MissionObjective? task = objective.Create(Mission, this);
        task!.UpdateText();

        int taskIndex = FindTask(Tasks, objectiveIndex);
        Objectives.Insert(objectiveIndex, objective);
        Tasks.Insert(taskIndex, task);
        UpdateObjectives();
    }

    public void RestartObjective(int type)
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

    public void RemoveObjective(int type)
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

    public int FindObjectiveIndex(int type)
    {
        return Objectives.FindIndex(objective => objective!.GetObjectiveKind() == type);
    }

    public EncounterObjective? FindObjective(int type)
    {
        int index = FindObjectiveIndex(type);
        return index < 0 ? null : Objectives[index];
    }

    public bool HasObjective(int type)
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
        List<ContentPlayer?> players = new(GetPlayers());
        foreach (ContentPlayer? player in players)
        {
            if (player!.GetSystemId() == GetSystem())
            {
                UpdatePlayer(player.GetClient());
            }
        }
    }

    public virtual void SendTemporaryObjectives()
    {
        List<ContentPlayer?> players = new(GetPlayers());
        foreach (ContentPlayer? player in players)
        {
            Mission!.GetPlayer(player!.GetClient())!.SendTemporaryObjective();
        }
    }

    public virtual void UpdatePlayer(uint client)
    {
        MissionPlayer? player = Mission!.GetPlayer(client);
        if (player == null)
        {
            return;
        }

        OwnedObjectiveList objectives = player.Objectives;
        ContentPlayer? owner = player.Record;
        bool changed = false;

        int first = 0;
        if (!owner!.HasShip() && first != objectives.Count)
        {
            ++first;
        }
        while (first != objectives.Count && objectives[first]!.GetObjectiveType() == 5)
        {
            ++first;
        }

        int last = first;
        while (last != objectives.Count && objectives[last]!.GetObjectiveType() != 8 && objectives[last]!.GetObjectiveType() != 5)
        {
            ++last;
        }

        if (!EqualObjectives(objectives, first, last, Tasks))
        {
            objectives.DeleteRange(first, last);
            objectives.InsertClones(first, Tasks, Mission);
            changed = true;
        }

        if (owner.GetSystem()!.GetId() != GetSystem())
        {
            return;
        }

        bool pathChanged = false;
        if (owner.HasShip() && owner.GetShip()!.InTradeLane())
        {
            if (!player.InTradeLane)
            {
                player.InTradeLane = true;
                if (objectives.Count > 0)
                {
                    MissionObjective? objective = objectives.Front();
                    if (objective!.GetObjectiveType() == 5 &&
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
                while (pathPointCount < objectives.Count && objectives[pathPointCount]!.GetObjectiveType() == 5)
                {
                    ++pathPointCount;
                }
                if (pathPointCount == 1 && pathPointCount < objectives.Count)
                {
                    objectives[pathPointCount]!.Objective.Changes |= Player.ObjectiveChanges.Queued | Player.ObjectiveChanges.QueueAgain;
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

    public virtual void UpdatePath(MissionPlayer? player, ref bool changed)
    {
        ObjectiveList objectives = player!.Objectives;

        Vector target = default;
        if (Objectives.Count == 0 || !Objectives[0]!.GetPosition(ref target))
        {
            if (objectives.Count > 0)
            {
                DropPathObjectives(objectives, ref changed);
            }
            return;
        }

        EncounterObjective? objective = Objectives[0];
        SystemInfo? system = SystemInfo.Get(GetSystem());
        ContentPlayer? owner = player.Record;
        if (owner!.GetPosition().Equal(new Vector(0.0f, 0.0f, 0.0f), 1.0f))
        {
            return;
        }

        List<GuideWaypoint> waypoints = new();
        RoutePlanning.PlanWaypoints(system, owner.GetPosition(), target, waypoints, 0.1f);

        int firstIds = 0;
        switch (Description.Description!.Kind)
        {
            case 1:
                firstIds = GameRandom.Index(3) + 13063;
                break;
            case 2:
                firstIds = GameRandom.Index(3) + 13060;
                break;
            case 3:
                firstIds = GameRandom.Index(3) + 13066;
                break;
        }

        bool afterFirst = !owner.HasShip() && objectives.Count > 0;

        uint nearestDockObject = 0;
        if (objective!.ObjectiveKind == EncounterObjectiveKind.ReturnLoot)
        {
            global::System.Span<uint> dockObjects = stackalloc uint[32];
            uint dockObjectCount = 0;
            StarSystems.ScanObjects(system!.GetId(), dockObjects, 32, target, 0.0f, DockObjects, ref dockObjectCount);
            nearestDockObject = dockObjects[0];
        }

        changed = Mission!.SetRouteObjectives(system, waypoints, objectives, firstIds, 1, 1, nearestDockObject, (owner.HasShip() ? 0x50 : 0) | 0x0A, 9,
            10, afterFirst);
    }

    public virtual void OnPlayer(ContentPlayer? player)
    {
        EncounterObjectList shipList = Ships!.Find(0, EncounterObjectState.Alive, EncounterObjectFlags.None);
        foreach (EncounterObject? ship in shipList)
        {
            if (ship!.Attitude != NoAttitude)
            {
                Reputations.SetAttitude(ship.Npc!.GetReputation(), player!.GetReputation(), ship.Attitude);
            }
        }

        EncounterObjectList solarList = Solars!.Find(-1, EncounterObjectState.Alive, EncounterObjectFlags.None);
        foreach (EncounterObject? solar in solarList)
        {
            if (solar!.Attitude != NoAttitude)
            {
                Reputations.SetAttitude(((EncounterSolar)solar).Reputation, player!.GetReputation(), solar.Attitude);
            }
        }
    }

    public virtual void OnPlayerShip(uint client)
    {
        OnPlayer(ContentPlayer.Find(client));

        for (int objectiveIndex = 0; objectiveIndex < Objectives.Count; objectiveIndex++)
        {
            if (Objectives[objectiveIndex]!.GetKind() == 3)
            {
                EncounterObjectsObjective objective = (EncounterObjectsObjective)Objectives[objectiveIndex]!;
                uint system = 0;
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

        EncounterObjectList objects = Ships!.Find(0, EncounterObjectState.Alive, EncounterObjectFlags.Target);
        foreach (EncounterObject? encounterObject in objects)
        {
            EncounterObject? ship = Ships.Find(encounterObject!.Object);
            ship!.Flags = EncounterObjectFlags.None;
            foreach (ContentPlayer? player in GetPlayers())
            {
                Player.MarkObject(player!.GetClient(), ship.Object, 0);
            }
        }
    }

    public void StartSolars()
    {
        RemoveObjective(EncounterObjectiveKind.KillBigSolar);
        RemoveObjective(EncounterObjectiveKind.KillOtherSolars);

        EncounterObjectList objects = Solars!.Find(-1, EncounterObjectState.Alive, EncounterObjectFlags.Target);
        foreach (EncounterObject? encounterObject in objects)
        {
            EncounterObject? solar = Solars.Find(encounterObject!.Object);
            solar!.Flags = EncounterObjectFlags.None;
            foreach (ContentPlayer? player in GetPlayers())
            {
                Player.MarkObject(player!.GetClient(), solar.Object, 0);
            }
        }
    }

    public void OnShipGroupDestroyed(uint ship)
    {
        int role = ((EncounterShip)Ships!.Find(ship)!).Role;
        if (role == EncounterShipRole.Big)
        {
            if (Ships.Find(EncounterShipRole.Big, EncounterObjectState.Alive, EncounterObjectFlags.Target).Count == 0)
            {
                RemoveObjective(EncounterObjectiveKind.KillBigShips);
            }
        }
        else if (role == EncounterShipRole.Defensive)
        {
            if (Ships.Find(EncounterShipRole.Defensive, EncounterObjectState.Alive, EncounterObjectFlags.Target).Count == 0)
            {
                RemoveObjective(EncounterObjectiveKind.KillShips);
            }
        }
    }

    public void AddShipObjectives(EncounterObjectList ships, EncounterRuleTable table)
    {
        bool hasTarget = false;
        uint system = Description.Description!.System!.GetId();

        foreach (EncounterObject? encounterObject in ships)
        {
            if (!encounterObject!.Flags.HasFlag(EncounterObjectFlags.Target))
            {
                continue;
            }

            EncounterShip ship = (EncounterShip)encounterObject;
            int type = ship.Role == EncounterShipRole.Defensive ? EncounterObjectiveKind.KillShips : EncounterObjectiveKind.KillBigShips;
            EncounterObjective? objective = FindObjective(type);
            if (objective == null)
            {
                if (table.TryGetValue(type, out EncounterObjective? rule))
                {
                    ((EncounterObjectsObjective)rule!).SetObjects(ships, GetPlayers(), EncounterObjectFlags.Target,
                        system, Position);
                    AddObjective(type, rule);
                }
            }
            else
            {
                EncounterObjectList objects = this.Ships!.Find(ship.Role, EncounterObjectState.Alive, EncounterObjectFlags.Target);
                ((EncounterObjectsObjective)objective).SetObjects(objects, GetPlayers(), EncounterObjectFlags.Target,
                    system, Position);
                RestartObjective(objective.GetObjectiveKind());
            }

            RemoveObjective(EncounterObjectiveKind.DontKillShips);
            hasTarget = true;
            break;
        }

        if (ships.Count > 0 && ships[0]!.Attitude < ReputationScale.Neutral && table.ContainsKey(EncounterObjectiveKind.DontKillShips) && !hasTarget &&
            !HasObjective(EncounterObjectiveKind.DontKillShips) &&
            !HasObjective(EncounterObjectiveKind.KillShips) &&
            !HasObjective(EncounterObjectiveKind.KillBigShips))
        {
            AddObjective(EncounterObjectiveKind.DontKillShips, table[EncounterObjectiveKind.DontKillShips]);
        }
    }

    public virtual void OnShipDestroyed(EncounterObject? ship)
    {
        foreach (EncounterObjectPart part in ship!.Parts)
        {
            part.Loot.Owner = ship.Object;
            SpawnLoot(part);
        }
    }

    public virtual void SpawnLoot(EncounterObjectPart? part)
    {
        SystemInfo? system = Description.Description!.System;
        if (system == null)
        {
            return;
        }

        part!.Loot.System = system.GetId();
        if (part.Kind == EncounterPartKind.CriticalLoot)
        {
            part.Loot.IsMissionLoot = true;
        }
        if (part.CriticalLoot != null)
        {
            part.Loot.Infocard = (uint)(part.CriticalLoot.NameStringId + 330680);
        }

        if (!part.RelativePosition)
        {
            SpaceObjects.CreateLoot(ref part.Id, part.Loot);
        }
        else if ((part.Loot.Owner & 0x3FFFFFFF) != 0)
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
            record.Flags = EncounterObjectFlags.Target;
            if (record.Goal != LootGoal.Destroy)
            {
                SpaceObjects.SetInvulnerability(record.Object, false, true, 1.0f);
            }
            Loot!.Add(record);
        }
    }

    public virtual void SpawnShips(EncounterShipGroup? group, bool mainBattle)
    {
        group!.Spawned = true;

        List<NpcShipInfo> created = new();
        List<EncounterShip> records = new(group.Ships.Count);

        uint systemId = group.System!.GetId();
        Vector formationPosition = default;
        if (!mainBattle)
        {
            SpaceObjects.PositionSelectionType selectionType = (SpaceObjects.PositionSelectionType)3;
            if (!SpaceObjects.GetEmptyPosition(systemId, new Transform(group.Transform.Translation), 350.0f, 50.0f, selectionType, ref formationPosition))
            {
                SpaceObjects.GetEmptyPosition(systemId, new Transform(group.Transform.Translation + new Vector(0.0f, 250.0f, 0.0f)),
                    350.0f, 50.0f, selectionType, ref formationPosition);
            }
        }
        else
        {
            SpaceObjects.PositionSelectionType selectionType = (SpaceObjects.PositionSelectionType)2;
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
            info.CreationType = 1;
            info.Orientation = group.Transform.Orientation;
            info.Controller = Mission!.Id;
            info.Labels.Clear();
            info.Labels.AddRange(spawn.Labels);
            info.Cargo.Clear();
            info.Cargo.AddRange(spawn.Cargo);
            info.Priority = (ShipAi.DirectivePriority)spawn.ObjectListPriority;
            info.HitPoints = spawn.HitPoints;

            ship.State = EncounterObjectState.Alive;
            EncounterObject.CopyParts(ship.Parts, spawn.Parts);
            ship.GroupId = group.GetId();
            ship.Flags = spawn.Flags;
            ship.Attitude = group.Attitude;
            ship.Role = spawn.Role;
            ship.Hostile = npc.Affiliation == Description.Description!.EnemyGroup;

            NpcDirective? stayDirective = NpcDirective.Create(NpcDirectiveType.StayInRange);
            ((NpcStayInRangeDirective)stayDirective).SetTarget(group.Transform.Translation, BattleEncounter.StayRange);
            info.Directives.Add(stayDirective);

            if (index == 0)
            {
                NpcDirective? directive = NpcDirective.Create(NpcDirectiveType.GotoPosition);
                NpcGotoDirective gotoDirective = (NpcGotoDirective)directive;
                gotoDirective.SetTarget(group.Transform.Translation, 500.0f, ContentTime.NotSet, 0, false, false);
                gotoDirective.Operation.FireWeapons = 1;
                info.Directives.Add(directive);
            }
        }

        if (!group.Formation.IsEmpty())
        {
            NpcGroups.FormUpShips(created, Formation.Find(group.Formation.Id), new Transform(formationPosition));
        }

        List<NpcShip?> spawned = new();
        group.System.CreateShips(created, 0, spawned);

        for (int recordIndex = 0; recordIndex < records.Count; recordIndex++)
        {
            EncounterShip record = records[recordIndex];
            NpcShip spawnedShip = spawned[recordIndex]!;
            record.Object = spawnedShip.GetId();
            record.Npc = spawnedShip;

            ShipAi.Personality personality = spawnedShip.GetPersonality()!.Clone();
            float attackRange = 2.0f * BattleEncounter.StayRange;
            personality.Job.FleeSceneThreatStyle = ShipAi.Personality.ToughnessType.Hardest;
            personality.Job.SceneToughnessThreshold = ShipAi.Personality.ToughnessType.Hardest;
            personality.Job.FleeWhenHullDamagedPercent = 0.0f;
            personality.Job.FleeWhenLeaderFleesStyle = false;
            personality.Job.FleeNoWeaponsStyle = false;
            personality.Job.RangeThreshold = 0;
            personality.Job.AttackOrders[0].Type = 0;
            personality.Job.AttackOrders[0].Distance = attackRange;
            personality.Job.AttackOrders[0].Weapons = AttackWeapons.Guns;
            personality.Job.AttackOrders[1].Type = 8;
            personality.Job.AttackOrders[1].Distance = attackRange;
            personality.Job.AttackOrders[1].Weapons = AttackWeapons.All;
            personality.Job.AttackOrders[2].Type = 10;
            personality.Job.AttackOrders[2].Distance = attackRange;
            personality.Job.AttackOrders[2].Weapons = AttackWeapons.All;
            personality.Job.AttackOrders[3].Type = 11;
            personality.Job.AttackOrders[3].Distance = attackRange;
            personality.Job.AttackOrders[3].Weapons = AttackWeapons.All;
            personality.Job.AttackOrders[4].Type = 12;

            ShipAi.SetPersonalityParameters parameters = new();
            parameters.PersonalityValid = true;
            parameters.Personality.CopyFrom(personality);
            parameters.StateGraph = ShipAi.GetStateGraphId(spawnedShip.GetId());
            ShipAi.SubmitState(spawnedShip.GetId(), parameters);

            Ships!.Add(record);
        }

        List<ContentPlayer?> players = GetPlayers();
        foreach (EncounterShip ship in records)
        {
            if (ship.Attitude == NoAttitude)
            {
                continue;
            }

            foreach (ContentPlayer? player in players)
            {
                Reputations.SetAttitude(ship.Npc!.GetReputation(), player!.GetReputation(), ship.Attitude);
            }

            foreach (EncounterObject? other in Ships!.Ships)
            {
                if (other!.State == EncounterObjectState.Alive && other.GetObject() != ship.GetObject() &&
                    other.Attitude != ship.Attitude)
                {
                    Reputations.SetAttitude(ship.Npc!.GetReputation(), other.Npc!.GetReputation(), HostileAttitude);
                    Reputations.SetAttitude(other.Npc.GetReputation(), ship.Npc.GetReputation(), HostileAttitude);
                }
            }
        }

        foreach (NpcShipInfo createdInfo in created)
        {
            createdInfo.Delete();
        }
    }

    public virtual void SpawnSolars(List<EncounterSolarGroup>? groups)
    {
        foreach (EncounterSolarGroup group in groups!)
        {
            SpawnSolar(group);
        }
    }

    public virtual void SpawnSolar(EncounterSolarGroup? group)
    {
        if (Description.Description!.System == null)
        {
            return;
        }

        SpaceObjects.SolarInfo info = new();
        SystemInfo? system = SystemInfo.Get(group!.System);
        info.Nickname = group.Name;
        info.ArchetypeId = group.Archetype;
        info.HitPoints = group.HitPoints;
        info.System = system != null ? system.GetId() : 0;
        info.Position = group.Transform.Translation;
        info.Orientation = group.Transform.Orientation;
        info.Loadout = group.Loadout;
        info.Base = group.Base;
        info.VoiceId = group.Voice;
        info.Visit = VisitFlags.None;

        FormattedText name = new();
        name.BeginMadLib((uint)(group.Solar!.StringId + 329680));
        Reputations.Alloc(ref info.Vibe, name, new FormattedText());

        EncounterSolar solar = new();
        solar.State = EncounterObjectState.Alive;
        EncounterObject.CopyParts(solar.Parts, group.Parts);
        solar.Kind = group.Kind;
        solar.Flags = group.Flags;
        solar.Attitude = group.Attitude;
        solar.Reputation = info.Vibe;
        solar.Hostile = true;
        Reputations.SetAffiliation(info.Vibe, group.Faction);

        if (!SpaceObjects.CreateSolar(ref solar.Object, info))
        {
            return;
        }

        ShipAi.SetPersonalityParameters parameters = new();
        parameters.StateGraph = StateGraphs.GetStateGraph("NOTHING", (StateGraphs.GraphType)0);
        parameters.DirectiveCallback = null;
        parameters.ContentCallback = null;
        if (group.HasPilot)
        {
            parameters.PersonalityValid = true;
            parameters.Personality.CopyFrom(group.Personality);
        }
        ShipAi.SubmitState(solar.Object, parameters);

        if (group.Flags.HasFlag(EncounterObjectFlags.Invincible))
        {
            SpaceObjects.SetInvincible(solar.Object, true, false, 0.0f);
        }

        if (solar.Attitude != NoAttitude)
        {
            foreach (ContentPlayer? player in GetPlayers())
            {
                Reputations.SetAttitude(info.Vibe, player!.GetReputation(), solar.Attitude);
            }
        }

        Solars!.Add(solar);
        system!.AddSolar(solar.Object);
    }

    public const float NoAttitude = -2.0f;
    public const float HostileAttitude = -0.9f;
    public static void CreateEncounter(EncounterDescription? description, ref EncounterGroup? group)
    {
        EncounterGroup? encounter = null;
        if (description!.Kind > 0 && description.Kind <= 3)
        {
            encounter = new BattleEncounter(description);
        }
        group = encounter;
    }
    internal const ObjectType DockObjects = ObjectType.DockingRing | ObjectType.JumpGate | ObjectType.TradelaneRing | ObjectType.Station | ObjectType.AirlockGate | ObjectType.JumpHole | ObjectType.Capital | ObjectType.Mining;

    internal static void DropPathObjectives(ObjectiveList objectives, ref bool changed)
    {
        if (objectives.FrontType() == 5)
        {
            changed = true;
        }
        while (objectives.Count > 0 && objectives.FrontType() == 5)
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
            if (!objectives[first + index]!.IsSameObjective(tasks[index]!))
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
            if (task!.GetObjectiveType() == 5)
            {
                index++;
                break;
            }
        }
        return index;
    }
}
