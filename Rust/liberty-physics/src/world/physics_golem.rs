use std::rc::{Rc, Weak};

use liberty_engine::mathematics::{Quaternion, Vector};

use crate::controllers::{
    GolemController, GolemControllerOverrides, GolemProblem, SimulationEvent,
};
use crate::simulation::Core;
use crate::utility::{FloatPoint, FloatQuaternion, OptWeakLink, ResultCode};
use crate::world::{IPhysicsGolemUser, PhysicsBody, PhysicsGolemParameters};

pub struct PhysicsGolem {
    this: Weak<PhysicsGolem>,
    controller: Rc<GolemController>,
    overrides: Rc<PhysicsGolemController>,
}

impl PhysicsGolem {
    pub fn new(
        body: &PhysicsBody,
        parameters: &PhysicsGolemParameters,
        user: Option<&Rc<dyn IPhysicsGolemUser>>,
    ) -> Rc<PhysicsGolem> {
        let overrides = PhysicsGolemController::new(parameters, user);
        let controller =
            GolemController::new(&body.real_object, parameters, Some(overrides.clone()));
        Rc::new_cyclic(|this| PhysicsGolem {
            this: this.clone(),
            controller,
            overrides,
        })
    }

    pub fn rc(&self) -> Rc<PhysicsGolem> {
        self.this.upgrade().unwrap()
    }

    pub fn dispose(&self) {
        self.controller.delete();
    }

    pub fn set_target(&self, position: &Vector, velocity: &Vector, orientation: &Quaternion) {
        self.overrides
            .set_target(&self.controller, position, velocity, orientation);
    }

    pub fn wake(&self) {
        self.overrides.wake(&self.controller);
    }
}

pub struct PhysicsGolemController {
    this: Weak<PhysicsGolemController>,
    user: OptWeakLink<dyn IPhysicsGolemUser>,
    remote: bool,
}

impl PhysicsGolemController {
    pub fn new(
        parameters: &PhysicsGolemParameters,
        user: Option<&Rc<dyn IPhysicsGolemUser>>,
    ) -> Rc<PhysicsGolemController> {
        Rc::new_cyclic(|this| PhysicsGolemController {
            this: this.clone(),
            user: OptWeakLink::new(user.cloned()),
            remote: parameters.remote,
        })
    }

    pub fn rc(&self) -> Rc<PhysicsGolemController> {
        self.this.upgrade().unwrap()
    }

    pub fn set_target(
        &self,
        controller: &GolemController,
        position: &Vector,
        velocity: &Vector,
        orientation: &Quaternion,
    ) {
        let current_time = controller
            .controlled_core
            .environment
            .get()
            .current_time
            .get();
        let physics_position = FloatPoint::from(position);
        let physics_orientation = FloatQuaternion::from(orientation);
        let physics_velocity = FloatPoint::from(velocity);
        controller.set_prime_position(&physics_position, &physics_velocity, &current_time);
        controller.set_prime_orientation(&physics_orientation);
    }

    pub fn wake(&self, controller: &GolemController) {
        controller
            .controlled_core
            .ensure_core_in_simulation_delayed();
    }
}

impl GolemControllerOverrides for PhysicsGolemController {
    fn do_simulation_controller(
        &self,
        controller: &GolemController,
        simulation_event: &SimulationEvent,
        _cores: &[Rc<Core>],
    ) -> bool {
        if !self.remote {
            return false;
        }

        controller
            .controlled_core
            .ensure_core_in_simulation_delayed();
        debug_assert!(self.user.is_some());
        let (position, velocity, orientation) = self
            .user
            .get()
            .unwrap()
            .predict(simulation_event.delta_time);

        let mut target_position_world_space = controller.target_position_world_space.get();
        target_position_world_space.set(&FloatPoint::from(position));
        controller
            .target_position_world_space
            .set(target_position_world_space);
        let physics_velocity = FloatPoint::from(velocity);
        controller.velocity_world_space.set(physics_velocity);
        controller
            .target_rotation_world_from_core
            .set(FloatQuaternion::from(orientation));

        controller.beam_object_to_target_position();
        true
    }

    fn resolve_for_problem(
        &self,
        controller: &GolemController,
        problem: GolemProblem,
    ) -> ResultCode {
        if !self.remote {
            controller.beam_object_to_target_position();
            return ResultCode::Fault;
        }

        controller
            .controlled_core
            .ensure_core_in_simulation_delayed();
        if problem == GolemProblem::FarDistance || problem == GolemProblem::BigAngle {
            controller.beam_object_to_target_position();
        }
        ResultCode::Fault
    }
}
