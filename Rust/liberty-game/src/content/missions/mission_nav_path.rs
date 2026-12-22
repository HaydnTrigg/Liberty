use crate::common::ClientId;
use crate::common::FormattedStringIds;
use crate::common::NicknameId;
use crate::common::ObjectId;
use crate::common::StringId;
use crate::common::SystemId;
use crate::content::ContentModule;
use crate::content::GuideWaypoint;
use crate::content::NameLimits;
use crate::content::OwnedObjectiveList;
use crate::content::messages::MissionStartedMessage;
use crate::content::mission_scripts::message_as;
use crate::content::mission_scripts::message_is;
use crate::content::missions::Mission;
use crate::content::missions::MissionNavPathState;
use crate::content::missions::MissionObjectiveBase;
use crate::content::missions::NavPathState;
use crate::content::missions::ObjectiveList;
use crate::content::missions::RouteObjectiveSettings;
use crate::content::missions::format_f6;
use crate::content::missions::write_line;
use crate::content::players::ContentPlayer;
use crate::content::space::RoutePlanning;
use crate::content::systems::SystemPaths;
use crate::server::ConnectionType;
use crate::server::ControllerMessage;
use crate::server::GameApi;
use crate::server::messages::BaseExitMessage;
use crate::server::messages::HeartbeatMessage;
use crate::server::messages::PlayerLaunchedMessage;
use crate::server::messages::ShipDestroyedMessage;
use crate::server::messages::SystemEnterMessage;
use crate::server::messages::SystemExitMessage;
use crate::server::messages::TimerExpiredMessage;
use crate::server::messages::TradelaneEnterMessage;
use crate::server::messages::TradelaneLeaveMessage;
use crate::server::players::Player;
use crate::server::space::SpaceObjects;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct MissionNavPath {
    pub this: Weak<Self>,
    pub objectives: Rc<OwnedObjectiveList>,
    pub target_position: Cell<Vector>,
    pub target_id: Cell<ObjectId>,
    pub target_radius: Cell<f32>,
    pub target_name: RefCell<String>,
    pub legs: RefCell<Vec<Rc<GuideWaypoint>>>,
    pub path_ids: Cell<StringId>,
    pub arrival_ids: Cell<StringId>,
    pub target_system: Cell<SystemId>,
    pub active: Cell<bool>,
    pub path_state: Cell<MissionNavPathState>,
    pub timer_id: Cell<u32>,
    pub owner: Option<Weak<dyn Mission>>,
    pub has_arrived: Cell<bool>,
}

impl MissionNavPath {
    pub const INTERVAL: f32 = 1.0;
    pub const TARGET_MARGIN: f32 = 200.0;
    pub fn new(owner: Weak<dyn Mission>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            objectives: OwnedObjectiveList::new(),
            target_position: Cell::new(Vector::default()),
            target_id: Cell::new(ObjectId::default()),
            target_radius: Cell::new(0.0),
            target_name: RefCell::new(String::new()),
            legs: RefCell::new(Vec::new()),
            path_ids: Cell::new(FormattedStringIds::IDS_SPACE),
            arrival_ids: Cell::new(FormattedStringIds::IDS_SPACE),
            target_system: Cell::new(SystemId::default()),
            active: Cell::new(false),
            path_state: Cell::new(MissionNavPathState::None),
            timer_id: Cell::new(0),
            owner: Some(owner),
            has_arrived: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn owner(&self) -> Rc<dyn Mission> {
        self.owner
            .as_ref()
            .and_then(Weak::upgrade)
            .expect("The nav path's mission is gone.")
    }
    fn start_timer(&self) {
        self.timer_id.set(ContentModule::next_timer_id());
        let expired = TimerExpiredMessage::new();
        expired.id.set(self.timer_id.get());
        GameApi::set_timer(self.owner().mission_base().id, &expired, Self::INTERVAL);
    }
    pub fn clear_path(&self) {
        self.objectives.delete_all();
        self.legs.borrow_mut().clear();
    }
    pub fn target_name(&self) -> String {
        self.target_name.borrow().clone()
    }
    pub fn set_target_name(&self, value: String) {
        *self.target_name.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
    pub fn destruct(&self) {
        self.objectives.delete();
    }
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn handle_message(&self, message: &Rc<dyn ControllerMessage>) {
        if !self.active.get() {
            return;
        }
        let owner = self.owner();
        let owner_client = owner.mission_base().owner_client.get();
        if message_is::<HeartbeatMessage>(message) {
            if self.path_state.get() == MissionNavPathState::Loaded {
                self.start_timer();
                self.path_state.set(MissionNavPathState::New);
            }
        } else if let Some(lane) = message_as::<TradelaneEnterMessage>(message) {
            if self.path_state.get() == MissionNavPathState::Sent
                && ContentPlayer::find(owner_client).is_some()
            {
                let ship = lane.base.ship.get();
                if ship == owner.required_owner_player().get_ship_id() && ship.is_valid() {
                    self.path_state.set(MissionNavPathState::Waiting);
                    self.send_path_objectives(true, false);
                }
            }
        } else if let Some(arguments) = message_as::<BaseExitMessage>(message) {
            if self.path_state.get() == MissionNavPathState::Sent
                && owner_client == arguments.base.base.client.get()
                && owner_client != ClientId::none()
            {
                self.path_state.set(MissionNavPathState::Waiting);
            }
        } else if let Some(lane) = message_as::<TradelaneLeaveMessage>(message) {
            if self.path_state.get() == MissionNavPathState::Waiting
                && ContentPlayer::find(owner_client).is_some()
            {
                let ship = lane.base.ship.get();
                if ship == owner.required_owner_player().get_ship_id() && ship.is_valid() {
                    self.start_timer();
                    self.path_state.set(MissionNavPathState::Sent);
                }
            }
        } else if let Some(launched) = message_as::<PlayerLaunchedMessage>(message) {
            if owner_client == launched.client.get() && owner_client != ClientId::none() {
                if self.path_state.get() == MissionNavPathState::Waiting {
                    self.start_timer();
                    self.path_state.set(MissionNavPathState::Sent);
                }
                if owner.required_owner_player().get_system_id() == self.target_system.get() {
                    self.target_id
                        .set(owner.find_object_id(&self.target_name()));
                }
                self.plan_path();
                self.send_path_objectives(false, true);
                self.start_timer();
            }
        } else if let Some(destroyed) = message_as::<ShipDestroyedMessage>(message) {
            if owner_client == destroyed.client.get() && owner_client != ClientId::none() {
                self.target_id.set(ObjectId::none());
            }
        } else if message_is::<SystemExitMessage>(message) {
            self.clear_path();
            self.send_path_objectives(false, false);
        } else if let Some(enter) = message_as::<SystemEnterMessage>(message) {
            if owner_client == enter.client.get() && ContentPlayer::find(owner_client).is_some() {
                if enter.system.get() != self.target_system.get() {
                    self.target_id.set(ObjectId::none());
                    return;
                }
                if !self.target_name.borrow().is_empty() {
                    self.target_id
                        .set(owner.find_object_id(&self.target_name()));
                }
                self.plan_path();
                self.send_path_objectives(false, true);
                self.start_timer();
            }
        } else if let Some(expired) = message_as::<TimerExpiredMessage>(message) {
            if expired.id.get() == self.timer_id.get()
                && self.path_state.get() != MissionNavPathState::Waiting
            {
                self.plan_path();
                self.send_path_objectives(false, false);
                self.start_timer();
            }
        } else if let Some(arguments) = message_as::<MissionStartedMessage>(message)
            && arguments.base.client.get() == owner_client
            && (arguments.mission.get() == owner.mission_base().id
                || NicknameId::is_null(arguments.mission.get()))
        {
            self.plan_path();
            self.send_path_objectives(false, false);
            self.start_timer();
        }
    }
    pub fn save(&self, file: &mut String) {
        let position = self.target_position.get();
        write_line(
            file,
            &format!(
                "nnpath = {}, {}, {}, {}, {}, {}, {}",
                self.path_ids.get().0,
                self.arrival_ids.get().0,
                format_f6(position.x),
                format_f6(position.y),
                format_f6(position.z),
                self.target_name(),
                self.target_system.get()
            ),
        );
    }
    pub fn load_path(&self, ini: &mut IniReader) {
        self.path_ids.set(StringId(ini.get_int(0) as u32));
        self.arrival_ids.set(StringId(ini.get_int(1) as u32));
        let z = ini.get_float(4);
        let y = ini.get_float(3);
        let x = ini.get_float(2);
        self.target_position.set(Vector::new(x, y, z));
        if !ini.is_empty(5) {
            self.set_target_name(ini.get_string(5));
        }
        self.target_system.set(SystemId::new(ini.get_int(6) as u32));
        self.path_state.set(MissionNavPathState::Loaded);
        self.active.set(true);
    }
    pub fn plan_path(&self) {
        let owner = self.owner();
        if ContentPlayer::find(owner.mission_base().owner_client.get()).is_none() {
            return;
        }
        let Some(system) = owner.required_owner_player().get_system() else {
            return;
        };
        let mut target = ObjectId::none();
        let mut position = Vector::default();
        if system.get_id() == self.target_system.get() {
            if owner.required_owner_player().ship.borrow().is_some()
                && !self.target_name.borrow().is_empty()
            {
                if !self.target_id.get().is_valid() {
                    self.target_id
                        .set(owner.find_object_id(&self.target_name()));
                    if self.target_id.get().is_valid() {
                        let mut center = Vector::default();
                        let mut radius = self.target_radius.get();
                        SpaceObjects::get_radius(self.target_id.get(), &mut radius, &mut center);
                        self.target_radius.set(radius);
                    }
                }
                target = self.target_id.get();
                let mut orientation = Matrix3::default();
                let mut target_position = self.target_position.get();
                SpaceObjects::get_location_orientation(
                    target,
                    &mut target_position,
                    &mut orientation,
                );
                self.target_position.set(target_position);
            }
            position = self.target_position.get();
        } else {
            target = SystemPaths::get_next_jump(
                system.get_id(),
                self.target_system.get(),
                ConnectionType::JumpGate,
            );
            if !target.is_valid() {
                target = SystemPaths::get_next_jump(
                    system.get_id(),
                    self.target_system.get(),
                    ConnectionType::Any,
                );
            }
            SystemPaths::get_jump_position(system.get_id(), target, &mut position);
        }
        self.clear_path();
        let mut legs = Vec::new();
        RoutePlanning::plan_waypoints(
            &system,
            owner.required_owner_player().get_position(),
            position,
            &mut legs,
            self.target_radius.get() + Self::TARGET_MARGIN,
        );
        *self.legs.borrow_mut() = legs.clone();
        let mut ids = self.path_ids.get();
        if legs.len() <= 1 && system.get_id() == self.target_system.get() {
            ids = self.arrival_ids.get();
            if !self.has_arrived.get() {
                self.has_arrived.set(true);
                self.path_state.set(MissionNavPathState::Arrived);
            }
        }
        let objectives: Rc<dyn ObjectiveList> = self.objectives.clone();
        owner.set_route_objectives(
            &system,
            &legs,
            &objectives,
            RouteObjectiveSettings {
                first_ids: self.path_ids.get(),
                lane_ids: ids,
                point_ids: ids,
                first_state: NavPathState::first(),
                lane_state: NavPathState::next(),
                point_state: NavPathState::first(),
            },
            target,
            false,
        );
    }
    pub fn send_path_objectives(&self, skip_first: bool, arrived: bool) {
        let list = self.objectives.base.base.borrow().clone();
        let count = list.len() as i32 - if skip_first { 1 } else { 0 };
        if count <= 0 {
            return;
        }
        let objectives = MissionObjectiveBase::new_mission_objectives(count);
        let mut shown = 0;
        for objective in list.iter().skip(if skip_first { 1 } else { 0 }) {
            if !objective.update_text() {
                continue;
            }
            let state;
            if self.path_state.get() == MissionNavPathState::New
                || self.path_state.get() == MissionNavPathState::Arrived
            {
                state = if shown == 0 {
                    NavPathState::new_path()
                } else {
                    NavPathState::next()
                };
                self.path_state.set(MissionNavPathState::Sent);
            } else if arrived {
                state = if shown == 0 {
                    NavPathState::arrived()
                } else {
                    NavPathState::next()
                };
                self.path_state.set(MissionNavPathState::Sent);
            } else {
                state = if shown == 0 {
                    NavPathState::current()
                } else {
                    NavPathState::next()
                };
            }
            objective
                .mission_objective_base()
                .objective
                .state
                .set(state);
            objectives[shown].copy_from(&objective.mission_objective_base().objective);
            shown += 1;
        }
        let owner = self.owner();
        let owner_base = owner.mission_base();
        Player::set_mission_objectives(
            owner_base.owner_client.get(),
            owner_base.id,
            &objectives,
            count as u32,
            &owner_base.mission_title,
            owner_base.mission_type.get(),
            &owner_base.mission_offer,
        );
    }
    pub fn reset(&self) {
        self.active.set(false);
        self.clear_path();
        self.target_id.set(ObjectId::none());
        self.set_target_name(String::new());
        self.target_radius.set(0.0);
        self.path_ids.set(FormattedStringIds::IDS_SPACE);
        self.arrival_ids.set(FormattedStringIds::IDS_SPACE);
        self.target_position.set(Vector::new(0.0, 0.0, 0.0));
        self.target_system.set(SystemId::none());
        self.path_state.set(MissionNavPathState::None);
        self.has_arrived.set(false);
        self.timer_id.set(0);
    }
}
