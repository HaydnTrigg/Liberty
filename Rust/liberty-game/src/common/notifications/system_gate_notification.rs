use crate::common::SolarGateNotice;
use crate::common::notifications::Notification;
use crate::common::notifications::NotificationBase;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct SystemGateNotification {
    pub this: Weak<Self>,
    pub base: NotificationBase,
    pub notice: SolarGateNotice,
}

impl SystemGateNotification {
    pub fn new(notice: SolarGateNotice) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: NotificationBase::new(),
            notice,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn notice(&self) -> SolarGateNotice {
        self.notice
    }
}

impl Notification for SystemGateNotification {
    fn notification_base(&self) -> &NotificationBase {
        &self.base
    }
    fn notification_rc(&self) -> Rc<dyn Notification> {
        self.rc()
    }
}
