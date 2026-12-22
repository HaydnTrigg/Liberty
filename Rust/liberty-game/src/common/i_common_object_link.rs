use crate::common::CommonObjectLink;
use crate::common::GameObject;
use std::any::Any;
use std::rc::Rc;

pub trait ICommonObjectLink: Any {
    fn link(&self) -> Rc<CommonObjectLink>;
    fn common_object(&self) -> Option<Rc<dyn GameObject>> {
        self.link().common_object()
    }
    fn set_common_object(&self, value: Option<Rc<dyn GameObject>>) {
        self.link().set_common_object(value);
    }
    fn set_common_object_game_object(&self, object: Option<Rc<dyn GameObject>>) {
        self.set_common_object(object);
    }
    fn get_common_object(&self) -> Option<Rc<dyn GameObject>> {
        self.common_object()
    }
}
