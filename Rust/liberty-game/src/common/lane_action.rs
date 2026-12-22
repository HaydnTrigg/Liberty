use crate::common::BaseWatcher;
use crate::common::ControlExclusion;
use crate::common::DockCancelReason;
use crate::common::EquippedObject;
use crate::common::GameMode;
use crate::common::LaneState;
use crate::common::ObjectAction;
use crate::common::ObjectActionBase;
use crate::common::ObjectId;
use crate::common::ObjectResult;
use crate::common::PhysicsSystemControllerState;
use crate::common::PhysicsSystemIController;
use crate::common::ReadOnlySpaceObject;
use crate::common::Ship;
use crate::common::SpaceObject;
use crate::common::SpaceObjectDatabase;
use crate::common::Watcher;
use crate::common::ai::TurnHelper;
use crate::common::object_action_destruct;
use liberty_engine::mathematics::FastMath;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Quaternion;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_physics::world::IPhysicsControllerUser;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct LaneAction {
    pub this: Weak<Self>,
    pub base: ObjectActionBase,
    pub ship: Rc<Watcher<Rc<dyn SpaceObject>>>,
    pub entrance_ring: Option<Rc<dyn ReadOnlySpaceObject>>,
    pub last_passed_ring: Rc<LaneActionRing>,
    pub next_ring: Rc<LaneActionRing>,
    pub state: Cell<LaneState>,
    pub disrupted: Cell<bool>,
    pub forward: bool,
    pub instant: bool,
    pub ship_transform: Cell<Transform>,
    pub lane_position: Cell<Vector>,
    pub start_orientation: Cell<Quaternion>,
    pub elapsed_time: Cell<f32>,
    pub speed_fraction: Cell<f32>,
    pub minimum_speed_fraction: Cell<f32>,
    pub exit_speed_fraction: Cell<f32>,
    pub controller_state: Rc<PhysicsSystemControllerState>,
}

impl LaneAction {
    pub const LANE_SPEED: f32 = 2500.0;
    pub fn new(
        entrance_ring: Rc<dyn ReadOnlySpaceObject>,
        second_ring: &Rc<dyn ReadOnlySpaceObject>,
        ship: Option<&Rc<dyn SpaceObject>>,
        instant: bool,
    ) -> Rc<Self> {
        let ship_watcher: Rc<Watcher<Rc<dyn SpaceObject>>> = Watcher::new(ship);
        let mut forward = true;
        let mut id = ObjectId::none();
        entrance_ring.traverse_rings(&mut id, true);
        if id != second_ring.get_id() {
            forward = false;
        }
        let value = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ObjectActionBase::new(),
            ship: ship_watcher,
            entrance_ring: Some(entrance_ring.clone()),
            last_passed_ring: LaneActionRing::new(),
            next_ring: LaneActionRing::new(),
            state: Cell::new(LaneState::Finished),
            disrupted: Cell::new(false),
            forward,
            instant,
            ship_transform: Cell::new(Transform::identity()),
            lane_position: Cell::new(Vector::default()),
            start_orientation: Cell::new(Quaternion::default()),
            elapsed_time: Cell::new(0.0),
            speed_fraction: Cell::new(0.0),
            minimum_speed_fraction: Cell::new(0.0),
            exit_speed_fraction: Cell::new(0.0),
            controller_state: PhysicsSystemControllerState::new(),
        });
        value.get_ring(entrance_ring, &value.last_passed_ring);
        value.get_ring(second_ring.clone(), &value.next_ring);
        value.start();
        value
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn required_ship(&self) -> Rc<dyn SpaceObject> {
        self.ship
            .get()
            .expect("The ship in the trade lane is gone.")
    }
    pub fn start(&self) {
        if self.instant {
            self.state.set(LaneState::Cruising);
            let mut id = ObjectId::none();
            self.next_ring
                .required_ring_object()
                .traverse_rings(&mut id, self.forward);
            if id == ObjectId::none() {
                self.state.set(LaneState::Arriving);
            }
            self.minimum_speed_fraction.set(80.0 / Self::LANE_SPEED);
            self.speed_fraction.set(1.0);
            self.elapsed_time.set(3.0);
        } else {
            self.state.set(LaneState::Accelerating);
            let squared = self.required_ship().get_velocity().magnitude_squared();
            let fraction = squared * FastMath::inverse_square_root(squared) / Self::LANE_SPEED;
            self.minimum_speed_fraction.set(fraction);
            self.speed_fraction.set(fraction);
        }
        let ship_object = self.required_ship().required_common_object();
        ship_object.enable_collisions(false);
        Self::equipped_object_of(&self.required_ship())
            .equipped_object_base()
            .control_exclusion
            .set(ControlExclusion {
                behavior: true,
                scripted: true,
                ..Default::default()
            });
        let controller: Rc<dyn PhysicsSystemIController> = self.rc();
        <dyn PhysicsSystemIController>::register(&controller, &ship_object);
        self.start_orientation.set(Quaternion::from_matrix(
            self.required_ship().get_orientation(),
        ));
        self.lane_position.set(self.required_ship().get_position());
    }
    pub fn advance(
        &self,
        from_ring: &Rc<LaneActionRing>,
        to_ring: &Rc<LaneActionRing>,
        progress: &mut f32,
        placement: &mut Transform,
    ) {
        let from_hardpoint = from_ring.hardpoint.get();
        let start = from_hardpoint.translation;
        let end = to_ring.hardpoint.get().translation;
        let ship_position = self.required_ship().get_position();
        let length = (end - start).magnitude();
        if length as f64 > 0.00001 {
            let mut direction = end - start;
            direction.normalize();
            let along =
                Vector::dot(ship_position - start, direction) / Vector::dot(direction, direction);
            *progress = along / length;
            placement.translation = direction * along + start;
        } else {
            *progress = 0.0;
            placement.translation = start;
        }
        placement.orientation = from_hardpoint.orientation;
    }
    pub fn get_ring(&self, ring: Rc<dyn ReadOnlySpaceObject>, lane_ring: &Rc<LaneActionRing>) {
        *lane_ring.ring_object.borrow_mut() = Some(ring.clone());
        let mut hardpoint_position = Vector::default();
        let mut orientation = Matrix3::default();
        ring.get_hardpoint_orientation(
            Some("HpRightLane"),
            &mut hardpoint_position,
            &mut orientation,
        );
        let mut hardpoint = lane_ring.hardpoint.get();
        hardpoint.translation = hardpoint_position;
        if self.forward {
            hardpoint.orientation = orientation;
        } else {
            let mut left = Matrix3::default();
            ring.get_hardpoint_orientation(Some("HpLeftLane"), &mut hardpoint_position, &mut left);
            hardpoint.translation = hardpoint_position;
            let mut turn = Matrix3::default();
            turn.set_y_rotation(MathConstants::PI);
            hardpoint.orientation = turn * orientation;
        }
        lane_ring.hardpoint.set(hardpoint);
    }
    pub fn request_exit(&self) {
        self.disrupted.set(true);
        self.state.set(LaneState::Leaving);
    }
    pub fn get_entrance_ring(&self) -> ObjectId {
        self.entrance_ring
            .as_ref()
            .map_or(ObjectId::none(), |ring| ring.get_id())
    }
    pub fn get_exit_ring(&self) -> ObjectId {
        self.last_passed_ring
            .ring_object
            .borrow()
            .as_ref()
            .map_or(ObjectId::none(), |ring| ring.get_id())
    }
    pub fn finish(&self, stopped: bool) {
        if self.state.get() == LaneState::Finished {
            return;
        }
        self.state.set(LaneState::Finished);
        let controller: Rc<dyn PhysicsSystemIController> = self.rc();
        <dyn PhysicsSystemIController>::un_register(&controller);
        if self.ship.get().is_some() {
            let equipped = Self::equipped_object_of(&self.required_ship());
            equipped
                .equipped_object_base()
                .control_exclusion
                .set(ControlExclusion::none());
            equipped.enable_collisions(true);
            if !stopped {
                self.required_ship().stop_tradelane();
            }
            self.required_ship().set_throttle(1.0);
        }
    }
    pub fn get_lane_start(
        this_value: Option<&Rc<dyn ReadOnlySpaceObject>>,
        ring: Option<&Rc<dyn ReadOnlySpaceObject>>,
        start: &mut Option<Rc<dyn ReadOnlySpaceObject>>,
        position: &mut Vector,
        direction: &mut Vector,
        object_database: &Rc<dyn SpaceObjectDatabase>,
    ) -> ObjectResult {
        let (Some(this_value), Some(ring)) = (this_value, ring) else {
            return ObjectResult::Invalid;
        };
        let mut forward = false;
        let result = match start.as_ref() {
            Some(start) => start.get_lane_direction(ring.get_transform(), &mut forward),
            None => ring.get_lane_direction(this_value.get_transform(), &mut forward),
        };
        if result != ObjectResult::Ok {
            return ObjectResult::Invalid;
        }
        let mut id = ObjectId::none();
        ring.traverse_rings(&mut id, forward);
        *start = object_database
            .find_object(id)
            .map(|found| -> Rc<dyn ReadOnlySpaceObject> { found });
        if start.is_none() {
            forward = !forward;
            ring.traverse_rings(&mut id, forward);
            *start = object_database
                .find_object(id)
                .map(|found| -> Rc<dyn ReadOnlySpaceObject> { found });
            if start.is_none() {
                return ObjectResult::Invalid;
            }
        }
        let mut hardpoint_position = Vector::default();
        let mut hardpoint_orientation = Matrix3::default();
        if ring.get_hardpoint_orientation(
            Some(if forward { "HpRightLane" } else { "HpLeftLane" }),
            &mut hardpoint_position,
            &mut hardpoint_orientation,
        ) != ObjectResult::Ok
        {
            return ObjectResult::Failed;
        }
        *position = hardpoint_position;
        *direction = TurnHelper::normalized(
            start
                .as_ref()
                .expect("The lane start is set.")
                .get_position()
                - ring.get_position(),
        );
        ObjectResult::Ok
    }
    pub fn equipped_object_of(ship: &Rc<dyn SpaceObject>) -> Rc<dyn EquippedObject> {
        ship.required_common_object()
            .as_equipped_object()
            .expect("The ship is not an equipped object.")
    }
}

impl ObjectAction for LaneAction {
    fn object_action_base(&self) -> &ObjectActionBase {
        &self.base
    }
    fn object_action_rc(&self) -> Rc<dyn ObjectAction> {
        self.rc()
    }
    fn update(&self, _delta: f32) -> bool {
        self.state.get() != LaneState::Finished
    }
    fn get_id(&self) -> Option<String> {
        Some("LaneAction".to_string())
    }
    fn destruct(&self) {
        BaseWatcher::delete(&*self.ship);
        object_action_destruct(self);
        self.controller_state.delete();
    }
}

impl PhysicsSystemIController for LaneAction {
    fn controller_state(&self) -> Rc<PhysicsSystemControllerState> {
        self.controller_state.clone()
    }
}

impl IPhysicsControllerUser for LaneAction {
    fn simulate(&self, delta_time: f32) {
        if self.ship.get().is_none() || self.state.get() == LaneState::Left {
            self.finish(false);
            return;
        }
        let ship_transform = self.required_ship().get_transform();
        self.elapsed_time.set(self.elapsed_time.get() + delta_time);
        let mut progress: f32 = 0.0;
        let next_ring = self.next_ring.clone();
        if self.state.get() == LaneState::Leaving {
            self.ship_transform
                .set(self.required_ship().get_transform());
            if self.exit_speed_fraction.get() == 0.0 {
                self.exit_speed_fraction.set(self.speed_fraction.get());
            }
            if self.disrupted.get() {
                let mut turn = Matrix3::identity();
                turn.y_rotate_right((delta_time as f64 * -0.56) as f32);
                let mut transform = self.ship_transform.get();
                transform.orientation = turn * transform.orientation;
                self.ship_transform.set(transform);
            }
            let rate = (self.exit_speed_fraction.get() as f64
                - self.minimum_speed_fraction.get() as f64 * 0.4) as f32;
            self.speed_fraction
                .set(self.speed_fraction.get() - rate * delta_time);
            if self.speed_fraction.get() <= self.minimum_speed_fraction.get() {
                self.speed_fraction.set(self.minimum_speed_fraction.get());
                self.state.set(LaneState::Left);
                self.finish(false);
                return;
            }
        } else {
            let mut transform = self.ship_transform.get();
            self.advance(
                &self.last_passed_ring,
                &next_ring,
                &mut progress,
                &mut transform,
            );
            self.ship_transform.set(transform);
        }
        let ring = next_ring.ring_object.borrow().clone();
        if let Some(ring) = ring {
            let mut hit_points = 1.0;
            ring.get_status(&mut hit_points);
            if hit_points != 1.0 && progress >= 0.5 {
                if self.required_ship().is_player() {
                    self.required_ship()
                        .request_dock_cancel(DockCancelReason::LaneDisrupted);
                }
                self.disrupted.set(true);
                self.state.set(LaneState::Leaving);
                return;
            }
        }
        let state = self.state.get();
        if state == LaneState::Accelerating
            || state == LaneState::Cruising
            || state == LaneState::Arriving
        {
            if progress >= 1.0 {
                let object_database = self
                    .required_ship()
                    .required_common_object()
                    .as_simple_object()
                    .expect("The ship is not a simple object.")
                    .simple_object_base()
                    .object_database
                    .borrow()
                    .clone();
                if let Some(object_database) = object_database {
                    let mut id = ObjectId::none();
                    next_ring
                        .required_ring_object()
                        .traverse_rings(&mut id, self.forward);
                    self.last_passed_ring.copy_from(&next_ring);
                    if id != ObjectId::none() {
                        self.get_ring(object_database.require_object(id), &next_ring);
                        progress = (progress as f64 % 1.0) as f32;
                        if self.state.get() != LaneState::Arriving {
                            let mut after = id;
                            next_ring
                                .required_ring_object()
                                .traverse_rings(&mut after, self.forward);
                            if after == ObjectId::none() {
                                self.state.set(LaneState::Arriving);
                            }
                        }
                    } else {
                        *next_ring.ring_object.borrow_mut() = None;
                        self.state.set(LaneState::Leaving);
                    }
                }
            }
            let mut leader: Option<Rc<dyn SpaceObject>> = None;
            self.required_ship().get_formation_leader(&mut leader);
            let ship = self.ship.get();
            let leader_is_other = leader
                .as_ref()
                .is_some_and(|leader| !ship.as_ref().is_some_and(|ship| Rc::ptr_eq(leader, ship)));
            if leader_is_other {
                let mut offset = Vector::default();
                self.required_ship().get_formation_offset(&mut offset);
                offset.z = 0.0;
                let mut transform = self.ship_transform.get();
                transform.translation += transform.rotate(offset);
                self.ship_transform.set(transform);
            } else if !self.required_ship().is_player() {
                let mut followed: Option<Rc<dyn SpaceObject>> = None;
                self.required_ship().get_follow_leader(&mut followed);
                if followed.is_some() {
                    let mut offset = Vector::default();
                    self.required_ship().get_follow_offset(&mut offset);
                    offset.z = 0.0;
                    let mut transform = self.ship_transform.get();
                    transform.translation += transform.rotate(offset);
                    self.ship_transform.set(transform);
                }
            }
            if !GameMode::is_single_player() && leader_is_other {
                let leader = leader.expect("The leader is set.");
                let mut in_lane = true;
                leader.is_using_tradelane(&mut in_lane);
                if !in_lane {
                    let mut normal = -ship_transform.orientation.get_k();
                    normal.normalize();
                    let distance = Vector::dot(normal, ship_transform.translation)
                        - Vector::dot(normal, leader.get_position());
                    if distance > -500.0 {
                        self.state.set(LaneState::Leaving);
                        return;
                    }
                }
            }
        }
        match self.state.get() {
            LaneState::Accelerating => {
                self.speed_fraction
                    .set(self.speed_fraction.get() + (delta_time as f64 * 0.125) as f32);
                if self.speed_fraction.get() >= 1.0 {
                    self.state.set(LaneState::Cruising);
                    self.speed_fraction.set(1.0);
                }
            }
            LaneState::Cruising => {
                self.speed_fraction.set(1.0);
            }
            LaneState::Arriving => {
                let end_speed = (400.0 / Self::LANE_SPEED as f64) as f32;
                self.speed_fraction.set(1.0 - (1.0 - end_speed) * progress);
            }
            _ => {}
        }
        let lane_speed = Self::LANE_SPEED * self.speed_fraction.get();
        let mut transform = self.ship_transform.get();
        let step = -transform.orientation.get_k() * (lane_speed * delta_time);
        transform.translation += step;
        self.ship_transform.set(transform);
        self.lane_position.set(self.lane_position.get() + step);
        if self.state.get() == LaneState::Accelerating && (self.elapsed_time.get() as f64) < 3.0 {
            let turn_fraction = (self.elapsed_time.get() as f64 * (1.0 / 3.0)) as f32;
            let mut transform = self.ship_transform.get();
            transform.orientation = Matrix3::from_quaternion(Quaternion::slerp(
                self.start_orientation.get(),
                Quaternion::from_matrix(transform.orientation),
                turn_fraction,
            ));
            transform.translation = self.lane_position.get() * (1.0 - turn_fraction)
                + transform.translation * turn_fraction;
            self.ship_transform.set(transform);
        }
        let ship_object = self.required_ship().required_common_object();
        if let Some(ship) = ship_object.downcast::<Ship>() {
            ship.tradelane_speed.set(lane_speed);
        }
        let transform = self.ship_transform.get();
        ship_object.beam_object(transform.translation, transform.orientation, true);
    }
}

#[derive(Default)]
pub struct LaneActionRing {
    pub this: Weak<Self>,
    pub ring_object: RefCell<Option<Rc<dyn ReadOnlySpaceObject>>>,
    pub hardpoint: Cell<Transform>,
}

impl LaneActionRing {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            ring_object: RefCell::new(None),
            hardpoint: Cell::new(Transform::identity()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn required_ring_object(&self) -> Rc<dyn ReadOnlySpaceObject> {
        self.ring_object
            .borrow()
            .clone()
            .expect("The trade lane has no such ring.")
    }
    pub fn copy_from(&self, other: &Rc<LaneActionRing>) {
        let ring_object = other.ring_object.borrow().clone();
        *self.ring_object.borrow_mut() = ring_object;
        self.hardpoint.set(other.hardpoint.get());
    }
}
