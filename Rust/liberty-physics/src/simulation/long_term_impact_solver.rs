use std::cell::Cell;
use std::rc::{Rc, Weak};

use crate::collisions::*;
use crate::simulation::*;
use crate::utility::*;

#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct ImpactData {
    pub rescue_speed_addon: f32,
    pub distance_reached_in_time: f32,
    pub percent_energy_conservation: f32,
}

#[derive(Default)]
pub struct FrictionData {
    pub friction_infos: [OptLink<FrictionInfoForCore>; 2],
    pub has_negative_pull_since: Cell<i32>,
    pub gap_length: Cell<f32>,
}

pub struct LongTermImpactSolver {
    this: Weak<LongTermImpactSolver>,
    pub situation: ContactSituation,
    pub index_in_friction_system: Cell<i16>,
    pub impacts_while_system: Cell<i16>,
    pub collision_time_is_valid: Cell<bool>,
    pub friction_is_broken: Cell<bool>,
    pub impact: Cell<ImpactData>,
    pub friction: FrictionData,
    pub virtual_mass: Cell<f32>,
    pub inverse_virtual_mass: Cell<f32>,
    pub contact_cores: [OptLink<Core>; 2],
    pub friction_span_vectors: Cell<[FloatPoint; 2]>,
    pub contact_point_core_space: Cell<[FloatPoint; 2]>,
    pub contact_cross_normal_core_space: Cell<[FloatPoint; 2]>,
}

impl LongTermImpactSolver {
    pub fn new() -> Rc<LongTermImpactSolver> {
        let solver = Rc::new_cyclic(|this| LongTermImpactSolver {
            this: this.clone(),
            situation: ContactSituation::new(),
            index_in_friction_system: Cell::new(0),
            impacts_while_system: Cell::new(0),
            collision_time_is_valid: Cell::new(false),
            friction_is_broken: Cell::new(false),
            impact: Cell::new(ImpactData::default()),
            friction: FrictionData::default(),
            virtual_mass: Cell::new(0.0),
            inverse_virtual_mass: Cell::new(0.0),
            contact_cores: [OptLink::none(), OptLink::none()],
            friction_span_vectors: Cell::new([FloatPoint::default(); 2]),
            contact_point_core_space: Cell::new([FloatPoint::default(); 2]),
            contact_cross_normal_core_space: Cell::new([FloatPoint::default(); 2]),
        });
        solver.initialize_temporary_contact_info();
        solver
    }

    pub fn rc(&self) -> Rc<LongTermImpactSolver> {
        self.this.upgrade().unwrap()
    }

    pub fn initialize_temporary_contact_info(&self) {
        self.impacts_while_system.set(0);
        self.collision_time_is_valid.set(false);
        self.friction_is_broken.set(false);
    }

    pub fn get_closing_speed(&self) -> f32 {
        let mut result = 0.0f32;
        let first_core = self.contact_cores[0].get();
        if let Some(first_core) = first_core {
            result = first_core
                .speed
                .get()
                .dot_product(&self.situation.surface_normal.get())
                + first_core
                    .rotation_speed
                    .get()
                    .dot_product(&self.contact_cross_normal_core_space.get()[0]);
        }

        let second_core = self.contact_cores[1].get();
        if let Some(second_core) = second_core {
            result -= second_core
                .speed
                .get()
                .dot_product(&self.situation.surface_normal.get())
                + second_core
                    .rotation_speed
                    .get()
                    .dot_product(&self.contact_cross_normal_core_space.get()[1]);
        }
        result
    }

    pub fn do_impact_of_two_objects(
        mindist: &Rc<MinDistance>,
        first_object: &Rc<RealObject>,
        second_object: &Rc<RealObject>,
    ) {
        let mut affected_friction_system: Option<Rc<FrictionSystem>> = None;
        let mut has_new_contact = false;

        let first_core = first_object.physical_core.get();
        let second_core = second_object.physical_core.get();
        let surviving_simulation_unit: Rc<SimulationUnit> =
            if first_object.flags.get().object_movement_state >= MovementType::NotSimulated {
                first_core.simulation_unit_of_core.get()
            } else {
                second_core.simulation_unit_of_core.get()
            };

        let contact_point = mindist.try_to_generate_managed_friction(
            &mut affected_friction_system,
            &mut has_new_contact,
            &surviving_simulation_unit,
            true,
        );
        debug_assert!(contact_point.is_some() && affected_friction_system.is_some());
        let contact_point = contact_point.unwrap();
        let affected_friction_system = affected_friction_system.unwrap();
        let long_term_solver = contact_point.contact_info();

        let core_pair = affected_friction_system.find_pair_of_cores(&first_core, &second_core);
        debug_assert!(core_pair.is_some());
        let core_pair = core_pair.unwrap();
        let now_time: PhysicsTime = mindist.environment().current_time.get();
        let last_time: PhysicsTime = core_pair.last_impact_time.get();
        core_pair.last_impact_time.set(now_time);
        let environment = mindist.environment();

        let mut pushed_cores: [Option<Rc<Core>>; 2] = [None, None];

        let rescue_speed_addon =
            contact_point.get_rescue_speed_impact(&first_object.environment.get());

        long_term_solver.do_impact_long_term(&mut pushed_cores, rescue_speed_addon, &contact_point);

        let mut speed_for_callback = FloatPoint::default();
        speed_for_callback.set(&long_term_solver.situation.speed.get());
        if second_core.physically_unmovable.get() {
            speed_for_callback.multiply(-1.0);
        }

        let mut impact_system = ImpactSystem::new(
            &core_pair.cores[0].get().environment.get(),
            &affected_friction_system,
        );
        impact_system.initialize_and_solve_impact_system(mindist, &core_pair, &contact_point);

        let time_since_last_collision = now_time - last_time;
        let mut speed = long_term_solver.situation.speed.get();
        speed.set(&speed_for_callback);
        long_term_solver.situation.speed.set(speed);
        environment
            .world
            .get()
            .collided(&long_term_solver.situation, time_since_last_collision);
    }

    pub fn do_impact_long_term(
        &self,
        pushed_cores: &mut [Option<Rc<Core>>],
        rescue_speed_addon: f32,
        contact_point: &ContactPoint,
    ) {
        let mut flipped_surface_normal = FloatPoint::default();
        let first_contact_core = self.contact_cores[0].get();
        let second_contact_core = self.contact_cores[1].get();
        let cores: [Rc<Core>; 2];
        let first_object_point: FloatPoint;
        let second_object_point: FloatPoint;
        let surface_normal: FloatPoint;
        if let Some(second_contact_core) = second_contact_core {
            cores = [
                first_contact_core.unwrap_or_else(|| {
                    self.situation.objects[0].get().unwrap().physical_core.get()
                }),
                second_contact_core,
            ];
            first_object_point = self.contact_point_core_space.get()[0];
            second_object_point = self.contact_point_core_space.get()[1];
            surface_normal = self.situation.surface_normal.get();
        } else {
            debug_assert!(first_contact_core.is_some());
            cores = [
                self.situation.objects[1].get().unwrap().physical_core.get(),
                first_contact_core.unwrap(),
            ];

            first_object_point = self.contact_point_core_space.get()[1];
            second_object_point = self.contact_point_core_space.get()[0];
            flipped_surface_normal.set_negative(&self.situation.surface_normal.get());
            surface_normal = flipped_surface_normal;
        }
        let mut impact_solver = ImpactSolver::new(
            cores,
            first_object_point,
            second_object_point,
            surface_normal,
            self.situation.speed.get(),
        );
        impact_solver.percent_energy_conservation = self.impact.get().percent_energy_conservation;

        ImpactSolver::get_cos_sin_for_impact(
            contact_point.real_friction_factor.get(),
            self.impact.get().percent_energy_conservation,
            &mut impact_solver.cos_friction,
            &mut impact_solver.sin_friction,
        );
        impact_solver.do_impact(
            pushed_cores,
            true,
            self.impacts_while_system.get() as i32,
            rescue_speed_addon,
        );
        self.situation.speed.set(impact_solver.speed);
    }
}
