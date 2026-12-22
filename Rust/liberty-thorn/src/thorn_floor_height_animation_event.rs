use std::cell::{Cell, RefCell};
use std::rc::Rc;

use liberty_engine::mathematics::Transform;

use crate::thorn_event::{get_step, interpolate_f32};
use crate::{
    ThornCompoundEntity, ThornEntity, ThornEntityRef, ThornEntityType, ThornEvent, ThornEventBase,
    ThornEventType, ThornTargetType,
};

pub struct ThornFloorHeightAnimationEvent {
    base: ThornEventBase,
    pub floor_height: Cell<f32>,
    pub target_part: RefCell<Option<String>>,
    pub target_type: Cell<ThornTargetType>,
    start_height: Cell<f32>,
    last_percent: Cell<f32>,
}

impl ThornFloorHeightAnimationEvent {
    pub fn new(
        entity: ThornEntityRef,
        target: Option<ThornEntityRef>,
    ) -> ThornFloorHeightAnimationEvent {
        ThornFloorHeightAnimationEvent {
            base: ThornEventBase::new(ThornEventType::StartFloorHeightAnimation, entity, target),
            floor_height: Cell::new(0.0),
            target_part: RefCell::new(None),
            target_type: Cell::new(ThornTargetType::default()),
            start_height: Cell::new(0.0),
            last_percent: Cell::new(0.0),
        }
    }
}

impl ThornEvent for ThornFloorHeightAnimationEvent {
    fn base(&self) -> &ThornEventBase {
        &self.base
    }

    fn start(self: Rc<Self>, _now: u32) -> bool {
        if let Some(entity) = self.base.entity().downcast_ref::<ThornCompoundEntity>()
            && entity.base().entity_type.get() == ThornEntityType::Deformable
        {
            if let Some(control) = entity.base().control() {
                self.start_height.set(control.get_floor_height());
            } else {
                entity.current_floor_height.set(entity.floor_height.get());
                self.start_height.set(entity.current_floor_height.get());
            }
        }

        if let Some(target) = self.base.target() {
            self.floor_height.set(target.base().get_position().y);
        }

        self.last_percent.set(0.0);
        self.base.set_end_time();
        true
    }

    fn update(self: Rc<Self>, now: u32) -> bool {
        let percent = self.base.get_percent(now, true);
        let step = get_step(percent, &self.last_percent);

        if let Some(entity) = self.base.entity().downcast_ref::<ThornCompoundEntity>() {
            if let Some(control) = entity.base().control() {
                self.start_height.set(control.get_floor_height());
            } else {
                self.start_height.set(entity.current_floor_height.get());
            }

            if let Some(target) = self.base.target() {
                self.floor_height.set(target.base().get_position().y);

                let mut part = Transform::identity();
                let target_part = self.target_part.borrow().clone();
                if self.base.get_part_transform(
                    target,
                    self.target_type.get(),
                    target_part.as_deref(),
                    &mut part,
                ) {
                    self.floor_height.set(part.translation.y);
                }
            }

            if let Some(control) = entity.base().control() {
                let height =
                    interpolate_f32(self.start_height.get(), self.floor_height.get(), step);
                control.set_floor_height(height);
                entity.current_floor_height.set(height);
            }
        }
        self.base.is_running(now)
    }
}
