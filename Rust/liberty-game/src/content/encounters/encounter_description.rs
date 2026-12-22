use crate::common::BaseId;
use crate::common::FormattedText;
use crate::common::ReputationGroupId;
use crate::common::StringId;
use crate::content::IReferenceCounted;
use crate::content::MissionKind;
use crate::content::encounters::EncounterKind;
use crate::content::encounters::EncounterText;
use crate::content::encounters::EncounterTextBase;
use crate::content::encounters::EncounterTextParameter;
use crate::content::encounters::IEncounterTextParameters;
use crate::content::random_missions::RandomMission;
use crate::content::systems::SystemInfo;
use crate::server::space::StarSystems;
use liberty_platform::FloatConversion;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;

pub struct EncounterDescriptionBase {
    mission: RefCell<Option<Rc<dyn RandomMission>>>,
    pub kind: EncounterKind,
    pub system: RefCell<Option<Rc<SystemInfo>>>,
    pub mc_costume: Cell<i32>,
    pub voice: Cell<u32>,
    pub offer_base: Cell<BaseId>,
    pub offer_group: Cell<ReputationGroupId>,
    pub enemy_group: Cell<ReputationGroupId>,
    pub level: Cell<f32>,
    pub reward: Cell<i32>,
    pub reputation_hit: Cell<f32>,
    pub reputation_reward: Cell<f32>,
    pub title: Rc<FormattedText>,
    pub mission_type: Cell<MissionKind>,
    pub reward_text: Rc<dyn EncounterText>,
    pub failure_text: Rc<dyn EncounterText>,
    pub reference_count: Cell<i32>,
}

impl EncounterDescriptionBase {
    pub fn new(kind: EncounterKind) -> Self {
        Self {
            mission: RefCell::new(None),
            kind,
            system: RefCell::new(None),
            mc_costume: Cell::new(0),
            voice: Cell::new(0),
            offer_base: Cell::new(BaseId::default()),
            offer_group: Cell::new(ReputationGroupId::none()),
            enemy_group: Cell::new(ReputationGroupId::none()),
            level: Cell::new(0.0),
            reward: Cell::new(0),
            reputation_hit: Cell::new(0.0),
            reputation_reward: Cell::new(0.0),
            title: FormattedText::new(),
            mission_type: Cell::new(MissionKind::default()),
            reward_text: EncounterTextBase::new_rc(),
            failure_text: EncounterTextBase::new_rc(),
            reference_count: Cell::new(1),
        }
    }
}

pub trait EncounterDescription: Any + IEncounterTextParameters + IReferenceCounted {
    fn encounter_description_base(&self) -> &EncounterDescriptionBase;
    fn encounter_description_rc(&self) -> Rc<dyn EncounterDescription>;
    fn mission(&self) -> Rc<dyn RandomMission> {
        self.encounter_description_base()
            .mission
            .borrow()
            .clone()
            .expect("The encounter belongs to no mission.")
    }
    fn set_mission(&self, value: Rc<dyn RandomMission>) {
        *self.encounter_description_base().mission.borrow_mut() = Some(value);
    }
    fn required_system(&self) -> Rc<SystemInfo> {
        self.encounter_description_base()
            .system
            .borrow()
            .clone()
            .expect("The encounter has no system.")
    }
    fn destruct(&self) {
        encounter_description_destruct(self)
    }
}

pub fn encounter_description_eference_count<This: EncounterDescription + ?Sized>(
    this: &This,
) -> i32 {
    this.encounter_description_base().reference_count.get()
}

pub fn encounter_description_set_reference_count<This: EncounterDescription + ?Sized>(
    this: &This,
    value: i32,
) {
    this.encounter_description_base().reference_count.set(value);
}

pub fn encounter_description_destruct<This: EncounterDescription + ?Sized>(this: &This) {
    let base = this.encounter_description_base();
    base.failure_text.delete();
    base.reward_text.delete();
    base.title.delete();
}

pub fn encounter_description_delete<This: EncounterDescription + ?Sized>(this: &This) {
    EncounterDescription::destruct(this);
}

pub fn encounter_description_append_parameter<This: EncounterDescription + ?Sized>(
    this: &This,
    parameter: EncounterTextParameter,
    text: &Rc<FormattedText>,
) -> bool {
    let base = this.encounter_description_base();
    match parameter {
        EncounterTextParameter::OfferGroup => {
            text.append_reputation_group(base.offer_group.get());
            true
        }
        EncounterTextParameter::HostileGroup => {
            text.append_reputation_group(base.enemy_group.get());
            true
        }
        EncounterTextParameter::RewardMoney => {
            text.append_int(base.reward.get() as u32);
            true
        }
        EncounterTextParameter::FactionReward => {
            text.append_int(
                FloatConversion::float_to_int(base.reputation_reward.get() * 100.0) as u32,
            );
            true
        }
        EncounterTextParameter::FactionHit => {
            text.append_int(
                FloatConversion::float_to_int(base.reputation_hit.get() * 100.0) as u32,
            );
            true
        }
        EncounterTextParameter::MissionDifficulty => {
            text.append_int(FloatConversion::float_to_int(base.level.get()) as u32);
            true
        }
        EncounterTextParameter::OfferBase => {
            text.append_base(base.offer_base.get());
            true
        }
        EncounterTextParameter::TargetSystem => {
            let mut name = StringId::None;
            StarSystems::get_name(this.required_system().get_id(), &mut name);
            text.append_string(name);
            true
        }
        _ => false,
    }
}
