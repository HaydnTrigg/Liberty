use crate::common::ClientId;
use crate::common::Equip;
use crate::common::INotify;
use crate::common::notifications::NotEnoughPowerNotification;
use crate::common::notifications::Notification;
use crate::server::space::ServerEquipment;
use crate::server::space::ServerEquipmentBase;
use crate::server::space::ServerEquippedObject;
use crate::server::space::connect_server_equipment;
use std::any::Any;
use std::rc::Rc;
use std::rc::Weak;

pub struct ServerThruster {
    pub this: Weak<Self>,
    pub base: ServerEquipmentBase,
}

impl ServerThruster {
    pub fn new(equipment: &Rc<dyn Equip>, owner: &Rc<dyn ServerEquippedObject>) -> Rc<Self> {
        let thruster = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ServerEquipmentBase::new(equipment.clone(), owner.clone()),
        });
        connect_server_equipment(thruster.clone());
        thruster
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ServerEquipment for ServerThruster {
    fn server_equipment_base(&self) -> &ServerEquipmentBase {
        &self.base
    }
    fn server_equipment_rc(&self) -> Rc<dyn ServerEquipment> {
        self.rc()
    }
}

impl INotify for ServerThruster {
    fn notify(&self, notification: &Rc<dyn Notification>) {
        if (notification.clone() as Rc<dyn Any>)
            .downcast::<NotEnoughPowerNotification>()
            .is_err()
        {
            crate::server::space::server_equipment_notify(self, notification);
            return;
        }

        let owner = self.base.owner.clone();
        if owner.common_simple_object().get_owner_player() == ClientId::none() {
            owner.toggle_thrusters(false, ClientId::none());
        }
    }
}
