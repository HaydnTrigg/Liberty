use crate::common::notifications::Notification;
use std::any::Any;
use std::rc::Rc;

pub trait INotify: Any {
    fn notify(&self, notification: &Rc<dyn Notification>);
}
