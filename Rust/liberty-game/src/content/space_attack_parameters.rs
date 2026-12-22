use crate::common::IdString;
use crate::common::ReputationGroupId;
use crate::content::AttackActivation;
use crate::content::RandomEncounterParameters;
use crate::content::RandomEncounterParametersBase;
use crate::content::ShipClasses;
use crate::content::SystemZone;
use crate::content::players::format_fixed_6;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct SpaceAttackParameters {
    pub this: Weak<Self>,
    pub base: RandomEncounterParametersBase,
    pub activation: Cell<AttackActivation>,
    pub location: Cell<Vector>,
    pub location_radius_squared: Cell<i32>,
    pub time_max: Cell<f32>,
    pub time_min: Cell<f32>,
    pub time: Cell<f32>,
    pub zone: RefCell<Option<Rc<SystemZone>>>,
}

impl SpaceAttackParameters {
    pub const NAME: &str = "SPParams";
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: RandomEncounterParametersBase::new(),
            activation: Cell::new(AttackActivation::default()),
            location: Cell::new(Vector::default()),
            location_radius_squared: Cell::new(2500 * 2500),
            time_max: Cell::new(300.0),
            time_min: Cell::new(180.0),
            time: Cell::new(0.0),
            zone: RefCell::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn required_zone(&self) -> Rc<SystemZone> {
        self.zone.borrow().clone().expect("The attack has no zone.")
    }
}

impl RandomEncounterParameters for SpaceAttackParameters {
    fn random_encounter_parameters_base(&self) -> &RandomEncounterParametersBase {
        &self.base
    }
    fn random_encounter_parameters_rc(&self) -> Rc<dyn RandomEncounterParameters> {
        self.rc()
    }
    fn dump(&self, file: &mut String) {
        file.push_str("encounter_type = SP_Attack\r\n");
        if self.activation.get() == AttackActivation::Time {
            file.push_str(&format!(
                "activation_type = time, {}, {}\r\n",
                format_fixed_6(self.time_min.get()),
                format_fixed_6(self.time_max.get())
            ));
        } else if self.activation.get() == AttackActivation::Location {
            let location = self.location.get();
            file.push_str(&format!(
                "activation_type = location, {}, {}, {}, {}\r\n",
                format_fixed_6(location.x),
                format_fixed_6(location.y),
                format_fixed_6(location.z),
                self.location_radius_squared.get()
            ));
        } else {
            file.push_str(&format!(
                "activation_type = time_cumulative, {}\r\n",
                format_fixed_6(self.time.get())
            ));
        }
        let target_name = self.target_name();
        if !target_name.is_empty() {
            file.push_str(&format!("target_ship_name = {}\r\n", target_name));
        }
        let groups = self.base.groups.base.borrow().clone();
        for (group, _) in &groups {
            file.push_str(&format!(
                "{} = {}, {}, {}, {}",
                "formation",
                group.name.get().get_string(),
                format_fixed_6(group.weight.get()),
                group.min_ships.get(),
                group.max_ships.get()
            ));
            let choices = group.choices.base.borrow().clone();
            for (classes, weight) in &choices {
                let mut ship_class = IdString::new();
                let values = classes.base.borrow().clone();
                ShipClasses::pick(&mut ship_class, &values);
                file.push_str(&format!(", {}, {}", ship_class.id, format_fixed_6(*weight)));
            }
            file.push_str("\r\n");
        }
        if self.base.min_encounters.get() != 0 {
            if self.base.max_encounters.get() == 0 {
                self.base.max_encounters.set(groups.len() as i32);
            }
            file.push_str(&format!(
                "num_forms = {}, {}\r\n",
                self.base.min_encounters.get(),
                self.base.max_encounters.get()
            ));
        }
        let spawns = self.base.spawns.base.borrow().clone();
        for (spawn, _) in spawns {
            file.push_str(&format!(
                "formation_position = {}, {}, {}\r\n",
                format_fixed_6(spawn.x),
                format_fixed_6(spawn.y),
                format_fixed_6(spawn.z)
            ));
        }
        if self.base.faction.get() != ReputationGroupId::none() {
            file.push_str(&format!("attacker_rep = {}\r\n", self.base.faction.get()));
        }
        if self.base.pilot.get().id != 0 {
            file.push_str(&format!("pilot_id = {}\r\n", self.base.pilot.get().id));
        }
    }
}
