use crate::common::notifications::Notification;
use crate::common::notifications::NotificationBase;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct BayDoorsNotification {
    pub this: Weak<Self>,
    pub base: NotificationBase,
    pub open: bool,
}

impl BayDoorsNotification {
    pub fn new(open: bool) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: NotificationBase::new(),
            open,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn open(&self) -> bool {
        self.open
    }
}

impl Notification for BayDoorsNotification {
    fn notification_base(&self) -> &NotificationBase {
        &self.base
    }
    fn notification_rc(&self) -> Rc<dyn Notification> {
        self.rc()
    }
}
