using System.Collections.Generic;
using Liberty.Game.Content.Bases;
using Liberty.Game.Content.Comms;
using Liberty.Game.Content.Directives;
using Liberty.Game.Content.MetaBehaviors;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.Space;
using Liberty.Game.Server.Players;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.Encounters;

public class BattleEncounter : EncounterGroup
{
    public BattleEncounter(EncounterDescription description) : base(description)
    {
        PlayersLeftTime = -1.0f;
        this.DescriptionReference = new EncounterDescriptionReference(description);
    }

    public float PlayersLeftTime;
    public EncounterDescriptionReference DescriptionReference;

    protected override void Destruct()
    {
        DescriptionReference.Delete();
        base.Destruct();
    }

    public const float BattleRadius = 3500.0f;
    public const float OuterRadius = 9500.0f;
    public const float CommRangeSquared = 1.0e8f;
    public const float AlertRange = 10000.0f;
    public const float SolarSpawnRange = 7500.0f;
    public const float ShipSpawnRange = 2500.0f;
    public const float StayRange = 2000.0f;
    public const float ReturnTimeMultiplayer = 45.0f;
    public const float EndDelay = 5.0f;
    public const float EndFlagsTime = 120.0f;

    private TriggerMessage? GetTrigger(StateMachineEvent @event, BattleTrigger id)
    {
        TriggerMessage? trigger = StateMachineEvents.GetStateMessage<TriggerMessage>(@event, GetState());
        if (trigger == null || trigger.Trigger != id)
        {
            return null;
        }
        if (trigger.Last)
        {
            RemoveTrigger(trigger.GetSender());
        }
        return trigger;
    }

    private ContentPlayer? GetTriggerPlayer(TriggerMessage trigger)
    {
        return ContentPlayer.FindByShip(trigger.Ship);
    }

    private bool ClearForEnd()
    {
        if (Objectives.Count > 0 &&
            (Objectives.Count != 1 || !HasObjective(EncounterObjectiveKind.ReturnToBattle)))
        {
            return false;
        }
        if (Objectives.Count == 1)
        {
            RemoveObjective(EncounterObjectiveKind.ReturnToBattle);
            PlayersLeftTime = -1.0f;
        }
        return true;
    }

    private void GoToMainBattle(EncounterCommEvent commEvent)
    {
        DescriptionReference.AsBattle().Spawner.StartConditions(commEvent, this, null);
        DescriptionReference.AsBattle().PreBattle.Table.Require(EncounterObjectiveKind.GuideToMainFromPre).SetTarget(DescriptionReference.AsBattle().RequiredSystem.GetId(), EncounterObjective.MarkerValue,
            DescriptionReference.AsBattle().MainPosition());
        InsertObjective(EncounterObjectiveKind.GuideToMainBattle, DescriptionReference.AsBattle().PreBattle.Table.Require(EncounterObjectiveKind.GuideToMainFromPre),
            0);
        SetState(EncounterState.ToMainBattle);
    }

    private void DropLoot(EncounterLoot loot)
    {
        EncounterDropLootMessage drop = new() { Object = loot.GetObject(), Ship = ContentPlayer.Require(loot.CarrierClient).GetShipId() };
        SendImmediateMessage(drop, Loot.GetId());
    }

    public override bool HandleEvent(StateMachineEvent @event, EncounterState state)
    {
        switch (state)
        {
            case EncounterState.Any:
                return OnAnyState(@event);
            case EncounterState.Start:
                OnStart(@event, state);
                break;
            case EncounterState.Wait:
                OnWait(@event, state);
                break;
            case EncounterState.Ready:
                OnReady(@event, state);
                break;
            case EncounterState.Begin:
                return OnBegin(@event);
            case EncounterState.ToPreBattle:
                return OnToPreBattle(@event);
            case EncounterState.PreBattle:
                return OnPreBattle(@event);
            case EncounterState.ToMainBattle:
                return OnToMainBattle(@event);
            case EncounterState.MainBattle:
                return OnMainBattle(@event);
            case EncounterState.Loot:
                return OnLoot(@event);
            case EncounterState.Success:
            case EncounterState.Failed:
            case EncounterState.Done:
                return OnEnd(@event, state);
        }
        return false;
    }

    private bool OnAnyState(StateMachineEvent @event)
    {
        if (StateMachineEvents.GetControllerMessage<HeartbeatMessage>(@event) != null)
        {
            UpdateObjectives();
            return true;
        }

        EncounterRuleMessage? message = StateMachineEvents.GetStateMessage<EncounterRuleMessage>(@event, GetState());
        if (message != null)
        {
            GcsCopyableSequence rule = message.Rule;
            if (rule.IsValid())
            {
                ContentModule.Current._gcsManager.AddSequence(rule);
            }
            return true;
        }

        PlayerLaunchedMessage? launched =
            StateMachineEvents.GetControllerMessage<PlayerLaunchedMessage>(@event);
        if (launched != null)
        {
            OnPlayerEntered(launched.Client, launched.System);
            return true;
        }

        SystemEnterMessage? entered =
            StateMachineEvents.GetControllerMessage<SystemEnterMessage>(@event);
        if (entered != null)
        {
            OnPlayerEntered(entered.Client, entered.System);
            return true;
        }

        GroupMemberAddedMessage? joined = StateMachineEvents.GetControllerMessage<GroupMemberAddedMessage>(@event);
        if (joined != null)
        {
            SortedDictionary<ClientId, ContentPlayer> players = GetPlayerMap();
            if (players.ContainsKey(joined.Client))
            {
                OnPlayerShip(joined.Client);
            }
            return true;
        }

        EncounterEventMessage? encounterEvent = StateMachineEvents.GetStateMessage<EncounterEventMessage>(@event, GetState());
        if (encounterEvent != null)
        {
            SortedDictionary<ClientId, ContentPlayer> players = GetPlayerMap();
            if (players.TryGetValue(encounterEvent.Client, out ContentPlayer? player))
            {
                List<ContentPlayer> groupPlayers = new();
                groupPlayers.Add(player);
                OnPlayersChanged(groupPlayers);
            }
            return true;
        }

        CharacterLoadedMessage? loadData =
            StateMachineEvents.GetControllerMessage<CharacterLoadedMessage>(@event);
        if (loadData != null)
        {
            SortedDictionary<ClientId, ContentPlayer> players = GetPlayerMap();
            if (players.TryGetValue(loadData.Client, out ContentPlayer? player))
            {
                OnPlayer(player);
            }
            return true;
        }

        DockedMessage? docked = StateMachineEvents.GetControllerMessage<DockedMessage>(@event);
        if (docked != null)
        {
            if (GameApi.SinglePlayer() && Engaged)
            {
                ContentPlayer? player = ContentPlayer.FindByShip(docked.Ship);
                if (player != null)
                {
                    SortedDictionary<ClientId, ContentPlayer> players = GetPlayerMap();
                    if (players.ContainsKey(player.GetClient()))
                    {
                        FailureReason = MissionFailureReason.DockedDuringBattle;
                        SetState(EncounterState.Failed);
                    }
                }
            }
            return true;
        }

        EncounterLootCreatedMessage? lootCreated = StateMachineEvents.GetStateMessage<EncounterLootCreatedMessage>(@event, GetState());
        if (lootCreated != null)
        {
            EncounterLoot loot = (EncounterLoot)Loot.Get(lootCreated.Object);
            if (loot.Kind == EncounterPartKind.CriticalLoot)
            {
                StartMainBattle();
                StartSolars();
                SetState(EncounterState.Loot);

                EncounterObjectiveKind type;
                switch (loot.Goal)
                {
                    case LootGoal.Destroy:
                        type = EncounterObjectiveKind.DestroyLoot;
                        break;
                    case LootGoal.Tractor:
                    case LootGoal.Return:
                        type = EncounterObjectiveKind.TractorLoot;
                        break;
                    default:
                        return true;
                }

                Vector position = default;
                Matrix3 orientation = default;
                SystemId lootSystem = SystemId.None;
                SpaceObjects.GetLocation(loot.GetObject(), ref position, ref orientation);
                SpaceObjects.GetSystem(loot.Object, ref lootSystem);

                EncounterObjective? objective = FindObjective(type);
                if (objective != null)
                {
                    EncounterObjectList objects = Loot.Find(loot.Goal, EncounterPartKind.CriticalLoot, ObjectId.None, EncounterObjectState.Alive, ClientId.All);
                    ((EncounterObjectsObjective)objective).SetObjects(objects, GetPlayers(), lootSystem, position);
                    RestartObjective(objective.GetObjectiveKind());
                }
                else
                {
                    EncounterObjectList objects = new();
                    objects.Add(loot);
                    ((EncounterObjectsObjective)DescriptionReference.AsBattle().Spawner.Table.Require(type)).SetObjects(objects, GetPlayers(),
                        lootSystem, position);
                    AddObjective(type, DescriptionReference.AsBattle().Spawner.Table.Require(type));
                }
            }
            return true;
        }

        ObjectDestroyedMessage? kill =
            StateMachineEvents.GetControllerMessage<ObjectDestroyedMessage>(@event);
        if (kill != null)
        {
            SortedDictionary<ClientId, ContentPlayer> players = GetPlayerMap();
            bool found = players.TryGetValue(kill.OwnerPlayer, out ContentPlayer? player);
            if (found)
            {
                Vector offset = kill.Position - Position;
                if (offset.Y * offset.Y + offset.Z * offset.Z + offset.X * offset.X < 1.0e8f && Mission.DecrementPlayersLeft() <= 0)
                {
                    DescriptionReference.AsBattle().Spawner.StartConditions(EncounterCommEvent.GlobalFailOther, this, player);
                    FailureReason = GameApi.SinglePlayer() ? MissionFailureReason.PlayerDied : MissionFailureReason.GroupLivesExhausted;
                    SetState(EncounterState.Failed);
                }
            }
            return true;
        }

        SystemId system = DescriptionReference.AsBattle().RequiredSystem.GetId();

        TriggerMessage? trigger = GetTrigger(@event, BattleTrigger.PlayersLeft);
        if (trigger != null)
        {
            PlayersLeftTime = (float)GameSupport.GetGameTime();
            DescriptionReference.AsBattle().Spawner.StartConditions(EncounterCommEvent.LeftCombatArea, this, GetTriggerPlayer(trigger));

            EncounterTimedObjective objective = new();
            objective.StringId = DescriptionReference.AsBattle().Spawner.Table.Require(EncounterObjectiveKind.ReturnToBattle).StringId;
            objective.SetTarget(FloatToInt(ContentModule.Current._battleReturnTime), system, EncounterObjective.MarkerValue, Position);
            InsertObjective(EncounterObjectiveKind.ReturnToBattle, objective, 0);

            AddTrigger(new PlayerNearTrigger(BattleTrigger.PlayersBack, GetId(), system, Position, Radius - 250.0f,
                GetPlayers()));
            AddTrigger(new TimerTrigger(BattleTrigger.GiveUp, GetId(), ContentModule.Current._battleReturnTime));

            EncounterReturnTimeMessage update = new();
            SendDelayedMessageToSelf(update, ReturnTimeInterval, SmMessageScope.AnyState, 0);
            return true;
        }

        TriggerMessage? playersBack = GetTrigger(@event, BattleTrigger.PlayersBack);
        if (playersBack != null)
        {
            DescriptionReference.AsBattle().Spawner.StartConditions(EncounterCommEvent.ReenteredCombatArea, this, GetTriggerPlayer(playersBack));
            SendTemporaryObjectives();

            EncounterObjective? objective = FindObjective(EncounterObjectiveKind.ReturnToBattle);
            if (objective != null)
            {
                RemoveObjective(EncounterObjectiveKind.ReturnToBattle);
                objective.Delete();
            }

            AddStateTrigger(new PlayerFarTrigger(BattleTrigger.PlayersLeft, GetId(), system, Position, Radius + 250.0f,
                GetPlayers()));
            PlayersLeftTime = -1.0f;
            return true;
        }

        TriggerMessage? giveUp = GetTrigger(@event, BattleTrigger.GiveUp);
        if (giveUp != null)
        {
            if (PlayersLeftTime != -1.0f && GameSupport.GetTimeDifference(PlayersLeftTime, GameSupport.GetGameTime()) >= ContentModule.Current._battleReturnTime - 1.0f)
            {
                DescriptionReference.AsBattle().Spawner.StartConditions(EncounterCommEvent.GlobalFailCombatRange, this, GetTriggerPlayer(giveUp));
                FailureReason = GameApi.SinglePlayer() ? MissionFailureReason.RanFromBattle : MissionFailureReason.GroupRanFromBattle;
                SetState(EncounterState.Failed);
                PlayersLeftTime = -1.0f;
            }
            return true;
        }

        if (StateMachineEvents.GetStateMessage<EncounterReturnTimeMessage>(@event, GetState()) != null)
        {
            if (PlayersLeftTime == -1.0f)
            {
                return true;
            }

            EncounterObjective? objective = FindObjective(EncounterObjectiveKind.ReturnToBattle);
            if (objective == null)
            {
                return true;
            }
            int elapsed = DoubleToInt(GameSupport.GetTimeDifference(PlayersLeftTime, GameSupport.GetGameTime()));
            RemoveObjective(EncounterObjectiveKind.ReturnToBattle);

            float secondsLeft = ContentModule.Current._battleReturnTime - elapsed;
            if (secondsLeft > 0.0f)
            {
                ((EncounterTimedObjective)objective).SetTarget(FloatToInt(secondsLeft), system, EncounterObjective.MarkerValue,
                    Position);
                InsertObjective(EncounterObjectiveKind.ReturnToBattle, objective, 0);

                EncounterReturnTimeMessage update = new();
                SendDelayedMessageToSelf(update, ReturnTimeInterval, SmMessageScope.AnyState, 0);
            }
            else
            {
                objective.Delete();
            }
            return true;
        }

        EncounterShipDestroyedMessage? shipDestroyed = StateMachineEvents.GetStateMessage<EncounterShipDestroyedMessage>(@event, GetState());
        if (shipDestroyed != null)
        {
            OnShipDestroyed(Ships.Get(shipDestroyed.Object));
            return true;
        }

        return false;
    }

    private bool OnBegin(StateMachineEvent @event)
    {
        if (!StateMachineEvents.IsEnterEvent(@event))
        {
            return false;
        }

        EncounterStartedMessage started = new();
        SendImmediateMessage(started, Mission.GetId());

        SystemId system = DescriptionReference.AsBattle().RequiredSystem.GetId();
        if (DescriptionReference.AsBattle().PreBattle.Active)
        {
            DescriptionReference.AsBattle().Spawner.Table.Require(EncounterObjectiveKind.GuideToPreBattle).SetTarget(system, EncounterObjective.MarkerValue, DescriptionReference.AsBattle().PreBattle.Position);
            AddObjective(EncounterObjectiveKind.GuideToPreBattle, DescriptionReference.AsBattle().Spawner.Table.Require(EncounterObjectiveKind.GuideToPreBattle));
            SetState(EncounterState.ToPreBattle);
        }
        else
        {
            DescriptionReference.AsBattle().Spawner.Table.Require(EncounterObjectiveKind.GuideToMainBattle).SetTarget(system, EncounterObjective.MarkerValue, DescriptionReference.AsBattle().MainPosition());
            AddObjective(EncounterObjectiveKind.GuideToMainBattle, DescriptionReference.AsBattle().Spawner.Table.Require(EncounterObjectiveKind.GuideToMainBattle));
            SetState(EncounterState.ToMainBattle);
        }
        Radius = BattleRadius;

        foreach (ContentPlayer player in GetPlayers())
        {
            if (player.HasShip())
            {
                OnPlayerEntered(player.GetClient(), player.RequiredSystem.GetId());
            }
        }
        return true;
    }

    private bool OnToPreBattle(StateMachineEvent @event)
    {
        SystemId system = DescriptionReference.AsBattle().RequiredSystem.GetId();

        if (StateMachineEvents.IsEnterEvent(@event))
        {
            Position = DescriptionReference.AsBattle().PreBattle.Position;
            AddStateTrigger(new PlayerNearTrigger(BattleTrigger.PreBattleNear, GetId(), system, DescriptionReference.AsBattle().PreBattle.Position,
                ShipSpawnRange, GetPlayers()));
            AddStateTrigger(new PlayerNearTrigger(BattleTrigger.PreBattleAlert, GetId(), system, DescriptionReference.AsBattle().PreBattle.Position,
                AlertRange, GetPlayers()));
            return true;
        }

        if (GetTrigger(@event, BattleTrigger.PreBattleAlert) != null)
        {
            SpacePop.AddEncounterZone(DescriptionReference.AsBattle().RequiredSystem.GetId(), DescriptionReference.AsBattle().PreBattle.Position, AlertRange);
            Engaged = true;
            return true;
        }

        TriggerMessage? trigger = GetTrigger(@event, BattleTrigger.PreBattleNear);
        if (trigger != null)
        {
            DescriptionReference.AsBattle().Spawner.StartConditions(EncounterCommEvent.PlayerInPreBattleSpawnRange, this, GetTriggerPlayer(trigger));
            RemoveObjective(EncounterObjectiveKind.GuideToPreBattle);
            SetState(EncounterState.PreBattle);
            return true;
        }

        return false;
    }

    private bool OnPreBattle(StateMachineEvent @event)
    {
        PreBattleSpawner battle = DescriptionReference.AsBattle().PreBattle;

        if (StateMachineEvents.IsEnterEvent(@event))
        {
            AddStateTrigger(new PlayerFarTrigger(BattleTrigger.PlayersLeft, GetId(), DescriptionReference.AsBattle().RequiredSystem.GetId(), battle.Position,
                Radius + 250.0f, GetPlayers()));

            if (battle.Groups.Count != 0)
            {
                SpawnGroup(battle.Groups[0].GetId(), battle, BattleTrigger.PreBattleSpawn);
                for (int groupIndex = 1; groupIndex < battle.Groups.Count; groupIndex++)
                {
                    EncounterShipGroup group = battle.Groups[groupIndex];
                    if (group.SpawnKind == ShipGroupSpawnKind.AfterStart)
                    {
                        EncounterSpawnGroupMessage spawn = new() { Group = group.GetId() };
                        SendDelayedMessageToSelf(spawn, (float)group.SpawnValue, SmMessageScope.CurrentState, 0);
                    }
                }
            }

            switch (battle.EndKind)
            {
                case PreBattleEnd.Time:
                    AddStateTrigger(new TimerTrigger(BattleTrigger.PreBattleEnd, GetId(), (float)battle.EndValue));
                    break;
                case PreBattleEnd.ShipCount:
                    AddStateTrigger(new ShipCountTrigger(BattleTrigger.PreBattleEnd, GetId(), Ships.Ships, battle.EndValue));
                    break;
                case PreBattleEnd.BigShipHealth:
                    AddStateTrigger(new ShipHealthTrigger(BattleTrigger.PreBattleEnd, GetId(), Ships.Ships, battle.EndValue,
                        EncounterShipRole.Big));
                    break;
            }
            return true;
        }

        if (GetTrigger(@event, BattleTrigger.PreBattleEnd) != null)
        {
            if (!battle.Groups.HasWaiting())
            {
                if (Ships.Find(null, EncounterObjectState.Alive).Count > 0)
                {
                    GoToMainBattle(EncounterCommEvent.SuccessNotKilledAllGoingToMain);
                }
                else if (DescriptionReference.AsBattle().MainBattle.Groups.HasWaiting())
                {
                    GoToMainBattle(EncounterCommEvent.SuccessKilledAllGoingToMain);
                }
                else
                {
                    SetState(EncounterState.Success);
                }
            }
            return true;
        }

        TriggerMessage? trigger = GetTrigger(@event, BattleTrigger.PreBattleSpawn);
        if (trigger != null)
        {
            if (battle.Groups.HasWaiting() || HasShipObjectives())
            {
                SpawnGroup(trigger.Group, battle, BattleTrigger.PreBattleSpawn);
            }
            return true;
        }

        EncounterSpawnGroupMessage? message = StateMachineEvents.GetStateMessage<EncounterSpawnGroupMessage>(@event, GetState());
        if (message != null)
        {
            SpawnGroup(message.Group, battle, BattleTrigger.PreBattleSpawn);
            return true;
        }

        if (StateMachineEvents.GetStateMessage<EncounterShipGroupDestroyedMessage>(@event, GetState()) != null)
        {
            return true;
        }

        EncounterShipLastDestroyedMessage? lastShipDestroyed = StateMachineEvents.GetStateMessage<EncounterShipLastDestroyedMessage>(@event, GetState());
        if (lastShipDestroyed != null)
        {
            OnShipGroupDestroyed(lastShipDestroyed.Object);
            if (!battle.Groups.HasWaiting() && ClearForEnd())
            {
                if (DescriptionReference.AsBattle().MainBattle.Groups.HasWaiting())
                {
                    DescriptionReference.AsBattle().Spawner.StartConditions(EncounterCommEvent.SuccessKilledAllGoingToMain, this, null);
                    AddObjective(EncounterObjectiveKind.GuideToMainBattle, battle.Table.Require(EncounterObjectiveKind.GuideToMainFromPre));
                    SetState(EncounterState.ToMainBattle);
                }
                else
                {
                    SetState(EncounterState.Success);
                }
            }
            return true;
        }

        if (StateMachineEvents.IsExitEvent(@event))
        {
            if ((EncounterState)GetNextState() == EncounterState.ToMainBattle)
            {
                Radius = OuterRadius;

                NpcStayInRangeDirective stay = new();
                stay.SetTarget(DescriptionReference.AsBattle().MainPosition(), StayRange);

                NpcGotoPositionDirective directive = new();
                directive.SetTarget(DescriptionReference.AsBattle().MainPosition(), 750.0f, ContentTime.NotSet, ObjectId.None, false, true);

                EncounterObjectList objects = Ships.Find(null, EncounterObjectState.Alive);
                foreach (EncounterObject? ship in objects)
                {
                    NpcDirectives npc = ship.Npc;
                    NpcGroups.BreakFormation(npc);
                    npc.CancelDirectives();
                    npc.AddDirective(stay);
                    npc.AddDirective(directive);
                    npc.RestartDirectives();
                }
            }
            return true;
        }

        return false;
    }

    private bool OnToMainBattle(StateMachineEvent @event)
    {
        SystemId system = DescriptionReference.AsBattle().RequiredSystem.GetId();

        if (StateMachineEvents.IsEnterEvent(@event))
        {
            Vector target = DescriptionReference.AsBattle().MainPosition();
            Vector oldCenter = Position;
            foreach (EncounterObjective? objective in Objectives)
            {
                Vector position = default;
                if (objective.GetPosition(ref position) && position.Equal(oldCenter, 1.0f))
                {
                    objective.SetPosition(target);
                }
            }
            Position = target;

            if (DescriptionReference.AsBattle().PreBattle.Active)
            {
                AddStateTrigger(new PlayerFarTrigger(BattleTrigger.PlayersLeft, GetId(), system, DescriptionReference.AsBattle().MainPosition(),
                    Radius + 250.0f, GetPlayers()));
            }
            AddStateTrigger(new PlayerNearTrigger(BattleTrigger.MainBattleApproach, GetId(), system, DescriptionReference.AsBattle().MainPosition(),
                SolarSpawnRange, GetPlayers()));
            AddStateTrigger(new PlayerNearTrigger(BattleTrigger.MainBattleAlert, GetId(), system, DescriptionReference.AsBattle().MainPosition(),
                AlertRange, GetPlayers()));
            return true;
        }

        EncounterShipLastDestroyedMessage? message = StateMachineEvents.GetStateMessage<EncounterShipLastDestroyedMessage>(@event, GetState());
        if (message != null)
        {
            OnShipGroupDestroyed(message.Object);
            if (!DescriptionReference.AsBattle().MainBattle.Groups.HasWaiting() && !HasShipObjectives() && !HasLootObjectives())
            {
                SetState(EncounterState.Success);
            }
            return true;
        }

        EncounterSolarDestroyedMessage? solarDestroyed = StateMachineEvents.GetStateMessage<EncounterSolarDestroyedMessage>(@event, GetState());
        if (solarDestroyed != null)
        {
            EncounterSolar solar = (EncounterSolar)
                Solars.Get(solarDestroyed.Object);
            if (Solars.Find(solar.Kind, EncounterObjectState.Alive, targetsOnly: true).Count > 0)
            {
                return true;
            }
            switch (solar.Kind)
            {
                case SolarKind.Big:
                    RemoveObjective(EncounterObjectiveKind.KillBigSolar);
                    break;
                case SolarKind.Defensive:
                    RemoveObjective(EncounterObjectiveKind.KillOtherSolars);
                    break;
            }
            if (Solars.Find(SolarKind.None, EncounterObjectState.Alive, targetsOnly: true).Count > 0)
            {
                return true;
            }
            if (Objectives.Count == 1 && HasObjective(EncounterObjectiveKind.DontKillShips))
            {
                RemoveObjective(EncounterObjectiveKind.DontKillShips);
            }
            if (!DescriptionReference.AsBattle().MainBattle.Groups.HasWaiting() && !HasLootObjectives() && !HasShipObjectives())
            {
                if (HasObjective(EncounterObjectiveKind.ReturnToBattle))
                {
                    RemoveObjective(EncounterObjectiveKind.ReturnToBattle);
                    PlayersLeftTime = -1.0f;
                }
                SetState(EncounterState.Success);
            }
            return true;
        }

        TriggerMessage? trigger = GetTrigger(@event, BattleTrigger.MainBattleApproach);
        if (trigger != null)
        {
            DescriptionReference.AsBattle().Spawner.StartConditions(EncounterCommEvent.PlayerInMainBattleSolarSpawnRange, this, GetTriggerPlayer(trigger));
            SpawnSolars(DescriptionReference.AsBattle().MainSolars.Groups);
            AddStateTrigger(new PlayerNearTrigger(BattleTrigger.MainBattleClose, GetId(), system, DescriptionReference.AsBattle().MainPosition(),
                ShipSpawnRange, GetPlayers()));
            return true;
        }

        if (GetTrigger(@event, BattleTrigger.MainBattleAlert) != null)
        {
            SpacePop.AddEncounterZone(DescriptionReference.AsBattle().RequiredSystem.GetId(), DescriptionReference.AsBattle().MainPosition(), AlertRange);
            Engaged = true;
            return true;
        }

        TriggerMessage? mainBattleClose = GetTrigger(@event, BattleTrigger.MainBattleClose);
        if (mainBattleClose != null)
        {
            DescriptionReference.AsBattle().Spawner.StartConditions(EncounterCommEvent.PlayerInMainBattleShipSpawnRange, this, GetTriggerPlayer(mainBattleClose));
            SetState(EncounterState.MainBattle);
            return true;
        }

        if (StateMachineEvents.IsExitEvent(@event))
        {
            RemoveObjective(EncounterObjectiveKind.GuideToMainBattle);
            return true;
        }

        return false;
    }

    private bool OnMainBattle(StateMachineEvent @event)
    {
        BattleShipSpawner battle = DescriptionReference.AsBattle().MainBattle;
        SystemId system = DescriptionReference.AsBattle().RequiredSystem.GetId();

        if (StateMachineEvents.IsEnterEvent(@event))
        {
            Radius = BattleRadius;

            EncounterObjectList defensiveSolars = Solars.Find(SolarKind.Defensive, EncounterObjectState.Alive, targetsOnly: true);
            if (defensiveSolars.Count > 0)
            {
                EncounterObjective objective = DescriptionReference.AsBattle().MainSolars.Table.Require(EncounterObjectiveKind.KillOtherSolars);
                ((EncounterObjectsObjective)objective).SetObjects(defensiveSolars, GetPlayers(), system, Position);
                AddObjective(EncounterObjectiveKind.KillOtherSolars, objective);
            }

            EncounterObjectList bigSolars = Solars.Find(SolarKind.Big, EncounterObjectState.Alive, targetsOnly: true);
            if (bigSolars.Count > 0)
            {
                EncounterObjective objective = DescriptionReference.AsBattle().MainSolars.Table.Require(EncounterObjectiveKind.KillBigSolar);
                ((EncounterObjectsObjective)objective).SetObjects(bigSolars, GetPlayers(), system, Position);
                AddObjective(EncounterObjectiveKind.KillBigSolar, objective);
            }

            if (battle.Groups.Count != 0)
            {
                if (battle.Groups[0].SpawnKind != ShipGroupSpawnKind.AfterStart)
                {
                    SpawnGroup(battle.Groups[0].GetId(), battle, BattleTrigger.MainBattleSpawn);
                }
                foreach (EncounterShipGroup group in battle.Groups)
                {
                    if (group.SpawnKind == ShipGroupSpawnKind.AfterStart)
                    {
                        EncounterSpawnGroupMessage spawn = new() { Group = group.GetId() };
                        SendDelayedMessageToSelf(spawn, (float)group.SpawnValue, SmMessageScope.CurrentState, 0);
                    }
                }
            }

            AddStateTrigger(new PlayerFarTrigger(BattleTrigger.PlayersLeft, GetId(), system, DescriptionReference.AsBattle().MainPosition(),
                Radius + 250.0f, GetPlayers()));
            return true;
        }

        TriggerMessage? trigger = GetTrigger(@event, BattleTrigger.MainBattleSpawn);
        if (trigger != null)
        {
            if (battle.Groups.HasWaiting() || HasShipObjectives())
            {
                SpawnGroup(trigger.Group, battle, BattleTrigger.MainBattleSpawn);
            }
            return true;
        }

        EncounterSpawnGroupMessage? message = StateMachineEvents.GetStateMessage<EncounterSpawnGroupMessage>(@event, GetState());
        if (message != null)
        {
            SpawnGroup(message.Group, battle, BattleTrigger.MainBattleSpawn);
            return true;
        }

        EncounterShipLastDestroyedMessage? lastShipDestroyed = StateMachineEvents.GetStateMessage<EncounterShipLastDestroyedMessage>(@event, GetState());
        if (lastShipDestroyed != null)
        {
            OnShipGroupDestroyed(lastShipDestroyed.Object);
            if (!battle.Groups.HasWaiting() && ClearForEnd())
            {
                SetState(EncounterState.Success);
            }
            return true;
        }

        EncounterSolarDestroyedMessage? solarDestroyed = StateMachineEvents.GetStateMessage<EncounterSolarDestroyedMessage>(@event, GetState());
        if (solarDestroyed != null)
        {
            EncounterSolar solar = (EncounterSolar)
                Solars.Get(solarDestroyed.Object);
            if (Solars.Find(solar.Kind, EncounterObjectState.Alive, targetsOnly: true).Count == 0)
            {
                switch (solar.Kind)
                {
                    case SolarKind.Big:
                        RemoveObjective(EncounterObjectiveKind.KillBigSolar);
                        break;
                    case SolarKind.Defensive:
                        RemoveObjective(EncounterObjectiveKind.KillOtherSolars);
                        break;
                }
                if (Objectives.Count == 1 && HasObjective(EncounterObjectiveKind.DontKillShips))
                {
                    RemoveObjective(EncounterObjectiveKind.DontKillShips);
                }
                if (!battle.Groups.HasWaiting() && ClearForEnd())
                {
                    SetState(EncounterState.Success);
                }
            }
            return true;
        }

        return false;
    }

    private bool OnLoot(StateMachineEvent @event)
    {
        if (StateMachineEvents.IsEnterEvent(@event) || StateMachineEvents.GetControllerMessage<DockedMessage>(@event) != null)
        {
            return true;
        }

        EncounterEventMessage? message = StateMachineEvents.GetStateMessage<EncounterEventMessage>(@event, GetState());
        if (message != null)
        {
            ClientId client = message.Client;
            SortedDictionary<ClientId, ContentPlayer> players = GetPlayerMap();
            if (players.TryGetValue(client, out ContentPlayer? player) && player.HasShip())
            {
                EncounterObjectList objects = Loot.Find(null, EncounterPartKind.CriticalLoot, ObjectId.None, EncounterObjectState.Carried, client);
                if (objects.Count > 0)
                {
                    DropLoot((EncounterLoot)objects[0]);
                }
            }
            return false;
        }

        EncounterLootTractoredMessage? tractored = StateMachineEvents.GetStateMessage<EncounterLootTractoredMessage>(@event, GetState());
        if (tractored != null)
        {
            EncounterLoot loot = (EncounterLoot)Loot.Get(tractored.Object);
            switch (loot.Goal)
            {
                case LootGoal.Destroy:
                    DropLoot(loot);
                    break;

                case LootGoal.Return:
                {
                    ContentPlayer player = ContentPlayer.RequireByShip(tractored.Ship);
                    SortedDictionary<ClientId, ContentPlayer> players = GetPlayerMap();
                    if (!players.ContainsKey(player.GetClient()))
                    {
                        DropLoot(loot);
                        break;
                    }

                    RemoveObjective(EncounterObjectiveKind.TractorLoot);

                    ContentPlayer owner = ContentPlayer.Require(loot.CarrierClient);
                    BaseInfo @base = BaseInfo.Require(DescriptionReference.AsBattle().OfferBase);
                    Vector from = owner.RequiredShip.GetPosition();
                    ObjectId dock = @base.FindDockObject(ref from);

                    Vector position = default;
                    Matrix3 orientation = default;
                    SpaceObjects.GetLocation(dock, ref position, ref orientation);

                    List<ObjectId> ids = [dock];
                    EncounterObjective objective = DescriptionReference.AsBattle().Spawner.Table.Require(EncounterObjectiveKind.ReturnLoot);
                    ((EncounterObjectsObjective)objective).SetObjectIds(ids, GetPlayers(),
                        @base.GetSystem().GetId(), position);
                    AddObjective(EncounterObjectiveKind.ReturnLoot, objective);
                    break;
                }

                case LootGoal.Tractor:
                {
                    ContentPlayer player = ContentPlayer.RequireByShip(tractored.Ship);
                    SortedDictionary<ClientId, ContentPlayer> players = GetPlayerMap();
                    if (players.ContainsKey(player.GetClient()))
                    {
                        RemoveObjective(EncounterObjectiveKind.TractorLoot);
                        SetState(EncounterState.Success);
                    }
                    else
                    {
                        DropLoot(loot);
                    }
                    break;
                }
            }
            return true;
        }

        EncounterLootDroppedMessage? lootDropped = StateMachineEvents.GetStateMessage<EncounterLootDroppedMessage>(@event, GetState());
        if (lootDropped != null)
        {
            EncounterLoot loot = (EncounterLoot)Loot.Get(lootDropped.Object);
            if (loot.Goal != LootGoal.Destroy && loot.Goal != LootGoal.Tractor && loot.Goal != LootGoal.Return)
            {
                return true;
            }

            Vector position = default;
            Matrix3 orientation = default;
            SystemId system = SystemId.None;
            SpaceObjects.GetLocation(loot.Object, ref position, ref orientation);
            SpaceObjects.GetSystem(loot.GetObject(), ref system);

            if (loot.Goal == LootGoal.Return)
            {
                RemoveObjective(EncounterObjectiveKind.ReturnLoot);
                RemoveObjective(EncounterObjectiveKind.TractorLoot);

                EncounterObjectList objects = new();
                objects.Add(loot);
                EncounterObjective objective = DescriptionReference.AsBattle().Spawner.Table.Require(EncounterObjectiveKind.TractorLoot);
                ((EncounterObjectsObjective)objective).SetObjects(objects, GetPlayers(), system, position);
                AddObjective(EncounterObjectiveKind.TractorLoot, objective);
            }
            else
            {
                EncounterObjectiveKind type = loot.Goal == LootGoal.Destroy ? EncounterObjectiveKind.DestroyLoot : EncounterObjectiveKind.TractorLoot;
                EncounterObjective? found = FindObjective(type);
                if (found == null)
                {
                    return true;
                }
                EncounterObjectList objects = Loot.Find(loot.Goal, EncounterPartKind.CriticalLoot, ObjectId.None, EncounterObjectState.Alive, ClientId.All);
                EncounterObjectsObjective objective = (EncounterObjectsObjective)found;
                objective.SetObjects(objects, GetPlayers(), system, position);
                RestartObjective(objective.GetObjectiveKind());
            }
            return true;
        }

        EncounterLootDestroyedMessage? destroyed = StateMachineEvents.GetStateMessage<EncounterLootDestroyedMessage>(@event, GetState());
        if (destroyed != null)
        {
            switch (((EncounterLoot)Loot.Get(destroyed.Object)).Goal)
            {
                case LootGoal.Destroy:
                    RemoveObjective(EncounterObjectiveKind.DestroyLoot);
                    SetState(EncounterState.Success);
                    break;
                case LootGoal.Tractor:
                    RemoveObjective(EncounterObjectiveKind.TractorLoot);
                    DescriptionReference.AsBattle().Spawner.StartConditions(EncounterCommEvent.GlobalFailDestroyedCriticalLoot, this,
                        ContentPlayer.FindByShip(destroyed.Ship));
                    FailureReason = MissionFailureReason.CargoDestroyed;
                    SetState(EncounterState.Failed);
                    break;
                case LootGoal.Return:
                    RemoveObjective(EncounterObjectiveKind.TractorLoot);
                    DescriptionReference.AsBattle().Spawner.StartConditions(EncounterCommEvent.GlobalFailDestroyedCriticalLoot, this,
                        ContentPlayer.FindByShip(destroyed.Ship));
                    FailureReason = MissionFailureReason.EscapePodDestroyed;
                    SetState(EncounterState.Failed);
                    break;
            }
            return true;
        }

        EncounterLootVanishedMessage? lootVanished = StateMachineEvents.GetStateMessage<EncounterLootVanishedMessage>(@event, GetState());
        if (lootVanished != null)
        {
            switch (((EncounterLoot)Loot.Get(lootVanished.Object)).Goal)
            {
                case LootGoal.Destroy:
                    FailureReason = MissionFailureReason.DestroyTargetAbandoned;
                    break;
                case LootGoal.Tractor:
                    FailureReason = MissionFailureReason.TractorTargetAbandoned;
                    break;
                case LootGoal.Return:
                    FailureReason = MissionFailureReason.EscapePodAbandoned;
                    break;
            }
            SetState(EncounterState.Failed);
            return true;
        }

        ObjectDestroyedMessage? kill =
            StateMachineEvents.GetControllerMessage<ObjectDestroyedMessage>(@event);
        if (kill != null)
        {
            SortedDictionary<ClientId, ContentPlayer> players = GetPlayerMap();
            if (players.ContainsKey(kill.OwnerPlayer))
            {
                EncounterObjectList objects = Loot.Find(null, EncounterPartKind.CriticalLoot, ObjectId.None, null, ClientId.All);
                EncounterLoot? loot = objects.Count == 0 ? null : (EncounterLoot?)objects[0];
                if (loot != null && loot.State == EncounterObjectState.Carried && loot.CarrierClient == kill.OwnerPlayer)
                {
                    FailureReason = MissionFailureReason.EscapePodDestroyedInTransit;
                    SetState(EncounterState.Failed);
                }
            }
            return false;
        }

        EncounterLootDockedMessage? docked = StateMachineEvents.GetStateMessage<EncounterLootDockedMessage>(@event, GetState());
        if (docked != null)
        {
            if (((EncounterLoot)Loot.Get(docked.Object)).Goal != LootGoal.Return)
            {
                return true;
            }
            if (docked.Target == DescriptionReference.AsBattle().OfferBase)
            {
                RemoveObjective(EncounterObjectiveKind.ReturnLoot);
                SetState(EncounterState.Success);
                return true;
            }
            FailureReason = MissionFailureReason.EscapePodAtWrongBase;
            SetState(EncounterState.Failed);
            return true;
        }

        return false;
    }

    private bool OnEnd(StateMachineEvent @event, EncounterState state)
    {
        if (StateMachineEvents.IsEnterEvent(@event))
        {
            if (state == EncounterState.Done)
            {
                CleanUp();
                return true;
            }

            if (state == EncounterState.Success)
            {
                DescriptionReference.AsBattle().Spawner.StartConditions(EncounterCommEvent.GlobalSuccess, this, null);
            }
            TimeoutStateMessage timeout = new();
            SendDelayedMessageToSelf(timeout, EndDelay, SmMessageScope.CurrentState, 0);
            return true;
        }

        if (state != EncounterState.Done && StateMachineEvents.GetStateMessage<TimeoutStateMessage>(@event, GetState()) != null)
        {
            uint receiver = Mission.GetId();
            if (state == EncounterState.Success)
            {
                OnTimeout();

                EncounterDoneMessage done = new();
                SendDelayedMessage(done, 0.001f, receiver);
            }
            else
            {
                EncounterTimerMessage failed = new() { Value = FailureReason };
                SendDelayedMessage(failed, 0.001f, receiver);
            }
            SetState(EncounterState.Done);
            return true;
        }

        if (GetTrigger(@event, BattleTrigger.PlayersBack) != null)
        {
            return true;
        }

        return false;
    }

    public override void CleanUp()
    {
        if (DescriptionReference.AsBattle().PreBattle.Active)
        {
            SpacePop.RemoveEncounterZone(DescriptionReference.AsBattle().RequiredSystem.GetId(), DescriptionReference.AsBattle().PreBattle.Position, AlertRange);
        }
        SpacePop.RemoveEncounterZone(DescriptionReference.AsBattle().RequiredSystem.GetId(), DescriptionReference.AsBattle().MainPosition(), AlertRange);

        EncounterObjectList shipList = Ships.Find(null, EncounterObjectState.Alive);
        ShipAi.SetZoneBehaviorParameters parameters = new();
        parameters.Mode = ZoneMode.Clear;
        foreach (EncounterObject? ship in shipList)
        {
            NpcShip npc = ship.Npc;
            npc.SetDespawnTime(24.0f);
            ShipAi.SubmitState(npc.GetId(), parameters);
            if (!NpcDirectives.IsFollower(npc))
            {
                MetaBehaviorParameters behavior = new(MetaBehaviorType.Wander, npc);
                npc.SetBehavior(behavior, true);
            }
        }

        EncounterObjectList solarList = Solars.Find(SolarKind.None, EncounterObjectState.Alive);
        foreach (EncounterObject? solar in solarList)
        {
            DescriptionReference.AsBattle().RequiredSystem.SetFarSolar(solar.GetObject(), true);
        }

        EncounterObjectList lootList = Loot.Find(null, null, ObjectId.None, EncounterObjectState.Alive, ClientId.All);
        foreach (EncounterObject? encounterObject in lootList)
        {
            if (((EncounterLoot)encounterObject).Kind != EncounterPartKind.CriticalLoot)
            {
                SpaceObjects.SetInvincible(encounterObject.GetObject(), false, true, 0.0f);
            }
            else
            {
                SpaceObjects.Destroy(encounterObject.GetObject(), DestroyType.Vanish);
            }
        }

        OnPlayersChanged(GetPlayers());
    }

    public virtual void OnPlayersChanged(List<ContentPlayer> players)
    {
        EncounterObjectList shipList = Ships.Find(null, EncounterObjectState.Alive);
        foreach (EncounterObject ship in shipList)
        {
            foreach (ContentPlayer? player in players)
            {
                Player.MarkObject(player.GetClient(), ship.Npc.GetId(), false);
            }
        }

        EncounterObjectList solarList = Solars.Find(SolarKind.None, EncounterObjectState.Alive);
        foreach (EncounterObject? solar in solarList)
        {
            foreach (ContentPlayer? player in players)
            {
                Player.MarkObject(player.GetClient(), solar.GetObject(), false);
            }
        }

        EncounterObjectList lootList = Loot.Find(null, null, ObjectId.None, EncounterObjectState.Alive, ClientId.All);
        foreach (EncounterObject? item in lootList)
        {
            foreach (ContentPlayer? player in players)
            {
                Player.MarkObject(player.GetClient(), item.GetObject(), false);
            }
        }

        foreach (ContentPlayer? player in players)
        {
            EncounterObjectList carried = Loot.Find(null, null, ObjectId.None, EncounterObjectState.Carried, player.GetClient());
            foreach (EncounterObject? carriedObject in carried)
            {
                EncounterLoot loot = (EncounterLoot)carriedObject;
                Player.RemoveCargo(loot.CarrierClient, loot.CargoId, 1);
            }
        }
    }

    public override bool AppendParameter(EncounterTextParameter parameter, FormattedText text)
    {
        return DescriptionReference.AsBattle().AppendParameter(parameter, text);
    }

    public void OnTimeout()
    {
        FormattedText text = DescriptionReference.AsBattle().RewardText.GetText(this);
        List<ContentPlayer> players = GetPlayers();

        foreach (ContentPlayer? player in players)
        {
            if (player.HasShip())
            {
                Vector offset = player.GetPosition() - Position;
                if (offset.Y * offset.Y + offset.Z * offset.Z + offset.X * offset.X < AlertRange * AlertRange)
                {
                    player.ClampAttitudes = true;
                    player.NoTradeLaneAttacks = false;
                    player.SetClampAttitudesTimer(EndFlagsTime);
                    continue;
                }
            }
            player.ClearRestrictions();
        }

        Player.DisplayMissionMessage(players[0].GetClient(), text, MissionMessageType.Success, true);
    }

    public void SpawnGroup(int id, BattleShipSpawner spawner, BattleTrigger trigger)
    {
        EncounterShipGroups groups = spawner.Groups;
        int index = groups.FindIndex(candidate => candidate.GetId() == id);

        if (index == -1 || groups[index].Spawned)
        {
            return;
        }
        EncounterShipGroup group = groups[index];
        if (group.EndsShipObjectives)
        {
            StartMainBattle();
        }
        SpawnShips(group, index != 0);

        EncounterObjectList objects = Ships.FindGroup(group.GetId());
        AddShipObjectives(objects, spawner.Table);

        if (group.Attitude > ReputationScale.Neutral)
        {
            if (!FriendlySpawned)
            {
                DescriptionReference.AsBattle().Spawner.StartConditions(EncounterCommEvent.FirstFriendlySpawn, this, null);
                FriendlySpawned = true;
            }
        }
        else if (!BigShipSpawned || !DefensiveSpawned)
        {
            bool hasDefensiveShip = false;
            bool hasBigShip = false;
            foreach (EncounterObject? ship in objects)
            {
                EncounterShipRole role = ((EncounterShip)ship).Role;
                if (role == EncounterShipRole.Defensive)
                {
                    hasDefensiveShip = true;
                }
                else if (role == EncounterShipRole.Big)
                {
                    hasBigShip = true;
                }
            }
            if (!BigShipSpawned && hasBigShip)
            {
                DescriptionReference.AsBattle().Spawner.StartConditions(EncounterCommEvent.FirstBigShipSpawn, this, null);
                BigShipSpawned = true;
            }
            else if (!DefensiveSpawned && hasDefensiveShip)
            {
                DescriptionReference.AsBattle().Spawner.StartConditions(EncounterCommEvent.FirstDefensiveShipSpawn, this, null);
                DefensiveSpawned = true;
            }
        }

        int nextIndex = index + 1;
        while (nextIndex < groups.Count && groups[nextIndex].Spawned)
        {
            nextIndex++;
        }
        if (nextIndex == groups.Count)
        {
            return;
        }
        EncounterShipGroup next = groups[nextIndex];

        ShipCountTrigger noneLeft = new(trigger, GetId(), Ships.Ships, 0);
        noneLeft.Group = next.GetId();
        AddStateTrigger(noneLeft);
        switch (next.SpawnKind)
        {
            case ShipGroupSpawnKind.AfterPrevious:
            {
                EncounterSpawnGroupMessage spawn = new() { Group = next.GetId() };
                SendDelayedMessageToSelf(spawn, (float)next.SpawnValue, SmMessageScope.CurrentState, 0);
                break;
            }
            case ShipGroupSpawnKind.ShipsLeft:
            {
                ShipCountTrigger shipsLeftTrigger = new(trigger, GetId(), Ships.Ships, next.SpawnValue);
                shipsLeftTrigger.Group = next.GetId();
                AddStateTrigger(shipsLeftTrigger);
                break;
            }
        }
    }

    public void OnPlayerEntered(ClientId client, SystemId system)
    {
        SortedDictionary<ClientId, ContentPlayer> players = GetPlayerMap();
        if (players.TryGetValue(client, out ContentPlayer? player) && player.HasShip())
        {
            DescriptionReference.AsBattle().Spawner.StartConditions(system == GetSystem() ? EncounterCommEvent.InSpaceInSystem : EncounterCommEvent.InSpaceNotInSystem,
                this, player);
        }
    }

    internal const float ReturnTimeInterval = 5.0f;
}
