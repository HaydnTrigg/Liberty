use crate::common::CompoundInstances;
use liberty_engine::scene::EngineInstance;
use liberty_engine::scene::HardpointInfo;
use liberty_engine::scene::PartName;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct HardpointSummary {
    pub this: Weak<Self>,
    count: Cell<i32>,
    names: RefCell<Vec<Option<String>>>,
    infos: RefCell<Vec<HardpointInfo>>,
    instances: RefCell<Vec<Option<Rc<EngineInstance>>>>,
}

impl HardpointSummary {
    pub fn new() -> Rc<Self> {
        let value = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            count: Cell::new(0),
            names: RefCell::new(Vec::new()),
            infos: RefCell::new(Vec::new()),
            instances: RefCell::new(Vec::new()),
        });
        value.clear();
        value
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        self.destroy();
    }
    pub fn delete(&self) {
        self.destruct()
    }
    pub fn clear(&self) {
        self.count.set(0);
        *self.names.borrow_mut() = Vec::new();
        *self.infos.borrow_mut() = Vec::new();
        *self.instances.borrow_mut() = Vec::new();
    }
    pub fn destroy(&self) {
        for name_index in 0..self.count.get() {
            self.names.borrow_mut()[name_index as usize] = None;
        }
        *self.names.borrow_mut() = Vec::new();
        *self.infos.borrow_mut() = Vec::new();
        *self.instances.borrow_mut() = Vec::new();
        self.clear();
    }
    pub fn get_count(&self) -> i32 {
        self.count.get()
    }
    pub fn get_name(&self, index: i32) -> Option<String> {
        self.names.borrow()[index as usize].clone()
    }
    pub fn get_info(&self, index: i32) -> HardpointInfo {
        self.infos.borrow()[index as usize]
    }
    pub fn get_instance(&self, index: i32) -> Option<Rc<EngineInstance>> {
        self.instances.borrow()[index as usize].clone()
    }
    pub fn find_name(&self, name: Option<&str>) -> i32 {
        let mut index = -1;
        let names = self.names.borrow();
        for hardpoint_index in 0..self.count.get() {
            if same_name(names[hardpoint_index as usize].as_deref(), name) {
                index = hardpoint_index;
            }
        }
        index
    }
    pub fn find_name_instance(&self, name: Option<&str>) -> Option<Rc<EngineInstance>> {
        let index = self.find_name(name);
        if index != -1 {
            return self.instances.borrow()[index as usize].clone();
        }
        None
    }
    pub fn get_info_by_name(&self, name: Option<&str>) -> Option<HardpointInfo> {
        let mut hardpoint_info: Option<HardpointInfo> = None;
        let names = self.names.borrow();
        for hardpoint_index in 0..self.count.get() {
            if same_name(names[hardpoint_index as usize].as_deref(), name) {
                hardpoint_info = Some(self.infos.borrow()[hardpoint_index as usize]);
            }
        }
        hardpoint_info
    }
    fn count_hardpoints(&self, instance: &Rc<EngineInstance>) {
        self.count.set(0);
        for part in CompoundInstances::self_and_parts(instance) {
            self.count
                .set(self.count.get() + part.archetype().hardpoint_names().len() as i32);
        }
    }
    fn fill_hardpoints(&self, instance: &Rc<EngineInstance>) {
        let mut index = 0usize;
        for part in CompoundInstances::self_and_parts(instance) {
            let archetype = part.archetype().clone();
            for name in archetype.hardpoint_names() {
                self.names.borrow_mut()[index] = Some(name.clone());
                if let Some(hardpoint_info) =
                    archetype.try_get_hardpoint(&PartName::from_name(&name))
                {
                    self.infos.borrow_mut()[index] = hardpoint_info;
                }
                self.instances.borrow_mut()[index] = Some(part.clone());
                index += 1;
            }
        }
    }
    pub fn analyze_instance(&self, instance: Option<&Rc<EngineInstance>>) {
        self.destroy();
        if let Some(instance) = instance {
            self.count_hardpoints(instance);
            let count = self.count.get() as usize;
            *self.names.borrow_mut() = vec![None; count];
            *self.infos.borrow_mut() = vec![HardpointInfo::default(); count];
            *self.instances.borrow_mut() = vec![None; count];
            self.fill_hardpoints(instance);
        }
    }
}

fn same_name(left: Option<&str>, right: Option<&str>) -> bool {
    match (left, right) {
        (Some(left), Some(right)) => eq_ignore_case(left, right),
        (None, None) => true,
        _ => false,
    }
}
