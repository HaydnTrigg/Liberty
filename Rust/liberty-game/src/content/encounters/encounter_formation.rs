use crate::common::IdString;
use crate::common::NicknameId;
use crate::common::ObjectId;
use crate::common::ReputationGroupId;
use crate::common::WeightedVector;
use crate::content::ArrivalMethod;
use crate::content::FormationShip;
use crate::content::encounters::FormationFeeling;
use crate::content::encounters::RerollFrequency;
use crate::content::meta_behaviors::MetaBehaviorBase;
use crate::content::meta_behaviors::MetaBehaviorType;
use indexmap::IndexSet;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct EncounterFormation {
    pub this: Weak<Self>,
    pub has_feeling_to_formation: Cell<bool>,
    pub reroll: Cell<RerollFrequency>,
    pub feeling: Cell<FormationFeeling>,
    pub target_formation_index: Cell<i32>,
    pub factions: Rc<WeightedVector<ReputationGroupId>>,
    pub faction: Cell<ReputationGroupId>,
    pub ships: RefCell<Vec<Rc<FormationShip>>>,
    pub formation: Cell<IdString>,
    pub formation_by_class: Cell<IdString>,
    pub behavior: Cell<MetaBehaviorType>,
    pub arrival: RefCell<IndexSet<ArrivalMethod>>,
    pub creation_distance: Cell<f64>,
    pub spawned: RefCell<Vec<ObjectId>>,
    pub times_to_create: Cell<i32>,
    pub allow_simultaneous: Cell<bool>,
    pub created_since_reroll: Cell<i32>,
    pub longevity: Cell<i32>,
}

const ALL_ARRIVAL_METHODS: [ArrivalMethod; 9] = [
    ArrivalMethod::None,
    ArrivalMethod::TradeLane,
    ArrivalMethod::Object,
    ArrivalMethod::DockingRing,
    ArrivalMethod::JumpGate,
    ArrivalMethod::Station,
    ArrivalMethod::Capital,
    ArrivalMethod::Cruise,
    ArrivalMethod::Buzz,
];

impl EncounterFormation {
    const DEFAULT_LONGEVITY: i32 = 24;
    fn new_default() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            has_feeling_to_formation: Cell::new(false),
            reroll: Cell::new(RerollFrequency::default()),
            feeling: Cell::new(FormationFeeling::default()),
            target_formation_index: Cell::new(0),
            factions: WeightedVector::new(),
            faction: Cell::new(ReputationGroupId::default()),
            ships: RefCell::new(Vec::new()),
            formation: Cell::new(IdString::new()),
            formation_by_class: Cell::new(IdString::new()),
            behavior: Cell::new(MetaBehaviorType::default()),
            arrival: RefCell::new(IndexSet::new()),
            creation_distance: Cell::new(0.0),
            spawned: RefCell::new(Vec::new()),
            times_to_create: Cell::new(0),
            allow_simultaneous: Cell::new(false),
            created_since_reroll: Cell::new(0),
            longevity: Cell::new(0),
        })
    }
    fn new(other: &Rc<EncounterFormation>) -> Rc<Self> {
        let formation = Self::new_default();
        formation.copy_from(other);
        formation
    }
    pub fn new_ini(ini: &mut IniReader) -> Rc<Self> {
        let formation = Self::new_default();
        formation.reroll.set(RerollFrequency::Every);
        formation.feeling.set(FormationFeeling::Any);
        formation.target_formation_index.set(-1);
        formation.faction.set(ReputationGroupId::none());
        formation.creation_distance.set(1500.0);
        formation.times_to_create.set(-1);
        formation.allow_simultaneous.set(true);
        formation.longevity.set(Self::DEFAULT_LONGEVITY);
        formation.arrival.borrow_mut().extend(ALL_ARRIVAL_METHODS);
        formation.read(ini);
        formation
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {}
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn duplicate(&self) -> Rc<EncounterFormation> {
        EncounterFormation::new(&self.rc())
    }
    pub fn copy_from(&self, other: &Rc<EncounterFormation>) {
        self.has_feeling_to_formation
            .set(other.has_feeling_to_formation.get());
        self.reroll.set(other.reroll.get());
        self.feeling.set(other.feeling.get());
        self.target_formation_index
            .set(other.target_formation_index.get());
        self.factions.copy_from(&other.factions);
        self.faction.set(other.faction.get());
        let ships: Vec<Rc<FormationShip>> = other
            .ships
            .borrow()
            .iter()
            .map(|ship| FormationShip::duplicate(ship))
            .collect();
        self.ships.borrow_mut().clear();
        self.ships.borrow_mut().extend(ships);
        self.formation.set(other.formation.get());
        self.formation_by_class.set(other.formation_by_class.get());
        self.behavior.set(other.behavior.get());
        let arrival = other.arrival.borrow().clone();
        self.arrival.borrow_mut().clear();
        self.arrival.borrow_mut().extend(arrival);
        self.creation_distance.set(other.creation_distance.get());
        let spawned = other.spawned.borrow().clone();
        self.spawned.borrow_mut().clear();
        self.spawned.borrow_mut().extend(spawned);
        self.times_to_create.set(other.times_to_create.get());
        self.allow_simultaneous.set(other.allow_simultaneous.get());
        self.created_since_reroll
            .set(other.created_since_reroll.get());
        self.longevity.set(other.longevity.get());
    }
    pub fn read_feeling(&self, ini: &mut IniReader) {
        self.target_formation_index.set(-1);
        if ini.is_value("group_reroll_frequency") {
            let value = ini.get_string(0);
            if value == "synch" {
                self.reroll.set(RerollFrequency::Synch);
            } else if value == "every" {
                self.reroll.set(RerollFrequency::Every);
            } else if value == "once" {
                self.reroll.set(RerollFrequency::Once);
            }
        } else if ini.is_value("feeling_to_formation") {
            self.has_feeling_to_formation.set(true);
            let value = ini.get_string(0);
            if value == "friendly" {
                self.feeling.set(FormationFeeling::Friendly);
            } else if value == "hostile" {
                self.feeling.set(FormationFeeling::Hostile);
            } else if value == "same" {
                self.feeling.set(FormationFeeling::Same);
            } else if value == "any" {
                self.feeling.set(FormationFeeling::Any);
            }
            self.reroll.set(RerollFrequency::Every);
            self.target_formation_index.set(ini.get_int(1));
        }
    }
    pub fn read(&self, ini: &mut IniReader) {
        while ini.read_value() {
            if ini.is_value("ship_by_class") {
                let ship = FormationShip::new();
                ship.min_count.set(ini.get_int(0));
                ship.max_count.set(ini.get_int(1));
                ship.classes
                    .add_unique(&NicknameId::create(Some(&ini.get_string(2))));
                if !ini.is_empty(3) {
                    ship.difficulty.set(ini.get_int(3));
                }
                self.ships.borrow_mut().push(ship);
            } else if ini.is_value("ship_by_npc_arch") {
                let ship = FormationShip::new();
                ship.min_count.set(ini.get_int(0));
                ship.max_count.set(ini.get_int(1));
                ship.npc_ship_archetype
                    .set(IdString::from(ini.get_string(2).as_str()));
                self.ships.borrow_mut().push(ship);
            } else if ini.is_value("make_class") {
                let last = self.ships.borrow().last().cloned();
                if let Some(ship) = last {
                    let mut value_index = 0;
                    while !ini.is_empty(value_index) {
                        ship.make_class
                            .add_unique(&NicknameId::create(Some(&ini.get_string(value_index))));
                        value_index += 1;
                    }
                }
            } else if ini.is_value("pilot") {
            } else if ini.is_value("pilot_job") {
                let last = self.ships.borrow().last().cloned();
                if let Some(ship) = last {
                    ship.pilot.set(IdString::from(ini.value().as_str()));
                }
            } else if ini.is_value("formation") {
                if self.formation.get().is_empty() && self.formation_by_class.get().is_empty() {
                    self.formation.set(IdString::from(ini.value().as_str()));
                }
            } else if ini.is_value("formation_by_class") {
                if self.formation_by_class.get().is_empty() && self.formation.get().is_empty() {
                    self.formation_by_class
                        .set(IdString::from(ini.value().as_str()));
                }
            } else if ini.is_value("behavior") {
                self.behavior
                    .set(MetaBehaviorBase::get_type_by_name(&ini.value()));
            } else if ini.is_value("arrival") {
                self.read_arrival(ini);
            } else if ini.is_value("longevity") {
                self.longevity.set(ini.get_int(0));
            } else if ini.is_value("allow_simultaneous_creation") {
                let value = ini.value();
                if value == "yes" || value == "true" {
                    self.allow_simultaneous.set(true);
                } else if value == "no" || value == "false" {
                    self.allow_simultaneous.set(false);
                }
            } else if ini.is_value("zone_creation_distance") {
                self.creation_distance.set(ini.get_int(0) as f64);
            } else if ini.is_value("times_to_create") {
                let value = ini.value();
                if value == "infinite" {
                    self.times_to_create.set(-1);
                } else {
                    self.times_to_create.set(ini.get_int(0));
                }
            } else if (ini.is_value("feeling_to_local")
                || ini.is_value("feeling_to_group")
                || ini.is_value("feeling_to_formation")
                || ini.is_value("explicit_group"))
                && !self.has_feeling_to_formation.get()
            {
                self.read_feeling(ini);
            }
        }
    }
    pub fn read_arrival(&self, ini: &mut IniReader) {
        self.arrival.borrow_mut().clear();
        let mut value_index = 0;
        while !ini.is_empty(value_index) {
            let value = ini.get_string(value_index);
            let enabled = !value.starts_with('-');
            let name = if enabled { value.as_str() } else { &value[1..] };
            let named: &[ArrivalMethod] = match name.to_lowercase().as_str() {
                "all" => &ALL_ARRIVAL_METHODS[1..],
                "tradelane" => &[ArrivalMethod::TradeLane],
                "object_all" => &[
                    ArrivalMethod::DockingRing,
                    ArrivalMethod::JumpGate,
                    ArrivalMethod::Station,
                    ArrivalMethod::Capital,
                ],
                "object_docking_ring" => &[ArrivalMethod::DockingRing],
                "object_capital" => &[ArrivalMethod::Capital],
                "object_jump_gate" => &[ArrivalMethod::JumpGate],
                "object_station" => &[ArrivalMethod::Station],
                "cruise" => &[ArrivalMethod::Cruise],
                "buzz" => &[ArrivalMethod::Buzz],
                _ => &[],
            };
            let mut arrival = self.arrival.borrow_mut();
            if enabled {
                arrival.extend(named.iter().copied());
            } else {
                for method in named {
                    arrival.shift_remove(method);
                }
            }
            drop(arrival);
            value_index += 1;
        }
    }
}
