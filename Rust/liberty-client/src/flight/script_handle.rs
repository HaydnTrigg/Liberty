use liberty_engine::scene::EngineInstance;
use liberty_engine::scene::animation::ScriptInstance;
use liberty_engine::scene::animation::ScriptSet;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct ScriptHandle {
    pub this: Weak<Self>,
    pub handle: RefCell<Option<Rc<ScriptInstance>>>,
}

impl ScriptHandle {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            handle: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {
        self.release();
    }
    pub fn create(
        &self,
        scripts: Option<&Rc<RefCell<ScriptSet>>>,
        root: Option<&Rc<EngineInstance>>,
        name: Option<&str>,
    ) {
        let handle = scripts.and_then(|scripts| scripts.borrow().create_instance(root, name, None));
        *self.handle.borrow_mut() = handle;
    }
    pub fn release(&self) {
        let handle = self.handle.borrow_mut().take();
        if let Some(handle) = handle {
            handle.stop();
            handle.dispose();
        }
    }
}
