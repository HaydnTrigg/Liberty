use std::cell::{Cell, RefCell};
use std::rc::{Rc, Weak};

use liberty_platform::FloatConversion;

use crate::collisions::*;
use crate::simulation::*;
use crate::utility::*;
use crate::world::*;

pub struct PhysicsEnvironment {
    this: Weak<PhysicsEnvironment>,
    pub world: WeakLink<PhysicsWorld>,
    pub anomaly_manager: Rc<AnomalyManager>,
    pub collision_delegator_root: Rc<MinDistanceDelegatorRoot>,
    pub standard_gravity_controller: Rc<StandardGravityController>,
    pub root_cluster: Link<Cluster>,
    pub simulation_units_manager: Rc<SimulationUnitsManager>,
    pub time_manager: Rc<TimeManager>,
    pub min_distance_manager: Link<MinDistanceManager>,
    pub octree_manager: Rc<OctreeManager>,
    pub range_manager: Link<RangeManager>,
    pub cache_object_manager: Rc<ObjectCacheManager>,
    static_object: Link<RealObject>,
    inverse_delta_psi_time: Cell<f32>,
    delta_psi_time: Cell<f32>,
    pub gravity: Cell<FloatPoint>,
    pub gravity_length: Cell<f32>,
    pub current_time: Cell<PhysicsTime>,
    pub time_of_next_psi: Cell<PhysicsTime>,
    pub time_of_last_psi: Cell<PhysicsTime>,
    pub current_time_code: Cell<i32>,
    pub min_distance_event_timestamp_reference: Cell<i32>,
    pub state: Cell<EnvironmentState>,
    pub integrated_energy_damp: Cell<f32>,
    core_revive_list: RefCell<Vec<Rc<Core>>>,
    touched_cores: RefCell<Vec<Rc<Core>>>,
    active_hulls: RefCell<Vec<Rc<RealObject>>>,
    next_serial_number: Cell<i32>,
    next_movement_check: Cell<i16>,
}

impl PhysicsEnvironment {
    pub const MOVEMENT_CHECK_COUNT: i32 = 10;
    const CACHE_OBJECT_COUNT: i32 = 256;

    pub fn new(world: &Rc<PhysicsWorld>) -> Rc<PhysicsEnvironment> {
        let environment = Rc::new_cyclic(|this: &Weak<PhysicsEnvironment>| PhysicsEnvironment {
            this: this.clone(),
            world: WeakLink::new(world),
            anomaly_manager: AnomalyManager::new(),
            collision_delegator_root: MinDistanceDelegatorRoot::new(),
            standard_gravity_controller: StandardGravityController::new(),
            root_cluster: Link::empty(),
            simulation_units_manager: SimulationUnitsManager::new(),
            time_manager: TimeManager::new(),
            min_distance_manager: Link::new(MinDistanceManager::new(this)),
            octree_manager: OctreeManager::new(),
            range_manager: Link::new(RangeManager::new(this)),
            cache_object_manager: ObjectCacheManager::new(PhysicsEnvironment::CACHE_OBJECT_COUNT),
            static_object: Link::empty(),
            inverse_delta_psi_time: Cell::new(0.0),
            delta_psi_time: Cell::new(0.0),
            gravity: Cell::new(FloatPoint::default()),
            gravity_length: Cell::new(0.0),
            current_time: Cell::new(PhysicsTime::default()),
            time_of_next_psi: Cell::new(PhysicsTime::default()),
            time_of_last_psi: Cell::new(PhysicsTime::default()),
            current_time_code: Cell::new(1),
            min_distance_event_timestamp_reference: Cell::new(0),
            state: Cell::new(EnvironmentState::AnyTime),
            integrated_energy_damp: Cell::new(0.0),
            core_revive_list: RefCell::new(Vec::new()),
            touched_cores: RefCell::new(Vec::with_capacity(128)),
            active_hulls: RefCell::new(Vec::with_capacity(128)),
            next_serial_number: Cell::new(0),
            next_movement_check: Cell::new(PhysicsEnvironment::MOVEMENT_CHECK_COUNT as i16),
        });

        let mut default_gravity = FloatPoint::new(0.0, 9.83, 0.0);
        environment.set_gravity(&mut default_gravity);
        environment.set_delta_psi_time(1.0 / 66.0);
        environment.root_cluster.set(Cluster::new(&environment));
        environment
            .time_of_next_psi
            .set(PhysicsTime::new(environment.delta_psi_time()));
        environment
            .integrated_energy_damp
            .set((((0.9f32 as f64).ln()) as f32 * environment.delta_psi_time()).exp());

        let mut real_object_template = RealObjectTemplate::new();
        real_object_template.physically_unmovable = true;
        let mut mass_center_override = TransformMatrix::default();
        mass_center_override.set_identity();
        mass_center_override.translation.set_to_zero();
        real_object_template.mass_center_override = Some(mass_center_override);
        let position = FloatPoint::default();
        let mut rotation = FloatQuaternion::default();
        rotation.set_identity();
        environment.static_object.set(environment.create_ball(
            1.0,
            &real_object_template,
            &rotation,
            &position,
        ));
        environment
    }

    pub fn rc(&self) -> Rc<PhysicsEnvironment> {
        self.this.upgrade().unwrap()
    }

    pub fn inverse_delta_psi_time(&self) -> f32 {
        self.inverse_delta_psi_time.get()
    }

    fn set_inverse_delta_psi_time(&self, value: f32) {
        self.inverse_delta_psi_time.set(value);
    }

    pub fn delta_psi_time(&self) -> f32 {
        self.delta_psi_time.get()
    }

    pub fn set_delta_psi_time(&self, value: f32) {
        self.delta_psi_time.set(value);
        self.set_inverse_delta_psi_time(1.0 / value);
    }

    pub fn next_serial_number(&self) -> i32 {
        let serial_number = self.next_serial_number.get();
        self.next_serial_number.set(serial_number.wrapping_add(1));
        serial_number
    }

    pub fn must_perform_movement_check(&self) -> bool {
        let next_movement_check = self.next_movement_check.get().wrapping_sub(1);
        self.next_movement_check.set(next_movement_check);
        if next_movement_check != 0 {
            return false;
        }
        let random_check = FloatConversion::float_to_int(
            PhysicsRandom::next_float() * (PhysicsEnvironment::MOVEMENT_CHECK_COUNT / 2) as f32,
        ) as i16;
        self.next_movement_check
            .set((PhysicsEnvironment::MOVEMENT_CHECK_COUNT * 3 / 2 + random_check as i32) as i16);
        true
    }

    pub fn remove_revive_core(&self, core: &Core) {
        let index = self
            .core_revive_list
            .borrow()
            .iter()
            .rposition(|candidate| std::ptr::eq(Rc::as_ptr(candidate), core));
        if let Some(index) = index {
            self.core_revive_list.borrow_mut().remove(index);
            core.is_in_revive_list.set(false);
        }
    }

    pub fn add_revive_core(&self, core: &Rc<Core>) {
        if core.is_in_revive_list.get() {
            return;
        }
        self.core_revive_list.borrow_mut().push(core.clone());
        core.is_in_revive_list.set(true);
    }

    fn revive_cores_psi(&self) {
        let mut core_index = self.core_revive_list.borrow().len() as i32 - 1;
        while core_index >= 0 {
            let core = self.core_revive_list.borrow()[core_index as usize].clone();
            core.ensure_core_to_be_in_simulation();
            core.is_in_revive_list.set(false);
            core_index -= 1;
        }
        self.core_revive_list.borrow_mut().clear();
    }

    pub fn delete(&self) {
        self.static_object.get().delete_silently();
        self.root_cluster.get().delete();
        self.time_manager.delete();
        self.min_distance_manager.get().delete();
        self.world.get().environment_will_be_deleted();
        self.cache_object_manager.delete();
    }

    pub fn set_gravity(&self, gravity: &mut FloatPoint) {
        let mut own_gravity = self.gravity.get();
        own_gravity.set(gravity);
        self.gravity.set(own_gravity);
        self.gravity_length.set(gravity.length());
        self.standard_gravity_controller
            .set_standard_gravity(gravity);
    }

    pub fn set_current_time(&self, time: PhysicsTime) {
        self.current_time_code
            .set(self.current_time_code.get().wrapping_add(1));
        self.current_time.set(time);
    }

    pub fn create_polygon(
        &self,
        surface_manager: Rc<dyn SurfaceManager>,
        real_object_template: &RealObjectTemplate,
        rotation: &FloatQuaternion,
        position: &FloatPoint,
    ) -> Rc<RealObject> {
        RealObject::new_polygon(
            &self.root_cluster.get(),
            surface_manager,
            real_object_template,
            rotation,
            position,
        )
    }

    pub fn create_ball(
        &self,
        radius: f32,
        real_object_template: &RealObjectTemplate,
        rotation: &FloatQuaternion,
        position: &FloatPoint,
    ) -> Rc<RealObject> {
        RealObject::new_ball(
            &self.root_cluster.get(),
            radius,
            real_object_template,
            rotation,
            position,
        )
    }

    pub fn simulate_psi(&self) {
        self.state.set(EnvironmentState::Psi);
        if !self.core_revive_list.borrow().is_empty() {
            self.revive_cores_psi();
        }

        let environment = self.rc();
        let mut touched_cores = std::mem::take(&mut *self.touched_cores.borrow_mut());
        let mut active_hulls = std::mem::take(&mut *self.active_hulls.borrow_mut());
        self.simulation_units_manager
            .simulate_units_psi(&environment, &mut touched_cores);
        NextPsiSolver::calculate_all_next_psi_matrices(
            &environment,
            &touched_cores,
            &mut active_hulls,
        );

        self.state.set(EnvironmentState::PsiHull);
        NextPsiSolver::commit_all_hull_managers(&active_hulls);
        touched_cores.clear();
        active_hulls.clear();
        *self.touched_cores.borrow_mut() = touched_cores;
        *self.active_hulls.borrow_mut() = active_hulls;

        self.state.set(EnvironmentState::PsiShort);
        self.min_distance_manager
            .get()
            .recalculate_all_exact_min_distances();

        self.state.set(EnvironmentState::PsiCritical);
        self.min_distance_manager
            .get()
            .recalculate_all_exact_min_distance_events();

        self.state.set(EnvironmentState::AnyTime);
    }
}
