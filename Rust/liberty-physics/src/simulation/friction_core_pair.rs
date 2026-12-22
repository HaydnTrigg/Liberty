use std::cell::{Cell, RefCell};
use std::rc::{Rc, Weak};

use crate::controllers::*;
use crate::simulation::*;
use crate::utility::*;

pub struct FrictionCorePair {
    this: Weak<FrictionCorePair>,
    pub contact_points: RefCell<Vec<Rc<ContactPoint>>>,
    pub next_ease_psi_number: Cell<i32>,
    pub last_impact_time: Cell<PhysicsTime>,
    pub integrated_anti_energy: Cell<f32>,
    pub cores: [Link<Core>; 2],
}

impl FrictionCorePair {
    pub const MAX_ENERGY_DESTROY_FRACTION: f32 = 0.1;

    pub fn new() -> Rc<FrictionCorePair> {
        let pair = Rc::new_cyclic(|this| FrictionCorePair {
            this: this.clone(),
            contact_points: RefCell::new(Vec::new()),
            next_ease_psi_number: Cell::new(0),
            last_impact_time: Cell::new(PhysicsTime::default()),
            integrated_anti_energy: Cell::new(0.0),
            cores: [Link::empty(), Link::empty()],
        });
        pair.last_impact_time.set(PhysicsTime::from(-1000.0f32));
        pair.integrated_anti_energy.set(0.0);
        pair.next_ease_psi_number.set(1);
        pair
    }

    pub fn rc(&self) -> Rc<FrictionCorePair> {
        self.this.upgrade().unwrap()
    }

    pub fn get_sum_slide_way(&self, simulation_event: &SimulationEvent) -> f32 {
        let mut sum = 0.0f32;
        let mut contact_index = self.contact_points.borrow().len() as i32 - 1;
        while contact_index >= 0 {
            let contact_point = self.contact_points.borrow()[contact_index as usize].clone();
            sum += contact_point.get_possible_friction_slide_way();
            contact_index -= 1;
        }
        sum * simulation_event.delta_time * simulation_event.delta_time
    }

    pub fn calculate_friction_forces(&self, simulation_event: &SimulationEvent) {
        let max_local_spring_length = self.get_sum_slide_way(simulation_event);

        let mut sum_delta_energy = 0.0f32;

        let mut contact_index = self.contact_points.borrow().len() as i32 - 1;
        while contact_index >= 0 {
            let contact_point = self.contact_points.borrow()[contact_index as usize].clone();
            contact_point.clip_pretension(max_local_spring_length);

            sum_delta_energy += contact_point.apply_friction_local_constraint2d(simulation_event);
            contact_index -= 1;
        }

        if sum_delta_energy > 0.0 {
            self.integrated_anti_energy
                .set(self.integrated_anti_energy.get() + sum_delta_energy);
        }
    }

    pub fn contact_point_count(&self) -> i32 {
        self.contact_points.borrow().len() as i32
    }

    pub fn add_contact_point(&self, contact_point: &Rc<ContactPoint>) {
        self.contact_points.borrow_mut().push(contact_point.clone());
    }

    pub fn remove_contact_point(&self, contact_point: &Rc<ContactPoint>) {
        self.contact_points.borrow_mut().remove_last(contact_point);
    }

    pub fn check_all_contact_points_valid(&self, friction_system: &Rc<FrictionSystem>) -> i32 {
        let mut total_number_remaining = self.contact_points.borrow().len() as i32;
        let mut contact_index = self.contact_points.borrow().len() as i32 - 1;
        while contact_index >= 0 {
            let contact_point = self.contact_points.borrow()[contact_index as usize].clone();
            contact_point.recalculate_friction_values();
            let info = contact_point.contact_info();
            contact_point.read_materials_for_contact_situation(&info);

            if info.friction_is_broken.get() {
                total_number_remaining -= 1;
                friction_system.delete_contact_point(&contact_point);
            }
            contact_index -= 1;
        }

        total_number_remaining
    }

    pub fn remove_energy_gained_by_real_friction(&self) {
        self.integrated_anti_energy.set(
            self.integrated_anti_energy.get()
                * self.cores[0]
                    .get()
                    .environment
                    .get()
                    .integrated_energy_damp
                    .get(),
        );
        if self.integrated_anti_energy.get() < 0.0 {
            return;
        }

        let destroyed_energy = self.destroy_mutual_energy(self.integrated_anti_energy.get());
        self.integrated_anti_energy
            .set(self.integrated_anti_energy.get() - destroyed_energy);
    }

    fn destroy_mutual_energy(&self, mut energy_to_destroy: f32) -> f32 {
        let mut mutual_energizer = MutualEnergizer::new();
        mutual_energizer.initialize_mutual_energizer(&self.cores[0].get(), &self.cores[1].get());

        mutual_energizer.calculate_energy_potential_whole();
        let max_energy_to_destroy =
            Self::MAX_ENERGY_DESTROY_FRACTION * mutual_energizer.whole_mutual_energy;
        if energy_to_destroy > max_energy_to_destroy {
            energy_to_destroy = max_energy_to_destroy;
        }
        if mutual_energizer.whole_mutual_energy < NumericLimits::DOUBLE_EPSILON {
            return 0.0;
        }
        let fraction_to_destroy = energy_to_destroy / mutual_energizer.whole_mutual_energy;

        mutual_energizer.destroy_energy_fraction(fraction_to_destroy);
        energy_to_destroy
    }
}
