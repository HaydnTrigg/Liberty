use crate::common::IdString;
use crate::content::MissionWingGroup;
use crate::content::NameLimits;
use crate::content::RandomEncounterParameterizer;
use crate::content::RandomEncounterParameters;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct MissionRandomEncounter {
    pub this: Weak<Self>,
    pub name: RefCell<String>,
    pub enabled: Cell<bool>,
    pub id: Cell<IdString>,
    pub next_group: Cell<i32>,
    pub groups: RefCell<Vec<Rc<MissionWingGroup>>>,
    pub parameters: RefCell<Option<Rc<dyn RandomEncounterParameters>>>,
    pub parameterizer: RefCell<Option<Rc<dyn RandomEncounterParameterizer>>>,
    pub ships_joined: Cell<i32>,
}

impl MissionRandomEncounter {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            name: RefCell::new("".to_string()),
            enabled: Cell::new(Default::default()),
            id: Cell::new(Default::default()),
            next_group: Cell::new(Default::default()),
            groups: RefCell::new(Default::default()),
            parameters: RefCell::new(Default::default()),
            parameterizer: RefCell::new(Default::default()),
            ships_joined: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn name(&self) -> String {
        self.name.borrow().clone()
    }
    pub fn set_name(&self, value: String) {
        *self.name.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::SHORT_NAME).unwrap_or_default();
    }
}
