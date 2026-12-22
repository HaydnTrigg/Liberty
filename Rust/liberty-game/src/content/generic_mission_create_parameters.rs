use crate::content::MissionCreateParameters;
use crate::content::MissionCreateParametersBase;
use crate::content::NameLimits;
use crate::server::ControllersCreateParameters;
use crate::server::ControllersCreateParametersBase;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct GenericMissionCreateParameters {
    pub this: Weak<Self>,
    pub base: MissionCreateParametersBase,
    pub file: RefCell<String>,
}

impl GenericMissionCreateParameters {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: MissionCreateParametersBase::new(),
            file: RefCell::new("".to_string()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn file(&self) -> String {
        self.file.borrow().clone()
    }
    pub fn set_file(&self, value: String) {
        *self.file.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::LONG_NAME).unwrap_or_default();
    }
}

impl ControllersCreateParameters for GenericMissionCreateParameters {
    fn controllers_create_parameters_base(&self) -> &ControllersCreateParametersBase {
        &self.base.base
    }
    fn controllers_create_parameters_rc(&self) -> Rc<dyn ControllersCreateParameters> {
        self.rc()
    }
}

impl MissionCreateParameters for GenericMissionCreateParameters {
    fn mission_create_parameters_base(&self) -> &MissionCreateParametersBase {
        &self.base
    }
    fn mission_create_parameters_rc(&self) -> Rc<dyn MissionCreateParameters> {
        self.rc()
    }
}
