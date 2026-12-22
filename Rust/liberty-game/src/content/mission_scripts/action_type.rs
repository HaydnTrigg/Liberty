use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use std::rc::Rc;
use std::rc::Weak;

pub type TriggerActionFactory = Rc<dyn Fn(&Rc<dyn MissionBase>) -> Rc<dyn TriggerAction>>;

pub struct ActionType {
    pub this: Weak<Self>,
    pub name: String,
    pub create: TriggerActionFactory,
}

impl ActionType {
    pub fn new() -> Rc<Self> {
        panic!("ActionType has required members: use ActionType::new_type.")
    }
    pub fn new_type(name: &str, create: TriggerActionFactory) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            name: name.to_string(),
            create,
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
    pub fn create(&self) -> TriggerActionFactory {
        self.create.clone()
    }
}
