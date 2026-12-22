use crate::common::FormattedTextNavigationMarker;
use crate::common::IdString;
use crate::common::IniReaderExtensionsTrait;
use crate::common::NicknameId;
use crate::common::StringId;
use crate::common::SystemId;
use crate::content::BaseObjective;
use crate::content::IdsObjective;
use crate::content::NameLimits;
use crate::content::NavMarkerObjective;
use crate::content::NumberObjective;
use crate::content::ObjectObjective6;
use crate::content::ReputationInstanceObjective;
use crate::content::TextObjective;
use crate::content::missions::Mission;
use crate::content::missions::MissionObjectiveType;
use crate::content::missions::ObjectObjectiveBase;
use crate::content::missions::ObjectiveList;
use crate::content::missions::format_f6;
use crate::content::missions::write_line;
use crate::content::players::ContentPlayer;
use crate::server::GameApi;
use crate::server::ObjectiveKind;
use crate::server::ObjectiveState;
use crate::server::players::PlayerMissionObjective;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use liberty_files::ini::Numbers;
use liberty_platform::eq_ignore_case;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct MissionObjectiveBase {
    pub hidden: Cell<bool>,
    pub id: Cell<IdString>,
    pub text_id: Cell<StringId>,
    pub index: Cell<i32>,
    pub mission: RefCell<Option<Weak<dyn Mission>>>,
    pub player: RefCell<Option<Weak<ContentPlayer>>>,
    pub objective: Rc<PlayerMissionObjective>,
}

impl MissionObjectiveBase {
    pub fn new(mission: Option<Rc<dyn Mission>>) -> Self {
        let objective = PlayerMissionObjective::new();
        objective.state.set(ObjectiveState {
            kind: ObjectiveKind::Inactive,
            ..Default::default()
        });
        let player = mission
            .as_ref()
            .and_then(|mission| mission.mission_base().owner_player.borrow().clone());
        Self {
            hidden: Cell::new(false),
            id: Cell::new(IdString::new()),
            text_id: Cell::new(StringId::default()),
            index: Cell::new(-1),
            mission: RefCell::new(mission.as_ref().map(Rc::downgrade)),
            player: RefCell::new(player.as_ref().map(Rc::downgrade)),
            objective,
        }
    }
    pub fn new_mission_objectives(count: i32) -> Vec<Rc<PlayerMissionObjective>> {
        let mut objectives = Vec::new();
        for _ in 0..count {
            objectives.push(PlayerMissionObjective::new());
        }
        objectives
    }
    pub fn create(
        r#type: MissionObjectiveType,
        mission: Option<&Rc<dyn Mission>>,
        objective: &mut Option<Rc<dyn MissionObjective>>,
    ) -> bool {
        match r#type {
            MissionObjectiveType::Base => *objective = Some(BaseObjective::new(mission)),
            MissionObjectiveType::NavMarker => *objective = Some(NavMarkerObjective::new(mission)),
            MissionObjectiveType::Ids => *objective = Some(IdsObjective::new(mission)),
            MissionObjectiveType::ReputationInstance => {
                *objective = Some(ReputationInstanceObjective::new(mission))
            }
            MissionObjectiveType::Object => *objective = Some(ObjectObjectiveBase::new_rc(mission)),
            MissionObjectiveType::Object6 => *objective = Some(ObjectObjective6::new(mission)),
            MissionObjectiveType::Text => *objective = Some(TextObjective::new(mission)),
            MissionObjectiveType::Number => *objective = Some(NumberObjective::new(mission)),
            _ => {}
        }
        objective.is_some()
    }
    pub fn read_mission_objectives(
        ini: &mut IniReader,
        mission: Option<&Rc<dyn Mission>>,
        objectives: &Rc<dyn ObjectiveList>,
    ) {
        let mut id = IdString::new();
        let mut hidden = false;
        let mut objective: Option<Rc<dyn MissionObjective>> = None;
        let mut state = ObjectiveState {
            kind: ObjectiveKind::Inactive,
            ..Default::default()
        };
        while ini.read_value() {
            if ini.is_value("nickname") {
                id.id = Numbers::parse_int(&ini.get_string(0)) as u32;
                if id.id == 0 {
                    id.id = NicknameId::create(Some(&ini.get_string(0)));
                }
            } else if ini.is_value("type") {
                let value = NameLimits::cut(Some(&ini.get_string(0)), NameLimits::LONG_NAME)
                    .unwrap_or_default();
                let mut r#type = MissionObjectiveType::None;
                if Self::starts_like_number(&value) {
                    r#type = MissionObjectiveType(ini.get_int(0));
                } else if eq_ignore_case(&ini.get_string(0), "navmarker") {
                    r#type = MissionObjectiveType::NavMarker;
                } else if eq_ignore_case(&ini.get_string(0), "base") {
                    r#type = MissionObjectiveType::Base;
                } else if eq_ignore_case(&ini.get_string(0), "ids") {
                    r#type = MissionObjectiveType::Ids;
                } else if eq_ignore_case(&ini.get_string(0), "rep_inst") {
                    r#type = MissionObjectiveType::ReputationInstance;
                }
                if r#type != MissionObjectiveType::None {
                    if let Some(previous) = &objective {
                        previous.delete();
                    }
                    objective = None;
                    if Self::create(r#type, mission, &mut objective) {
                        objective
                            .as_ref()
                            .expect("The objective was not created.")
                            .read(ini);
                    }
                }
            } else if ini.is_value("state") {
                let value = NameLimits::cut(Some(&ini.get_string(0)), NameLimits::LONG_NAME)
                    .unwrap_or_default();
                if Self::starts_like_number(&value) {
                    state = ObjectiveState::from_number(ini.get_int(0) as u32);
                } else {
                    state = ObjectiveState {
                        kind: ObjectiveKind::Step,
                        ..Default::default()
                    };
                    if eq_ignore_case("ACTIVE", &ini.get_string(0)) {
                        hidden = false;
                    } else if eq_ignore_case("HIDDEN", &ini.get_string(0)) {
                        hidden = true;
                    }
                }
            } else if ini.is_value("hidden") {
                hidden = ini.get_bool(0);
            }
        }
        if let Some(objective) = objective {
            objective.mission_objective_base().id.set(id);
            objective.set_state(state);
            objective.mission_objective_base().hidden.set(hidden);
            objectives
                .objective_list_base()
                .base
                .borrow_mut()
                .push(objective);
        }
    }
    pub fn write_all(file: &mut String, objectives: &Rc<dyn ObjectiveList>) {
        let list = objectives.objective_list_base().base.borrow().clone();
        for objective in &list {
            write_line(file, "[NNObjective]");
            write_line(
                file,
                &format!(
                    "nickname = {}",
                    objective.mission_objective_base().id.get().id
                ),
            );
            file.push_str(&format!("type = {}, ", objective.get_objective_type().0));
            objective.write(file);
            write_line(file, "");
            write_line(
                file,
                &format!(
                    "state = {}",
                    objective
                        .mission_objective_base()
                        .objective
                        .state
                        .get()
                        .to_number()
                ),
            );
            write_line(
                file,
                &format!(
                    "hidden = {}",
                    if objective.mission_objective_base().hidden.get() {
                        1
                    } else {
                        0
                    }
                ),
            );
            write_line(file, "");
        }
    }
    pub fn starts_like_number(text: &str) -> bool {
        text.as_bytes()
            .first()
            .is_some_and(|first| first.is_ascii_digit() || *first == b'-')
    }
    pub fn read_nav_marker(
        ini: &mut IniReader,
        marker: &Rc<FormattedTextNavigationMarker>,
        ids: &mut StringId,
    ) {
        let value =
            NameLimits::cut(Some(&ini.get_string(1)), NameLimits::LONG_NAME).unwrap_or_default();
        if Self::starts_like_number(&value) {
            marker.system.set(SystemId::new(ini.get_int(1) as u32));
        } else {
            let mut system = marker.system.get();
            GameApi::get_system_id(&mut system, Some(&value));
            marker.system.set(system);
        }
        *ids = StringId(ini.get_int(2) as u32);
        marker.ids_name.set(StringId(ini.get_int(3) as u32));
        let z = ini.get_number(6) as f32;
        let y = ini.get_number(5) as f32;
        let x = ini.get_number(4) as f32;
        marker.position.set(Vector::new(x, y, z));
    }
    pub fn write_nav_marker(
        file: &mut String,
        marker: &Rc<FormattedTextNavigationMarker>,
        ids: StringId,
    ) {
        file.push_str(&format!("{}, ", marker.system.get()));
        file.push_str(&format!("{}, ", ids.0 as i32));
        file.push_str(&format!("{}, ", marker.ids_name.get().0 as i32));
        let position = marker.position.get();
        file.push_str(&format!(
            "{}, {}, {}",
            format_f6(position.x),
            format_f6(position.y),
            format_f6(position.z)
        ));
    }
}

pub trait MissionObjective: Any {
    fn mission_objective_base(&self) -> &MissionObjectiveBase;
    fn mission_objective_rc(&self) -> Rc<dyn MissionObjective>;
    fn destruct(&self) {
        mission_objective_destruct(self)
    }
    fn delete(&self) {
        self.destruct()
    }
    fn read(&self, ini: &mut IniReader);
    fn write(&self, file: &mut String);
    fn update_text(&self) -> bool;
    fn get_objective_type(&self) -> MissionObjectiveType;
    fn clone_objective(&self) -> Rc<dyn MissionObjective>;
    fn copy_from(&self, other: &Rc<dyn MissionObjective>) {
        let base = self.mission_objective_base();
        let other_base = other.mission_objective_base();
        base.hidden.set(other_base.hidden.get());
        base.id.set(other_base.id.get());
        base.text_id.set(other_base.text_id.get());
        base.index.set(other_base.index.get());
        let mission = other_base.mission.borrow().clone();
        *base.mission.borrow_mut() = mission;
        let player = other_base.player.borrow().clone();
        *base.player.borrow_mut() = player;
        base.objective.copy_from(&other_base.objective);
    }
    fn set_state(&self, state: ObjectiveState) {
        self.mission_objective_base().objective.state.set(state);
    }
    fn required_mission(&self) -> Rc<dyn Mission> {
        self.mission_objective_base()
            .mission
            .borrow()
            .as_ref()
            .and_then(Weak::upgrade)
            .expect("The objective has no mission.")
    }
    fn required_player(&self) -> Rc<ContentPlayer> {
        self.mission_objective_base()
            .player
            .borrow()
            .as_ref()
            .and_then(Weak::upgrade)
            .expect("The objective has no player.")
    }
    fn is_same_objective(&self, other: &Rc<dyn MissionObjective>) -> bool {
        mission_objective_is_same_objective(self, other)
    }
}

pub fn mission_objective_destruct<This: MissionObjective + ?Sized>(this: &This) {
    this.mission_objective_base().objective.delete();
}

pub fn mission_objective_is_same_objective<This: MissionObjective + ?Sized>(
    this: &This,
    other: &Rc<dyn MissionObjective>,
) -> bool {
    this.get_objective_type() == other.get_objective_type()
        && this
            .mission_objective_base()
            .objective
            .text
            .equal(&other.mission_objective_base().objective.text)
}
