use crate::common::BaseWatcher;
use crate::common::GameObject;
use crate::common::ObjectAction;
use crate::common::ObjectActionBase;
use crate::common::PhysicsSystemControllerState;
use crate::common::PhysicsSystemIController;
use crate::common::Ship;
use crate::common::SimpleObject;
use crate::common::SpaceObject;
use crate::common::Watcher;
use crate::common::object_action_destruct;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_physics::world::IPhysicsControllerUser;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct JumpIn {
    pub this: Weak<Self>,
    pub base: ObjectActionBase,
    pub ship: Rc<Watcher<Rc<dyn SpaceObject>>>,
    pub elapsed_time: Cell<f32>,
    pub duration: f32,
    pub start_distance: f32,
    pub destination: Transform,
    pub done: Cell<bool>,
    pub controller_state: Rc<PhysicsSystemControllerState>,
}

impl JumpIn {
    const ARRIVAL_SPEED: f32 = 2000.0;
    pub fn new(
        object: Option<&Rc<dyn SpaceObject>>,
        position: Vector,
        orientation: Matrix3,
        jump_duration: f32,
    ) -> Rc<Self> {
        let ship_watcher: Rc<Watcher<Rc<dyn SpaceObject>>> = Watcher::new(object);
        let mut destination = Transform::identity();
        destination.translation = position;
        destination.orientation = orientation;
        let value = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ObjectActionBase::new(),
            ship: ship_watcher,
            elapsed_time: Cell::new(0.0),
            duration: jump_duration,
            start_distance: jump_duration * Self::ARRIVAL_SPEED,
            destination,
            done: Cell::new(false),
            controller_state: PhysicsSystemControllerState::new(),
        });
        let ship = value.jumping();
        ship.enable_collisions(false);
        ship.set_throttle(0.0);
        ship.beam_object(position, orientation, false);
        let controller: Rc<dyn PhysicsSystemIController> = value.clone();
        let ship_object: Rc<dyn GameObject> = ship;
        <dyn PhysicsSystemIController>::register(&controller, &ship_object);
        value
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn required_ship(&self) -> Rc<dyn SpaceObject> {
        self.ship.get().expect("The jumping ship is gone.")
    }
    fn jumping(&self) -> Rc<Ship> {
        self.required_ship()
            .required_common_object()
            .downcast::<Ship>()
            .expect("The jumping object is not a ship.")
    }
}

impl ObjectAction for JumpIn {
    fn object_action_base(&self) -> &ObjectActionBase {
        &self.base
    }
    fn object_action_rc(&self) -> Rc<dyn ObjectAction> {
        self.rc()
    }
    fn update(&self, _delta: f32) -> bool {
        if !self.done.get() {
            PhysicsSystemIController::wakeup(self);
        }
        !self.done.get()
    }
    fn get_id(&self) -> Option<String> {
        Some("JumpIn".to_string())
    }
    fn destruct(&self) {
        if let Some(jumper) = self.ship.get()
            && let Some(object) = Ship::object_of(&jumper)
        {
            object.enable_collisions(true);
        }
        let controller: Rc<dyn PhysicsSystemIController> = self.rc();
        <dyn PhysicsSystemIController>::un_register(&controller);
        BaseWatcher::delete(&*self.ship);
        self.controller_state.delete();
        object_action_destruct(self);
    }
}

impl PhysicsSystemIController for JumpIn {
    fn controller_state(&self) -> Rc<PhysicsSystemControllerState> {
        self.controller_state.clone()
    }
}

impl IPhysicsControllerUser for JumpIn {
    fn simulate(&self, delta_time: f32) {
        let delta = delta_time;
        if self.ship.get().is_none() {
            self.done.set(true);
            return;
        }
        let ship = self.jumping();
        self.elapsed_time.set(self.elapsed_time.get() + delta);
        if self.elapsed_time.get() >= self.duration {
            self.done.set(true);
            ship.beam_object(
                self.destination.translation,
                self.destination.orientation,
                false,
            );
            ship.set_throttle(0.0);
            let database = ship.simple_object_base().object_database.borrow().clone();
            if let Some(database) = database
                && let Some(system) = database.get_system()
            {
                self.required_ship()
                    .report_jump_in_complete(system.get_id());
            }
        } else {
            let mut left = (self.duration - self.elapsed_time.get()) / self.duration;
            left *= left;
            left = left.clamp(0.0, 1.0);
            left *= self.start_distance;
            ship.beam_object(
                self.destination.orientation.get_k() * left + self.destination.translation,
                self.destination.orientation,
                false,
            );
        }
    }
}
