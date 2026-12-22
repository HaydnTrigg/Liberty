use crate::common::ArchetypeRoot;
use crate::common::AttachedEquip;
use crate::common::AttachedEquipBase;
use crate::common::EquipmentAttachment;
use crate::common::EquipmentAttachmentBase;
use crate::common::GameObject;
use crate::common::GameObjectBase;
use crate::common::GameObjectClass;
use crate::common::PhysicsSystem;
use crate::common::PhysicsSystemCreateParameters;
use crate::common::PhysicsSystemDetachParameters;
use liberty_engine::scene::EngineInstance;
use liberty_engine::scene::IInstanceHandler;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct PhysicalAttachment {
    pub this: Weak<Self>,
    pub base: EquipmentAttachmentBase,
    pub object: RefCell<Option<Rc<dyn GameObject>>>,
}

impl PhysicalAttachment {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: EquipmentAttachmentBase::new(),
            object: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn required_object(&self) -> Rc<dyn GameObject> {
        self.object
            .borrow()
            .clone()
            .expect("The piece is not attached.")
    }
}

impl EquipmentAttachment for PhysicalAttachment {
    fn equipment_attachment_base(&self) -> &EquipmentAttachmentBase {
        &self.base
    }
    fn equipment_attachment_rc(&self) -> Rc<dyn EquipmentAttachment> {
        self.rc()
    }
    fn destruct(&self) {
        let object = self.object.borrow().clone();
        if let Some(object) = object {
            object.release();
        }
        crate::common::equipment_attachment_destruct(self);
    }
    fn get_root_instance(&self) -> Option<Rc<EngineInstance>> {
        self.object
            .borrow()
            .as_ref()
            .and_then(|object| object.engine_object_base().instance.borrow().clone())
    }
    fn get_physics_owner(&self) -> Option<Rc<dyn GameObject>> {
        self.object.borrow().clone()
    }
    fn enable_collisions(&self, enable: bool) {
        let object = self.object.borrow().clone();
        if let Some(object) = object
            && PhysicsSystem::get_collision_state(&object) != enable
        {
            PhysicsSystem::set_collision_state(&object, enable);
        }
    }
    fn connect(&self, equipment: &Rc<dyn AttachedEquip>) -> bool {
        let owner = equipment.get_owner();
        let object = GameObjectBase::alloc(GameObjectClass::EquipmentObject);
        *self.object.borrow_mut() = Some(object.clone());
        let archetype: Rc<dyn ArchetypeRoot> = equipment.get_archetype();
        object.open(archetype.clone());
        let handler: Rc<dyn IInstanceHandler> = object.clone();
        archetype.create_instance(Some(&handler));
        let instance = object.engine_object_base().instance.borrow().clone();
        if let Some(instance) = &instance {
            instance.update_joints();
        }
        let mut connected = false;
        let child_hardpoint = equipment
            .attached_equipment_archetype()
            .archetype_attached_equipment_base()
            .child_hardpoint
            .borrow()
            .get_string();
        if AttachedEquipBase::connect_hardpoints(
            equipment.get_parent_connector(false).as_ref(),
            Some(&equipment.get_parent_hardpoint_name().get_string()),
            instance.as_ref(),
            Some(&child_hardpoint),
        )
        .is_some()
        {
            let parameters = PhysicsSystemCreateParameters::new();
            parameters
                .collision_group
                .set(PhysicsSystem::collision_group_of(
                    owner.simple_object_base().id.get(),
                ));
            parameters.unmovable.set(false);
            parameters.anim_technique.set(GameObjectBase::ANIM_ATTACHED);
            parameters.system.set(owner.game_object_base().system.get());
            parameters.collision_state.set(false);
            PhysicsSystem::make_physical(object.clone(), &parameters);
            if object.game_object_base().physical.borrow().is_some() {
                let owner_object: Rc<dyn GameObject> = owner.clone();
                PhysicsSystem::attach(&owner_object, &object);
                object.enable_collisions(true);
                connected = true;
            } else {
                AttachedEquipBase::report_physics_failure(equipment);
            }
        } else {
            AttachedEquipBase::report_connect_failure(equipment);
        }
        if connected {
            object.add_reference();
        } else {
            object.release();
            *self.object.borrow_mut() = None;
        }
        connected
    }
    fn disconnect(
        &self,
        equipment: &Rc<dyn AttachedEquip>,
        explode: bool,
    ) -> Option<Rc<dyn GameObject>> {
        let mut debris: Option<Rc<dyn GameObject>> = None;
        if explode {
            let parameters = PhysicsSystemDetachParameters::new();
            let archetype = equipment.get_archetype();
            parameters
                .mass
                .set(archetype.archetype_root_base().mass.get());
            if archetype.archetype_root_base().has_rotation_inertia.get() {
                parameters.has_inertia.set(true);
                parameters
                    .inertia
                    .set(archetype.archetype_root_base().rotation_inertia.get());
            }
            debris = PhysicsSystem::detach_part(
                &self.required_object().required_instance(),
                &parameters,
            );
        } else {
            PhysicsSystem::destroy_part(&self.required_object().required_instance());
        }
        self.required_object().release();
        *self.object.borrow_mut() = None;
        debris
    }
}
