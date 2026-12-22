use crate::common::CollisionGroupInstance;
use crate::common::notifications::Notification;
use crate::common::notifications::NotificationBase;
use std::rc::Rc;
use std::rc::Weak;

pub struct CollisionGroupDetachedNotification {
    pub this: Weak<Self>,
    pub base: NotificationBase,
    pub group: Rc<CollisionGroupInstance>,
}

impl CollisionGroupDetachedNotification {
    pub fn new(group: &Rc<CollisionGroupInstance>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: NotificationBase::new(),
            group: group.clone(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn group(&self) -> Rc<CollisionGroupInstance> {
        self.group.clone()
    }
}

impl Notification for CollisionGroupDetachedNotification {
    fn notification_base(&self) -> &NotificationBase {
        &self.base
    }
    fn notification_rc(&self) -> Rc<dyn Notification> {
        self.rc()
    }
}
