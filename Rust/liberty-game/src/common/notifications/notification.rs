use std::any::Any;
use std::rc::Rc;

#[derive(Default)]
pub struct NotificationBase;

impl NotificationBase {
    pub fn new() -> Self {
        Self
    }
}

pub trait Notification: Any {
    fn notification_base(&self) -> &NotificationBase;
    fn notification_rc(&self) -> Rc<dyn Notification>;
}
