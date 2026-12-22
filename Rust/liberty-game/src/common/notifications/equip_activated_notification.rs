use crate::common::notifications::Notification;
use crate::common::notifications::NotificationBase;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct EquipActivatedNotification {
    pub this: Weak<Self>,
    pub base: NotificationBase,
}

impl EquipActivatedNotification {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: NotificationBase::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Notification for EquipActivatedNotification {
    fn notification_base(&self) -> &NotificationBase {
        &self.base
    }
    fn notification_rc(&self) -> Rc<dyn Notification> {
        self.rc()
    }
}
