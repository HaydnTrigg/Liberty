use crate::common::ClientId;
use crate::common::FormattedText;
use crate::common::IMessageHandler;
use crate::common::IStateMachine;
use crate::common::IStateMachineGroup;
use crate::common::IStateMachineMessageHandler;
use crate::common::MessageHandlerState;
use crate::common::ObjectId;
use crate::common::SmMessageScope;
use crate::common::StateMachineEvent;
use crate::common::StateMachineGroupState;
use crate::common::StateMachineMessage;
use crate::common::StateMachineState;
use crate::common::SystemId;
use crate::common::TimeoutStateMessage;
use crate::content::ContentModule;
use crate::content::ContentTime;
use crate::content::ControlledObject;
use crate::content::GameSupport;
use crate::content::MissionFailureReason;
use crate::content::NpcDirectives;
use crate::content::NpcDirectivesBase;
use crate::content::PlayerFarTrigger;
use crate::content::PlayerNearTrigger;
use crate::content::ReputationScale;
use crate::content::SolarKind;
use crate::content::SpacePop;
use crate::content::StateMachineEvents;
use crate::content::TimerTrigger;
use crate::content::TriggerGroup;
use crate::content::TriggerGroupBase;
use crate::content::TriggerMessage;
use crate::content::bases::BaseInfo;
use crate::content::directives::NpcDirective;
use crate::content::directives::NpcGotoDirective;
use crate::content::directives::NpcGotoPositionDirective;
use crate::content::directives::NpcStayInRangeDirective;
use crate::content::encounters::BattleShipSpawner;
use crate::content::encounters::BattleTrigger;
use crate::content::encounters::EncounterCommEvent;
use crate::content::encounters::EncounterDescription;
use crate::content::encounters::EncounterDescriptionReference;
use crate::content::encounters::EncounterDoneMessage;
use crate::content::encounters::EncounterDropLootMessage;
use crate::content::encounters::EncounterEventMessage;
use crate::content::encounters::EncounterGroup;
use crate::content::encounters::EncounterGroupBase;
use crate::content::encounters::EncounterLoot;
use crate::content::encounters::EncounterLootCreatedMessage;
use crate::content::encounters::EncounterLootDestroyedMessage;
use crate::content::encounters::EncounterLootDockedMessage;
use crate::content::encounters::EncounterLootDroppedMessage;
use crate::content::encounters::EncounterLootTractoredMessage;
use crate::content::encounters::EncounterLootVanishedMessage;
use crate::content::encounters::EncounterObject;
use crate::content::encounters::EncounterObjectList;
use crate::content::encounters::EncounterObjectState;
use crate::content::encounters::EncounterObjective;
use crate::content::encounters::EncounterObjectiveBase;
use crate::content::encounters::EncounterObjectiveFields;
use crate::content::encounters::EncounterObjectiveKind;
use crate::content::encounters::EncounterPartKind;
use crate::content::encounters::EncounterReturnTimeMessage;
use crate::content::encounters::EncounterRuleMessage;
use crate::content::encounters::EncounterShip;
use crate::content::encounters::EncounterShipDestroyedMessage;
use crate::content::encounters::EncounterShipGroupDestroyedMessage;
use crate::content::encounters::EncounterShipLastDestroyedMessage;
use crate::content::encounters::EncounterShipRole;
use crate::content::encounters::EncounterSolar;
use crate::content::encounters::EncounterSolarDestroyedMessage;
use crate::content::encounters::EncounterSpawnGroupMessage;
use crate::content::encounters::EncounterSpawner;
use crate::content::encounters::EncounterStartedMessage;
use crate::content::encounters::EncounterState;
use crate::content::encounters::EncounterText;
use crate::content::encounters::EncounterTextParameter;
use crate::content::encounters::EncounterTimedObjective;
use crate::content::encounters::EncounterTimerMessage;
use crate::content::encounters::IEncounterTextParameters;
use crate::content::encounters::LootGoal;
use crate::content::encounters::PreBattleEnd;
use crate::content::encounters::ShipCountTrigger;
use crate::content::encounters::ShipGroupSpawnKind;
use crate::content::encounters::ShipHealthTrigger;
use crate::content::meta_behaviors::MetaBehaviorInfo;
use crate::content::meta_behaviors::MetaBehaviorParameters;
use crate::content::meta_behaviors::MetaBehaviorType;
use crate::content::players::ContentPlayer;
use crate::content::space::NpcGroups;
use crate::server::DestroyType;
use crate::server::GameApi;
use crate::server::MissionMessageType;
use crate::server::ShipAi;
use crate::server::ShipAiOperation;
use crate::server::ShipAiSetZoneBehaviorParameters;
use crate::server::ZoneMode;
use crate::server::messages::CharacterLoadedMessage;
use crate::server::messages::DockedMessage;
use crate::server::messages::GroupMemberAddedMessage;
use crate::server::messages::HeartbeatMessage;
use crate::server::messages::ObjectDestroyedMessage;
use crate::server::messages::PlayerLaunchedMessage;
use crate::server::messages::SystemEnterMessage;
use crate::server::players::Player;
use crate::server::space::SpaceObjects;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_platform::FloatConversion;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct BattleEncounter {
    pub this: Weak<Self>,
    pub base: EncounterGroupBase,
    pub players_left_time: Cell<f32>,
    pub description_reference: Rc<EncounterDescriptionReference>,
}

impl BattleEncounter {
    pub const BATTLE_RADIUS: f32 = 3500.0;
    pub const OUTER_RADIUS: f32 = 9500.0;
    pub const COMM_RANGE_SQUARED: f32 = 100000000.0;
    pub const ALERT_RANGE: f32 = 10000.0;
    pub const SOLAR_SPAWN_RANGE: f32 = 7500.0;
    pub const SHIP_SPAWN_RANGE: f32 = 2500.0;
    pub const STAY_RANGE: f32 = 2000.0;
    pub const RETURN_TIME_MULTIPLAYER: f32 = 45.0;
    pub const END_DELAY: f32 = 5.0;
    pub const END_FLAGS_TIME: f32 = 120.0;
    pub const RETURN_TIME_INTERVAL: f32 = 5.0;
    pub fn new(description: &Rc<dyn EncounterDescription>) -> Rc<Self> {
        let encounter = Rc::new_cyclic(|this| {
            let base = EncounterGroupBase::new(description);
            Self {
                this: this.clone(),
                base,
                players_left_time: Cell::new(-1.0),
                description_reference: EncounterDescriptionReference::new(description.clone()),
            }
        });
        let group: Rc<dyn EncounterGroup> = encounter.clone();
        EncounterGroupBase::construct(&group);
        encounter
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn group(&self) -> Rc<dyn EncounterGroup> {
        self.rc()
    }
    fn get_trigger(
        &self,
        event: &Rc<dyn StateMachineEvent>,
        id: BattleTrigger,
    ) -> Option<Rc<TriggerMessage>> {
        let trigger =
            StateMachineEvents::get_state_message::<TriggerMessage>(event, self.get_state())?;
        if trigger.trigger != id {
            return None;
        }
        if trigger.last {
            self.remove_trigger(trigger.sender());
        }
        Some(trigger)
    }
    fn get_trigger_player(&self, trigger: &Rc<TriggerMessage>) -> Option<Rc<ContentPlayer>> {
        ContentPlayer::find_by_ship(trigger.ship)
    }
    fn clear_for_end(&self) -> bool {
        let count = self.base.objectives.borrow().len();
        if count > 0 && (count != 1 || !self.has_objective(EncounterObjectiveKind::ReturnToBattle))
        {
            return false;
        }
        if count == 1 {
            self.remove_objective(EncounterObjectiveKind::ReturnToBattle);
            self.players_left_time.set(-1.0);
        }
        true
    }
    fn go_to_main_battle(&self, comm_event: EncounterCommEvent) {
        let battle = self.description_reference.as_battle();
        battle
            .spawner
            .start_conditions(comm_event, &self.group(), None);
        let table = &battle.pre_battle.encounter_spawner_base().table;
        table
            .require(EncounterObjectiveKind::GuideToMainFromPre)
            .set_target(
                battle.required_system().get_id(),
                EncounterObjectiveFields::MARKER_VALUE,
                battle.main_position(),
            );
        self.insert_objective(
            EncounterObjectiveKind::GuideToMainBattle,
            &table.require(EncounterObjectiveKind::GuideToMainFromPre),
            0,
        );
        self.set_state_encounter_state(EncounterState::ToMainBattle);
    }
    fn drop_loot(&self, loot: &Rc<EncounterLoot>) {
        let drop: Rc<dyn StateMachineMessage> = EncounterDropLootMessage::new_object_ship(
            loot.get_object(),
            ContentPlayer::require(loot.carrier_client.get()).get_ship_id(),
        );
        self.send_immediate_message_state_machine_message_u32(&drop, self.base.loot.get_id());
    }
    fn on_any_state(&self, event: &Rc<dyn StateMachineEvent>) -> bool {
        if StateMachineEvents::get_controller_message::<HeartbeatMessage>(event).is_some() {
            self.update_objectives();
            return true;
        }
        if let Some(message) =
            StateMachineEvents::get_state_message::<EncounterRuleMessage>(event, self.get_state())
        {
            let rule = message.rule.borrow().clone();
            if rule.is_valid() {
                ContentModule::current().gcs_manager.add_sequence(&rule);
            }
            return true;
        }
        if let Some(launched) =
            StateMachineEvents::get_controller_message::<PlayerLaunchedMessage>(event)
        {
            self.on_player_entered(launched.client.get(), launched.system.get());
            return true;
        }
        if let Some(entered) =
            StateMachineEvents::get_controller_message::<SystemEnterMessage>(event)
        {
            self.on_player_entered(entered.client.get(), entered.system.get());
            return true;
        }
        if let Some(joined) =
            StateMachineEvents::get_controller_message::<GroupMemberAddedMessage>(event)
        {
            let players = self.get_player_map();
            if players.contains_key(&joined.base.client.get()) {
                self.on_player_ship(joined.base.client.get());
            }
            return true;
        }
        if let Some(encounter_event) =
            StateMachineEvents::get_state_message::<EncounterEventMessage>(event, self.get_state())
        {
            let players = self.get_player_map();
            if let Some(player) = players.get(&encounter_event.client) {
                let group_players = vec![player.clone()];
                self.on_players_changed(&group_players);
            }
            return true;
        }
        if let Some(load_data) =
            StateMachineEvents::get_controller_message::<CharacterLoadedMessage>(event)
        {
            let players = self.get_player_map();
            if let Some(player) = players.get(&load_data.client) {
                self.on_player(player);
            }
            return true;
        }
        if let Some(docked) = StateMachineEvents::get_controller_message::<DockedMessage>(event) {
            if GameApi::single_player()
                && self.base.engaged.get()
                && let Some(player) = ContentPlayer::find_by_ship(docked.ship.get())
            {
                let players = self.get_player_map();
                if players.contains_key(&player.client) {
                    self.base
                        .failure_reason
                        .set(MissionFailureReason::DockedDuringBattle);
                    self.set_state_encounter_state(EncounterState::Failed);
                }
            }
            return true;
        }
        if let Some(loot_created) = StateMachineEvents::get_state_message::<
            EncounterLootCreatedMessage,
        >(event, self.get_state())
        {
            let loot = self
                .base
                .loot
                .get(loot_created.base.object)
                .cast::<EncounterLoot>();
            if loot.kind.get() == EncounterPartKind::CriticalLoot {
                self.start_main_battle();
                self.start_solars();
                self.set_state_encounter_state(EncounterState::Loot);
                let r#type = match loot.goal.get() {
                    LootGoal::Destroy => EncounterObjectiveKind::DestroyLoot,
                    LootGoal::Tractor | LootGoal::Return => EncounterObjectiveKind::TractorLoot,
                    _ => return true,
                };
                let mut position = Vector::default();
                let mut orientation = Matrix3::default();
                let mut loot_system = SystemId::none();
                SpaceObjects::get_location_orientation(
                    loot.get_object(),
                    &mut position,
                    &mut orientation,
                );
                SpaceObjects::get_system(loot.base.object.get(), &mut loot_system);
                if let Some(objective) = self.find_objective(r#type) {
                    let objects = self.base.loot.find_loot_goal_encounter_part_kind_object_id_encounter_object_state_client_id(Some(loot.goal.get()), Some(EncounterPartKind::CriticalLoot), ObjectId::none(), Some(EncounterObjectState::Alive), ClientId::all());
                    objective.as_objects_objective().set_objects(
                        &objects,
                        &mut self.get_players(),
                        loot_system,
                        position,
                    );
                    self.restart_objective(
                        objective
                            .encounter_objective_base_base()
                            .objective_kind
                            .get(),
                    );
                } else {
                    let objects = EncounterObjectList::new();
                    let loot_object: Rc<dyn EncounterObject> = loot.clone();
                    objects.base.borrow_mut().push(loot_object);
                    let battle = self.description_reference.as_battle();
                    let table = &battle.spawner.encounter_spawner_base().table;
                    table.require(r#type).as_objects_objective().set_objects(
                        &objects,
                        &mut self.get_players(),
                        loot_system,
                        position,
                    );
                    self.add_objective(r#type, &table.require(r#type));
                }
            }
            return true;
        }
        if let Some(kill) =
            StateMachineEvents::get_controller_message::<ObjectDestroyedMessage>(event)
        {
            let players = self.get_player_map();
            if let Some(player) = players.get(&kill.owner_player.get()) {
                let offset = kill.position.get() - self.base.position.get();
                if offset.y * offset.y + offset.z * offset.z + offset.x * offset.x < 1.0e8
                    && self.base.mission().decrement_players_left() <= 0
                {
                    self.description_reference
                        .as_battle()
                        .spawner
                        .start_conditions(
                            EncounterCommEvent::GlobalFailOther,
                            &self.group(),
                            Some(player),
                        );
                    self.base.failure_reason.set(if GameApi::single_player() {
                        MissionFailureReason::PlayerDied
                    } else {
                        MissionFailureReason::GroupLivesExhausted
                    });
                    self.set_state_encounter_state(EncounterState::Failed);
                }
            }
            return true;
        }
        let system = self
            .description_reference
            .as_battle()
            .required_system()
            .get_id();
        if let Some(trigger) = self.get_trigger(event, BattleTrigger::PlayersLeft) {
            self.players_left_time
                .set(GameSupport::get_game_time() as f32);
            let battle = self.description_reference.as_battle();
            battle.spawner.start_conditions(
                EncounterCommEvent::LeftCombatArea,
                &self.group(),
                self.get_trigger_player(&trigger).as_ref(),
            );
            let objective = EncounterTimedObjective::new();
            objective.encounter_text_base().string_id.set(
                battle
                    .spawner
                    .encounter_spawner_base()
                    .table
                    .require(EncounterObjectiveKind::ReturnToBattle)
                    .encounter_text_base()
                    .string_id
                    .get(),
            );
            let return_time = ContentModule::current().battle_return_time.get();
            objective.set_target_i32_system_id_string_id_vector(
                FloatConversion::float_to_int(return_time),
                system,
                EncounterObjectiveFields::MARKER_VALUE,
                self.base.position.get(),
            );
            let objective: Rc<dyn EncounterObjective> = objective;
            self.insert_objective(EncounterObjectiveKind::ReturnToBattle, &objective, 0);
            let near: Rc<dyn IStateMachineMessageHandler> = PlayerNearTrigger::new(
                BattleTrigger::PlayersBack,
                self.get_id(),
                system,
                self.base.position.get(),
                self.base.radius.get() - 250.0,
                self.get_players(),
            );
            self.add_trigger(&near);
            let timer: Rc<dyn IStateMachineMessageHandler> = TimerTrigger::new(
                BattleTrigger::GiveUp,
                self.get_id(),
                ContentModule::current().battle_return_time.get(),
            );
            self.add_trigger(&timer);
            let update: Rc<dyn StateMachineMessage> = EncounterReturnTimeMessage::new();
            self.send_delayed_message_to_self(
                &update,
                Self::RETURN_TIME_INTERVAL,
                SmMessageScope::AnyState,
                0,
            );
            return true;
        }
        if let Some(players_back) = self.get_trigger(event, BattleTrigger::PlayersBack) {
            self.description_reference
                .as_battle()
                .spawner
                .start_conditions(
                    EncounterCommEvent::ReenteredCombatArea,
                    &self.group(),
                    self.get_trigger_player(&players_back).as_ref(),
                );
            self.send_temporary_objectives();
            if let Some(objective) = self.find_objective(EncounterObjectiveKind::ReturnToBattle) {
                self.remove_objective(EncounterObjectiveKind::ReturnToBattle);
                objective.delete();
            }
            let far: Rc<dyn IStateMachineMessageHandler> = PlayerFarTrigger::new(
                BattleTrigger::PlayersLeft,
                self.get_id(),
                system,
                self.base.position.get(),
                self.base.radius.get() + 250.0,
                self.get_players(),
            );
            self.add_state_trigger(&far);
            self.players_left_time.set(-1.0);
            return true;
        }
        if let Some(give_up) = self.get_trigger(event, BattleTrigger::GiveUp) {
            let players_left_time = self.players_left_time.get();
            if players_left_time != -1.0
                && GameSupport::get_time_difference(
                    players_left_time as f64,
                    GameSupport::get_game_time(),
                ) >= (ContentModule::current().battle_return_time.get() - 1.0) as f64
            {
                self.description_reference
                    .as_battle()
                    .spawner
                    .start_conditions(
                        EncounterCommEvent::GlobalFailCombatRange,
                        &self.group(),
                        self.get_trigger_player(&give_up).as_ref(),
                    );
                self.base.failure_reason.set(if GameApi::single_player() {
                    MissionFailureReason::RanFromBattle
                } else {
                    MissionFailureReason::GroupRanFromBattle
                });
                self.set_state_encounter_state(EncounterState::Failed);
                self.players_left_time.set(-1.0);
            }
            return true;
        }
        if StateMachineEvents::get_state_message::<EncounterReturnTimeMessage>(
            event,
            self.get_state(),
        )
        .is_some()
        {
            if self.players_left_time.get() == -1.0 {
                return true;
            }
            let Some(objective) = self.find_objective(EncounterObjectiveKind::ReturnToBattle)
            else {
                return true;
            };
            let elapsed = FloatConversion::double_to_int(GameSupport::get_time_difference(
                self.players_left_time.get() as f64,
                GameSupport::get_game_time(),
            ));
            self.remove_objective(EncounterObjectiveKind::ReturnToBattle);
            let seconds_left = ContentModule::current().battle_return_time.get() - elapsed as f32;
            if seconds_left > 0.0 {
                objective
                    .as_timed_objective()
                    .set_target_i32_system_id_string_id_vector(
                        FloatConversion::float_to_int(seconds_left),
                        system,
                        EncounterObjectiveFields::MARKER_VALUE,
                        self.base.position.get(),
                    );
                self.insert_objective(EncounterObjectiveKind::ReturnToBattle, &objective, 0);
                let update: Rc<dyn StateMachineMessage> = EncounterReturnTimeMessage::new();
                self.send_delayed_message_to_self(
                    &update,
                    Self::RETURN_TIME_INTERVAL,
                    SmMessageScope::AnyState,
                    0,
                );
            } else {
                objective.delete();
            }
            return true;
        }
        if let Some(ship_destroyed) = StateMachineEvents::get_state_message::<
            EncounterShipDestroyedMessage,
        >(event, self.get_state())
        {
            self.on_ship_destroyed(&self.base.ships.get(ship_destroyed.base.object));
            return true;
        }
        false
    }
    fn on_begin(&self, event: &Rc<dyn StateMachineEvent>) -> bool {
        if !StateMachineEvents::is_enter_event(event) {
            return false;
        }
        let started: Rc<dyn StateMachineMessage> = EncounterStartedMessage::new();
        self.send_immediate_message_state_machine_message_u32(
            &started,
            self.base.mission().get_id(),
        );
        let battle = self.description_reference.as_battle();
        let system = battle.required_system().get_id();
        let table = &battle.spawner.encounter_spawner_base().table;
        if battle.pre_battle.encounter_spawner_base().active.get() {
            table
                .require(EncounterObjectiveKind::GuideToPreBattle)
                .set_target(
                    system,
                    EncounterObjectiveFields::MARKER_VALUE,
                    battle.pre_battle.base.position.get(),
                );
            self.add_objective(
                EncounterObjectiveKind::GuideToPreBattle,
                &table.require(EncounterObjectiveKind::GuideToPreBattle),
            );
            self.set_state_encounter_state(EncounterState::ToPreBattle);
        } else {
            table
                .require(EncounterObjectiveKind::GuideToMainBattle)
                .set_target(
                    system,
                    EncounterObjectiveFields::MARKER_VALUE,
                    battle.main_position(),
                );
            self.add_objective(
                EncounterObjectiveKind::GuideToMainBattle,
                &table.require(EncounterObjectiveKind::GuideToMainBattle),
            );
            self.set_state_encounter_state(EncounterState::ToMainBattle);
        }
        self.base.radius.set(Self::BATTLE_RADIUS);
        for player in self.get_players() {
            if player.has_ship() {
                self.on_player_entered(player.client, player.required_system().get_id());
            }
        }
        true
    }
    fn on_to_pre_battle(&self, event: &Rc<dyn StateMachineEvent>) -> bool {
        let battle = self.description_reference.as_battle();
        let system = battle.required_system().get_id();
        let pre_battle_position = battle.pre_battle.base.position.get();
        if StateMachineEvents::is_enter_event(event) {
            self.base.position.set(pre_battle_position);
            let near: Rc<dyn IStateMachineMessageHandler> = PlayerNearTrigger::new(
                BattleTrigger::PreBattleNear,
                self.get_id(),
                system,
                pre_battle_position,
                Self::SHIP_SPAWN_RANGE,
                self.get_players(),
            );
            self.add_state_trigger(&near);
            let alert: Rc<dyn IStateMachineMessageHandler> = PlayerNearTrigger::new(
                BattleTrigger::PreBattleAlert,
                self.get_id(),
                system,
                pre_battle_position,
                Self::ALERT_RANGE,
                self.get_players(),
            );
            self.add_state_trigger(&alert);
            return true;
        }
        if self
            .get_trigger(event, BattleTrigger::PreBattleAlert)
            .is_some()
        {
            SpacePop::add_encounter_zone(
                battle.required_system().get_id(),
                pre_battle_position,
                Self::ALERT_RANGE,
            );
            self.base.engaged.set(true);
            return true;
        }
        if let Some(trigger) = self.get_trigger(event, BattleTrigger::PreBattleNear) {
            battle.spawner.start_conditions(
                EncounterCommEvent::PlayerInPreBattleSpawnRange,
                &self.group(),
                self.get_trigger_player(&trigger).as_ref(),
            );
            self.remove_objective(EncounterObjectiveKind::GuideToPreBattle);
            self.set_state_encounter_state(EncounterState::PreBattle);
            return true;
        }
        false
    }
    fn on_pre_battle(&self, event: &Rc<dyn StateMachineEvent>) -> bool {
        let description = self.description_reference.as_battle();
        let battle = description.pre_battle.clone();
        let spawner: Rc<dyn BattleShipSpawner> = battle.clone();
        if StateMachineEvents::is_enter_event(event) {
            let far: Rc<dyn IStateMachineMessageHandler> = PlayerFarTrigger::new(
                BattleTrigger::PlayersLeft,
                self.get_id(),
                description.required_system().get_id(),
                battle.base.position.get(),
                self.base.radius.get() + 250.0,
                self.get_players(),
            );
            self.add_state_trigger(&far);
            let groups = battle.base.groups.base.borrow().clone();
            if !groups.is_empty() {
                self.spawn_group(groups[0].get_id(), &spawner, BattleTrigger::PreBattleSpawn);
                for group in groups.iter().skip(1) {
                    if group.spawn_kind.get() == ShipGroupSpawnKind::AfterStart {
                        let spawn: Rc<dyn StateMachineMessage> =
                            EncounterSpawnGroupMessage::new_group(group.get_id());
                        self.send_delayed_message_to_self(
                            &spawn,
                            group.spawn_value.get() as f32,
                            SmMessageScope::CurrentState,
                            0,
                        );
                    }
                }
            }
            match battle.end_kind.get() {
                PreBattleEnd::Time => {
                    let trigger: Rc<dyn IStateMachineMessageHandler> = TimerTrigger::new(
                        BattleTrigger::PreBattleEnd,
                        self.get_id(),
                        battle.end_value.get() as f32,
                    );
                    self.add_state_trigger(&trigger);
                }
                PreBattleEnd::ShipCount => {
                    let trigger: Rc<dyn IStateMachineMessageHandler> = ShipCountTrigger::new(
                        BattleTrigger::PreBattleEnd,
                        self.get_id(),
                        self.base.ships.ships.clone(),
                        battle.end_value.get(),
                    );
                    self.add_state_trigger(&trigger);
                }
                PreBattleEnd::BigShipHealth => {
                    let trigger: Rc<dyn IStateMachineMessageHandler> = ShipHealthTrigger::new(
                        BattleTrigger::PreBattleEnd,
                        self.get_id(),
                        self.base.ships.ships.clone(),
                        battle.end_value.get(),
                        EncounterShipRole::Big,
                    );
                    self.add_state_trigger(&trigger);
                }
                _ => {}
            }
            return true;
        }
        if self
            .get_trigger(event, BattleTrigger::PreBattleEnd)
            .is_some()
        {
            if !battle.base.groups.has_waiting() {
                if !self
                    .base
                    .ships
                    .find_role_state_targets_only(None, EncounterObjectState::Alive, false)
                    .base
                    .borrow()
                    .is_empty()
                {
                    self.go_to_main_battle(EncounterCommEvent::SuccessNotKilledAllGoingToMain);
                } else if description
                    .main_battle
                    .battle_ship_spawner_base()
                    .groups
                    .has_waiting()
                {
                    self.go_to_main_battle(EncounterCommEvent::SuccessKilledAllGoingToMain);
                } else {
                    self.set_state_encounter_state(EncounterState::Success);
                }
            }
            return true;
        }
        if let Some(trigger) = self.get_trigger(event, BattleTrigger::PreBattleSpawn) {
            if battle.base.groups.has_waiting() || self.has_ship_objectives() {
                self.spawn_group(trigger.group, &spawner, BattleTrigger::PreBattleSpawn);
            }
            return true;
        }
        if let Some(message) = StateMachineEvents::get_state_message::<EncounterSpawnGroupMessage>(
            event,
            self.get_state(),
        ) {
            self.spawn_group(message.group, &spawner, BattleTrigger::PreBattleSpawn);
            return true;
        }
        if StateMachineEvents::get_state_message::<EncounterShipGroupDestroyedMessage>(
            event,
            self.get_state(),
        )
        .is_some()
        {
            return true;
        }
        if let Some(last_ship_destroyed) = StateMachineEvents::get_state_message::<
            EncounterShipLastDestroyedMessage,
        >(event, self.get_state())
        {
            self.on_ship_group_destroyed(last_ship_destroyed.base.object);
            if !battle.base.groups.has_waiting() && self.clear_for_end() {
                if description
                    .main_battle
                    .battle_ship_spawner_base()
                    .groups
                    .has_waiting()
                {
                    description.spawner.start_conditions(
                        EncounterCommEvent::SuccessKilledAllGoingToMain,
                        &self.group(),
                        None,
                    );
                    self.add_objective(
                        EncounterObjectiveKind::GuideToMainBattle,
                        &battle
                            .encounter_spawner_base()
                            .table
                            .require(EncounterObjectiveKind::GuideToMainFromPre),
                    );
                    self.set_state_encounter_state(EncounterState::ToMainBattle);
                } else {
                    self.set_state_encounter_state(EncounterState::Success);
                }
            }
            return true;
        }
        if StateMachineEvents::is_exit_event(event) {
            if EncounterState(self.get_next_state_default()) == EncounterState::ToMainBattle {
                self.base.radius.set(Self::OUTER_RADIUS);
                let stay = NpcStayInRangeDirective::new();
                stay.set_target(description.main_position(), Self::STAY_RANGE);
                let directive = NpcGotoPositionDirective::new();
                directive.set_target_vector_f32_f32_object_id_bool_bool(
                    description.main_position(),
                    750.0,
                    ContentTime::NOT_SET,
                    ObjectId::none(),
                    false,
                    true,
                );
                let stay: Rc<dyn NpcDirective> = stay;
                let directive: Rc<dyn NpcDirective> = directive;
                let objects = self.base.ships.find_role_state_targets_only(
                    None,
                    EncounterObjectState::Alive,
                    false,
                );
                let objects = objects.base.borrow().clone();
                for ship in objects {
                    let npc: Rc<dyn NpcDirectives> = ship.npc();
                    NpcGroups::break_formation(&npc);
                    npc.cancel_directives();
                    npc.add_directive(&stay);
                    npc.add_directive(&directive);
                    npc.restart_directives();
                }
            }
            return true;
        }
        false
    }
    fn on_to_main_battle(&self, event: &Rc<dyn StateMachineEvent>) -> bool {
        let battle = self.description_reference.as_battle();
        let system = battle.required_system().get_id();
        if StateMachineEvents::is_enter_event(event) {
            let target = battle.main_position();
            let old_center = self.base.position.get();
            let objectives = self.base.objectives.borrow().clone();
            for objective in objectives {
                let mut position = Vector::default();
                if objective.get_position(&mut position) && position.equal(old_center, 1.0) {
                    objective.set_position(target);
                }
            }
            self.base.position.set(target);
            if battle.pre_battle.encounter_spawner_base().active.get() {
                let far: Rc<dyn IStateMachineMessageHandler> = PlayerFarTrigger::new(
                    BattleTrigger::PlayersLeft,
                    self.get_id(),
                    system,
                    battle.main_position(),
                    self.base.radius.get() + 250.0,
                    self.get_players(),
                );
                self.add_state_trigger(&far);
            }
            let approach: Rc<dyn IStateMachineMessageHandler> = PlayerNearTrigger::new(
                BattleTrigger::MainBattleApproach,
                self.get_id(),
                system,
                battle.main_position(),
                Self::SOLAR_SPAWN_RANGE,
                self.get_players(),
            );
            self.add_state_trigger(&approach);
            let alert: Rc<dyn IStateMachineMessageHandler> = PlayerNearTrigger::new(
                BattleTrigger::MainBattleAlert,
                self.get_id(),
                system,
                battle.main_position(),
                Self::ALERT_RANGE,
                self.get_players(),
            );
            self.add_state_trigger(&alert);
            return true;
        }
        if let Some(message) = StateMachineEvents::get_state_message::<
            EncounterShipLastDestroyedMessage,
        >(event, self.get_state())
        {
            self.on_ship_group_destroyed(message.base.object);
            if !battle
                .main_battle
                .battle_ship_spawner_base()
                .groups
                .has_waiting()
                && !self.has_ship_objectives()
                && !self.has_loot_objectives()
            {
                self.set_state_encounter_state(EncounterState::Success);
            }
            return true;
        }
        if let Some(solar_destroyed) = StateMachineEvents::get_state_message::<
            EncounterSolarDestroyedMessage,
        >(event, self.get_state())
        {
            let solar = self
                .base
                .solars
                .get(solar_destroyed.object)
                .cast::<EncounterSolar>();
            if !self
                .base
                .solars
                .find_kind_state_targets_only(solar.kind.get(), EncounterObjectState::Alive, true)
                .base
                .borrow()
                .is_empty()
            {
                return true;
            }
            match solar.kind.get() {
                SolarKind::Big => self.remove_objective(EncounterObjectiveKind::KillBigSolar),
                SolarKind::Defensive => {
                    self.remove_objective(EncounterObjectiveKind::KillOtherSolars)
                }
                _ => {}
            }
            if !self
                .base
                .solars
                .find_kind_state_targets_only(SolarKind::None, EncounterObjectState::Alive, true)
                .base
                .borrow()
                .is_empty()
            {
                return true;
            }
            if self.base.objectives.borrow().len() == 1
                && self.has_objective(EncounterObjectiveKind::DontKillShips)
            {
                self.remove_objective(EncounterObjectiveKind::DontKillShips);
            }
            if !battle
                .main_battle
                .battle_ship_spawner_base()
                .groups
                .has_waiting()
                && !self.has_loot_objectives()
                && !self.has_ship_objectives()
            {
                if self.has_objective(EncounterObjectiveKind::ReturnToBattle) {
                    self.remove_objective(EncounterObjectiveKind::ReturnToBattle);
                    self.players_left_time.set(-1.0);
                }
                self.set_state_encounter_state(EncounterState::Success);
            }
            return true;
        }
        if let Some(trigger) = self.get_trigger(event, BattleTrigger::MainBattleApproach) {
            battle.spawner.start_conditions(
                EncounterCommEvent::PlayerInMainBattleSolarSpawnRange,
                &self.group(),
                self.get_trigger_player(&trigger).as_ref(),
            );
            let groups = battle.main_solars.groups.borrow().clone();
            self.spawn_solars(&groups);
            let close: Rc<dyn IStateMachineMessageHandler> = PlayerNearTrigger::new(
                BattleTrigger::MainBattleClose,
                self.get_id(),
                system,
                battle.main_position(),
                Self::SHIP_SPAWN_RANGE,
                self.get_players(),
            );
            self.add_state_trigger(&close);
            return true;
        }
        if self
            .get_trigger(event, BattleTrigger::MainBattleAlert)
            .is_some()
        {
            SpacePop::add_encounter_zone(
                battle.required_system().get_id(),
                battle.main_position(),
                Self::ALERT_RANGE,
            );
            self.base.engaged.set(true);
            return true;
        }
        if let Some(main_battle_close) = self.get_trigger(event, BattleTrigger::MainBattleClose) {
            battle.spawner.start_conditions(
                EncounterCommEvent::PlayerInMainBattleShipSpawnRange,
                &self.group(),
                self.get_trigger_player(&main_battle_close).as_ref(),
            );
            self.set_state_encounter_state(EncounterState::MainBattle);
            return true;
        }
        if StateMachineEvents::is_exit_event(event) {
            self.remove_objective(EncounterObjectiveKind::GuideToMainBattle);
            return true;
        }
        false
    }
    fn on_main_battle(&self, event: &Rc<dyn StateMachineEvent>) -> bool {
        let description = self.description_reference.as_battle();
        let battle = description.main_battle.clone();
        let system = description.required_system().get_id();
        if StateMachineEvents::is_enter_event(event) {
            self.base.radius.set(Self::BATTLE_RADIUS);
            let table = &description.main_solars.base.table;
            let defensive_solars = self.base.solars.find_kind_state_targets_only(
                SolarKind::Defensive,
                EncounterObjectState::Alive,
                true,
            );
            if !defensive_solars.base.borrow().is_empty() {
                let objective = table.require(EncounterObjectiveKind::KillOtherSolars);
                objective.as_objects_objective().set_objects(
                    &defensive_solars,
                    &mut self.get_players(),
                    system,
                    self.base.position.get(),
                );
                self.add_objective(EncounterObjectiveKind::KillOtherSolars, &objective);
            }
            let big_solars = self.base.solars.find_kind_state_targets_only(
                SolarKind::Big,
                EncounterObjectState::Alive,
                true,
            );
            if !big_solars.base.borrow().is_empty() {
                let objective = table.require(EncounterObjectiveKind::KillBigSolar);
                objective.as_objects_objective().set_objects(
                    &big_solars,
                    &mut self.get_players(),
                    system,
                    self.base.position.get(),
                );
                self.add_objective(EncounterObjectiveKind::KillBigSolar, &objective);
            }
            let groups = battle
                .battle_ship_spawner_base()
                .groups
                .base
                .borrow()
                .clone();
            if !groups.is_empty() {
                if groups[0].spawn_kind.get() != ShipGroupSpawnKind::AfterStart {
                    self.spawn_group(groups[0].get_id(), &battle, BattleTrigger::MainBattleSpawn);
                }
                for group in groups.iter() {
                    if group.spawn_kind.get() == ShipGroupSpawnKind::AfterStart {
                        let spawn: Rc<dyn StateMachineMessage> =
                            EncounterSpawnGroupMessage::new_group(group.get_id());
                        self.send_delayed_message_to_self(
                            &spawn,
                            group.spawn_value.get() as f32,
                            SmMessageScope::CurrentState,
                            0,
                        );
                    }
                }
            }
            let far: Rc<dyn IStateMachineMessageHandler> = PlayerFarTrigger::new(
                BattleTrigger::PlayersLeft,
                self.get_id(),
                system,
                description.main_position(),
                self.base.radius.get() + 250.0,
                self.get_players(),
            );
            self.add_state_trigger(&far);
            return true;
        }
        if let Some(trigger) = self.get_trigger(event, BattleTrigger::MainBattleSpawn) {
            if battle.battle_ship_spawner_base().groups.has_waiting() || self.has_ship_objectives()
            {
                self.spawn_group(trigger.group, &battle, BattleTrigger::MainBattleSpawn);
            }
            return true;
        }
        if let Some(message) = StateMachineEvents::get_state_message::<EncounterSpawnGroupMessage>(
            event,
            self.get_state(),
        ) {
            self.spawn_group(message.group, &battle, BattleTrigger::MainBattleSpawn);
            return true;
        }
        if let Some(last_ship_destroyed) = StateMachineEvents::get_state_message::<
            EncounterShipLastDestroyedMessage,
        >(event, self.get_state())
        {
            self.on_ship_group_destroyed(last_ship_destroyed.base.object);
            if !battle.battle_ship_spawner_base().groups.has_waiting() && self.clear_for_end() {
                self.set_state_encounter_state(EncounterState::Success);
            }
            return true;
        }
        if let Some(solar_destroyed) = StateMachineEvents::get_state_message::<
            EncounterSolarDestroyedMessage,
        >(event, self.get_state())
        {
            let solar = self
                .base
                .solars
                .get(solar_destroyed.object)
                .cast::<EncounterSolar>();
            if self
                .base
                .solars
                .find_kind_state_targets_only(solar.kind.get(), EncounterObjectState::Alive, true)
                .base
                .borrow()
                .is_empty()
            {
                match solar.kind.get() {
                    SolarKind::Big => self.remove_objective(EncounterObjectiveKind::KillBigSolar),
                    SolarKind::Defensive => {
                        self.remove_objective(EncounterObjectiveKind::KillOtherSolars)
                    }
                    _ => {}
                }
                if self.base.objectives.borrow().len() == 1
                    && self.has_objective(EncounterObjectiveKind::DontKillShips)
                {
                    self.remove_objective(EncounterObjectiveKind::DontKillShips);
                }
                if !battle.battle_ship_spawner_base().groups.has_waiting() && self.clear_for_end() {
                    self.set_state_encounter_state(EncounterState::Success);
                }
            }
            return true;
        }
        false
    }
    fn on_loot(&self, event: &Rc<dyn StateMachineEvent>) -> bool {
        if StateMachineEvents::is_enter_event(event)
            || StateMachineEvents::get_controller_message::<DockedMessage>(event).is_some()
        {
            return true;
        }
        if let Some(message) =
            StateMachineEvents::get_state_message::<EncounterEventMessage>(event, self.get_state())
        {
            let client = message.client;
            let players = self.get_player_map();
            if players.get(&client).is_some_and(|player| player.has_ship()) {
                let objects = self
                    .base
                    .loot
                    .find_loot_goal_encounter_part_kind_object_id_encounter_object_state_client_id(
                        None,
                        Some(EncounterPartKind::CriticalLoot),
                        ObjectId::none(),
                        Some(EncounterObjectState::Carried),
                        client,
                    );
                let first = objects.base.borrow().first().cloned();
                if let Some(first) = first {
                    self.drop_loot(&first.cast::<EncounterLoot>());
                }
            }
            return false;
        }
        let description = self.description_reference.as_battle();
        if let Some(tractored) = StateMachineEvents::get_state_message::<
            EncounterLootTractoredMessage,
        >(event, self.get_state())
        {
            let loot = self
                .base
                .loot
                .get(tractored.base.object)
                .cast::<EncounterLoot>();
            match loot.goal.get() {
                LootGoal::Destroy => self.drop_loot(&loot),
                LootGoal::Return => 'goal: {
                    let player = ContentPlayer::require_by_ship(tractored.base.ship);
                    let players = self.get_player_map();
                    if !players.contains_key(&player.client) {
                        self.drop_loot(&loot);
                        break 'goal;
                    }
                    self.remove_objective(EncounterObjectiveKind::TractorLoot);
                    let owner = ContentPlayer::require(loot.carrier_client.get());
                    let base = BaseInfo::require(
                        description.encounter_description_base().offer_base.get(),
                    );
                    let mut from = owner.required_ship().get_position();
                    let dock = base.find_dock_object(&mut from);
                    let mut position = Vector::default();
                    let mut orientation = Matrix3::default();
                    SpaceObjects::get_location_orientation(dock, &mut position, &mut orientation);
                    let mut ids = vec![dock];
                    let objective = description
                        .spawner
                        .encounter_spawner_base()
                        .table
                        .require(EncounterObjectiveKind::ReturnLoot);
                    objective.as_objects_objective().set_object_ids(
                        &mut ids,
                        self.get_players(),
                        base.get_system().get_id(),
                        position,
                    );
                    self.add_objective(EncounterObjectiveKind::ReturnLoot, &objective);
                }
                LootGoal::Tractor => {
                    let player = ContentPlayer::require_by_ship(tractored.base.ship);
                    let players = self.get_player_map();
                    if players.contains_key(&player.client) {
                        self.remove_objective(EncounterObjectiveKind::TractorLoot);
                        self.set_state_encounter_state(EncounterState::Success);
                    } else {
                        self.drop_loot(&loot);
                    }
                }
                _ => {}
            }
            return true;
        }
        if let Some(loot_dropped) = StateMachineEvents::get_state_message::<
            EncounterLootDroppedMessage,
        >(event, self.get_state())
        {
            let loot = self
                .base
                .loot
                .get(loot_dropped.base.object)
                .cast::<EncounterLoot>();
            let goal = loot.goal.get();
            if goal != LootGoal::Destroy && goal != LootGoal::Tractor && goal != LootGoal::Return {
                return true;
            }
            let mut position = Vector::default();
            let mut orientation = Matrix3::default();
            let mut system = SystemId::none();
            SpaceObjects::get_location_orientation(
                loot.base.object.get(),
                &mut position,
                &mut orientation,
            );
            SpaceObjects::get_system(loot.get_object(), &mut system);
            if goal == LootGoal::Return {
                self.remove_objective(EncounterObjectiveKind::ReturnLoot);
                self.remove_objective(EncounterObjectiveKind::TractorLoot);
                let objects = EncounterObjectList::new();
                let loot_object: Rc<dyn EncounterObject> = loot.clone();
                objects.base.borrow_mut().push(loot_object);
                let objective = description
                    .spawner
                    .encounter_spawner_base()
                    .table
                    .require(EncounterObjectiveKind::TractorLoot);
                objective.as_objects_objective().set_objects(
                    &objects,
                    &mut self.get_players(),
                    system,
                    position,
                );
                self.add_objective(EncounterObjectiveKind::TractorLoot, &objective);
            } else {
                let r#type = if goal == LootGoal::Destroy {
                    EncounterObjectiveKind::DestroyLoot
                } else {
                    EncounterObjectiveKind::TractorLoot
                };
                let Some(found) = self.find_objective(r#type) else {
                    return true;
                };
                let objects = self
                    .base
                    .loot
                    .find_loot_goal_encounter_part_kind_object_id_encounter_object_state_client_id(
                        Some(goal),
                        Some(EncounterPartKind::CriticalLoot),
                        ObjectId::none(),
                        Some(EncounterObjectState::Alive),
                        ClientId::all(),
                    );
                let objective = found.as_objects_objective();
                objective.set_objects(&objects, &mut self.get_players(), system, position);
                self.restart_objective(
                    objective
                        .encounter_objective_base_base()
                        .objective_kind
                        .get(),
                );
            }
            return true;
        }
        if let Some(destroyed) = StateMachineEvents::get_state_message::<
            EncounterLootDestroyedMessage,
        >(event, self.get_state())
        {
            match self
                .base
                .loot
                .get(destroyed.base.object)
                .cast::<EncounterLoot>()
                .goal
                .get()
            {
                LootGoal::Destroy => {
                    self.remove_objective(EncounterObjectiveKind::DestroyLoot);
                    self.set_state_encounter_state(EncounterState::Success);
                }
                LootGoal::Tractor => {
                    self.remove_objective(EncounterObjectiveKind::TractorLoot);
                    description.spawner.start_conditions(
                        EncounterCommEvent::GlobalFailDestroyedCriticalLoot,
                        &self.group(),
                        ContentPlayer::find_by_ship(destroyed.base.ship).as_ref(),
                    );
                    self.base
                        .failure_reason
                        .set(MissionFailureReason::CargoDestroyed);
                    self.set_state_encounter_state(EncounterState::Failed);
                }
                LootGoal::Return => {
                    self.remove_objective(EncounterObjectiveKind::TractorLoot);
                    description.spawner.start_conditions(
                        EncounterCommEvent::GlobalFailDestroyedCriticalLoot,
                        &self.group(),
                        ContentPlayer::find_by_ship(destroyed.base.ship).as_ref(),
                    );
                    self.base
                        .failure_reason
                        .set(MissionFailureReason::EscapePodDestroyed);
                    self.set_state_encounter_state(EncounterState::Failed);
                }
                _ => {}
            }
            return true;
        }
        if let Some(loot_vanished) = StateMachineEvents::get_state_message::<
            EncounterLootVanishedMessage,
        >(event, self.get_state())
        {
            match self
                .base
                .loot
                .get(loot_vanished.base.object)
                .cast::<EncounterLoot>()
                .goal
                .get()
            {
                LootGoal::Destroy => self
                    .base
                    .failure_reason
                    .set(MissionFailureReason::DestroyTargetAbandoned),
                LootGoal::Tractor => self
                    .base
                    .failure_reason
                    .set(MissionFailureReason::TractorTargetAbandoned),
                LootGoal::Return => self
                    .base
                    .failure_reason
                    .set(MissionFailureReason::EscapePodAbandoned),
                _ => {}
            }
            self.set_state_encounter_state(EncounterState::Failed);
            return true;
        }
        if let Some(kill) =
            StateMachineEvents::get_controller_message::<ObjectDestroyedMessage>(event)
        {
            let players = self.get_player_map();
            if players.contains_key(&kill.owner_player.get()) {
                let objects = self
                    .base
                    .loot
                    .find_loot_goal_encounter_part_kind_object_id_encounter_object_state_client_id(
                        None,
                        Some(EncounterPartKind::CriticalLoot),
                        ObjectId::none(),
                        None,
                        ClientId::all(),
                    );
                let loot = objects
                    .base
                    .borrow()
                    .first()
                    .map(|first| first.cast::<EncounterLoot>());
                if let Some(loot) = loot
                    && loot.base.state.get() == EncounterObjectState::Carried
                    && loot.carrier_client.get() == kill.owner_player.get()
                {
                    self.base
                        .failure_reason
                        .set(MissionFailureReason::EscapePodDestroyedInTransit);
                    self.set_state_encounter_state(EncounterState::Failed);
                }
            }
            return false;
        }
        if let Some(docked) = StateMachineEvents::get_state_message::<EncounterLootDockedMessage>(
            event,
            self.get_state(),
        ) {
            if self
                .base
                .loot
                .get(docked.base.object)
                .cast::<EncounterLoot>()
                .goal
                .get()
                != LootGoal::Return
            {
                return true;
            }
            if docked.target == description.encounter_description_base().offer_base.get() {
                self.remove_objective(EncounterObjectiveKind::ReturnLoot);
                self.set_state_encounter_state(EncounterState::Success);
                return true;
            }
            self.base
                .failure_reason
                .set(MissionFailureReason::EscapePodAtWrongBase);
            self.set_state_encounter_state(EncounterState::Failed);
            return true;
        }
        false
    }
    fn on_end(&self, event: &Rc<dyn StateMachineEvent>, state: EncounterState) -> bool {
        if StateMachineEvents::is_enter_event(event) {
            if state == EncounterState::Done {
                self.clean_up();
                return true;
            }
            if state == EncounterState::Success {
                self.description_reference
                    .as_battle()
                    .spawner
                    .start_conditions(EncounterCommEvent::GlobalSuccess, &self.group(), None);
            }
            let timeout: Rc<dyn StateMachineMessage> = TimeoutStateMessage::new();
            self.send_delayed_message_to_self(
                &timeout,
                Self::END_DELAY,
                SmMessageScope::CurrentState,
                0,
            );
            return true;
        }
        if state != EncounterState::Done
            && StateMachineEvents::get_state_message::<TimeoutStateMessage>(event, self.get_state())
                .is_some()
        {
            let receiver = self.base.mission().get_id();
            if state == EncounterState::Success {
                self.on_timeout();
                let done: Rc<dyn StateMachineMessage> = EncounterDoneMessage::new();
                self.send_delayed_message_state_machine_message_f32_u32(&done, 0.001, receiver);
            } else {
                let failed: Rc<dyn StateMachineMessage> =
                    EncounterTimerMessage::new_value(self.base.failure_reason.get());
                self.send_delayed_message_state_machine_message_f32_u32(&failed, 0.001, receiver);
            }
            self.set_state_encounter_state(EncounterState::Done);
            return true;
        }
        self.get_trigger(event, BattleTrigger::PlayersBack)
            .is_some()
    }
    pub fn on_players_changed(&self, players: &[Rc<ContentPlayer>]) {
        let ship_list =
            self.base
                .ships
                .find_role_state_targets_only(None, EncounterObjectState::Alive, false);
        let ship_list = ship_list.base.borrow().clone();
        for ship in ship_list {
            for player in players {
                Player::mark_object(player.client, ship.npc().get_id(), false);
            }
        }
        let solar_list = self.base.solars.find_kind_state_targets_only(
            SolarKind::None,
            EncounterObjectState::Alive,
            false,
        );
        let solar_list = solar_list.base.borrow().clone();
        for solar in solar_list {
            for player in players {
                Player::mark_object(player.client, solar.get_object(), false);
            }
        }
        let loot_list = self
            .base
            .loot
            .find_loot_goal_encounter_part_kind_object_id_encounter_object_state_client_id(
                None,
                None,
                ObjectId::none(),
                Some(EncounterObjectState::Alive),
                ClientId::all(),
            );
        let loot_list = loot_list.base.borrow().clone();
        for item in loot_list {
            for player in players {
                Player::mark_object(player.client, item.get_object(), false);
            }
        }
        for player in players {
            let carried = self
                .base
                .loot
                .find_loot_goal_encounter_part_kind_object_id_encounter_object_state_client_id(
                    None,
                    None,
                    ObjectId::none(),
                    Some(EncounterObjectState::Carried),
                    player.client,
                );
            let carried = carried.base.borrow().clone();
            for carried_object in carried {
                let loot = carried_object.cast::<EncounterLoot>();
                Player::remove_cargo(loot.carrier_client.get(), loot.cargo_id.get(), 1);
            }
        }
    }
    pub fn on_timeout(&self) {
        let parameters: Rc<dyn IEncounterTextParameters> = self.rc();
        let text = self
            .description_reference
            .as_battle()
            .encounter_description_base()
            .reward_text
            .get_text(&parameters);
        let players = self.get_players();
        for player in players.iter() {
            if player.has_ship() {
                let offset = player.get_position() - self.base.position.get();
                if offset.y * offset.y + offset.z * offset.z + offset.x * offset.x
                    < Self::ALERT_RANGE * Self::ALERT_RANGE
                {
                    player.clamp_attitudes.set(true);
                    player.no_trade_lane_attacks.set(false);
                    player.clamp_attitudes_timer.set(Self::END_FLAGS_TIME);
                    continue;
                }
            }
            player.clear_restrictions();
        }
        Player::display_mission_message(
            players[0].client,
            &text,
            MissionMessageType::Success,
            true,
        );
    }
    pub fn spawn_group(
        &self,
        id: i32,
        spawner: &Rc<dyn BattleShipSpawner>,
        trigger: BattleTrigger,
    ) {
        let groups = spawner
            .battle_ship_spawner_base()
            .groups
            .base
            .borrow()
            .clone();
        let Some(index) = groups.iter().position(|candidate| candidate.get_id() == id) else {
            return;
        };
        if groups[index].spawned.get() {
            return;
        }
        let group = groups[index].clone();
        if group.ends_ship_objectives.get() {
            self.start_main_battle();
        }
        self.spawn_ships(&group, index != 0);
        let objects = self.base.ships.find_group(group.get_id());
        self.add_ship_objectives(&objects, &spawner.encounter_spawner_base().table);
        if group.attitude.get() > ReputationScale::NEUTRAL {
            if !self.base.friendly_spawned.get() {
                self.description_reference
                    .as_battle()
                    .spawner
                    .start_conditions(EncounterCommEvent::FirstFriendlySpawn, &self.group(), None);
                self.base.friendly_spawned.set(true);
            }
        } else if !self.base.big_ship_spawned.get() || !self.base.defensive_spawned.get() {
            let mut has_defensive_ship = false;
            let mut has_big_ship = false;
            for ship in objects.base.borrow().iter() {
                let role = ship.cast::<EncounterShip>().role.get();
                if role == EncounterShipRole::Defensive {
                    has_defensive_ship = true;
                } else if role == EncounterShipRole::Big {
                    has_big_ship = true;
                }
            }
            if !self.base.big_ship_spawned.get() && has_big_ship {
                self.description_reference
                    .as_battle()
                    .spawner
                    .start_conditions(EncounterCommEvent::FirstBigShipSpawn, &self.group(), None);
                self.base.big_ship_spawned.set(true);
            } else if !self.base.defensive_spawned.get() && has_defensive_ship {
                self.description_reference
                    .as_battle()
                    .spawner
                    .start_conditions(
                        EncounterCommEvent::FirstDefensiveShipSpawn,
                        &self.group(),
                        None,
                    );
                self.base.defensive_spawned.set(true);
            }
        }
        let mut next_index = index + 1;
        while next_index < groups.len() && groups[next_index].spawned.get() {
            next_index += 1;
        }
        if next_index == groups.len() {
            return;
        }
        let next = groups[next_index].clone();
        let none_left =
            ShipCountTrigger::new(trigger, self.get_id(), self.base.ships.ships.clone(), 0);
        none_left.base.group.set(next.get_id());
        let none_left: Rc<dyn IStateMachineMessageHandler> = none_left;
        self.add_state_trigger(&none_left);
        match next.spawn_kind.get() {
            ShipGroupSpawnKind::AfterPrevious => {
                let spawn: Rc<dyn StateMachineMessage> =
                    EncounterSpawnGroupMessage::new_group(next.get_id());
                self.send_delayed_message_to_self(
                    &spawn,
                    next.spawn_value.get() as f32,
                    SmMessageScope::CurrentState,
                    0,
                );
            }
            ShipGroupSpawnKind::ShipsLeft => {
                let ships_left_trigger = ShipCountTrigger::new(
                    trigger,
                    self.get_id(),
                    self.base.ships.ships.clone(),
                    next.spawn_value.get(),
                );
                ships_left_trigger.base.group.set(next.get_id());
                let ships_left_trigger: Rc<dyn IStateMachineMessageHandler> = ships_left_trigger;
                self.add_state_trigger(&ships_left_trigger);
            }
            _ => {}
        }
    }
    pub fn on_player_entered(&self, client: ClientId, system: SystemId) {
        let players = self.get_player_map();
        if let Some(player) = players.get(&client)
            && player.has_ship()
        {
            let event = if system == self.get_system() {
                EncounterCommEvent::InSpaceInSystem
            } else {
                EncounterCommEvent::InSpaceNotInSystem
            };
            self.description_reference
                .as_battle()
                .spawner
                .start_conditions(event, &self.group(), Some(player));
        }
    }
}

impl TriggerGroup for BattleEncounter {
    fn trigger_group_base(&self) -> &TriggerGroupBase {
        &self.base.base
    }
    fn trigger_group_rc(&self) -> Rc<dyn TriggerGroup> {
        self.rc()
    }
    fn destruct_default(&self) {
        self.description_reference.delete();
        crate::content::encounters::encounter_group_destruct_default(self);
    }
}

impl EncounterGroup for BattleEncounter {
    fn encounter_group_base(&self) -> &EncounterGroupBase {
        &self.base
    }
    fn encounter_group_rc(&self) -> Rc<dyn EncounterGroup> {
        self.rc()
    }
    fn handle_event_state_machine_event_encounter_state(
        &self,
        event: &Rc<dyn StateMachineEvent>,
        state: EncounterState,
    ) -> bool {
        match state {
            EncounterState::Any => return self.on_any_state(event),
            EncounterState::Start => self.on_start(event, state),
            EncounterState::Wait => self.on_wait(event, state),
            EncounterState::Ready => self.on_ready(event, state),
            EncounterState::Begin => return self.on_begin(event),
            EncounterState::ToPreBattle => return self.on_to_pre_battle(event),
            EncounterState::PreBattle => return self.on_pre_battle(event),
            EncounterState::ToMainBattle => return self.on_to_main_battle(event),
            EncounterState::MainBattle => return self.on_main_battle(event),
            EncounterState::Loot => return self.on_loot(event),
            EncounterState::Success | EncounterState::Failed | EncounterState::Done => {
                return self.on_end(event, state);
            }
            _ => {}
        }
        false
    }
    fn clean_up(&self) {
        let battle = self.description_reference.as_battle();
        if battle.pre_battle.encounter_spawner_base().active.get() {
            SpacePop::remove_encounter_zone(
                battle.required_system().get_id(),
                battle.pre_battle.base.position.get(),
                Self::ALERT_RANGE,
            );
        }
        SpacePop::remove_encounter_zone(
            battle.required_system().get_id(),
            battle.main_position(),
            Self::ALERT_RANGE,
        );
        let ship_list =
            self.base
                .ships
                .find_role_state_targets_only(None, EncounterObjectState::Alive, false);
        let parameters = ShipAiSetZoneBehaviorParameters::new();
        parameters.mode.set(ZoneMode::Clear);
        let operation: Rc<dyn ShipAiOperation> = parameters;
        let ship_list = ship_list.base.borrow().clone();
        for ship in ship_list {
            let npc = ship.npc();
            npc.despawn_time.set(24.0);
            ShipAi::submit_state(npc.get_id(), &operation);
            let directives: Rc<dyn NpcDirectives> = npc.clone();
            if !NpcDirectivesBase::is_follower(&directives) {
                let behavior: Rc<dyn MetaBehaviorInfo> =
                    MetaBehaviorParameters::new_type_owner(MetaBehaviorType::Wander, Some(&npc));
                npc.set_behavior(&behavior, true);
            }
        }
        let solar_list = self.base.solars.find_kind_state_targets_only(
            SolarKind::None,
            EncounterObjectState::Alive,
            false,
        );
        let solar_list = solar_list.base.borrow().clone();
        for solar in solar_list {
            battle
                .required_system()
                .set_far_solar(solar.get_object(), true);
        }
        let loot_list = self
            .base
            .loot
            .find_loot_goal_encounter_part_kind_object_id_encounter_object_state_client_id(
                None,
                None,
                ObjectId::none(),
                Some(EncounterObjectState::Alive),
                ClientId::all(),
            );
        let loot_list = loot_list.base.borrow().clone();
        for encounter_object in loot_list {
            if encounter_object.cast::<EncounterLoot>().kind.get()
                != EncounterPartKind::CriticalLoot
            {
                SpaceObjects::set_invincible(encounter_object.get_object(), false, true, 0.0);
            } else {
                SpaceObjects::destroy(encounter_object.get_object(), DestroyType::Vanish);
            }
        }
        self.on_players_changed(&self.get_players());
    }
}

impl IStateMachineGroup for BattleEncounter {
    fn state_machine_group_state(&self) -> Rc<StateMachineGroupState> {
        crate::content::trigger_group_state_machine_group_state(self)
    }
    fn remove_state_machine(&self, machine: Option<&Rc<dyn IStateMachineMessageHandler>>) {
        crate::content::trigger_group_emove_state_machine(self, machine)
    }
    fn remove_dying_machines(&self) {
        crate::content::trigger_group_emove_dying_machines(self)
    }
}

impl IStateMachineMessageHandler for BattleEncounter {}

impl IStateMachine for BattleEncounter {
    fn state_machine_state(&self) -> Rc<StateMachineState> {
        crate::content::trigger_group_state_machine_state(self)
    }
    fn delete(&self) {
        crate::content::trigger_group_delete(self)
    }
    fn process(&self, event: &Rc<dyn StateMachineEvent>) {
        crate::content::trigger_group_process(self, event)
    }
    fn handle_event(&self, event: &Rc<dyn StateMachineEvent>, state: i32) -> bool {
        crate::content::encounters::encounter_group_handle_event(self, event, state)
    }
    fn handle_state_change(&self) {
        crate::content::trigger_group_handle_state_change(self)
    }
    fn get_state(&self) -> i32 {
        crate::content::trigger_group_get_state(self)
    }
    fn start(&self) {
        crate::content::trigger_group_start(self)
    }
}

impl IMessageHandler for BattleEncounter {
    fn message_handler_state(&self) -> Rc<MessageHandlerState> {
        crate::content::trigger_group_message_handler_state(self)
    }
    fn receive_message(&self, message: Option<&Rc<dyn StateMachineMessage>>) {
        crate::content::trigger_group_eceive_message(self, message)
    }
    fn get_id(&self) -> u32 {
        crate::content::trigger_group_get_id(self)
    }
}

impl IEncounterTextParameters for BattleEncounter {
    fn append_parameter(
        &self,
        parameter: EncounterTextParameter,
        text: &Rc<FormattedText>,
    ) -> bool {
        self.description_reference
            .as_battle()
            .append_parameter(parameter, text)
    }
}
