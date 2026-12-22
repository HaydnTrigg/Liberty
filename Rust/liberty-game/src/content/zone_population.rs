use crate::GameRandom;
use crate::common::IdString;
use crate::common::NicknameId;
use crate::common::ReputationGroupId;
use crate::common::WeightedVector;
use crate::content::NpcRanges;
use crate::content::SystemZone;
use crate::content::encounters::Encounter;
use crate::content::encounters::EncounterDensity;
use crate::content::space::NpcGroups;
use crate::content::space::SpawnLocation;
use crate::content::systems::SystemInfo;
use crate::server::GameApi;
use crate::server::Reputations;
use liberty_engine::mathematics::Transform;
use liberty_files::ini::IniReader;
use liberty_platform::FloatConversion;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ZonePopulation {
    pub this: Weak<Self>,
    pub density: Cell<u32>,
    pub repopulation_time: Cell<f32>,
    pub populated: Cell<bool>,
    pub trade_lane_attack_weight: Cell<f32>,
    pub density_restrictions: RefCell<Vec<Rc<EncounterDensity>>>,
    pub encounters: Rc<WeightedVector<Rc<Encounter>>>,
    pub population_additive: Cell<bool>,
    pub max_battle_size: Cell<i32>,
    pub relief_time: Cell<f32>,
    pub system: RefCell<Option<Rc<SystemInfo>>>,
}

impl ZonePopulation {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            density: Cell::new(0),
            repopulation_time: Cell::new(10.0),
            populated: Cell::new(false),
            trade_lane_attack_weight: Cell::new(0.0),
            density_restrictions: RefCell::new(Vec::new()),
            encounters: WeightedVector::new(),
            population_additive: Cell::new(true),
            max_battle_size: Cell::new(0),
            relief_time: Cell::new(15.0),
            system: RefCell::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn required_system(&self) -> Rc<SystemInfo> {
        self.system
            .borrow()
            .clone()
            .expect("The zone has no star system.")
    }
    pub fn read(&self, ini: &mut IniReader, system: Rc<SystemInfo>, zone: &Rc<SystemZone>) {
        *self.system.borrow_mut() = Some(system.clone());
        if ini.is_value("encounter") {
            let id = NicknameId::create(Some(&ini.get_string(0)));
            let difficulty = FloatConversion::float_to_int(ini.get_float(1));
            let weight = ini.get_float(2);
            let encounter = Encounter::new();
            system.get_zone_encounter(id, &encounter);
            encounter.zone.set(zone.zone);
            encounter.set_difficulty(difficulty);
            if encounter.factions.base.borrow().is_empty() {
                let factions = WeightedVector::<ReputationGroupId>::new();
                let mut state;
                loop {
                    state = ini.position();
                    if !ini.read_value() {
                        break;
                    }
                    if !ini.is_value("faction") {
                        ini.set_position(state);
                        break;
                    }
                    let mut group = ReputationGroupId::default();
                    Reputations::get_reputation_group(&mut group, Some(&ini.get_string(0)));
                    factions.base.borrow_mut().push((group, ini.get_float(1)));
                }
                encounter.factions.copy_from(&factions);
            }
            self.encounters.base.borrow_mut().push((encounter, weight));
        } else if ini.is_value("density_restriction") {
            let restriction = EncounterDensity::new();
            restriction.most_ships.set(ini.get_int(0));
            restriction
                .ship_class
                .set(IdString::from(ini.get_string(1).as_str()));
            self.density_restrictions.borrow_mut().push(restriction);
        } else if ini.is_value("population_additive") {
            self.population_additive.set(ini.get_bool(0));
        } else if ini.is_value("tradelane_attack") {
            self.trade_lane_attack_weight
                .set((ini.get_float(0) as f64 * 0.01) as f32);
        } else if ini.is_value("max_battle_size") {
            self.max_battle_size.set(ini.get_int(0));
        } else if ini.is_value("relief_time") {
            self.relief_time.set(ini.get_float(0));
            if self.relief_time.get() < 0.0 {
                self.relief_time.set(0.0);
            }
        } else {
            return;
        }
        self.populated.set(true);
    }
    fn encounter_at(&self, index: usize) -> Rc<Encounter> {
        self.encounters.base.borrow()[index].0.clone()
    }
    pub fn spawn(&self, spawn: &Rc<SpawnLocation>, time: f32, scale: f32, density: u32) -> i32 {
        let spawned = self.update_encounters(spawn, time);
        let mut picked = 0;
        if self.check_spawn(spawn.transform.get(), scale, density) {
            let choices = WeightedVector::<i32>::new();
            let mut index = 0;
            while index < self.encounters.base.borrow().len() {
                let weight = self.encounters.base.borrow()[index].1;
                choices.base.borrow_mut().push((index as i32, weight));
                index += 1;
            }
            loop {
                let choice = choices.pick();
                if !(choice != -1 && picked == 0) {
                    break;
                }
                let mut forced = false;
                let encounter =
                    self.encounter_at(choices.base.borrow()[choice as usize].0 as usize);
                let restrictions = self.density_restrictions.borrow().clone();
                picked = encounter.spawn(spawn, &mut forced, &restrictions);
                choices.base.borrow_mut().remove(choice as usize);
            }
        }
        picked + spawned
    }
    pub fn check_spawn(&self, place: Transform, scale: f32, density: u32) -> bool {
        let most = if density == u32::MAX {
            self.density.get()
        } else {
            density
        };
        let count = NpcGroups::count_ships_in_view(
            &self.required_system(),
            place,
            if GameApi::single_player() {
                NpcRanges::DENSITY
            } else {
                NpcRanges::DENSITY_MULTIPLAYER
            },
            NpcRanges::DENSITY_VIEW,
            &[],
        );
        if count as u32 >= most {
            return false;
        }
        let mut chance = (most as f32 * scale - count as f32) * 0.33333334
            / (self.repopulation_time.get() / scale * 0.33333334);
        chance = if chance > 0.0 { chance } else { 0.0 };
        chance = if chance < 1.0 { chance } else { 1.0 };
        GameRandom::chance(chance)
    }
    pub fn spawn_ships(&self, spawn: &Rc<SpawnLocation>, time: f32, most: u32) -> i32 {
        let spawned = self.update_encounters(spawn, time);
        let mut picked = 0;
        let choices = WeightedVector::<u32>::new();
        let mut index = 0;
        while index < self.encounters.base.borrow().len() {
            let weight = self.encounters.base.borrow()[index].1;
            choices.base.borrow_mut().push((index as u32, weight));
            index += 1;
        }
        loop {
            let choice = choices.pick();
            if !(choice != -1 && ((picked + spawned) as u32) < most) {
                break;
            }
            let encounter = self.encounter_at(choices.base.borrow()[choice as usize].0 as usize);
            encounter.update(time);
            let mut forced = false;
            let restrictions = self.density_restrictions.borrow().clone();
            let ships = encounter.spawn(spawn, &mut forced, &restrictions);
            if ships != 0 {
                picked += ships;
            } else {
                choices.base.borrow_mut().remove(choice as usize);
            }
        }
        picked + spawned
    }
    fn update_encounters(&self, spawn: &Rc<SpawnLocation>, time: f32) -> i32 {
        let mut spawned = 0;
        let mut index = 0;
        while index < self.encounters.base.borrow().len() {
            let encounter = self.encounter_at(index);
            if encounter.update(time) {
                let mut forced = true;
                let restrictions = self.density_restrictions.borrow().clone();
                spawned += encounter.spawn(spawn, &mut forced, &restrictions);
                index += 1;
            } else {
                self.encounters.base.borrow_mut().remove(index);
            }
        }
        spawned
    }
    pub fn update_zone_encounters(&self) {
        let encounters = self.encounters.base.borrow().clone();
        for (encounter, _) in encounters {
            if !encounter.update(0.0) {
                return;
            }
        }
    }
}
