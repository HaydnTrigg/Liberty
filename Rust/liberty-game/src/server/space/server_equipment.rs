use crate::common::Equip;
use crate::common::INotify;
use crate::common::notifications::EquipDisconnectingNotification;
use crate::common::notifications::Notification;
use crate::server::space::ServerEquippedObject;
use std::any::Any;
use std::cell::RefCell;
use std::rc::Rc;

pub struct ServerEquipmentBase {
    pub equipment: RefCell<Option<Rc<dyn Equip>>>,
    pub owner: Rc<dyn ServerEquippedObject>,
}

impl ServerEquipmentBase {
    pub fn new(equipment: Rc<dyn Equip>, owner: Rc<dyn ServerEquippedObject>) -> Self {
        Self {
            equipment: RefCell::new(Some(equipment)),
            owner,
        }
    }
}

pub trait ServerEquipment: Any + INotify {
    fn server_equipment_base(&self) -> &ServerEquipmentBase;
    fn server_equipment_rc(&self) -> Rc<dyn ServerEquipment>;
    fn required_equipment(&self) -> Rc<dyn Equip> {
        self.server_equipment_base()
            .equipment
            .borrow()
            .clone()
            .expect("The server equipment lost its equipment.")
    }
    fn destruct(&self) {
        server_equipment_destruct(self)
    }
    fn delete(&self) {
        self.destruct()
    }
    fn update(&self, delta: f32) {
        server_equipment_update(self, delta)
    }
}

pub fn server_equipment_destruct<This: ServerEquipment + ?Sized>(this: &This) {
    let equipment = this.server_equipment_base().equipment.borrow().clone();
    if let Some(equipment) = equipment {
        let notify: Rc<dyn INotify> = this.server_equipment_rc();
        equipment.notify_disconnecting(Some(&notify));
    }
}

pub fn server_equipment_update<This: ServerEquipment + ?Sized>(_this: &This, _delta: f32) {}

pub fn server_equipment_notify<This: ServerEquipment + ?Sized>(
    this: &This,
    notification: &Rc<dyn Notification>,
) {
    if (notification.clone() as Rc<dyn Any>)
        .downcast::<EquipDisconnectingNotification>()
        .is_ok()
    {
        let notify: Rc<dyn INotify> = this.server_equipment_rc();
        this.required_equipment()
            .notify_disconnecting(Some(&notify));
        *this.server_equipment_base().equipment.borrow_mut() = None;
    }
}

pub(crate) fn connect_server_equipment(server: Rc<dyn ServerEquipment>) {
    let equipment = server.required_equipment();
    equipment.connect_server_equip(Some(server as Rc<dyn INotify>));
}
