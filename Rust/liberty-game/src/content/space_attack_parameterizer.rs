use crate::GameRandom;
use crate::common::IdString;
use crate::common::IniReaderExtensionsTrait;
use crate::common::NicknameId;
use crate::common::ObjectId;
use crate::common::ReputationGroupId;
use crate::content::AttackActivation;
use crate::content::ControlledObject;
use crate::content::Factions;
use crate::content::Formation;
use crate::content::NameLimits;
use crate::content::NpcDirectives;
use crate::content::RandomEncounterParameterizer;
use crate::content::RandomEncounterParameterizerBase;
use crate::content::RandomEncounterParameters;
use crate::content::RandomEncounterParametersShipGroup;
use crate::content::ReputationInstance;
use crate::content::ShipClasses;
use crate::content::SpaceAttackParameters;
use crate::content::SpaceGeometry;
use crate::content::VectorSet;
use crate::server::ControllerMessage;
use crate::server::GameApi;
use crate::server::Reputations;
use crate::server::messages::HeartbeatMessage;
use crate::server::messages::ShipDestroyedMessage;
use crate::server::space::SpaceObjects;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use liberty_files::ini::Numbers;
use liberty_platform::FloatConversion;
use liberty_platform::eq_ignore_case;
use std::any::Any;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct SpaceAttackParameterizer {
    pub this: Weak<Self>,
    pub base: RandomEncounterParameterizerBase,
    pub elapsed: Cell<f32>,
}

impl SpaceAttackParameterizer {
    pub const NAME: &str = "SPPzr";
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: RandomEncounterParameterizerBase::new(),
            elapsed: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl RandomEncounterParameterizer for SpaceAttackParameterizer {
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
        let space_attack = space_attack_of(parameters);
        let base = parameters.random_encounter_parameters_base();
        let any = message.clone() as Rc<dyn Any>;
        if any.is::<ShipDestroyedMessage>() {
            self.reset(parameters);
            return false;
        }
        let Ok(heartbeat) = any.downcast::<HeartbeatMessage>() else {
            return false;
        };
        let Some(player) = base.player.borrow().clone() else {
            return false;
        };
        let ship = player.get_ship();
        let system = player.get_system();
        let (Some(ship), Some(system)) = (ship, system) else {
            return false;
        };
        if ship.in_trade_lane() {
            return false;
        }
        *base.system.borrow_mut() = Some(system.clone());
        if !base.target.get().is_valid() {
            let mut target = ObjectId::none();
            let target_name = parameters.target_name();
            if !target_name.is_empty() {
                target = system.find_object_id(&target_name, base.controller.get());
            }
            if target == ObjectId::none() {
                target = ship.get_id();
            }
            base.target.set(target);
            base.target_ship.set(target);
        }
        if space_attack.activation.get() == AttackActivation::None {
            space_attack.activation.set(AttackActivation::Time);
        }
        let mut start = false;
        if space_attack.activation.get() == AttackActivation::Time {
            if space_attack.time.get() == 0.0 {
                space_attack.time.set(GameRandom::range(
                    FloatConversion::float_to_int(space_attack.time_min.get()),
                    FloatConversion::float_to_int(space_attack.time_max.get()),
                ) as f32);
            }
            if self.elapsed.get() >= space_attack.time.get() {
                space_attack.time.set(0.0);
                self.elapsed.set(0.0);
                start = true;
            } else {
                self.elapsed.set(self.elapsed.get() + heartbeat.seconds);
            }
        } else if space_attack.activation.get() == AttackActivation::Location
            && SpaceGeometry::get_distance_squared_object_position(
                base.target.get(),
                space_attack.location.get(),
            ) <= space_attack.location_radius_squared.get() as f32
        {
            start = true;
        }
        if base.faction.get() == ReputationGroupId::none() {
            let mut position = Vector::default();
            let mut orientation = Matrix3::default();
            let mut usable = SpaceObjects::get_location_orientation(
                base.target.get(),
                &mut position,
                &mut orientation,
            );
            if usable {
                *space_attack.zone.borrow_mut() = system.find_smallest_zone(position);
                let zone = space_attack.zone.borrow().clone();
                usable = zone.is_some_and(|zone| zone.get_population().is_some());
            }
            if !usable {
                start = false;
            }
        }
        if !start {
            return false;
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
            base.encounters
                .set(
                    GameRandom::range(base.min_encounters.get(), base.max_encounters.get()) as i32,
                );
        }
        if base.spawns.base.borrow().is_empty() {
            let spawn = Vector::new(0.0, GameRandom::range(0, 200) as f32, -3000.0);
            base.spawns.base.borrow_mut().push((spawn, 80.0));
            let spawn = Vector::new(2000.0, GameRandom::range(0, 200) as f32, -3500.0);
            base.spawns.base.borrow_mut().push((spawn, 2.5));
            let spawn = Vector::new(-2000.0, GameRandom::range(0, 200) as f32, -3500.0);
            base.spawns.base.borrow_mut().push((spawn, 2.5));
        }
        if base.faction.get() == ReputationGroupId::none() {
            let factions = VectorSet::<ReputationGroupId>::new();
            let groups = base.groups.base.borrow().clone();
            for (group, _) in &groups {
                let choices = group.choices.base.borrow().clone();
                for (classes, _) in &choices {
                    let fliers = VectorSet::<ReputationGroupId>::new();
                    Factions::find_with_class(classes, &fliers);
                    for faction in fliers.base.borrow().iter() {
                        if !factions.base.borrow().contains(faction) {
                            factions.base.borrow_mut().push(*faction);
                        }
                    }
                }
            }
            let mut candidates = Vec::new();
            Factions::find_in_zone(
                &space_attack.required_zone().required_population(),
                &factions,
                &mut candidates,
            );
            let mut hostile = Vec::new();
            if ship.get_id() == base.target.get() {
                Factions::find_hostile(&candidates, player.get_reputation(), &mut hostile);
            } else {
                let mut reputation = 0;
                SpaceObjects::get_reputation(base.target.get(), &mut reputation);
                Factions::find_hostile(&candidates, reputation, &mut hostile);
            }
            if hostile.is_empty() {
                return false;
            }
            base.faction
                .set(hostile[GameRandom::element_index(&hostile) as usize].0);
            let faction = base.faction.get();
            for (group, _) in &groups {
                group
                    .choices
                    .base
                    .borrow_mut()
                    .retain(|choice| Factions::has_ship_class(faction, &choice.0));
            }
        }
        true
    }
    fn read(&self, parameters: &Rc<dyn RandomEncounterParameters>, ini: &mut IniReader) {
        let space_attack = space_attack_of(parameters);
        let base = parameters.random_encounter_parameters_base();
        let state = ini.position();
        if ini.is_header("RandomEncounter") || ini.is_header("MsnRandEnc") {
            while ini.read_value() {
                if ini.is_value("label") {
                    base.labels
                        .borrow_mut()
                        .push(NicknameId::create(Some(&ini.get_string(0))));
                } else if ini.is_value("activation_type") {
                    let r#type = ini.get_string(0);
                    if eq_ignore_case(&r#type, "location") {
                        if space_attack.activation.get() == AttackActivation::None {
                            let mut location = space_attack.location.get();
                            location.x = ini.get_number(1) as f32;
                            location.y = ini.get_number(2) as f32;
                            location.z = ini.get_number(3) as f32;
                            space_attack.location.set(location);
                            let radius = ini.get_number(4);
                            space_attack
                                .location_radius_squared
                                .set(Numbers::truncate_to_int(radius * radius));
                            space_attack.activation.set(AttackActivation::Location);
                        }
                    } else if eq_ignore_case(&r#type, "time")
                        && space_attack.activation.get() == AttackActivation::None
                    {
                        space_attack.time_min.set(ini.get_number(1) as f32);
                        space_attack.time_max.set(ini.get_number(2) as f32);
                        space_attack.time.set(GameRandom::range(
                            FloatConversion::float_to_int(space_attack.time_min.get()),
                            FloatConversion::float_to_int(space_attack.time_max.get()),
                        ) as f32);
                        space_attack.activation.set(AttackActivation::Time);
                    }
                } else if ini.is_value("target_ship_name") {
                    parameters.set_target_name(ini.get_string(0));
                } else if ini.is_value("formation") {
                    let group = RandomEncounterParametersShipGroup::new();
                    group.name.set(IdString::from(ini.get_string(0).as_str()));
                    *group.formation.borrow_mut() =
                        Formation::find(NicknameId::create(Some(&ini.get_string(0))));
                    group.weight.set(ini.get_number(1) as f32);
                    group.min_ships.set(ini.get_int(2));
                    group.max_ships.set(ini.get_int(3));
                    let mut value_index: u32 = 4;
                    while !ini.is_empty(value_index) {
                        let name = NameLimits::cut(
                            Some(&ini.get_string(value_index)),
                            NameLimits::LONG_NAME,
                        )
                        .unwrap_or_default();
                        let ship_class = ShipClasses::find(NicknameId::create(Some(&name)));
                        if let Some(ship_class) = ship_class {
                            let values = ship_class.base.borrow().clone();
                            if !values.is_empty() {
                                let weight = ini.get_number(value_index + 1) as f32;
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
                } else if ini.is_value("formation_position") {
                    let position = Vector::new(
                        ini.get_number(0) as f32,
                        ini.get_number(1) as f32,
                        ini.get_number(2) as f32,
                    );
                    base.spawns.base.borrow_mut().push((position, 1.0));
                } else if ini.is_value("orientation") {
                    base.spawn_angle
                        .set(ini.get_number(0) as f32 * MathConstants::DEGREES_TO_RADIANS);
                    if !ini.is_empty(1) {
                        base.spawn_distance.set(ini.get_number(1) as f32);
                    }
                } else if ini.is_value("radius") {
                    base.empty_radius
                        .set(FloatConversion::double_to_int(ini.get_number(0)));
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
                } else if ini.is_value("num_forms") {
                    base.min_encounters.set(ini.get_int(0));
                    base.max_encounters.set(ini.get_int(1));
                    base.encounters.set(GameRandom::range(
                        base.min_encounters.get(),
                        base.max_encounters.get(),
                    ) as i32);
                } else if ini.is_value("arrival_obj") {
                    let value = ini.get_string(0);
                    base.launch_object
                        .set(ObjectId::new(if Numbers::parse_int(&value) == 0 {
                            GameApi::get_nickname_id(Some(&value))
                        } else {
                            ini.get_int(0) as u32
                        }));
                }
            }
        }
        ini.set_position(state);
    }
    fn reset(&self, parameters: &Rc<dyn RandomEncounterParameters>) {
        parameters
            .random_encounter_parameters_base()
            .target
            .set(ObjectId::none());
        space_attack_of(parameters).time.set(0.0);
        self.elapsed.set(0.0);
    }
}

fn space_attack_of(parameters: &Rc<dyn RandomEncounterParameters>) -> Rc<SpaceAttackParameters> {
    (parameters.clone() as Rc<dyn Any>)
        .downcast::<SpaceAttackParameters>()
        .unwrap_or_else(|_| panic!("Specified cast is not valid."))
}
