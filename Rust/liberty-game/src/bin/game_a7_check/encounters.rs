use crate::Scenario;
use crate::out::b;
use crate::out::d;
use crate::out::f;
use crate::out::scenario;
use crate::out::text;
use crate::out::v;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use liberty_game::GameRandom;
use liberty_game::common::BaseId;
use liberty_game::common::ClientId;
use liberty_game::common::ControllerEvent;
use liberty_game::common::FormattedText;
use liberty_game::common::IMessageHandler;
use liberty_game::common::IStateMachine;
use liberty_game::common::IdString;
use liberty_game::common::MessageHandlerState;
use liberty_game::common::ObjectId;
use liberty_game::common::ReputationGroupId;
use liberty_game::common::StateMachineEvent;
use liberty_game::common::StateMachineMessage;
use liberty_game::common::StringId;
use liberty_game::common::SystemId;
use liberty_game::common::WeightedVector;
use liberty_game::content::ContentData;
use liberty_game::content::ContentModule;
use liberty_game::content::IReferenceCounted;
use liberty_game::content::KillableSolar;
use liberty_game::content::NpcDirectivesInfo;
use liberty_game::content::NpcObjectInfo;
use liberty_game::content::NpcShipArchetype;
use liberty_game::content::NpcShipInfo;
use liberty_game::content::SolarKind;
use liberty_game::content::SystemZone;
use liberty_game::content::SystemZoneReader;
use liberty_game::content::TimerMessageRouter;
use liberty_game::content::TriggerMessage;
use liberty_game::content::VectorSet;
use liberty_game::content::encounters::BattleEncounterDescription;
use liberty_game::content::encounters::BattleTrigger;
use liberty_game::content::encounters::Encounter;
use liberty_game::content::encounters::EncounterCommEventNames;
use liberty_game::content::encounters::EncounterCommReceiverNames;
use liberty_game::content::encounters::EncounterDescription;
use liberty_game::content::encounters::EncounterFormation;
use liberty_game::content::encounters::EncounterKind;
use liberty_game::content::encounters::EncounterLoot;
use liberty_game::content::encounters::EncounterLootAllGoneMessage;
use liberty_game::content::encounters::EncounterLootCreatedMessage;
use liberty_game::content::encounters::EncounterLootDestroyedMessage;
use liberty_game::content::encounters::EncounterLootMachine;
use liberty_game::content::encounters::EncounterLootVanishedMessage;
use liberty_game::content::encounters::EncounterObjectList;
use liberty_game::content::encounters::EncounterObjectState;
use liberty_game::content::encounters::EncounterObjective;
use liberty_game::content::encounters::EncounterObjectiveBase;
use liberty_game::content::encounters::EncounterObjectiveFields;
use liberty_game::content::encounters::EncounterObjectiveKind;
use liberty_game::content::encounters::EncounterObjectsObjective;
use liberty_game::content::encounters::EncounterPartKind;
use liberty_game::content::encounters::EncounterRuleTable;
use liberty_game::content::encounters::EncounterShip;
use liberty_game::content::encounters::EncounterShipDestroyedMessage;
use liberty_game::content::encounters::EncounterShipGroupDestroyedMessage;
use liberty_game::content::encounters::EncounterShipLastDestroyedMessage;
use liberty_game::content::encounters::EncounterShipMachine;
use liberty_game::content::encounters::EncounterShipRole;
use liberty_game::content::encounters::EncounterSolar;
use liberty_game::content::encounters::EncounterSolarDestroyedMessage;
use liberty_game::content::encounters::EncounterSolarGroup;
use liberty_game::content::encounters::EncounterSolarMachine;
use liberty_game::content::encounters::EncounterSpawner;
use liberty_game::content::encounters::EncounterText;
use liberty_game::content::encounters::EncounterTextBase;
use liberty_game::content::encounters::EncounterTextParameter;
use liberty_game::content::encounters::EncounterTextParameterNames;
use liberty_game::content::encounters::EncounterTimedObjective;
use liberty_game::content::encounters::FormationFeeling;
use liberty_game::content::encounters::IEncounterTextParameters;
use liberty_game::content::encounters::LootGoal;
use liberty_game::content::encounters::ShipCountTrigger;
use liberty_game::content::encounters::ShipHealthTrigger;
use liberty_game::content::meta_behaviors::MetaBehaviorParameters;
use liberty_game::content::systems::SystemEncounters;
use liberty_game::content::systems::SystemInfo;
use liberty_game::server::ControllerMessage;
use liberty_game::server::ControllerMessageBase;
use liberty_game::server::DestroyType;
use liberty_game::server::GameApi;
use liberty_game::server::Reputations;
use liberty_game::server::ServerModule;
use liberty_game::server::messages::DockedMessage;
use liberty_game::server::messages::ObjectDestroyedMessage;
use liberty_game::server::messages::SystemUnloadedMessage;
use liberty_game::server::messages::TimerExpiredMessage;
use liberty_game::server::space::StarSystems;
use liberty_game::server::space::StarSystemsZoneEnumerator;
use liberty_game::server::space::Zones;
use std::any::Any;
use std::cell::RefCell;
use std::fmt::Write;
use std::rc::Rc;
use std::rc::Weak;

struct LoadedSystem {
    system: Rc<SystemInfo>,
    parameters: Vec<(u32, String, Rc<Encounter>)>,
    zones: Vec<Rc<SystemZone>>,
}

thread_local! {
    static SERVER: std::cell::Cell<bool> = const { std::cell::Cell::new(false) };
    static LOADED: RefCell<Option<Rc<Vec<LoadedSystem>>>> = const { RefCell::new(None) };
}

fn server() {
    if !SERVER.with(|server| server.replace(true)) {
        ServerModule::load();
    }
}

fn loaded() -> Rc<Vec<LoadedSystem>> {
    if let Some(systems) = LOADED.with(|loaded| loaded.borrow().clone()) {
        return systems;
    }
    server();
    let mut systems = Vec::new();
    for (id, system) in SystemInfo::get_all() {
        let mut ini = IniReader::new();
        GameApi::build_system_reader(&mut ini, id);
        let encounters = SystemEncounters::new();
        let mut parameters = Vec::new();
        while ini.read_header() {
            if ini.is_header("EncounterParameters") {
                ini.read_value();
                let nickname = IdString::from(ini.value().as_str());
                ini.read_value();
                let file = ini.value();
                let mut encounter_ini = IniReader::new();
                if ContentData::open_ini(Some(&file), &mut encounter_ini) {
                    let encounter = Encounter::new_ini_system(&mut encounter_ini, id);
                    encounters
                        .encounters
                        .borrow_mut()
                        .insert(nickname.get_id(), encounter.clone());
                    parameters.push((nickname.get_id(), file, encounter));
                }
            }
        }
        ini.close();
        *system.encounter_parameters.borrow_mut() = Some(encounters);
        let reader = SystemZoneReader::new(system.clone(), true, Vec::new(), Vec::new());
        let enumerator: Rc<dyn StarSystemsZoneEnumerator> = reader.clone();
        StarSystems::enumerate_zones(id, &enumerator);
        let zones = reader.zones.borrow().clone();
        systems.push(LoadedSystem {
            system,
            parameters,
            zones,
        });
    }
    let systems = Rc::new(systems);
    LOADED.with(|loaded| *loaded.borrow_mut() = Some(systems.clone()));
    systems
}

fn zone_encounters() -> Vec<(Rc<SystemZone>, Rc<Encounter>, f32)> {
    let mut result = Vec::new();
    for system in loaded().iter() {
        for zone in system.zones.iter() {
            for (encounter, weight) in zone.population.encounters.base.borrow().iter() {
                result.push((zone.clone(), encounter.clone(), *weight));
            }
        }
    }
    result
}

fn ids(set: &Rc<VectorSet<u32>>) -> String {
    set.base
        .borrow()
        .iter()
        .map(|id| format!("{id:08x}"))
        .collect::<Vec<_>>()
        .join(" ")
}

fn weights(vector: &Rc<WeightedVector<ReputationGroupId>>) -> String {
    vector
        .base
        .borrow()
        .iter()
        .map(|(group, weight)| format!("{:08x}:{}", group.value, f(*weight)))
        .collect::<Vec<_>>()
        .join(" ")
}

fn arrival(formation: &Rc<EncounterFormation>) -> String {
    let mut methods: Vec<i32> = formation
        .arrival
        .borrow()
        .iter()
        .map(|method| method.0)
        .collect();
    methods.sort();
    methods
        .iter()
        .map(|method| method.to_string())
        .collect::<Vec<_>>()
        .join(",")
}

fn dump_formation(out: &mut String, index: usize, formation: &Rc<EncounterFormation>) {
    let _ = writeln!(
        out,
        "form {} {} {} {} {} {:08x} {} [{}] {} {} {} {} {} {:08x} {:08x} {}",
        index,
        b(formation.has_feeling_to_formation.get()),
        formation.reroll.get() as i32,
        formation.feeling.get().0,
        formation.target_formation_index.get(),
        formation.faction.get().value,
        formation.behavior.get() as i32,
        arrival(formation),
        d(formation.creation_distance.get()),
        formation.times_to_create.get(),
        b(formation.allow_simultaneous.get()),
        formation.created_since_reroll.get(),
        formation.longevity.get(),
        formation.formation.get().id,
        formation.formation_by_class.get().id,
        formation.spawned.borrow().len()
    );
    let _ = writeln!(out, " factions {}", weights(&formation.factions));
    for (ship_index, ship) in formation.ships.borrow().iter().enumerate() {
        let archetype = ship
            .archetype
            .borrow()
            .as_ref()
            .map_or("-".to_string(), |archetype| {
                format!("{:08x}", archetype.nickname.get().id)
            });
        let _ = writeln!(
            out,
            " ship {} [{}] {:08x} {:08x} {} {} {} [{}] {}",
            ship_index,
            ids(&ship.classes),
            ship.npc_ship_archetype.get().id,
            ship.pilot.get().id,
            ship.min_count.get(),
            ship.max_count.get(),
            ship.difficulty.get(),
            ids(&ship.make_class),
            archetype
        );
    }
}

fn dump_encounter(out: &mut String, encounter: &Rc<Encounter>) {
    let _ = writeln!(
        out,
        "enc {:08x} {:08x} {} {} {} {}",
        encounter.system.get().value,
        encounter.zone.get(),
        f(encounter.period.get()),
        f(encounter.last_update_time.get()),
        encounter.difficulty.get(),
        encounter.permutation.get()
    );
    for (references, weight) in encounter.permutations.base.borrow().iter() {
        let list: Vec<String> = references
            .iter()
            .map(|reference| {
                format!(
                    "{}{}",
                    reference.formation_index,
                    if reference.forced { "*" } else { "" }
                )
            })
            .collect();
        let _ = writeln!(out, " perm {} [{}]", f(*weight), list.join(" "));
    }
    let _ = writeln!(out, " factions {}", weights(&encounter.factions));
    let formations = encounter.formations.borrow().clone();
    let _ = writeln!(out, " formations {}", formations.len());
    for (index, formation) in formations.iter().enumerate() {
        dump_formation(out, index, formation);
    }
}

fn distinct_files() -> Vec<(String, Rc<Encounter>)> {
    let mut result: Vec<(String, Rc<Encounter>)> = Vec::new();
    for system in loaded().iter() {
        for (_, file, encounter) in system.parameters.iter() {
            if !result
                .iter()
                .any(|(seen, _)| seen.eq_ignore_ascii_case(file))
            {
                result.push((file.clone(), encounter.clone()));
            }
        }
    }
    result
}

fn enc_names(out: &mut String) {
    scenario(out, "enc-names");
    EncounterCommEventNames::with_all(|all| {
        for entry in all.borrow().iter() {
            let _ = writeln!(
                out,
                "event {} {}",
                entry.name.as_deref().unwrap_or("<null>"),
                entry.value as i32
            );
        }
    });
    EncounterCommReceiverNames::with_all(|all| {
        for entry in all.borrow().iter() {
            let _ = writeln!(
                out,
                "receiver {} {}",
                entry.name.as_deref().unwrap_or("<null>"),
                entry.value as i32
            );
        }
    });
    EncounterTextParameterNames::with_all(|all| {
        for entry in all.borrow().iter() {
            let _ = writeln!(
                out,
                "parameter {} {}",
                entry.name.as_deref().unwrap_or("<null>"),
                entry.value as i32
            );
        }
    });
    for name in [
        "offer_group",
        "Hostile_Group",
        "TARGET_SYSTEM",
        "target_zone",
        "NONE",
        "FSTRING_PARAM_NONE",
        "bogus",
        "Critical_Loot",
    ] {
        let mut ini = ini_from(&format!("[A]\ntext = 5, {name}, bogus, {name}\n"));
        ini.read_header();
        ini.read_value();
        let reader = EncounterTextBase::new_rc();
        reader.read(&mut ini, 0);
        let list: Vec<String> = reader
            .parameters
            .borrow()
            .iter()
            .map(|parameter| (*parameter as i32).to_string())
            .collect();
        let _ = writeln!(out, "find [{}] [{}]", name, list.join(" "));
    }
}

fn ini_from(text: &str) -> IniReader {
    let mut ini = IniReader::new();
    ini.open_text(text.as_bytes());
    ini
}

fn description(kind: EncounterKind) -> Rc<BattleEncounterDescription> {
    let description = BattleEncounterDescription::new(kind);
    let base = description.encounter_description_base();
    let systems = SystemInfo::get_all();
    *base.system.borrow_mut() = systems.values().next().cloned();
    let mut offer = ReputationGroupId::default();
    Reputations::get_reputation_group(&mut offer, Some("li_n_grp"));
    let mut enemy = ReputationGroupId::default();
    Reputations::get_reputation_group(&mut enemy, Some("fc_x_grp"));
    base.offer_group.set(offer);
    base.enemy_group.set(enemy);
    base.offer_base.set(BaseId::new(0x1234_5678));
    base.level.set(3.7);
    base.reward.set(12345);
    base.reputation_hit.set(-0.05);
    base.reputation_reward.set(0.075);
    description
}

const TEXT_LINES: &str = "[Texts]\ntext = 13000, OFFER_GROUP, HOSTILE_GROUP\ntext = 13001\ntext = 13002, reward_money, FACTION_REWARD, faction_hit, bogus, MISSION_DIFFICULTY\nskip = 9, 13003, OFFER_BASE, TARGET_SYSTEM\ntext = -1, , OFFER_GROUP\ntext = 4294967295, NONE, FSTRING_PARAM_NONE\n";

fn enc_text(out: &mut String) {
    scenario(out, "enc-text");
    let description = description(EncounterKind::DestroySolars);
    let parameters: Rc<dyn IEncounterTextParameters> = description.clone();
    let mut ini = ini_from(TEXT_LINES);
    while ini.read_header() {
        while ini.read_value() {
            let first = if ini.is_value("skip") { 1 } else { 0 };
            let reader = EncounterTextBase::new_rc();
            reader.read(&mut ini, first);
            let list: Vec<String> = reader
                .parameters
                .borrow()
                .iter()
                .map(|parameter| (*parameter as i32).to_string())
                .collect();
            let _ = writeln!(
                out,
                "read {} [{}] empty {}",
                reader.string_id.get().0,
                list.join(" "),
                b(reader.is_empty())
            );
            let _ = writeln!(out, "text {}", text(&reader.get_text(&parameters)));
            let _ = writeln!(out, "again {}", text(&reader.get_text(&parameters)));
            let copy = EncounterTextBase::new_rc();
            let source: Rc<dyn EncounterText> = reader.clone();
            copy.copy_from(&source);
            let _ = writeln!(
                out,
                "copy {} {} {}",
                copy.string_id.get().0,
                copy.parameters.borrow().len(),
                text(&copy.text)
            );
            reader.delete();
        }
    }
    let mut ini = ini_from("[A]\nempty = 0\n");
    ini.read_header();
    ini.read_value();
    let reader = EncounterTextBase::new_rc();
    reader.read(&mut ini, 0);
    let _ = writeln!(
        out,
        "zero {} empty {}",
        reader.string_id.get().0,
        b(reader.is_empty())
    );
    description.delete();
}

const ARRIVALS: [&str; 14] = [
    "all",
    "-all",
    "tradelane",
    "all, -cruise",
    "all, -object_all",
    "object_all, -object_capital",
    "-buzz, buzz",
    "Cruise, BUZZ, Object_Station",
    "object_docking_ring, object_jump_gate",
    "bogus, tradelane",
    "-tradelane",
    "all, -all, cruise",
    "-",
    "object_capital, -object_capital, object_capital",
];

fn enc_arrival(out: &mut String) {
    scenario(out, "enc-arrival");
    let mut text = String::from("[EncounterFormation]\n");
    for arrival in ARRIVALS {
        let _ = writeln!(text, "arrival = {arrival}");
    }
    text.push_str("arrival\n");
    let mut ini = ini_from(&text);
    ini.read_header();
    let formation = EncounterFormation::new_ini(&mut ini);
    let _ = writeln!(out, "default [{}]", arrival(&formation));
    let mut ini = ini_from(&text);
    ini.read_header();
    while ini.read_value() {
        formation.read_arrival(&mut ini);
        let _ = writeln!(out, "arrival [{}] [{}]", ini.value(), arrival(&formation));
    }
}

const CREATIONS: [&str; 18] = [
    "permutation = 0, 1",
    "permutation = 0+1, 2",
    "permutation = 0*+1, 3, 25",
    "permutation =  2 + 3*, 4",
    "permutation = 1++2**, 5",
    "permutation = x7, 6",
    "permutation = 12abc+3, 7",
    "permutation = *1, 8",
    "permutation = 3 4 5, 9, 60",
    "permutation = 0.5+1.5, 10",
    "permutation = -1+2, 11",
    "permutation = 7+, 12",
    "permutation = 00001+0002*, 13",
    "other = 5, 5",
    "permutation = 99999999999, 14",
    "permutation = 1e3, 15",
    "permutation = 4\t+ 5, 16",
    "permutation = 2+3*+*, 17, 0",
];

fn enc_creation(out: &mut String) {
    scenario(out, "enc-creation");
    let mut text = String::from("[Creation]\n");
    for creation in CREATIONS {
        let _ = writeln!(text, "{creation}");
    }
    let encounter = Encounter::new();
    let mut ini = ini_from(&text);
    ini.read_header();
    encounter.read_creation(&mut ini);
    dump_encounter(out, &encounter);
    let mut ini = ini_from(&format!(
        "[EncounterFormation]\nship_by_class = 1, 2, class_fighter\n[EncounterFormation]\nship_by_npc_arch = 1, 1, li_n_li_fighter_d5\n{text}"
    ));
    let read = Encounter::new_ini_system(&mut ini, SystemId::new(77));
    dump_encounter(out, &read);
    let empty = Encounter::new_ini_system(
        &mut ini_from(
            "[EncounterFormation]\n[EncounterFormation]\nship_by_class = 1, 1, x\n[Other]\n",
        ),
        SystemId::none(),
    );
    dump_encounter(out, &empty);
}

fn enc_load(out: &mut String) {
    scenario(out, "enc-load");
    for system in loaded().iter() {
        let _ = writeln!(
            out,
            "system {:08x} parameters {}",
            system.system.get_id().value,
            system.parameters.len()
        );
        for (nickname, file, encounter) in system.parameters.iter() {
            let _ = writeln!(out, "param {nickname:08x} {file}");
            dump_encounter(out, encounter);
        }
    }
}

fn enc_difficulty(out: &mut String) {
    scenario(out, "enc-difficulty");
    for (file, encounter) in distinct_files() {
        for level in [-3, 0, 1, 4, 19] {
            let copy = Encounter::duplicate(&encounter);
            copy.set_difficulty(level);
            copy.set_difficulty(level + 5);
            let _ = writeln!(out, "diff {file} {level} {}", copy.difficulty.get());
            for (index, formation) in copy.formations.borrow().iter().enumerate() {
                for (ship_index, ship) in formation.ships.borrow().iter().enumerate() {
                    let _ = writeln!(out, " {} {} [{}]", index, ship_index, ids(&ship.classes));
                }
            }
            copy.delete();
        }
    }
}

fn enc_zones(out: &mut String) {
    scenario(out, "enc-zones");
    for system in loaded().iter() {
        let _ = writeln!(
            out,
            "system {:08x} zones {}",
            system.system.get_id().value,
            system.zones.len()
        );
        for zone in system.zones.iter() {
            let population = &zone.population;
            let _ = writeln!(
                out,
                "zone {:08x} {} {} {} {} {} {} {} {} restrictions {} encounters {}",
                zone.zone,
                population.density.get(),
                f(population.repopulation_time.get()),
                b(population.populated.get()),
                f(population.trade_lane_attack_weight.get()),
                b(population.population_additive.get()),
                population.max_battle_size.get(),
                f(population.relief_time.get()),
                b(zone.unpopulated.get()),
                population.density_restrictions.borrow().len(),
                population.encounters.base.borrow().len()
            );
            for restriction in population.density_restrictions.borrow().iter() {
                let _ = writeln!(
                    out,
                    " restriction {} {:08x}",
                    restriction.most_ships.get(),
                    restriction.ship_class.get().id
                );
            }
            for (encounter, weight) in population.encounters.base.borrow().iter() {
                let _ = writeln!(out, " weight {}", f(*weight));
                dump_encounter(out, encounter);
            }
        }
    }
}

fn all_factions(encounter: &Rc<Encounter>) -> Rc<VectorSet<ReputationGroupId>> {
    let keys = VectorSet::new();
    for (group, _) in encounter.factions.base.borrow().iter() {
        keys.add_unique(group);
    }
    keys
}

fn enc_pick(out: &mut String) {
    scenario(out, "enc-pick");
    GameRandom::seed(31);
    for (zone, encounter, _) in zone_encounters() {
        let copy = Encounter::duplicate(&encounter);
        let keys = all_factions(&copy);
        let picks: Vec<String> = (0..3)
            .map(|_| copy.permutations.pick().to_string())
            .collect();
        let _ = writeln!(
            out,
            "zone {:08x} picks [{}] keys {}",
            zone.zone,
            picks.join(" "),
            keys.base.borrow().len()
        );
        let formations = copy.formations.borrow().clone();
        for formation in formations.iter() {
            formation.factions.base.borrow_mut().clear();
            Encounter::select_weights(&formation.factions, &copy.factions, &keys);
        }
        let mut results = Vec::new();
        for formation in formations.iter() {
            if !formation.has_feeling_to_formation.get() {
                results.push(format!(
                    "{}:{:08x}",
                    b(copy.pick_faction(formation)),
                    formation.faction.get().value
                ));
            }
        }
        for formation in formations.iter() {
            if formation.has_feeling_to_formation.get() {
                let target = formation.target_formation_index.get();
                if target >= 0 && (target as usize) < formations.len() {
                    results.push(format!(
                        "f{}:{:08x}",
                        b(copy.pick_faction(formation)),
                        formation.faction.get().value
                    ));
                } else {
                    results.push(format!("t{target}"));
                }
            }
        }
        let _ = writeln!(out, " faction [{}]", results.join(" "));
        copy.delete();
    }
    let _ = writeln!(out, "next {}", GameRandom::next(1000000));
}

fn enc_factions(out: &mut String) {
    scenario(out, "enc-factions");
    let mut seen: Vec<String> = Vec::new();
    for (_, encounter, _) in zone_encounters() {
        let key = weights(&encounter.factions);
        if seen.contains(&key) {
            continue;
        }
        seen.push(key.clone());
        let _ = writeln!(out, "factions {key}");
        let groups: Vec<ReputationGroupId> = encounter
            .factions
            .base
            .borrow()
            .iter()
            .map(|(group, _)| *group)
            .collect();
        for feeling in [
            FormationFeeling::Friendly,
            FormationFeeling::Hostile,
            FormationFeeling::Any,
            FormationFeeling::Same,
            FormationFeeling(2),
        ] {
            for other in groups.iter() {
                let result = WeightedVector::new();
                Encounter::select_factions(&result, &encounter.factions, feeling, *other);
                let _ = writeln!(
                    out,
                    " {} {:08x} {}",
                    feeling.0,
                    other.value,
                    weights(&result)
                );
            }
        }
    }
}

fn choose_archetypes(formation: &Rc<EncounterFormation>) -> bool {
    let module = ContentModule::current();
    let archetypes = module.npc_ship_archetypes.borrow();
    let mut all = true;
    for ship in formation.ships.borrow().iter() {
        let id = ship.npc_ship_archetype.get().id;
        let archetype = if id != 0 {
            NpcShipArchetype::find(id, &archetypes)
        } else {
            let first = ship.classes.base.borrow().first().copied();
            let found = first.and_then(|class| {
                archetypes
                    .values()
                    .find(|archetype| archetype.npc_class.base.borrow().contains(&class))
                    .cloned()
            });
            found.or_else(|| archetypes.values().next().cloned())
        };
        if archetype.is_none() {
            all = false;
        }
        *ship.archetype.borrow_mut() = archetype;
    }
    all
}

fn dump_info(out: &mut String, info: &Rc<NpcShipInfo>) {
    let directives = info.npc_directives_info_base();
    let behavior = match info.behavior.borrow().as_ref() {
        Some(behavior) => {
            let parameters = (behavior.clone() as Rc<dyn Any>)
                .downcast::<MetaBehaviorParameters>()
                .ok();
            let zones = parameters
                .and_then(|parameters| parameters.zone.borrow().clone())
                .map_or("-".to_string(), |zones| {
                    zones
                        .iter()
                        .map(|zone| format!("{zone:08x}"))
                        .collect::<Vec<_>>()
                        .join(",")
                });
            format!(
                "{} {}",
                behavior.meta_behavior_info_base().r#type.get() as i32,
                zones
            )
        }
        None => "none".to_string(),
    };
    let _ = writeln!(
        out,
        " info {:08x} {} {} {} {} {} {:08x} {} {} [{}] {}",
        info.get_ship_archetype().value,
        info.loadout.get(),
        info.level.get(),
        f(info.despawn_time.get()),
        f(info.despawn_timer.get()),
        info.state_graph.get(),
        info.pilot.get().id,
        directives.controller.get(),
        info.voice.get(),
        ids(&directives.members),
        behavior
    );
}

fn enc_make(out: &mut String) {
    scenario(out, "enc-make");
    GameRandom::seed(41);
    for (zone, encounter, _) in zone_encounters() {
        let copy = Encounter::duplicate(&encounter);
        let formations = copy.formations.borrow().clone();
        for (index, formation) in formations.iter().enumerate() {
            if !choose_archetypes(formation) {
                let _ = writeln!(out, "zone {:08x} form {} no archetype", zone.zone, index);
                continue;
            }
            let mut ships = Vec::new();
            copy.make_ships(formation, &mut ships, &zone, 9);
            let _ = writeln!(
                out,
                "zone {:08x} form {} ships {}",
                zone.zone,
                index,
                ships.len()
            );
            for info in ships.iter() {
                dump_info(out, info);
                info.delete();
            }
        }
        copy.delete();
    }
    let _ = writeln!(out, "next {}", GameRandom::next(1000000));
}

fn enc_density(out: &mut String) {
    scenario(out, "enc-density");
    for (zone, encounter, _) in zone_encounters() {
        let copy = Encounter::duplicate(&encounter);
        let restrictions = zone.population.density_restrictions.borrow().clone();
        let place = Transform::from_translation(Zones::get_position(zone.zone));
        let mut results = Vec::new();
        for formation in copy.formations.borrow().iter() {
            choose_archetypes(formation);
            results.push(b(copy.check_density(place, &restrictions, formation)).to_string());
        }
        let _ = writeln!(
            out,
            "zone {:08x} {} [{}]",
            zone.zone,
            v(place.translation),
            results.join(" ")
        );
        copy.delete();
    }
}

fn dump_description(out: &mut String, description: &Rc<BattleEncounterDescription>) {
    let base = description.encounter_description_base();
    let _ = writeln!(
        out,
        "desc {} {} {} {} {:08x} {:08x} {} {} {} {} {} refs {}",
        base.kind as i32,
        base.mc_costume.get(),
        base.voice.get(),
        base.offer_base.get().value,
        base.offer_group.get().value,
        base.enemy_group.get().value,
        f(base.level.get()),
        base.reward.get(),
        f(base.reputation_hit.get()),
        f(base.reputation_reward.get()),
        base.mission_type.get().0,
        base.reference_count.get()
    );
    let _ = writeln!(
        out,
        " spawners {} {} {} {} active {} {} {} {} main {}",
        description.spawner.get_id(),
        description.pre_battle.get_id(),
        description.main_solars.get_id(),
        description.main_battle.get_id(),
        b(description.spawner.encounter_spawner_base().active.get()),
        b(description.pre_battle.encounter_spawner_base().active.get()),
        b(description
            .main_solars
            .encounter_spawner_base()
            .active
            .get()),
        b(description
            .main_battle
            .encounter_spawner_base()
            .active
            .get()),
        v(description.main_position())
    );
    let _ = writeln!(
        out,
        " pre {} {} {}",
        description.pre_battle.end_kind.get() as i32,
        description.pre_battle.end_value.get(),
        description.pre_battle.base.groups.base.borrow().len()
    );
}

const PARAMETERS: [EncounterTextParameter; 14] = [
    EncounterTextParameter::None,
    EncounterTextParameter::OfferGroup,
    EncounterTextParameter::HostileGroup,
    EncounterTextParameter::BigSolar,
    EncounterTextParameter::OtherSolar,
    EncounterTextParameter::CriticalLoot,
    EncounterTextParameter::TargetFullName,
    EncounterTextParameter::RewardMoney,
    EncounterTextParameter::FactionReward,
    EncounterTextParameter::FactionHit,
    EncounterTextParameter::TimeToReturnToBattle,
    EncounterTextParameter::MissionDifficulty,
    EncounterTextParameter::OfferBase,
    EncounterTextParameter::TargetSystem,
];

fn dump_parameters(out: &mut String, label: &str, description: &Rc<BattleEncounterDescription>) {
    for parameter in PARAMETERS {
        let formatted = FormattedText::new();
        let result = description.append_parameter(parameter, &formatted);
        let _ = writeln!(
            out,
            " {} {} {} {}",
            label,
            parameter as i32,
            b(result),
            text(&formatted)
        );
    }
}

fn solar_group(kind: SolarKind, index: i32) -> Rc<EncounterSolarGroup> {
    let group = EncounterSolarGroup::new();
    let solar = KillableSolar::new();
    solar.description_index.set(index);
    group.set_solar(solar);
    group.kind.set(kind);
    group
}

fn enc_battle(out: &mut String) {
    scenario(out, "enc-battle");
    for kind in [
        EncounterKind::DestroySolars,
        EncounterKind::AssassinateShip,
        EncounterKind::AssassinateSolar,
    ] {
        let description = description(kind);
        dump_description(out, &description);
        dump_parameters(out, "p", &description);
        description
            .main_battle
            .battle_ship_spawner_base()
            .position
            .set(Vector::new(100.0, -200.5, 3000.25));
        description
            .main_solars
            .position
            .set(Vector::new(-7.0, 8.0, 9.0));
        let _ = writeln!(out, " main {}", v(description.main_position()));
        description.main_solars.base.active.set(true);
        let _ = writeln!(out, " main {}", v(description.main_position()));
        description
            .main_solars
            .groups
            .borrow_mut()
            .push(solar_group(SolarKind::Defensive, 7));
        dump_parameters(out, "q", &description);
        description
            .main_solars
            .groups
            .borrow_mut()
            .push(solar_group(SolarKind::Big, 11));
        description
            .main_solars
            .groups
            .borrow_mut()
            .push(solar_group(SolarKind::KillableNeutral, 20));
        dump_parameters(out, "r", &description);
        description.add_reference();
        description.add_reference();
        description.release();
        let _ = writeln!(
            out,
            " refs {}",
            description
                .encounter_description_base()
                .reference_count
                .get()
        );
        objectives(out, &description);
        description.release();
        description.release();
        let _ = writeln!(
            out,
            " released {}",
            description
                .encounter_description_base()
                .reference_count
                .get()
        );
    }
}

fn objectives(out: &mut String, description: &Rc<BattleEncounterDescription>) {
    let parameters: Rc<dyn IEncounterTextParameters> = description.clone();
    let source = EncounterTextBase::new_rc();
    source.string_id.set(StringId(13050));
    source.parameters.borrow_mut().extend([
        EncounterTextParameter::OfferGroup,
        EncounterTextParameter::RewardMoney,
    ]);
    let source: Rc<dyn EncounterText> = source;
    let place = EncounterObjectiveFields::new_text_rc(&source);
    let _ = writeln!(
        out,
        " place {} {} {}",
        place.get_kind() as i32,
        place.encounter_objective_base_base().objective_kind.get() as i32,
        place
            .encounter_objective_base_base()
            .objective_state
            .get()
            .to_number()
    );
    place.set_target(SystemId::new(5), StringId(1101), Vector::new(1.0, 2.0, 3.0));
    let mut system = SystemId::none();
    let mut position = Vector::default();
    let _ = writeln!(
        out,
        " place system {} {:08x} position {} {}",
        b(place.get_system(&mut system)),
        system.value,
        b(place.get_position(&mut position)),
        v(position)
    );
    let _ = writeln!(out, " place text {}", text(&place.get_text(&parameters)));
    place.set_position(Vector::new(4.0, 5.0, 6.0));
    let _ = writeln!(out, " place cached {}", text(&place.get_text(&parameters)));
    let timed = EncounterTimedObjective::new();
    timed.encounter_text_base().string_id.set(StringId(13051));
    let _ = writeln!(
        out,
        " timed {} {}",
        timed.get_kind() as i32,
        timed
            .encounter_objective_base_base()
            .objective_state
            .get()
            .to_number()
    );
    for (seconds, target) in [
        (30, Vector::new(0.0, 0.0, 0.0)),
        (45, Vector::new(0.5, -0.5, 0.9)),
        (60, Vector::new(10.0, 0.0, 0.0)),
        (-3, Vector::new(0.0, 0.0, 2.0)),
    ] {
        timed.set_target_i32_system_id_string_id_vector(
            seconds,
            SystemId::new(6),
            StringId(1101),
            target,
        );
        let mut position = Vector::default();
        let found = timed.get_position(&mut position);
        let _ = writeln!(
            out,
            " timed {} near {} found {} {} {}",
            seconds,
            b(EncounterTimedObjective::is_near_origin(target)),
            b(found),
            v(position),
            text(&timed.get_text(&parameters))
        );
    }
    let objects = EncounterObjectsObjective::new(&source);
    let _ = writeln!(out, " objects {}", objects.get_kind() as i32);
    let list = EncounterObjectList::new();
    for (index, (target, state)) in [
        (true, EncounterObjectState::Alive),
        (false, EncounterObjectState::Alive),
        (true, EncounterObjectState::Destroyed),
        (true, EncounterObjectState::Carried),
        (true, EncounterObjectState::Alive),
    ]
    .into_iter()
    .enumerate()
    {
        let ship = EncounterShip::new();
        ship.base.object.set(ObjectId::new(500 + index as u32));
        ship.base.is_target.set(target);
        ship.base.state.set(state);
        list.base.borrow_mut().push(ship);
    }
    objects.set_objects(
        &list,
        &mut Vec::new(),
        SystemId::new(8),
        Vector::new(1.5, 2.5, 3.5),
    );
    let marked: Vec<String> = objects
        .marked_object_ids
        .borrow()
        .iter()
        .map(|id| id.value.to_string())
        .collect();
    let mut position = Vector::default();
    let found = objects.get_position(&mut position);
    let _ = writeln!(
        out,
        " objects marked [{}] {} {} {}",
        marked.join(" "),
        b(found),
        v(position),
        text(&objects.get_text(&parameters))
    );
    let table = EncounterRuleTable::new();
    let _ = writeln!(
        out,
        " table {} {}",
        b(table.contains_key(EncounterObjectiveKind::KillShips)),
        b(table.get(EncounterObjectiveKind::KillShips).is_some())
    );
    let _ = writeln!(
        out,
        " table {} {}",
        b(table.contains_key(EncounterObjectiveKind::KillShips)),
        table.base.borrow().len()
    );
    let objects_objective: Rc<dyn EncounterObjective> = objects.clone();
    let timed_objective: Rc<dyn EncounterObjective> = timed.clone();
    table.set(EncounterObjectiveKind::DestroyLoot, Some(objects_objective));
    table.set(
        EncounterObjectiveKind::ReturnToBattle,
        Some(timed_objective),
    );
    table.set(
        EncounterObjectiveKind::GuideToMainBattle,
        Some(place.clone()),
    );
    let kinds: Vec<String> = table
        .base
        .borrow()
        .iter()
        .map(|(kind, objective)| format!("{}:{}", *kind as i32, b(objective.is_some())))
        .collect();
    let _ = writeln!(
        out,
        " table [{}] {}",
        kinds.join(" "),
        table
            .require(EncounterObjectiveKind::ReturnToBattle)
            .get_kind() as i32
    );
    table.destruct();
    let kinds: Vec<String> = table
        .base
        .borrow()
        .iter()
        .map(|(kind, objective)| format!("{}:{}", *kind as i32, b(objective.is_some())))
        .collect();
    let _ = writeln!(
        out,
        " destructed [{}] {}",
        kinds.join(" "),
        text(&place.encounter_text_base().text)
    );
}

struct Recorder {
    this: Weak<Recorder>,
    state: Rc<MessageHandlerState>,
    log: RefCell<Vec<String>>,
}

impl Recorder {
    fn new() -> Rc<Recorder> {
        let recorder = Rc::new_cyclic(|this| Recorder {
            this: this.clone(),
            state: MessageHandlerState::new(&ContentModule::current().required_message_router()),
            log: RefCell::new(Vec::new()),
        });
        let handler: Rc<dyn IMessageHandler> = recorder.clone();
        <dyn IMessageHandler>::construct(&handler);
        let _ = recorder.this.upgrade();
        recorder
    }
    fn take(&self) -> String {
        let log = std::mem::take(&mut *self.log.borrow_mut());
        log.join(" | ")
    }
}

impl IMessageHandler for Recorder {
    fn message_handler_state(&self) -> Rc<MessageHandlerState> {
        self.state.clone()
    }
    fn receive_message(&self, message: Option<&Rc<dyn StateMachineMessage>>) {
        let text = match message {
            Some(message) => describe(message),
            None => "null".to_string(),
        };
        self.log.borrow_mut().push(text);
    }
    fn get_id(&self) -> u32 {
        self.state.id.get()
    }
}

fn describe(message: &Rc<dyn StateMachineMessage>) -> String {
    let any = message.clone() as Rc<dyn Any>;
    let header = format!(
        "{} {} {}",
        message.sender(),
        message.receiver(),
        message.delivery_state()
    );
    if let Ok(m) = any.clone().downcast::<EncounterShipDestroyedMessage>() {
        return format!("ShipDestroyed {} {}", header, m.base.object.value);
    }
    if let Ok(m) = any.clone().downcast::<EncounterShipGroupDestroyedMessage>() {
        return format!("ShipGroupDestroyed {} {}", header, m.base.object.value);
    }
    if let Ok(m) = any.clone().downcast::<EncounterShipLastDestroyedMessage>() {
        return format!("ShipLastDestroyed {} {}", header, m.base.object.value);
    }
    if let Ok(m) = any.clone().downcast::<EncounterSolarDestroyedMessage>() {
        return format!("SolarDestroyed {} {}", header, m.object.value);
    }
    if let Ok(m) = any.clone().downcast::<EncounterLootCreatedMessage>() {
        return format!(
            "LootCreated {} {} {}",
            header, m.base.object.value, m.base.ship.value
        );
    }
    if let Ok(m) = any.clone().downcast::<EncounterLootDestroyedMessage>() {
        return format!(
            "LootDestroyed {} {} {}",
            header, m.base.object.value, m.base.ship.value
        );
    }
    if let Ok(m) = any.clone().downcast::<EncounterLootVanishedMessage>() {
        return format!(
            "LootVanished {} {} {}",
            header, m.base.object.value, m.base.ship.value
        );
    }
    if let Ok(m) = any.clone().downcast::<EncounterLootAllGoneMessage>() {
        return format!(
            "LootAllGone {} {} {}",
            header, m.base.object.value, m.base.ship.value
        );
    }
    if let Ok(m) = any.clone().downcast::<TriggerMessage>() {
        return format!(
            "Trigger {} {} {} {} {}",
            header,
            m.trigger as i32,
            b(m.last),
            m.ship.value,
            m.group
        );
    }
    format!("Other {header}")
}

fn controller(message: Rc<dyn ControllerMessage>) -> Rc<dyn StateMachineEvent> {
    ControllerEvent::new(message)
}

fn destroyed(object: u32, kind: DestroyType, killer: u32) -> Rc<dyn StateMachineEvent> {
    let message = ObjectDestroyedMessage::new();
    message.object.set(ObjectId::new(object));
    message.r#type.set(kind);
    message.killer.set(ObjectId::new(killer));
    controller(message)
}

fn ship(
    object: u32,
    group: i32,
    role: EncounterShipRole,
    target: bool,
    hostile: bool,
) -> Rc<EncounterShip> {
    let ship = EncounterShip::new();
    ship.base.object.set(ObjectId::new(object));
    ship.group_id.set(group);
    ship.role.set(role);
    ship.base.is_target.set(target);
    ship.base.hostile.set(hostile);
    ship.base.state.set(EncounterObjectState::Alive);
    ship
}

fn list_ids(list: &Rc<EncounterObjectList>) -> String {
    list.base
        .borrow()
        .iter()
        .map(|object| object.get_object().value.to_string())
        .collect::<Vec<_>>()
        .join(" ")
}

fn states(list: &Rc<EncounterObjectList>) -> String {
    list.base
        .borrow()
        .iter()
        .map(|object| (object.encounter_object_base().state.get() as i32).to_string())
        .collect::<Vec<_>>()
        .join("")
}

fn enc_machines(out: &mut String) {
    scenario(out, "enc-machines");
    let recorder = Recorder::new();
    let owner = recorder.get_id();
    let _ = writeln!(out, "recorder {owner}");
    let ships = EncounterShipMachine::new(owner);
    let _ = writeln!(
        out,
        "ship machine {} state {}",
        ships.get_id(),
        ships.get_state()
    );
    ships.start();
    let roles = [
        EncounterShipRole::Defensive,
        EncounterShipRole::Big,
        EncounterShipRole::Defensive,
        EncounterShipRole::Defensive,
        EncounterShipRole::Big,
        EncounterShipRole::Defensive,
    ];
    for (index, role) in roles.iter().enumerate() {
        let record = ship(
            100 + index as u32,
            (index / 2) as i32,
            *role,
            index != 3,
            index != 5,
        );
        record.base.attitude.set(index as f32 * 0.25 - 1.0);
        ships.add(&record);
        record.base.state.set(EncounterObjectState::Destroyed);
    }
    let _ = writeln!(
        out,
        "ships [{}] {}",
        list_ids(&ships.ships),
        states(&ships.ships)
    );
    for role in [
        None,
        Some(EncounterShipRole::Defensive),
        Some(EncounterShipRole::Big),
    ] {
        for targets in [false, true] {
            let found =
                ships.find_role_state_targets_only(role, EncounterObjectState::Alive, targets);
            let _ = writeln!(
                out,
                "find {} {} [{}]",
                role.map_or(-1, |role| role as i32),
                b(targets),
                list_ids(&found)
            );
        }
    }
    for group in [-1, 0, 1, 2, 3] {
        let _ = writeln!(
            out,
            "group {} [{}]",
            group,
            list_ids(&ships.find_group(group))
        );
    }
    let _ = writeln!(
        out,
        "found {} {}",
        b(ships.find(ObjectId::new(102)).is_some()),
        b(ships.find(ObjectId::none()).is_some())
    );
    for object in [100, 101, 999, 103, 102, 104, 105, 100] {
        let handled = ships.handle_event(&destroyed(object, DestroyType::Fuse, 1), 0);
        let wrong = ships.handle_event(&destroyed(object, DestroyType::Fuse, 1), 1);
        let _ = writeln!(
            out,
            "destroy {} {} {} [{}] {}",
            object,
            b(handled),
            b(wrong),
            recorder.take(),
            states(&ships.ships)
        );
    }
    ships.process(&destroyed(103, DestroyType::Vanish, 0));
    let _ = writeln!(
        out,
        "process [{}] {}",
        recorder.take(),
        states(&ships.ships)
    );

    let solars = EncounterSolarMachine::new(owner);
    solars.start();
    let kinds = [
        SolarKind::Big,
        SolarKind::Defensive,
        SolarKind::Defensive,
        SolarKind::KillableNeutral,
        SolarKind::Background,
    ];
    for (index, kind) in kinds.iter().enumerate() {
        let record = EncounterSolar::new();
        record.base.object.set(ObjectId::new(200 + index as u32));
        record.base.state.set(EncounterObjectState::Alive);
        record.base.is_target.set(index % 2 == 0);
        record.kind.set(*kind);
        record.reputation.set(index as i32 * 3);
        solars.add(&record);
    }
    for kind in [
        SolarKind::None,
        SolarKind::Big,
        SolarKind::Defensive,
        SolarKind::KillableNeutral,
        SolarKind::Background,
    ] {
        for targets in [false, true] {
            let _ = writeln!(
                out,
                "solars {} {} [{}]",
                kind as i32,
                b(targets),
                list_ids(&solars.find_kind_state_targets_only(
                    kind,
                    EncounterObjectState::Alive,
                    targets
                ))
            );
        }
    }
    for object in [201, 201, 204, 7, 200] {
        let handled = solars.handle_event(&destroyed(object, DestroyType::Fuse, 0), 0);
        let _ = writeln!(
            out,
            "solar {} {} [{}] {}",
            object,
            b(handled),
            recorder.take(),
            states(&solars.solars)
        );
    }

    let loot = EncounterLootMachine::new(owner);
    loot.start();
    let goals = [
        LootGoal::Destroy,
        LootGoal::Tractor,
        LootGoal::Return,
        LootGoal::Destroy,
        LootGoal::Tractor,
    ];
    for (index, goal) in goals.iter().enumerate() {
        let record = EncounterLoot::new();
        record.base.object.set(ObjectId::new(300 + index as u32));
        record.base.state.set(EncounterObjectState::Alive);
        record.goal.set(*goal);
        record.kind.set(if index < 3 {
            EncounterPartKind::CriticalLoot
        } else {
            EncounterPartKind::BonusLoot
        });
        record
            .owner
            .set(ObjectId::new(if index % 2 == 0 { 100 } else { 101 }));
        record.carrier_client.set(ClientId::new(index as u32 % 3));
        record.count.set(index as i32 + 1);
        loot.add(&record);
        let _ = writeln!(out, "loot add {} [{}]", 300 + index, recorder.take());
    }
    let goal_options = [
        None,
        Some(LootGoal::Destroy),
        Some(LootGoal::Tractor),
        Some(LootGoal::Return),
    ];
    let kind_options = [
        None,
        Some(EncounterPartKind::CriticalLoot),
        Some(EncounterPartKind::BonusLoot),
    ];
    let state_options = [
        None,
        Some(EncounterObjectState::Alive),
        Some(EncounterObjectState::Carried),
    ];
    for goal in goal_options {
        for kind in kind_options {
            for owner_id in [0, 100, 101] {
                for state in state_options {
                    for client in [0, 1, 2] {
                        let found = loot.find_loot_goal_encounter_part_kind_object_id_encounter_object_state_client_id(goal, kind, ObjectId::new(owner_id), state, ClientId::new(client));
                        let _ = writeln!(
                            out,
                            "lootfind {} {} {} {} {} [{}]",
                            goal.map_or(-1, |goal| goal as i32),
                            kind.map_or(-1, |kind| kind as i32),
                            owner_id,
                            state.map_or(-1, |state| state as i32),
                            client,
                            list_ids(&found)
                        );
                    }
                }
            }
        }
    }
    for (object, kind) in [
        (300, DestroyType::Fuse),
        (301, DestroyType::Vanish),
        (302, DestroyType::Tractored),
        (303, DestroyType::Fuse),
        (999, DestroyType::Fuse),
        (300, DestroyType::Vanish),
    ] {
        let handled = loot.handle_event(&destroyed(object, kind, 42), 0);
        let _ = writeln!(
            out,
            "lootdestroy {} {} {} [{}] {}",
            object,
            kind as i32,
            b(handled),
            recorder.take(),
            states(&loot.loot)
        );
    }
    let docked = DockedMessage::new();
    docked.ship.set(ObjectId::new(100));
    let _ = writeln!(
        out,
        "docked {} [{}]",
        b(loot.handle_event(&controller(docked), 0)),
        recorder.take()
    );
    let unloaded: Rc<dyn ControllerMessage> = Rc::new_cyclic(|this| SystemUnloadedMessage {
        this: this.clone(),
        base: ControllerMessageBase::new(),
        system: SystemId::new(3),
    });
    let _ = writeln!(
        out,
        "unloaded {} [{}] {}",
        b(loot.handle_event(&controller(unloaded), 0)),
        recorder.take(),
        states(&loot.loot)
    );

    ships.delete();
    solars.delete();
    loot.delete();
    let _ = writeln!(out, "deleted [{}]", recorder.take());
}

fn deliver(out: &mut String, recorder: &Rc<Recorder>) {
    let router = (ContentModule::current().required_message_router() as Rc<dyn Any>)
        .downcast::<TimerMessageRouter>()
        .unwrap_or_else(|_| panic!("the router is no timer router"));
    while router.messages.count() > 0 {
        let timer = TimerExpiredMessage::new();
        timer.id.set(router.timer_id);
        router.timer_expired(&timer);
    }
    let _ = writeln!(out, " delivered [{}]", recorder.take());
}

fn enc_triggers(out: &mut String) {
    scenario(out, "enc-triggers");
    server();
    let recorder = Recorder::new();
    let list = EncounterObjectList::new();
    let roles = [
        EncounterShipRole::Big,
        EncounterShipRole::Defensive,
        EncounterShipRole::Big,
        EncounterShipRole::Defensive,
    ];
    for (index, role) in roles.iter().enumerate() {
        let record = ship(400 + index as u32, 0, *role, true, index != 1);
        list.base.borrow_mut().push(record);
    }
    for count in [-1, 0, 1, 2, 3, 4] {
        let trigger = ShipCountTrigger::new(
            BattleTrigger::PreBattleEnd,
            recorder.get_id(),
            list.clone(),
            count,
        );
        trigger.base.group.set(count * 10);
        let _ = writeln!(
            out,
            "count {} alive {} id {} state {}",
            count,
            trigger.count_ships(),
            trigger.get_id(),
            trigger.get_state()
        );
        trigger.start();
        let _ = writeln!(out, " started {}", trigger.get_state());
        list.base.borrow()[0]
            .encounter_object_base()
            .state
            .set(EncounterObjectState::Destroyed);
        trigger.process(&destroyed(400, DestroyType::Fuse, 0));
        let _ = writeln!(
            out,
            " destroyed {} alive {}",
            trigger.get_state(),
            trigger.count_ships()
        );
        list.base.borrow()[0]
            .encounter_object_base()
            .state
            .set(EncounterObjectState::Alive);
        deliver(out, &recorder);
        trigger.delete();
    }
    for percent in [-5, 0, 50, 100] {
        let trigger = ShipHealthTrigger::new(
            BattleTrigger::MainBattleSpawn,
            recorder.get_id(),
            list.clone(),
            percent,
            EncounterShipRole::Big,
        );
        let _ = writeln!(
            out,
            "health {} lowest {} state {}",
            percent,
            trigger.lowest_health(),
            trigger.get_state()
        );
        trigger.start();
        let _ = writeln!(out, " started {}", trigger.get_state());
        deliver(out, &recorder);
        trigger.delete();
    }
}

fn enc_update(out: &mut String) {
    scenario(out, "enc-update");
    GameRandom::seed(53);
    for (zone, encounter, _) in zone_encounters() {
        let copy = Encounter::duplicate(&encounter);
        for time in [0.0f32, 1.0, 50.0, 50.5, 200.0, 1000.0] {
            let result = copy.update(time);
            let formations: Vec<String> = copy
                .formations
                .borrow()
                .iter()
                .map(|formation| {
                    format!(
                        "{:08x}/{}/{}/{}",
                        formation.faction.get().value,
                        formation.created_since_reroll.get(),
                        formation.spawned.borrow().len(),
                        weights(&formation.factions)
                    )
                })
                .collect();
            let _ = writeln!(
                out,
                "zone {:08x} {} {} {} {} [{}]",
                zone.zone,
                f(time),
                b(result),
                copy.permutation.get(),
                f(copy.last_update_time.get()),
                formations.join(" ")
            );
        }
        copy.delete();
    }
    let _ = writeln!(out, "next {}", GameRandom::next(1000000));
}

pub fn dump(out: &mut String, wanted: &dyn Fn(&str) -> bool) {
    let scenarios: [Scenario; 13] = [
        ("enc-names", enc_names),
        ("enc-text", enc_text),
        ("enc-arrival", enc_arrival),
        ("enc-creation", enc_creation),
        ("enc-load", enc_load),
        ("enc-difficulty", enc_difficulty),
        ("enc-zones", enc_zones),
        ("enc-pick", enc_pick),
        ("enc-factions", enc_factions),
        ("enc-make", enc_make),
        ("enc-density", enc_density),
        ("enc-battle", enc_battle),
        ("enc-machines", enc_machines),
    ];
    for (name, run) in scenarios {
        if wanted(name) {
            run(out);
        }
    }
    if wanted("enc-triggers") {
        enc_triggers(out);
    }
    if wanted("enc-update") {
        enc_update(out);
    }
}
