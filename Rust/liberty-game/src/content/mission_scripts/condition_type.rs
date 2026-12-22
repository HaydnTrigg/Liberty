use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerCondition;
use std::any::TypeId;
use std::rc::Rc;
use std::rc::Weak;

pub type TriggerConditionFactory = Rc<dyn Fn(&Rc<dyn MissionBase>) -> Rc<dyn TriggerCondition>>;

pub struct ConditionType {
    pub this: Weak<Self>,
    pub name: String,
    pub create: TriggerConditionFactory,
    pub events: Vec<TypeId>,
}

impl ConditionType {
    pub fn new() -> Rc<Self> {
        panic!("ConditionType has required members: use ConditionType::new_type.")
    }
    pub fn new_type(name: &str, create: TriggerConditionFactory, events: Vec<TypeId>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            name: name.to_string(),
            create,
            events,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn name(&self) -> String {
        self.name.clone()
    }
    pub fn create(&self) -> TriggerConditionFactory {
        self.create.clone()
    }
    pub fn events(&self) -> Vec<TypeId> {
        self.events.clone()
    }
}
