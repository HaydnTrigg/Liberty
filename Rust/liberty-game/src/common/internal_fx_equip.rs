use crate::common::AnimationDatabase;
use crate::common::ArchetypeEquipment;
use crate::common::ArchetypeInternalFxEquip;
use crate::common::ContinualAnimHandle;
use crate::common::Equip;
use crate::common::EquipBase;
use crate::common::EquipType;
use crate::common::EquipmentItem;
use crate::common::EquippedObject;
use crate::common::InternalEquip;
use crate::common::InternalEquipBase;
use crate::common::equip_destroy;
use crate::common::internal_equip_destruct;
use liberty_engine::scene::animation::AnimationTime;
use liberty_engine::scene::animation::{AnimationOptions, ScriptStart};
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct InternalFxEquip {
    pub this: Weak<Self>,
    pub base: InternalEquipBase,
    pub effect: RefCell<ContinualAnimHandle>,
}

impl InternalFxEquip {
    pub fn new(
        owner: &Rc<dyn EquippedObject>,
        id: u16,
        archetype: &Rc<ArchetypeInternalFxEquip>,
        temporary: bool,
    ) -> Rc<Self> {
        let equipment: Rc<dyn ArchetypeEquipment> = archetype.clone();
        let base = InternalEquipBase::new(EquipType::InternalFx, owner, id, &equipment, temporary);
        let mut effect = ContinualAnimHandle::default();
        let animation = archetype.use_animation.borrow().value.clone();
        if !animation.is_empty() {
            let instance = owner.engine_object_base().instance.borrow().clone();
            effect.handle = owner
                .get_archetype()
                .get_script_set()
                .and_then(|script_set| {
                    script_set
                        .borrow()
                        .create_instance(instance.as_ref(), Some(&animation), None)
                });
            if let Some(handle) = &effect.handle {
                handle.start(ScriptStart::new(
                    AnimationOptions {
                        r#loop: true,
                        ..Default::default()
                    },
                    AnimationTime::CURRENT,
                ));
                AnimationDatabase::add_script(Some(handle));
            }
        }
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            effect: RefCell::new(effect),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn destroy_own(&self) {
        let handle = self.effect.borrow().handle.clone();
        if let Some(handle) = handle {
            AnimationDatabase::remove_script(Some(&handle));
            handle.stop();
            handle.dispose();
            self.effect.borrow_mut().handle = None;
        }
        equip_destroy(self);
    }
}

impl Equip for InternalFxEquip {
    fn equip_base(&self) -> &EquipBase {
        &self.base.base
    }
    fn equip_rc(&self) -> Rc<dyn Equip> {
        self.rc()
    }
    fn destruct(&self) {
        self.destroy_own();
        self.effect.borrow_mut().destruct();
        internal_equip_destruct(self);
    }
    fn get_equipment_item(&self, item: &Rc<EquipmentItem>) -> bool {
        crate::common::internal_equip_get_equipment_item(self, item)
    }
    fn destroy(&self) {
        self.destroy_own();
    }
}

impl InternalEquip for InternalFxEquip {
    fn internal_equip_base(&self) -> &InternalEquipBase {
        &self.base
    }
    fn internal_equip_rc(&self) -> Rc<dyn InternalEquip> {
        self.rc()
    }
}
