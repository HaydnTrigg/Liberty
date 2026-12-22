use crate::GameRandom;
use crate::common::IdString;
use crate::common::NicknameId;
use crate::common::ObjectId;
use crate::common::ReputationGroupId;
use crate::content::ControlledObject;
use crate::content::Factions;
use crate::content::Formation;
use crate::content::PathDirection;
use crate::content::RandomEncounterParameterizer;
use crate::content::RandomEncounterParameterizerBase;
use crate::content::RandomEncounterParameters;
use crate::content::RandomEncounterParametersShipGroup;
use crate::content::ReputationInstance;
use crate::content::ShipClasses;
use crate::content::SpaceGeometry;
use crate::content::TradeLaneAttackParameters;
use crate::content::TradeLaneRings;
use crate::content::VectorSet;
use crate::content::systems::SystemInfo;
use crate::server::ControllerMessage;
use crate::server::Reputations;
use crate::server::messages::HeartbeatMessage;
use crate::server::messages::ShipDestroyedMessage;
use crate::server::messages::SystemEnterMessage;
use crate::server::messages::TradelaneEnterMessage;
use crate::server::space::SpaceObjects;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use liberty_platform::FloatConversion;
use std::any::Any;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct TradeLaneAttackParameterizer {
    pub this: Weak<Self>,
    pub base: RandomEncounterParameterizerBase,
    pub attack_waiting: Cell<bool>,
}

impl TradeLaneAttackParameterizer {
    pub const NAME: &str = "TLPzr";
    const RING_RANGE_SQUARED: f32 = 100000000.0;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: RandomEncounterParameterizerBase::new(),
            attack_waiting: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn find_approach(
        trade_lane_attack: &Rc<TradeLaneAttackParameters>,
        rings: &Rc<TradeLaneRings>,
    ) {
        let count = rings.base.borrow().len();
        for index in 0..count {
            let ring = rings.base.borrow()[index].ring.get();
            if ring != trade_lane_attack.next_ring.get() {
                continue;
            }
            let mut next = ObjectId::none();
            let mut previous = ObjectId::none();
            SpaceObjects::get_tradelane_next_and_previous(ring, &mut next, &mut previous);
            let mut list = rings.base.borrow_mut();
            if next == trade_lane_attack.entry_ring.get() {
                trade_lane_attack.direction.set(PathDirection::Backward);
                list.truncate(index);
                if !list.is_empty() {
                    list.remove(0);
                }
            } else {
                trade_lane_attack.direction.set(PathDirection::Forward);
                list.drain(0..index);
                if !list.is_empty() {
                    list.pop();
                }
            }
            return;
        }
    }
}

impl RandomEncounterParameterizer for TradeLaneAttackParameterizer {
    fn random_encounter_parameterizer_base(&self) -> &RandomEncounterParameterizerBase {
        &self.base
    }
    fn random_encounter_parameterizer_rc(&self) -> Rc<dyn RandomEncounterParameterizer> {
        self.rc()
    }
    fn handle_event(
        &self,
        parameters: &Rc<dyn RandomEncounterParameters>,
        message: &Rc<dyn ControllerMessage>,
    ) -> bool {
        let trade_lane_attack = trade_lane_attack_of(parameters);
        let base = parameters.random_encounter_parameters_base();
        let mut start = false;
        let any = message.clone() as Rc<dyn Any>;
        if any.is::<ShipDestroyedMessage>() {
            self.reset(parameters);
        } else if let Ok(lane) = any.clone().downcast::<TradelaneEnterMessage>() {
            let ship = parameters.required_player().ship.borrow().clone();
            let Some(_ship) = ship
                .filter(|ship| !self.attack_waiting.get() && lane.base.ship.get() == ship.get_id())
            else {
                return false;
            };
            let rings = TradeLaneRings::new();
            if trade_lane_attack.target_ring.get() == ObjectId::none() {
                let roll = GameRandom::next(101);
                if roll > trade_lane_attack.attack_chance.get() {
                    trade_lane_attack
                        .attack_chance
                        .set(trade_lane_attack.attack_chance.get().wrapping_add(15));
                    return false;
                }
                trade_lane_attack.entry_ring.set(lane.base.first_ring.get());
                trade_lane_attack.next_ring.set(lane.base.second_ring.get());
                *base.system.borrow_mut() = SystemInfo::get(lane.base.system.get());
                parameters.required_system().get_trade_lane(
                    trade_lane_attack.entry_ring.get(),
                    &mut rings.base.borrow_mut(),
                );
                Self::find_approach(&trade_lane_attack, &rings);
                if rings.base.borrow().is_empty() {
                    return false;
                }
                let target_ring = {
                    let list = rings.base.borrow();
                    list[GameRandom::element_index(&list) as usize].ring.get()
                };
                trade_lane_attack.target_ring.set(target_ring);
                base.target_ship.set(target_ring);
            } else {
                base.target_ship.set(trade_lane_attack.target_ring.get());
                trade_lane_attack.entry_ring.set(lane.base.first_ring.get());
                trade_lane_attack.next_ring.set(lane.base.second_ring.get());
                *base.system.borrow_mut() = SystemInfo::get(lane.base.system.get());
                parameters.required_system().get_trade_lane(
                    trade_lane_attack.target_ring.get(),
                    &mut rings.base.borrow_mut(),
                );
                Self::find_approach(&trade_lane_attack, &rings);
            }
            if base.spawns.base.borrow().is_empty() {
                let direction = trade_lane_attack.direction.get().0;
                let mut spawns = base.spawns.base.borrow_mut();
                spawns.push((
                    Vector::new(0.0, 0.0, 3000i32.wrapping_mul(direction) as f32),
                    80.0,
                ));
                spawns.push((
                    Vector::new(1250.0, 0.0, 4000i32.wrapping_mul(direction) as f32),
                    2.5,
                ));
                spawns.push((
                    Vector::new(-1250.0, 0.0, 4000i32.wrapping_mul(direction) as f32),
                    2.5,
                ));
                spawns.push((
                    Vector::new(2000.0, 0.0, 5000i32.wrapping_mul(direction) as f32),
                    5.0,
                ));
                spawns.push((
                    Vector::new(-2000.0, 0.0, 5000i32.wrapping_mul(direction) as f32),
                    5.0,
                ));
                spawns.push((
                    Vector::new(0.0, 0.0, 6750i32.wrapping_mul(direction) as f32),
                    5.0,
                ));
            }
            if base.pilot.get().is_empty() {
                base.pilot.set(IdString::from("pilot_0"));
            }
            if base.encounters.get() == 0 {
                if base.min_encounters.get() == 0 {
                    base.min_encounters.set(1);
                }
                if base.max_encounters.get() == 0 {
                    base.max_encounters.set(3);
                }
                base.encounters.set(GameRandom::range(
                    base.min_encounters.get(),
                    base.max_encounters.get(),
                ) as i32);
            }
            let mut position = Vector::default();
            let mut orientation = Matrix3::default();
            SpaceObjects::get_location_orientation(
                trade_lane_attack.target_ring.get(),
                &mut position,
                &mut orientation,
            );
            *trade_lane_attack.zone.borrow_mut() =
                parameters.required_system().find_smallest_zone(position);
            let Some(zone) = trade_lane_attack.zone.borrow().clone() else {
                return false;
            };
            if base.faction.get() == ReputationGroupId::none() {
                let Some(population) = zone.get_population() else {
                    return false;
                };
                let factions = VectorSet::<ReputationGroupId>::new();
                let mut encounter_index = 0;
                while encounter_index < base.encounters.get() {
                    let group_index = base.groups.pick();
                    if group_index != -1 {
                        let group = base.groups.base.borrow()[group_index as usize].0.clone();
                        let choices = group.choices.base.borrow().clone();
                        for (classes, _) in &choices {
                            let fliers = VectorSet::<ReputationGroupId>::new();
                            Factions::find_with_class(classes, &fliers);
                            let values = fliers.base.borrow().clone();
                            factions.add_unique_values(&values);
                        }
                    }
                    encounter_index += 1;
                }
                let mut candidates = Vec::new();
                let mut hostile = Vec::new();
                Factions::find_in_zone(&population, &factions, &mut candidates);
                Factions::find_hostile(
                    &candidates,
                    parameters.required_player().get_reputation(),
                    &mut hostile,
                );
                if hostile.is_empty() {
                    trade_lane_attack.target_ring.set(ObjectId::none());
                    return false;
                }
                base.faction
                    .set(hostile[GameRandom::element_index(&hostile) as usize].0);
                let faction = base.faction.get();
                let groups = base.groups.base.borrow().clone();
                for (group, _) in &groups {
                    group
                        .choices
                        .base
                        .borrow_mut()
                        .retain(|choice| Factions::has_ship_class(faction, &choice.0));
                }
            }
            self.attack_waiting.set(true);
        } else if any.is::<HeartbeatMessage>() {
            if self.attack_waiting.get() {
                let ship = parameters.required_player().required_ship().get_id();
                let distance_squared =
                    SpaceGeometry::get_distance_squared(trade_lane_attack.target_ring.get(), ship);
                if (0.0..=Self::RING_RANGE_SQUARED).contains(&distance_squared) {
                    start = true;
                }
            }
            if !base.target.get().is_valid() {
                let mut target = ObjectId::none();
                let target_name = parameters.target_name();
                if !target_name.is_empty() {
                    target = parameters
                        .required_system()
                        .find_object_id(&target_name, base.controller.get());
                }
                if target == ObjectId::none() {
                    target = parameters.required_player().required_ship().get_id();
                }
                base.target.set(target);
            }
        } else if any.is::<SystemEnterMessage>() && trade_lane_attack.attack_chance.get() <= 50 {
            trade_lane_attack
                .attack_chance
                .set(trade_lane_attack.attack_chance_read_in.get());
        }
        start
    }
    fn read(&self, parameters: &Rc<dyn RandomEncounterParameters>, ini: &mut IniReader) {
        let trade_lane_attack = trade_lane_attack_of(parameters);
        let base = parameters.random_encounter_parameters_base();
        let state = ini.position();
        if ini.is_header("RandomEncounter") || ini.is_header("MsnRandEnc") {
            while ini.read_value() {
                if ini.is_value("target_tradelane_name") {
                    trade_lane_attack
                        .target_ring
                        .set(ObjectId::from_nickname(Some(&ini.get_string(0))));
                } else if ini.is_value("target_tradelane") {
                    trade_lane_attack
                        .target_ring
                        .set(ObjectId::new(ini.get_int(0) as u32));
                } else if ini.is_value("target_ship_name") {
                    parameters.set_target_name(ini.get_string(0));
                } else if ini.is_value("attacker_rep_name") {
                    let mut faction = base.faction.get();
                    Reputations::get_reputation_group(&mut faction, Some(&ini.get_string(0)));
                    base.faction.set(faction);
                } else if ini.is_value("attacker_rep") {
                    base.faction
                        .set(ReputationGroupId::new(ini.get_int(0) as u32));
                } else if ini.is_value("pilot") {
                    base.pilot.set(IdString::from(ini.get_string(0).as_str()));
                } else if ini.is_value("pilot_id") {
                    let mut pilot = base.pilot.get();
                    pilot.id = ini.get_int(0) as u32;
                    base.pilot.set(pilot);
                } else if ini.is_value("tl_attack_chance") {
                    trade_lane_attack.attack_chance_read_in.set(ini.get_int(0));
                    trade_lane_attack.attack_chance.set(ini.get_int(0));
                } else if ini.is_value("tl_attack_chance_read_in") {
                    trade_lane_attack.attack_chance_read_in.set(ini.get_int(0));
                } else if ini.is_value("formation") || ini.is_value("saved_formation") {
                    let group = RandomEncounterParametersShipGroup::new();
                    if ini.is_value("formation") {
                        group.name.set(IdString::from(ini.get_string(0).as_str()));
                        *group.formation.borrow_mut() =
                            Formation::find(NicknameId::create(Some(&ini.get_string(0))));
                    } else {
                        let mut name = group.name.get();
                        name.id = ini.get_int(0) as u32;
                        group.name.set(name);
                        *group.formation.borrow_mut() = Formation::find(ini.get_int(0) as u32);
                    }
                    group.weight.set(ini.get_float(1));
                    group.min_ships.set(ini.get_int(2));
                    group.max_ships.set(ini.get_int(3));
                    let mut value_index: u32 = 4;
                    while !ini.is_empty(value_index) {
                        let ship_class = ShipClasses::find(NicknameId::create(Some(
                            &ini.get_string(value_index),
                        )));
                        if let Some(ship_class) = ship_class {
                            let values = ship_class.base.borrow().clone();
                            if !values.is_empty() && !ini.is_empty(value_index + 1) {
                                let weight = ini.get_float(value_index + 1);
                                group
                                    .choices
                                    .base
                                    .borrow_mut()
                                    .push((VectorSet::new_values(&values), weight));
                            }
                        }
                        value_index += 2;
                    }
                    let weight = group.weight.get();
                    base.groups.base.borrow_mut().push((group, weight));
                } else if ini.is_value("orientation") {
                    base.spawn_angle
                        .set(ini.get_float(0) * MathConstants::DEGREES_TO_RADIANS);
                    if !ini.is_empty(1) {
                        base.spawn_distance.set(ini.get_float(1));
                    }
                } else if ini.is_value("radius") {
                    base.empty_radius
                        .set(FloatConversion::float_to_int(ini.get_float(0)));
                } else if ini.is_value("label") {
                    base.labels
                        .borrow_mut()
                        .push(NicknameId::create(Some(&ini.get_string(0))));
                } else if ini.is_value("num_forms") {
                    base.min_encounters.set(ini.get_int(0));
                    base.max_encounters.set(ini.get_int(1));
                    base.encounters.set(GameRandom::range(
                        base.min_encounters.get(),
                        base.max_encounters.get(),
                    ) as i32);
                }
            }
        }
        ini.set_position(state);
    }
    fn reset(&self, parameters: &Rc<dyn RandomEncounterParameters>) {
        let trade_lane_attack = trade_lane_attack_of(parameters);
        self.attack_waiting.set(false);
        parameters
            .random_encounter_parameters_base()
            .target
            .set(ObjectId::none());
        trade_lane_attack
            .attack_chance
            .set(trade_lane_attack.attack_chance_read_in.get());
        trade_lane_attack.target_ring.set(ObjectId::none());
    }
}

fn trade_lane_attack_of(
    parameters: &Rc<dyn RandomEncounterParameters>,
) -> Rc<TradeLaneAttackParameters> {
    (parameters.clone() as Rc<dyn Any>)
        .downcast::<TradeLaneAttackParameters>()
        .unwrap_or_else(|_| panic!("Specified cast is not valid."))
}
