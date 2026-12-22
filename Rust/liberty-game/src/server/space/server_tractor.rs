use crate::common::Equip;
use crate::common::INotify;
use crate::common::ObjectType;
use crate::common::ObjectTypeSet;
use crate::common::Ship;
use crate::common::SimpleObject;
use crate::common::notifications::Notification;
use crate::common::notifications::TractoredLootArrivedNotification;
use crate::server::space::ServerEquipment;
use crate::server::space::ServerEquipmentBase;
use crate::server::space::ServerEquippedObject;
use crate::server::space::connect_server_equipment;
use std::any::Any;
use std::rc::Rc;
use std::rc::Weak;

pub struct ServerTractor {
    pub this: Weak<Self>,
    pub base: ServerEquipmentBase,
}

impl ServerTractor {
    pub fn new(equipment: &Rc<dyn Equip>, owner: &Rc<dyn ServerEquippedObject>) -> Rc<Self> {
        let tractor = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ServerEquipmentBase::new(equipment.clone(), owner.clone()),
        });
        connect_server_equipment(tractor.clone());
        tractor
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ServerEquipment for ServerTractor {
    fn server_equipment_base(&self) -> &ServerEquipmentBase {
        &self.base
    }
    fn server_equipment_rc(&self) -> Rc<dyn ServerEquipment> {
        self.rc()
    }
}

impl INotify for ServerTractor {
    fn notify(&self, notification: &Rc<dyn Notification>) {
        if let Ok(arrived) =
            (notification.clone() as Rc<dyn Any>).downcast::<TractoredLootArrivedNotification>()
            && let Some(loot) = arrived.arm.get_target()
        {
            let owner = self.base.owner.clone();
            let ship = (owner.common_simple_object() as Rc<dyn Any>)
                .downcast::<Ship>()
                .expect("Unable to cast the object to a ship.");
            let count = ship.get_space_for_cargo_type(&loot.required_contents());
            if count != 0 {
                let object = owner
                    .required_system()
                    .find_types(loot.get_id(), ObjectTypeSet::create(&[ObjectType::Loot]));
                if let Some(object) = object
                    && !object.is_dead()
                {
                    owner.required_system().tractor_in(
                        &object,
                        &owner,
                        count,
                        self.required_equipment().get_id(),
                    );
                }
            }
        }

        crate::server::space::server_equipment_notify(self, notification);
    }
}
