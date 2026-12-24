use std::cell::{Cell, RefCell};
use std::rc::Rc;

use liberty_engine::mathematics::MathConstants;

use crate::thorn_event::{get_step, interpolate_vector};
use crate::{
    Axis, PropertySet, SpatialPropertyIndex, ThornEntityRef, ThornEvent, ThornEventBase,
    ThornEventType, ThornSpatialProperties, ThornTargetType,
};
use glam::{Affine3, Mat3, Quat};

pub struct ThornSpatialPropertyAnimationEvent {
    base: ThornEventBase,
    pub animated_properties: Cell<PropertySet<SpatialPropertyIndex>>,
    pub target_properties: Cell<ThornSpatialProperties>,
    pub quaternion_orientation: Cell<bool>,
    pub axis_rotation_angle: Cell<f32>,
    pub axis_rotation_axis: Cell<Axis>,
    pub target_part: RefCell<Option<String>>,
    pub target_type: Cell<ThornTargetType>,
    start_properties: Cell<ThornSpatialProperties>,
    last_percent: Cell<f32>,
    axis_angle: Cell<f32>,
}

impl ThornSpatialPropertyAnimationEvent {
    pub fn new(
        entity: ThornEntityRef,
        target: Option<ThornEntityRef>,
    ) -> ThornSpatialPropertyAnimationEvent {
        ThornSpatialPropertyAnimationEvent {
            base: ThornEventBase::new(
                ThornEventType::StartSpatialPropertyAnimation,
                entity,
                target,
            ),
            animated_properties: Cell::new(PropertySet::new()),
            target_properties: Cell::new(ThornSpatialProperties::new()),
            quaternion_orientation: Cell::new(false),
            axis_rotation_angle: Cell::new(0.0),
            axis_rotation_axis: Cell::new(Axis::Y),
            target_part: RefCell::new(None),
            target_type: Cell::new(ThornTargetType::default()),
            start_properties: Cell::new(ThornSpatialProperties::new()),
            last_percent: Cell::new(0.0),
            axis_angle: Cell::new(0.0),
        }
    }
}

impl ThornEvent for ThornSpatialPropertyAnimationEvent {
    fn base(&self) -> &ThornEventBase {
        &self.base
    }

    fn start(self: Rc<Self>, _now: u32) -> bool {
        self.axis_angle.set(0.0);

        let entity = self.base.entity();
        let mut start = self.start_properties.get();
        start.transform.translation = entity.base().get_position();
        self.start_properties.set(start);
        let mut start = self.start_properties.get();
        start.transform.matrix3 = entity.base().get_orientation();
        self.start_properties.set(start);
        let mut start = self.start_properties.get();
        start.orientation = Quat::from_mat3(&entity.base().get_orientation());
        self.start_properties.set(start);

        if let Some(target) = self.base.target() {
            let mut target_properties = self.target_properties.get();
            target_properties.transform.translation = target.base().get_position();
            self.target_properties.set(target_properties);
        }

        self.last_percent.set(0.0);
        self.base.set_end_time();
        true
    }

    fn update(self: Rc<Self>, now: u32) -> bool {
        let animated = self.animated_properties.get();
        if !animated.is_empty() {
            let percent = self.base.get_percent(now, true);
            let step = get_step(percent, &self.last_percent);
            let entity = self.base.entity();

            let mut start = self.start_properties.get();
            start.transform.translation = entity.base().get_position();
            self.start_properties.set(start);
            let mut start = self.start_properties.get();
            start.orientation = Quat::from_mat3(&entity.base().get_orientation());
            self.start_properties.set(start);

            if let Some(target) = self.base.target() {
                let mut target_properties = self.target_properties.get();
                target_properties.transform.translation = target.base().get_position();
                self.target_properties.set(target_properties);
                let mut target_properties = self.target_properties.get();
                target_properties.orientation = Quat::from_mat3(&target.base().get_orientation());
                self.target_properties.set(target_properties);

                let mut part = Affine3::IDENTITY;
                let target_part = self.target_part.borrow().clone();
                if self.base.get_part_transform(
                    target,
                    self.target_type.get(),
                    target_part.as_deref(),
                    &mut part,
                ) {
                    let mut target_properties = self.target_properties.get();
                    target_properties.transform = part;
                    target_properties.orientation =
                        Quat::from_mat3(&target_properties.transform.matrix3);
                    self.target_properties.set(target_properties);
                }
            }

            if animated.contains(SpatialPropertyIndex::Position) {
                entity.set_position(interpolate_vector(
                    self.start_properties.get().transform.translation,
                    self.target_properties.get().transform.translation,
                    step,
                ));
            }

            if animated.contains(SpatialPropertyIndex::Orientation) {
                entity.set_orientation(Mat3::from_quat(Quat::slerp(
                    self.start_properties.get().orientation,
                    self.target_properties.get().orientation,
                    step,
                )));
            }

            if animated.contains(SpatialPropertyIndex::AxisRotation) {
                let step_angle = percent * self.axis_rotation_angle.get() - self.axis_angle.get();
                self.axis_angle.set(self.axis_angle.get() + step_angle);

                let mut rotation = Mat3::IDENTITY;
                let mut around_own_axis = true;
                let axis = self.axis_rotation_axis.get();
                match axis {
                    Axis::X | Axis::NegativeX => {
                        around_own_axis = axis == Axis::NegativeX;
                        rotation =
                            Mat3::from_rotation_x(step_angle * MathConstants::DEGREES_TO_RADIANS)
                                * rotation;
                    }
                    Axis::Y | Axis::NegativeY => {
                        around_own_axis = axis == Axis::NegativeY;
                        rotation =
                            Mat3::from_rotation_y(step_angle * MathConstants::DEGREES_TO_RADIANS)
                                * rotation;
                    }
                    Axis::Z | Axis::NegativeZ => {
                        around_own_axis = axis == Axis::NegativeZ;
                        rotation =
                            Mat3::from_rotation_z(step_angle * MathConstants::DEGREES_TO_RADIANS)
                                * rotation;
                    }
                    _ => {}
                }

                let start_orientation = Mat3::from_quat(self.start_properties.get().orientation);
                entity.set_orientation(if around_own_axis {
                    start_orientation * rotation
                } else {
                    rotation * start_orientation
                });
            }
        }
        self.base.is_running(now)
    }
}
