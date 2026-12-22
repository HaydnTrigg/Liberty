use crate::common::notifications::Notification;
use crate::common::notifications::NotificationBase;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct CollisionGroupDestroyedNotification {
    pub this: Weak<Self>,
    pub base: NotificationBase,
    pub group: u16,
}

impl CollisionGroupDestroyedNotification {
    pub fn new(group: u16) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: NotificationBase::new(),
            group,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn group(&self) -> u16 {
        self.group
    }
}

impl Notification for CollisionGroupDestroyedNotification {
    fn notification_base(&self) -> &NotificationBase {
        &self.base
    }
    fn notification_rc(&self) -> Rc<dyn Notification> {
        self.rc()
    }
}
