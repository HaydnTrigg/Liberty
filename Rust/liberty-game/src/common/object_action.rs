use std::any::Any;
use std::rc::Rc;

#[derive(Default)]
pub struct ObjectActionBase;

impl ObjectActionBase {
    pub fn new() -> Self {
        Self
    }
}

pub trait ObjectAction: Any {
    fn object_action_base(&self) -> &ObjectActionBase;
    fn object_action_rc(&self) -> Rc<dyn ObjectAction>;
    fn update(&self, delta: f32) -> bool;
    fn get_id(&self) -> Option<String> {
        object_action_get_id(self)
    }
    fn destruct(&self) {
        object_action_destruct(self)
    }
    fn delete(&self) {
        self.destruct()
    }
}

pub fn object_action_get_id<This: ObjectAction + ?Sized>(_this: &This) -> Option<String> {
    Some(String::new())
}

pub fn object_action_destruct<This: ObjectAction + ?Sized>(_this: &This) {}
