use std::cell::{Cell, RefCell};
use std::rc::Rc;

use liberty_engine::mathematics::{Matrix3, Transform, Vector};

use crate::thorn_utilities::ThornUtilities;
use crate::{
    Axis, ThornCompoundEntity, ThornControl, ThornEntity, ThornEntityRef, ThornEvent,
    ThornEventBase, ThornEventType, ThornIKFlags, ThornTargetType,
};

pub struct ThornIKEvent {
    base: ThornEventBase,
    pub count_to_root: Cell<u32>,
    pub up_axis: Cell<Axis>,
    pub front_axis: Cell<Axis>,
    pub damping_factor: Cell<f32>,
    pub point_at: Cell<bool>,
    pub move_to: Cell<bool>,
    pub transition_duration: Cell<f32>,
    pub end_effector: RefCell<Option<String>>,
    pub target_part: RefCell<Option<String>>,
    pub target_type: Cell<ThornTargetType>,
    pub end_effector_transform: Cell<Transform>,
}

impl ThornIKEvent {
    pub fn new(entity: ThornEntityRef, target: Option<ThornEntityRef>) -> ThornIKEvent {
        ThornIKEvent {
            base: ThornEventBase::new(ThornEventType::StartIK, entity, target),
            count_to_root: Cell::new(0),
            up_axis: Cell::new(Axis::Y),
            front_axis: Cell::new(Axis::NegativeZ),
            damping_factor: Cell::new(1.0),
            point_at: Cell::new(false),
            move_to: Cell::new(false),
            transition_duration: Cell::new(1.0),
            end_effector: RefCell::new(None),
            target_part: RefCell::new(None),
            target_type: Cell::new(ThornTargetType::default()),
            end_effector_transform: Cell::new(Transform::identity()),
        }
    }

    pub fn flags(&self) -> ThornIKFlags {
        ThornIKFlags(self.base.event_flags.get())
    }

    fn compound_control(&self) -> Option<(&ThornCompoundEntity, Rc<dyn ThornControl>)> {
        let entity = self.base.entity().downcast_ref::<ThornCompoundEntity>()?;
        let control = entity.base().control()?;
        Some((entity, control))
    }

    fn aim(
        &self,
        entity: &ThornCompoundEntity,
        target_entity: &ThornEntityRef,
    ) -> (Vector, Matrix3) {
        if let Some(control) = entity.base().control() {
            let end_effector = self.end_effector.borrow().clone();
            self.end_effector_transform.set(control.get_part_transform(
                ThornTargetType::Part,
                end_effector.as_deref(),
                self.end_effector_transform.get(),
            ));
            if let Some(scene) = self.base.scene() {
                self.end_effector_transform
                    .set(scene.transform.get().inverse() * self.end_effector_transform.get());
            }
        }

        let mut target = Transform::identity();
        target.translation = target_entity.base().get_position();
        let target_part = self.target_part.borrow().clone();
        self.base.get_part_transform(
            target_entity,
            self.target_type.get(),
            target_part.as_deref(),
            &mut target,
        );

        let mut position = target.translation;
        let mut orientation = Matrix3::identity();
        let scene = self.base.scene();
        ThornUtilities::compute_orientation(
            &mut orientation,
            target.translation - self.end_effector_transform.get().translation,
            self.front_axis.get(),
            self.up_axis.get(),
            scene.as_deref(),
        );

        if let Some(scene) = scene {
            position = scene.transform.get() * position;
            orientation = scene.transform.get().orientation * orientation;
        }
        (position, orientation)
    }
}

impl ThornEvent for ThornIKEvent {
    fn base(&self) -> &ThornEventBase {
        &self.base
    }

    fn start(self: Rc<Self>, _now: u32) -> bool {
        self.base.set_end_time();
        if let Some((entity, control)) = self.compound_control()
            && let Some(target) = self.base.target()
        {
            let (position, orientation) = self.aim(entity, target);
            return control.start_ik(&self, position, orientation);
        }
        false
    }

    fn update(self: Rc<Self>, now: u32) -> bool {
        if let Some((entity, control)) = self.compound_control()
            && let Some(target) = self.base.target()
        {
            let (position, orientation) = self.aim(entity, target);
            control.update_ik(&self, position, orientation);
        }
        self.base.is_running(now)
    }

    fn stop(self: Rc<Self>) {
        if let Some((_, control)) = self.compound_control()
            && self.base.target().is_some()
        {
            control.stop_ik(&self);
        }
    }
}
