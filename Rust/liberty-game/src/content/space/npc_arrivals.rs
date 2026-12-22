use crate::GameRandom;
use crate::common::ObjectId;
use crate::common::ObjectType;
use crate::common::ObjectTypeSet;
use crate::common::ReputationGroupId;
use crate::content::ArrivalMethod;
use crate::content::ControlledObject;
use crate::content::NpcRanges;
use crate::content::NpcShipInfo;
use crate::content::PathDirection;
use crate::content::ShipClasses;
use crate::content::SpawnObstacle;
use crate::content::SystemPatrolPath;
use crate::content::SystemZone;
use crate::content::TradeLane;
use crate::content::VectorSet;
use crate::content::directives::NpcDirectiveBase;
use crate::content::directives::NpcDirectiveType;
use crate::content::directives::NpcInstantTradelaneDirective;
use crate::content::encounters::EncounterFormation;
use crate::content::meta_behaviors::MetaBehaviorParameters;
use crate::content::meta_behaviors::MetaBehaviorRoute;
use crate::content::meta_behaviors::MetaBehaviorType;
use crate::content::space::LaneRingFinder;
use crate::content::space::SpawnArea;
use crate::content::space::SpawnCylinder;
use crate::content::space::SpawnLocation;
use crate::content::space::SpawnPlaces;
use crate::content::space::SpawnZoneKind;
use crate::content::systems::DockFilter;
use crate::content::systems::SystemInfo;
use crate::server::ShipAiDirectivePriority;
use crate::server::space::SpaceObjects;
use indexmap::IndexSet;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use std::any::Any;
use std::cell::Cell;
use std::rc::Rc;

thread_local! {
    static NPC_ARRIVALS_ROUTE_OBJECT_TYPES: Cell<ObjectTypeSet> = Cell::new(ObjectTypeSet::create(&[ObjectType::DockingRing, ObjectType::JumpGate, ObjectType::Station, ObjectType::AirlockGate, ObjectType::JumpHole, ObjectType::Capital, ObjectType::Mining]));
}

pub struct NpcArrivals;

impl NpcArrivals {
    pub const PLAYER_CLEARANCE: f32 = 2500.0;
    pub fn route_object_types() -> ObjectTypeSet {
        NPC_ARRIVALS_ROUTE_OBJECT_TYPES.with(Cell::get)
    }
    pub fn set_route_object_types(value: ObjectTypeSet) {
        NPC_ARRIVALS_ROUTE_OBJECT_TYPES.with(|cell| cell.set(value));
    }
    pub const LANE_BASE_RANGE: f32 = 20000.0;
    fn behavior_type(info: &Rc<NpcShipInfo>) -> MetaBehaviorType {
        info.required_behavior()
            .meta_behavior_info_base()
            .r#type
            .get()
    }
    pub fn set_npc_route(
        system: &Rc<SystemInfo>,
        route: &Rc<MetaBehaviorRoute>,
        info: &Rc<NpcShipInfo>,
    ) {
        let parameters = (info.required_behavior() as Rc<dyn Any>)
            .downcast::<MetaBehaviorParameters>()
            .unwrap_or_else(|_| panic!("Specified cast is not valid."));
        let wander = parameters.base.r#type.get() == MetaBehaviorType::Wander;
        let classes = info.base.members.clone();
        let affiliation = info.base.base.reputation.required().get_affiliation();
        let anywhere = Vector::new(0.0, 0.0, 0.0);
        let mut home = ObjectId::none();
        let mut destination = ObjectId::none();
        let types = Self::route_object_types();
        if route.r#type.get() == ArrivalMethod::Object {
            home = route.home.get();
            let patrol_path = route.patrol.path.borrow().clone();
            if wander {
                destination = home;
            } else if let Some(path) = patrol_path {
                let mut min = -1;
                let mut max = -1;
                if path.is_trade_route {
                    if route.patrol.path_direction.get() == PathDirection::Forward {
                        min = route.patrol.path_start.get();
                    } else {
                        min = 0;
                        max = route.patrol.path_start.get();
                    }
                }
                destination = system.pick_target(
                    DockFilter {
                        classes: &classes,
                        affiliation,
                        exclude: home,
                    },
                    &path,
                    min,
                    max,
                    0.0,
                    ObjectTypeSet::all(),
                );
                route.patrol.path_end.set(Self::pick_object_point(
                    &path,
                    destination,
                    min,
                    max,
                    route.patrol.path_end.get(),
                ));
                if destination == ObjectId::none() {
                    destination = home;
                }
            } else {
                destination =
                    system.pick_dock_target(&classes, affiliation, home, anywhere, -1.0, types);
            }
        } else if route.r#type.get() == ArrivalMethod::TradeLane {
            let mut position = Vector::default();
            let direction = system.get_lane_direction(route.ring.get(), route.next_ring.get());
            if direction == PathDirection::None {
                return;
            }
            let lane = system.require_trade_lane(route.ring.get());
            if direction == PathDirection::Backward {
                position = lane.start.get();
                home = system.pick_dock_target(
                    &classes,
                    affiliation,
                    ObjectId::none(),
                    lane.end.get(),
                    Self::LANE_BASE_RANGE,
                    types,
                );
            } else if direction == PathDirection::Forward {
                position = lane.end.get();
                home = system.pick_dock_target(
                    &classes,
                    affiliation,
                    ObjectId::none(),
                    lane.start.get(),
                    Self::LANE_BASE_RANGE,
                    types,
                );
            }
            if wander {
                if home == ObjectId::none() {
                    home = system.pick_dock_target(
                        &classes,
                        affiliation,
                        ObjectId::none(),
                        anywhere,
                        -1.0,
                        types,
                    );
                }
                destination = home;
            } else {
                let found = VectorSet::<Rc<TradeLane>>::new();
                system.find_lanes(position, Self::LANE_BASE_RANGE, &found);
                let mut lanes = found.base.borrow().clone();
                let only_lane = lanes.len() == 1;
                if GameRandom::chance(0.5) || only_lane {
                    destination = system.pick_dock_target(
                        &classes,
                        affiliation,
                        home,
                        position,
                        Self::LANE_BASE_RANGE,
                        types,
                    );
                }
                if let Some(index) = lanes
                    .iter()
                    .position(|candidate| Rc::ptr_eq(candidate, &lane))
                {
                    lanes.remove(index);
                }
                while destination == ObjectId::none() && !lanes.is_empty() {
                    let index = GameRandom::index(lanes.len() as i32) as usize;
                    let near_lane = lanes[index].clone();
                    let start_nearer = (near_lane.start.get() - position).magnitude_squared()
                        < (near_lane.end.get() - position).magnitude_squared();
                    destination = system.pick_dock_target(
                        &classes,
                        affiliation,
                        home,
                        if start_nearer {
                            near_lane.end.get()
                        } else {
                            near_lane.start.get()
                        },
                        Self::LANE_BASE_RANGE,
                        types,
                    );
                    lanes.remove(index);
                }
                if destination == ObjectId::none() {
                    destination =
                        system.pick_dock_target(&classes, affiliation, home, anywhere, -1.0, types);
                }
                if home == ObjectId::none() {
                    home = system.pick_dock_target(
                        &classes,
                        affiliation,
                        destination,
                        anywhere,
                        -1.0,
                        types,
                    );
                }
            }
        } else {
            let patrol_path = route.patrol.path.borrow().clone();
            if let Some(path) = patrol_path {
                let last = path.points.len() as i32 - 1;
                let one_way = path.is_trade_route;
                let forward = route.patrol.path_direction.get() == PathDirection::Forward;
                let start = route.patrol.path_start.get();
                let min = if !one_way {
                    0
                } else if forward {
                    start
                } else {
                    0
                };
                let max = if !one_way || forward { last } else { start };
                destination = system.pick_target(
                    DockFilter {
                        classes: &classes,
                        affiliation,
                        exclude: ObjectId::none(),
                    },
                    &path,
                    min,
                    max,
                    0.0,
                    ObjectTypeSet::all(),
                );
                route.patrol.path_end.set(Self::pick_object_point(
                    &path,
                    destination,
                    min,
                    max,
                    route.patrol.path_end.get(),
                ));

                let (home_min, home_max) = if path.r#loop {
                    (start, route.patrol.path_end.get())
                } else {
                    (
                        if !one_way || forward { 0 } else { start },
                        if !one_way {
                            last
                        } else if forward {
                            start
                        } else {
                            last
                        },
                    )
                };
                home = system.pick_target(
                    DockFilter {
                        classes: &classes,
                        affiliation,
                        exclude: destination,
                    },
                    &path,
                    home_min,
                    home_max,
                    5000.0,
                    ObjectTypeSet::all(),
                );
                if home == ObjectId::none() {
                    home = destination;
                }
            } else {
                if GameRandom::chance(0.5) {
                    destination = system.pick_dock_target(
                        &classes,
                        affiliation,
                        ObjectId::none(),
                        info.position.get(),
                        Self::LANE_BASE_RANGE,
                        types,
                    );
                }
                if destination == ObjectId::none() {
                    destination = system.pick_dock_target(
                        &classes,
                        affiliation,
                        ObjectId::none(),
                        anywhere,
                        -1.0,
                        types,
                    );
                }
                home = system.pick_dock_target(
                    &classes,
                    affiliation,
                    destination,
                    anywhere,
                    -1.0,
                    types,
                );
            }
            if wander {
                if home == ObjectId::none() {
                    home = destination;
                } else if destination == ObjectId::none() {
                    destination = home;
                }
            }
        }
        parameters.set_route(
            home,
            destination,
            info.base.base.reputation.required().get_reputation(),
        );
    }
    pub fn place_group_spawn(
        spawn: &Rc<SpawnLocation>,
        system: &Rc<SystemInfo>,
        zone: Option<&Rc<SystemZone>>,
        max_distance: f64,
        route: &Rc<MetaBehaviorRoute>,
        ships: &[Rc<NpcShipInfo>],
    ) {
        let origin = spawn.transform.get().translation;
        let mut obstacles: Vec<Rc<SpawnObstacle>> = Vec::new();
        let mut zones: Vec<Rc<SystemZone>> = Vec::new();
        if let Some(zone) = zone {
            zones.push(zone.clone());
        }
        Self::collect_obstacles(spawn, system, &mut obstacles, false);
        let placed;
        let mut place = Vector::default();
        let mut target = Vector::default();
        let path = match zone {
            Some(zone) if Self::behavior_type(&ships[0]) == MetaBehaviorType::PatrolPath => {
                zone.get_path()
            }
            _ => None,
        };
        let mut segments: Vec<(u32, u32)> = Vec::new();
        if let (Some(path), Some(zone)) = (&path, zone) {
            path.get_zone_segments(zone.zone, &mut segments);
        }
        if let (false, Some(path)) = (segments.is_empty(), &path) {
            obstacles.push(SpawnObstacle::new_position_radius(
                origin,
                if spawn.nearby {
                    200.0
                } else {
                    Self::PLAYER_CLEARANCE
                },
            ));
            let segment = segments[GameRandom::index(segments.len() as i32) as usize];
            let mut direction = route.patrol.path_direction.get();
            placed = SpawnPlaces::find_path_spawn_place(
                SpawnArea {
                    system,
                    avoid: Some(&obstacles),
                    within: None,
                    exclusions: None,
                    zones: Some(&zones),
                    max_distance: max_distance as f32,
                },
                origin,
                path.points[segment.0 as usize],
                path.points[segment.1 as usize],
                &mut place,
                &mut target,
                &mut direction,
            );
            route.patrol.path_direction.set(direction);
            if placed {
                *route.patrol.path.borrow_mut() = Some(path.clone());
                route.patrol.path_start.set(
                    (if route.patrol.path_direction.get() == PathDirection::Forward {
                        segment.1
                    } else {
                        segment.0
                    }) as i32,
                );
            }
        } else {
            let radius;
            let position;
            let toward;
            if spawn.nearby {
                radius = (GameRandom::fraction() * 1775.0 + 100.0) as f32;
                position = origin;
                toward = position;
                obstacles.push(SpawnObstacle::new_position_radius(origin, 100.0));
            } else {
                radius = (GameRandom::fraction() * 50.0 + 2500.0) as f32;
                position = origin + spawn.velocity * 5.0;
                toward = origin + spawn.velocity * 7.0;
                obstacles.push(SpawnObstacle::new_position_radius(
                    origin,
                    Self::PLAYER_CLEARANCE,
                ));
            }
            placed = SpawnPlaces::find_open_spawn_place(
                SpawnArea {
                    system,
                    avoid: Some(&obstacles),
                    within: None,
                    exclusions: None,
                    zones: Some(&zones),
                    max_distance: max_distance as f32,
                },
                position,
                radius,
                SpawnCylinder {
                    center: toward,
                    radius: 2000.0,
                    height: 500.0,
                },
                &mut place,
                &mut target,
            );
        }
        if !placed {
            return;
        }
        route.r#type.set(ArrivalMethod::Cruise);
        ships[0].position.set(place);
        let orientation = Self::facing_orientation(place, target);
        for ship in ships {
            ship.orientation.set(orientation);
        }
        Self::add_first_goto(
            ships,
            target,
            if Self::behavior_type(&ships[0]) == MetaBehaviorType::PatrolPath {
                500.0
            } else {
                100.0
            },
        );
    }
    pub fn arrive_encounter(
        spawn: &Rc<SpawnLocation>,
        system: &Rc<SystemInfo>,
        zone: &Rc<SystemZone>,
        formation: &EncounterFormation,
        arrival: &Rc<MetaBehaviorRoute>,
        ships: &[Rc<NpcShipInfo>],
    ) -> bool {
        let radius = formation.creation_distance.get();
        let mut methods_left = formation.arrival.borrow().clone();
        let affiliation = formation.faction.get();
        if spawn.nearby {
            methods_left.insert(ArrivalMethod::Cruise);
            let behavior = ships[0].behavior.borrow().clone();
            let patrol = behavior.is_some_and(|behavior| {
                behavior.meta_behavior_info_base().r#type.get() == MetaBehaviorType::PatrolPath
            });
            if !patrol {
                methods_left.insert(ArrivalMethod::Buzz);
                methods_left.shift_remove(&ArrivalMethod::TradeLane);
            }
        }
        while arrival.r#type.get() == ArrivalMethod::None {
            if methods_left.is_empty() {
                return false;
            }
            let mut method = ArrivalMethod(GameRandom::next(ArrivalMethod::Buzz.0 + 1));
            while !methods_left.contains(&method) {
                method = if method == ArrivalMethod::Buzz {
                    ArrivalMethod::None
                } else {
                    ArrivalMethod(method.0 + 1)
                };
            }
            match method {
                ArrivalMethod::Cruise => {
                    Self::place_group_spawn(spawn, system, Some(zone), radius, arrival, ships);
                    methods_left.shift_remove(&ArrivalMethod::Cruise);
                }
                ArrivalMethod::Buzz => {
                    Self::arrive_cruise(spawn, system, zone, radius, arrival, ships);
                    methods_left.shift_remove(&ArrivalMethod::Buzz);
                }
                ArrivalMethod::Object
                | ArrivalMethod::DockingRing
                | ArrivalMethod::JumpGate
                | ArrivalMethod::Station
                | ArrivalMethod::Capital => {
                    Self::arrive_dock(spawn, system, &methods_left, arrival, affiliation, ships);
                    for removed in [
                        ArrivalMethod::Object,
                        ArrivalMethod::DockingRing,
                        ArrivalMethod::JumpGate,
                        ArrivalMethod::Station,
                        ArrivalMethod::Capital,
                    ] {
                        methods_left.shift_remove(&removed);
                    }
                }
                ArrivalMethod::TradeLane => {
                    Self::arrive_launch(spawn, system, Some(zone), arrival, ships);
                    methods_left.shift_remove(&ArrivalMethod::TradeLane);
                }
                _ => {}
            }
        }
        true
    }
    pub fn collect_obstacles(
        spawn: &Rc<SpawnLocation>,
        system: &Rc<SystemInfo>,
        obstacles: &mut Vec<Rc<SpawnObstacle>>,
        spawn_first: bool,
    ) {
        if spawn_first {
            obstacles.extend(spawn.obstacles.iter().cloned());
        }
        let players = system.get_players().base.borrow().clone();
        for player in players {
            let ship = player.ship.borrow().clone();
            if let Some(ship) = ship
                && ship.get_id() != spawn.player_ship().controlled_object_base().id.get()
            {
                obstacles.push(SpawnObstacle::new_position_radius(
                    ship.get_position(),
                    Self::PLAYER_CLEARANCE,
                ));
            }
        }
        if !spawn_first {
            obstacles.extend(spawn.obstacles.iter().cloned());
        }
    }
    pub fn facing_orientation(place: Vector, target: Vector) -> Matrix3 {
        let mut back = place - target;
        back.normalize();
        let mut right = Vector::cross(Vector::new(0.0, 1.0, 0.0), back);
        right.normalize();
        let mut up_vector = Vector::cross(back, right);
        up_vector.normalize();
        Matrix3::new(
            [right.x, up_vector.x, back.x],
            [right.y, up_vector.y, back.y],
            [right.z, up_vector.z, back.z],
        )
    }
    pub fn add_first_goto(ships: &[Rc<NpcShipInfo>], target: Vector, range: f32) {
        let directive = NpcDirectiveBase::create_with_priority_npc_directive_type_npc_goto_directive_directive_priority(NpcDirectiveType::GotoPosition, ShipAiDirectivePriority::MayFight);
        directive.set_target_vector_f32_f32_object_id_bool_bool(
            target,
            range,
            -1.0,
            ObjectId::none(),
            false,
            false,
        );
        directive
            .npc_goto_directive_base()
            .operation
            .keep_moving
            .set(true);
        ships[0]
            .base
            .directives
            .base
            .borrow_mut()
            .insert(0, directive);
    }
    pub fn arrive_cruise(
        spawn: &Rc<SpawnLocation>,
        system: &Rc<SystemInfo>,
        zone: &Rc<SystemZone>,
        radius: f64,
        arrival: &Rc<MetaBehaviorRoute>,
        ships: &[Rc<NpcShipInfo>],
    ) {
        let origin = spawn.transform.get().translation;
        let mut obstacles: Vec<Rc<SpawnObstacle>> = Vec::new();
        let zones = vec![zone.clone()];
        Self::collect_obstacles(spawn, system, &mut obstacles, true);
        let mut start;
        let end;
        let distance;
        if spawn.velocity.magnitude() <= 5.0 {
            start = origin;
            distance = (GameRandom::fraction() * 50.0 + 2500.0) as f32;
            end = origin;
        } else {
            let mut direction = spawn.velocity;
            direction.normalize();
            start = origin + direction * (spawn.velocity.magnitude() as f64 * 2.5 + 2500.0) as f32;
            end = origin - direction * 5000.0;
            let mut way = start - end;
            way.normalize();
            let mut side = Vector::cross(Vector::new(0.0, 1.0, 0.0), way);
            if side.x as f64 == 0.0 && side.y as f64 == 0.0 && side.z as f64 == 0.0 {
                start = origin;
                distance = (GameRandom::fraction() * 50.0 + 2500.0) as f32;
            } else {
                side.normalize();
                let mut offset = Vector::cross(way, side);
                offset.normalize();
                start += offset * 150.0;
                distance = 45.0;
            }
        }
        if !spawn.nearby {
            obstacles.push(SpawnObstacle::new_position_radius(
                origin,
                Self::PLAYER_CLEARANCE,
            ));
        }
        let mut position = Vector::default();
        let mut target = Vector::default();
        if !SpawnPlaces::find_open_spawn_place(
            SpawnArea {
                system,
                avoid: Some(&obstacles),
                within: None,
                exclusions: None,
                zones: Some(&zones),
                max_distance: radius as f32,
            },
            start,
            distance,
            SpawnCylinder {
                center: end,
                radius: 50.0,
                height: 50.0,
            },
            &mut position,
            &mut target,
        ) {
            return;
        }
        arrival.r#type.set(ArrivalMethod::Buzz);
        ships[0].position.set(position);
        let mut back = position - target;
        back.normalize();
        let mut right = Vector::cross(Vector::new(0.0, 1.0, 0.0), back);
        right.normalize();
        let mut up_vector = Vector::cross(back, right);
        up_vector.normalize();
        let orientation = Matrix3::new(
            [right.x, up_vector.x, back.x],
            [right.y, up_vector.y, back.y],
            [right.z, up_vector.z, back.z],
        );
        for ship in ships {
            ship.orientation.set(orientation);
        }
        let mut above = Vector::cross(back, right);
        above.normalize();
        ships[0]
            .position
            .set(ships[0].position.get() + above * 50.0);
        Self::add_first_goto(ships, target, 401.0);
    }
    pub fn arrive_dock(
        spawn: &Rc<SpawnLocation>,
        system: &Rc<SystemInfo>,
        methods: &IndexSet<ArrivalMethod>,
        arrival: &Rc<MetaBehaviorRoute>,
        affiliation: ReputationGroupId,
        ships: &[Rc<NpcShipInfo>],
    ) {
        if ships.len() != 1 {
            return;
        }
        let mut types = ObjectTypeSet::create(&[
            if methods.contains(&ArrivalMethod::DockingRing) {
                ObjectType::DockingRing
            } else {
                ObjectType::None
            },
            if methods.contains(&ArrivalMethod::JumpGate) {
                ObjectType::JumpGate
            } else {
                ObjectType::None
            },
            if methods.contains(&ArrivalMethod::Capital) {
                ObjectType::Capital
            } else {
                ObjectType::None
            },
            if methods.contains(&ArrivalMethod::Station) {
                ObjectType::Station
            } else {
                ObjectType::None
            },
        ]);
        if spawn.nearby {
            types = types
                .except(ObjectTypeSet::gates())
                .except(ObjectTypeSet::create(&[ObjectType::DockingRing]));
        }
        let members = ships[0].base.members.clone();
        let contains = |class: u32| members.base.borrow().contains(&class);
        let mut usable = true;
        let mut radius = 0.0f32;
        let mut near_only = false;
        if contains(ShipClasses::can_use_small_moors())
            || contains(ShipClasses::can_use_medium_moors())
            || contains(ShipClasses::can_use_large_moors())
        {
            radius = 4000.0;
        } else if (contains(ShipClasses::can_use_berths()) && !spawn.nearby)
            || (!spawn.nearby && types.overlaps(ObjectTypeSet::gates()))
        {
            radius = NpcRanges::DOCK_ARRIVAL;
            near_only = true;
        } else {
            usable = false;
        }
        let origin = spawn.transform.get().translation;
        let near_squared = NpcRanges::DOCK_ARRIVAL * NpcRanges::DOCK_ARRIVAL;
        let far_squared = 3500.0f32 * 3500.0;
        let mut obstacles: Vec<Rc<SpawnObstacle>> = Vec::new();
        let mut found = false;
        arrival.home.set(ObjectId::none());
        let mut tries = 0;
        while tries < 3 && !found && usable {
            arrival.home.set(system.pick_dock_target(
                &members,
                affiliation,
                arrival.home.get(),
                origin,
                radius,
                types,
            ));
            if !arrival.home.get().is_valid() {
                tries += 1;
                continue;
            }
            let mut position = Vector::default();
            let mut orientation = Matrix3::default();
            SpaceObjects::get_location_orientation(
                arrival.home.get(),
                &mut position,
                &mut orientation,
            );
            if obstacles.is_empty() {
                Self::collect_obstacles(spawn, system, &mut obstacles, true);
            }
            if !SpawnPlaces::check_obstacles(position, Some(&obstacles), true, false) {
                tries += 1;
                continue;
            }
            let distance = (position - origin).magnitude_squared();
            if if near_only {
                distance > near_squared
            } else if spawn.nearby {
                distance > far_squared
            } else {
                distance < far_squared
            } {
                tries += 1;
                continue;
            }
            arrival.r#type.set(ArrivalMethod::Object);
            found = true;
            tries += 1;
        }
    }
    pub fn arrive_launch(
        spawn: &Rc<SpawnLocation>,
        system: &Rc<SystemInfo>,
        zone: Option<&Rc<SystemZone>>,
        arrival: &Rc<MetaBehaviorRoute>,
        ships: &[Rc<NpcShipInfo>],
    ) {
        let range = if spawn.zone_kind != SpawnZoneKind::ZoneAhead {
            3750.0
        } else {
            0.0
        };
        let mut entry = ObjectId::none();
        let mut exit = ObjectId::none();
        let mut placement = Transform::default();
        LaneRingFinder::find_lane_spawn(
            system,
            zone,
            spawn,
            &mut entry,
            &mut exit,
            &mut placement,
            range,
        );
        if entry == ObjectId::none() {
            return;
        }
        let mut entry_position = Vector::default();
        let mut entry_orientation = Matrix3::default();
        SpaceObjects::get_location_orientation(entry, &mut entry_position, &mut entry_orientation);
        if !SpawnPlaces::check_obstacles(entry_position, Some(&spawn.obstacles), true, false) {
            return;
        }
        arrival.ring.set(entry);
        arrival.next_ring.set(exit);
        arrival.r#type.set(ArrivalMethod::TradeLane);
        ships[0].position.set(placement.translation);
        ships[0].orientation.set(placement.orientation);
        let directive = NpcInstantTradelaneDirective::new();
        directive.set_target(entry, exit);
        ships[0]
            .base
            .directives
            .base
            .borrow_mut()
            .insert(0, directive);
    }
    pub fn pick_object_point(
        path: &Rc<SystemPatrolPath>,
        object_id: ObjectId,
        min: i32,
        max: i32,
        fallback_point: i32,
    ) -> i32 {
        let mut points = Vec::new();
        let mut inside = Vec::new();
        path.get_object_points(object_id, &mut points);
        for &index in &points {
            if index >= min && index <= max {
                inside.push(index);
            }
        }
        let pick = GameRandom::index(inside.len() as i32);
        if !inside.is_empty() {
            return inside[pick as usize];
        }
        if !points.is_empty() {
            points[points.len() - 1]
        } else {
            fallback_point
        }
    }
}
