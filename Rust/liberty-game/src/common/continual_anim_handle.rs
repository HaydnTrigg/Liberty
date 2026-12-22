use liberty_engine::scene::animation::ScriptInstance;
use std::rc::Rc;

#[derive(Clone, Default)]
pub struct ContinualAnimHandle {
    pub handle: Option<Rc<ScriptInstance>>,
}

impl ContinualAnimHandle {
    pub fn destruct(&mut self) {
        if let Some(handle) = self.handle.take() {
            handle.stop();
            handle.dispose();
        }
    }
}
