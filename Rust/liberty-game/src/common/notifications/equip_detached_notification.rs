use crate::common::AttachedEquip;
use crate::common::notifications::Notification;
use crate::common::notifications::NotificationBase;
use std::rc::Rc;
use std::rc::Weak;

pub struct EquipDetachedNotification {
    pub this: Weak<Self>,
    pub base: NotificationBase,
    pub equip: Rc<dyn AttachedEquip>,
}

impl EquipDetachedNotification {
    pub fn new(equip: &Rc<dyn AttachedEquip>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: NotificationBase::new(),
            equip: equip.clone(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn equip(&self) -> Rc<dyn AttachedEquip> {
        self.equip.clone()
    }
}

impl Notification for EquipDetachedNotification {
    fn notification_base(&self) -> &NotificationBase {
        &self.base
    }
    fn notification_rc(&self) -> Rc<dyn Notification> {
        self.rc()
    }
}
