use std::cell::{Cell, RefCell};
use std::rc::Rc;

use liberty_engine::mathematics::{Matrix3, Transform, Vector};

use crate::thorn_utilities::ThornUtilities;
use crate::{Axis, ThornEntityRef, ThornEvent, ThornEventBase, ThornEventType, ThornTargetType};

pub struct ThornAttachEntityEvent {
    base: ThornEventBase,
    pub offset: Cell<Vector>,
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
    offset_transform: Cell<Transform>,
}

impl ThornAttachEntityEvent {
    pub fn new(entity: ThornEntityRef, target: Option<ThornEntityRef>) -> ThornAttachEntityEvent {
        ThornAttachEntityEvent {
            base: ThornEventBase::new(ThornEventType::AttachEntity, entity, target),
            offset: Cell::new(Vector::default()),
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
            offset_transform: Cell::new(Transform::identity()),
        }
    }

    fn get_target(&self, target_entity: &ThornEntityRef) -> Transform {
        let mut target = Transform::identity();
        target.translation = target_entity.base().get_position();
        target.orientation = target_entity.base().get_orientation();
        let target_part = self.target_part.borrow().clone();
        self.base.get_part_transform(
            target_entity,
            self.target_type.get(),
            target_part.as_deref(),
            &mut target,
        );
        target
    }

    fn get_offset(&self, target: &Transform) -> Vector {
        if self.entity_relative.get() {
            target.rotate(self.offset.get())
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
            let mut entity_transform = Transform::identity();
            entity_transform.translation = self.base.entity().base().get_position();
            entity_transform.orientation = self.base.entity().base().get_orientation();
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
                    entity.set_orientation(entity_transform.orientation);
                }
            } else {
                if self.update_position.get() {
                    entity.set_position(target.translation + self.get_offset(&target));
                }

                if self.update_orientation.get() {
                    if self.orientation_relative.get() {
                        let entity_transform = target * self.offset_transform.get();
                        entity.set_orientation(entity_transform.orientation);
                    } else {
                        entity.set_orientation(target.orientation);
                    }
                } else if self.look_at_entity.get() {
                    let look_at = target.translation + self.get_offset(&target);
                    let direction = look_at - entity.base().get_position();
                    if direction.magnitude_squared() != 0.0 {
                        let mut orientation = Matrix3::identity();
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
