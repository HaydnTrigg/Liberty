use crate::content::MissionCreator;
use crate::content::NameLimits;
use crate::server::ControllersCreateParameters;
use std::any::Any;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct MissionCreateInfoBase {
    pub this: Weak<Self>,
    pub creator: RefCell<Option<Rc<dyn MissionCreator>>>,
    pub parameters: RefCell<Option<Rc<dyn ControllersCreateParameters>>>,
    pub controller_name: RefCell<String>,
}

impl MissionCreateInfoBase {
    pub fn new() -> Self {
        Self {
            this: Weak::new(),
            creator: RefCell::new(Default::default()),
            parameters: RefCell::new(Default::default()),
            controller_name: RefCell::new("".to_string()),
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

pub trait MissionCreateInfo: Any {
    fn mission_create_info_base(&self) -> &MissionCreateInfoBase;
    fn mission_create_info_rc(&self) -> Rc<dyn MissionCreateInfo>;
    fn return_to_creator(&self) {
        let creator = self.mission_create_info_base().creator.borrow().clone();
        if let Some(creator) = creator {
            creator.destroy_parameters();
            creator.release();
            *self.mission_create_info_base().creator.borrow_mut() = None;
        }
    }
    fn required_creator(&self) -> Rc<dyn MissionCreator> {
        self.mission_create_info_base()
            .creator
            .borrow()
            .clone()
            .expect("The mission has no creator.")
    }
    fn controller_name(&self) -> String {
        self.mission_create_info_base()
            .controller_name
            .borrow()
            .clone()
    }
    fn set_controller_name(&self, value: String) {
        *self.mission_create_info_base().controller_name.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::MISSION_TYPE).unwrap_or_default();
    }
    fn copy_from(&self, other: &Rc<dyn MissionCreateInfo>) {
        let other_base = other.mission_create_info_base();
        let creator = other_base.creator.borrow().clone();
        *self.mission_create_info_base().creator.borrow_mut() = creator;
        let parameters = other_base.parameters.borrow().clone();
        *self.mission_create_info_base().parameters.borrow_mut() = parameters;
        self.set_controller_name(other.controller_name());
    }
}

impl MissionCreateInfo for MissionCreateInfoBase {
    fn mission_create_info_base(&self) -> &MissionCreateInfoBase {
        self
    }
    fn mission_create_info_rc(&self) -> Rc<dyn MissionCreateInfo> {
        self.rc()
    }
}
