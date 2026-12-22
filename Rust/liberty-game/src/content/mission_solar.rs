use crate::common::ArchetypeId;
use crate::common::BaseId;
use crate::common::Costume;
use crate::common::FormattedText;
use crate::common::ObjectId;
use crate::common::ReputationGroupId;
use crate::common::SystemId;
use crate::common::VisitState;
use crate::content::MissionSolarState;
use crate::content::NameLimits;
use crate::server::ShipAiPersonality;
use liberty_engine::mathematics::Transform;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct MissionSolarBase {
    pub this: Weak<Self>,
    pub id: Cell<ObjectId>,
    pub state: Cell<MissionSolarState>,
    pub personality: Rc<ShipAiPersonality>,
    pub has_pilot: Cell<bool>,
    pub radius: Cell<f32>,
    pub name: RefCell<String>,
    pub transform: Cell<Transform>,
    pub archetype: Cell<ArchetypeId>,
    pub system: Cell<SystemId>,
    pub loadout: Cell<u32>,
    pub faction: Cell<ReputationGroupId>,
    pub base_2: Cell<BaseId>,
    pub voice: Cell<u32>,
    pub labels: RefCell<Vec<u32>>,
    pub costume: RefCell<Costume>,
    pub text: Rc<FormattedText>,
    pub visit: Cell<VisitState>,
}

impl MissionSolarBase {
    pub fn new() -> Self {
        Self {
            this: Weak::new(),
            id: Cell::new(ObjectId::default()),
            state: Cell::new(MissionSolarState::default()),
            personality: ShipAiPersonality::new(),
            has_pilot: Cell::new(false),
            radius: Cell::new(150.0),
            name: RefCell::new(String::new()),
            transform: Cell::new(Transform::identity()),
            archetype: Cell::new(ArchetypeId::default()),
            system: Cell::new(SystemId::default()),
            loadout: Cell::new(0),
            faction: Cell::new(ReputationGroupId::none()),
            base_2: Cell::new(BaseId::default()),
            voice: Cell::new(0),
            labels: RefCell::new(Vec::new()),
            costume: RefCell::new(Costume::new()),
            text: FormattedText::new(),
            visit: Cell::new(VisitState::default()),
        }
    }
    pub fn new_rc() -> Rc<Self> {
        Rc::new_cyclic(|this| {
            let mut value = Self::new();
            value.this = this.clone();
            value
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Default for MissionSolarBase {
    fn default() -> Self {
        Self::new()
    }
}

pub trait MissionSolar: Any {
    fn mission_solar_base(&self) -> &MissionSolarBase;
    fn mission_solar_rc(&self) -> Rc<dyn MissionSolar>;
    fn name(&self) -> String {
        self.mission_solar_base().name.borrow().clone()
    }
    fn set_name(&self, value: String) {
        *self.mission_solar_base().name.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
    fn destruct(&self) {
        mission_solar_destruct(self)
    }
    fn delete(&self) {
        self.destruct()
    }
    fn has_label(&self, label: u32) -> bool {
        self.mission_solar_base().labels.borrow().contains(&label)
    }
}

pub fn mission_solar_destruct<This: MissionSolar + ?Sized>(this: &This) {
    this.mission_solar_base().text.delete();
}

impl MissionSolar for MissionSolarBase {
    fn mission_solar_base(&self) -> &MissionSolarBase {
        self
    }
    fn mission_solar_rc(&self) -> Rc<dyn MissionSolar> {
        self.rc()
    }
}
