use std::cell::Cell;
use std::rc::Rc;

use liberty_engine::mathematics::{Matrix3, Quaternion, Transform, Vector};

use crate::thorn_utilities::ThornUtilities;
use crate::{
    Axis, ThornEntity, ThornEntityRef, ThornEvent, ThornEventBase, ThornEventType,
    ThornMotionPathEntity,
};

pub struct ThornPathAnimationEvent {
    base: ThornEventBase,
    pub start_percent: Cell<f32>,
    pub stop_percent: Cell<f32>,
    pub length: Cell<f32>,
    pub offset: Cell<Vector>,
    pub up_axis: Cell<Axis>,
    pub front_axis: Cell<Axis>,
    pub update_position: Cell<bool>,
    pub update_orientation: Cell<bool>,
    pub look_at_entity: Cell<bool>,
}

impl ThornPathAnimationEvent {
    pub fn new(entity: ThornEntityRef, target: Option<ThornEntityRef>) -> ThornPathAnimationEvent {
        ThornPathAnimationEvent {
            base: ThornEventBase::new(ThornEventType::StartPathAnimation, entity, target),
            start_percent: Cell::new(0.0),
            stop_percent: Cell::new(1.0),
            length: Cell::new(1.0),
            offset: Cell::new(Vector::default()),
            up_axis: Cell::new(Axis::Y),
            front_axis: Cell::new(Axis::NegativeZ),
            update_position: Cell::new(false),
            update_orientation: Cell::new(false),
            look_at_entity: Cell::new(false),
        }
    }

    fn get_path_percent(&self, now: u32) -> f32 {
        if self.length.get() != 0.0 {
            let elapsed = now.wrapping_sub(self.base.event_time.get());
            let mut percent = elapsed as f32 / self.base.duration.get() as f32;
            if let Some(curve) = self.base.parameter_curve() {
                percent = if self.base.parameter_curve_period.get() > 0 {
                    curve.evaluate_step(elapsed as i32, self.base.parameter_curve_period.get())
                } else {
                    curve.evaluate(percent)
                };
            }
            return percent * self.length.get() + self.start_percent.get();
        }
        1.0
    }
}

impl ThornEvent for ThornPathAnimationEvent {
    fn base(&self) -> &ThornEventBase {
        &self.base
    }

    fn start(self: Rc<Self>, _now: u32) -> bool {
        self.base.set_end_time();
        self.length
            .set(self.stop_percent.get() - self.start_percent.get());
        true
    }

    fn update(self: Rc<Self>, now: u32) -> bool {
        if let Some(path) = self
            .base
            .target()
            .and_then(|target| target.downcast_ref::<ThornMotionPathEntity>())
            && let Some(motion_path) = path.motion_path()
        {
            let percent = self.get_path_percent(now);
            let entity = self.base.entity();

            let mut position = entity.base().get_position();
            let mut orientation = entity.base().get_orientation();

            if self.update_position.get() {
                let mut path_position = Vector::default();
                if motion_path.get_position(percent, &mut path_position) {
                    let mut path_transform = Transform::identity();
                    path_transform.orientation = path.base().get_orientation();
                    path_transform.translation = path.base().get_position();
                    position = path_transform * (path_position + self.offset.get());
                }
            }

            if self.update_orientation.get() {
                if self.look_at_entity.get() {
                    let mut direction = Vector::default();
                    if motion_path.get_tangent(percent, &mut direction) {
                        let mut path_transform = Transform::identity();
                        path_transform.orientation = path.base().get_orientation();
                        direction = path_transform.rotate(direction);
                        let scene = self.base.scene();
                        ThornUtilities::compute_orientation(
                            &mut orientation,
                            direction,
                            self.front_axis.get(),
                            self.up_axis.get(),
                            scene.as_deref(),
                        );
                    }
                } else {
                    let mut path_orientation = Quaternion::default();
                    if motion_path.get_orientation(percent, &mut path_orientation) {
                        orientation = path.base().get_orientation()
                            * Matrix3::from_quaternion(path_orientation);
                    }
                }
            }

            entity.set_orientation(orientation);
            entity.set_position(position);
        }
        self.base.is_running(now)
    }
}
