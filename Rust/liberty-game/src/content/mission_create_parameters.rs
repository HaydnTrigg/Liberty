use crate::common::ClientId;
use crate::content::IMissionOwner;
use crate::server::ControllersCreateParameters;
use crate::server::ControllersCreateParametersBase;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct MissionCreateParametersBase {
    pub this: Weak<Self>,
    pub base: ControllersCreateParametersBase,
    pub client: Cell<ClientId>,
    pub owner: RefCell<Option<Rc<dyn IMissionOwner>>>,
}

impl MissionCreateParametersBase {
    pub fn new() -> Self {
        Self {
            this: Weak::new(),
            base: ControllersCreateParametersBase::new(),
            client: Cell::new(Default::default()),
            owner: RefCell::new(Default::default()),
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

pub trait MissionCreateParameters: ControllersCreateParameters {
    fn mission_create_parameters_base(&self) -> &MissionCreateParametersBase;
    fn mission_create_parameters_rc(&self) -> Rc<dyn MissionCreateParameters>;
}

impl ControllersCreateParameters for MissionCreateParametersBase {
    fn controllers_create_parameters_base(&self) -> &ControllersCreateParametersBase {
        &self.base
    }
    fn controllers_create_parameters_rc(&self) -> Rc<dyn ControllersCreateParameters> {
        self.rc()
    }
}

impl MissionCreateParameters for MissionCreateParametersBase {
    fn mission_create_parameters_base(&self) -> &MissionCreateParametersBase {
        self
    }
    fn mission_create_parameters_rc(&self) -> Rc<dyn MissionCreateParameters> {
        self.rc()
    }
}
