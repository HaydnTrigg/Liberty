use std::rc::Rc;

use crate::collisions::*;
use crate::controllers::*;
use crate::simulation::*;
use crate::utility::*;

pub struct ImpactSystem {
    environment: Rc<PhysicsEnvironment>,
    sum_of_pushes: i32,
    pushed_cores: Vec<Rc<Core>>,
    known_cores: Vec<Rc<Core>>,
    core_pairs: Vec<Rc<FrictionCorePair>>,
    associated_friction_system: Rc<FrictionSystem>,
}

impl ImpactSystem {
    pub const MAXIMUM_SYSTEM_PUSH_NUMBER: i32 = 5000;

    pub fn new(
        environment: &Rc<PhysicsEnvironment>,
        friction_system: &Rc<FrictionSystem>,
    ) -> ImpactSystem {
        ImpactSystem {
            environment: environment.clone(),
            sum_of_pushes: 0,
            pushed_cores: Vec::new(),
            known_cores: Vec::new(),
            core_pairs: Vec::new(),
            associated_friction_system: friction_system.clone(),
        }
    }

    fn add_known_core_to_impact_system(&mut self, new_core: &Rc<Core>) {
        self.known_cores.push(new_core.clone());
    }

    fn add_pushed_core_to_impact_system(&mut self, new_core: &Rc<Core>) {
        self.pushed_cores.push(new_core.clone());
        let mut old_sync_info = new_core.required_old_sync_info();
        old_sync_info.was_pushed_during_impact_system = true;
        new_core.old_sync_info.set(Some(old_sync_info));
    }

    fn core_was_already_pushed_in_system(&self, test_core: &Core) -> bool {
        test_core
            .required_old_sync_info()
            .was_pushed_during_impact_system
    }

    fn core_is_already_known_to_system(&self, test_core: &Core) -> bool {
        let sync_info = test_core.old_sync_info.get();
        sync_info.is_some()
    }

    fn check_start_pair(
        &mut self,
        start_pair: &Rc<FrictionCorePair>,
        start_contact: &Rc<ContactPoint>,
    ) {
        let mut contact_index = start_pair.contact_points.borrow().len() as i32 - 1;
        while contact_index >= 0 {
            let contact_point = start_pair.contact_points.borrow()[contact_index as usize].clone();
            if !same(start_contact, &contact_point) {
                contact_point.recalculate_friction_values();
                let info = contact_point.contact_info();
                contact_point.read_materials_for_contact_situation(&info);
                if info.friction_is_broken.get() {
                    self.associated_friction_system
                        .delete_contact_point(&contact_point);
                }
            }
            contact_index -= 1;
        }
    }

    pub fn initialize_and_solve_impact_system(
        &mut self,
        min_distance: &Rc<MinDistance>,
        start_pair: &Rc<FrictionCorePair>,
        start_contact: &Rc<ContactPoint>,
    ) {
        let first_start_core = start_contact
            .get_synapse(0)
            .owner_object
            .physical_core
            .get();
        let second_start_core = start_contact
            .get_synapse(1)
            .owner_object
            .physical_core
            .get();

        self.sum_of_pushes = 0;

        if !first_start_core.physically_unmovable.get() {
            self.add_pushed_core_with_pairs_except(&first_start_core, Some(start_pair));
        }

        let first_core: Rc<Core> = start_pair.cores[0].get();
        if !first_core.physically_unmovable.get() {
            self.add_known_core_to_impact_system(&first_core);
        }

        if !second_start_core.physically_unmovable.get() {
            self.add_pushed_core_with_pairs_except(&second_start_core, Some(start_pair));
        }

        let second_core: Rc<Core> = start_pair.cores[1].get();
        if !second_core.physically_unmovable.get() {
            self.add_known_core_to_impact_system(&second_core);
        }

        self.add_pair_to_impact_system(start_pair);
        self.check_start_pair(start_pair, start_contact);

        while self.test_loop_all_pairs() {
            self.sum_of_pushes += 1;
            if self.sum_of_pushes > Self::MAXIMUM_SYSTEM_PUSH_NUMBER {
                min_distance.delete();
                break;
            }
        }

        self.recalculate_all_affected_cores();
    }

    fn add_pair_to_impact_system(&mut self, new_pair: &Rc<FrictionCorePair>) {
        self.core_pairs.push(new_pair.clone());
    }

    fn synchronize_core_for_impact_system(&self, new_core: &Core) {
        if new_core.movement_state.get().is_simulated() {
            new_core.synchronize_with_rotation_z();
        }
    }

    fn add_pushed_core_with_pairs_except(
        &mut self,
        new_core: &Rc<Core>,
        excluded_pair: Option<&Rc<FrictionCorePair>>,
    ) {
        self.add_pushed_core_to_impact_system(new_core);

        let mut pair_index = self.associated_friction_system.core_pairs.borrow().len() as i32 - 1;
        while pair_index >= 0 {
            let core_pair =
                self.associated_friction_system.core_pairs.borrow()[pair_index as usize].clone();
            if (core_pair.cores[0].is(new_core) || core_pair.cores[1].is(new_core))
                && !excluded_pair.is_some_and(|excluded_pair| same(&core_pair, excluded_pair))
                && !self.pair_is_already_in_system(&core_pair)
                && core_pair.check_all_contact_points_valid(&self.associated_friction_system) > 0
            {
                self.add_pair_to_impact_system(&core_pair);
            }
            pair_index -= 1;
        }
    }

    fn pair_is_already_in_system(&self, test_pair: &Rc<FrictionCorePair>) -> bool {
        let mut pair_index = self.core_pairs.len() as i32 - 1;
        while pair_index >= 0 {
            let core_pair = &self.core_pairs[pair_index as usize];
            if same(core_pair, test_pair) {
                return true;
            }
            pair_index -= 1;
        }
        false
    }

    fn test_loop_all_pairs(&mut self) -> bool {
        let mut worst_impact_contact: Option<Rc<ContactPoint>> = None;
        let mut associated_pair: Option<Rc<FrictionCorePair>> = None;
        let mut smallest_distance = MinDistanceSettings::instance()
            .minimum_friction_distance
            .get();
        let mut pair_index = self.core_pairs.len() as i32 - 1;
        while pair_index >= 0 {
            let core_pair = self.core_pairs[pair_index as usize].clone();
            let first_unmovable: bool = core_pair.cores[0].get().physically_unmovable.get()
                | core_pair.cores[0].get().temporarily_unmovable.get();
            let second_unmovable: bool = core_pair.cores[1].get().physically_unmovable.get()
                | core_pair.cores[1].get().temporarily_unmovable.get();
            if first_unmovable & second_unmovable {
                pair_index -= 1;
                continue;
            }
            let mut contact_index = core_pair.contact_points.borrow().len() as i32 - 1;
            while contact_index >= 0 {
                let contact_point =
                    core_pair.contact_points.borrow()[contact_index as usize].clone();
                if !contact_point.contact_info().collision_time_is_valid.get() {
                    contact_point.calculate_collision_distance();
                }
                if contact_point
                    .contact_info()
                    .impact
                    .get()
                    .distance_reached_in_time
                    < smallest_distance
                {
                    smallest_distance = contact_point
                        .contact_info()
                        .impact
                        .get()
                        .distance_reached_in_time;
                    worst_impact_contact = Some(contact_point);
                    associated_pair = Some(core_pair.clone());
                }
                contact_index -= 1;
            }
            pair_index -= 1;
        }

        if let Some(worst_impact_contact) = worst_impact_contact {
            let mut core: Option<Rc<Core>>;
            let mut core_index = 1;
            while core_index >= 0 {
                core = worst_impact_contact.contact_info().contact_cores[core_index as usize].get();
                if let Some(core) = &core
                    && !self.core_is_already_known_to_system(core)
                {
                    self.add_known_core_to_impact_system(core);
                    self.synchronize_core_for_impact_system(core);
                }
                core_index -= 1;
            }

            let mut impacting_cores: [Option<Rc<Core>>; 2] = [None, None];
            let info = worst_impact_contact.contact_info();
            info.impacts_while_system
                .set(info.impacts_while_system.get().wrapping_add(1));

            info.do_impact_long_term(
                &mut impacting_cores,
                worst_impact_contact
                    .contact_info()
                    .impact
                    .get()
                    .rescue_speed_addon,
                &worst_impact_contact,
            );

            let mut core_index = 1;
            while core_index >= 0 {
                core = impacting_cores[core_index as usize].clone();
                if let Some(core) = core
                    .as_ref()
                    .filter(|core| !core.physically_unmovable.get())
                {
                    if !self.core_was_already_pushed_in_system(core) {
                        self.add_pushed_core_with_pairs_except(core, associated_pair.as_ref());
                    } else {
                        self.invalidate_impact_contacts(core);
                    }
                }
                core_index -= 1;
            }

            true
        } else {
            false
        }
    }

    fn invalidate_impact_contacts(&self, core: &Core) {
        let friction_info = core.require_friction_info(&self.associated_friction_system);
        let mut contact_index = friction_info.friction_springs.borrow().len() as i32 - 1;
        while contact_index >= 0 {
            let contact_point =
                friction_info.friction_springs.borrow()[contact_index as usize].clone();
            contact_point
                .contact_info()
                .collision_time_is_valid
                .set(false);
            contact_index -= 1;
        }
    }

    fn recalculate_all_affected_cores(&mut self) {
        let mut core_index = self.known_cores.len() as i32 - 1;
        while core_index >= 0 {
            let known_core = self.known_cores[core_index as usize].clone();
            if !self.core_was_already_pushed_in_system(&known_core) {
                known_core.undo_synchronize_rotation_z();
            }
            known_core.old_sync_info.set(None);
            core_index -= 1;
        }
        let delta_time_till_next_psi =
            self.environment.time_of_next_psi.get() - self.environment.current_time.get();
        let mut active_hull_managers: Vec<Rc<RealObject>> = Vec::with_capacity(256);

        let mut core_index = self.pushed_cores.len() as i32 - 1;
        while core_index >= 0 {
            let pushed_core = self.pushed_cores[core_index as usize].clone();
            if !pushed_core.physically_unmovable.get() {
                let simulation_event =
                    SimulationEvent::new(&self.environment, delta_time_till_next_psi);
                let solver = NextPsiSolver::new(&pushed_core);
                solver.calculate_next_psi_matrix(&simulation_event, &mut active_hull_managers);
                pushed_core.old_sync_info.set(None);
                self.invalidate_impact_contacts(&pushed_core);
            }
            core_index -= 1;
        }
        NextPsiSolver::commit_all_hull_managers(&active_hull_managers);
        let mut core_index = self.pushed_cores.len() as i32 - 1;
        while core_index >= 0 {
            let pushed_core = self.pushed_cores[core_index as usize].clone();
            if !pushed_core.physically_unmovable.get() {
                pushed_core.update_exact_min_distance_events_of_core();
            }
            core_index -= 1;
        }
    }
}
