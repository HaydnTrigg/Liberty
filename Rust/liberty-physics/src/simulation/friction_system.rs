use std::cell::{Cell, RefCell};
use std::rc::{Rc, Weak};

use crate::collisions::*;
use crate::controllers::*;
use crate::simulation::*;
use crate::utility::*;

pub struct FrictionSystem {
    this: Weak<FrictionSystem>,
    pub environment: WeakLink<PhysicsEnvironment>,
    pub static_controller: Link<FrictionSystemStatic>,
    pub energy_controller: Link<FrictionSystemEnergy>,
    pub first_contact_point: OptLink<ContactPoint>,
    pub cores_of_friction_system: RefCell<Vec<Rc<Core>>>,
    pub movable_cores_of_friction_system: Rc<RefCell<Vec<Rc<Core>>>>,
    pub core_pairs: RefCell<Vec<Rc<FrictionCorePair>>>,
    pub core_count: Cell<i16>,
    pub contact_point_count: Cell<i16>,
    pub complex_not_necessary_count: Cell<i16>,
    pub union_find_necessary: Cell<bool>,
}

impl FrictionSystem {
    pub const MAX_FRICTION_MATRIX_SIZE: i32 = 150;
    pub const EASE_EVERY_NTH_PSI: i32 = 5;
    const GRAVITY_ACCELERATION: f32 = 9.81;
    const ALLOWED_LIFT_HEIGHT: f32 = 0.1;

    pub fn new(environment: &Rc<PhysicsEnvironment>) -> Rc<FrictionSystem> {
        let friction_system = Rc::new_cyclic(|this| FrictionSystem {
            this: this.clone(),
            environment: WeakLink::new(environment),
            static_controller: Link::empty(),
            energy_controller: Link::empty(),
            first_contact_point: OptLink::none(),
            cores_of_friction_system: RefCell::new(Vec::new()),
            movable_cores_of_friction_system: Rc::new(RefCell::new(Vec::new())),
            core_pairs: RefCell::new(Vec::new()),
            core_count: Cell::new(0),
            contact_point_count: Cell::new(0),
            complex_not_necessary_count: Cell::new(0),
            union_find_necessary: Cell::new(false),
        });
        friction_system.union_find_necessary.set(false);
        friction_system.first_contact_point.set(None);
        friction_system.core_count.set(0);
        friction_system.contact_point_count.set(0);

        friction_system
            .static_controller
            .set(FrictionSystemStatic::new(&friction_system));
        friction_system
            .energy_controller
            .set(FrictionSystemEnergy::new(&friction_system));
        friction_system
    }

    pub fn rc(&self) -> Rc<FrictionSystem> {
        self.this.upgrade().unwrap()
    }

    pub fn get_next_contact_point(&self, contact_point: &ContactPoint) -> Option<Rc<ContactPoint>> {
        contact_point.next_in_friction_system.get()
    }

    pub fn get_previous_contact_point(
        &self,
        contact_point: &ContactPoint,
    ) -> Option<Rc<ContactPoint>> {
        contact_point.previous_in_friction_system.get()
    }

    pub fn delete(&self) {}

    pub fn recalculate_all_contact_points(&self) {
        let pair_count = self.core_pairs.borrow().len();
        for pair_index in (0..pair_count).rev() {
            let core_pair = self.core_pairs.borrow()[pair_index].clone();
            let mut gained_energy_sum = 0.0f32;

            let contact_count = core_pair.contact_points.borrow().len();

            for contact_index in (0..contact_count).rev() {
                let contact_point = core_pair.contact_points.borrow()[contact_index].clone();
                let old_gap_length = contact_point.last_gap_length.get();
                contact_point.recalculate_friction_values();
                let gap_decrease = old_gap_length - contact_point.last_gap_length.get();
                gained_energy_sum += contact_point.now_friction_pressure.get() * gap_decrease;
            }
            if gained_energy_sum > 0.0 {
                core_pair
                    .integrated_anti_energy
                    .set(core_pair.integrated_anti_energy.get() + gained_energy_sum);
            }
        }
    }

    pub fn contact_removed_update_pair_info(&self, old_contact: &Rc<ContactPoint>) -> bool {
        let first_core = old_contact.get_synapse(0).owner_object.physical_core.get();
        let second_core = old_contact.get_synapse(1).owner_object.physical_core.get();
        let pair_info = match self.get_pair_info_for_cores(&first_core, &second_core) {
            Some(pair_info) => pair_info,
            None => unreachable!(),
        };

        pair_info.remove_contact_point(old_contact);
        if pair_info.contact_point_count() == 0 {
            self.remove_core_pair(&pair_info);
            true
        } else {
            false
        }
    }

    pub fn remove_contact_from_system(&self, old_contact: &ContactPoint) {
        let previous = old_contact.previous_in_friction_system.get();
        let following = old_contact.next_in_friction_system.get();
        if let Some(following) = &following {
            following.previous_in_friction_system.set(previous.clone());
        }
        if let Some(previous) = &previous {
            previous.next_in_friction_system.set(following);
        } else {
            self.first_contact_point.set(following);
        }
        self.contact_point_count
            .set(self.contact_point_count.get() - 1);
    }

    pub fn contact_added_update_pair_info(&self, new_contact: &Rc<ContactPoint>) {
        let first_core = new_contact.get_synapse(0).owner_object.physical_core.get();
        let second_core = new_contact.get_synapse(1).owner_object.physical_core.get();
        let pair_info = match self.get_pair_info_for_cores(&first_core, &second_core) {
            Some(pair_info) => pair_info,
            None => {
                let pair_info = FrictionCorePair::new();
                pair_info.cores[0].set(first_core);
                pair_info.cores[1].set(second_core);
                self.add_core_pair(&pair_info);
                pair_info
            }
        };
        pair_info.add_contact_point(new_contact);
    }

    pub fn add_contact_to_system(&self, new_contact: &Rc<ContactPoint>) {
        new_contact.friction_system.set(Some(self.rc()));
        let first = self.first_contact_point.get();
        new_contact.previous_in_friction_system.set(None);
        new_contact.next_in_friction_system.set(first.clone());
        self.first_contact_point.set(Some(new_contact.clone()));
        if let Some(first) = first {
            first
                .previous_in_friction_system
                .set(Some(new_contact.clone()));
        }

        self.contact_point_count
            .set(self.contact_point_count.get() + 1);
    }

    pub fn add_core_to_system(&self, new_core: &Rc<Core>) {
        self.cores_of_friction_system
            .borrow_mut()
            .push(new_core.clone());
        if !new_core.physically_unmovable.get() {
            self.movable_cores_of_friction_system
                .borrow_mut()
                .push(new_core.clone());
            let static_controller: Rc<dyn IController> = self.static_controller.get();
            new_core.add_core_controller(&static_controller);
            let this: Rc<dyn IController> = self.rc();
            new_core.add_core_controller(&this);
            let energy_controller: Rc<dyn IController> = self.energy_controller.get();
            new_core.add_core_controller(&energy_controller);
        }

        self.core_count.set(self.core_count.get() + 1);
    }

    pub fn remove_core_from_system(&self, old_core: &Rc<Core>) {
        if !old_core.physically_unmovable.get() {
            self.movable_cores_of_friction_system
                .borrow_mut()
                .remove_last(old_core);
            let energy_controller: Rc<dyn IController> = self.energy_controller.get();
            old_core.remove_core_controller(&energy_controller);
            let this: Rc<dyn IController> = self.rc();
            old_core.remove_core_controller(&this);
            let static_controller: Rc<dyn IController> = self.static_controller.get();
            old_core.remove_core_controller(&static_controller);
        }
        self.cores_of_friction_system
            .borrow_mut()
            .remove_last(old_core);

        self.core_count.set(self.core_count.get() - 1);
    }

    pub fn get_supposed_active_contact_count(&self) -> i32 {
        let mut count = 0;
        let mut contact_point = self.first_contact_point.get();
        while let Some(current_contact_point) = contact_point {
            if current_contact_point.has_negative_pull_since.get() < 0 {
                count += 1;
            } else {
                return count;
            }
            contact_point = self.get_next_contact_point(&current_contact_point);
        }
        count
    }

    pub fn reorder_contact_points_for_complex(&self) {
        let not_in_complex_count = 0;
        let mut contact_point = self.first_contact_point.get();
        while let Some(current_contact_point) = contact_point {
            let next_contact_point = self.get_next_contact_point(&current_contact_point);

            if (current_contact_point.last_gap_length.get()
                >= MinDistanceSettings::instance()
                    .max_distance_for_friction
                    .get())
                || current_contact_point
                    .contact_info()
                    .friction_is_broken
                    .get()
            {
                self.delete_contact_point(&current_contact_point);
                contact_point = next_contact_point;
                continue;
            }

            if current_contact_point.last_gap_length.get()
                > MinDistanceSettings::instance().friction_distance.get()
                    + MinDistanceSettings::instance()
                        .distance_keepers_safety
                        .get()
            {
                let first_core = current_contact_point
                    .get_synapse(0)
                    .owner_object
                    .friction_core
                    .get();
                let second_core = current_contact_point
                    .get_synapse(1)
                    .owner_object
                    .friction_core
                    .get();

                let first_allows_piling = first_core.fast_piling_allowed.get();
                let second_allows_piling = second_core.fast_piling_allowed.get();
                if first_allows_piling & second_allows_piling {
                    self.remove_contact_from_system(&current_contact_point);
                    self.add_contact_to_system(&current_contact_point);
                }
            }

            contact_point = next_contact_point;
        }
        self.complex_not_necessary_count
            .set(not_in_complex_count as i16);
    }

    pub fn swap_contact_points(
        &self,
        first_contact: &Rc<ContactPoint>,
        second_contact: &Rc<ContactPoint>,
    ) {
        if self.first_contact_point.is(first_contact) {
            self.first_contact_point.set(Some(second_contact.clone()));
        }

        if let Some(previous) = first_contact.previous_in_friction_system.get() {
            previous
                .next_in_friction_system
                .set(Some(second_contact.clone()));
        }
        if let Some(next) = second_contact.next_in_friction_system.get() {
            next.previous_in_friction_system
                .set(Some(first_contact.clone()));
        }
        first_contact
            .next_in_friction_system
            .set(second_contact.next_in_friction_system.get());
        second_contact
            .previous_in_friction_system
            .set(first_contact.previous_in_friction_system.get());
        first_contact
            .previous_in_friction_system
            .set(Some(second_contact.clone()));
        second_contact
            .next_in_friction_system
            .set(Some(first_contact.clone()));
    }

    pub fn sort_contact_points_by_importance(&self) {
        let mut first_contact = match self.first_contact_point.get() {
            Some(first_contact) => first_contact,
            None => return,
        };
        loop {
            let mut second_contact = match self.get_next_contact_point(&first_contact) {
                Some(second_contact) => second_contact,
                None => break,
            };
            if first_contact.has_negative_pull_since.get()
                > second_contact.has_negative_pull_since.get()
            {
                self.swap_contact_points(&first_contact, &second_contact);
                loop {
                    let previous_contact = match self.get_previous_contact_point(&second_contact) {
                        Some(previous_contact)
                            if previous_contact.has_negative_pull_since.get()
                                > second_contact.has_negative_pull_since.get() =>
                        {
                            previous_contact
                        }
                        _ => break,
                    };
                    self.swap_contact_points(&previous_contact, &second_contact);
                }
                second_contact = first_contact.clone();
            }
            first_contact = second_contact;
        }
    }

    pub fn core_is_terminal_in_system(&self, test_core: &Rc<Core>) -> bool {
        let mut movable_partner_count = 0;
        let pair_count = self.core_pairs.borrow().len();
        for pair_index in (0..pair_count).rev() {
            let pair = self.core_pairs.borrow()[pair_index].clone();
            if pair.cores[0].is(test_core) || pair.cores[1].is(test_core) {
                let has_unmovable_core = pair.cores[0].get().physically_unmovable.get()
                    | pair.cores[1].get().physically_unmovable.get();
                if !has_unmovable_core {
                    movable_partner_count += 1;
                }
            }
        }
        movable_partner_count <= 1
    }

    pub fn handle_oversized_matrix(&self) {
        let core_count = self.movable_cores_of_friction_system.borrow().len();
        for core_index in (0..core_count).rev() {
            let core = self.movable_cores_of_friction_system.borrow()[core_index].clone();
            core.fast_piling_allowed.set(true);
            if !self.core_is_terminal_in_system(&core) {
                let mut speed = core.speed.get();
                speed.set_to_zero();
                core.speed.set(speed);
                let mut rotation_speed = core.rotation_speed.get();
                rotation_speed.set_to_zero();
                core.rotation_speed.set(rotation_speed);
            }
        }
    }

    pub fn do_friction_system(&self, simulation_event: &SimulationEvent) {
        self.sort_contact_points_by_importance();
        self.reorder_contact_points_for_complex();

        if (self.contact_point_count.get() as i32 - self.complex_not_necessary_count.get() as i32)
            > Self::MAX_FRICTION_MATRIX_SIZE
        {
            self.handle_oversized_matrix();
            return;
        }

        let this = self.rc();
        let mut solver = FrictionSolver::new(self, simulation_event);

        solver.setup_contact_infos(&this);
        let mut active_contact_indices = vec![0i32; self.contact_point_count.get() as usize];

        let active_count = solver.calculate_solver_psi(&this, &mut active_contact_indices);
        solver.solve_linear_equation_and_push(&this, &active_contact_indices, active_count);
    }

    pub fn get_kinetic_energy_of_system(&self) -> f32 {
        let mut sum = 0.0f32;
        let core_count = self.cores_of_friction_system.borrow().len();
        for core_index in (0..core_count).rev() {
            let core = self.cores_of_friction_system.borrow()[core_index].clone();
            let mut speed = FloatPoint::default();
            let mut rotation_speed = FloatPoint::default();
            speed.add(&core.speed.get(), &core.speed_change.get());
            rotation_speed.add(
                &core.rotation_speed.get(),
                &core.rotation_speed_change.get(),
            );
            sum += core.get_energy_on_test(&speed, &rotation_speed);
        }
        sum
    }

    pub fn confirm_complex_pushes(&self) {
        let core_count = self.movable_cores_of_friction_system.borrow().len();
        for core_index in (0..core_count).rev() {
            let core = self.movable_cores_of_friction_system.borrow()[core_index].clone();
            core.commit_all_async_pushes();
        }
    }

    pub fn undo_complex_pushes(&self) {
        let core_count = self.movable_cores_of_friction_system.borrow().len();
        for core_index in (0..core_count).rev() {
            let core = self.movable_cores_of_friction_system.borrow()[core_index].clone();
            core.abort_all_async_pushes();
        }
    }

    pub fn get_max_energy_gain(&self) -> f32 {
        let mut sum_gain = 0.0f32;
        let core_count = self.cores_of_friction_system.borrow().len();
        for core_index in (0..core_count).rev() {
            let core = self.cores_of_friction_system.borrow()[core_index].clone();
            if !core.physically_unmovable.get() {
                let gravity_force = core.mass() * Self::GRAVITY_ACCELERATION;
                sum_gain += gravity_force * Self::ALLOWED_LIFT_HEIGHT;
            }
        }
        sum_gain
    }

    pub fn calculate_friction_forces(&self, simulation_event: &SimulationEvent) {
        let pair_count = self.core_pairs.borrow().len();
        for pair_index in (0..pair_count).rev() {
            let pair = self.core_pairs.borrow()[pair_index].clone();
            pair.calculate_friction_forces(simulation_event);
        }
    }

    pub fn ease_friction_forces(&self) {
        let pair_count = self.core_pairs.borrow().len();
        for pair_index in (0..pair_count).rev() {
            let pair = self.core_pairs.borrow()[pair_index].clone();
            pair.next_ease_psi_number
                .set(pair.next_ease_psi_number.get() - 1);
            if pair.next_ease_psi_number.get() == 0 {
                FrictionSolver::ease_friction_pair(&pair);
                pair.next_ease_psi_number.set(Self::EASE_EVERY_NTH_PSI);
            }
        }
    }

    pub fn delete_contact_point(&self, contact_point: &Rc<ContactPoint>) {
        let this = self.rc();
        let first_core = contact_point.synapses[0]
            .get()
            .owner_object
            .physical_core
            .get();
        let second_core = contact_point.synapses[1]
            .get()
            .owner_object
            .physical_core
            .get();

        first_core.reset_freeze_check_values();
        second_core.reset_freeze_check_values();

        self.remove_contact_from_system(contact_point);
        if self.contact_removed_update_pair_info(contact_point) {
            self.union_find_necessary.set(true);
        }
        let first_info = first_core.require_friction_info(&this);
        let second_info = second_core.require_friction_info(&this);

        first_info.remove_contact_point(contact_point);
        if first_info.contact_point_count() == 0 {
            first_core.delete_friction_info(&first_info);
            self.remove_core_from_system(&first_core);
            first_core
                .simulation_unit_of_core
                .get()
                .union_find_needed
                .set(true);
        }
        second_info.remove_contact_point(contact_point);
        if second_info.contact_point_count() == 0 {
            second_core.delete_friction_info(&second_info);
            self.remove_core_from_system(&second_core);
            second_core
                .simulation_unit_of_core
                .get()
                .union_find_needed
                .set(true);
        }

        contact_point.delete();
    }

    pub fn apply_real_friction(&self, simulation_event: &SimulationEvent) {
        self.calculate_friction_forces(simulation_event);
        self.ease_friction_forces();
    }

    pub fn merge_friction_system(&self, second_system: &Rc<FrictionSystem>) {
        let first_system = self.rc();

        let mut contact_point = second_system.first_contact_point.get();

        while let Some(current_contact_point) = contact_point {
            let next_contact_point = second_system.get_next_contact_point(&current_contact_point);
            second_system.remove_contact_from_system(&current_contact_point);
            second_system.contact_removed_update_pair_info(&current_contact_point);
            first_system.add_contact_to_system(&current_contact_point);
            first_system.contact_added_update_pair_info(&current_contact_point);
            contact_point = next_contact_point;
        }

        let core_count = second_system.cores_of_friction_system.borrow().len();

        for core_index in (0..core_count).rev() {
            let core = second_system.cores_of_friction_system.borrow()[core_index].clone();
            let second_system_info = core.require_friction_info(second_system);
            let first_system_info = core.get_friction_info(&first_system);
            if let Some(first_system_info) = first_system_info {
                let spring_count = second_system_info.friction_springs.borrow().len();
                for spring_index in (0..spring_count).rev() {
                    let contact_point =
                        second_system_info.friction_springs.borrow()[spring_index].clone();
                    first_system_info.add_contact_point(&contact_point);
                    second_system_info.remove_contact_point(&contact_point);
                }
                core.delete_friction_info(&second_system_info);
            } else {
                core.unlink_friction_info(&second_system_info);
                second_system_info.owner_system.set(first_system.clone());
                core.add_friction_info(&second_system_info);
                second_system.remove_core_from_system(&core);
                first_system.add_core_to_system(&core);
            }
        }

        second_system.delete();
    }

    pub fn add_core_pair(&self, pair: &Rc<FrictionCorePair>) {
        self.core_pairs.borrow_mut().push(pair.clone());
    }

    pub fn remove_core_pair(&self, pair: &Rc<FrictionCorePair>) {
        self.core_pairs.borrow_mut().remove_last(pair);
    }

    pub fn get_pair_info_for_cores(
        &self,
        first_core: &Rc<Core>,
        second_core: &Rc<Core>,
    ) -> Option<Rc<FrictionCorePair>> {
        let pair_count = self.core_pairs.borrow().len();
        for pair_index in (0..pair_count).rev() {
            let pair = self.core_pairs.borrow()[pair_index].clone();
            if (pair.cores[0].is(first_core) || pair.cores[1].is(first_core))
                && (pair.cores[0].is(second_core) || pair.cores[1].is(second_core))
            {
                return Some(pair);
            }
        }
        None
    }

    pub fn union_find_friction_system(&self) -> Option<Rc<Core>> {
        let friction_system = self;

        let core_count = friction_system.cores_of_friction_system.borrow().len();

        for core_index in (0..core_count).rev() {
            let core = friction_system.cores_of_friction_system.borrow()[core_index].clone();
            core.union_find_parent.set(None);
        }

        let pair_count = friction_system.core_pairs.borrow().len();

        for pair_index in (0..pair_count).rev() {
            let pair = friction_system.core_pairs.borrow()[pair_index].clone();
            let mut first_core = pair.cores[0].get();
            let mut second_core = pair.cores[1].get();
            if first_core.physically_unmovable.get() || second_core.physically_unmovable.get() {
                continue;
            }
            first_core = first_core.union_find_get_father();
            second_core = second_core.union_find_get_father();
            if !Rc::ptr_eq(&first_core, &second_core) {
                second_core.union_find_parent.set(Some(first_core));
            }
        }

        let mut first_father: Option<Rc<Core>> = None;
        let mut second_father: Option<Rc<Core>> = None;

        let core_count = friction_system.cores_of_friction_system.borrow().len();

        for core_index in (0..core_count).rev() {
            let core = friction_system.cores_of_friction_system.borrow()[core_index].clone();
            if !core.physically_unmovable.get() {
                first_father = Some(core.union_find_get_father());
            }
        }

        let core_count = friction_system.cores_of_friction_system.borrow().len();

        for core_index in (0..core_count).rev() {
            let core = friction_system.cores_of_friction_system.borrow()[core_index].clone();
            if core.physically_unmovable.get() {
                continue;
            }
            let test_father = Some(core.union_find_get_father());
            if !same_option(&test_father, &first_father) {
                second_father = test_father;
            }
        }

        second_father
    }

    pub fn split_friction_system(&self, split_father: &Rc<Core>) {
        let friction_system = self.rc();

        let new_system = FrictionSystem::new(&self.environment.get());

        let core_count = friction_system.cores_of_friction_system.borrow().len();

        for core_index in (0..core_count).rev() {
            let core = friction_system.cores_of_friction_system.borrow()[core_index].clone();
            if core.physically_unmovable.get() {
                let friction_info = FrictionInfoForCore::new(&new_system);
                new_system.add_core_to_system(&core);
                core.add_friction_info(&friction_info);
            } else if Rc::ptr_eq(&core.union_find_get_father(), split_father) {
                friction_system.remove_core_from_system(&core);
                new_system.add_core_to_system(&core);
                let friction_info = core.require_friction_info(&friction_system);
                friction_info.owner_system.set(new_system.clone());
            }
        }

        let pair_count = friction_system.core_pairs.borrow().len();

        for pair_index in (0..pair_count).rev() {
            let pair = friction_system.core_pairs.borrow()[pair_index].clone();
            let mut identifying_core = pair.cores[0].get();
            let mut other_core = pair.cores[1].get();
            let mut old_system_info: Option<Rc<FrictionInfoForCore>> = None;
            let mut new_system_info: Option<Rc<FrictionInfoForCore>> = None;
            if identifying_core.physically_unmovable.get() {
                std::mem::swap(&mut other_core, &mut identifying_core);
            }
            if other_core.physically_unmovable.get() {
                old_system_info = other_core.get_friction_info(&friction_system);
                new_system_info = other_core.get_friction_info(&new_system);
            }

            if Rc::ptr_eq(&identifying_core.union_find_get_father(), split_father) {
                friction_system.remove_core_pair(&pair);
                new_system.add_core_pair(&pair);
                let contact_count = pair.contact_points.borrow().len();
                for contact_index in (0..contact_count).rev() {
                    let contact_point = pair.contact_points.borrow()[contact_index].clone();
                    let mut found_mine = false;
                    let mut system_contact_point = friction_system.first_contact_point.get();
                    while let Some(current_system_contact_point) = system_contact_point {
                        if Rc::ptr_eq(&current_system_contact_point, &contact_point) {
                            found_mine = true;
                        }
                        system_contact_point =
                            friction_system.get_next_contact_point(&current_system_contact_point);
                    }
                    if !found_mine {
                        unreachable!();
                    }
                    friction_system.remove_contact_from_system(&contact_point);
                    new_system.add_contact_to_system(&contact_point);
                    if let Some(old_system_info) = &old_system_info {
                        old_system_info.remove_contact_point(&contact_point);
                        debug_assert!(new_system_info.is_some());
                        new_system_info
                            .as_ref()
                            .unwrap()
                            .add_contact_point(&contact_point);
                    }
                }
            }
        }

        let core_count = friction_system.cores_of_friction_system.borrow().len();

        for core_index in (0..core_count).rev() {
            let core = friction_system.cores_of_friction_system.borrow()[core_index].clone();
            if core.physically_unmovable.get() {
                let new_system_info = core.require_friction_info(&new_system);
                let old_system_info = core.require_friction_info(&friction_system);
                if new_system_info.contact_point_count() == 0 {
                    core.delete_friction_info(&new_system_info);
                    new_system.remove_core_from_system(&core);
                }
                if old_system_info.contact_point_count() == 0 {
                    core.delete_friction_info(&old_system_info);
                    friction_system.remove_core_from_system(&core);
                }
            }
        }

        if new_system.core_count.get() < 2 {
            let core = new_system.cores_of_friction_system.borrow()[0].clone();
            core.delete_friction_info(&core.require_friction_info(&new_system));
            new_system.delete();
            return;
        }
        if friction_system.core_count.get() < 2 {
            let core = friction_system.cores_of_friction_system.borrow()[0].clone();
            core.delete_friction_info(&core.require_friction_info(&friction_system));
            friction_system.delete();
            return;
        }
        let next_split_father = friction_system.union_find_friction_system();
        if let Some(next_split_father) = next_split_father {
            friction_system.split_friction_system(&next_split_father);
        }
    }

    pub fn remove_energy_gained_by_real_friction(&self) {
        let pair_count = self.core_pairs.borrow().len();
        for pair_index in (0..pair_count).rev() {
            let pair = self.core_pairs.borrow()[pair_index].clone();
            pair.remove_energy_gained_by_real_friction();
        }
    }

    pub fn clear_integrated_anti_energy(&self) {
        let pair_count = self.core_pairs.borrow().len();
        for pair_index in (0..pair_count).rev() {
            let pair = self.core_pairs.borrow()[pair_index].clone();
            pair.integrated_anti_energy.set(0.0);
        }
    }

    pub fn find_pair_of_cores(
        &self,
        first_core: &Rc<Core>,
        second_core: &Rc<Core>,
    ) -> Option<Rc<FrictionCorePair>> {
        let pair_count = self.core_pairs.borrow().len();
        for pair_index in (0..pair_count).rev() {
            let pair = self.core_pairs.borrow()[pair_index].clone();
            if (pair.cores[0].is(first_core) && pair.cores[1].is(second_core))
                || (pair.cores[0].is(second_core) && pair.cores[1].is(first_core))
            {
                return Some(pair);
            }
        }
        None
    }
}

impl IController for FrictionSystem {
    fn core_is_going_to_be_deleted_event(&self, _core: &Rc<Core>) {}

    fn get_associated_controlled_cores(&self) -> Rc<RefCell<Vec<Rc<Core>>>> {
        self.movable_cores_of_friction_system.clone()
    }

    fn do_simulation_controller(
        &self,
        simulation_event: &SimulationEvent,
        _core_list: &Rc<RefCell<Vec<Rc<Core>>>>,
    ) {
        if self.contact_point_count.get() <= 1 {
            let contact_point = self.first_contact_point.get();
            debug_assert!(contact_point.is_some());
            let contact_point = contact_point.unwrap();

            let max_local_spring_length = contact_point.get_possible_friction_slide_way()
                * simulation_event.delta_time
                * simulation_event.delta_time;

            contact_point.clip_pretension(max_local_spring_length);

            contact_point.apply_friction_local_constraint2d(simulation_event);

            return;
        }
        self.apply_real_friction(simulation_event);
    }

    fn get_controller_priority(&self) -> ControllerPriority {
        ControllerPriority::DynamicFriction
    }
}

impl IDependentController for FrictionSystem {}

impl HashStoreKey for Rc<FrictionSystem> {}
