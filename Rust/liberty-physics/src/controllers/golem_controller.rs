use std::cell::{Cell, RefCell};
use std::rc::{Rc, Weak};

use crate::controllers::{
    ControllerPriority, GolemProblem, IController, IIndependentController, SimulationEvent,
    independent_controller_empty_list,
};
use crate::simulation::{Core, RealObject};
use crate::utility::{FloatPoint, FloatQuaternion, OptLink, PhysicsTime, ResultCode};
use crate::world::PhysicsGolemParameters;

pub trait GolemControllerOverrides {
    fn do_simulation_controller(
        &self,
        controller: &GolemController,
        simulation_event: &SimulationEvent,
        cores: &[Rc<Core>],
    ) -> bool;

    fn resolve_for_problem(
        &self,
        controller: &GolemController,
        problem: GolemProblem,
    ) -> ResultCode;
}

pub struct GolemController {
    this: Weak<GolemController>,
    pub target_position_world_space: Cell<FloatPoint>,
    pub target_rotation_world_from_core: Cell<FloatQuaternion>,
    pub max_translation_force: Cell<FloatPoint>,
    pub max_torque: Cell<FloatPoint>,
    pub force_factor: Cell<f32>,
    pub damp_factor: Cell<f32>,
    pub torque_factor: Cell<f32>,
    pub controlled_object: Rc<RealObject>,
    pub controlled_core: Rc<Core>,
    pub time_of_prime_position: Cell<PhysicsTime>,
    pub prime_orientation: Cell<FloatQuaternion>,
    pub prime_position_world_space: Cell<FloatPoint>,
    pub velocity_world_space: Cell<FloatPoint>,
    pub max_delta_position: Cell<f32>,
    pub max_delta_orientation: Cell<f32>,
    pub overrides: OptLink<dyn GolemControllerOverrides>,
}

impl GolemController {
    pub fn new(
        real_object: &Rc<RealObject>,
        parameters: &PhysicsGolemParameters,
        overrides: Option<Rc<dyn GolemControllerOverrides>>,
    ) -> Rc<GolemController> {
        let mut target_position_world_space = FloatPoint::default();
        target_position_world_space.set_to_zero();
        let mut target_rotation_world_from_core = FloatQuaternion::default();
        target_rotation_world_from_core.set_identity();

        let mut max_translation_force = FloatPoint::default();
        max_translation_force.set(&FloatPoint::from(parameters.max_force));
        let mut max_torque = FloatPoint::default();
        max_torque.set_xyz(
            parameters.max_torque,
            parameters.max_torque,
            parameters.max_torque,
        );

        let controlled_core = real_object.physical_core.get();
        let controller = Rc::new_cyclic(|this| GolemController {
            this: this.clone(),
            target_position_world_space: Cell::new(target_position_world_space),
            target_rotation_world_from_core: Cell::new(target_rotation_world_from_core),
            max_translation_force: Cell::new(max_translation_force),
            max_torque: Cell::new(max_torque),
            force_factor: Cell::new(parameters.force_factor),
            damp_factor: Cell::new(parameters.damp_factor),
            torque_factor: Cell::new(parameters.torque_factor),
            controlled_object: real_object.clone(),
            controlled_core: controlled_core.clone(),
            time_of_prime_position: Cell::new(PhysicsTime::default()),
            prime_orientation: Cell::new(FloatQuaternion::default()),
            prime_position_world_space: Cell::new(FloatPoint::default()),
            velocity_world_space: Cell::new(FloatPoint::default()),
            max_delta_position: Cell::new(0.0),
            max_delta_orientation: Cell::new(0.0),
            overrides: OptLink::new(overrides),
        });
        let as_controller: Rc<dyn IController> = controller.clone();
        controlled_core.add_core_controller(&as_controller);

        controller
            .max_delta_position
            .set(parameters.max_delta_position);
        controller
            .max_delta_orientation
            .set(parameters.max_delta_orientation);

        let mut prime_position_world_space = controller.prime_position_world_space.get();
        prime_position_world_space.set_to_zero();
        controller
            .prime_position_world_space
            .set(prime_position_world_space);
        let mut velocity_world_space = controller.velocity_world_space.get();
        velocity_world_space.set_to_zero();
        controller.velocity_world_space.set(velocity_world_space);
        let mut prime_orientation = controller.prime_orientation.get();
        prime_orientation.set_identity();
        controller.prime_orientation.set(prime_orientation);
        controller
    }

    pub fn rc(&self) -> Rc<GolemController> {
        self.this.upgrade().unwrap()
    }

    pub fn resolve_for_problem(&self, problem: GolemProblem) -> ResultCode {
        self.overrides
            .require("The golem controller has no overrides.")
            .resolve_for_problem(self, problem)
    }

    pub fn beam_object_to_target_position(&self) {
        self.controlled_object.beam_object_to_new_position(
            &self.target_rotation_world_from_core.get(),
            &self.target_position_world_space.get(),
            true,
        );
    }

    pub fn base_do_simulation_controller(
        &self,
        simulation_event: &SimulationEvent,
        _cores: &[Rc<Core>],
    ) {
        let current_time = simulation_event.environment.current_time.get();

        let time_since_prime_position = current_time - self.time_of_prime_position.get();
        let mut target_position_world_space = self.target_position_world_space.get();
        target_position_world_space.add_multiple(
            &self.prime_position_world_space.get(),
            &self.velocity_world_space.get(),
            time_since_prime_position,
        );
        self.target_position_world_space
            .set(target_position_world_space);

        self.target_rotation_world_from_core
            .set(self.prime_orientation.get());

        let controlled_core = &self.controlled_core;
        let world_from_core = controlled_core.world_from_core_last_psi.get();
        let current_position_world_space = world_from_core.translation;

        let mut delta_position =
            self.target_position_world_space.get() - current_position_world_space;

        if !self
            .controlled_object
            .flags
            .get()
            .shift_core_from_object_is_zero
        {
            let mut core_to_object_shift_world_space = FloatPoint::default();
            world_from_core.transform_vector(
                &self.controlled_object.shift_core_from_object.get(),
                &mut core_to_object_shift_world_space,
            );
            delta_position.subtract_in_place(&core_to_object_shift_world_space);
        }

        let squared_distance = delta_position.squared_length();

        if squared_distance > self.max_delta_position.get() * self.max_delta_position.get() {
            self.resolve_for_problem(GolemProblem::FarDistance);
            return;
        }

        delta_position.multiply(self.force_factor.get());
        delta_position.add_multiple_in_place(
            &self.velocity_world_space.get(),
            simulation_event.delta_time * self.damp_factor.get(),
        );
        delta_position.add_multiple_in_place(
            &controlled_core.speed.get(),
            -simulation_event.delta_time * self.damp_factor.get(),
        );

        let inverse_delta_time = simulation_event.inverse_delta_time;
        let squared_inverse_delta_time =
            simulation_event.inverse_delta_time * simulation_event.inverse_delta_time;
        let max_translation_force = self.max_translation_force.get();
        for axis in (0..=2usize).rev() {
            let axis_force = delta_position.coordinates[axis]
                * controlled_core.mass()
                * squared_inverse_delta_time;
            if axis_force.abs() < max_translation_force.coordinates[axis] {
                continue;
            }

            if delta_position.coordinates[axis] < 0.0 {
                delta_position.coordinates[axis] = -max_translation_force.coordinates[axis]
                    * controlled_core.inverse_mass()
                    * simulation_event.delta_time
                    * simulation_event.delta_time;
            } else {
                delta_position.coordinates[axis] = max_translation_force.coordinates[axis]
                    * controlled_core.inverse_mass()
                    * simulation_event.delta_time
                    * simulation_event.delta_time;
            }
        }
        let mut speed = controlled_core.speed.get();
        speed.add_multiple_in_place(&delta_position, inverse_delta_time);
        controlled_core.speed.set(speed);

        let mut target_rotation_core_from_world = FloatQuaternion::default();
        target_rotation_core_from_world
            .set_unit_inverse(&self.target_rotation_world_from_core.get());
        let mut delta_rotation_core_from_core = FloatQuaternion::default();
        delta_rotation_core_from_core.set_product(
            &target_rotation_core_from_world,
            &controlled_core.rotation_world_from_core_next_psi.get(),
        );

        let mut delta_angles_core_space = FloatPoint::default();
        delta_rotation_core_from_core.get_angles(&mut delta_angles_core_space);

        if delta_angles_core_space.squared_length()
            > self.max_delta_orientation.get() * self.max_delta_orientation.get()
        {
            self.resolve_for_problem(GolemProblem::BigAngle);
            return;
        }

        if self
            .target_rotation_world_from_core
            .get()
            .dot_product(&controlled_core.rotation_world_from_core_next_psi.get())
            < 0.0
        {
            delta_angles_core_space.multiply(self.torque_factor.get() * inverse_delta_time);
        } else {
            delta_angles_core_space.multiply(-self.torque_factor.get() * inverse_delta_time);
        }

        let mut rotation_speed_change_core_space = delta_angles_core_space
            + controlled_core.rotation_speed.get() * -self.damp_factor.get();

        let max_torque = self.max_torque.get();
        for axis in (0..=2usize).rev() {
            let rotation_force = rotation_speed_change_core_space.coordinates[axis]
                * inverse_delta_time
                * controlled_core.rotation_inertia.get().coordinates[axis];
            if rotation_force.abs() < max_torque.coordinates[axis] {
                continue;
            }

            if rotation_force < 0.0 {
                rotation_speed_change_core_space.coordinates[axis] = -max_torque.coordinates[axis]
                    * controlled_core.inverse_rotation_inertia.get().coordinates[axis]
                    * simulation_event.delta_time;
            } else {
                rotation_speed_change_core_space.coordinates[axis] = max_torque.coordinates[axis]
                    * controlled_core.inverse_rotation_inertia.get().coordinates[axis]
                    * simulation_event.delta_time;
            }
        }
        let mut rotation_speed = controlled_core.rotation_speed.get();
        rotation_speed.add_in_place(&rotation_speed_change_core_space);
        controlled_core.rotation_speed.set(rotation_speed);
    }

    pub fn set_prime_position(
        &self,
        position: &FloatPoint,
        velocity: &FloatPoint,
        time: &PhysicsTime,
    ) {
        self.time_of_prime_position.set(*time);
        let mut prime_position_world_space = self.prime_position_world_space.get();
        prime_position_world_space.set(position);
        self.prime_position_world_space
            .set(prime_position_world_space);
        let mut velocity_world_space = self.velocity_world_space.get();
        velocity_world_space.set(velocity);
        self.velocity_world_space.set(velocity_world_space);
        self.controlled_core.ensure_core_in_simulation_delayed();
    }

    pub fn set_prime_orientation(&self, orientation: &FloatQuaternion) {
        self.prime_orientation.set(*orientation);
        self.controlled_core.ensure_core_in_simulation_delayed();
    }

    pub fn delete(&self) {
        let controller: Rc<dyn IController> = self.rc();
        self.controlled_core.remove_core_controller(&controller);
    }
}

impl IController for GolemController {
    fn core_is_going_to_be_deleted_event(&self, _core: &Rc<Core>) {
        self.delete();
    }

    fn get_associated_controlled_cores(&self) -> Rc<RefCell<Vec<Rc<Core>>>> {
        independent_controller_empty_list()
    }

    fn do_simulation_controller(
        &self,
        simulation_event: &SimulationEvent,
        core_list: &Rc<RefCell<Vec<Rc<Core>>>>,
    ) {
        let cores = core_list.borrow().clone();
        if let Some(overrides) = self.overrides.get()
            && overrides.do_simulation_controller(self, simulation_event, &cores)
        {
            return;
        }
        self.base_do_simulation_controller(simulation_event, &cores);
    }

    fn get_controller_priority(&self) -> ControllerPriority {
        ControllerPriority::Motion
    }
}

impl IIndependentController for GolemController {}
