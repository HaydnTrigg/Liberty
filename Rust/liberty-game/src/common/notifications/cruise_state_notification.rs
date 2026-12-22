use crate::common::EngineEquipCruiseState;
use crate::common::notifications::Notification;
use crate::common::notifications::NotificationBase;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct CruiseStateNotification {
    pub this: Weak<Self>,
    pub base: NotificationBase,
    pub state: EngineEquipCruiseState,
}

impl CruiseStateNotification {
    pub fn new(state: EngineEquipCruiseState) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: NotificationBase::new(),
            state,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn state(&self) -> EngineEquipCruiseState {
        self.state
    }
}

impl Notification for CruiseStateNotification {
    fn notification_base(&self) -> &NotificationBase {
        &self.base
    }
    fn notification_rc(&self) -> Rc<dyn Notification> {
        self.rc()
    }
}
