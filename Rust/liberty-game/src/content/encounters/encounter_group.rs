use crate::GameRandom;
use crate::common::AttackWeapons;
use crate::common::ClientId;
use crate::common::FormattedStringIds;
use crate::common::FormattedText;
use crate::common::IStateMachineGroup;
use crate::common::IStateMachineMessageHandler;
use crate::common::ObjectId;
use crate::common::ObjectTypeSet;
use crate::common::StateMachineEvent;
use crate::common::StringId;
use crate::common::SystemId;
use crate::common::VisitState;
use crate::common::ai::NpcCreationType;
use crate::content::ContentModule;
use crate::content::ContentTime;
use crate::content::ControlledObject;
use crate::content::Formation;
use crate::content::MissionFailureReason;
use crate::content::MissionShip;
use crate::content::MissionSolar;
use crate::content::NpcDirectives;
use crate::content::NpcDirectivesInfo;
use crate::content::NpcNameInfo;
use crate::content::NpcNames;
use crate::content::NpcObjectInfo;
use crate::content::NpcReputation;
use crate::content::NpcReputationInfo;
use crate::content::NpcShipInfo;
use crate::content::ObjectObjective6;
use crate::content::ReputationInstance;
use crate::content::ReputationScale;
use crate::content::SolarKind;
use crate::content::StateMachineEvents;
use crate::content::TriggerGroup;
use crate::content::TriggerGroupBase;
use crate::content::comms::GcsLine;
use crate::content::directives::NpcDirective;
use crate::content::directives::NpcGotoDirective;
use crate::content::directives::NpcGotoPositionDirective;
use crate::content::directives::NpcStayInRangeDirective;
use crate::content::encounters::BattleEncounter;
use crate::content::encounters::EncounterCommLine;
use crate::content::encounters::EncounterCommReceiver;
use crate::content::encounters::EncounterDescription;
use crate::content::encounters::EncounterDescriptionReference;
use crate::content::encounters::EncounterKind;
use crate::content::encounters::EncounterLoot;
use crate::content::encounters::EncounterLootMachine;
use crate::content::encounters::EncounterObject;
use crate::content::encounters::EncounterObjectBase;
use crate::content::encounters::EncounterObjectList;
use crate::content::encounters::EncounterObjectMachine;
use crate::content::encounters::EncounterObjectPart;
use crate::content::encounters::EncounterObjectState;
use crate::content::encounters::EncounterObjective;
use crate::content::encounters::EncounterObjectiveBase;
use crate::content::encounters::EncounterObjectiveClass;
use crate::content::encounters::EncounterObjectiveKind;
use crate::content::encounters::EncounterPartKind;
use crate::content::encounters::EncounterRuleTable;
use crate::content::encounters::EncounterShip;
use crate::content::encounters::EncounterShipGroup;
use crate::content::encounters::EncounterShipMachine;
use crate::content::encounters::EncounterShipRole;
use crate::content::encounters::EncounterSolar;
use crate::content::encounters::EncounterSolarGroup;
use crate::content::encounters::EncounterSolarMachine;
use crate::content::encounters::EncounterStartMessage;
use crate::content::encounters::EncounterState;
use crate::content::encounters::IEncounterTextParameters;
use crate::content::encounters::LootGoal;
use crate::content::missions::Mission;
use crate::content::missions::MissionObjective;
use crate::content::missions::MissionObjectiveType;
use crate::content::missions::MissionPlayer;
use crate::content::missions::ObjectObjective;
use crate::content::missions::ObjectObjectiveBase;
use crate::content::missions::ObjectiveList;
use crate::content::missions::ObjectiveListBase;
use crate::content::missions::RouteObjectiveSettings;
use crate::content::players::ContentPlayer;
use crate::content::random_missions::RandomMission;
use crate::content::space::NpcGroups;
use crate::content::space::RoutePlanning;
use crate::content::systems::SystemInfo;
use crate::server::AttackTarget;
use crate::server::GameApi;
use crate::server::ObjectiveKind;
use crate::server::ObjectiveState;
use crate::server::Reputations;
use crate::server::ShipAi;
use crate::server::ShipAiDirectivePriority;
use crate::server::ShipAiOperation;
use crate::server::ShipAiPersonality;
use crate::server::ShipAiPersonalityToughnessType;
use crate::server::ShipAiSetPersonalityParameters;
use crate::server::StateGraphs;
use crate::server::StateGraphsGraphType;
use crate::server::players::Player;
use crate::server::space::SpaceObjects;
use crate::server::space::SpaceObjectsPositionSelectionType;
use crate::server::space::SpaceObjectsSolarInfo;
use crate::server::space::StarSystems;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

pub struct EncounterGroupBase {
    pub base: TriggerGroupBase,
    pub solars: Rc<EncounterSolarMachine>,
    pub ships: Rc<EncounterShipMachine>,
    pub loot: Rc<EncounterLootMachine>,
    pub tasks: Rc<dyn ObjectiveList>,
    pub objectives: RefCell<Vec<Rc<dyn EncounterObjective>>>,
    pub mission: Option<Weak<dyn RandomMission>>,
    pub description: Rc<EncounterDescriptionReference>,
    pub position: Cell<Vector>,
    pub radius: Cell<f32>,
    pub defensive_spawned: Cell<bool>,
    pub big_ship_spawned: Cell<bool>,
    pub friendly_spawned: Cell<bool>,
    pub engaged: Cell<bool>,
    pub failure_reason: Cell<MissionFailureReason>,
}

impl EncounterGroupBase {
    pub const NO_ATTITUDE: f32 = -2.0;
    pub const HOSTILE_ATTITUDE: f32 = -0.9;
    const IDS_DESTROY_SOLARS_ROUTE_FIRST: StringId = StringId(13063);
    const IDS_ASSASSINATE_SHIP_ROUTE_FIRST: StringId = StringId(13060);
    const IDS_ASSASSINATE_SOLAR_ROUTE_FIRST: StringId = StringId(13066);
    const ROUTE_TEXTS: i32 = 3;
    const IDS_MISSION_COMMISSION: StringId = StringId(13015);
    pub fn new(description: &Rc<dyn EncounterDescription>) -> Self {
        let module = ContentModule::current();
        let base = TriggerGroupBase::new(&module.required_message_router());
        let mission = description.mission();
        let reference = EncounterDescriptionReference::new(description.clone());
        if !GameApi::single_player() {
            module
                .battle_return_time
                .set(BattleEncounter::RETURN_TIME_MULTIPLAYER);
        }
        let tasks: Rc<dyn ObjectiveList> = ObjectiveListBase::new_rc();
        Self {
            base,
            solars: EncounterSolarMachine::new_unregistered(0),
            ships: EncounterShipMachine::new_unregistered(0),
            loot: EncounterLootMachine::new_unregistered(0),
            tasks,
            objectives: RefCell::new(Vec::new()),
            mission: Some(Rc::downgrade(&mission)),
            description: reference,
            position: Cell::new(Vector::default()),
            radius: Cell::new(BattleEncounter::BATTLE_RADIUS),
            defensive_spawned: Cell::new(false),
            big_ship_spawned: Cell::new(false),
            friendly_spawned: Cell::new(false),
            engaged: Cell::new(false),
            failure_reason: Cell::new(MissionFailureReason::default()),
        }
    }
    pub fn mission(&self) -> Rc<dyn RandomMission> {
        self.mission
            .as_ref()
            .and_then(Weak::upgrade)
            .expect("The encounter belongs to no mission.")
    }
    pub fn construct(group: &Rc<dyn EncounterGroup>) {
        TriggerGroupBase::construct(&(group.clone() as Rc<dyn TriggerGroup>));
        let machine_group: Rc<dyn IStateMachineGroup> = group.clone();
        let base = group.encounter_group_base();
        let id = group.get_id();
        let machines: [Rc<dyn EncounterObjectMachine>; 3] =
            [base.solars.clone(), base.ships.clone(), base.loot.clone()];
        for machine in machines {
            machine.encounter_object_machine_base().owner.set(id);
            let handler: Rc<dyn IStateMachineMessageHandler> = machine.clone();
            <dyn IStateMachineMessageHandler>::construct_i_state_machine_message_handler(&handler);
            <dyn IStateMachineGroup>::add_state_machine(&machine_group, &handler);
        }
    }
    pub fn create_encounter(description: &Rc<dyn EncounterDescription>) -> Rc<dyn EncounterGroup> {
        BattleEncounter::new(description)
    }
    pub fn drop_path_objectives(objectives: &Rc<dyn ObjectiveList>, changed: &mut bool) {
        if objectives.front_type() == MissionObjectiveType::Object {
            *changed = true;
        }
        while objective_count(objectives) > 0
            && objectives.front_type() == MissionObjectiveType::Object
        {
            objectives.delete_front();
        }
    }
    pub fn equal_objectives(
        objectives: &Rc<dyn ObjectiveList>,
        first: i32,
        last: i32,
        tasks: &Rc<dyn ObjectiveList>,
    ) -> bool {
        if last.wrapping_sub(first) != objective_count(tasks) {
            return false;
        }
        for index in 0..objective_count(tasks) {
            if !objective_at(objectives, first + index)
                .is_same_objective(&objective_at(tasks, index))
            {
                return false;
            }
        }
        true
    }
    pub fn find_task(tasks: &Rc<dyn ObjectiveList>, index: i32) -> i32 {
        let mut index = index;
        let list = tasks.objective_list_base().base.borrow().clone();
        for task in list {
            if task.get_objective_type() == MissionObjectiveType::Object {
                index += 1;
                break;
            }
        }
        index
    }
}

pub trait EncounterGroup: TriggerGroup + IEncounterTextParameters {
    fn encounter_group_base(&self) -> &EncounterGroupBase;
    fn encounter_group_rc(&self) -> Rc<dyn EncounterGroup>;
    fn state(&self) -> EncounterState {
        EncounterState(self.get_state())
    }
    fn set_state_encounter_state(&self, state: EncounterState) {
        self.set_state_i32(state.0);
    }
    fn handle_event_state_machine_event_encounter_state(
        &self,
        event: &Rc<dyn StateMachineEvent>,
        state: EncounterState,
    ) -> bool {
        encounter_group_handle_event_state_machine_event_encounter_state(self, event, state)
    }
    fn clean_up(&self) {
        encounter_group_clean_up(self)
    }
    fn is_running(&self) -> bool {
        encounter_group_is_running(self)
    }
    fn on_start(&self, event: &Rc<dyn StateMachineEvent>, state: EncounterState) {
        encounter_group_on_start(self, event, state)
    }
    fn on_wait(&self, event: &Rc<dyn StateMachineEvent>, state: EncounterState) {
        encounter_group_on_wait(self, event, state)
    }
    fn on_ready(&self, event: &Rc<dyn StateMachineEvent>, state: EncounterState) {
        encounter_group_on_ready(self, event, state)
    }
    fn get_system(&self) -> SystemId {
        encounter_group_get_system(self)
    }
    fn get_players(&self) -> Vec<Rc<ContentPlayer>> {
        self.encounter_group_base().mission().get_players()
    }
    fn get_player_map(&self) -> BTreeMap<ClientId, Rc<ContentPlayer>> {
        self.encounter_group_base().mission().get_player_map()
    }
    fn test_rule(
        &self,
        for_speaker: bool,
        rule: &Rc<EncounterCommLine>,
        player: Option<&Rc<ContentPlayer>>,
    ) -> bool {
        encounter_group_test_rule(self, for_speaker, rule, player)
    }
    fn add_objective(
        &self,
        r#type: EncounterObjectiveKind,
        objective: &Rc<dyn EncounterObjective>,
    ) {
        objective
            .encounter_objective_base_base()
            .objective_kind
            .set(r#type);
        let base = self.encounter_group_base();
        let task = objective.create(&base.mission(), &self.encounter_group_rc());
        task.update_text();
        base.objectives.borrow_mut().push(objective.clone());
        base.tasks
            .objective_list_base()
            .base
            .borrow_mut()
            .push(task);
        self.update_objectives();
    }
    fn insert_objective(
        &self,
        r#type: EncounterObjectiveKind,
        objective: &Rc<dyn EncounterObjective>,
        objective_index: i32,
    ) {
        objective
            .encounter_objective_base_base()
            .objective_kind
            .set(r#type);
        let base = self.encounter_group_base();
        let task = objective.create(&base.mission(), &self.encounter_group_rc());
        task.update_text();
        let task_index = EncounterGroupBase::find_task(&base.tasks, objective_index);
        base.objectives
            .borrow_mut()
            .insert(objective_index as usize, objective.clone());
        base.tasks
            .objective_list_base()
            .base
            .borrow_mut()
            .insert(task_index as usize, task);
        self.update_objectives();
    }
    fn restart_objective(&self, r#type: EncounterObjectiveKind) {
        let index = self.find_objective_index(r#type);
        if index < 0 {
            return;
        }
        let base = self.encounter_group_base();
        let task_index = EncounterGroupBase::find_task(&base.tasks, index);
        let objective = base.objectives.borrow_mut().remove(index as usize);
        base.tasks.delete_range(task_index, task_index + 1);
        self.insert_objective(r#type, &objective, index);
    }
    fn remove_objective(&self, r#type: EncounterObjectiveKind) {
        let index = self.find_objective_index(r#type);
        if index < 0 {
            return;
        }
        let base = self.encounter_group_base();
        let task_index = EncounterGroupBase::find_task(&base.tasks, index);
        base.objectives.borrow_mut().remove(index as usize);
        base.tasks.delete_range(task_index, task_index + 1);
        self.update_objectives();
    }
    fn find_objective_index(&self, r#type: EncounterObjectiveKind) -> i32 {
        self.encounter_group_base()
            .objectives
            .borrow()
            .iter()
            .position(|objective| {
                objective
                    .encounter_objective_base_base()
                    .objective_kind
                    .get()
                    == r#type
            })
            .map_or(-1, |index| index as i32)
    }
    fn find_objective(&self, r#type: EncounterObjectiveKind) -> Option<Rc<dyn EncounterObjective>> {
        let index = self.find_objective_index(r#type);
        if index < 0 {
            None
        } else {
            Some(self.encounter_group_base().objectives.borrow()[index as usize].clone())
        }
    }
    fn has_objective(&self, r#type: EncounterObjectiveKind) -> bool {
        self.find_objective_index(r#type) >= 0
    }
    fn has_ship_objectives(&self) -> bool {
        self.has_objective(EncounterObjectiveKind::KillBigShips)
            || self.has_objective(EncounterObjectiveKind::KillBigSolar)
            || self.has_objective(EncounterObjectiveKind::KillShips)
            || self.has_objective(EncounterObjectiveKind::KillOtherSolars)
    }
    fn has_loot_objectives(&self) -> bool {
        self.has_objective(EncounterObjectiveKind::DestroyLoot)
            || self.has_objective(EncounterObjectiveKind::TractorLoot)
            || self.has_objective(EncounterObjectiveKind::ReturnLoot)
            || self.has_objective(EncounterObjectiveKind::JettisonLoot)
    }
    fn update_objectives(&self) {
        encounter_group_update_objectives(self)
    }
    fn send_temporary_objectives(&self) {
        encounter_group_send_temporary_objectives(self)
    }
    fn update_player(&self, client: ClientId) {
        encounter_group_update_player(self, client)
    }
    fn update_path(&self, player: &Rc<MissionPlayer>, changed: &mut bool) {
        encounter_group_update_path(self, player, changed)
    }
    fn on_player(&self, player: &Rc<ContentPlayer>) {
        encounter_group_on_player(self, player)
    }
    fn on_player_ship(&self, client: ClientId) {
        encounter_group_on_player_ship(self, client)
    }
    fn start_main_battle(&self) {
        self.remove_objective(EncounterObjectiveKind::KillShips);
        self.remove_objective(EncounterObjectiveKind::KillBigShips);
        let base = self.encounter_group_base();
        let objects =
            base.ships
                .find_role_state_targets_only(None, EncounterObjectState::Alive, true);
        let objects = objects.base.borrow().clone();
        for encounter_object in objects {
            let ship = base
                .ships
                .get(encounter_object.encounter_object_base().object.get());
            ship.encounter_object_base().is_target.set(false);
            for player in self.get_players() {
                Player::mark_object(
                    player.client,
                    ship.encounter_object_base().object.get(),
                    false,
                );
            }
        }
    }
    fn start_solars(&self) {
        self.remove_objective(EncounterObjectiveKind::KillBigSolar);
        self.remove_objective(EncounterObjectiveKind::KillOtherSolars);
        let base = self.encounter_group_base();
        let objects = base.solars.find_kind_state_targets_only(
            SolarKind::None,
            EncounterObjectState::Alive,
            true,
        );
        let objects = objects.base.borrow().clone();
        for encounter_object in objects {
            let solar = base
                .solars
                .get(encounter_object.encounter_object_base().object.get());
            solar.encounter_object_base().is_target.set(false);
            for player in self.get_players() {
                Player::mark_object(
                    player.client,
                    solar.encounter_object_base().object.get(),
                    false,
                );
            }
        }
    }
    fn on_ship_group_destroyed(&self, ship: ObjectId) {
        let base = self.encounter_group_base();
        let role = base.ships.get(ship).cast::<EncounterShip>().role.get();
        if role == EncounterShipRole::Big {
            if base
                .ships
                .find_role_state_targets_only(
                    Some(EncounterShipRole::Big),
                    EncounterObjectState::Alive,
                    true,
                )
                .base
                .borrow()
                .is_empty()
            {
                self.remove_objective(EncounterObjectiveKind::KillBigShips);
            }
        } else if role == EncounterShipRole::Defensive
            && base
                .ships
                .find_role_state_targets_only(
                    Some(EncounterShipRole::Defensive),
                    EncounterObjectState::Alive,
                    true,
                )
                .base
                .borrow()
                .is_empty()
        {
            self.remove_objective(EncounterObjectiveKind::KillShips);
        }
    }
    fn add_ship_objectives(&self, ships: &Rc<EncounterObjectList>, table: &Rc<EncounterRuleTable>) {
        let base = self.encounter_group_base();
        let mut has_target = false;
        let system = base.description.description().required_system().get_id();
        let list = ships.base.borrow().clone();
        for encounter_object in list {
            if !encounter_object.encounter_object_base().is_target.get() {
                continue;
            }
            let ship = encounter_object.cast::<EncounterShip>();
            let r#type = if ship.role.get() == EncounterShipRole::Defensive {
                EncounterObjectiveKind::KillShips
            } else {
                EncounterObjectiveKind::KillBigShips
            };
            match self.find_objective(r#type) {
                None => {
                    if table.contains_key(r#type) {
                        let rule = table.require(r#type);
                        rule.as_objects_objective().set_objects(
                            ships,
                            &mut self.get_players(),
                            system,
                            base.position.get(),
                        );
                        self.add_objective(r#type, &rule);
                    }
                }
                Some(objective) => {
                    let objects = base.ships.find_role_state_targets_only(
                        Some(ship.role.get()),
                        EncounterObjectState::Alive,
                        true,
                    );
                    objective.as_objects_objective().set_objects(
                        &objects,
                        &mut self.get_players(),
                        system,
                        base.position.get(),
                    );
                    self.restart_objective(
                        objective
                            .encounter_objective_base_base()
                            .objective_kind
                            .get(),
                    );
                }
            }
            self.remove_objective(EncounterObjectiveKind::DontKillShips);
            has_target = true;
            break;
        }
        let first_attitude = ships
            .base
            .borrow()
            .first()
            .map(|first| first.encounter_object_base().attitude.get());
        if first_attitude.is_some_and(|attitude| attitude < ReputationScale::NEUTRAL)
            && table.contains_key(EncounterObjectiveKind::DontKillShips)
            && !has_target
            && !self.has_objective(EncounterObjectiveKind::DontKillShips)
            && !self.has_objective(EncounterObjectiveKind::KillShips)
            && !self.has_objective(EncounterObjectiveKind::KillBigShips)
        {
            self.add_objective(
                EncounterObjectiveKind::DontKillShips,
                &table.require(EncounterObjectiveKind::DontKillShips),
            );
        }
    }
    fn on_ship_destroyed(&self, ship: &Rc<dyn EncounterObject>) {
        encounter_group_on_ship_destroyed(self, ship)
    }
    fn spawn_loot(&self, part: &Rc<EncounterObjectPart>) {
        encounter_group_spawn_loot(self, part)
    }
    fn spawn_ships(&self, group: &Rc<EncounterShipGroup>, main_battle: bool) {
        encounter_group_spawn_ships(self, group, main_battle)
    }
    fn spawn_solars(&self, groups: &[Rc<EncounterSolarGroup>]) {
        encounter_group_spawn_solars(self, groups)
    }
    fn spawn_solar(&self, group: &Rc<EncounterSolarGroup>) {
        encounter_group_spawn_solar(self, group)
    }
}

pub fn encounter_group_destruct_default<This: EncounterGroup + ?Sized>(this: &This) {
    let base = this.encounter_group_base();
    base.description.delete();
    base.tasks.delete();
    crate::content::trigger_group_destruct_default(this);
}

pub fn encounter_group_handle_event<This: EncounterGroup + ?Sized>(
    this: &This,
    event: &Rc<dyn StateMachineEvent>,
    state: i32,
) -> bool {
    this.handle_event_state_machine_event_encounter_state(event, EncounterState(state))
}

pub fn encounter_group_handle_event_state_machine_event_encounter_state<
    This: EncounterGroup + ?Sized,
>(
    this: &This,
    event: &Rc<dyn StateMachineEvent>,
    state: EncounterState,
) -> bool {
    if state == EncounterState::Start {
        this.on_start(event, state);
    } else if state == EncounterState::Wait {
        this.on_wait(event, state);
    } else if state == EncounterState::Ready {
        this.on_ready(event, state);
    }
    false
}

pub fn encounter_group_clean_up<This: EncounterGroup + ?Sized>(_this: &This) {}

pub fn encounter_group_is_running<This: EncounterGroup + ?Sized>(this: &This) -> bool {
    let state = this.state();
    !(state == EncounterState::Success
        || state == EncounterState::Failed
        || state == EncounterState::Done)
}

pub fn encounter_group_on_start<This: EncounterGroup + ?Sized>(
    this: &This,
    event: &Rc<dyn StateMachineEvent>,
    state: EncounterState,
) {
    if state == EncounterState::Start && StateMachineEvents::is_enter_event(event) {
        this.set_state_encounter_state(EncounterState::Wait);
    }
}

pub fn encounter_group_on_wait<This: EncounterGroup + ?Sized>(
    this: &This,
    event: &Rc<dyn StateMachineEvent>,
    state: EncounterState,
) {
    if state == EncounterState::Wait
        && StateMachineEvents::get_state_message::<EncounterStartMessage>(event, this.get_state())
            .is_some()
    {
        this.set_state_encounter_state(EncounterState::Ready);
    }
}

pub fn encounter_group_on_ready<This: EncounterGroup + ?Sized>(
    this: &This,
    event: &Rc<dyn StateMachineEvent>,
    state: EncounterState,
) {
    if state == EncounterState::Ready && StateMachineEvents::is_enter_event(event) {
        this.set_state_encounter_state(EncounterState::Begin);
    }
}

pub fn encounter_group_get_system<This: EncounterGroup + ?Sized>(this: &This) -> SystemId {
    let base = this.encounter_group_base();
    if objective_count(&base.tasks) > 0 {
        let mut system = SystemId::none();
        let objectives = base.objectives.borrow().clone();
        for objective in objectives {
            if objective.get_system(&mut system) {
                return system;
            }
        }
    }
    base.description.description().required_system().get_id()
}

pub fn encounter_group_test_rule<This: EncounterGroup + ?Sized>(
    this: &This,
    for_speaker: bool,
    rule: &Rc<EncounterCommLine>,
    player: Option<&Rc<ContentPlayer>>,
) -> bool {
    let base = this.encounter_group_base();
    let line = rule.gcs_line_base();
    if for_speaker {
        match rule.speaker.get() {
            EncounterCommReceiver::Base => {
                let description = base.description.description();
                line.sender.set(ObjectId::none());
                line.costume_id
                    .set(description.encounter_description_base().mc_costume.get());
                line.voice
                    .set(description.encounter_description_base().voice.get());
                line.sender_name_id
                    .set(EncounterGroupBase::IDS_MISSION_COMMISSION);
                return true;
            }
            EncounterCommReceiver::BigSolar => {
                let objects = base.solars.find_kind_state_targets_only(
                    SolarKind::Big,
                    EncounterObjectState::Alive,
                    false,
                );
                let first = objects.base.borrow().first().cloned();
                let Some(first) = first else {
                    return false;
                };
                line.sender.set(first.get_object());
                return true;
            }
            EncounterCommReceiver::BigShip => {
                let ships = base.ships.ships.base.borrow().clone();
                for ship in ships {
                    if ship.cast::<EncounterShip>().role.get() == EncounterShipRole::Big {
                        line.sender.set(ship.get_object());
                        return true;
                    }
                }
                return false;
            }
            EncounterCommReceiver::DefensiveShip => {
                let ships = base.ships.ships.base.borrow().clone();
                for ship in ships {
                    if ship.cast::<EncounterShip>().role.get() == EncounterShipRole::Defensive
                        && ship.encounter_object_base().state.get() == EncounterObjectState::Alive
                    {
                        line.sender.set(ship.get_object());
                        return true;
                    }
                }
                return false;
            }
            EncounterCommReceiver::FriendlyShip => {
                let ships = base.ships.ships.base.borrow().clone();
                for ship in ships {
                    if ship.encounter_object_base().attitude.get() > ReputationScale::NEUTRAL
                        && ship.encounter_object_base().state.get() == EncounterObjectState::Alive
                    {
                        line.sender.set(ship.get_object());
                        return true;
                    }
                }
                return false;
            }
            _ => {}
        }
        return false;
    }
    let audience = rule.audience.get();
    match audience {
        EncounterCommReceiver::Player => {
            rule.base
                .clients
                .borrow_mut()
                .push(player.expect("The rule has no player.").client);
            true
        }
        EncounterCommReceiver::AllPlayers => {
            for other_player in this.get_players() {
                rule.base.clients.borrow_mut().push(other_player.client);
            }
            true
        }
        EncounterCommReceiver::PlayersInSystem | EncounterCommReceiver::PlayersOutOfSystem => {
            let in_system = audience == EncounterCommReceiver::PlayersInSystem;
            for other_player in this.get_players() {
                if other_player.has_ship()
                    && (other_player.required_system().get_id() == this.get_system()) == in_system
                {
                    rule.base.clients.borrow_mut().push(other_player.client);
                }
            }
            true
        }
        EncounterCommReceiver::PlayersInRange | EncounterCommReceiver::PlayersOutOfRange => {
            let in_range = audience == EncounterCommReceiver::PlayersInRange;
            let center = match player {
                Some(player) => player.required_ship().get_position(),
                None => base.position.get(),
            };
            for other_player in this.get_players() {
                if other_player.has_ship() {
                    let distance =
                        (other_player.required_ship().get_position() - center).magnitude_squared();
                    if if in_range {
                        distance <= BattleEncounter::COMM_RANGE_SQUARED
                    } else {
                        distance > BattleEncounter::COMM_RANGE_SQUARED
                    } {
                        rule.base.clients.borrow_mut().push(other_player.client);
                    }
                }
            }
            true
        }
        _ => false,
    }
}

pub fn encounter_group_update_objectives<This: EncounterGroup + ?Sized>(this: &This) {
    let players = this.get_players();
    for player in players {
        if player.get_system_id() == this.get_system() {
            this.update_player(player.client);
        }
    }
}

pub fn encounter_group_send_temporary_objectives<This: EncounterGroup + ?Sized>(this: &This) {
    let players = this.get_players();
    let mission = this.encounter_group_base().mission();
    for player in players {
        mission
            .require_player(player.client)
            .send_temporary_objective();
    }
}

pub fn encounter_group_update_player<This: EncounterGroup + ?Sized>(this: &This, client: ClientId) {
    let base = this.encounter_group_base();
    let mission = base.mission();
    let Some(player) = mission.get_player(client) else {
        return;
    };
    let objectives: Rc<dyn ObjectiveList> = player.objectives.clone();
    let owner = player.required_record();
    let mut changed = false;
    let mut first = 0;
    if !owner.has_ship() && first != objective_count(&objectives) {
        first += 1;
    }
    while first != objective_count(&objectives)
        && objective_at(&objectives, first).get_objective_type() == MissionObjectiveType::Object
    {
        first += 1;
    }
    let mut last = first;
    while last != objective_count(&objectives)
        && objective_at(&objectives, last).get_objective_type() != MissionObjectiveType::Number
        && objective_at(&objectives, last).get_objective_type() != MissionObjectiveType::Object
    {
        last += 1;
    }
    if !EncounterGroupBase::equal_objectives(&objectives, first, last, &base.tasks) {
        objectives.delete_range(first, last);
        let owner_mission: Rc<dyn Mission> = mission.clone();
        objectives.insert_clones(first, &base.tasks, Some(owner_mission));
        changed = true;
    }
    if owner.required_system().get_id() != this.get_system() {
        return;
    }
    let mut path_changed = false;
    if owner.has_ship() && owner.required_ship().in_trade_lane() {
        if !player.in_trade_lane.get() {
            player.in_trade_lane.set(true);
            if objective_count(&objectives) > 0 {
                let objective = objective_at(&objectives, 0);
                if objective.get_objective_type() == MissionObjectiveType::Object
                    && (owner.get_position() - object_objective_position(&objective))
                        .magnitude_squared()
                        < 1000000.0
                {
                    objectives.delete_front();
                    path_changed = true;
                }
            }
        }
    } else {
        player.in_trade_lane.set(false);
        this.update_path(&player, &mut path_changed);
        if path_changed {
            let mut path_point_count = 0;
            while path_point_count < objective_count(&objectives)
                && objective_at(&objectives, path_point_count).get_objective_type()
                    == MissionObjectiveType::Object
            {
                path_point_count += 1;
            }
            if path_point_count == 1 && path_point_count < objective_count(&objectives) {
                let next = objective_at(&objectives, path_point_count)
                    .mission_objective_base()
                    .objective
                    .clone();
                let state = next.state.get();
                next.state.set(ObjectiveState {
                    queued: true,
                    queue_again: true,
                    ..state
                });
            }
        }
    }
    let mut mission_changed = false;
    if !GameApi::single_player() {
        mission.update_players_left_objective(&player, &mut mission_changed);
    }
    if changed || path_changed || mission_changed {
        player.send_objectives();
    }
}

pub fn encounter_group_update_path<This: EncounterGroup + ?Sized>(
    this: &This,
    player: &Rc<MissionPlayer>,
    changed: &mut bool,
) {
    let base = this.encounter_group_base();
    let objectives: Rc<dyn ObjectiveList> = player.objectives.clone();
    let mut target = Vector::default();
    let first_objective = base.objectives.borrow().first().cloned();
    let Some(objective) = first_objective.filter(|objective| objective.get_position(&mut target))
    else {
        if objective_count(&objectives) > 0 {
            EncounterGroupBase::drop_path_objectives(&objectives, changed);
        }
        return;
    };
    let system = SystemInfo::require(this.get_system());
    let owner = player.required_record();
    if owner.get_position().equal(Vector::new(0.0, 0.0, 0.0), 1.0) {
        return;
    }
    let mut waypoints = Vec::new();
    RoutePlanning::plan_waypoints(&system, owner.get_position(), target, &mut waypoints, 0.1);
    let first_ids = match base
        .description
        .description()
        .encounter_description_base()
        .kind
    {
        EncounterKind::DestroySolars => StringId(
            EncounterGroupBase::IDS_DESTROY_SOLARS_ROUTE_FIRST
                .0
                .wrapping_add(GameRandom::index(EncounterGroupBase::ROUTE_TEXTS) as u32),
        ),
        EncounterKind::AssassinateShip => StringId(
            EncounterGroupBase::IDS_ASSASSINATE_SHIP_ROUTE_FIRST
                .0
                .wrapping_add(GameRandom::index(EncounterGroupBase::ROUTE_TEXTS) as u32),
        ),
        EncounterKind::AssassinateSolar => StringId(
            EncounterGroupBase::IDS_ASSASSINATE_SOLAR_ROUTE_FIRST
                .0
                .wrapping_add(GameRandom::index(EncounterGroupBase::ROUTE_TEXTS) as u32),
        ),
    };
    let after_first = !owner.has_ship() && objective_count(&objectives) > 0;
    let mut nearest_dock_object = ObjectId::none();
    if objective
        .encounter_objective_base_base()
        .objective_kind
        .get()
        == EncounterObjectiveKind::ReturnLoot
    {
        const MAX_OBJECTS: usize = 32;
        let mut dock_objects = [ObjectId::none(); MAX_OBJECTS];
        let mut dock_object_count: u32 = 0;
        StarSystems::scan_objects(
            system.get_id(),
            &mut dock_objects,
            MAX_OBJECTS as u32,
            target,
            0.0,
            ObjectTypeSet::dockable(),
            &mut dock_object_count,
        );
        nearest_dock_object = dock_objects[0];
    }
    let first_state = ObjectiveState {
        kind: ObjectiveKind::Step,
        queued: owner.has_ship(),
        queue_again: owner.has_ship(),
        ..ObjectiveState::default()
    };
    *changed = base.mission().set_route_objectives(
        &system,
        &waypoints,
        &objectives,
        RouteObjectiveSettings {
            first_ids,
            lane_ids: FormattedStringIds::IDS_SPACE,
            point_ids: FormattedStringIds::IDS_SPACE,
            first_state,
            lane_state: ObjectiveState {
                kind: ObjectiveKind::Hidden,
                ..ObjectiveState::default()
            },
            point_state: ObjectiveState {
                kind: ObjectiveKind::Step,
                ..ObjectiveState::default()
            },
        },
        nearest_dock_object,
        after_first,
    );
}

pub fn encounter_group_on_player<This: EncounterGroup + ?Sized>(
    this: &This,
    player: &Rc<ContentPlayer>,
) {
    let base = this.encounter_group_base();
    let ship_list =
        base.ships
            .find_role_state_targets_only(None, EncounterObjectState::Alive, false);
    let ship_list = ship_list.base.borrow().clone();
    for ship in ship_list {
        let attitude = ship.encounter_object_base().attitude.get();
        if attitude != EncounterGroupBase::NO_ATTITUDE {
            Reputations::set_attitude(
                ship.npc().get_reputation(),
                player.get_reputation(),
                attitude,
            );
        }
    }
    let solar_list = base.solars.find_kind_state_targets_only(
        SolarKind::None,
        EncounterObjectState::Alive,
        false,
    );
    let solar_list = solar_list.base.borrow().clone();
    for solar in solar_list {
        let attitude = solar.encounter_object_base().attitude.get();
        if attitude != EncounterGroupBase::NO_ATTITUDE {
            Reputations::set_attitude(
                solar.cast::<EncounterSolar>().reputation.get(),
                player.get_reputation(),
                attitude,
            );
        }
    }
}

pub fn encounter_group_on_player_ship<This: EncounterGroup + ?Sized>(
    this: &This,
    client: ClientId,
) {
    this.on_player(&ContentPlayer::require(client));
    let base = this.encounter_group_base();
    let mut objective_index = 0;
    while objective_index < base.objectives.borrow().len() {
        let objective = base.objectives.borrow()[objective_index].clone();
        if objective.get_kind() == EncounterObjectiveClass::Objects {
            let objective = objective.as_objects_objective();
            let mut system = SystemId::none();
            let mut position = Vector::default();
            objective.get_system(&mut system);
            objective.get_position(&mut position);
            let mut ids = objective.marked_object_ids.borrow().clone();
            objective.set_object_ids(&mut ids, this.get_players(), system, position);
            this.restart_objective(
                objective
                    .encounter_objective_base_base()
                    .objective_kind
                    .get(),
            );
        }
        objective_index += 1;
    }
    this.update_objectives();
}

pub fn encounter_group_on_ship_destroyed<This: EncounterGroup + ?Sized>(
    this: &This,
    ship: &Rc<dyn EncounterObject>,
) {
    let parts = ship.encounter_object_base().parts.borrow().clone();
    for part in parts {
        part.base
            .loot
            .owner
            .set(ship.encounter_object_base().object.get());
        this.spawn_loot(&part);
    }
}

pub fn encounter_group_spawn_loot<This: EncounterGroup + ?Sized>(
    this: &This,
    part: &Rc<EncounterObjectPart>,
) {
    let base = this.encounter_group_base();
    let system = base
        .description
        .description()
        .encounter_description_base()
        .system
        .borrow()
        .clone();
    let Some(system) = system else {
        return;
    };
    let loot = &part.base.loot;
    loot.system.set(system.get_id());
    if part.kind.get() == EncounterPartKind::CriticalLoot {
        loot.is_mission_loot.set(true);
    }
    if let Some(critical_loot) = part.critical_loot.borrow().clone() {
        loot.infocard.set(StringId(
            FormattedStringIds::IDS_LOOT
                .0
                .wrapping_add(critical_loot.description_index.get() as u32),
        ));
    }
    if !part.base.relative_position.get() {
        let mut id = part.base.id.get();
        SpaceObjects::create_loot(&mut id, loot);
        part.base.id.set(id);
    } else if loot.owner.get().is_valid() {
        let mut position = Vector::default();
        let mut orientation = Matrix3::default();
        let mut velocity = Vector::default();
        let mut angular_velocity = Vector::default();
        SpaceObjects::get_location_orientation(loot.owner.get(), &mut position, &mut orientation);
        SpaceObjects::get_motion(loot.owner.get(), &mut velocity, &mut angular_velocity);
        loot.position
            .set(position + part.base.relative_offset.get());
        loot.velocity.set(velocity);
        loot.angular_velocity.set(angular_velocity);
        loot.orientation.set(Matrix3::identity());
        let mut id = part.base.id.get();
        SpaceObjects::create_loot(&mut id, loot);
        part.base.id.set(id);
    }
    let record = EncounterLoot::new();
    record.base.object.set(part.base.id.get());
    record.owner.set(loot.owner.get());
    record.count.set(loot.count.get() as i32);
    record.goal.set(part.goal.get());
    record.kind.set(part.kind.get());
    if record.kind.get() == EncounterPartKind::CriticalLoot {
        record.base.is_target.set(true);
        if record.goal.get() != LootGoal::Destroy {
            SpaceObjects::set_invulnerability(record.base.object.get(), false, true, 1.0);
        }
        base.loot.add(&record);
    }
}

pub fn encounter_group_spawn_ships<This: EncounterGroup + ?Sized>(
    this: &This,
    group: &Rc<EncounterShipGroup>,
    main_battle: bool,
) {
    let base = this.encounter_group_base();
    group.spawned.set(true);
    let ships = group.ships.borrow().clone();
    let mut created: Vec<Rc<NpcShipInfo>> = Vec::new();
    let mut records: Vec<Rc<EncounterShip>> = Vec::with_capacity(ships.len());
    let system_id = group.system().get_id();
    let translation = group.transform.get().translation;
    let mut formation_position = Vector::default();
    if !main_battle {
        let selection_type = SpaceObjectsPositionSelectionType::Box;
        if !SpaceObjects::get_empty_position(
            system_id,
            Transform::from_translation(translation),
            350.0,
            50.0,
            selection_type,
            &mut formation_position,
        ) {
            SpaceObjects::get_empty_position(
                system_id,
                Transform::from_translation(translation + Vector::new(0.0, 250.0, 0.0)),
                350.0,
                50.0,
                selection_type,
                &mut formation_position,
            );
        }
    } else {
        let selection_type = SpaceObjectsPositionSelectionType::CircleXZ;
        if !SpaceObjects::get_empty_position(
            system_id,
            Transform::from_translation(translation),
            2625.0,
            1000.0,
            selection_type,
            &mut formation_position,
        ) {
            SpaceObjects::get_empty_position(
                system_id,
                Transform::from_translation(translation + Vector::new(0.0, 150.0, 0.0)),
                2625.0,
                250.0,
                selection_type,
                &mut formation_position,
            );
        }
    }
    let mission = base.mission();
    let enemy_group = base
        .description
        .description()
        .encounter_description_base()
        .enemy_group
        .get();
    for (index, spawn) in ships.iter().enumerate() {
        let info = NpcShipInfo::new();
        created.push(info.clone());
        let ship = EncounterShip::new();
        records.push(ship.clone());
        let npc = spawn.npc.clone();
        let name = NpcReputationInfo::new();
        let reputation = &info.npc_object_info_base().reputation;
        let spawn_name = spawn.name.borrow().clone();
        if let Some(spawn_name) = spawn_name {
            name.copy_from(&spawn_name);
            reputation.release();
            let mut object = reputation.object.borrow().clone();
            NpcReputation::create(&name, &mut object);
            *reputation.object.borrow_mut() = object;
        } else if spawn.mission_ship_base().random_name.get() {
            NpcNames::pick_gender(npc.affiliation.get(), &name);
            NpcNames::create(npc.affiliation.get(), NpcNameInfo::new(), &name, true);
            reputation.release();
            let mut object = reputation.object.borrow().clone();
            NpcReputation::create(&name, &mut object);
            *reputation.object.borrow_mut() = object;
        } else {
            reputation.release();
            let mut object = reputation.object.borrow().clone();
            NpcReputation::create_npc(&npc, &mut object);
            *reputation.object.borrow_mut() = object;
        }
        info.set_nickname(spawn.nickname());
        NpcShipInfo::set_archetype(&info, npc.npc_ship_archetype.get().id);
        NpcShipInfo::pick_looks(npc.affiliation.get(), name.gender.get(), &info);
        info.creation_type.set(NpcCreationType::Encounter);
        info.orientation.set(group.transform.get().orientation);
        info.npc_directives_info_base()
            .controller
            .set(mission.mission_base().id);
        let labels = spawn.mission_ship_base().labels.borrow().clone();
        info.labels.borrow_mut().clear();
        info.labels.borrow_mut().extend(labels);
        let cargo = spawn.mission_ship_base().cargo.borrow().clone();
        info.cargo.borrow_mut().clear();
        info.cargo.borrow_mut().extend(cargo);
        info.npc_directives_info_base()
            .priority
            .set(spawn.mission_ship_base().object_list_priority.get());
        info.npc_object_info_base()
            .hit_points
            .set(spawn.mission_ship_base().hit_points.get());
        ship.base.state.set(EncounterObjectState::Alive);
        let parts = spawn.parts.borrow().clone();
        EncounterObjectBase::copy_parts(&mut ship.base.parts.borrow_mut(), &parts);
        ship.group_id.set(group.get_id());
        ship.base.is_target.set(spawn.is_target.get());
        ship.base.attitude.set(group.attitude.get());
        ship.role.set(spawn.role.get());
        ship.base.hostile.set(npc.affiliation.get() == enemy_group);
        let stay_directive = NpcStayInRangeDirective::new();
        stay_directive.set_target(translation, BattleEncounter::STAY_RANGE);
        let stay_directive: Rc<dyn NpcDirective> = stay_directive;
        info.npc_directives_info_base()
            .directives
            .base
            .borrow_mut()
            .push(stay_directive);
        if index == 0 {
            let goto_directive = NpcGotoPositionDirective::new();
            goto_directive.set_target_vector_f32_f32_object_id_bool_bool(
                translation,
                500.0,
                ContentTime::NOT_SET,
                ObjectId::none(),
                false,
                false,
            );
            goto_directive
                .npc_goto_directive_base()
                .operation
                .base
                .fire_weapons
                .set(ShipAiDirectivePriority::MayFight);
            let goto_directive: Rc<dyn NpcDirective> = goto_directive;
            info.npc_directives_info_base()
                .directives
                .base
                .borrow_mut()
                .push(goto_directive);
        }
    }
    if !group.formation.get().is_empty() {
        NpcGroups::form_up_ships(
            &created,
            Some(Formation::require(group.formation.get().id)),
            Transform::from_translation(formation_position),
        );
    }
    let mut spawned = Vec::new();
    group
        .system()
        .create_ships(&created, ObjectId::none(), Some(&mut spawned));
    for (record_index, record) in records.iter().enumerate() {
        let spawned_ship = spawned[record_index].clone();
        record.base.object.set(spawned_ship.get_id());
        record.set_npc(spawned_ship.clone());
        let personality = ShipAiPersonality::duplicate(&spawned_ship.get_personality());
        let attack_range = 2.0 * BattleEncounter::STAY_RANGE;
        let job = &personality.job;
        job.flee_scene_threat_style
            .set(ShipAiPersonalityToughnessType::Hardest);
        job.scene_toughness_threshold
            .set(ShipAiPersonalityToughnessType::Hardest);
        job.flee_when_hull_damaged_percent.set(0.0);
        job.flee_when_leader_flees_style.set(false);
        job.flee_no_weapons_style.set(false);
        job.range_threshold.set(0);
        {
            let mut orders = job.attack_orders.borrow_mut();
            orders[0].r#type = AttackTarget::Fighter;
            orders[0].distance = attack_range;
            orders[0].weapons = AttackWeapons {
                guns: true,
                ..AttackWeapons::default()
            };
            orders[1].r#type = AttackTarget::WeaponsPlatform;
            orders[1].distance = attack_range;
            orders[1].weapons = AttackWeapons::all();
            orders[2].r#type = AttackTarget::Solar;
            orders[2].distance = attack_range;
            orders[2].weapons = AttackWeapons::all();
            orders[3].r#type = AttackTarget::Anything;
            orders[3].distance = attack_range;
            orders[3].weapons = AttackWeapons::all();
            orders[4].r#type = AttackTarget::End;
        }
        let parameters = ShipAiSetPersonalityParameters::new();
        parameters.personality_valid.set(true);
        parameters.personality.copy_from(&personality);
        parameters
            .state_graph
            .set(ShipAi::get_state_graph_id(spawned_ship.get_id()));
        let operation: Rc<dyn ShipAiOperation> = parameters;
        ShipAi::submit_state(spawned_ship.get_id(), &operation);
        base.ships.add(record);
    }
    let players = this.get_players();
    for ship in records.iter() {
        let attitude = ship.base.attitude.get();
        if attitude == EncounterGroupBase::NO_ATTITUDE {
            continue;
        }
        for player in players.iter() {
            Reputations::set_attitude(
                ship.npc().get_reputation(),
                player.get_reputation(),
                attitude,
            );
        }
        let others = base.ships.ships.base.borrow().clone();
        for other in others {
            let other_base = other.encounter_object_base();
            if other_base.state.get() == EncounterObjectState::Alive
                && other.get_object() != ship.get_object()
                && other_base.attitude.get() != attitude
            {
                Reputations::set_attitude(
                    ship.npc().get_reputation(),
                    other.npc().get_reputation(),
                    EncounterGroupBase::HOSTILE_ATTITUDE,
                );
                Reputations::set_attitude(
                    other.npc().get_reputation(),
                    ship.npc().get_reputation(),
                    EncounterGroupBase::HOSTILE_ATTITUDE,
                );
            }
        }
    }
    for created_info in created {
        created_info.delete();
    }
}

pub fn encounter_group_spawn_solars<This: EncounterGroup + ?Sized>(
    this: &This,
    groups: &[Rc<EncounterSolarGroup>],
) {
    for group in groups {
        this.spawn_solar(group);
    }
}

pub fn encounter_group_spawn_solar<This: EncounterGroup + ?Sized>(
    this: &This,
    group: &Rc<EncounterSolarGroup>,
) {
    let base = this.encounter_group_base();
    if base
        .description
        .description()
        .encounter_description_base()
        .system
        .borrow()
        .is_none()
    {
        return;
    }
    let info = SpaceObjectsSolarInfo::new();
    let system = SystemInfo::get(group.system.get());
    let solar_base = group.mission_solar_base();
    *info.nickname.borrow_mut() = group.name();
    info.archetype_id.set(solar_base.archetype.get());
    info.hit_points.set(group.hit_points.get());
    info.system.set(match system.as_ref() {
        Some(system) => system.get_id(),
        None => SystemId::none(),
    });
    info.position.set(solar_base.transform.get().translation);
    info.orientation.set(solar_base.transform.get().orientation);
    info.loadout.set(solar_base.loadout.get());
    info.base_2.set(solar_base.base_2.get());
    info.voice_id.set(solar_base.voice.get());
    info.visit.set(VisitState::default());
    let name = FormattedText::new();
    name.begin_mad_lib(StringId(
        FormattedStringIds::IDS_INSTALLATIONS
            .0
            .wrapping_add(group.solar().description_index.get() as u32),
    ));
    let mut vibe = info.vibe.get();
    Reputations::alloc(&mut vibe, &name, &FormattedText::new());
    info.vibe.set(vibe);
    let solar = EncounterSolar::new();
    solar.base.state.set(EncounterObjectState::Alive);
    let parts = group.parts.borrow().clone();
    EncounterObjectBase::copy_parts(&mut solar.base.parts.borrow_mut(), &parts);
    solar.kind.set(group.kind.get());
    solar.base.is_target.set(group.is_target.get());
    solar.base.attitude.set(group.attitude.get());
    solar.reputation.set(info.vibe.get());
    solar.base.hostile.set(true);
    Reputations::set_affiliation(info.vibe.get(), solar_base.faction.get());
    let mut object = solar.base.object.get();
    let created = SpaceObjects::create_solar(&mut object, &info);
    solar.base.object.set(object);
    if !created {
        return;
    }
    let parameters = ShipAiSetPersonalityParameters::new();
    parameters.state_graph.set(StateGraphs::get_state_graph(
        Some("NOTHING"),
        StateGraphsGraphType::Leader,
    ));
    *parameters.directive_callback.borrow_mut() = None;
    *parameters.content_callback.borrow_mut() = None;
    if solar_base.has_pilot.get() {
        parameters.personality_valid.set(true);
        parameters.personality.copy_from(&solar_base.personality);
    }
    let operation: Rc<dyn ShipAiOperation> = parameters;
    ShipAi::submit_state(solar.base.object.get(), &operation);
    if solar.base.attitude.get() != EncounterGroupBase::NO_ATTITUDE {
        for player in this.get_players() {
            Reputations::set_attitude(
                info.vibe.get(),
                player.get_reputation(),
                solar.base.attitude.get(),
            );
        }
    }
    base.solars.add(&solar);
    SystemInfo::require(group.system.get()).add_solar(solar.base.object.get());
}

fn objective_count(objectives: &Rc<dyn ObjectiveList>) -> i32 {
    objectives.objective_list_base().base.borrow().len() as i32
}

fn objective_at(objectives: &Rc<dyn ObjectiveList>, index: i32) -> Rc<dyn MissionObjective> {
    objectives.objective_list_base().base.borrow()[index as usize].clone()
}

fn object_objective_position(objective: &Rc<dyn MissionObjective>) -> Vector {
    let any = objective.clone() as Rc<dyn Any>;
    let any = match any.downcast::<ObjectObjectiveBase>() {
        Ok(objective) => return objective.object_objective_base().marker.position.get(),
        Err(any) => any,
    };
    match any.downcast::<ObjectObjective6>() {
        Ok(objective) => objective.object_objective_base().marker.position.get(),
        Err(_) => panic!("Specified cast is not valid."),
    }
}
