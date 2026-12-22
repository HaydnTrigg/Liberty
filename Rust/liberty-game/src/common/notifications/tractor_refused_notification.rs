use crate::common::TractorFailureCode;
use crate::common::notifications::Notification;
use crate::common::notifications::NotificationBase;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct TractorRefusedNotification {
    pub this: Weak<Self>,
    pub base: NotificationBase,
    pub code: TractorFailureCode,
}

impl TractorRefusedNotification {
    pub fn new(code: TractorFailureCode) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: NotificationBase::new(),
            code,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn code(&self) -> TractorFailureCode {
        self.code
    }
}

impl Notification for TractorRefusedNotification {
    fn notification_base(&self) -> &NotificationBase {
        &self.base
    }
    fn notification_rc(&self) -> Rc<dyn Notification> {
        self.rc()
    }
}
