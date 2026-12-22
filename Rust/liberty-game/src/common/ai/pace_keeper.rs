use crate::common::BaseWatcher;
use crate::common::MotionEstimateThrustEquipType;
use crate::common::ObjectId;
use crate::common::SpaceObject;
use crate::common::Watcher;
use crate::common::ai::BehaviorManager;
use crate::common::ai::PaceZone;
use crate::common::ai::PilotState;
use crate::common::ai::TurnHelper;
use crate::server::ShipAiIContentCallbackTetherStatusType;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct PaceKeeper {
    pub this: Weak<Self>,
    pub paced_object: Rc<Watcher<Rc<dyn SpaceObject>>>,
    pub near_distance: Cell<f32>,
    pub far_distance: Cell<f32>,
    pub speed_ratio: Cell<f32>,
    pub zone: Cell<PaceZone>,
    pub last_zone: Cell<PaceZone>,
}

impl PaceKeeper {
    pub fn new() -> Rc<Self> {
        let this = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            paced_object: Watcher::new(None),
            near_distance: Cell::new(0.0),
            far_distance: Cell::new(0.0),
            speed_ratio: Cell::new(0.0),
            zone: Cell::new(PaceZone::default()),
            last_zone: Cell::new(PaceZone::default()),
        });
        this.paced_object.set_t(None);
        this
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        self.paced_object.delete();
    }
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn initialize(
        &self,
        state: &Rc<PilotState>,
        pace_object: Option<&Rc<dyn SpaceObject>>,
        near_distance: f32,
        far_distance: f32,
        speed_ratio: f32,
    ) {
        self.near_distance.set(near_distance);
        self.far_distance.set(far_distance);
        self.paced_object.set_t(pace_object);
        self.zone.set(PaceZone::default());
        self.last_zone.set(PaceZone::default());
        if let Some(escort) = self.paced_object.get() {
            if speed_ratio > 0.0 {
                self.speed_ratio.set(speed_ratio);
            } else {
                self.speed_ratio.set(
                    TurnHelper::get_speed(
                        state.ship.get().as_ref(),
                        1.0,
                        MotionEstimateThrustEquipType::Cruise,
                    ) / TurnHelper::get_speed(
                        Some(&escort),
                        1.0,
                        MotionEstimateThrustEquipType::Normal,
                    ),
                );
            }
            if self.speed_ratio.get() < 1.0 {
                self.speed_ratio.set(1.0);
            }
        }
    }
    pub fn get_object_id(&self) -> ObjectId {
        match self.paced_object.get() {
            Some(escort) => escort.get_id(),
            None => ObjectId::none(),
        }
    }
    pub fn get_far_distance(&self, cruise: bool) -> f32 {
        if cruise {
            self.far_distance.get() * self.speed_ratio.get()
        } else {
            self.far_distance.get()
        }
    }
    pub fn get_near_distance(&self, cruise: bool) -> f32 {
        if cruise {
            self.near_distance.get() * self.speed_ratio.get()
        } else {
            self.near_distance.get()
        }
    }
    pub fn update(&self, state: &Rc<PilotState>, position: Vector) {
        let Some(escort) = self.paced_object.get() else {
            return;
        };

        self.last_zone.set(self.zone.get());
        let to_escort = escort.get_position() - position;
        let clearance = TurnHelper::get_clearance(&state.own_ship, position);
        let distance = TurnHelper::get_distance(&state.own_ship, &escort);
        let mut cruise = false;
        escort.is_cruise_active(&mut cruise);
        let near = self.get_near_distance(cruise);
        let far = self.get_far_distance(cruise);
        let zone = PaceZone::new(
            clearance > to_escort.magnitude(),
            distance <= near - 50.0,
            distance <= far - 50.0,
        );
        let at_edge = !zone.near && distance <= near + 50.0 || !zone.far && distance <= far + 50.0;
        self.zone.set(if at_edge {
            zone.union(self.last_zone.get())
        } else {
            zone
        });
    }
    pub fn get_speed(
        &self,
        ship: Option<&Rc<dyn SpaceObject>>,
        state: &Rc<PilotState>,
        thrust_type: MotionEstimateThrustEquipType,
        throttle: f32,
    ) -> f32 {
        let mut speed = 0.0f32;
        if let Some(escort) = self.paced_object.get() {
            let own_throttle = if thrust_type == MotionEstimateThrustEquipType::Normal {
                throttle
            } else {
                1.0
            };
            let own_speed = TurnHelper::get_speed(ship, own_throttle, thrust_type);
            let zone = self.zone.get();
            if !zone.within_clearance && !zone.near {
                if zone.far {
                    let closeness = 1.0
                        - (TurnHelper::get_distance(&state.own_ship, &escort)
                            - self.near_distance.get())
                            / (self.far_distance.get() - self.near_distance.get());
                    speed = TurnHelper::get_speed(Some(&escort), 1.0, thrust_type)
                        * closeness
                        * closeness;
                    if speed < 10.0 {
                        speed = 0.0;
                    }
                }
            } else {
                speed = TurnHelper::get_speed(Some(&escort), 1.0, thrust_type);
            }
            if speed > own_speed {
                speed = own_speed;
            }
        }
        speed
    }
    pub fn report_pace_events(
        &self,
        state: &Rc<PilotState>,
        manager: &Rc<BehaviorManager>,
        position: Vector,
    ) {
        let Some(escort) = self.paced_object.get() else {
            return;
        };

        let last_zone = self.last_zone.get();
        let zone = self.zone.get();
        if last_zone.far && !last_zone.near && zone.near {
            manager.pace_event(
                state.own_ship.get_ship().get_id(),
                escort.get_id(),
                ShipAiIContentCallbackTetherStatusType::EnterNear,
                position,
            );
        } else if !last_zone.far && zone.far {
            manager.pace_event(
                state.own_ship.get_ship().get_id(),
                escort.get_id(),
                ShipAiIContentCallbackTetherStatusType::EnterFar,
                position,
            );
        } else if last_zone.far && !zone.far {
            manager.pace_event(
                state.own_ship.get_ship().get_id(),
                escort.get_id(),
                ShipAiIContentCallbackTetherStatusType::ExitFar,
                position,
            );
        }
    }
}
