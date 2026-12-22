use crate::common::BaseWatcher;
use crate::common::ClientId;
use crate::common::EquipStatus;
use crate::common::EquipType;
use crate::common::ObjectResult;
use crate::common::StrafeDirection;
use crate::common::SubObjectIds;
use crate::common::ThrottleType;
use crate::common::ai::BehaviorManager;
use crate::common::ai::BehaviorType;
use crate::common::ai::PilotState;
use crate::common::ai::TurnHelper;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ThrustManager {
    pub this: Weak<Self>,
    pub pilot: Rc<PilotState>,
    pub max_throttle: Cell<f32>,
    pub axis_throttle: Cell<Vector>,
    pub cruise_on: Cell<bool>,
    pub cruise_allowed: Cell<bool>,
    pub engine_on: Cell<bool>,
    pub auto_level: Cell<bool>,
    pub auto_avoidance: Cell<bool>,
}

impl ThrustManager {
    pub const CRUISE_THROTTLE_LIMIT: f32 = 1.2;
    pub const NUDGE_GAIN: f32 = 1.5;
    pub fn new(pilot: Rc<PilotState>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            pilot,
            max_throttle: Cell::new(Default::default()),
            axis_throttle: Cell::new(Default::default()),
            cruise_on: Cell::new(Default::default()),
            cruise_allowed: Cell::new(Default::default()),
            engine_on: Cell::new(Default::default()),
            auto_level: Cell::new(Default::default()),
            auto_avoidance: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn pilot(&self) -> Rc<PilotState> {
        self.pilot.clone()
    }
    fn manager(&self) -> Rc<BehaviorManager> {
        self.pilot
            .manager
            .as_ref()
            .and_then(Weak::upgrade)
            .expect("The pilot has no behavior manager.")
    }
    pub fn initialize(&self) {
        if self.pilot.ship.watched().is_none() {
            return;
        }
        self.auto_level.set(true);
        self.auto_avoidance
            .set(!self.pilot.required_ship().is_player());
        self.engine_on.set(false);
        self.cruise_on.set(false);
        self.max_throttle.set(5.0);
        self.axis_throttle.set(Vector::new(0.0, 0.0, 0.0));
        self.cruise_allowed.set(true);
    }
    pub fn update(&self) {
        self.cruise_allowed
            .set(self.manager().pathfind_manager.is_clear());
        let mut cruise = false;
        self.pilot.required_ship().is_cruise_active(&mut cruise);
        if cruise && !self.cruise_allowed.get() {
            self.engage_cruise(false);
        }
    }
    pub fn set_throttle(&self, throttle: f32, r#type: ThrottleType) -> bool {
        if self.pilot.ship.watched().is_none() {
            return false;
        }

        let mut r#type = r#type;
        let mut value = if self.max_throttle.get() < throttle {
            self.max_throttle.get()
        } else {
            throttle
        };
        if !self.cruise_allowed.get() && r#type == ThrottleType::Cruise {
            r#type = ThrottleType::Engine;
        }

        let ship = self.pilot.required_ship();
        match r#type {
            ThrottleType::Engine => {
                value = value.clamp(-1.0, 1.0);
                self.set_engine(true);
                let mut cruise = false;
                let mut charging = false;
                ship.is_cruise_active_charging(&mut cruise, &mut charging);
                if cruise || self.cruise_on.get() {
                    ship.toggle_cruise(false, false, ClientId::local());
                    self.cruise_on.set(false);
                }
                self.set_engine(true);
                ship.set_throttle(value);
            }
            ThrottleType::Cruise => {
                let limited = if Self::CRUISE_THROTTLE_LIMIT < value {
                    Self::CRUISE_THROTTLE_LIMIT
                } else {
                    value
                };
                value = if limited < 0.0 { 0.0 } else { limited };
                let mut cruise = false;
                let mut charging = false;
                ship.is_cruise_active_charging(&mut cruise, &mut charging);
                if !cruise || charging {
                    ship.set_throttle(value);
                }
                if value > 0.0 && self.cruise_allowed.get() {
                    self.set_engine(true);
                    let mut active = false;
                    let mut active_charging = false;
                    ship.is_cruise_active_charging(&mut active, &mut active_charging);
                    if !active || !self.cruise_on.get() {
                        ship.toggle_cruise(true, false, ClientId::local());
                        self.cruise_on.set(true);
                    }
                }
                if cruise && !charging {
                    ship.set_throttle(value);
                }
            }
        }
        true
    }
    pub fn set_axis_throttle(&self, throttle: Vector) {
        if self.pilot.ship.watched().is_some() {
            let mut axis_throttle = self.axis_throttle.get();
            let result = self
                .pilot
                .required_ship()
                .get_axis_throttle(&mut axis_throttle);
            self.axis_throttle.set(axis_throttle);
            if result == ObjectResult::Ok && !throttle.equal(axis_throttle, 0.001) {
                self.pilot.required_ship().set_axis_throttle(throttle);
                self.axis_throttle.set(throttle);
            }
        }
    }
    pub fn set_nudge_vector(&self, nudge: Vector) {
        self.set_engine(true);
        let mut clamped_nudge = nudge;
        if clamped_nudge.magnitude_squared() > 1.0 {
            clamped_nudge = TurnHelper::normalized(clamped_nudge);
        }
        let ship_frame_nudge = Matrix3::transpose_multiply(
            TurnHelper::get_orientation(&self.pilot.required_ship()),
            clamped_nudge,
        );
        let mut current = Vector::default();
        if self.pilot.required_ship().get_nudge_vector(&mut current) == ObjectResult::Ok
            && !ship_frame_nudge.equal(current, 0.001)
        {
            self.pilot
                .required_ship()
                .set_nudge_vector(ship_frame_nudge);
        }
    }
    pub fn ramp_nudge_vector(&self, nudge: Vector, scale: f32) {
        let mut ramped = nudge;
        let mut current = Vector::default();
        self.pilot.required_ship().get_nudge_vector(&mut current);
        current = self.pilot.own_ship.get_orientation() * current;
        let nudge_direction = TurnHelper::normalized(ramped);
        let current_direction = TurnHelper::normalized(current);
        if TurnHelper::clamped_dot(current_direction, nudge_direction) < 0.99 {
            current = Vector::new(0.0, 0.0, 0.0);
        }
        let length = ramped.magnitude();
        if length > current.magnitude() {
            ramped = current + ramped * Self::NUDGE_GAIN * scale * length;
        }
        self.set_nudge_vector(ramped);
    }
    pub fn set_strafe_direction(&self, direction: StrafeDirection) {
        self.set_engine(true);
        let mut current = StrafeDirection::default();
        if self
            .pilot
            .required_ship()
            .get_strafe_direction(&mut current)
            == ObjectResult::Ok
            && current != direction
        {
            self.pilot.required_ship().set_strafe_direction(direction);
        }
    }
    pub fn engage_cruise(&self, engage: bool) {
        if !engage || self.cruise_allowed.get() {
            self.set_engine(true);
            let mut active = false;
            let mut charging = false;
            self.pilot
                .required_ship()
                .is_cruise_active_charging(&mut active, &mut charging);
            if active != engage || self.cruise_on.get() != engage {
                self.pilot
                    .required_ship()
                    .toggle_cruise(engage, false, ClientId::local());
                self.cruise_on.set(engage);
            }
        }
    }
    pub fn engage_afterburner(&self, engage: bool) {
        let mut cruise = false;
        let mut charging = false;
        self.pilot
            .required_ship()
            .is_cruise_active_charging(&mut cruise, &mut charging);
        if !cruise || charging {
            if engage {
                self.set_engine(true);
            }
            let mut active = false;
            self.pilot.required_ship().are_thrusters_active(&mut active);
            if active != engage {
                self.pilot
                    .required_ship()
                    .toggle_thrusters(engage, ClientId::local());
            }
        }
    }
    pub fn set_engine(&self, running: bool) {
        if self.pilot.ship.watched().is_none() {
            return;
        }
        if self.pilot.own_ship.is_player() || self.engine_on.get() != running {
            let mut engine = [SubObjectIds::NONE];
            self.pilot
                .required_ship()
                .find_equipment(&mut engine, 1, EquipType::Engine);
            let engine = engine[0];
            if engine != SubObjectIds::NONE {
                let mut status = EquipStatus::default();
                self.pilot
                    .required_ship()
                    .get_equipment_status(&mut status, engine);
                if !status.destroyed && running != status.active {
                    self.pilot
                        .required_ship()
                        .toggle_item(engine, running, ClientId::local());
                }
            }
            self.engine_on.set(running);
        }
    }
    pub fn set_auto_level(&self, auto_level: bool) {
        self.auto_level.set(auto_level);
    }
    pub fn get_level_status(&self) -> bool {
        let manager = self.manager();
        if manager.get_camera_level_status() {
            return true;
        }
        if self.pilot.own_ship.is_player() {
            let behavior = manager.current_behavior.get();
            if behavior == BehaviorType::Formation || behavior == BehaviorType::Dock {
                return true;
            }
        }
        self.auto_level.get()
    }
    pub fn set_auto_avoidance(&self, auto_avoidance: bool) {
        self.auto_avoidance.set(auto_avoidance);
    }
}
