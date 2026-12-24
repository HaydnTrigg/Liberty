use std::cell::{Cell, RefCell};
use std::rc::Rc;

use crate::thorn_utilities::ThornUtilities;
use crate::{Axis, ThornEntityRef, ThornEvent, ThornEventBase, ThornEventType, ThornTargetType};
use glam::{Affine3, Mat3, Vec3};

pub struct ThornAttachEntityEvent {
    base: ThornEventBase,
    pub offset: Cell<Vec3>,
    pub target_type: Cell<ThornTargetType>,
    pub up_axis: Cell<Axis>,
    pub front_axis: Cell<Axis>,
    pub target_part: RefCell<Option<String>>,
    pub update_position: Cell<bool>,
    pub update_orientation: Cell<bool>,
    pub look_at_entity: Cell<bool>,
    pub entity_relative: Cell<bool>,
    pub parent_child: Cell<bool>,
    pub orientation_relative: Cell<bool>,
    offset_transform: Cell<Affine3>,
}

impl ThornAttachEntityEvent {
    pub fn new(entity: ThornEntityRef, target: Option<ThornEntityRef>) -> ThornAttachEntityEvent {
        ThornAttachEntityEvent {
            base: ThornEventBase::new(ThornEventType::AttachEntity, entity, target),
            offset: Cell::new(Vec3::default()),
            target_type: Cell::new(ThornTargetType::default()),
            up_axis: Cell::new(Axis::Y),
            front_axis: Cell::new(Axis::NegativeZ),
            target_part: RefCell::new(None),
            update_position: Cell::new(false),
            update_orientation: Cell::new(false),
            look_at_entity: Cell::new(false),
            entity_relative: Cell::new(false),
            parent_child: Cell::new(false),
            orientation_relative: Cell::new(false),
            offset_transform: Cell::new(Affine3::IDENTITY),
        }
    }

    fn get_target(&self, target_entity: &ThornEntityRef) -> Affine3 {
        let mut target = Affine3::IDENTITY;
        target.translation = target_entity.base().get_position();
        target.matrix3 = target_entity.base().get_orientation();
        let target_part = self.target_part.borrow().clone();
        self.base.get_part_transform(
            target_entity,
            self.target_type.get(),
            target_part.as_deref(),
            &mut target,
        );
        target
    }

    fn get_offset(&self, target: &Affine3) -> Vec3 {
        if self.entity_relative.get() {
            target.transform_vector3(self.offset.get())
        } else {
            self.offset.get()
        }
    }
}

impl ThornEvent for ThornAttachEntityEvent {
    fn base(&self) -> &ThornEventBase {
        &self.base
    }

    fn start(self: Rc<Self>, _now: u32) -> bool {
        self.base.set_end_time();

        if let Some(target_entity) = self.base.target() {
            let target = self.get_target(target_entity);
            let mut entity_transform = Affine3::IDENTITY;
            entity_transform.translation = self.base.entity().base().get_position();
            entity_transform.matrix3 = self.base.entity().base().get_orientation();
            self.offset_transform
                .set(target.inverse() * entity_transform);
        }
        true
    }

    fn update(self: Rc<Self>, now: u32) -> bool {
        if let Some(target_entity) = self.base.target() {
            let entity = self.base.entity();
            let target = self.get_target(target_entity);
            if self.parent_child.get() {
                let entity_transform = target * self.offset_transform.get();
                if self.update_position.get() {
                    entity.set_position(entity_transform.translation);
                }
                if self.update_orientation.get() {
                    entity.set_orientation(entity_transform.matrix3);
                }
            } else {
                if self.update_position.get() {
                    entity.set_position(target.translation + self.get_offset(&target));
                }

                if self.update_orientation.get() {
                    if self.orientation_relative.get() {
                        let entity_transform = target * self.offset_transform.get();
                        entity.set_orientation(entity_transform.matrix3);
                    } else {
                        entity.set_orientation(target.matrix3);
                    }
                } else if self.look_at_entity.get() {
                    let look_at = target.translation + self.get_offset(&target);
                    let direction = look_at - entity.base().get_position();
                    if direction.length_squared() != 0.0 {
                        let mut orientation = Mat3::IDENTITY;
                        let scene = self.base.scene();
                        ThornUtilities::compute_orientation(
                            &mut orientation,
                            direction,
                            self.front_axis.get(),
                            self.up_axis.get(),
                            scene.as_deref(),
                        );
                        entity.set_orientation(orientation);
                    }
                }
            }
        }
        self.base.is_running(now)
    }
}
