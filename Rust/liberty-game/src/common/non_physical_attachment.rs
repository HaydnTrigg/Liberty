use crate::common::ArchetypeRoot;
use crate::common::AttachedEquip;
use crate::common::AttachedEquipBase;
use crate::common::EquipmentAttachment;
use crate::common::EquipmentAttachmentBase;
use crate::common::GameObject;
use crate::common::GameObjectBase;
use crate::common::GameObjectClass;
use crate::common::GameObjectPartInstance;
use crate::common::GameObjectSlotTrait;
use crate::common::Hierarchy;
use crate::common::PhysicsSystem;
use crate::common::PhysicsSystemCreateParameters;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use liberty_engine::scene::IInstanceHandler;
use liberty_platform::DacomCrc;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct NonPhysicalAttachment {
    pub this: Weak<Self>,
    pub base: EquipmentAttachmentBase,
    pub instance: RefCell<Option<Rc<EngineInstance>>>,
    pub part_id: Cell<u32>,
    pub in_owner_part_list: Cell<bool>,
    pub part_shield: Cell<bool>,
}

impl NonPhysicalAttachment {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: EquipmentAttachmentBase::new(),
            instance: RefCell::new(Default::default()),
            part_id: Cell::new(Default::default()),
            in_owner_part_list: Cell::new(Default::default()),
            part_shield: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl EquipmentAttachment for NonPhysicalAttachment {
    fn equipment_attachment_base(&self) -> &EquipmentAttachmentBase {
        &self.base
    }
    fn equipment_attachment_rc(&self) -> Rc<dyn EquipmentAttachment> {
        self.rc()
    }
    fn destruct(&self) {
        crate::common::equipment_attachment_destruct(self);
    }
    fn get_root_instance(&self) -> Option<Rc<EngineInstance>> {
        self.instance.borrow().clone()
    }
    fn get_physics_owner(&self) -> Option<Rc<dyn GameObject>> {
        self.instance
            .borrow()
            .as_ref()
            .and_then(|instance| instance.owner())
    }
    fn enable_collisions(&self, enable: bool) {
        let instance = self.instance.borrow().clone();
        let Some(instance) = instance.filter(|_| enable != self.in_owner_part_list.get()) else {
            return;
        };
        let Some(owner) = self.get_physics_owner() else {
            return;
        };
        if enable {
            let part = GameObjectPartInstance::new();
            part.part.set(self.part_id.get());
            *part.instance.borrow_mut() = Some(instance);
            part.shield.set(self.part_shield.get());
            owner.game_object_base().parts.borrow_mut().push(part);
            self.in_owner_part_list.set(true);
        } else {
            let parts = &owner.game_object_base().parts;
            let found = parts.borrow().iter().position(|entry| {
                entry
                    .instance
                    .borrow()
                    .as_ref()
                    .is_some_and(|other| Rc::ptr_eq(other, &instance))
            });
            if let Some(found) = found {
                self.part_shield.set(parts.borrow()[found].shield.get());
                parts.borrow_mut().remove(found);
            }
            self.in_owner_part_list.set(false);
        }
    }
    fn connect(&self, equipment: &Rc<dyn AttachedEquip>) -> bool {
        let instance = equipment.get_archetype().create_instance(None);
        *self.instance.borrow_mut() = instance.clone();
        if let Some(instance) = &instance {
            instance.update_joints();
        }
        let Some(instance) = instance else {
            return false;
        };
        let child_hardpoint = equipment
            .attached_equipment_archetype()
            .archetype_attached_equipment_base()
            .child_hardpoint
            .borrow()
            .get_string();
        if AttachedEquipBase::connect_hardpoints(
            equipment.get_parent_connector(false).as_ref(),
            Some(&equipment.get_parent_hardpoint_name().get_string()),
            Some(&instance),
            Some(&child_hardpoint),
        )
        .is_none()
        {
            AttachedEquipBase::report_connect_failure(equipment);
            return false;
        }
        self.part_id.set(DacomCrc::compute_str(
            &equipment.get_parent_hardpoint_name().get_string(),
        ));
        let owner = Hierarchy::require_object(equipment.get_parent_connector(false).as_ref());
        instance.set_owner(Some(owner.clone()));
        let part = GameObjectPartInstance::new();
        part.part.set(self.part_id.get());
        *part.instance.borrow_mut() = Some(instance.clone());
        part.shield.set(false);
        owner.game_object_base().parts.borrow_mut().push(part);
        for child in instance.descendants() {
            child.set_owner(Some(owner.clone()));
        }
        self.in_owner_part_list.set(true);
        true
    }
    fn disconnect(
        &self,
        equipment: &Rc<dyn AttachedEquip>,
        explode: bool,
    ) -> Option<Rc<dyn GameObject>> {
        let mut object: Option<Rc<dyn GameObject>> = None;
        let instance = self.instance.borrow().clone();
        let owner = instance.as_ref().and_then(|instance| instance.owner());
        match (&instance, &owner) {
            (Some(instance), Some(owner)) => {
                if explode {
                    let parts = &owner.game_object_base().parts;
                    let found = parts
                        .borrow()
                        .iter()
                        .position(|entry| entry.part.get() == self.part_id.get());
                    if let Some(found) = found {
                        parts.borrow_mut().remove(found);
                    }
                    instance.detach();
                    let created = GameObjectBase::alloc(GameObjectClass::EquipmentObject);
                    let archetype: Rc<dyn ArchetypeRoot> = equipment.get_archetype();
                    created.open(archetype.clone());
                    let handler: Rc<dyn IInstanceHandler> = created.clone();
                    instance.set_handler(handler);
                    let parameters = PhysicsSystemCreateParameters::new();
                    parameters
                        .collision_group
                        .set(PhysicsSystem::collision_group_of(
                            equipment.get_owner().simple_object_base().id.get(),
                        ));
                    parameters.unmovable.set(false);
                    parameters.anim_technique.set(GameObjectBase::ANIM_ATTACHED);
                    parameters.system.set(owner.game_object_base().system.get());
                    parameters
                        .mass
                        .set(archetype.archetype_root_base().mass.get());
                    if archetype.archetype_root_base().has_rotation_inertia.get() {
                        parameters.has_inertia.set(true);
                        parameters
                            .moment_of_inertia
                            .set(archetype.archetype_root_base().rotation_inertia.get());
                    }
                    parameters.linear_damping.set(0.0);
                    parameters.angular_damping.set(Vector::new(0.0, 0.0, 0.0));
                    parameters.collision_state.set(true);
                    PhysicsSystem::make_physical(created.clone(), &parameters);
                    if created.game_object_base().physical.borrow().is_some() {
                        PhysicsSystem::add_to_velocity(
                            &created,
                            PhysicsSystem::get_velocity(owner),
                        );
                        object = Some(created);
                    } else {
                        AttachedEquipBase::report_physics_failure(equipment);
                        created.release();
                    }
                } else {
                    PhysicsSystem::destroy_part(instance);
                }
            }
            _ => {
                if let Some(instance) = &instance {
                    instance.destroy();
                }
            }
        }
        *self.instance.borrow_mut() = None;
        self.part_id.set(0);
        self.in_owner_part_list.set(false);
        object
    }
}
