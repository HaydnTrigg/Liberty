use crate::common::TractorArm;
use crate::common::notifications::Notification;
use crate::common::notifications::NotificationBase;
use std::rc::Rc;
use std::rc::Weak;

pub struct TractoredLootArrivedNotification {
    pub this: Weak<Self>,
    pub base: NotificationBase,
    pub arm: Rc<TractorArm>,
}

impl TractoredLootArrivedNotification {
    pub fn new(arm: &Rc<TractorArm>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: NotificationBase::new(),
            arm: arm.clone(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn arm(&self) -> Rc<TractorArm> {
        self.arm.clone()
    }
}

impl Notification for TractoredLootArrivedNotification {
    fn notification_base(&self) -> &NotificationBase {
        &self.base
    }
    fn notification_rc(&self) -> Rc<dyn Notification> {
        self.rc()
    }
}
