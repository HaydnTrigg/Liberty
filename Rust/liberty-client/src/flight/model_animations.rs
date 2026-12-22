use liberty_engine::scene::EngineInstance;
use liberty_engine::scene::animation::ScriptInstance;
use liberty_engine::scene::animation::ScriptSet;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct ModelAnimations {
    pub this: Weak<Self>,
    pub count: Cell<i32>,
    pub names: RefCell<Vec<Option<String>>>,
    pub durations: RefCell<Vec<f32>>,
    pub scripts: RefCell<Option<Rc<RefCell<ScriptSet>>>>,
}

impl ModelAnimations {
    pub fn new() -> Rc<Self> {
        let animations = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            ..Default::default()
        });
        animations.initialize();
        animations
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {
        self.release();
    }
    pub fn initialize(&self) {
        self.count.set(0);
        self.names.borrow_mut().clear();
        self.durations.borrow_mut().clear();
        *self.scripts.borrow_mut() = None;
    }
    pub fn release(&self) {
        self.initialize();
    }
    pub fn find(&self, name: Option<&str>) -> i32 {
        self.names
            .borrow()
            .iter()
            .take(self.count.get() as usize)
            .position(|own| own.as_deref() == name)
            .map_or(-1, |index| index as i32)
    }
    pub fn set_scripts(&self, script_set: Option<Rc<RefCell<ScriptSet>>>) {
        if let Some(script_set) = &script_set {
            let script_set = script_set.borrow();
            let names = script_set.names();
            self.count.set(script_set.scripts().len() as i32);
            *self.durations.borrow_mut() = names
                .iter()
                .map(|name| script_set.duration(Some(name)))
                .collect();
            *self.names.borrow_mut() = names.into_iter().map(Some).collect();
        }
        *self.scripts.borrow_mut() = script_set;
    }
    pub fn create_script_instance(
        &self,
        root_instance: Option<&Rc<EngineInstance>>,
        script_index: i32,
    ) -> Option<Rc<ScriptInstance>> {
        let scripts = self.scripts.borrow().clone()?;
        let name = self.names.borrow()[script_index as usize].clone();
        let scripts = scripts.borrow();
        scripts.create_instance(root_instance, name.as_deref(), None)
    }
    pub fn release_script(&self, script: &mut Option<Rc<ScriptInstance>>) {
        if let Some(script) = script.take() {
            script.stop();
            script.dispose();
        }
    }
}
