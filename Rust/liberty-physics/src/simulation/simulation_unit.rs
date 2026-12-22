use std::cell::{Cell, RefCell};
use std::rc::{Rc, Weak};

use crate::controllers::*;
use crate::simulation::*;
use crate::utility::*;

pub struct SimulationUnit {
    this: Weak<SimulationUnit>,
    pub movement_type: Cell<MovementType>,
    pub union_find_needed: Cell<bool>,
    pub has_fast_objects: Cell<bool>,
    pub just_slowed_down: Cell<bool>,
    pub previous_unit: OptWeakLink<SimulationUnit>,
    pub next_unit: OptLink<SimulationUnit>,
    pub cores: RefCell<Vec<Rc<Core>>>,
    pub controller_cores: RefCell<Vec<SimulationUnitControllerCoreList>>,
}

impl SimulationUnit {
    pub fn new() -> Rc<SimulationUnit> {
        Rc::new_cyclic(|this| SimulationUnit {
            this: this.clone(),
            movement_type: Cell::new(MovementType::NotSimulated),
            union_find_needed: Cell::new(false),
            has_fast_objects: Cell::new(false),
            just_slowed_down: Cell::new(false),
            previous_unit: OptWeakLink::none(),
            next_unit: OptLink::none(),
            cores: RefCell::new(Vec::with_capacity(2)),
            controller_cores: RefCell::new(Vec::new()),
        })
    }

    pub fn rc(&self) -> Rc<SimulationUnit> {
        self.this.upgrade().unwrap()
    }

    fn core_at(&self, core_index: i32) -> Rc<Core> {
        self.cores.borrow()[core_index as usize].clone()
    }

    fn controller_at(&self, controller_index: i32) -> Rc<dyn IController> {
        self.controller_cores.borrow()[controller_index as usize]
            .controller
            .clone()
    }

    pub fn ensure_in_simulation(&self) {
        if self.movement_type.get() >= MovementType::NotSimulated {
            let environment = self.core_at(0).environment.get();
            self.revive_for_simulation(&environment);
        } else {
            self.ensure_cores_movement();
        }
    }

    pub fn calculate_redundants(&self) {
        let mut core_index = self.cores.borrow().len() as i32 - 1;
        while core_index >= 0 {
            let core = self.core_at(core_index);

            let mut controller_index = core.controllers_of_core.borrow().len() as i32 - 1;
            while controller_index >= 0 {
                let controller =
                    core.controllers_of_core.borrow()[controller_index as usize].clone();
                if !self.is_controller_known(&controller) {
                    self.add_controller(&controller);
                }
                self.add_controlled_core_for_controller(&controller, &core);
                controller_index -= 1;
            }
            core_index -= 1;
        }
        self.sort_controllers();
    }

    pub fn is_controller_known(&self, controller: &Rc<dyn IController>) -> bool {
        let mut controller_index = self.controller_cores.borrow().len() as i32 - 1;
        while controller_index >= 0 {
            if same(&self.controller_at(controller_index), controller) {
                return true;
            }
            controller_index -= 1;
        }
        false
    }

    pub fn add_controlled_core_for_controller(
        &self,
        controller: &Rc<dyn IController>,
        core: &Rc<Core>,
    ) {
        let mut controller_index = self.controller_cores.borrow().len() as i32 - 1;
        while controller_index >= 0 {
            if same(&self.controller_at(controller_index), controller) {
                break;
            }
            controller_index -= 1;
        }
        let cores_controlled_by = self.controller_cores.borrow()[controller_index as usize]
            .cores_controlled_by
            .clone();
        cores_controlled_by.borrow_mut().push(core.clone());
    }

    pub fn add_controller(&self, new_controller: &Rc<dyn IController>) {
        let controller_core_list = SimulationUnitControllerCoreList::new(new_controller);
        self.controller_cores
            .borrow_mut()
            .push(controller_core_list);
    }

    pub fn split(&self, split_root: &Rc<Core>) {
        let mut core: Rc<Core>;
        let mut next_split_root: Option<Rc<Core>> = None;
        let mut next_split_necessary = false;
        let new_unit = SimulationUnit::new();
        new_unit.movement_type.set(MovementType::Moving);
        let units_manager: Rc<SimulationUnitsManager> = split_root
            .environment
            .get()
            .simulation_units_manager
            .clone();
        units_manager.add_unit_to_manager(&new_unit);

        let mut core_index: i32;
        core_index = 0;
        while core_index < self.cores.borrow().len() as i32 {
            core = self.core_at(core_index);
            let core_root = core.union_find_get_father();
            if !same(&core_root, split_root) {
                if let Some(next_split_root) = &next_split_root {
                    if !same(&core_root, next_split_root) {
                        next_split_necessary = true;
                    }
                } else {
                    next_split_root = Some(core_root);
                }
            } else {
                self.cores.borrow_mut().remove(core_index as usize);
                core_index -= 1;
                new_unit.cores.borrow_mut().push(core.clone());
                core.simulation_unit_of_core.set(new_unit.clone());
            }
            core_index += 1;
        }

        new_unit.calculate_redundants();
        if next_split_necessary {
            debug_assert!(next_split_root.is_some());
            self.split(&next_split_root.unwrap());
        }
    }

    pub fn perform_test_and_split(&self) {
        let split_root = self.find_second_system_root();
        if let Some(split_root) = split_root {
            self.clear_redundants();
            self.split(&split_root);
            self.calculate_redundants();
        }
    }

    pub fn find_second_system_root(&self) -> Option<Rc<Core>> {
        let mut core_index = self.cores.borrow().len() as i32 - 1;
        while core_index >= 0 {
            self.core_at(core_index).union_find_parent.set(None);
            core_index -= 1;
        }

        let mut controller_index = self.controller_cores.borrow().len() as i32 - 1;
        while controller_index >= 0 {
            let controller = self.controller_at(controller_index);
            let controlled_cores: Rc<RefCell<Vec<Rc<Core>>>> =
                controller.get_associated_controlled_cores();
            let mut core_index = controlled_cores.borrow().len() as i32 - 1;
            if core_index >= 0 {
                let first_controlled_core = controlled_cores.borrow()[0].clone();
                let root = first_controlled_core.union_find_get_father();
                while core_index >= 0 {
                    let controlled_core = controlled_cores.borrow()[core_index as usize].clone();
                    let core_root = controlled_core.union_find_get_father();
                    if !same(&root, &core_root) {
                        core_root.union_find_parent.set(Some(root.clone()));
                    }
                    core_index -= 1;
                }
            }
            controller_index -= 1;
        }

        let first_root = self.core_at(0).union_find_get_father();

        let mut core_index = 0;
        while core_index < self.cores.borrow().len() as i32 {
            let unit_core = self.core_at(core_index);
            let core_root = unit_core.union_find_get_father();
            if !same(&core_root, &first_root) {
                return Some(core_root);
            }
            core_index += 1;
        }
        None
    }

    pub fn clear_redundants(&self) {
        self.controller_cores.borrow_mut().clear();
    }

    pub fn absorb_cores(&self, second_unit: &Rc<SimulationUnit>) {
        let mut environment: Option<Rc<PhysicsEnvironment>> = None;
        let mut core_index: i32;
        core_index = 0;
        while core_index < second_unit.cores.borrow().len() as i32 {
            let core = second_unit.core_at(core_index);
            self.add_core(&core);
            environment = Some(core.environment.get());
            core.simulation_unit_of_core.set(self.rc());
            core_index += 1;
        }

        debug_assert!(environment.is_some());
        environment
            .unwrap()
            .simulation_units_manager
            .remove_unit_from_manager(second_unit);
    }

    pub fn fuse_with(&self, second_unit: &Rc<SimulationUnit>) {
        self.clear_redundants();

        self.absorb_cores(second_unit);

        self.calculate_redundants();
    }

    pub fn get_controller_index(&self, controller: &Rc<dyn IController>) -> i32 {
        let mut controller_index: i32;
        controller_index = self.controller_cores.borrow().len() as i32 - 1;
        while controller_index >= 0 {
            if same(&self.controller_at(controller_index), controller) {
                break;
            }
            controller_index -= 1;
        }
        controller_index
    }

    pub fn remove_core(&self, removed_core: &Rc<Core>) {
        self.remove_core_from_list(removed_core);
        let mut core_controller_index: i32;
        core_controller_index = removed_core.controllers_of_core.borrow().len() as i32 - 1;
        while core_controller_index >= 0 {
            let controller =
                removed_core.controllers_of_core.borrow()[core_controller_index as usize].clone();
            let controller_index = self.get_controller_index(&controller);
            let controller_core_list =
                self.controller_cores.borrow()[controller_index as usize].clone();
            controller_core_list
                .cores_controlled_by
                .borrow_mut()
                .remove_last(removed_core);
            if controller_core_list.cores_controlled_by.borrow().is_empty() {
                self.remove_controller(&controller);
            }
            core_controller_index -= 1;
        }
        if self.cores.borrow().is_empty() {
            removed_core
                .environment
                .get()
                .simulation_units_manager
                .remove_unit_from_manager(self);
            self.delete();
        }
    }

    pub fn delete(&self) {
        self.clear_redundants();
    }

    pub fn remove_controller(&self, controller: &Rc<dyn IController>) {
        let controller_index = self.get_controller_index(controller);

        self.controller_cores
            .borrow_mut()
            .remove(controller_index as usize);
    }

    pub fn add_core(&self, core: &Rc<Core>) {
        self.cores.borrow_mut().push(core.clone());
    }

    pub fn remove_core_from_list(&self, core: &Rc<Core>) {
        self.cores.borrow_mut().remove_last(core);
    }

    pub fn add_controller_of_core(&self, core: &Rc<Core>, controller: &Rc<dyn IController>) {
        if !self.is_controller_known(controller) {
            self.add_controller(controller);
        }
        self.add_controlled_core_for_controller(controller, core);
        self.sort_controllers();
    }

    pub fn remove_controller_of_core(&self, core: &Rc<Core>, controller: &Rc<dyn IController>) {
        let controller_index = self.get_controller_index(controller);
        let controller_core_list =
            self.controller_cores.borrow()[controller_index as usize].clone();
        controller_core_list
            .cores_controlled_by
            .borrow_mut()
            .remove_last(core);
        if controller_core_list.cores_controlled_by.borrow().len() as i32 <= 0 {
            self.controller_cores
                .borrow_mut()
                .remove(controller_index as usize);
        }
    }

    pub fn sort_controllers(&self) {
        let controller_count = self.controller_cores.borrow().len() as i32;

        let mut first_index = 0;
        loop {
            let second_index = first_index + 1;
            if second_index >= controller_count {
                break;
            }
            let second_priority = self.controller_at(second_index).get_controller_priority();
            if self.controller_at(first_index).get_controller_priority() > second_priority {
                self.swap_controllers(first_index, second_index);
                let mut insert_index = first_index;
                while (insert_index > 0)
                    && (self
                        .controller_at(insert_index - 1)
                        .get_controller_priority()
                        > second_priority)
                {
                    self.swap_controllers(insert_index - 1, insert_index);
                    insert_index -= 1;
                }
            }
            first_index = second_index;
        }
    }

    pub fn swap_controllers(&self, first_index: i32, second_index: i32) {
        self.controller_cores
            .borrow_mut()
            .swap_elements(first_index, second_index);
    }

    pub fn revive_for_simulation(&self, environment: &Rc<PhysicsEnvironment>) {
        let mut revive_all_cores: bool;
        loop {
            revive_all_cores = false;
            let mut core_index = self.cores.borrow().len() as i32 - 1;
            while core_index >= 0 {
                let core = self.core_at(core_index);
                if core.movement_state.get() >= MovementType::NotSimulated {
                    let friction_system_was_grown: bool = core.revive_simulation_core();
                    if friction_system_was_grown {
                        revive_all_cores = true;
                        break;
                    }
                }
                core_index -= 1;
            }
            if !revive_all_cores {
                break;
            }
        }

        if self.movement_type.get() == MovementType::NotSimulated {
            environment
                .simulation_units_manager
                .remove_unit_from_manager(self);
            self.movement_type.set(MovementType::Moving);
            environment
                .simulation_units_manager
                .add_unit_to_manager(&self.rc());
        }
    }

    pub fn ensure_cores_movement(&self) {
        let mut core: Rc<Core>;
        let mut core_index: i32;
        core_index = self.cores.borrow().len() as i32 - 1;
        while core_index >= 0 {
            core = self.core_at(core_index);
            core.reset_freeze_check_values();
            core_index -= 1;
        }
    }

    pub fn clear_movement_check_values(&self) {
        let mut core_index = self.cores.borrow().len() as i32 - 1;
        while core_index >= 0 {
            let core = self.core_at(core_index);
            core.reset_freeze_check_values();
            core_index -= 1;
        }
    }

    pub fn do_union_find(&self) {
        self.clear_redundants();
        self.calculate_redundants();
        self.perform_test_and_split();
        self.union_find_needed.set(false);
    }

    pub fn calculate_movement_state(&self, environment: &Rc<PhysicsEnvironment>) -> bool {
        let mut all_calm = true;
        let current_time = environment.current_time.get();
        let mut core_index = self.cores.borrow().len() as i32 - 1;
        while core_index >= 0 {
            let core = self.core_at(core_index);
            core.movement_state
                .set(core.calculate_movement_state(current_time));
            all_calm &= core.movement_state.get() == MovementType::Calm;
            core_index -= 1;
        }
        if all_calm {
            let mut core_index = self.cores.borrow().len() as i32 - 1;
            while core_index >= 0 {
                let core = self.core_at(core_index);
                core.freeze_simulation_core();
                core_index -= 1;
            }
            environment
                .simulation_units_manager
                .remove_unit_from_manager(self);
            self.movement_type.set(MovementType::NotSimulated);
            environment
                .simulation_units_manager
                .add_unit_to_manager(&self.rc());
            return true;
        }
        false
    }

    fn initialize_moving_core_for_psi(&self, core: &Core, current_time: &PhysicsTime) {
        let time_since_last_psi = *current_time - core.time_of_last_psi.get();

        let mut world_from_core_last_psi = core.world_from_core_last_psi.get();
        core.rotation_world_from_core_next_psi
            .get()
            .get_rotation_matrix(&mut world_from_core_last_psi);
        world_from_core_last_psi.translation.add_multiple(
            &core.position_world_from_core_last_psi.get(),
            &core.delta_world_from_core_psis.get(),
            time_since_last_psi,
        );
        core.world_from_core_last_psi.set(world_from_core_last_psi);
    }

    pub fn simulate_psi(
        &self,
        simulation_event: &SimulationEvent,
        touched_cores: &mut Vec<Rc<Core>>,
    ) {
        simulation_event.set_simulated_unit(self.rc());
        let controller_count = self.controller_cores.borrow().len() as i32;

        let current_time = simulation_event.environment.current_time.get();

        let mut fast_moving_flag = false;

        let mut fast_moving_margin: f32;

        let mut core_index = self.cores.borrow().len() as i32 - 1;
        while core_index >= 1 {
            let core = self.core_at(core_index);
            self.initialize_moving_core_for_psi(&core, &current_time);

            core.commit_all_async_pushes();
            fast_moving_margin = Core::OBJECT_MOVING_FAST_SPEED * Core::OBJECT_MOVING_FAST_SPEED
                - core.speed.get().squared_length();
            core.temporarily_unmovable.set(false);
            fast_moving_flag |= fast_moving_margin.is_sign_negative();
            core_index -= 1;
        }

        let first_core = self.core_at(0);
        self.initialize_moving_core_for_psi(&first_core, &current_time);
        first_core.commit_all_async_pushes();
        fast_moving_margin = Core::OBJECT_MOVING_FAST_SPEED * Core::OBJECT_MOVING_FAST_SPEED
            - first_core.speed.get().squared_length();
        first_core.temporarily_unmovable.set(false);
        fast_moving_flag |= fast_moving_margin.is_sign_negative();

        let check_movement_state: bool = if fast_moving_flag {
            self.has_fast_objects.set(true);
            simulation_event.environment.must_perform_movement_check()
        } else {
            self.just_slowed_down.set(self.has_fast_objects.get());
            if self.just_slowed_down.get() {
                self.clear_movement_check_values();
            }
            self.has_fast_objects.set(false);
            simulation_event.environment.must_perform_movement_check()
        };

        let mut controller_index = controller_count - 1;
        while controller_index >= 0 {
            let controller = self.controller_at(controller_index);
            let cores_controlled_by = self.controller_cores.borrow()[controller_index as usize]
                .cores_controlled_by
                .clone();
            controller.do_simulation_controller(simulation_event, &cores_controlled_by);
            controller_index -= 1;
        }

        let mut core_index = self.cores.borrow().len() as i32 - 1;
        while core_index >= 0 {
            let core = self.core_at(core_index);
            core.calculate_next_psi_matrix(touched_cores);
            core_index -= 1;
        }

        if check_movement_state {
            self.calculate_movement_state(&simulation_event.environment);
        }

        let mut core_index = self.cores.borrow().len() as i32 - 1;
        while core_index >= 0 {
            let core = self.core_at(core_index);
            let mut object_index = core.objects.borrow().len() as i32 - 1;
            while object_index >= 0 {
                let real_object = core.objects.borrow()[object_index as usize].clone();
                real_object.recalculate_invalid_min_distances_of_object();
                object_index -= 1;
            }
            core_index -= 1;
        }

        if self.union_find_needed.get() {
            self.do_union_find();
        }
    }
}
