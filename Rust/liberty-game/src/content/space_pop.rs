use crate::GameRandom;
use crate::common::GeometryFrustum;
use crate::common::ObjectId;
use crate::common::ObjectTypeSet;
use crate::common::SystemId;
use crate::content::ContentModule;
use crate::content::ContentObject;
use crate::content::ContentObjectBase;
use crate::content::ControlledObject;
use crate::content::GameSupport;
use crate::content::NpcDirectives;
use crate::content::NpcRanges;
use crate::content::NpcShipInfo;
use crate::content::PathDirection;
use crate::content::SpawnObstacle;
use crate::content::SystemZone;
use crate::content::TradeLane;
use crate::content::players::ContentPlayer;
use crate::content::players::PlayerShip;
use crate::content::space::NpcGroups;
use crate::content::space::SpawnLocation;
use crate::content::space::SpawnPlaces;
use crate::content::space::SpawnZoneKind;
use crate::content::systems::SystemInfo;
use crate::server::ControllerMessage;
use crate::server::Controllers;
use crate::server::GameApi;
use crate::server::Reputations;
use crate::server::messages::HeartbeatMessage;
use crate::server::messages::PlayerLaunchedMessage;
use crate::server::messages::SystemEnterMessage;
use crate::server::messages::TradelaneEnterMessage;
use crate::server::space::SpaceObjects;
use crate::server::space::StarSystems;
use crate::server::space::Zones;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_platform::FloatConversion;
use liberty_platform::Settings;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static SPACE_POP_POPULATION_ALLOWED: Cell<bool> = Cell::new(Settings::flag("Content", "RandomPopulation", true));
}

#[derive(Clone, Copy)]
pub struct PopulationZones<'a> {
    pub zones: &'a [Rc<SystemZone>],
    pub fields: &'a [Rc<SystemZone>],
    pub ahead: &'a [Rc<SystemZone>],
}

#[derive(Default)]
pub struct SpacePop {
    pub this: Weak<Self>,
    pub base: ContentObjectBase,
}

impl SpacePop {
    pub const NAME: &str = "SpacePop";
    fn population_allowed() -> bool {
        SPACE_POP_POPULATION_ALLOWED.with(Cell::get)
    }
    const HOSTILE_CLAMP: f32 = -0.59000003;
    const FIELD_SHARE: f32 = 0.6;
    const AHEAD_SHARE: f32 = 0.33;
    const SPAWN_RANGE: f32 = 2500.0;
    const VIEW_FOV: f32 = 1.2217305;
    const VIEW_NEAR: f32 = 0.9671219;
    pub fn new(id: u32) -> Rc<Self> {
        let module = ContentModule::current();
        module.space_pop_controller.set(id);
        Controllers::set_heartbeat_interval(module.space_pop_controller.get(), 3.0);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ContentObjectBase::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn populate_at(
        &self,
        system: &Rc<SystemInfo>,
        ship: Option<&Rc<PlayerShip>>,
        position: Vector,
    ) {
        if Self::in_obstacle(system.get_id(), position) {
            return;
        }
        let mut zones = Vec::new();
        let mut fields = Vec::new();
        let mut zones_ahead = Vec::new();
        let place = Transform::from_translation(position);
        let mut empty = false;
        Self::get_zones_at(
            system,
            place,
            &mut zones,
            &mut fields,
            &mut zones_ahead,
            &mut empty,
        );
        if !empty {
            self.populate_zones(system, ship, place, &zones, &fields);
        }
    }
    pub fn populate_lane(
        &self,
        system: &Rc<SystemInfo>,
        lane: &Rc<TradeLane>,
        ring_index: i32,
        ship: Option<&Rc<PlayerShip>>,
    ) {
        let mut position = Vector::default();
        let mut orientation = Matrix3::default();
        let ring = lane.rings.base.borrow()[ring_index as usize].ring.get();
        SpaceObjects::get_location_orientation(ring, &mut position, &mut orientation);
        let mut previous = Vector::default();
        let mut previous_orientation = Matrix3::default();
        let previous_ring = lane.rings.base.borrow()
            [if ring_index == 0 { 1 } else { ring_index - 1 } as usize]
            .ring
            .get();
        SpaceObjects::get_location_orientation(
            previous_ring,
            &mut previous,
            &mut previous_orientation,
        );
        let mut direction = position - previous;
        direction.normalize();
        self.populate_at(system, ship, direction * 1200.0 + position);
    }
    pub fn populate(&self) {
        let players: Vec<Rc<ContentPlayer>> = ContentModule::current()
            .players
            .borrow()
            .values()
            .cloned()
            .collect();
        for player in players {
            let ship = player.ship.borrow().clone();
            let Some(ship) = ship else {
                continue;
            };
            if ship.in_trade_lane() {
                continue;
            }
            let system = player.required_system();
            let place = ship.get_transform();
            let mut velocity = Vector::default();
            let mut angular_velocity = Vector::default();
            ship.get_motion(&mut velocity, &mut angular_velocity);
            let mut zones = Vec::new();
            let mut fields = Vec::new();
            let mut zones_ahead = Vec::new();
            let mut empty = false;
            Self::get_zones_at(
                &system,
                place,
                &mut zones,
                &mut fields,
                &mut zones_ahead,
                &mut empty,
            );
            if !empty {
                if !GameApi::single_player() {
                    zones_ahead.clear();
                }
                let nearby = PopulationZones {
                    zones: &zones,
                    fields: &fields,
                    ahead: &zones_ahead,
                };
                self.populate_moving(&system, &ship, place, velocity, nearby);
            }
        }
    }
    fn field_share_density(zone: &Rc<SystemZone>, share: f32) -> u32 {
        FloatConversion::float_to_long(zone.population.density.get() as f32 * share) as u32
    }
    pub fn populate_moving(
        &self,
        system: &Rc<SystemInfo>,
        ship: &Rc<PlayerShip>,
        place: Transform,
        velocity: Vector,
        nearby: PopulationZones,
    ) {
        let PopulationZones {
            zones,
            fields,
            ahead: zones_ahead,
        } = nearby;
        let mut density: u32 = 0;
        for zone in zones {
            if zone.population.density.get() > density {
                density = zone.population.density.get();
            }
        }
        for field_zone in fields {
            let field_share_density = Self::field_share_density(field_zone, Self::FIELD_SHARE);
            if field_share_density > density {
                density = field_share_density;
            }
        }
        let time = GameSupport::get_game_time() as f32;
        let obstacles = Self::get_encounter_zones(system.get_id());
        if !SpawnPlaces::check_obstacles(place.translation, Some(&obstacles), true, false) {
            return;
        }
        let controller = ContentModule::current().space_pop_controller.get();
        let player_ship = Some(ship.clone() as Rc<dyn ControlledObject>);
        let mut spawned = 0;
        let mut index = 0;
        while index < zones.len() && spawned == 0 {
            let location = SpawnLocation::new(
                false,
                SpawnZoneKind::Zone,
                controller,
                player_ship.clone(),
                place,
                velocity,
                &obstacles,
            );
            spawned = zones[index].population.spawn(&location, time, 1.0, density);
            index += 1;
        }
        let mut index = 0;
        while index < fields.len() && spawned == 0 {
            let location = SpawnLocation::new(
                false,
                SpawnZoneKind::Field,
                controller,
                player_ship.clone(),
                place,
                velocity,
                &obstacles,
            );
            spawned = fields[index]
                .population
                .spawn(&location, time, 1.0, density);
            index += 1;
        }
        let mut index = 0;
        while index < zones_ahead.len() && spawned == 0 {
            let population = zones_ahead[index].population.clone();
            let location = SpawnLocation::new(
                false,
                SpawnZoneKind::ZoneAhead,
                controller,
                player_ship.clone(),
                Transform::from_translation(place.rotate_translate(Vector::new(
                    0.0,
                    0.0,
                    Self::SPAWN_RANGE * -2.0,
                ))),
                Vector::new(0.0, 0.0, 0.0),
                &obstacles,
            );
            let ahead_density =
                FloatConversion::float_to_long(population.density.get() as f32 * Self::AHEAD_SHARE)
                    as u32;
            spawned = population.spawn(&location, time, 1.0, ahead_density);
            index += 1;
        }
    }
    pub fn populate_zones(
        &self,
        system: &Rc<SystemInfo>,
        ship: Option<&Rc<PlayerShip>>,
        place: Transform,
        zones: &[Rc<SystemZone>],
        fields: &[Rc<SystemZone>],
    ) {
        let mut density: u32 = 0;
        for zone in zones {
            if zone.population.density.get() > density {
                density = zone.population.density.get();
            }
        }
        for field_zone in fields {
            let field_share_density = Self::field_share_density(field_zone, Self::FIELD_SHARE);
            if field_share_density > density {
                density = field_share_density;
            }
        }
        let mut most = density as i32;
        if !GameApi::single_player() {
            most = (density as i32).wrapping_sub(NpcGroups::count_ships_in_view(
                system,
                place,
                NpcRanges::DENSITY_MULTIPLAYER,
                0.0,
                &[],
            ));
        }
        let mut zone_shares = Vec::new();
        let mut field_shares = Vec::new();
        Self::get_zone_shares(zones, fields, &mut zone_shares, &mut field_shares);
        let time = GameSupport::get_game_time() as f32;
        let obstacles = Self::get_encounter_zones(system.get_id());
        if !SpawnPlaces::check_obstacles(place.translation, Some(&obstacles), true, false) {
            return;
        }
        let spawned = Cell::new(0);
        let place_copy = place;
        let spawn_share = |zone: &Rc<SystemZone>, zone_share: f32| {
            let location = SpawnLocation::new(
                true,
                SpawnZoneKind::Zone,
                ContentModule::current().space_pop_controller.get(),
                ship.map(|ship| ship.clone() as Rc<dyn ControlledObject>),
                place_copy,
                Vector::new(0.0, 0.0, 0.0),
                &obstacles,
            );
            let share = if zone_share == 0.0 { -1.0 } else { zone_share };
            let mut ships = most as f32 * share;
            if ships <= 0.0 {
                return;
            }
            if ships < 1.0 {
                ships = 1.0;
            }
            let maximum_ships = FloatConversion::float_to_int(ships) as u32;
            let mut count = 0;
            loop {
                let created = zone.population.spawn_ships(&location, time, maximum_ships);
                count += created;
                if let Some(ship) = ship {
                    ship.update(0.0);
                }
                if !(created != 0 && (count as f32) < ships) {
                    break;
                }
            }
            spawned.set(spawned.get() + count);
        };
        let mut zone_index: u32 = 0;
        while zone_index < zones.len() as u32 && spawned.get() < most {
            spawn_share(
                &zones[zone_index as usize],
                zone_shares[zone_index as usize],
            );
            zone_index += 1;
        }
        let mut field_index: u32 = 0;
        while field_index < fields.len() as u32 && spawned.get() < most {
            spawn_share(
                &fields[field_index as usize],
                field_shares[field_index as usize],
            );
            field_index += 1;
        }
    }
    pub fn add_encounter_ship(ship: &Rc<PlayerShip>, info: &Rc<NpcShipInfo>) {
        if !ContentModule::current().attack_clamp.get()
            && !ContentPlayer::require_by_ship(ship.get_id())
                .clamp_attitudes
                .get()
        {
            return;
        }
        const MAX_OBJECTS: usize = 64;
        let mut ids = [ObjectId::default(); MAX_OBJECTS];
        let mut count: u32 = 0;
        StarSystems::scan_objects(
            ship.required_system().get_id(),
            &mut ids,
            MAX_OBJECTS as u32,
            Vector::new(0.0, 0.0, 0.0),
            -1.0,
            ObjectTypeSet::ships(),
            &mut count,
        );
        let reputation = info.base.base.reputation.required().get_reputation();
        for &id in &ids[..count as usize] {
            let mut clamp =
                info.base.controller.get() == ContentModule::current().space_pop_controller.get();
            let npc = ship.required_system().find_npc_ship(id);
            if let Some(npc) = npc {
                clamp = npc.is_space_pop() != clamp;
            } else if ContentPlayer::find_by_ship(id).is_none() {
                continue;
            }
            if clamp {
                let mut other_reputation = 0;
                let mut attitude = 0.0f32;
                SpaceObjects::get_reputation(id, &mut other_reputation);
                Reputations::get_attitude(reputation, other_reputation, &mut attitude);
                if attitude < Self::HOSTILE_CLAMP {
                    Reputations::set_attitude(reputation, other_reputation, Self::HOSTILE_CLAMP);
                }
                Reputations::get_attitude(other_reputation, reputation, &mut attitude);
                if attitude < Self::HOSTILE_CLAMP {
                    Reputations::set_attitude(other_reputation, reputation, Self::HOSTILE_CLAMP);
                }
            }
        }
    }
    pub fn get_hostile_clamp() -> bool {
        ContentModule::current().hostile_clamp_on.get()
    }
    pub fn set_hostile_clamp(enabled: bool) {
        ContentModule::current().hostile_clamp_on.set(enabled);
    }
    pub fn set_rpop_solar_detection(detect: bool) {
        if GameApi::single_player() {
            ContentModule::current()
                .random_pop_solar_detection
                .set(detect);
        }
    }
    pub fn get_rpop_solar_detection() -> bool {
        if GameApi::single_player() {
            ContentModule::current().random_pop_solar_detection.get()
        } else {
            true
        }
    }
    pub fn set_random_population(enabled: bool) {
        ContentModule::current().random_pop.set(enabled);
    }
    fn populating() -> bool {
        Self::population_allowed() && Self::get_random_population()
    }
    pub fn get_random_population() -> bool {
        ContentModule::current().random_pop.get()
    }
    pub fn set_tradelane_attacks(enabled: bool) {
        ContentModule::current().tradelane_attacks.set(enabled);
    }
    pub fn get_tradelane_attacks() -> bool {
        ContentModule::current().tradelane_attacks.get()
    }
    pub fn add_encounter_zone(system: SystemId, position: Vector, radius: f32) {
        let module = ContentModule::current();
        for zone in module.encounter_zones.borrow().iter() {
            if Self::is_same_zone(zone, system, position, radius) {
                return;
            }
        }
        let added = SpacePopEncounterZone::new();
        added.system.set(system);
        *added.sphere.borrow_mut() = SpawnObstacle::new_position_radius(position, radius);
        module.encounter_zones.borrow_mut().push(added);
    }
    pub fn remove_encounter_zone(system: SystemId, position: Vector, radius: f32) {
        let module = ContentModule::current();
        let index = module
            .encounter_zones
            .borrow()
            .iter()
            .position(|zone| Self::is_same_zone(zone, system, position, radius));
        if let Some(index) = index {
            module.encounter_zones.borrow_mut().remove(index);
        }
    }
    pub fn clear_encounter_zones() {
        ContentModule::current()
            .encounter_zones
            .borrow_mut()
            .clear();
    }
    pub fn get_zones_at(
        system: &Rc<SystemInfo>,
        place: Transform,
        zones: &mut Vec<Rc<SystemZone>>,
        fields: &mut Vec<Rc<SystemZone>>,
        zones_ahead: &mut Vec<Rc<SystemZone>>,
        empty: &mut bool,
    ) {
        zones.clear();
        fields.clear();
        zones_ahead.clear();
        const MAX_ZONES: usize = 20;
        let mut inside = [0u32; MAX_ZONES];
        let mut inside_count: u32 = 0;
        StarSystems::in_zones(
            system.get_id(),
            place.translation,
            10.0,
            &mut inside,
            MAX_ZONES as u32,
            &mut inside_count,
        );
        let mut smallest_index: i32 = -1;
        let mut smallest_radius = -1.0f32;
        for inside_zone_index in 0..inside_count {
            let zone = system.find_zone(inside[inside_zone_index as usize]);
            let Some(zone) = zone else {
                continue;
            };
            if zone.unpopulated.get() {
                continue;
            }
            if zone.path.borrow().is_some() {
                zones.push(zone);
                continue;
            }
            let radius = if zone.is_trade_lane.get() {
                0.0
            } else {
                zone.get_radius()
            };
            if smallest_radius == -1.0 || smallest_radius > radius {
                if smallest_index != -1 {
                    inside[smallest_index as usize] = 0;
                }
                smallest_radius = radius;
                smallest_index = inside_zone_index as i32;
            } else {
                inside[inside_zone_index as usize] = 0;
            }
        }
        if smallest_index != -1 {
            let smallest_zone = system.require_zone(inside[smallest_index as usize]);
            let index = GameRandom::index(zones.len() as i32 + 1);
            zones.insert(index as usize, smallest_zone);
        }
        *empty = false;
        for zone in zones.iter() {
            if zone.population.density.get() == 0 {
                *empty = true;
                return;
            }
        }
        let mut near_zones = [0u32; MAX_ZONES];
        let mut near_count: u32 = 0;
        StarSystems::in_zones(
            system.get_id(),
            place.translation,
            2000.0,
            &mut near_zones,
            MAX_ZONES as u32,
            &mut near_count,
        );
        for near_zone_index in 0..near_count {
            if Self::is_listed(near_zones[near_zone_index as usize], &inside, inside_count) {
                continue;
            }
            if let Some(zone) = system.find_zone(near_zones[near_zone_index as usize])
                && !zone.unpopulated.get()
                && zone.population.population_additive.get()
            {
                fields.push(zone);
            }
        }
        let mut view_zones = [0u32; MAX_ZONES];
        let mut view_count: u32 = 0;
        let frustum = GeometryFrustum::new(place, Self::VIEW_FOV, Self::VIEW_NEAR, 4000.0);
        StarSystems::in_zones_frustum(
            system.get_id(),
            &frustum,
            &mut view_zones,
            MAX_ZONES as u32,
            &mut view_count,
        );
        for view_zone_index in 0..view_count {
            let view_zone = view_zones[view_zone_index as usize];
            if Self::is_listed(view_zone, &inside, inside_count)
                || Self::is_listed(view_zone, &near_zones, near_count)
            {
                continue;
            }
            if let Some(zone) = system.find_zone(view_zone)
                && Zones::get_distance(view_zone, place.translation) <= 4000.0
                && !zone.unpopulated.get()
                && zone.population.population_additive.get()
            {
                zones_ahead.push(zone);
            }
        }
    }
    fn is_same_zone(
        zone: &Rc<SpacePopEncounterZone>,
        system: SystemId,
        position: Vector,
        radius: f32,
    ) -> bool {
        let sphere = zone.sphere.borrow().clone();
        zone.system.get() == system
            && sphere.position.get().equal(position, 0.01)
            && ((sphere.radius.get() - radius).abs() as f64) < 1.0
    }
    fn get_encounter_zones(system: SystemId) -> Vec<Rc<SpawnObstacle>> {
        let mut spheres = Vec::new();
        for zone in ContentModule::current().encounter_zones.borrow().iter() {
            if zone.system.get() == SystemId::none() || zone.system.get() == system {
                spheres.push(SpawnObstacle::duplicate(&zone.sphere.borrow()));
            }
        }
        spheres
    }
    fn in_obstacle(system: SystemId, position: Vector) -> bool {
        for zone in ContentModule::current().encounter_zones.borrow().iter() {
            let sphere = zone.sphere.borrow();
            if (zone.system.get() == SystemId::none() || zone.system.get() == system)
                && (sphere.position.get() - position).magnitude() < sphere.radius.get()
            {
                return true;
            }
        }
        false
    }
    fn is_listed(id: u32, list: &[u32], count: u32) -> bool {
        for entry_index in 0..count {
            if list[entry_index as usize] == id {
                return true;
            }
        }
        false
    }
    fn get_zone_shares(
        zones: &[Rc<SystemZone>],
        fields: &[Rc<SystemZone>],
        zone_shares: &mut Vec<f32>,
        field_shares: &mut Vec<f32>,
    ) {
        let mut total = 0.0f32;
        let mut density: u32 = 0;
        for zone in zones {
            total += zone.population.repopulation_time.get();
            let zone_density = zone.population.density.get();
            if zone_density > density {
                density = zone_density;
            }
        }
        for field_zone in fields {
            total += field_zone.population.repopulation_time.get();
            let field_share_density = Self::field_share_density(field_zone, Self::FIELD_SHARE);
            if field_share_density > density {
                density = field_share_density;
            }
        }
        let count = (zones.len() + fields.len()) as i32;
        let average = if count == 0 {
            0.0
        } else {
            total / count as f32
        };
        let mut shares: Vec<f32> = Vec::with_capacity(count as usize);
        let mut sum = 0.0f32;
        for zone in zones {
            let share = density as f32 / zone.population.repopulation_time.get() * average;
            shares.push(share);
            sum += share;
        }
        for field_zone in fields {
            let share = density as f32 / field_zone.population.repopulation_time.get() * average;
            shares.push(share);
            sum += share;
        }
        for (share_index, share) in shares.iter().enumerate() {
            let result = if share_index < zones.len() {
                &mut *zone_shares
            } else {
                &mut *field_shares
            };
            result.push(if sum == 0.0 { 0.0 } else { share / sum });
        }
    }
}

impl ContentObject for SpacePop {
    fn content_object_base(&self) -> &ContentObjectBase {
        &self.base
    }
    fn content_object_rc(&self) -> Rc<dyn ContentObject> {
        self.rc()
    }
    fn handle_message(&self, message: &Rc<dyn ControllerMessage>) {
        let any = message.clone() as Rc<dyn Any>;
        if any.is::<HeartbeatMessage>() {
            if Self::populating() {
                self.populate();
            }
        } else if let Ok(enter) = any.clone().downcast::<SystemEnterMessage>() {
            if Self::populating() {
                let player = ContentPlayer::find(enter.client.get());
                if let Some(player) = player {
                    let ship = player.ship.borrow().clone();
                    if let Some(ship) = ship
                        && enter.from_system.get() != SystemId::none()
                    {
                        self.populate_at(
                            &player.required_system(),
                            Some(&ship),
                            enter.position.get(),
                        );
                    }
                }
            }
        } else if let Ok(launched) = any.clone().downcast::<PlayerLaunchedMessage>() {
            if Self::populating() {
                let player = ContentPlayer::find(launched.client.get());
                let Some(player) = player else {
                    return;
                };
                let Some(ship) = player.ship.borrow().clone() else {
                    return;
                };
                let position = ship.get_position();
                self.populate_at(&player.required_system(), Some(&ship), position);
            }
        } else if let Ok(enter) = any.downcast::<TradelaneEnterMessage>() {
            let Some(system) = SystemInfo::get(enter.base.system.get()) else {
                return;
            };
            if system.find_ship(enter.base.ship.get()).is_none() {
                return;
            }
            let mut lane = None;
            if !system.find_trade_lane(enter.base.first_ring.get(), &mut lane) {
                return;
            }
            let lane = lane.expect("The trade lane was found.");
            let mut entry_index = u32::MAX;
            let mut target_index = u32::MAX;
            let ring_count = lane.rings.base.borrow().len() as u32;
            for ring_index in 0..ring_count {
                let ring = lane.rings.base.borrow()[ring_index as usize].ring.get();
                if ring == enter.base.first_ring.get() {
                    entry_index = ring_index;
                    if target_index != u32::MAX {
                        break;
                    }
                } else if ring == enter.base.second_ring.get() {
                    target_index = ring_index;
                    if entry_index != u32::MAX {
                        break;
                    }
                }
            }
            if !Self::populating() {
                return;
            }
            let Some(player) = ContentPlayer::find_by_ship(enter.base.ship.get()) else {
                return;
            };
            let ship = player.ship.borrow().clone();
            if entry_index < target_index {
                if Self::get_tradelane_attacks() {
                    system.attack_trade_lane(
                        &player.required_ship(),
                        PathDirection::Forward,
                        entry_index as i32,
                        &lane,
                    );
                }
                let last = lane.rings.base.borrow().len() as i32 - 1;
                self.populate_lane(&system, &lane, last, ship.as_ref());
            } else {
                if Self::get_tradelane_attacks() {
                    system.attack_trade_lane(
                        &player.required_ship(),
                        PathDirection::Backward,
                        entry_index as i32,
                        &lane,
                    );
                }
                let first = 0;
                self.populate_lane(&system, &lane, first, ship.as_ref());
            }
        }
    }
}

pub struct SpacePopEncounterZone {
    pub this: Weak<Self>,
    pub system: Cell<SystemId>,
    pub sphere: RefCell<Rc<SpawnObstacle>>,
}

impl SpacePopEncounterZone {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            system: Cell::new(SystemId::none()),
            sphere: RefCell::new(SpawnObstacle::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
