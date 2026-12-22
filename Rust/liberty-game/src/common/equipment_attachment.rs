use crate::common::AttachedEquip;
use crate::common::GameObject;
use liberty_engine::scene::EngineInstance;
use std::any::Any;
use std::rc::Rc;

#[derive(Default)]
pub struct EquipmentAttachmentBase;

impl EquipmentAttachmentBase {
    pub fn new() -> Self {
        Self
    }
}

pub trait EquipmentAttachment: Any {
    fn equipment_attachment_base(&self) -> &EquipmentAttachmentBase;
    fn equipment_attachment_rc(&self) -> Rc<dyn EquipmentAttachment>;
    fn destruct(&self) {
        equipment_attachment_destruct(self)
    }
    fn delete(&self) {
        self.destruct()
    }
    fn get_root_instance(&self) -> Option<Rc<EngineInstance>>;
    fn get_physics_owner(&self) -> Option<Rc<dyn GameObject>>;
    fn required_physics_owner(&self) -> Rc<dyn GameObject> {
        self.get_physics_owner()
            .expect("The attachment has no physics owner.")
    }
    fn enable_collisions(&self, enable: bool);
    fn connect(&self, equipment: &Rc<dyn AttachedEquip>) -> bool;
    fn disconnect(
        &self,
        equipment: &Rc<dyn AttachedEquip>,
        explode: bool,
    ) -> Option<Rc<dyn GameObject>>;
}

pub fn equipment_attachment_destruct<This: EquipmentAttachment + ?Sized>(_this: &This) {}
