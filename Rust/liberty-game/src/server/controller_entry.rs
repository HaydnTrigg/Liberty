use crate::common::LoadingProgress;
use crate::content::ContentModule;
use crate::content::ContentObject;
use crate::server::ControllersCreateParameters;
use crate::server::ControllersPriority;
use crate::server::GameApi;
use liberty_platform::Log;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct ControllerEntry {
    pub this: Weak<Self>,
    pub instance: RefCell<Option<Rc<dyn ContentObject>>>,
    pub module: RefCell<Option<Rc<ContentModule>>>,
    pub heartbeat_interval: Cell<f32>,
    pub time_since_heartbeat: Cell<f32>,
    pub id: Cell<u32>,
    pub priority: Cell<ControllersPriority>,
}

impl ControllerEntry {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            instance: RefCell::new(Default::default()),
            module: RefCell::new(Default::default()),
            heartbeat_interval: Cell::new(Default::default()),
            time_since_heartbeat: Cell::new(Default::default()),
            id: Cell::new(Default::default()),
            priority: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn load(&self, dll: &str, order: ControllersPriority) {
        self.priority.set(order);
        let module = GameApi::dll_load_library(dll);
        let missing = module.is_none();
        *self.module.borrow_mut() = module;
        if missing {
            Log::error(&format!(
                "failed create DLL instance '{}' (make sure file exists)",
                dll
            ));
        }
    }
    pub fn create_instance(
        &self,
        controller_id: u32,
        name: Option<&str>,
        parameters: Option<&Rc<dyn ControllersCreateParameters>>,
    ) -> bool {
        LoadingProgress::refresh();

        *self.instance.borrow_mut() = None;
        if self.module.borrow().is_some() {
            let instance = ContentModule::create_instance(controller_id, name, parameters);
            *self.instance.borrow_mut() = instance;
        }
        self.instance.borrow().is_some()
    }
    pub fn unload(&self) {
        let module = self.module.borrow().clone();
        if let Some(module) = module {
            let instance = self.instance.borrow().clone();
            if let Some(instance) = instance {
                ContentModule::destroy_instance(Some(&instance));
            }
            module.free();
        }
        *self.instance.borrow_mut() = None;
        *self.module.borrow_mut() = None;
    }
    pub fn required_instance(&self) -> Rc<dyn ContentObject> {
        self.instance
            .borrow()
            .clone()
            .expect("The controller has no instance.")
    }
    pub fn duplicate(&self) -> Rc<ControllerEntry> {
        let copy = ControllerEntry::new();
        copy.copy_from(&self.rc());
        copy
    }
    pub fn copy_from(&self, other: &Rc<ControllerEntry>) {
        let instance = other.instance.borrow().clone();
        *self.instance.borrow_mut() = instance;
        let module = other.module.borrow().clone();
        *self.module.borrow_mut() = module;
        self.heartbeat_interval.set(other.heartbeat_interval.get());
        self.time_since_heartbeat
            .set(other.time_since_heartbeat.get());
        self.id.set(other.id.get());
        self.priority.set(other.priority.get());
    }
}
