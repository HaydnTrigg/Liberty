use crate::common::BaseId;
use crate::common::ClientId;
use crate::common::FormattedText;
use crate::common::ReputationGroupId;
use crate::common::SystemId;
use crate::content::IReferenceCounted;
use crate::content::random_missions::MissionBoard;
use crate::content::random_missions::MissionDifficulty;
use crate::server::ConnectionType;
use crate::server::ControllersCreateParameters;
use crate::server::ControllersCreateParametersBase;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::rc::Rc;

pub struct RandomMissionInfoBase {
    pub base: ControllersCreateParametersBase,
    pub player: Cell<ClientId>,
    pub system: Cell<SystemId>,
    pub offer_group: Cell<ReputationGroupId>,
    pub enemy_group: Cell<ReputationGroupId>,
    pub offer_base: Cell<BaseId>,
    pub text: Rc<FormattedText>,
    pub reward: Cell<i32>,
    pub reputation_reward: Cell<f32>,
    pub reputation_hit: Cell<f32>,
    pub time_limit: f32,
    pub difficulty: Cell<f32>,
    pub jump_preference: Cell<ConnectionType>,
    pub reference_count: Cell<i32>,
}

impl RandomMissionInfoBase {
    pub fn new() -> Self {
        Self {
            base: ControllersCreateParametersBase::new(),
            player: Cell::new(ClientId::default()),
            system: Cell::new(SystemId::default()),
            offer_group: Cell::new(ReputationGroupId::none()),
            enemy_group: Cell::new(ReputationGroupId::none()),
            offer_base: Cell::new(BaseId::default()),
            text: FormattedText::new(),
            reward: Cell::new(0),
            reputation_reward: Cell::new(0.0),
            reputation_hit: Cell::new(0.0),
            time_limit: MissionBoard::RANDOM_MISSION_TIME,
            difficulty: Cell::new(MissionDifficulty::NONE),
            jump_preference: Cell::new(ConnectionType::default()),
            reference_count: Cell::new(1),
        }
    }
}

impl Default for RandomMissionInfoBase {
    fn default() -> Self {
        Self::new()
    }
}

pub trait RandomMissionInfo: ControllersCreateParameters + IReferenceCounted {
    fn random_mission_info_base(&self) -> &RandomMissionInfoBase;
    fn random_mission_info_rc(&self) -> Rc<dyn RandomMissionInfo>;
    fn save(&self, file: &mut String) {
        random_mission_info_save(self, file)
    }
    fn read_value(&self, ini: &mut IniReader) {
        random_mission_info_ead_value(self, ini)
    }
}

pub fn random_mission_info_eference_count<This: RandomMissionInfo + ?Sized>(this: &This) -> i32 {
    this.random_mission_info_base().reference_count.get()
}

pub fn random_mission_info_set_reference_count<This: RandomMissionInfo + ?Sized>(
    this: &This,
    value: i32,
) {
    this.random_mission_info_base().reference_count.set(value);
}

pub fn random_mission_info_save<This: RandomMissionInfo + ?Sized>(this: &This, file: &mut String) {
    let base = this.random_mission_info_base();
    file.push_str(&format!(
        "offer_group = {}\r\n",
        base.offer_group.get().value as i32
    ));
    file.push_str(&format!("offer_base = {}\r\n", base.offer_base.get()));
    file.push_str(&format!("reward = {}\r\n", base.reward.get()));
    MissionBoard::write_float(file, Some("rep_reward"), base.reputation_reward.get());
    MissionBoard::write_float(file, Some("rep_hit"), base.reputation_hit.get());
    MissionBoard::write_float(file, Some("difficulty"), base.difficulty.get());
    file.push_str(&format!("jump_pref = {}\r\n", base.jump_preference.get().0));
}

pub fn random_mission_info_ead_value<This: RandomMissionInfo + ?Sized>(
    this: &This,
    ini: &mut IniReader,
) {
    let base = this.random_mission_info_base();
    if ini.is_value("offer_group") {
        base.offer_group.set(ReputationGroupId {
            value: ini.get_int(0) as u32,
        });
    } else if ini.is_value("offer_base") {
        base.offer_base.set(BaseId {
            value: ini.get_int(0) as u32,
        });
    } else if ini.is_value("reward") {
        base.reward.set(ini.get_int(0));
    } else if ini.is_value("rep_reward") {
        base.reputation_reward.set(ini.get_float(0));
    } else if ini.is_value("rep_hit") {
        base.reputation_hit.set(ini.get_float(0));
    } else if ini.is_value("difficulty") {
        base.difficulty.set(ini.get_float(0));
    } else if ini.is_value("jump_pref") {
        base.jump_preference.set(ConnectionType(ini.get_int(0)));
    }
}
