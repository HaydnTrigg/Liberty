use crate::GameRandom;
use crate::common::BaseId;
use crate::common::CommReferrableState;
use crate::common::ICommReferrable;
use crate::common::IdString;
use crate::common::ObjectId;
use crate::common::ObjectType;
use crate::common::ObjectTypeSet;
use crate::common::OrientationMatrices;
use crate::common::ReputationGroupId;
use crate::common::StringId;
use crate::common::SystemId;
use crate::common::WeightedVector;
use crate::content::Attitude;
use crate::content::ContentData;
use crate::content::ContentModule;
use crate::content::ControlledObject;
use crate::content::Factions;
use crate::content::Formation;
use crate::content::GameSupport;
use crate::content::NpcDirectives;
use crate::content::NpcDirectivesBase;
use crate::content::NpcObjectInfo;
use crate::content::NpcPersonality;
use crate::content::NpcPersonalityInfo;
use crate::content::NpcShip;
use crate::content::NpcShipInfo;
use crate::content::ObjectIds;
use crate::content::PathDirection;
use crate::content::PatrolPathObject;
use crate::content::RandomEncounterParameters;
use crate::content::RandomEncounterParametersShipGroup;
use crate::content::SpacePop;
use crate::content::SystemConnection;
use crate::content::SystemPathLabel;
use crate::content::SystemPathLabelLess;
use crate::content::SystemPatrolPath;
use crate::content::SystemZone;
use crate::content::SystemZoneReader;
use crate::content::TradeLane;
use crate::content::TradeLaneAttackParameters;
use crate::content::TradeLaneRing;
use crate::content::TradeLaneRings;
use crate::content::TradeLaneTarget;
use crate::content::VectorSet;
use crate::content::docking::DockPoints;
use crate::content::docking::GateLocks;
use crate::content::encounters::Encounter;
use crate::content::messages::NpcCreatedMessage;
use crate::content::players::ContentPlayer;
use crate::content::players::PlayerShip;
use crate::content::random_missions::FactionProperties;
use crate::content::space::NpcGroups;
use crate::content::space::ShipAttitudes;
use crate::content::space::ShipQueue;
use crate::content::space::SpawnPlaces;
use crate::content::space::VoiceLines;
use crate::content::systems::SystemEncounters;
use crate::content::systems::TradeLaneRingInfo;
use crate::server::ConnectionType;
use crate::server::ControllerMessage;
use crate::server::Controllers;
use crate::server::DestroyType;
use crate::server::GameApi;
use crate::server::Reputations;
use crate::server::space::CommSpeaker;
use crate::server::space::SpaceObjects;
use crate::server::space::StarSystems;
use crate::server::space::StarSystemsZoneEnumerator;
use indexmap::IndexMap;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use liberty_platform::ListSort;
use liberty_platform::eq_ignore_case;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::cmp::Ordering;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Clone, Copy)]
pub struct DockFilter<'a> {
    pub classes: &'a Rc<VectorSet<u32>>,
    pub affiliation: ReputationGroupId,
    pub exclude: ObjectId,
}

pub struct SystemInfo {
    pub this: Weak<Self>,
    pub system_id: SystemId,
    pub use_count: Cell<i32>,
    pub patrol_paths: RefCell<Vec<Rc<SystemPatrolPath>>>,
    pub zone_list: RefCell<Vec<Rc<SystemZone>>>,
    pub zones: RefCell<IndexMap<u32, Rc<SystemZone>>>,
    pub npc_objects: RefCell<Vec<Rc<NpcPersonality>>>,
    pub spawned_solars: RefCell<Vec<ObjectId>>,
    pub far_solars: RefCell<Vec<ObjectId>>,
    pub players: Rc<VectorSet<Rc<ContentPlayer>>>,
    pub ships: RefCell<Vec<Rc<NpcShip>>>,
    ships_by_id: RefCell<IndexMap<ObjectId, Rc<NpcShip>>>,
    pub lanes: RefCell<Vec<Rc<TradeLane>>>,
    pub lanes_by_ring: RefCell<IndexMap<ObjectId, Rc<TradeLane>>>,
    pub connections: RefCell<Vec<Rc<SystemConnection>>>,
    pub rpop_solar_detection: Cell<bool>,
    pub encounter_parameters: RefCell<Option<Rc<SystemEncounters>>>,
    pub comm_referrable_state: Rc<CommReferrableState>,
}

impl SystemInfo {
    pub const LANE_ATTACK_PLAYER_RANGE: f32 = 5000.0;
    pub const NO_DESPAWN_TIME: f32 = -1.0;
    pub const SOLAR_DESPAWN_RANGE: f32 = 10000.0;
    pub fn new(id: SystemId) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            system_id: id,
            use_count: Cell::new(0),
            patrol_paths: RefCell::new(Vec::new()),
            zone_list: RefCell::new(Vec::new()),
            zones: RefCell::new(IndexMap::new()),
            npc_objects: RefCell::new(Vec::new()),
            spawned_solars: RefCell::new(Vec::new()),
            far_solars: RefCell::new(Vec::new()),
            players: VectorSet::new(),
            ships: RefCell::new(Vec::new()),
            ships_by_id: RefCell::new(IndexMap::new()),
            lanes: RefCell::new(Vec::new()),
            lanes_by_ring: RefCell::new(IndexMap::new()),
            connections: RefCell::new(Vec::new()),
            rpop_solar_detection: Cell::new(true),
            encounter_parameters: RefCell::new(None),
            comm_referrable_state: CommReferrableState::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn find_lane(&self, ring: ObjectId) -> Option<Rc<TradeLane>> {
        self.lanes_by_ring.borrow().get(&ring).cloned()
    }
    pub fn get_id(&self) -> SystemId {
        self.system_id
    }
    pub fn required_encounter_parameters(&self) -> Rc<SystemEncounters> {
        self.encounter_parameters
            .borrow()
            .clone()
            .expect("The system's zones are not being read.")
    }
    pub fn find_zone(&self, zone: u32) -> Option<Rc<SystemZone>> {
        self.zones.borrow().get(&zone).cloned()
    }
    pub fn require_zone(&self, zone: u32) -> Rc<SystemZone> {
        self.find_zone(zone)
            .unwrap_or_else(|| panic!("The system has no zone {}.", zone))
    }
    pub fn find_smallest_zone(&self, position: Vector) -> Option<Rc<SystemZone>> {
        let mut smallest = None;
        let mut smallest_radius = f32::MAX;
        const MAX_ZONES: usize = 8;
        let mut found = [0u32; MAX_ZONES];
        let mut count: u32 = 0;
        StarSystems::in_zones(
            self.system_id,
            position,
            0.0,
            &mut found,
            MAX_ZONES as u32,
            &mut count,
        );
        for zone_index in 0..count {
            if let Some(zone) = self.find_zone(found[zone_index as usize]) {
                let radius = zone.get_radius();
                if radius < smallest_radius {
                    smallest_radius = radius;
                    smallest = Some(zone);
                }
            }
        }
        smallest
    }
    pub fn read_objects(&self, ini: &mut IniReader) {
        while ini.read_header() {
            if ini.is_header("Object") {
                let info = NpcPersonalityInfo::new();
                *info.base.system.borrow_mut() = Some(self.rc());
                while ini.read_value() {
                    NpcPersonality::read_value(ini, &info);
                }
                let has_base = info.base.base_2.borrow().is_some();

                let dockable = if !info.nickname().is_empty() && !has_base {
                    let mut dock = BaseId::none();
                    SpaceObjects::get_docking_target(
                        ObjectId::from_nickname(Some(&info.nickname())),
                        &mut dock,
                    );
                    dock != BaseId::none()
                } else {
                    has_base
                };
                if !info.nickname().is_empty()
                    && (info.state_graph.get() != -1
                        || has_base
                        || dockable
                        || info.reputation_group.get() != ReputationGroupId::none()
                        || !info
                            .comm_referrable_state
                            .message_id_prefix
                            .borrow()
                            .is_empty())
                {
                    let personality = NpcPersonality::new(&info);
                    self.npc_objects.borrow_mut().push(personality);
                }
                info.delete();
            } else if ini.is_header("SystemInfo") {
                while ini.read_value() {
                    if ini.is_value("rpop_solar_detection") {
                        self.rpop_solar_detection.set(ini.get_bool(0));
                    }
                }
            }
        }
        ini.reset();
    }
    pub fn load_ini(&self, ini: Option<&mut IniReader>, full: bool) {
        let use_count = self.use_count.get();
        self.use_count.set(use_count + 1);
        if use_count != 0 {
            return;
        }
        let mut system_ini = IniReader::new();
        let ini: &mut IniReader = match ini {
            Some(ini) => ini,
            None => {
                GameApi::build_system_reader(&mut system_ini, self.system_id);
                &mut system_ini
            }
        };
        let mut rings: BTreeMap<ObjectId, Rc<TradeLaneRingInfo>> = BTreeMap::new();
        if full {
            *self.encounter_parameters.borrow_mut() = Some(SystemEncounters::new());
        }
        while ini.read_header() {
            if full && ini.is_header("EncounterParameters") {
                ini.read_value();
                let nickname = IdString::new_name(Some(&ini.value()));
                ini.read_value();
                let file = ini.value();
                let mut encounter_ini = IniReader::new();
                if ContentData::open_ini(Some(&file), &mut encounter_ini) {
                    let encounter = Encounter::new_ini_system(&mut encounter_ini, self.system_id);
                    self.required_encounter_parameters()
                        .encounters
                        .borrow_mut()
                        .insert(nickname.get_id(), encounter);
                }
            } else if ini.is_header("Object") {
                let ring = TradeLaneRingInfo::new();
                let mut is_ring = false;
                let mut is_gate = false;
                let mut is_hole = false;
                let mut goto_system = SystemId::none();
                let mut goto_object = ObjectId::none();
                while ini.read_value() {
                    if ini.is_value("nickname") {
                        ring.ring_id
                            .set(ObjectId::from_nickname(Some(&ini.get_string(0))));
                    } else if ini.is_value("pos") {
                        let z = ini.get_float(2);
                        let y = ini.get_float(1);
                        let x = ini.get_float(0);
                        ring.position.set(Vector::new(x, y, z));
                    } else if ini.is_value("rotate") {
                        let z = ini.get_float(2);
                        let y = ini.get_float(1);
                        let x = ini.get_float(0);
                        let mut transform = ring.transform.get();
                        transform.orientation =
                            OrientationMatrices::from_euler_angles(Vector::new(x, y, z));
                        ring.transform.set(transform);
                    } else if ini.is_value("archetype") {
                        let archetype = ini.get_string(0);
                        if eq_ignore_case("Trade_Lane_Ring", &archetype) {
                            is_ring = true;
                        } else if eq_ignore_case("jumpgate", &archetype) {
                            is_gate = true;
                        } else if eq_ignore_case("jumphole", &archetype) {
                            is_hole = true;
                        } else {
                            break;
                        }
                    } else if ini.is_value("prev_ring") {
                        ring.previous_ring
                            .set(ObjectId::from_nickname(Some(&ini.get_string(0))));
                    } else if ini.is_value("next_ring") {
                        ring.next_ring
                            .set(ObjectId::from_nickname(Some(&ini.get_string(0))));
                    } else if ini.is_value("goto") {
                        GameApi::get_system_id(&mut goto_system, Some(&ini.get_string(0)));
                        goto_object = ObjectId::from_nickname(Some(&ini.get_string(1)));
                    }
                }
                if is_ring {
                    rings
                        .entry(ring.ring_id.get())
                        .or_insert_with(|| ring.clone());
                }
                if is_gate || is_hole {
                    let connection = SystemConnection::new();
                    connection.object.set(ring.ring_id.get());
                    connection.r#type.set(if is_gate {
                        ConnectionType::JumpGate
                    } else {
                        ConnectionType::JumpHole
                    });
                    connection.position.set(ring.position.get());
                    connection.system.set(goto_system);
                    connection.destination.set(goto_object);
                    self.connections.borrow_mut().push(connection);
                }
            }
        }
        let points: Vec<Rc<SystemPathLabel>> = Vec::new();
        let zone_list = self.zone_list.borrow().clone();
        let reader = SystemZoneReader::new(self.rc(), full, zone_list, points);
        StarSystems::enumerate_zones(
            self.system_id,
            &(reader.clone() as Rc<dyn StarSystemsZoneEnumerator>),
        );
        *self.zone_list.borrow_mut() = reader.zones.borrow().clone();
        let mut points = reader.path_labels.borrow_mut().take().unwrap_or_default();
        if full {
            self.required_encounter_parameters().delete();
            *self.encounter_parameters.borrow_mut() = None;
        }
        {
            let zone_list = self.zone_list.borrow();
            let mut zones = self.zones.borrow_mut();
            zones.clear();
            for zone in zone_list.iter() {
                zones.insert(zone.zone, zone.clone());
            }
        }
        self.build_paths(&mut points);
        self.build_trade_lanes(&mut rings);
        if full {
            let zone_list = self.zone_list.borrow().clone();
            for zone in zone_list {
                if zone.population.populated.get() {
                    zone.population.update_zone_encounters();
                }
            }
        }
    }
    pub fn load(&self, full: bool) {
        self.load_ini(None, full)
    }
    pub fn unload(&self) {
        self.use_count.set(self.use_count.get() - 1);
        if self.use_count.get() == 0 {
            self.connections.borrow_mut().clear();
            self.zones.borrow_mut().clear();
            self.zone_list.borrow_mut().clear();
        }
    }
    pub fn activate(&self) {
        let mut ini = IniReader::new();
        GameApi::build_system_reader(&mut ini, self.system_id);
        self.read_objects(&mut ini);
        if GameApi::single_player() {
            SpacePop::set_rpop_solar_detection(self.rpop_solar_detection.get());
        }
        ini.reset();
        self.load_ini(Some(&mut ini), true);
        self.load_trade_lanes();
        let personalities = self.npc_objects.borrow().clone();
        for personality in personalities {
            personality.submit_state(true);
        }
    }
    pub fn deactivate(&self) {
        self.despawn_all();
        let personalities = self.npc_objects.borrow().clone();
        for personality in personalities {
            personality.submit_state(false);
            personality.delete_reputation();
        }
        self.npc_objects.borrow_mut().clear();
        self.spawned_solars.borrow_mut().clear();
        self.far_solars.borrow_mut().clear();
        if GameApi::single_player() {
            SpacePop::set_rpop_solar_detection(true);
        }
        self.unload();
    }
    pub fn get_zone_encounter(&self, id: u32, encounter: &Rc<Encounter>) {
        let copy = self.required_encounter_parameters().get(id);
        encounter.copy_from(&copy);
        copy.delete();
    }
    pub fn build_paths(&self, points: &mut Vec<Rc<SystemPathLabel>>) {
        let less = SystemPathLabelLess;
        ListSort::sort_as_visual_cpp(points, |first, second| less.invoke(first, second));
        self.patrol_paths.borrow_mut().clear();
        let this = self.rc();
        while !points.is_empty() {
            let label = points[0].label.get().get_id();
            let mut end = 1;
            while end < points.len() && points[end].label.get().get_id() == label {
                end += 1;
            }
            let path = SystemPatrolPath::new(points, 0, end as i32, &this);
            self.patrol_paths.borrow_mut().push(path);
            points.drain(0..end);
        }
        let paths = self.patrol_paths.borrow().clone();
        for path in &paths {
            let mut path_zones = Vec::new();
            path.get_zones(&mut path_zones);
            for zone in path_zones {
                *self.require_zone(zone).path.borrow_mut() = Some(path.clone());
            }
        }
        const MAX_OBJECTS: usize = 32;
        let mut objects = [ObjectId::default(); MAX_OBJECTS];
        let mut count: u32 = 0;
        let types = ObjectTypeSet::create(&[ObjectType::DockingRing, ObjectType::Station])
            .union(ObjectTypeSet::gates())
            .union(ObjectTypeSet::create(&[
                ObjectType::Capital,
                ObjectType::Mining,
            ]));
        StarSystems::scan_objects(
            self.system_id,
            &mut objects,
            MAX_OBJECTS as u32,
            Vector::new(0.0, 0.0, 0.0),
            -1.0,
            types,
            &mut count,
        );
        let range = PatrolPathObject::PATH_OBJECT_RANGE_SQUARED.sqrt();
        const MAX_ZONES: usize = 75;
        let mut zone_ids = [0u32; MAX_ZONES];
        for &object in &objects[..count as usize] {
            let mut position = Vector::default();
            let mut orientation = Matrix3::default();
            let mut zone_count: u32 = 0;
            SpaceObjects::get_location_orientation(object, &mut position, &mut orientation);
            StarSystems::in_zones(
                self.system_id,
                position,
                range,
                &mut zone_ids,
                MAX_ZONES as u32,
                &mut zone_count,
            );
            let mut paths: Vec<Rc<SystemPatrolPath>> = Vec::new();
            for &zone_id in &zone_ids[..zone_count as usize] {
                if let Some(zone) = self.find_zone(zone_id)
                    && let Some(path) = zone.path.borrow().clone()
                    && !paths.iter().any(|known| Rc::ptr_eq(known, &path))
                {
                    paths.push(path);
                }
            }
            for path in paths {
                path.add_object(object, position);
            }
        }
    }
    pub fn get_all() -> BTreeMap<SystemId, Rc<SystemInfo>> {
        ContentModule::current().systems.borrow().clone()
    }
    pub fn get(system: SystemId) -> Option<Rc<SystemInfo>> {
        ContentModule::current()
            .systems
            .borrow()
            .get(&system)
            .cloned()
    }
    pub fn require(system: SystemId) -> Rc<SystemInfo> {
        Self::get(system).unwrap_or_else(|| panic!("The system {} is not known.", system.value))
    }
    pub fn clear_all() {
        ContentModule::current().systems.borrow_mut().clear();
    }
    pub fn load_all() {
        Self::clear_all();
        Self::create_all();
    }
    pub fn create_all() {
        let mut system = SystemId::none();
        while GameApi::next_system_id(&mut system) {
            let module = ContentModule::current();
            let mut systems = module.systems.borrow_mut();
            systems
                .entry(system)
                .or_insert_with(|| SystemInfo::new(system));
        }
    }
    pub fn get_trade_lanes(&self) -> Vec<Rc<TradeLane>> {
        self.lanes.borrow().clone()
    }
    pub fn build_trade_lanes(&self, rings: &mut BTreeMap<ObjectId, Rc<TradeLaneRingInfo>>) {
        self.lanes.borrow_mut().clear();
        while let Some((&key, start)) = rings.first_key_value() {
            let start = start.clone();
            let lane = TradeLane::new();
            lane.rings
                .base
                .borrow_mut()
                .push(Self::make_lane_ring(&start));
            let mut orientation = lane.orientation.get();
            orientation.orientation = start.transform.get().orientation;
            lane.orientation.set(orientation);
            if !start.previous_ring.get().is_valid() {
                lane.start.set(start.position.get());
            }
            if !start.next_ring.get().is_valid() {
                lane.end.set(start.position.get());
            }
            let first = start.ring_id.get();
            let mut previous_ring = start.previous_ring.get();
            let mut next = start.next_ring.get();
            rings.remove(&key);
            let mut id = first;
            while let Some(previous) = rings.remove(&previous_ring) {
                let made = Self::make_lane_ring(&previous);
                let index = lane.find_ring(id) as usize;
                lane.rings.base.borrow_mut().insert(index, made);
                if !previous.previous_ring.get().is_valid() {
                    lane.start.set(previous.position.get());
                }
                id = previous_ring;
                previous_ring = previous.previous_ring.get();
            }
            id = first;
            while let Some(following) = rings.remove(&next) {
                let made = Self::make_lane_ring(&following);
                let index = lane.find_ring(id) as usize + 1;
                lane.rings.base.borrow_mut().insert(index, made);
                if !following.next_ring.get().is_valid() {
                    lane.end.set(following.position.get());
                }
                id = next;
                next = following.next_ring.get();
            }
            self.lanes.borrow_mut().push(lane);
        }
    }
    pub fn load_trade_lanes(&self) {
        self.lanes.borrow_mut().clear();
        const MAX_OBJECTS: usize = 128;
        let mut found = [ObjectId::default(); MAX_OBJECTS];
        let mut count: u32 = 0;
        StarSystems::scan_objects(
            self.system_id,
            &mut found,
            MAX_OBJECTS as u32,
            Vector::new(0.0, 0.0, 0.0),
            -1.0,
            ObjectTypeSet::create(&[ObjectType::TradelaneRing]),
            &mut count,
        );
        for object_index in 0..count {
            if found[object_index as usize] == ObjectId::none() {
                continue;
            }
            let rings = TradeLaneRings::new();
            let mut position = Vector::default();
            let mut orientation = Matrix3::default();
            SpaceObjects::get_location_orientation(
                found[object_index as usize],
                &mut position,
                &mut orientation,
            );
            rings
                .base
                .borrow_mut()
                .push(TradeLaneRing::new_id_position_orientation(
                    found[object_index as usize],
                    position,
                    Transform::new(orientation, Vector::new(0.0, 0.0, 0.0)),
                ));
            let mut next = ObjectId::none();
            let mut previous = ObjectId::none();
            SpaceObjects::get_tradelane_next_and_previous(
                found[object_index as usize],
                &mut next,
                &mut previous,
            );
            while next != ObjectId::none() {
                let mut next_position = Vector::default();
                let mut next_orientation = Matrix3::default();
                SpaceObjects::get_location_orientation(
                    next,
                    &mut next_position,
                    &mut next_orientation,
                );
                rings
                    .base
                    .borrow_mut()
                    .push(TradeLaneRing::new_id_position_orientation(
                        next,
                        next_position,
                        Transform::new(next_orientation, Vector::new(0.0, 0.0, 0.0)),
                    ));
                let mut found_index = object_index;
                while found_index < count {
                    if found[found_index as usize] == next {
                        found[found_index as usize] = ObjectId::none();
                        break;
                    }
                    found_index += 1;
                }
                if found_index == count {
                    let mut earlier_index = object_index as i32 - 1;
                    while earlier_index >= 0 {
                        if found[earlier_index as usize] == next {
                            found[earlier_index as usize] = ObjectId::none();
                        }
                        earlier_index -= 1;
                    }
                }
                let ring = next;
                if !SpaceObjects::get_tradelane_next_and_previous(ring, &mut next, &mut previous) {
                    break;
                }
            }
            SpaceObjects::get_tradelane_next_and_previous(
                found[object_index as usize],
                &mut next,
                &mut previous,
            );
            while previous != ObjectId::none() {
                let mut previous_position = Vector::default();
                let mut previous_orientation = Matrix3::default();
                SpaceObjects::get_location_orientation(
                    previous,
                    &mut previous_position,
                    &mut previous_orientation,
                );
                rings.base.borrow_mut().insert(
                    0,
                    TradeLaneRing::new_id_position_orientation(
                        previous,
                        previous_position,
                        Transform::new(previous_orientation, Vector::new(0.0, 0.0, 0.0)),
                    ),
                );
                let mut earlier_index = object_index as i32 - 1;
                while earlier_index >= 0 {
                    if found[earlier_index as usize] == previous {
                        found[earlier_index as usize] = ObjectId::none();
                    }
                    earlier_index -= 1;
                }
                let mut found_index = object_index;
                while found_index < count {
                    if found[found_index as usize] == previous {
                        found[found_index as usize] = ObjectId::none();
                        break;
                    }
                    found_index += 1;
                }
                let ring = previous;
                if !SpaceObjects::get_tradelane_next_and_previous(ring, &mut next, &mut previous) {
                    break;
                }
            }
            let lane = TradeLane::new();
            lane.rings.copy_from(&rings);
            let (first, last) = {
                let list = rings.base.borrow();
                (list[0].clone(), list[list.len() - 1].clone())
            };
            lane.start.set(first.position.get());
            lane.orientation.set(first.transform.get());
            lane.end.set(last.position.get());
            self.lanes.borrow_mut().push(lane);
        }
        let lanes = self.lanes.borrow().clone();
        for lane in lanes {
            let mut affiliation = ReputationGroupId::none();
            let mut chance = 0.0f32;
            let ring_count = lane.rings.base.borrow().len() as u32;
            for ring_index in 0..ring_count {
                let ring = lane.rings.base.borrow()[ring_index as usize].clone();
                self.lanes_by_ring
                    .borrow_mut()
                    .insert(ring.ring.get(), lane.clone());
                let mut reputation = -1;
                SpaceObjects::get_solar_reputation(ring.ring.get(), &mut reputation);
                Reputations::get_affiliation(reputation, &mut affiliation);
                let target = TradeLaneTarget::new();
                target.ring_index.set(ring_index as i32);
                self.find_attack_zones(ring.position.get(), affiliation, &target);
                let mut weight = 0.0f32;
                for &(_, zone_weight) in target.zones.base.borrow().iter() {
                    if zone_weight > weight {
                        weight = zone_weight;
                    }
                }
                if weight > chance {
                    chance = weight;
                }
                if !target.zones.base.borrow().is_empty() {
                    lane.targets.base.borrow_mut().push((target, weight));
                }
            }
            lane.attack_chance.set(chance);
        }
    }
    pub fn find_attack_zones(
        &self,
        position: Vector,
        affiliation: ReputationGroupId,
        target: &Rc<TradeLaneTarget>,
    ) {
        let mut zones_at = Vec::new();
        let mut fields = Vec::new();
        let mut others = Vec::new();
        let mut empty = false;
        SpacePop::get_zones_at(
            &self.rc(),
            Transform::from_translation(position),
            &mut zones_at,
            &mut fields,
            &mut others,
            &mut empty,
        );
        for zones in [&zones_at, &fields] {
            for zone in zones.iter() {
                if zone.path.borrow().is_none() {
                    continue;
                }
                if Factions::get_hostile_to_share(&zone.required_population(), affiliation) > 0.0 {
                    let weight = zone.get_attack_weight();
                    if weight > 0.0 {
                        target.zones.base.borrow_mut().push((zone.clone(), weight));
                    }
                }
            }
        }
    }
    pub fn get_lane_direction(&self, origin: ObjectId, destination: ObjectId) -> PathDirection {
        let lane = if origin != ObjectId::none() && destination != ObjectId::none() {
            self.find_lane(origin)
        } else {
            None
        };
        let Some(lane) = lane else {
            return PathDirection::None;
        };
        let first = lane.find_ring(origin);
        let second = lane.find_ring(destination);
        if first != lane.rings.base.borrow().len() as i32 && second == first + 1 {
            PathDirection::Forward
        } else {
            PathDirection::Backward
        }
    }
    pub fn get_trade_lane(&self, ring: ObjectId, rings: &mut Vec<Rc<TradeLaneRing>>) -> bool {
        let Some(lane) = self.lanes_by_ring.borrow().get(&ring).cloned() else {
            return false;
        };
        TradeLaneRings::copy_rings(&lane.rings.base.borrow(), rings);
        true
    }
    pub fn find_trade_lane(&self, ring: ObjectId, lane: &mut Option<Rc<TradeLane>>) -> bool {
        match self.lanes_by_ring.borrow().get(&ring).cloned() {
            Some(found) => {
                *lane = Some(found);
                true
            }
            None => {
                *lane = None;
                false
            }
        }
    }
    pub fn require_trade_lane(&self, ring: ObjectId) -> Rc<TradeLane> {
        self.lanes_by_ring
            .borrow()
            .get(&ring)
            .cloned()
            .unwrap_or_else(|| panic!("No trade lane has the ring {}.", ring.value))
    }
    pub fn find_lanes(&self, position: Vector, radius: f32, found: &Rc<VectorSet<Rc<TradeLane>>>) {
        found.base.borrow_mut().clear();
        let radius_squared = radius * radius;
        let lanes = self.lanes.borrow().clone();
        for lane in lanes {
            let mut nearest = Vector::default();
            if radius == -1.0
                || SpawnPlaces::get_segment_distance(
                    position,
                    lane.start.get(),
                    lane.end.get(),
                    &mut nearest,
                ) < radius_squared
            {
                let mut list = found.base.borrow_mut();
                if !list.iter().any(|known| Rc::ptr_eq(known, &lane)) {
                    list.push(lane);
                }
            }
        }
    }
    pub fn find_lane_rings(
        &self,
        position: Vector,
        radius: f32,
        found: &Rc<VectorSet<Rc<TradeLaneRings>>>,
    ) {
        found.base.borrow_mut().clear();
        let radius_squared = radius * radius;
        let lanes = self.lanes.borrow().clone();
        for lane in lanes {
            let mut nearest = Vector::default();
            if radius == -1.0
                || SpawnPlaces::get_segment_distance(
                    position,
                    lane.start.get(),
                    lane.end.get(),
                    &mut nearest,
                ) < radius_squared
            {
                let rings = TradeLaneRings::duplicate(&lane.rings);
                let mut list = found.base.borrow_mut();
                if !list.iter().any(|known| **known == *rings) {
                    list.push(rings);
                }
            }
        }
    }
    pub fn get_nearest_lane_ship(
        &self,
        direction: PathDirection,
        ring: ObjectId,
        position: Vector,
        distance: &mut f32,
    ) -> bool {
        let Some(lane) = self.find_lane(ring) else {
            return false;
        };
        let lane_ships = if direction == PathDirection::Forward {
            lane.forward_ships.borrow().clone()
        } else {
            lane.backward_ships.borrow().clone()
        };
        if lane_ships.is_empty() {
            return false;
        }
        let mut nearest = -1.0f32;
        let mut nearest_position = Vector::default();
        for ship in lane_ships {
            let mut ship_position = Vector::default();
            let mut orientation = Matrix3::default();
            SpaceObjects::get_location_orientation(ship, &mut ship_position, &mut orientation);
            let squared = (position - ship_position).magnitude_squared();
            if nearest == -1.0 || squared < nearest {
                nearest = squared;
                nearest_position = ship_position;
            }
        }
        nearest = nearest.sqrt();
        *distance = nearest;
        let along = Vector::dot(
            position - nearest_position,
            lane.orientation.get().orientation.get_k(),
        );
        if if direction == PathDirection::Forward {
            along < 0.0
        } else {
            along > 0.0
        } {
            *distance = -nearest;
        }
        true
    }
    pub fn get_lane_idle_time(&self, direction: PathDirection, ring: ObjectId) -> f32 {
        let Some(lane) = self.find_lane(ring) else {
            return -1.0;
        };
        let time = if direction == PathDirection::Forward {
            lane.forward_time.get()
        } else {
            lane.backward_time.get()
        };
        if time != -1.0 {
            return (GameSupport::get_game_time() - time as f64) as f32;
        }
        -1.0
    }
    pub fn enter_trade_lane(&self, ring: ObjectId, direction: PathDirection, ship: ObjectId) {
        let Some(lane) = self.find_lane(ring) else {
            return;
        };
        if direction == PathDirection::Forward {
            lane.forward_ships.borrow_mut().push(ship);
        } else {
            lane.backward_ships.borrow_mut().push(ship);
        }
    }
    pub fn leave_trade_lane(&self, ship: ObjectId, ring: ObjectId) {
        let first: i32;
        let last: i32;
        if ring != ObjectId::none() {
            let Some(ring_lane) = self.find_lane(ring) else {
                return;
            };
            first = self
                .lanes
                .borrow()
                .iter()
                .position(|lane| Rc::ptr_eq(lane, &ring_lane))
                .map_or(-1, |index| index as i32);
            last = first + 1;
        } else {
            first = 0;
            last = self.lanes.borrow().len() as i32;
        }
        let mut removed = false;
        let mut index = first;
        while index != last {
            let lane = self.lanes.borrow()[index as usize].clone();
            if Self::remove_first(&lane.forward_ships, ship) {
                lane.forward_time.set(GameSupport::get_game_time() as f32);
                removed = true;
                index += 1;
                continue;
            }
            if !removed && Self::remove_first(&lane.backward_ships, ship) {
                lane.backward_time.set(GameSupport::get_game_time() as f32);
                removed = true;
            }
            index += 1;
        }
    }
    fn remove_first(ships: &RefCell<Vec<ObjectId>>, ship: ObjectId) -> bool {
        let mut ships = ships.borrow_mut();
        match ships.iter().position(|&candidate| candidate == ship) {
            Some(index) => {
                ships.remove(index);
                true
            }
            None => false,
        }
    }
    pub fn attack_trade_lane(
        &self,
        ship: &Rc<PlayerShip>,
        direction: PathDirection,
        index: i32,
        lane: &Rc<TradeLane>,
    ) {
        if ContentPlayer::require_by_ship(ship.get_id())
            .no_trade_lane_attacks
            .get()
        {
            return;
        }
        if !(GameSupport::get_game_time() - lane.attack_time.get() as f64 > 180.0
            || lane.attack_time.get() == 0.0)
        {
            return;
        }
        lane.attack_time.set(GameSupport::get_game_time() as f32);
        if !GameRandom::chance(lane.attack_chance.get()) {
            return;
        }
        let rings = lane.rings.base.borrow().clone();
        for ring in &rings {
            let mut health = 0.0;
            SpaceObjects::get_relative_health(ring.ring.get(), &mut health);
            if health == 0.0 {
                return;
            }
        }
        let targets = WeightedVector::duplicate(&lane.targets);
        let mut target: Option<Rc<TradeLaneTarget>> = None;
        while !targets.base.borrow().is_empty() && target.is_none() {
            let pick = targets.pick();
            let candidate = targets.base.borrow()[pick as usize].0.clone();
            if (direction == PathDirection::Forward && candidate.ring_index.get() > index + 1)
                || (direction == PathDirection::Backward && candidate.ring_index.get() < index - 1)
            {
                let mut nearest = 0.0;
                let ring_position = lane.rings.base.borrow()[candidate.ring_index.get() as usize]
                    .position
                    .get();
                if !self.is_near_player(ring_position, Self::LANE_ATTACK_PLAYER_RANGE, &mut nearest)
                {
                    target = Some(candidate);
                    continue;
                }
            }
            targets.base.borrow_mut().remove(pick as usize);
        }
        let Some(target) = target else {
            return;
        };
        let zone_pick = target.zones.pick();
        let zone = target.zones.base.borrow()[zone_pick as usize].0.clone();
        let zone_encounters = zone.population.encounters.clone();
        let start_ring = lane.rings.base.borrow()[target.ring_index.get() as usize]
            .ring
            .get();
        let mut reputation = 0;
        let mut affiliation = ReputationGroupId::default();
        SpaceObjects::get_solar_reputation(start_ring, &mut reputation);
        Reputations::get_affiliation(reputation, &mut affiliation);
        let encounter_count = zone_encounters.base.borrow().len() as u32;
        let mut encounters: Vec<u32> = Vec::with_capacity(encounter_count as usize);
        for zone_encounter_index in 0..encounter_count {
            let factions = WeightedVector::<ReputationGroupId>::new();
            let encounter_factions = zone_encounters.base.borrow()[zone_encounter_index as usize]
                .0
                .factions
                .clone();
            Self::get_hostile_factions(&encounter_factions, affiliation, &factions);
            if !factions.base.borrow().is_empty() {
                encounters.push(zone_encounter_index);
            }
        }
        if encounters.is_empty() {
            return;
        }
        let count = encounters.len() as i32;
        let encounter = zone_encounters.base.borrow()
            [encounters[GameRandom::next(count) as usize] as usize]
            .0
            .clone();
        let formation = encounter.formations.borrow()[0].clone();
        let hostile = WeightedVector::<ReputationGroupId>::new();
        Self::get_hostile_factions(&formation.factions, affiliation, &hostile);
        let parameters = TradeLaneAttackParameters::new();
        parameters.target_ring.set(start_ring);
        parameters.base.target_ship.set(start_ring);
        parameters.base.target.set(start_ring);
        parameters.direction.set(direction);
        *parameters.zone.borrow_mut() = Some(zone.clone());
        let picked = hostile.pick();
        if picked == -1 {
            return;
        }
        parameters
            .base
            .faction
            .set(hostile.base.borrow()[picked as usize].0);
        *parameters.base.system.borrow_mut() = Some(self.rc());
        let offset = Vector::new(0.0, 0.0, 1400i32.wrapping_mul(direction.0) as f32);
        parameters
            .base
            .spawns
            .base
            .borrow_mut()
            .push((offset, 80.0));
        parameters.base.encounters.set(1);
        parameters
            .base
            .controller
            .set(ContentModule::current().space_pop_controller.get());
        let mut encounter_index = 0;
        while encounter_index < parameters.base.encounters.get() {
            let group = RandomEncounterParametersShipGroup::new();
            if !formation.formation_by_class.get().is_empty() {
                let mut name = group.name.get();
                FactionProperties::require(formation.faction.get())
                    .get_formation(formation.formation_by_class.get().id, &mut name.id);
                group.name.set(name);
            } else {
                let mut name = group.name.get();
                name.id = formation.formation.get().id;
                group.name.set(name);
            }
            *group.formation.borrow_mut() = Formation::find(group.name.get().id);
            group.min_ships.set(0);
            group.max_ships.set(0);
            let ships = formation.ships.borrow().clone();
            for ships in ships {
                group
                    .min_ships
                    .set(group.min_ships.get() + ships.min_count.get());
                group
                    .max_ships
                    .set(group.max_ships.get() + ships.max_count.get());
                let classes = VectorSet::new_values(&ships.classes.base.borrow());
                group.choices.base.borrow_mut().push((classes, 1.0));
            }
            parameters.base.groups.base.borrow_mut().push((group, 1.0));
            encounter_index += 1;
        }
        parameters.spawn(false);
    }
    pub fn get_hostile_factions(
        factions: &Rc<WeightedVector<ReputationGroupId>>,
        affiliation: ReputationGroupId,
        hostile: &Rc<WeightedVector<ReputationGroupId>>,
    ) {
        let all = WeightedVector::duplicate(factions);
        hostile.base.borrow_mut().clear();
        for faction in all.base.borrow().iter() {
            if Factions::get_attitude(faction.0, affiliation) == Attitude::Hostile {
                hostile.base.borrow_mut().push(*faction);
            }
        }
    }
    pub fn make_lane_ring(info: &Rc<TradeLaneRingInfo>) -> Rc<TradeLaneRing> {
        TradeLaneRing::new_id_position_orientation(
            info.ring_id.get(),
            info.position.get(),
            info.transform.get(),
        )
    }
    pub fn collect_dock_targets(
        &self,
        filter: DockFilter,
        position: Vector,
        radius: f32,
        types: ObjectTypeSet,
        targets: &mut Vec<ObjectId>,
    ) {
        let DockFilter {
            classes,
            affiliation,
            exclude,
        } = filter;
        const MAX_OBJECTS: usize = 32;
        let mut found = [ObjectId::default(); MAX_OBJECTS];
        let mut count: u32 = 0;
        StarSystems::scan_objects(
            self.system_id,
            &mut found,
            MAX_OBJECTS as u32,
            position,
            radius,
            types,
            &mut count,
        );
        for &object in &found[..count as usize] {
            if object == exclude || GateLocks::is_dock_denied(object) {
                continue;
            }
            let mut object_type = ObjectType::None;
            SpaceObjects::get_type(object, &mut object_type);
            if !DockPoints::can_dock_with(classes, affiliation, ObjectId::none(), object) {
                continue;
            }
            if !object_type.is_gate() {
                if !DockPoints::is_docked_at_faction_base(affiliation, object) {
                    continue;
                }
                let mut dock = BaseId::none();
                SpaceObjects::get_docking_target(object, &mut dock);
                if dock != BaseId::none() {
                    targets.push(object);
                }
                continue;
            }
            targets.push(object);
        }
    }
    pub fn pick_dock_target(
        &self,
        classes: &Rc<VectorSet<u32>>,
        affiliation: ReputationGroupId,
        exclude: ObjectId,
        position: Vector,
        radius: f32,
        types: ObjectTypeSet,
    ) -> ObjectId {
        let mut targets = Vec::new();
        let filter = DockFilter {
            classes,
            affiliation,
            exclude,
        };
        self.collect_dock_targets(filter, position, radius, types, &mut targets);
        let count = targets.len() as i32;
        if count == 0 {
            return ObjectId::none();
        }
        targets[GameRandom::next(count) as usize]
    }
    pub fn pick_target(
        &self,
        filter: DockFilter,
        path: &Rc<SystemPatrolPath>,
        min: i32,
        max: i32,
        min_distance_squared: f32,
        types: ObjectTypeSet,
    ) -> ObjectId {
        let DockFilter {
            classes,
            affiliation,
            exclude,
        } = filter;
        let entries = VectorSet::<Rc<PatrolPathObject>>::new();
        path.collect(&entries, min, max, types);
        let entries = entries.base.borrow().clone();
        let mut targets = Vec::with_capacity(entries.len());
        for entry in entries {
            let object_id = entry.object;
            if object_id == exclude {
                continue;
            }
            let mut distance = 0.0f32;
            if exclude != ObjectId::none() {
                let mut from = Vector::default();
                let mut destination = Vector::default();
                let mut orientation = Matrix3::default();
                SpaceObjects::get_location_orientation(exclude, &mut from, &mut orientation);
                SpaceObjects::get_location_orientation(
                    object_id,
                    &mut destination,
                    &mut orientation,
                );
                distance = (destination - from).magnitude_squared();
            }
            if distance
                .partial_cmp(&min_distance_squared)
                .is_none_or(Ordering::is_lt)
            {
                continue;
            }
            let mut object_type = ObjectType::None;
            if Self::is_dock_target(classes, affiliation, object_id, &mut object_type) {
                targets.push(object_id);
            }
        }
        if targets.is_empty() {
            return ObjectId::none();
        }
        let count = targets.len() as i32;
        targets[GameRandom::next(count) as usize]
    }
    pub fn send_comm(
        &self,
        sender: ObjectId,
        receiver: ObjectId,
        line: u32,
        speaker: CommSpeaker,
        delay: f32,
    ) {
        VoiceLines::send_npc_comm(
            sender,
            receiver,
            &[line],
            speaker,
            StringId::None,
            delay,
            true,
        );
    }
    pub fn cancel_comm(&self, comm: u32) {
        let ships = self.ships.borrow().clone();
        for ship in ships {
            ship.cancel_comm(comm);
        }
        let personalities = self.npc_objects.borrow().clone();
        for personality in personalities {
            personality.cancel_comm(comm);
        }
        for player in self.player_list() {
            let ship = player.ship.borrow().clone();
            if let Some(ship) = ship {
                ship.cancel_comm(comm);
            }
        }
    }
    fn player_list(&self) -> Vec<Rc<ContentPlayer>> {
        self.players.base.borrow().clone()
    }
    pub fn add_player(&self, player: &Rc<ContentPlayer>) {
        let mut players = self.players.base.borrow_mut();
        if !players.iter().any(|known| Rc::ptr_eq(known, player)) {
            players.push(player.clone());
        }
    }
    pub fn despawn_all(&self) {
        for player in self.player_list() {
            if player.ship.borrow().is_some() {
                return;
            }
        }
        let ship_list = self.ships.borrow().clone();
        for ship in ship_list {
            ship.destroy();
        }
        self.destroy_solars();
    }
    pub fn remove_player(&self, player: &Rc<ContentPlayer>) {
        {
            let mut players = self.players.base.borrow_mut();
            if let Some(index) = players.iter().position(|known| Rc::ptr_eq(known, player)) {
                players.remove(index);
            }
        }
        if GameApi::single_player() {
            self.despawn_all();
        }
    }
    pub fn player_changed(&self) {
        if GameApi::single_player() {
            self.despawn_all();
        }
    }
    pub fn get_players(&self) -> Rc<VectorSet<Rc<ContentPlayer>>> {
        self.players.clone()
    }
    pub fn is_near_player(
        &self,
        position: Vector,
        radius: f32,
        nearest_distance_squared: &mut f32,
    ) -> bool {
        let radius_squared = radius * radius;
        let mut near_player = false;
        *nearest_distance_squared = -1.0;
        for player in self.player_list() {
            let Some(npc) = player.ship.borrow().clone() else {
                continue;
            };
            let distance = (position - npc.get_position()).magnitude_squared();
            near_player = distance <= radius_squared;
            if near_player {
                *nearest_distance_squared = -1.0;
                break;
            }
            if *nearest_distance_squared == -1.0 || distance < *nearest_distance_squared {
                *nearest_distance_squared = distance;
            }
        }
        near_player
    }
    pub fn get_players_near(
        &self,
        position: Vector,
        radius: f32,
        nearby: &mut Vec<Rc<ContentPlayer>>,
    ) {
        nearby.clear();
        let radius_squared = radius * radius;
        for player in self.player_list() {
            if player.has_ship()
                && (position - player.required_ship().get_position()).magnitude_squared()
                    <= radius_squared
            {
                nearby.push(player);
            }
        }
    }
    pub fn is_seen_by_player(&self, position: Vector, range: f32, angle: f32) -> bool {
        for player in self.player_list() {
            let npc = player.ship.borrow().clone();
            if let Some(npc) = npc
                && NpcGroups::is_in_view(position, npc.get_transform(), range, angle)
            {
                return true;
            }
        }
        false
    }
    pub fn is_near_player_lane_end(&self, position: Vector, radius: f32) -> bool {
        let radius_squared = radius * radius;
        for player in self.player_list() {
            let Some(npc) = player.ship.borrow().clone() else {
                continue;
            };
            if !npc.in_trade_lane() {
                continue;
            }
            let mut first = ObjectId::none();
            let mut last = ObjectId::none();
            let mut ring = Vector::default();
            let mut orientation = Matrix3::default();
            npc.get_lane_rings(&mut first, &mut last);
            SpaceObjects::get_location_orientation(last, &mut ring, &mut orientation);
            if (position - ring).magnitude_squared() <= radius_squared {
                return true;
            }
        }
        false
    }
    pub fn is_near_player_lane(&self, position: Vector, radius: f32) -> bool {
        let radius_squared = radius * radius;
        for player in self.player_list() {
            let Some(npc) = player.ship.borrow().clone() else {
                continue;
            };
            if !npc.in_trade_lane() {
                continue;
            }
            let mut first = ObjectId::none();
            let mut last = ObjectId::none();
            let mut start = Vector::default();
            let mut end = Vector::default();
            let mut nearest = Vector::default();
            let mut orientation = Matrix3::default();
            npc.get_lane_rings(&mut first, &mut last);
            SpaceObjects::get_location_orientation(first, &mut start, &mut orientation);
            SpaceObjects::get_location_orientation(last, &mut end, &mut orientation);
            if SpawnPlaces::get_segment_distance(position, start, end, &mut nearest)
                <= radius_squared
            {
                return true;
            }
        }
        false
    }
    pub fn is_player_target(&self, ship: ObjectId) -> bool {
        if !GameApi::single_player() {
            return false;
        }
        for player in self.player_list() {
            let npc = player.ship.borrow().clone();
            if let Some(npc) = npc {
                let mut target = ObjectId::none();
                SpaceObjects::get_target(npc.get_id(), &mut target);
                if target == ship {
                    return true;
                }
            }
        }
        false
    }
    pub fn create_ship(
        &self,
        info: &Rc<NpcShipInfo>,
        queue: ObjectId,
    ) -> (bool, Option<Rc<NpcShip>>) {
        let ship_info = NpcShipInfo::duplicate(info);
        *ship_info.base.base.system.borrow_mut() = Some(self.rc());
        if queue.is_valid() {
            let (queued, ship) = ShipQueue::queue_npc_ship(&ship_info, queue);
            ship_info.delete();
            return (queued, ship);
        }
        let created = NpcShip::new(&ship_info);
        self.list_ship(&created);
        let message: Rc<dyn ControllerMessage> = NpcCreatedMessage::new_ship(created.clone());
        Controllers::send_message(ObjectIds::ALL, &message);
        ship_info.delete();
        (false, Some(created))
    }
    pub fn create_ships(
        &self,
        infos: &[Rc<NpcShipInfo>],
        queue: ObjectId,
        mut created: Option<&mut Vec<Rc<NpcShip>>>,
    ) {
        for info in infos {
            let (queued, ship) = self.create_ship(info, queue);
            if queued
                && info.base.controller.get() == ContentModule::current().space_pop_controller.get()
            {
                return;
            }
            if let (Some(created), Some(ship)) = (created.as_deref_mut(), ship) {
                created.push(ship);
            }
        }
    }
    pub fn jump_in(&self, ship: &Rc<NpcShip>, gate: ObjectId) {
        self.add_ship(ship);
        SpaceObjects::jump_in(ship.get_id(), gate);
    }
    pub fn find_ship(&self, id: ObjectId) -> Option<Rc<dyn NpcDirectives>> {
        for player in self.player_list() {
            let npc = player.ship.borrow().clone();
            if let Some(npc) = npc
                && npc.controlled_object_base().id.get() == id
            {
                return Some(npc);
            }
        }
        self.find_npc_ship(id)
            .map(|ship| ship as Rc<dyn NpcDirectives>)
    }
    pub fn require_ship(&self, id: ObjectId) -> Rc<dyn NpcDirectives> {
        self.find_ship(id)
            .unwrap_or_else(|| panic!("The system has no ship {}.", id.value))
    }
    pub fn find_npc_ship(&self, id: ObjectId) -> Option<Rc<NpcShip>> {
        self.ships_by_id.borrow().get(&id).cloned()
    }
    pub fn find_npc_ship_nickname(&self, nickname: &str) -> Option<Rc<NpcShip>> {
        let ships = self.ships.borrow().clone();
        for ship in ships {
            let name = ship.controlled_object_base().nickname.clone();
            if nickname == name {
                return Some(ship);
            }
        }
        None
    }
    pub fn find_object(&self, id: ObjectId) -> Option<Rc<dyn ControlledObject>> {
        let mut found: Option<Rc<dyn ControlledObject>> = self
            .find_ship(id)
            .map(|ship| ship as Rc<dyn ControlledObject>);
        if found.is_none() {
            let personalities = self.npc_objects.borrow().clone();
            for npc in personalities {
                if npc.controlled_object_base().id.get() == id {
                    found = Some(npc);
                }
            }
        }
        found
    }
    pub fn find_object_id(&self, nickname: &str, mission: u32) -> ObjectId {
        if nickname.is_empty() {
            return ObjectId::none();
        }
        if nickname == PlayerShip::SCRIPT_NICKNAME {
            let mut player = ContentPlayer::find_by_mission(mission);
            if player.is_none()
                && GameApi::single_player()
                && !ContentModule::current().players.borrow().is_empty()
            {
                player = ContentModule::current()
                    .players
                    .borrow()
                    .values()
                    .next()
                    .cloned();
            }
            let ship = player.and_then(|player| player.ship.borrow().clone());
            return match ship {
                Some(ship) => ship.controlled_object_base().id.get(),
                None => ObjectId::none(),
            };
        }
        if let Some(ship) = self.find_npc_ship_nickname(nickname) {
            return ship.get_id();
        }
        let id = ObjectId::from_nickname(Some(nickname));
        if ShipAttitudes::is_solar(id) {
            id
        } else {
            ObjectId::none()
        }
    }
    pub fn set_ships_voices(&self, voices_on: bool) {
        let ships = self.ships.borrow().clone();
        for ship in ships {
            ship.set_quiet(!voices_on);
        }
    }
    pub fn get_ship_despawn_rate(&self, ship: &Rc<NpcShip>) -> f32 {
        if ship.in_trade_lane() {
            return -1.0;
        }
        let position = ship.get_position();
        let mut nearest = 0.0;
        if self.is_near_player(position, 2500.0, &mut nearest) {
            return -1.0;
        }
        if GameApi::single_player() && self.is_seen_by_player(position, 4000.0, 70.0) {
            return -1.0;
        }
        if self.is_near_player_lane_end(position, 4000.0)
            || self.is_near_player_lane(position, 2500.0)
        {
            return -1.0;
        }
        Self::get_despawn_rate(nearest)
    }
    pub fn update_ships(&self, delta: f32) {
        if self.ships.borrow().is_empty() {
            return;
        }
        let mut despawn: Vec<Rc<NpcShip>> = Vec::new();
        let ships = self.ships.borrow().clone();
        for ship in ships {
            if NpcDirectivesBase::is_follower(&(ship.clone() as Rc<dyn NpcDirectives>)) {
                Self::reset_despawn_timer(&ship);
                continue;
            }
            if ship.despawn_time.get() == Self::NO_DESPAWN_TIME {
                continue;
            }
            let rate = self.get_ship_despawn_rate(&ship) * delta;
            if rate < 0.0 {
                Self::reset_despawn_timer(&ship);
                continue;
            }
            if !Self::count_down_despawn_timer(&ship, rate)
                || self.is_player_target(ship.controlled_object_base().id.get())
            {
                continue;
            }
            if ship.npc_directives_base().leader.get() == -1 {
                despawn.push(ship);
                continue;
            }
            let group = NpcGroups::collect_followers(ship.get_leader_id());
            let mut seen = false;
            for member in &group {
                if ContentPlayer::find_by_ship(member.get_id()).is_some()
                    || self.is_player_target(member.controlled_object_base().id.get())
                {
                    seen = true;
                    break;
                }
            }
            if !seen {
                for member in group {
                    let member = (member as Rc<dyn Any>)
                        .downcast::<NpcShip>()
                        .unwrap_or_else(|_| panic!("Specified cast is not valid."));
                    despawn.push(member);
                }
            }
        }
        for ship in despawn {
            ship.destroy();
        }
    }
    pub fn remove_ship(&self, id: ObjectId, destroy: bool) {
        let Some(ship) = self.ships_by_id.borrow_mut().shift_remove(&id) else {
            return;
        };
        if destroy {
            ship.delete();
        }
        let mut ships = self.ships.borrow_mut();
        if let Some(index) = ships.iter().position(|known| Rc::ptr_eq(known, &ship)) {
            ships.remove(index);
        }
    }
    pub fn add_ship(&self, ship: &Rc<NpcShip>) {
        self.list_ship(ship);
        ship.set_system(Some(self.rc()));
    }
    fn list_ship(&self, ship: &Rc<NpcShip>) {
        self.ships.borrow_mut().push(ship.clone());
        let id = ship.controlled_object_base().id.get();
        if id != ObjectId::none() {
            self.ships_by_id
                .borrow_mut()
                .entry(id)
                .or_insert_with(|| ship.clone());
        }
    }
    pub fn add_solar(&self, solar: ObjectId) {
        self.spawned_solars.borrow_mut().push(solar);
    }
    pub fn remove_solar(&self, solar: ObjectId) {
        if Self::remove_first(&self.spawned_solars, solar) {
            let mut reputation = 0;
            if SpaceObjects::get_reputation(solar, &mut reputation) {
                Reputations::free(reputation);
            }
        }
        Self::remove_first(&self.far_solars, solar);
    }
    pub fn set_far_solar(&self, solar: ObjectId, add: bool) {
        if add {
            let mut far_solars = self.far_solars.borrow_mut();
            if !far_solars.contains(&solar) {
                far_solars.push(solar);
            }
        } else {
            Self::remove_first(&self.far_solars, solar);
        }
    }
    pub fn get_solars(&self) -> Vec<ObjectId> {
        self.spawned_solars.borrow().clone()
    }
    pub fn destroy_solars(&self) {
        let solar_list = self.spawned_solars.borrow().clone();
        for solar in solar_list {
            SpaceObjects::destroy(solar, DestroyType::Vanish);
            self.remove_solar(solar);
        }
    }
    pub fn despawn_far_solars(&self) {
        if self.far_solars.borrow().is_empty() {
            return;
        }
        let mut distant = Vec::new();
        let far_solars = self.far_solars.borrow().clone();
        for solar in far_solars {
            let mut position = Vector::default();
            let mut orientation = Matrix3::default();
            let mut nearest = 0.0;
            SpaceObjects::get_location_orientation(solar, &mut position, &mut orientation);
            if !self.is_near_player(position, Self::SOLAR_DESPAWN_RANGE, &mut nearest) {
                distant.push(solar);
            }
        }
        for solar in distant {
            SpaceObjects::destroy(solar, DestroyType::Vanish);
            self.remove_solar(solar);
        }
    }
    pub fn is_dock_target(
        classes: &Rc<VectorSet<u32>>,
        affiliation: ReputationGroupId,
        object_id: ObjectId,
        object_type: &mut ObjectType,
    ) -> bool {
        if GateLocks::is_dock_denied(object_id) {
            return false;
        }
        SpaceObjects::get_type(object_id, object_type);
        if !DockPoints::can_dock_with(classes, affiliation, ObjectId::none(), object_id) {
            return false;
        }
        if !object_type.is_gate() && !DockPoints::is_docked_at_faction_base(affiliation, object_id)
        {
            return false;
        }
        true
    }
    pub fn get_despawn_rate(nearest_distance_squared: f32) -> f32 {
        if nearest_distance_squared > 6250000.0 {
            let rate = (((nearest_distance_squared as f64).sqrt() - 2500.0) * 0.01 + 1.0) as f32;
            return if rate > 15.0 { 15.0 } else { rate };
        }
        15.0
    }
    pub fn reset_despawn_timer(ship: &Rc<NpcShip>) {
        if ship.despawn_timer.get() < ship.despawn_time.get() {
            ship.despawn_timer.set(ship.despawn_time.get());
        }
    }
    pub fn count_down_despawn_timer(ship: &Rc<NpcShip>, rate: f32) -> bool {
        if ship.despawn_timer.get() < 0.0 {
            return false;
        }
        ship.despawn_timer.set(ship.despawn_timer.get() - rate);
        if ship.despawn_timer.get() < 0.0 {
            ship.despawn_timer.set(0.0);
            return true;
        }
        false
    }
}

impl ICommReferrable for SystemInfo {
    fn comm_referrable_state(&self) -> Rc<CommReferrableState> {
        self.comm_referrable_state.clone()
    }
}
