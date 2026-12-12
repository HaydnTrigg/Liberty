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
    public BattleEncounter(EncounterDescription? description) : base(description)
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

    private TriggerMessage? GetTrigger(StateMachineEvent? @event, uint id)
    {
        TriggerMessage? trigger = (TriggerMessage?)StateMachineEvents.GetStateMessage(@event, GetState(), EncounterMessageId.Trigger);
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

    private ContentPlayer? GetTriggerPlayer(TriggerMessage? trigger)
    {
        return ContentPlayer.FindByShip(trigger!.Object);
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

    private void GoToMainBattle(int commEvent)
    {
        DescriptionReference.AsBattle()!.Spawner.StartConditions(commEvent, this, null);
        DescriptionReference.AsBattle()!.PreBattle.Table[EncounterObjectiveKind.GuideToMainFromPre]!.SetTarget(DescriptionReference.AsBattle()!.System!.GetId(), EncounterObjectiveKind.MarkerValue,
            DescriptionReference.AsBattle()!.MainPosition());
        InsertObjective(EncounterObjectiveKind.GuideToMainBattle, DescriptionReference.AsBattle()!.PreBattle.Table[EncounterObjectiveKind.GuideToMainFromPre],
            0);
        SetState(EncounterState.ToMainBattle);
    }

    private void DropLoot(EncounterLoot? loot)
    {
        LootStateMessage drop = new(EncounterMessageId.DropLoot, loot!.GetObject(), ContentPlayer.Find(loot.CarrierClient)!.GetShipId());
        SendImmediateMessage(drop, Loot!.GetId());
    }

    public override bool HandleEvent(StateMachineEvent? @event, int state)
    {
        switch (state)
        {
            case IStateMachine.AnyState:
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

    private bool OnAnyState(StateMachineEvent? @event)
    {
        if (StateMachineEvents.GetControllerData(@event, (int)ControllerMessage.Heartbeat) != null)
        {
            UpdateObjectives();
            return true;
        }

        StateMachineMessage? message = StateMachineEvents.GetStateMessage(@event, GetState(), EncounterMessageId.EncounterRule);
        if (message != null)
        {
            GcsCopyableSequence? rule = ((EncounterRuleMessage)message).Rule;
            if (rule!.IsValid())
            {
                ContentModule.Current._gcsManager.AddSequence(rule);
            }
            return true;
        }

        PlayerLaunchedMessage? launched =
            (PlayerLaunchedMessage?)StateMachineEvents.GetControllerData(@event, (int)ControllerMessage.PlayerLaunched);
        if (launched != null)
        {
            OnPlayerEntered(launched.Client, launched.System);
            return true;
        }

        SystemEnterMessage? entered =
            (SystemEnterMessage?)StateMachineEvents.GetControllerData(@event, (int)ControllerMessage.SystemEnter);
        if (entered != null)
        {
            OnPlayerEntered(entered.Client, entered.System);
            return true;
        }

        object? client =
            StateMachineEvents.GetControllerData(@event, (int)ControllerMessage.GroupMemberAdded);
        if (client != null)
        {
            SortedDictionary<uint, ContentPlayer?> players = GetPlayerMap();
            if (players.ContainsKey((uint)client))
            {
                OnPlayerShip((uint)client);
            }
            return true;
        }

        StateMachineMessage? encounterEvent = StateMachineEvents.GetStateMessage(@event, GetState(), EncounterMessageId.EncounterEvent);
        if (encounterEvent != null)
        {
            SortedDictionary<uint, ContentPlayer?> players = GetPlayerMap();
            if (players.TryGetValue(((EncounterEventMessage)encounterEvent).Value, out ContentPlayer? player))
            {
                List<ContentPlayer?> groupPlayers = new();
                groupPlayers.Add(player);
                OnPlayersChanged(groupPlayers);
            }
            return true;
        }

        ContentLoadData? loadData =
            (ContentLoadData?)StateMachineEvents.GetControllerData(@event, (int)ControllerMessage.CharacterLoaded);
        if (loadData != null)
        {
            SortedDictionary<uint, ContentPlayer?> players = GetPlayerMap();
            bool found = players.TryGetValue(loadData.Client, out ContentPlayer? player);
            if (found)
            {
                OnPlayer(player);
            }
            return true;
        }

        DockedMessage? docked = (DockedMessage?)StateMachineEvents.GetControllerData(@event, (int)ControllerMessage.Docked);
        if (docked != null)
        {
            if (GameApi.SinglePlayer() && Engaged)
            {
                ContentPlayer? player = ContentPlayer.FindByShip(docked.Ship);
                if (player != null)
                {
                    SortedDictionary<uint, ContentPlayer?> players = GetPlayerMap();
                    if (players.ContainsKey(player.GetClient()))
                    {
                        FailureReason = 13;
                        SetState(EncounterState.Failed);
                    }
                }
            }
            return true;
        }

        StateMachineMessage? lootCreated = StateMachineEvents.GetStateMessage(@event, GetState(), EncounterMessageId.LootCreated);
        if (lootCreated != null)
        {
            EncounterLoot loot = (EncounterLoot)Loot!.Find(((LootStateMessage)lootCreated).Object)!;
            if (loot.Kind == EncounterPartKind.CriticalLoot)
            {
                StartMainBattle();
                StartSolars();
                SetState(EncounterState.Loot);

                int type;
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
                uint lootSystem = 0;
                SpaceObjects.GetLocation(loot.GetObject(), ref position, ref orientation);
                SpaceObjects.GetSystem(loot.Object, ref lootSystem);

                EncounterObjective? objective = FindObjective(type);
                if (objective != null)
                {
                    EncounterObjectList objects = Loot.Find(loot.Goal, EncounterPartKind.CriticalLoot, 0, EncounterObjectState.Alive, 0);
                    ((EncounterObjectsObjective)objective).SetObjects(objects, GetPlayers(), EncounterObjectFlags.Target,
                        lootSystem, position);
                    RestartObjective(objective.GetObjectiveKind());
                }
                else
                {
                    EncounterObjectList objects = new();
                    objects.Add(loot);
                    ((EncounterObjectsObjective)DescriptionReference.AsBattle()!.Spawner.Table[type]!).SetObjects(objects, GetPlayers(),
                        EncounterObjectFlags.Target, lootSystem, position);
                    AddObjective(type, DescriptionReference.AsBattle()!.Spawner.Table[type]);
                }
            }
            return true;
        }

        ObjectDestroyedMessage? kill =
            (ObjectDestroyedMessage?)StateMachineEvents.GetControllerData(@event, (int)ControllerMessage.ObjectDestroyed);
        if (kill != null)
        {
            SortedDictionary<uint, ContentPlayer?> players = GetPlayerMap();
            bool found = players.TryGetValue(kill.OwnerPlayer, out ContentPlayer? player);
            if (found)
            {
                Vector offset = kill.Position - Position;
                if (offset.Y * offset.Y + offset.Z * offset.Z + offset.X * offset.X < 1.0e8f && Mission!.DecrementPlayersLeft() <= 0)
                {
                    DescriptionReference.AsBattle()!.Spawner.StartConditions(EncounterCommEvent.GlobalFailOther, this, player);
                    FailureReason = GameApi.SinglePlayer() ? 2 : 3;
                    SetState(EncounterState.Failed);
                }
            }
            return true;
        }

        uint system = DescriptionReference.AsBattle()!.System!.GetId();

        TriggerMessage? trigger = GetTrigger(@event, BattleTrigger.PlayersLeft);
        if (trigger != null)
        {
            PlayersLeftTime = (float)GameSupport.GetGameTime();
            DescriptionReference.AsBattle()!.Spawner.StartConditions(EncounterCommEvent.LeftCombatArea, this, GetTriggerPlayer(trigger));

            EncounterTimedObjective objective = new();
            objective.StringId = DescriptionReference.AsBattle()!.Spawner.Table[EncounterObjectiveKind.ReturnToBattle]!.StringId;
            objective.SetTarget(FloatToInt(ContentModule.Current._battleReturnTime), system, EncounterObjectiveKind.MarkerValue, Position);
            InsertObjective(EncounterObjectiveKind.ReturnToBattle, objective, 0);

            AddTrigger(new PlayerNearTrigger(BattleTrigger.PlayersBack, GetId(), system, Position, Radius - 250.0f,
                GetPlayers()));
            AddTrigger(new TimerTrigger(BattleTrigger.GiveUp, GetId(), ContentModule.Current._battleReturnTime));

            StateMachineMessage update = new(EncounterMessageId.ReturnTime);
            SendDelayedMessageToSelf(update, ReturnTimeInterval, SmMessageScope.AnyState, 0);
            return true;
        }

        TriggerMessage? playersBack = GetTrigger(@event, BattleTrigger.PlayersBack);
        if (playersBack != null)
        {
            DescriptionReference.AsBattle()!.Spawner.StartConditions(EncounterCommEvent.ReenteredCombatArea, this, GetTriggerPlayer(playersBack));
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
                DescriptionReference.AsBattle()!.Spawner.StartConditions(EncounterCommEvent.GlobalFailCombatRange, this, GetTriggerPlayer(giveUp));
                FailureReason = GameApi.SinglePlayer() ? 11 : 12;
                SetState(EncounterState.Failed);
                PlayersLeftTime = -1.0f;
            }
            return true;
        }

        if (StateMachineEvents.GetStateMessage(@event, GetState(), EncounterMessageId.ReturnTime) != null)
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
                ((EncounterTimedObjective)objective!).SetTarget(FloatToInt(secondsLeft), system, EncounterObjectiveKind.MarkerValue,
                    Position);
                InsertObjective(EncounterObjectiveKind.ReturnToBattle, objective, 0);

                StateMachineMessage update = new(EncounterMessageId.ReturnTime);
                SendDelayedMessageToSelf(update, ReturnTimeInterval, SmMessageScope.AnyState, 0);
            }
            else
            {
                objective!.Delete();
            }
            return true;
        }

        StateMachineMessage? shipDestroyed = StateMachineEvents.GetStateMessage(@event, GetState(), EncounterMessageId.ShipDestroyed);
        if (shipDestroyed != null)
        {
            OnShipDestroyed(Ships!.Find(((ShipStateMessage)shipDestroyed).Object));
            return true;
        }

        return false;
    }

    private bool OnBegin(StateMachineEvent? @event)
    {
        if (!StateMachineEvents.IsEnterEvent(@event))
        {
            return false;
        }

        StateMachineMessage started = new(EncounterMessageId.EncounterStarted);
        SendImmediateMessage(started, Mission!.GetId());

        uint system = DescriptionReference.AsBattle()!.System!.GetId();
        if (DescriptionReference.AsBattle()!.PreBattle.Active)
        {
            DescriptionReference.AsBattle()!.Spawner.Table[EncounterObjectiveKind.GuideToPreBattle]!.SetTarget(system, EncounterObjectiveKind.MarkerValue, DescriptionReference.AsBattle()!.PreBattle.Position);
            AddObjective(EncounterObjectiveKind.GuideToPreBattle, DescriptionReference.AsBattle()!.Spawner.Table[EncounterObjectiveKind.GuideToPreBattle]);
            SetState(EncounterState.ToPreBattle);
        }
        else
        {
            DescriptionReference.AsBattle()!.Spawner.Table[EncounterObjectiveKind.GuideToMainBattle]!.SetTarget(system, EncounterObjectiveKind.MarkerValue, DescriptionReference.AsBattle()!.MainPosition());
            AddObjective(EncounterObjectiveKind.GuideToMainBattle, DescriptionReference.AsBattle()!.Spawner.Table[EncounterObjectiveKind.GuideToMainBattle]);
            SetState(EncounterState.ToMainBattle);
        }
        Radius = BattleRadius;

        foreach (ContentPlayer? player in GetPlayers())
        {
            if (player!.HasShip())
            {
                OnPlayerEntered(player.GetClient(), player.GetSystem()!.GetId());
            }
        }
        return true;
    }

    private bool OnToPreBattle(StateMachineEvent? @event)
    {
        uint system = DescriptionReference.AsBattle()!.System!.GetId();

        if (StateMachineEvents.IsEnterEvent(@event))
        {
            Position = DescriptionReference.AsBattle()!.PreBattle.Position;
            AddStateTrigger(new PlayerNearTrigger(BattleTrigger.PreBattleNear, GetId(), system, DescriptionReference.AsBattle()!.PreBattle.Position,
                ShipSpawnRange, GetPlayers()));
            AddStateTrigger(new PlayerNearTrigger(BattleTrigger.PreBattleAlert, GetId(), system, DescriptionReference.AsBattle()!.PreBattle.Position,
                AlertRange, GetPlayers()));
            return true;
        }

        if (GetTrigger(@event, BattleTrigger.PreBattleAlert) != null)
        {
            SpacePop.AddEncounterZone(DescriptionReference.AsBattle()!.System!.GetId(), DescriptionReference.AsBattle()!.PreBattle.Position, AlertRange);
            Engaged = true;
            return true;
        }

        TriggerMessage? trigger = GetTrigger(@event, BattleTrigger.PreBattleNear);
        if (trigger != null)
        {
            DescriptionReference.AsBattle()!.Spawner.StartConditions(EncounterCommEvent.PlayerInPreBattleSpawnRange, this, GetTriggerPlayer(trigger));
            RemoveObjective(EncounterObjectiveKind.GuideToPreBattle);
            SetState(EncounterState.PreBattle);
            return true;
        }

        return false;
    }

    private bool OnPreBattle(StateMachineEvent? @event)
    {
        PreBattleSpawner battle = DescriptionReference.AsBattle()!.PreBattle;

        if (StateMachineEvents.IsEnterEvent(@event))
        {
            AddStateTrigger(new PlayerFarTrigger(BattleTrigger.PlayersLeft, GetId(), DescriptionReference.AsBattle()!.System!.GetId(), battle.Position,
                Radius + 250.0f, GetPlayers()));

            if (battle.Groups.Count != 0)
            {
                SpawnGroup(battle.Groups[0].GetId(), battle, BattleTrigger.PreBattleSpawn);
                for (int groupIndex = 1; groupIndex < battle.Groups.Count; groupIndex++)
                {
                    EncounterShipGroup group = battle.Groups[groupIndex];
                    if (group.SpawnKind == ShipGroupSpawnKind.AfterStart)
                    {
                        EncounterValueMessage spawn = new((uint)group.GetId());
                        SendDelayedMessageToSelf(spawn, (float)group.SpawnValue, SmMessageScope.CurrentState, 0);
                    }
                }
            }

            switch (battle.EndKind)
            {
                case 1:
                    AddStateTrigger(new TimerTrigger(BattleTrigger.PreBattleEnd, GetId(), (float)battle.EndValue));
                    break;
                case 2:
                    AddStateTrigger(new ShipCountTrigger(BattleTrigger.PreBattleEnd, GetId(), Ships!.Ships, battle.EndValue));
                    break;
                case 3:
                    AddStateTrigger(new ShipHealthTrigger(BattleTrigger.PreBattleEnd, GetId(), Ships!.Ships, battle.EndValue,
                        EncounterShipRole.Big));
                    break;
            }
            return true;
        }

        if (GetTrigger(@event, BattleTrigger.PreBattleEnd) != null)
        {
            if (!battle.Groups.HasWaiting())
            {
                if (Ships!.Find(0, EncounterObjectState.Alive, EncounterObjectFlags.None).Count > 0)
                {
                    GoToMainBattle(EncounterCommEvent.SuccessNotKilledAllGoingToMain);
                }
                else if (DescriptionReference.AsBattle()!.MainBattle.Groups.HasWaiting())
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
                SpawnGroup((int)trigger.Object, battle, BattleTrigger.PreBattleSpawn);
            }
            return true;
        }

        StateMachineMessage? message = StateMachineEvents.GetStateMessage(@event, GetState(), EncounterMessageId.SpawnGroup);
        if (message != null)
        {
            SpawnGroup((int)((EncounterValueMessage)message).Value, battle, BattleTrigger.PreBattleSpawn);
            return true;
        }

        if (StateMachineEvents.GetStateMessage(@event, GetState(), EncounterMessageId.ShipGroupDestroyed) != null)
        {
            return true;
        }

        StateMachineMessage? lastShipDestroyed = StateMachineEvents.GetStateMessage(@event, GetState(), EncounterMessageId.ShipLastDestroyed);
        if (lastShipDestroyed != null)
        {
            OnShipGroupDestroyed(((ShipStateMessage)lastShipDestroyed).Object);
            if (!battle.Groups.HasWaiting() && ClearForEnd())
            {
                if (DescriptionReference.AsBattle()!.MainBattle.Groups.HasWaiting())
                {
                    DescriptionReference.AsBattle()!.Spawner.StartConditions(EncounterCommEvent.SuccessKilledAllGoingToMain, this, null);
                    AddObjective(EncounterObjectiveKind.GuideToMainBattle, battle.Table[EncounterObjectiveKind.GuideToMainFromPre]);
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
            if (GetNextState() == EncounterState.ToMainBattle)
            {
                Radius = OuterRadius;

                NpcDirective? stay = NpcDirective.Create(NpcDirectiveType.StayInRange);
                ((NpcStayInRangeDirective)stay).SetTarget(DescriptionReference.AsBattle()!.MainPosition(), StayRange);

                NpcDirective? directive = NpcDirective.Create(NpcDirectiveType.GotoPosition);
                ((NpcGotoDirective)directive).SetTarget(DescriptionReference.AsBattle()!.MainPosition(), 750.0f, ContentTime.NotSet, 0, false, true);

                EncounterObjectList objects = Ships!.Find(0, EncounterObjectState.Alive, EncounterObjectFlags.None);
                foreach (EncounterObject? ship in objects)
                {
                    NpcDirectives? npc = ship!.Npc;
                    NpcGroups.BreakFormation(npc);
                    npc!.CancelDirectives();
                    npc.AddDirective(stay);
                    npc.AddDirective(directive);
                    npc.RestartDirectives();
                }
            }
            return true;
        }

        return false;
    }

    private bool OnToMainBattle(StateMachineEvent? @event)
    {
        uint system = DescriptionReference.AsBattle()!.System!.GetId();

        if (StateMachineEvents.IsEnterEvent(@event))
        {
            Vector target = DescriptionReference.AsBattle()!.MainPosition();
            Vector oldCenter = Position;
            foreach (EncounterObjective? objective in Objectives)
            {
                Vector position = default;
                if (objective!.GetPosition(ref position) && position.Equal(oldCenter, 1.0f))
                {
                    objective.SetPosition(target);
                }
            }
            Position = target;

            if (DescriptionReference.AsBattle()!.PreBattle.Active)
            {
                AddStateTrigger(new PlayerFarTrigger(BattleTrigger.PlayersLeft, GetId(), system, DescriptionReference.AsBattle()!.MainPosition(),
                    Radius + 250.0f, GetPlayers()));
            }
            AddStateTrigger(new PlayerNearTrigger(BattleTrigger.MainBattleApproach, GetId(), system, DescriptionReference.AsBattle()!.MainPosition(),
                SolarSpawnRange, GetPlayers()));
            AddStateTrigger(new PlayerNearTrigger(BattleTrigger.MainBattleAlert, GetId(), system, DescriptionReference.AsBattle()!.MainPosition(),
                AlertRange, GetPlayers()));
            return true;
        }

        StateMachineMessage? message = StateMachineEvents.GetStateMessage(@event, GetState(), EncounterMessageId.ShipLastDestroyed);
        if (message != null)
        {
            OnShipGroupDestroyed(((ShipStateMessage)message).Object);
            if (!DescriptionReference.AsBattle()!.MainBattle.Groups.HasWaiting() && !HasShipObjectives() && !HasLootObjectives())
            {
                SetState(EncounterState.Success);
            }
            return true;
        }

        StateMachineMessage? solarDestroyed = StateMachineEvents.GetStateMessage(@event, GetState(), EncounterMessageId.SolarDestroyed);
        if (solarDestroyed != null)
        {
            EncounterSolar solar = (EncounterSolar)
                Solars!.Find(((SolarStateMessage)solarDestroyed).Object)!;
            if (Solars.Find(solar.Kind, EncounterObjectState.Alive, EncounterObjectFlags.Target).Count > 0)
            {
                return true;
            }
            switch (solar.Kind)
            {
                case 0:
                    RemoveObjective(EncounterObjectiveKind.KillBigSolar);
                    break;
                case 1:
                    RemoveObjective(EncounterObjectiveKind.KillOtherSolars);
                    break;
            }
            if (Solars.Find(-1, EncounterObjectState.Alive, EncounterObjectFlags.Target).Count > 0)
            {
                return true;
            }
            if (Objectives.Count == 1 && HasObjective(EncounterObjectiveKind.DontKillShips))
            {
                RemoveObjective(EncounterObjectiveKind.DontKillShips);
            }
            if (!DescriptionReference.AsBattle()!.MainBattle.Groups.HasWaiting() && !HasLootObjectives() && !HasShipObjectives())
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
            DescriptionReference.AsBattle()!.Spawner.StartConditions(EncounterCommEvent.PlayerInMainBattleSolarSpawnRange, this, GetTriggerPlayer(trigger));
            SpawnSolars(DescriptionReference.AsBattle()!.MainSolars.Groups);
            AddStateTrigger(new PlayerNearTrigger(BattleTrigger.MainBattleClose, GetId(), system, DescriptionReference.AsBattle()!.MainPosition(),
                ShipSpawnRange, GetPlayers()));
            return true;
        }

        if (GetTrigger(@event, BattleTrigger.MainBattleAlert) != null)
        {
            SpacePop.AddEncounterZone(DescriptionReference.AsBattle()!.System!.GetId(), DescriptionReference.AsBattle()!.MainPosition(), AlertRange);
            Engaged = true;
            return true;
        }

        TriggerMessage? mainBattleClose = GetTrigger(@event, BattleTrigger.MainBattleClose);
        if (mainBattleClose != null)
        {
            DescriptionReference.AsBattle()!.Spawner.StartConditions(EncounterCommEvent.PlayerInMainBattleShipSpawnRange, this, GetTriggerPlayer(mainBattleClose));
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

    private bool OnMainBattle(StateMachineEvent? @event)
    {
        BattleShipSpawner battle = DescriptionReference.AsBattle()!.MainBattle;
        uint system = DescriptionReference.AsBattle()!.System!.GetId();

        if (StateMachineEvents.IsEnterEvent(@event))
        {
            Radius = BattleRadius;

            EncounterObjectList defensiveSolars = Solars!.Find(1, EncounterObjectState.Alive, EncounterObjectFlags.Target);
            if (defensiveSolars.Count > 0)
            {
                EncounterObjective? objective = DescriptionReference.AsBattle()!.MainSolars.Table[EncounterObjectiveKind.KillOtherSolars];
                ((EncounterObjectsObjective)objective!).SetObjects(defensiveSolars, GetPlayers(), EncounterObjectFlags.Target,
                    system, Position);
                AddObjective(EncounterObjectiveKind.KillOtherSolars, objective);
            }

            EncounterObjectList bigSolars = Solars.Find(0, EncounterObjectState.Alive, EncounterObjectFlags.Target);
            if (bigSolars.Count > 0)
            {
                EncounterObjective? objective = DescriptionReference.AsBattle()!.MainSolars.Table[EncounterObjectiveKind.KillBigSolar];
                ((EncounterObjectsObjective)objective!).SetObjects(bigSolars, GetPlayers(), EncounterObjectFlags.Target,
                    system, Position);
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
                        EncounterValueMessage spawn = new((uint)group.GetId());
                        SendDelayedMessageToSelf(spawn, (float)group.SpawnValue, SmMessageScope.CurrentState, 0);
                    }
                }
            }

            AddStateTrigger(new PlayerFarTrigger(BattleTrigger.PlayersLeft, GetId(), system, DescriptionReference.AsBattle()!.MainPosition(),
                Radius + 250.0f, GetPlayers()));
            return true;
        }

        TriggerMessage? trigger = GetTrigger(@event, BattleTrigger.MainBattleSpawn);
        if (trigger != null)
        {
            if (battle.Groups.HasWaiting() || HasShipObjectives())
            {
                SpawnGroup((int)trigger.Object, battle, BattleTrigger.MainBattleSpawn);
            }
            return true;
        }

        StateMachineMessage? message = StateMachineEvents.GetStateMessage(@event, GetState(), EncounterMessageId.SpawnGroup);
        if (message != null)
        {
            SpawnGroup((int)((EncounterValueMessage)message).Value, battle, BattleTrigger.MainBattleSpawn);
            return true;
        }

        StateMachineMessage? lastShipDestroyed = StateMachineEvents.GetStateMessage(@event, GetState(), EncounterMessageId.ShipLastDestroyed);
        if (lastShipDestroyed != null)
        {
            OnShipGroupDestroyed(((ShipStateMessage)lastShipDestroyed).Object);
            if (!battle.Groups.HasWaiting() && ClearForEnd())
            {
                SetState(EncounterState.Success);
            }
            return true;
        }

        StateMachineMessage? solarDestroyed = StateMachineEvents.GetStateMessage(@event, GetState(), EncounterMessageId.SolarDestroyed);
        if (solarDestroyed != null)
        {
            EncounterSolar solar = (EncounterSolar)
                Solars!.Find(((SolarStateMessage)solarDestroyed).Object)!;
            if (Solars.Find(solar.Kind, EncounterObjectState.Alive, EncounterObjectFlags.Target).Count == 0)
            {
                switch (solar.Kind)
                {
                    case 0:
                        RemoveObjective(EncounterObjectiveKind.KillBigSolar);
                        break;
                    case 1:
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

    private bool OnLoot(StateMachineEvent? @event)
    {
        if (StateMachineEvents.IsEnterEvent(@event) || StateMachineEvents.GetControllerData(@event, (int)ControllerMessage.Docked) != null)
        {
            return true;
        }

        StateMachineMessage? message = StateMachineEvents.GetStateMessage(@event, GetState(), EncounterMessageId.EncounterEvent);
        if (message != null)
        {
            uint client = ((EncounterEventMessage)message).Value;
            SortedDictionary<uint, ContentPlayer?> players = GetPlayerMap();
            bool found = players.TryGetValue(client, out ContentPlayer? player);
            if (found && player!.HasShip())
            {
                EncounterObjectList objects = Loot!.Find(0, EncounterPartKind.CriticalLoot, 0, EncounterObjectState.Carried, client);
                if (objects.Count > 0)
                {
                    DropLoot((EncounterLoot?)objects[0]);
                }
            }
            return false;
        }

        StateMachineMessage? lootTractored = StateMachineEvents.GetStateMessage(@event, GetState(), EncounterMessageId.LootTractored);
        if (lootTractored != null)
        {
            LootStateMessage tractored = (LootStateMessage)lootTractored;
            EncounterLoot loot = (EncounterLoot)Loot!.Find(tractored.Object)!;
            switch (loot.Goal)
            {
                case LootGoal.Destroy:
                    DropLoot(loot);
                    break;

                case LootGoal.Return:
                {
                    ContentPlayer? player = ContentPlayer.FindByShip(tractored.Value);
                    SortedDictionary<uint, ContentPlayer?> players = GetPlayerMap();
                    if (!players.ContainsKey(player!.GetClient()))
                    {
                        DropLoot(loot);
                        break;
                    }

                    RemoveObjective(EncounterObjectiveKind.TractorLoot);

                    ContentPlayer? owner = ContentPlayer.Find(loot.CarrierClient);
                    BaseInfo? @base = BaseInfo.Find(DescriptionReference.AsBattle()!.OfferBase);
                    Vector from = owner!.GetShip()!.GetPosition();
                    uint dock = @base!.FindDockObject(ref from);

                    Vector position = default;
                    Matrix3 orientation = default;
                    SpaceObjects.GetLocation(dock, ref position, ref orientation);

                    List<uint> ids = [dock];
                    EncounterObjective? objective = DescriptionReference.AsBattle()!.Spawner.Table[EncounterObjectiveKind.ReturnLoot];
                    ((EncounterObjectsObjective)objective!).SetObjectIds(ids, GetPlayers(),
                        @base.GetSystem()!.GetId(), position);
                    AddObjective(EncounterObjectiveKind.ReturnLoot, objective);
                    break;
                }

                case LootGoal.Tractor:
                {
                    ContentPlayer? player = ContentPlayer.FindByShip(tractored.Value);
                    SortedDictionary<uint, ContentPlayer?> players = GetPlayerMap();
                    if (players.ContainsKey(player!.GetClient()))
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

        StateMachineMessage? lootDropped = StateMachineEvents.GetStateMessage(@event, GetState(), EncounterMessageId.LootDropped);
        if (lootDropped != null)
        {
            EncounterLoot loot = (EncounterLoot)Loot!.Find(((LootStateMessage)lootDropped).Object)!;
            if (loot.Goal != LootGoal.Destroy && loot.Goal != LootGoal.Tractor && loot.Goal != LootGoal.Return)
            {
                return true;
            }

            Vector position = default;
            Matrix3 orientation = default;
            uint system = 0;
            SpaceObjects.GetLocation(loot.Object, ref position, ref orientation);
            SpaceObjects.GetSystem(loot.GetObject(), ref system);

            if (loot.Goal == LootGoal.Return)
            {
                RemoveObjective(EncounterObjectiveKind.ReturnLoot);
                RemoveObjective(EncounterObjectiveKind.TractorLoot);

                EncounterObjectList objects = new();
                objects.Add(loot);
                EncounterObjective? objective = DescriptionReference.AsBattle()!.Spawner.Table[EncounterObjectiveKind.TractorLoot];
                ((EncounterObjectsObjective)objective!).SetObjects(objects, GetPlayers(), EncounterObjectFlags.Target,
                    system, position);
                AddObjective(EncounterObjectiveKind.TractorLoot, objective);
            }
            else
            {
                int type = loot.Goal == LootGoal.Destroy ? EncounterObjectiveKind.DestroyLoot : EncounterObjectiveKind.TractorLoot;
                EncounterObjective? found = FindObjective(type);
                if (found == null)
                {
                    return true;
                }
                EncounterObjectList objects = Loot.Find(loot.Goal, EncounterPartKind.CriticalLoot, 0, EncounterObjectState.Alive, 0);
                EncounterObjectsObjective objective = (EncounterObjectsObjective)found;
                objective.SetObjects(objects, GetPlayers(), EncounterObjectFlags.Target, system, position);
                RestartObjective(objective.GetObjectiveKind());
            }
            return true;
        }

        StateMachineMessage? lootDestroyed = StateMachineEvents.GetStateMessage(@event, GetState(), EncounterMessageId.LootDestroyed);
        if (lootDestroyed != null)
        {
            LootStateMessage destroyed = (LootStateMessage)lootDestroyed;
            switch (((EncounterLoot)Loot!.Find(destroyed.Object)!).Goal)
            {
                case LootGoal.Destroy:
                    RemoveObjective(EncounterObjectiveKind.DestroyLoot);
                    SetState(EncounterState.Success);
                    break;
                case LootGoal.Tractor:
                    RemoveObjective(EncounterObjectiveKind.TractorLoot);
                    DescriptionReference.AsBattle()!.Spawner.StartConditions(EncounterCommEvent.GlobalFailDestroyedCriticalLoot, this,
                        ContentPlayer.FindByShip(destroyed.Value));
                    FailureReason = 4;
                    SetState(EncounterState.Failed);
                    break;
                case LootGoal.Return:
                    RemoveObjective(EncounterObjectiveKind.TractorLoot);
                    DescriptionReference.AsBattle()!.Spawner.StartConditions(EncounterCommEvent.GlobalFailDestroyedCriticalLoot, this,
                        ContentPlayer.FindByShip(destroyed.Value));
                    FailureReason = 5;
                    SetState(EncounterState.Failed);
                    break;
            }
            return true;
        }

        StateMachineMessage? lootVanished = StateMachineEvents.GetStateMessage(@event, GetState(), EncounterMessageId.LootVanished);
        if (lootVanished != null)
        {
            switch (((EncounterLoot)Loot!.Find(((LootStateMessage)lootVanished).Object)!).Goal)
            {
                case LootGoal.Destroy:
                    FailureReason = 6;
                    break;
                case LootGoal.Tractor:
                    FailureReason = 7;
                    break;
                case LootGoal.Return:
                    FailureReason = 8;
                    break;
            }
            SetState(EncounterState.Failed);
            return true;
        }

        ObjectDestroyedMessage? kill =
            (ObjectDestroyedMessage?)StateMachineEvents.GetControllerData(@event, (int)ControllerMessage.ObjectDestroyed);
        if (kill != null)
        {
            SortedDictionary<uint, ContentPlayer?> players = GetPlayerMap();
            if (players.ContainsKey(kill.OwnerPlayer))
            {
                EncounterObjectList objects = Loot!.Find(0, EncounterPartKind.CriticalLoot, 0, 0, 0);
                EncounterLoot? loot = objects.Count == 0 ? null : (EncounterLoot?)objects[0];
                if (loot != null && loot.State == EncounterObjectState.Carried && loot.CarrierClient == kill.OwnerPlayer)
                {
                    FailureReason = 9;
                    SetState(EncounterState.Failed);
                }
            }
            return false;
        }

        StateMachineMessage? lootDocked = StateMachineEvents.GetStateMessage(@event, GetState(), EncounterMessageId.LootDocked);
        if (lootDocked != null)
        {
            LootPlayerMessage docked = (LootPlayerMessage)lootDocked;
            if (((EncounterLoot)Loot!.Find(docked.Object)!).Goal != LootGoal.Return)
            {
                return true;
            }
            if (docked.Target == DescriptionReference.AsBattle()!.OfferBase)
            {
                RemoveObjective(EncounterObjectiveKind.ReturnLoot);
                SetState(EncounterState.Success);
                return true;
            }
            FailureReason = 10;
            SetState(EncounterState.Failed);
            return true;
        }

        return false;
    }

    private bool OnEnd(StateMachineEvent? @event, int state)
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
                DescriptionReference.AsBattle()!.Spawner.StartConditions(EncounterCommEvent.GlobalSuccess, this, null);
            }
            StateMachineMessage timeout = new(IStateMachine.TimeoutMessage);
            SendDelayedMessageToSelf(timeout, EndDelay, SmMessageScope.CurrentState, 0);
            return true;
        }

        if (state != EncounterState.Done && StateMachineEvents.GetStateMessage(@event, GetState(), IStateMachine.TimeoutMessage) != null)
        {
            uint receiver = Mission!.GetId();
            if (state == EncounterState.Success)
            {
                OnTimeout();

                StateMachineMessage done = new(EncounterMessageId.EncounterDone);
                SendDelayedMessage(done, 0.001f, receiver);
            }
            else
            {
                EncounterTimerMessage failed = new((uint)FailureReason);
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
        if (DescriptionReference.AsBattle()!.PreBattle.Active)
        {
            SpacePop.RemoveEncounterZone(DescriptionReference.AsBattle()!.System!.GetId(), DescriptionReference.AsBattle()!.PreBattle.Position, AlertRange);
        }
        SpacePop.RemoveEncounterZone(DescriptionReference.AsBattle()!.System!.GetId(), DescriptionReference.AsBattle()!.MainPosition(), AlertRange);

        EncounterObjectList shipList = Ships!.Find(0, EncounterObjectState.Alive, EncounterObjectFlags.None);
        ShipAi.SetZoneBehaviorParameters parameters = new();
        parameters.Mode = 2;
        foreach (EncounterObject? ship in shipList)
        {
            NpcShip? npc = ship!.Npc;
            npc!.SetDespawnTime(24.0f);
            ShipAi.SubmitState(npc.GetId(), parameters);
            if (!NpcDirectives.IsFollower(npc))
            {
                MetaBehaviorParameters behavior = new(4, npc);
                npc.SetBehavior(behavior, true);
            }
        }

        EncounterObjectList solarList = Solars!.Find(-1, EncounterObjectState.Alive, EncounterObjectFlags.None);
        foreach (EncounterObject? solar in solarList)
        {
            DescriptionReference.AsBattle()!.System!.SetFarSolar(solar!.GetObject(), true);
        }

        EncounterObjectList lootList = Loot!.Find(0, 0, 0, EncounterObjectState.Alive, 0);
        foreach (EncounterObject? encounterObject in lootList)
        {
            if (((EncounterLoot)encounterObject!).Kind != EncounterPartKind.CriticalLoot)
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

    public virtual void OnPlayersChanged(List<ContentPlayer?>? players)
    {
        EncounterObjectList shipList = Ships!.Find(0, EncounterObjectState.Alive, EncounterObjectFlags.None);
        foreach (EncounterObject? ship in shipList)
        {
            foreach (ContentPlayer? player in players!)
            {
                Player.MarkObject(player!.GetClient(), ship!.Npc!.GetId(), 0);
            }
        }

        EncounterObjectList solarList = Solars!.Find(-1, EncounterObjectState.Alive, EncounterObjectFlags.None);
        foreach (EncounterObject? solar in solarList)
        {
            foreach (ContentPlayer? player in players!)
            {
                Player.MarkObject(player!.GetClient(), solar!.GetObject(), 0);
            }
        }

        EncounterObjectList lootList = Loot!.Find(0, 0, 0, EncounterObjectState.Alive, 0);
        foreach (EncounterObject? item in lootList)
        {
            foreach (ContentPlayer? player in players!)
            {
                Player.MarkObject(player!.GetClient(), item!.GetObject(), 0);
            }
        }

        foreach (ContentPlayer? player in players!)
        {
            EncounterObjectList carried = Loot.Find(0, 0, 0, EncounterObjectState.Carried, player!.GetClient());
            foreach (EncounterObject? carriedObject in carried)
            {
                EncounterLoot loot = (EncounterLoot)carriedObject!;
                Player.RemoveCargo(loot.CarrierClient, loot.CargoId, 1);
            }
        }
    }

    public override bool AppendParameter(int parameter, FormattedText? text)
    {
        return DescriptionReference.AsBattle()!.AppendParameter(parameter, text);
    }

    public void OnTimeout()
    {
        FormattedText? text = DescriptionReference.AsBattle()!.RewardText.GetText(this);
        List<ContentPlayer?> players = GetPlayers();

        foreach (ContentPlayer? player in players)
        {
            if (player!.HasShip())
            {
                Vector offset = player.GetPosition() - Position;
                if (offset.Y * offset.Y + offset.Z * offset.Z + offset.X * offset.X < AlertRange * AlertRange)
                {
                    player.SetFlags(PlayerFlags.ClampAttitudes);
                    player.SetFlagsTimer(EndFlagsTime);
                    continue;
                }
            }
            player.SetFlags(PlayerFlags.None);
        }

        Player.DisplayMissionMessage(players[0]!.GetClient(), text!, MissionMessageType.Success, true);
    }

    public void SpawnGroup(int id, BattleShipSpawner? spawner, uint trigger)
    {
        EncounterShipGroups groups = spawner!.Groups;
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

        EncounterObjectList objects = Ships!.FindGroup(group.GetId());
        AddShipObjectives(objects, spawner.Table);

        if (group.Attitude > ReputationScale.Neutral)
        {
            if (!FriendlySpawned)
            {
                DescriptionReference.AsBattle()!.Spawner.StartConditions(EncounterCommEvent.FirstFriendlySpawn, this, null);
                FriendlySpawned = true;
            }
        }
        else if (!BigShipSpawned || !DefensiveSpawned)
        {
            bool hasDefensiveShip = false;
            bool hasBigShip = false;
            foreach (EncounterObject? ship in objects)
            {
                int role = ((EncounterShip)ship!).Role;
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
                DescriptionReference.AsBattle()!.Spawner.StartConditions(EncounterCommEvent.FirstBigShipSpawn, this, null);
                BigShipSpawned = true;
            }
            else if (!DefensiveSpawned && hasDefensiveShip)
            {
                DescriptionReference.AsBattle()!.Spawner.StartConditions(EncounterCommEvent.FirstDefensiveShipSpawn, this, null);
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
        noneLeft.SetObject((uint)next.GetId());
        AddStateTrigger(noneLeft);
        switch (next.SpawnKind)
        {
            case ShipGroupSpawnKind.AfterPrevious:
            {
                EncounterValueMessage spawn = new((uint)next.GetId());
                SendDelayedMessageToSelf(spawn, (float)next.SpawnValue, SmMessageScope.CurrentState, 0);
                break;
            }
            case ShipGroupSpawnKind.ShipsLeft:
            {
                ShipCountTrigger shipsLeftTrigger = new(trigger, GetId(), Ships.Ships, next.SpawnValue);
                shipsLeftTrigger.SetObject((uint)next.GetId());
                AddStateTrigger(shipsLeftTrigger);
                break;
            }
        }
    }

    public void OnPlayerEntered(uint client, uint system)
    {
        SortedDictionary<uint, ContentPlayer?> players = GetPlayerMap();
        bool found = players.TryGetValue(client, out ContentPlayer? player);
        if (found && player!.HasShip())
        {
            DescriptionReference.AsBattle()!.Spawner.StartConditions(system == GetSystem() ? EncounterCommEvent.InSpaceInSystem : EncounterCommEvent.InSpaceNotInSystem,
                this, player);
        }
    }

    internal const float ReturnTimeInterval = 5.0f;
}
