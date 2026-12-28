use crate::common::FrameTiming;
use crate::flight::PlayerControls;
use crate::interface::RichText;
use crate::test::Autopilot;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;
use glam::Vec3;
use indexmap::IndexMap;
use liberty_files::file_systems::FileSystem;
use liberty_files::ini::IniReader;
use liberty_game::TestHooks;
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeId;
use liberty_game::common::ArchetypeRoot;
use liberty_game::common::IdString;
use liberty_game::common::Loadout;
use liberty_game::common::NicknameId;
use liberty_game::common::ObjectId;
use liberty_game::common::Reputation;
use liberty_game::common::ReputationGroupId;
use liberty_game::common::Side;
use liberty_game::common::StringId;
use liberty_game::common::SystemId;
use liberty_game::common::WeightedVector;
use liberty_game::content::ContentData;
use liberty_game::content::ContentModule;
use liberty_game::content::ControlledObject;
use liberty_game::content::DirectiveList;
use liberty_game::content::Factions;
use liberty_game::content::NpcDirectives;
use liberty_game::content::NpcNameInfo;
use liberty_game::content::NpcNames;
use liberty_game::content::NpcObjectInfo;
use liberty_game::content::NpcReputation;
use liberty_game::content::NpcReputationInfo;
use liberty_game::content::NpcShip;
use liberty_game::content::NpcShipInfo;
use liberty_game::content::ShipClasses;
use liberty_game::content::directives::NpcDirectiveBase;
use liberty_game::content::directives::NpcDirectiveType;
use liberty_game::content::encounters::Encounter;
use liberty_game::content::personalities::Pilots;
use liberty_game::content::systems::SystemInfo;
use liberty_game::server::GameApi;
use liberty_game::server::Reputations;
use liberty_game::server::ShipAiDirectivePriority;
use liberty_game::server::StateGraphs;
use liberty_game::server::StateGraphsGraphType;
use liberty_game::server::space::EquipmentRequest;
use liberty_game::server::space::SpaceObjects;
use liberty_game::server::space::SpaceObjectsEquipmentInfo;
use liberty_game::server::space::SpaceObjectsEquipmentInfoBase;
use liberty_game::server::space::StarSystems;
use liberty_game::server::space::StarSystemsZoneEnumerator;
use liberty_game::server::space::StarSystemsZoneEnumeratorBase;
use liberty_platform::DotNetRandom;
use liberty_platform::FloatConversion;
use liberty_platform::clock;
use std::cell::RefCell;
use std::collections::HashSet;
use std::collections::VecDeque;
use std::rc::Rc;
use std::rc::Weak;

const STARTING_SHIPS: usize = 50;
const LARGE_EVERY: usize = 5;
const UNLIMITED: usize = 0;
const AVERAGED_SECONDS: usize = 10;
const SLOWEST_SECOND: f64 = 3000.0;
const SPAWN_MILLISECONDS: f64 = 150.0;
const SEED: i32 = 1;
const NEAREST_POINT: f32 = 1000.0;
const FARTHEST_POINT: f32 = 3500.0;
const LEASH_DISTANCE: f32 = FARTHEST_POINT + 1000.0;
const WAYPOINT_RANGE: f32 = 300.0;
const WAYPOINTS: i32 = 8;
const HOSTILE: f32 = -1.0;
const NEUTRAL: f32 = 0.0;
const NONE: &str = "-";

#[derive(Clone)]
struct Entry {
    ship: String,
    loadout: String,
    pilot: String,
    job: String,
    state_graph: String,
    faction: String,
}

impl Entry {
    fn line(&self) -> String {
        format!(
            "{:<20} {:<40} {:<36} {:<22} {:<10} {}",
            self.ship, self.loadout, self.pilot, self.job, self.state_graph, self.faction
        )
    }
    fn key(&self) -> (String, String) {
        (self.ship.to_lowercase(), self.loadout.to_lowercase())
    }
    fn ship_id(&self) -> ArchetypeId {
        let mut ship = ArchetypeId::none();
        GameApi::get_ship_id(&mut ship, Some(&self.ship));
        ship
    }
    fn ship_name(&self) -> String {
        text(
            Archetype::get_ship(self.ship_id()).map_or(StringId::None, |ship| {
                ship.archetype_root_base().ids_name.get()
            }),
        )
    }
}

struct Living {
    id: ObjectId,
    vibe: i32,
    ship: Rc<NpcShip>,
}

struct Combatant {
    npc_ship: u32,
    faction: String,
    job: IdString,
}

struct ZoneEncounters {
    this: Weak<Self>,
    base: StarSystemsZoneEnumeratorBase,
    encounters: IndexMap<u32, Rc<Encounter>>,
    found: RefCell<Vec<Combatant>>,
}

impl StarSystemsZoneEnumerator for ZoneEncounters {
    fn star_systems_zone_enumerator_base(&self) -> &StarSystemsZoneEnumeratorBase {
        &self.base
    }
    fn star_systems_zone_enumerator_rc(&self) -> Rc<dyn StarSystemsZoneEnumerator> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn zone(&self, _id: u32, ini: &mut IniReader) {
        let mut found = self.found.borrow_mut();
        let mut encounter: Option<Rc<Encounter>> = None;
        let factions = WeightedVector::new();
        while ini.read_value() {
            if encounter.is_some() && ini.is_value("faction") {
                factions
                    .base
                    .borrow_mut()
                    .push((Reputation::get_id(&ini.get_string(0)), ini.get_float(1)));
                continue;
            }
            collect(encounter.take(), &factions, &mut found);
            if ini.is_value("encounter")
                && let Some(known) = self
                    .encounters
                    .get(&NicknameId::create(Some(&ini.get_string(0))))
            {
                let copy = Encounter::duplicate(known);
                copy.set_difficulty(FloatConversion::float_to_int(ini.get_float(1)));
                encounter = Some(copy);
                factions.base.borrow_mut().clear();
            }
        }
        collect(encounter, &factions, &mut found);
    }
}

fn collect(
    encounter: Option<Rc<Encounter>>,
    factions: &Rc<WeightedVector<ReputationGroupId>>,
    found: &mut Vec<Combatant>,
) {
    let Some(encounter) = encounter else {
        return;
    };
    if encounter.factions.base.borrow().is_empty() {
        encounter.factions.copy_from(factions);
    }
    let formations = encounter.formations.borrow().clone();
    let mut archetypes = Vec::new();
    for formation in &formations {
        encounter.update_factions(formation);
        for &(faction, _) in formation.factions.base.borrow().iter() {
            let mut nickname = String::new();
            Reputation::get_nickname(&mut nickname, faction);
            for ship in formation.ships.borrow().iter() {
                let mut add = |npc_ship| {
                    found.push(Combatant {
                        npc_ship,
                        faction: nickname.clone(),
                        job: ship.pilot.get(),
                    })
                };
                if ship.npc_ship_archetype.get().id != 0 {
                    add(ship.npc_ship_archetype.get().id);
                    continue;
                }
                Factions::find_npc_ship_archetypes(faction, &ship.classes, &mut archetypes);
                for archetype in &archetypes {
                    add(archetype.nickname.get().get_id());
                }
            }
        }
    }
    encounter.delete();
}

fn text(id: StringId) -> String {
    RichText::try_find_string(id).unwrap_or_else(|| format!("#{}", id.0))
}

fn optional(nickname: &str) -> IdString {
    if nickname == NONE {
        IdString::new()
    } else {
        IdString::new_name(Some(nickname))
    }
}

fn number(name: &str) -> Option<f64> {
    TestDriver::variable(name).and_then(|text| text.trim().parse().ok())
}

fn setting(name: &str, fallback: usize) -> usize {
    TestDriver::variable(name)
        .and_then(|text| text.trim().parse().ok())
        .unwrap_or(fallback)
}

fn read_sections(
    files: &[String],
    header: &str,
    mut read: impl FnMut(u32, &dyn Fn(&str) -> String),
) {
    for file in files {
        let mut ini = IniReader::new();
        if !ContentData::open_ini(Some(file), &mut ini) {
            continue;
        }
        while ini.read_header() {
            if !ini.is_header(header) {
                continue;
            }
            let mut values: IndexMap<String, String> = IndexMap::new();
            while ini.read_value() {
                values
                    .entry(ini.name().to_ascii_lowercase())
                    .or_insert_with(|| ini.get_string(0));
            }
            read(
                NicknameId::create(values.get("nickname").map(String::as_str)),
                &|name| {
                    values
                        .get(name)
                        .cloned()
                        .unwrap_or_else(|| NONE.to_string())
                },
            );
        }
    }
}

fn read_encounters(system: SystemId) -> IndexMap<u32, Rc<Encounter>> {
    let mut encounters = IndexMap::new();
    let mut ini = IniReader::new();
    GameApi::build_system_reader(&mut ini, system);
    while ini.read_header() {
        if !ini.is_header("EncounterParameters") || !ini.read_value() {
            continue;
        }
        let nickname = NicknameId::create(Some(&ini.value()));
        let mut file = IniReader::new();
        if ini.read_value() && ContentData::open_ini(Some(&ini.value()), &mut file) {
            encounters.insert(nickname, Encounter::new_ini_system(&mut file, system));
        }
    }
    encounters
}

fn zone_encounter_ships() -> Vec<Entry> {
    let mut names = IndexMap::new();
    read_sections(
        &ContentData::with_npc_ship_files(|files| files.borrow().clone()),
        "NPCShipArch",
        |id, value| {
            let entry = Entry {
                ship: value("ship_archetype"),
                loadout: value("loadout"),
                pilot: value("pilot"),
                job: String::new(),
                state_graph: value("state_graph"),
                faction: String::new(),
            };
            names.entry(id).or_insert(entry);
        },
    );
    let mut jobs = IndexMap::new();
    read_sections(
        &ContentData::with_pilot_files(|files| files.borrow().clone()),
        "JobBlock",
        |id, value| {
            jobs.entry(id).or_insert_with(|| value("nickname"));
        },
    );
    let mut entries = Vec::new();
    for &system in SystemInfo::get_all().keys() {
        let zones = Rc::new_cyclic(|this| ZoneEncounters {
            this: this.clone(),
            base: StarSystemsZoneEnumeratorBase::new(),
            encounters: read_encounters(system),
            found: RefCell::default(),
        });
        let enumerator: Rc<dyn StarSystemsZoneEnumerator> = zones.clone();
        StarSystems::enumerate_zones(system, &enumerator);
        for combatant in zones.found.take() {
            if let Some(ship) = names.get(&combatant.npc_ship) {
                let job = jobs
                    .get(&combatant.job.id)
                    .cloned()
                    .unwrap_or_else(|| NONE.to_string());
                entries.push(Entry {
                    job,
                    faction: combatant.faction,
                    ..ship.clone()
                });
            }
        }
    }
    entries.sort_by_cached_key(|entry| entry.line().encode_utf16().collect::<Vec<_>>());
    let mut known = HashSet::new();
    entries.retain(|entry| known.insert(entry.key()));
    entries
}

fn read_ship_list(variable: &str) -> Option<Vec<Entry>> {
    let file = TestDriver::variable(variable).unwrap_or_default();
    let Ok(bytes) = FileSystem::read_all_bytes(&file) else {
        TestDriver::finish(false, Some(&format!("no ship list {variable} ({file})")));
        return None;
    };
    let mut entries = Vec::new();
    for (index, line) in String::from_utf8_lossy(&bytes).lines().enumerate() {
        let fields: Vec<String> = line
            .split('#')
            .next()
            .unwrap_or_default()
            .split_whitespace()
            .map(str::to_string)
            .collect();
        if fields.is_empty() {
            continue;
        }
        let entry = <[String; 6]>::try_from(fields).ok().map(
            |[ship, loadout, pilot, job, state_graph, faction]| Entry {
                ship,
                loadout,
                pilot,
                job,
                state_graph,
                faction,
            },
        );
        let known = |entry: &Entry| {
            Archetype::get_ship(entry.ship_id()).is_some()
                && Loadout::get(Loadout::get_id(Some(&entry.loadout))).is_some()
                && Reputation::get_id(&entry.faction) != ReputationGroupId::none()
        };
        let Some(entry) = entry.filter(known) else {
            TestDriver::finish(
                false,
                Some(&format!(
                    "{file} line {}: not a known ship, loadout, pilot, job, state graph and faction",
                    index + 1
                )),
            );
            return None;
        };
        entries.push(entry);
    }
    if entries.is_empty() {
        TestDriver::finish(false, Some(&format!("{file} names no ships")));
        return None;
    }
    Some(entries)
}

fn write_ships(file: &str, mut entries: Vec<Entry>, head: &[&str], random: &mut DotNetRandom) {
    for index in (1..entries.len()).rev() {
        entries.swap(index, random.next_max(index as i32 + 1) as usize);
    }
    let mut lines: Vec<String> = head.iter().map(|line| line.to_string()).collect();
    lines.extend(entries.iter().map(|entry| {
        format!(
            "{}  # {}, {}",
            entry.line(),
            entry.ship_name(),
            text(Reputation::get_name(Reputation::get_id(&entry.faction)))
        )
    }));
    FileSystem::write_all_bytes(file, (lines.join("\n") + "\n").as_bytes())
        .expect("The ship list cannot be written.");
}

fn write_ship_list(zone_file: &str) {
    let zone = zone_encounter_ships();
    let large_file = TestDriver::variable("LIBERTY_TEST_WRITE_LARGE_SHIPS");
    let large = if large_file.is_some() {
        read_ship_list("LIBERTY_TEST_SHIPS")
    } else {
        None
    };
    let (Some(large_file), Some(mut large)) = (large_file, large) else {
        TestDriver::finish(
            false,
            Some("no LIBERTY_TEST_WRITE_LARGE_SHIPS or large ship list to write"),
        );
        return;
    };
    let mut known: HashSet<_> = zone.iter().map(Entry::key).collect();
    large.retain(|entry| known.insert(entry.key()));
    let written = format!(
        "ship lists written: {} from the zone encounters, {} other large ships, each shuffled with seed {SEED}",
        zone.len(),
        large.len()
    );
    let mut random = DotNetRandom::new(SEED);
    write_ships(
        zone_file,
        zone,
        &[
            "# The benchmark's zone-encounter ships: every faction and NPC ship the zone encounters spawn, one per ship and",
            "# loadout. Four of every five spawns come from here, in this order and then again from the top. One ship a line:",
            "# ship archetype, loadout, pilot, pilot job, state graph and faction, by nickname (- for no job). After # the",
            "# ship's and faction's names. Made by Benchmark --write-ships.",
        ],
        &mut random,
    );
    write_ships(
        &large_file,
        large,
        &[
            "# The benchmark's other ships: every large ship loadout not among the zone-encounter ships, story ships",
            "# included. Every fifth spawn comes from here, in this order and then again from the top. One ship a line, as in",
            "# Ships.txt. Made by Benchmark --write-ships.",
        ],
        &mut random,
    );
    TestDriver::report(&written);
    TestDriver::finish(true, None);
}

#[derive(Default)]
struct Hits {
    count: i32,
    attackers: HashSet<ObjectId>,
}

struct Benchmark {
    zone_ships: Vec<Entry>,
    large_ships: Vec<Entry>,
    living: Vec<Living>,
    returning: HashSet<ObjectId>,
    random: DotNetRandom,
    wander: DotNetRandom,
    target: usize,
    most_npcs: usize,
    spawn_index: usize,
    destroyed: usize,
    spawned: usize,
    replacements: usize,
    player_vibe: i32,
    center: Vec3,
    system: Rc<SystemInfo>,
}

impl Benchmark {
    fn tick(&mut self) {
        self.prune();
        let growth = usize::from(self.most_npcs == UNLIMITED || self.target < self.most_npcs);
        self.target += growth;
        let needed = self.target.saturating_sub(self.living.len());
        for _ in 0..needed {
            if !self.spawn() {
                return;
            }
        }
        self.spawned += needed;
        self.replacements += needed.saturating_sub(growth);
        let living = &self.living;
        self.returning
            .retain(|&id| living.iter().any(|living| living.id == id));
        for living in &self.living {
            let mut position = Vec3::default();
            SpaceObjects::get_location(living.id, &mut position);
            if (position - self.center).length() > LEASH_DISTANCE {
                if self.returning.insert(living.id) {
                    Self::send(
                        &living.ship,
                        1,
                        ShipAiDirectivePriority::HoldFire,
                        self.center,
                        &mut self.wander,
                    );
                }
            } else if living.ship.directives_done() {
                self.returning.remove(&living.id);
                Self::send(
                    &living.ship,
                    WAYPOINTS,
                    ShipAiDirectivePriority::MayFight,
                    self.center,
                    &mut self.wander,
                );
            }
        }
    }
    fn prune(&mut self) {
        let before = self.living.len();
        self.living
            .retain(|living| SpaceObjects::exists_and_alive(living.id));
        self.destroyed += before - self.living.len();
    }
    fn spawn(&mut self) -> bool {
        let index = self.spawn_index;
        self.spawn_index += 1;
        let entry = if index % LARGE_EVERY == LARGE_EVERY - 1 {
            self.large_ships[index / LARGE_EVERY % self.large_ships.len()].clone()
        } else {
            self.zone_ships[(index - (index + 1) / LARGE_EVERY) % self.zone_ships.len()].clone()
        };
        let faction = Reputation::get_id(&entry.faction);
        let info = NpcShipInfo::new();
        info.base.ship_archetype.set(entry.ship_id());
        info.loadout.set(Loadout::get_id(Some(&entry.loadout)));
        *info.base.base.nickname.borrow_mut() = entry.loadout.clone();
        ShipClasses::get(info.base.ship_archetype.get(), &info.base.members);
        info.state_graph.set(StateGraphs::get_state_graph(
            Some(&entry.state_graph),
            StateGraphsGraphType::Leader,
        ));
        info.pilot.set(optional(&entry.pilot));
        Pilots::apply(info.pilot.get(), optional(&entry.job), &info.personality);
        let reputation = NpcReputationInfo::new();
        NpcNames::pick_gender(faction, &reputation);
        if NpcNames::create(faction, NpcNameInfo::new(), &reputation, true) {
            NpcShipInfo::pick_looks(faction, reputation.gender.get(), &info);
        }
        reputation.affiliation.set(faction);
        info.base
            .controller
            .set(ContentModule::current().space_pop_controller.get());
        let mut object = None;
        NpcReputation::create(&reputation, &mut object);
        *info.base.base.reputation.object.borrow_mut() = object;
        info.position
            .set(Self::sphere_point(self.center, &mut self.random));
        let (_, created) = self.system.create_ship(&info, ObjectId::none());
        info.delete();
        let mut vibe = -1;
        let Some(ship) =
            created.filter(|ship| SpaceObjects::get_reputation(ship.get_id(), &mut vibe))
        else {
            TestDriver::finish(
                false,
                Some(&format!(
                    "{} with {} of {} was not made",
                    entry.ship, entry.loadout, entry.faction
                )),
            );
            return false;
        };
        for other in
            std::iter::once(self.player_vibe).chain(self.living.iter().map(|living| living.vibe))
        {
            let wanted = if other == self.player_vibe {
                NEUTRAL
            } else {
                HOSTILE
            };
            Reputations::set_attitude(vibe, other, wanted);
            Reputations::set_attitude(other, vibe, wanted);
            let (mut attitude, mut back) = (0.0, 0.0);
            if !Reputations::get_attitude(vibe, other, &mut attitude)
                || !Reputations::get_attitude(other, vibe, &mut back)
                || attitude != wanted
                || back != wanted
            {
                TestDriver::finish(
                    false,
                    Some(&format!(
                        "{} does not have attitude {wanted} to vibe {other} ({attitude}, {back})",
                        entry.ship
                    )),
                );
                return false;
            }
        }
        let uncloak = SpaceObjectsEquipmentInfoBase::new_rc();
        uncloak.r#type.set(EquipmentRequest::EquipmentCloak);
        let uncloak: Rc<dyn SpaceObjectsEquipmentInfo> = uncloak;
        SpaceObjects::activate_equipment(ship.get_id(), &uncloak);
        Self::send(
            &ship,
            WAYPOINTS,
            ShipAiDirectivePriority::MayFight,
            self.center,
            &mut self.wander,
        );
        self.living.push(Living {
            id: ship.get_id(),
            vibe,
            ship,
        });
        TestDriver::report(&format!(
            "spawn {}: {} ({}, loadout {}, {}) from {} ({})",
            index + 1,
            entry.ship_name(),
            entry.ship,
            entry.loadout,
            entry.state_graph,
            text(Reputation::get_name(faction)),
            entry.faction
        ));
        true
    }
    fn sphere_point(center: Vec3, random: &mut DotNetRandom) -> Vec3 {
        let mut coordinate = || random.next_double() as f32 * 2.0 - 1.0;
        let direction = loop {
            let direction = Vec3::new(coordinate(), coordinate(), coordinate());
            if (0.0001..=1.0).contains(&direction.length_squared()) {
                break direction;
            }
        };
        let cube = |distance: f32| distance as f64 * distance as f64 * distance as f64;
        let (nearest, farthest) = (cube(NEAREST_POINT), cube(FARTHEST_POINT));
        let radius = (nearest + random.next_double() * (farthest - nearest)).cbrt() as f32;
        center + direction / direction.length() * radius
    }
    fn send(
        ship: &Rc<NpcShip>,
        points: i32,
        priority: ShipAiDirectivePriority,
        center: Vec3,
        random: &mut DotNetRandom,
    ) {
        let directives = DirectiveList::new();
        for _ in 0..points {
            let waypoint = NpcDirectiveBase::create_with_priority_npc_directive_type_npc_goto_directive_directive_priority(NpcDirectiveType::GotoPosition, priority);
            waypoint.set_target_vector_f32_f32_object_id_bool_bool(
                Self::sphere_point(center, random),
                WAYPOINT_RANGE,
                -1.0,
                ObjectId::none(),
                true,
                false,
            );
            waypoint
                .npc_goto_directive_base()
                .operation
                .keep_moving
                .set(true);
            directives.base.borrow_mut().push(waypoint);
        }
        ship.set_directives(&directives, priority);
    }
    fn status(&self) -> String {
        let player = Autopilot::player_object().get_id();
        let targeting = std::iter::once(player)
            .chain(self.living.iter().map(|living| living.id))
            .filter(|&ship| {
                let mut target = ObjectId::none();
                SpaceObjects::get_target(ship, &mut target);
                target.is_valid()
            })
            .count();
        let mut hull = 0.0;
        SpaceObjects::get_relative_health(player, &mut hull);
        let farthest = self.living.iter().fold(0.0f32, |farthest, living| {
            let mut position = Vec3::default();
            SpaceObjects::get_location(living.id, &mut position);
            farthest.max((position - self.center).length())
        });
        format!(
            "{targeting} with a target, player hull {:.1}%; farthest ship {farthest:.0} m from the hole, {} returning",
            hull * 100.0,
            self.returning.len()
        )
    }
}

pub struct BenchmarkRoute;

impl BenchmarkRoute {
    pub const ROUTE: TestRoute = TestRoute {
        skips_menu: true,
        ..TestRoute::new("benchmark", || Box::pin(Self::run()))
    };
    fn begin(most_npcs: usize, target: usize) -> Option<Benchmark> {
        PlayerControls::set_throttle(0.0);
        let player = Autopilot::player_object().get_id();
        let mut system_id = SystemId::none();
        SpaceObjects::get_system(player, &mut system_id);
        let system = SystemInfo::get(system_id);
        let center_name = TestDriver::variable("LIBERTY_TEST_TARGET");
        let mut player_vibe = 0;
        let mut center = Vec3::default();
        let placed = system.is_some()
            && SpaceObjects::get_reputation(player, &mut player_vibe)
            && center_name.as_ref().is_some_and(|name| {
                SpaceObjects::get_location(ObjectId::from_nickname(Some(name)), &mut center)
            });
        let (Some(system), Some(center_name), true) = (system, center_name, placed) else {
            TestDriver::finish(
                false,
                Some(
                    "the player's ship has no system or reputation, or LIBERTY_TEST_TARGET is not in its system",
                ),
            );
            return None;
        };
        if let Some(file) = TestDriver::variable("LIBERTY_TEST_WRITE_SHIPS") {
            write_ship_list(&file);
            return None;
        }
        Autopilot::protect();
        let zone_ships = read_ship_list("LIBERTY_TEST_SHIPS")?;
        let large_ships = read_ship_list("LIBERTY_TEST_LARGE_SHIPS")?;
        TestDriver::report(&format!(
            "ship lists: {} zone-encounter ships for four spawns in five, {} others for every fifth, all wandering a sphere of {NEAREST_POINT:.0} to {FARTHEST_POINT:.0} m around {center_name}",
            zone_ships.len(),
            large_ships.len()
        ));
        Some(Benchmark {
            zone_ships,
            large_ships,
            living: Vec::new(),
            returning: HashSet::new(),
            random: DotNetRandom::new(SEED),
            wander: DotNetRandom::new(SEED + 1),
            target,
            most_npcs,
            spawn_index: 0,
            destroyed: 0,
            spawned: 0,
            replacements: 0,
            player_vibe,
            center,
            system,
        })
    }
    async fn run() {
        let most_npcs = setting("LIBERTY_TEST_MAX_SHIPS", UNLIMITED);
        let target = setting("LIBERTY_TEST_MIN_SHIPS", STARTING_SHIPS);
        let target = if most_npcs == UNLIMITED {
            target
        } else {
            target.min(most_npcs)
        };
        let spawn_seconds = number("LIBERTY_TEST_SPAWN_MS")
            .filter(|&time| time >= 0.0)
            .unwrap_or(SPAWN_MILLISECONDS)
            / 1000.0;
        let slowest_second = number("LIBERTY_TEST_STOP_MS")
            .filter(|&time| time > 0.0)
            .unwrap_or(SLOWEST_SECOND);
        let hits = Rc::new(RefCell::new(Hits::default()));
        let counted = hits.clone();
        TestHooks::add_munition_hit(Rc::new(move |attacker, _, _| {
            let mut hits = counted.borrow_mut();
            hits.count += 1;
            hits.attackers.insert(attacker);
        }));

        RouteSteps::when(TestDriver::in_control_in_space).await;
        let Some(mut benchmark) = Side::Server.run(|| Self::begin(most_npcs, target)) else {
            return;
        };
        Side::Server.run(|| benchmark.tick());
        benchmark.spawned = 0;
        benchmark.replacements = 0;
        let mut second_start = clock::timestamp();
        let mut last_time = FrameTiming::total_time();
        let (mut spawn_time, mut spawning, mut second_time) = (0.0, 0.0, 0.0);
        let (mut frames, mut second, mut most_ships) = (0, 0, 0);
        let mut recent: VecDeque<(f64, i32)> = VecDeque::new();
        loop {
            RouteSteps::next().await;
            let elapsed = FrameTiming::total_time() - last_time;
            last_time = FrameTiming::total_time();
            spawn_time += elapsed;
            let spawn_start = clock::timestamp();
            if spawn_seconds <= 0.0 {
                Side::Server.run(|| benchmark.tick());
            }
            while spawn_seconds > 0.0 && spawn_time >= spawn_seconds {
                Side::Server.run(|| benchmark.tick());
                spawn_time -= spawn_seconds;
            }
            spawning += clock::timestamp() - spawn_start;
            frames += 1;
            second_time += elapsed;
            if second_time < 1.0 {
                continue;
            }
            second_time -= 1.0;
            let now = clock::timestamp();
            let milliseconds = (now - second_start - spawning) * 1000.0;
            recent.push_back((milliseconds, frames));
            if recent.len() > AVERAGED_SECONDS {
                recent.pop_front();
            }
            let recent_total: f64 = recent.iter().map(|&(milliseconds, _)| milliseconds).sum();
            let recent_frames: i32 = recent.iter().map(|&(_, frames)| frames).sum();
            let average = recent_total / recent.len() as f64;
            let average_frame = recent_total / recent_frames.max(1) as f64;
            Side::Server.run(|| benchmark.prune());
            let ships = benchmark.living.len() + 1;
            most_ships = most_ships.max(ships);
            second += 1;
            let hit = hits.take();
            TestDriver::report(&format!(
                "second {second}: {ships} ships ({} NPCs + the player) in {milliseconds:.1} ms, {frames} frames, {}-second average {average:.1} ms ({average_frame:.2} ms a frame); {} hits by {} ships, {} destroyed; {} spawned ({} replacements); {}",
                benchmark.living.len(),
                recent.len(),
                hit.count,
                hit.attackers.len(),
                std::mem::take(&mut benchmark.destroyed),
                std::mem::take(&mut benchmark.spawned),
                std::mem::take(&mut benchmark.replacements),
                Side::Server.run(|| benchmark.status())
            ));
            TestDriver::show_in_title(Some(&format!(
                "{ships} ships - {average:.0} ms - {:.2} ms/ship/s",
                average / ships as f64
            )));
            frames = 0;
            spawning = 0.0;
            second_start = now;
            if recent.len() == AVERAGED_SECONDS && average > slowest_second {
                TestDriver::report(&format!(
                    "result: at most {most_ships} ships simulated ({} NPCs + the player); the {AVERAGED_SECONDS}-second average reached {average:.1} ms per game second ({average_frame:.2} ms a frame), past the limit of {slowest_second:.1} ms a game second",
                    most_ships - 1
                ));
                TestDriver::finish(true, None);
            }
        }
    }
}
