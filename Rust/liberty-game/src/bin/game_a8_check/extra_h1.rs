use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use liberty_game::GameRandom;
use liberty_game::common::FormattedText;
use liberty_game::common::GoodId;
use liberty_game::common::IdString;
use liberty_game::common::ObjectId;
use liberty_game::common::OrientationMatrices;
use liberty_game::common::ReputationGroupId;
use liberty_game::common::StringId;
use liberty_game::common::ZoneProperties;
use liberty_game::content::BonusLoot;
use liberty_game::content::ContentData;
use liberty_game::content::ContentModule;
use liberty_game::content::CriticalLoot;
use liberty_game::content::KillableSolar;
use liberty_game::content::LootProperties;
use liberty_game::content::NpcNames;
use liberty_game::content::NpcNamesNameMadLib;
use liberty_game::content::PhantomLoot;
use liberty_game::content::RandomEncounterParameterizer;
use liberty_game::content::RandomEncounterParameters;
use liberty_game::content::ShipClasses;
use liberty_game::content::SolarKind;
use liberty_game::content::SpaceAttackParameterizer;
use liberty_game::content::SpaceAttackParameters;
use liberty_game::content::SpaceGeometry;
use liberty_game::content::SpacePop;
use liberty_game::content::SpawnObstacle;
use liberty_game::content::TradeLaneAttackParameterizer;
use liberty_game::content::TradeLaneAttackParameters;
use liberty_game::content::TraderCargo;
use liberty_game::content::VectorSet;
use liberty_game::content::VoiceFlags;
use liberty_game::content::VoiceProperties;
use liberty_game::content::ZonePopulation;
use liberty_game::content::encounters::LootGoal;
use liberty_game::content::personalities::PersonalityBlocks;
use liberty_game::content::space::LaneRingFinder;
use liberty_game::content::space::NpcArrivals;
use liberty_game::content::space::NpcGroups;
use liberty_game::content::space::RoutePlanning;
use liberty_game::content::space::SpawnArea;
use liberty_game::content::space::SpawnCylinder;
use liberty_game::content::space::SpawnPlaces;
use liberty_game::content::space::VoiceLines;
use liberty_game::content::systems::SystemInfo;
use liberty_game::server::ServerModule;
use liberty_game::server::space::Zones;
use std::cell::Cell;
use std::fmt::Write;
use std::rc::Rc;

thread_local! {
    static LOADED: Cell<bool> = const { Cell::new(false) };
}

fn f(value: f32) -> String {
    format!("{:08x}", value.to_bits())
}

fn v(value: Vector) -> String {
    format!("{} {} {}", f(value.x), f(value.y), f(value.z))
}

fn m(value: Matrix3) -> String {
    format!(
        "{} {} {} {} {} {} {} {} {}",
        f(value.m00),
        f(value.m01),
        f(value.m02),
        f(value.m10),
        f(value.m11),
        f(value.m12),
        f(value.m20),
        f(value.m21),
        f(value.m22)
    )
}

fn t(value: Transform) -> String {
    format!("{} {}", m(value.orientation), v(value.translation))
}

fn b(value: bool) -> i32 {
    value as i32
}

fn random_vector(range: f32) -> Vector {
    let x = GameRandom::between(-range, range);
    let y = GameRandom::between(-range, range);
    let z = GameRandom::between(-range, range);
    Vector::new(x, y, z)
}

fn systems() -> Vec<Rc<SystemInfo>> {
    let systems: Vec<Rc<SystemInfo>> = SystemInfo::get_all().values().cloned().collect();
    if !LOADED.with(Cell::get) {
        LOADED.with(|loaded| loaded.set(true));
        ServerModule::load();
        for system in &systems {
            system.load(false);
        }
    }
    systems
}

pub fn dump(out: &mut String, wanted: &dyn Fn(&str) -> bool) {
    if wanted("h1_systems") {
        dump_systems(out);
    }
    if wanted("h1_lanes") {
        dump_lanes(out);
    }
    if wanted("h1_geometry") {
        dump_geometry(out);
    }
    if wanted("h1_spawn") {
        dump_spawn(out);
    }
    if wanted("h1_voices") {
        dump_voices(out);
    }
    if wanted("h1_tables") {
        dump_tables(out);
    }
    if wanted("h1_names") {
        dump_names(out);
    }
    if wanted("h1_params") {
        dump_params(out);
    }
}

fn dump_systems(out: &mut String) {
    out.push_str("[h1_systems]\n");
    for system in systems() {
        let _ = writeln!(
            out,
            "system {:08x} use {}",
            system.system_id.value,
            system.use_count.get()
        );
        let connections = system.connections.borrow().clone();
        let _ = writeln!(out, "connections {}", connections.len());
        for connection in &connections {
            let _ = writeln!(
                out,
                "conn {} {} {} {} {}",
                connection.object.get().value,
                connection.r#type.get().0,
                v(connection.position.get()),
                connection.system.get().value,
                connection.destination.get().value
            );
        }
        let paths = system.patrol_paths.borrow().clone();
        let zones = system.zone_list.borrow().clone();
        let _ = writeln!(
            out,
            "zones {} map {}",
            zones.len(),
            system.zones.borrow().len()
        );
        for zone in &zones {
            let path = zone.path.borrow().clone();
            let path_index = path.map_or(-1, |path| {
                paths
                    .iter()
                    .position(|known| Rc::ptr_eq(known, &path))
                    .map_or(-2, |index| index as i32)
            });
            let population = &zone.population;
            let _ = writeln!(
                out,
                "zone {:08x} {} {} {} {} {} {} {} {} {} {} {} {}",
                zone.zone,
                b(zone.unpopulated.get()),
                b(zone.is_trade_lane.get()),
                b(zone.lawful_missions.get()),
                b(zone.unlawful_missions.get()),
                zone.r#type.get().0,
                path_index,
                population.density.get(),
                f(population.repopulation_time.get()),
                b(population.populated.get()),
                f(zone.get_attack_weight()),
                f(zone.get_radius()),
                b(zone.get_population().is_some())
            );
            let mut start = Vector::default();
            let mut end = Vector::default();
            zone.get_ends(&mut start, &mut end);
            let _ = writeln!(out, "ends {} {}", v(start), v(end));
        }
        let _ = writeln!(out, "paths {}", paths.len());
        for (index, path) in paths.iter().enumerate() {
            let _ = writeln!(
                out,
                "path {} {} {} points {} objects {}",
                index,
                b(path.r#loop),
                b(path.is_trade_route),
                path.points.len(),
                path.objects.base.borrow().len()
            );
            for point in &path.points {
                let _ = writeln!(out, "pt {}", v(*point));
            }
            for (zone, segments) in &path.zones {
                let list: Vec<String> =
                    segments.iter().map(|segment| segment.to_string()).collect();
                let _ = writeln!(out, "pz {:08x} [{}]", zone, list.join(" "));
            }
            let mut zone_ids = Vec::new();
            path.get_zones(&mut zone_ids);
            for zone in zone_ids {
                let mut segments = Vec::new();
                path.get_zone_segments(zone, &mut segments);
                let list: Vec<String> = segments
                    .iter()
                    .map(|(start, end)| format!("{}-{}", start, end))
                    .collect();
                let _ = writeln!(out, "seg {:08x} [{}]", zone, list.join(" "));
            }
        }
        let lanes = system.get_trade_lanes();
        let _ = writeln!(
            out,
            "lanes {} by_ring {}",
            lanes.len(),
            system.lanes_by_ring.borrow().len()
        );
        for (index, lane) in lanes.iter().enumerate() {
            let rings = lane.rings.base.borrow().clone();
            let _ = writeln!(
                out,
                "lane {} {} {} {} {} {} rings {}",
                index,
                v(lane.start.get()),
                v(lane.end.get()),
                t(lane.orientation.get()),
                f(lane.forward_time.get()),
                f(lane.backward_time.get()),
                rings.len()
            );
            for ring in &rings {
                let _ = writeln!(
                    out,
                    "ring {} {} {}",
                    ring.ring.get().value,
                    v(ring.position.get()),
                    t(ring.transform.get())
                );
            }
        }
    }
}

fn dump_lanes(out: &mut String) {
    out.push_str("[h1_lanes]\n");
    for system in systems() {
        let lanes = system.get_trade_lanes();
        if lanes.is_empty() {
            continue;
        }
        let _ = writeln!(out, "system {:08x}", system.system_id.value);
        for lane in &lanes {
            let rings = lane.rings.base.borrow().clone();
            let probe = lane.start.get() + Vector::new(100.0, 200.0, 300.0);
            let nearest = LaneRingFinder::find_nearest_lane_ring(&system, probe);
            let end = LaneRingFinder::find_nearest_lane_end(&system, probe);
            let between = LaneRingFinder::find_nearest_ring(probe, &rings, Some(lane.end.get()));
            let plain = LaneRingFinder::find_nearest_ring(lane.end.get(), &rings, None);
            let _ = writeln!(
                out,
                "near {} {} end {} between {} plain {}",
                nearest.ring.get().value,
                v(nearest.position.get()),
                end.ring.get().value,
                between.ring.get().value,
                plain.ring.get().value
            );
            if rings.len() > 1 {
                let first = rings[0].ring.get();
                let second = rings[1].ring.get();
                let last = rings[rings.len() - 1].ring.get();
                let _ = writeln!(
                    out,
                    "direction {} {} {} {}",
                    system.get_lane_direction(first, second).0,
                    system.get_lane_direction(second, first).0,
                    system.get_lane_direction(first, last).0,
                    system.get_lane_direction(ObjectId::none(), first).0
                );
            }
            let mut copy = Vec::new();
            let found = system.get_trade_lane(rings[0].ring.get(), &mut copy);
            let _ = writeln!(
                out,
                "get {} {} index {}",
                b(found),
                copy.len(),
                lane.find_ring(rings[rings.len() - 1].ring.get())
            );
            let found_lanes = VectorSet::new();
            system.find_lanes(lane.start.get(), 5000.0, &found_lanes);
            let found_rings = VectorSet::new();
            system.find_lane_rings(lane.end.get(), 20000.0, &found_rings);
            let _ = writeln!(
                out,
                "find {} {}",
                found_lanes.base.borrow().len(),
                found_rings.base.borrow().len()
            );
        }
        let count = lanes.len().min(6);
        for from in 0..count {
            for to in 0..count {
                let origin = lanes[from].start.get() + Vector::new(500.0, 0.0, 0.0);
                let destination = lanes[to].end.get() + Vector::new(0.0, 0.0, 500.0);
                let mut waypoints = Vec::new();
                let planned = RoutePlanning::plan_waypoints(
                    &system,
                    origin,
                    destination,
                    &mut waypoints,
                    100.0,
                );
                let _ = writeln!(
                    out,
                    "route {} {} {} {}",
                    from,
                    to,
                    b(planned),
                    waypoints.len()
                );
                for waypoint in &waypoints {
                    let _ = writeln!(
                        out,
                        "wp {} {} {} {} {}",
                        waypoint.kind.get() as i32,
                        v(waypoint.start.get()),
                        v(waypoint.end.get()),
                        waypoint.start_ring.get().value,
                        waypoint.end_ring.get().value
                    );
                }
            }
        }
    }
}

fn dump_geometry(out: &mut String) {
    out.push_str("[h1_geometry]\n");
    GameRandom::seed(5);
    for _ in 0..100 {
        let point = random_vector(10000.0);
        let start = random_vector(10000.0);
        let end = random_vector(10000.0);
        let mut nearest = Vector::default();
        let distance = SpawnPlaces::get_segment_distance(point, start, end, &mut nearest);
        let _ = writeln!(out, "segment {} {}", f(distance), v(nearest));
    }
    for _ in 0..40 {
        let mut obstacles = Vec::new();
        for _ in 0..5 {
            let position = random_vector(3000.0);
            let radius = GameRandom::between(100.0, 3000.0);
            obstacles.push(SpawnObstacle::new_position_radius(position, radius));
        }
        let point = random_vector(3000.0);
        let _ = writeln!(
            out,
            "obstacles {} {} {} {} {}",
            b(SpawnPlaces::check_obstacles(
                point,
                Some(&obstacles),
                true,
                true
            )),
            b(SpawnPlaces::check_obstacles(
                point,
                Some(&obstacles),
                true,
                false
            )),
            b(SpawnPlaces::check_obstacles(
                point,
                Some(&obstacles),
                false,
                true
            )),
            b(SpawnPlaces::check_obstacles(
                point,
                Some(&obstacles),
                false,
                false
            )),
            b(SpawnPlaces::check_obstacles(point, None, true, true))
        );
    }
    let mut sphere = vec![Vector::default(); 256];
    SpawnPlaces::get_sphere_points(Vector::new(10.0, 20.0, 30.0), 1234.5, &mut sphere);
    for point in &sphere {
        let _ = writeln!(out, "sphere {}", v(*point));
    }
    let mut wander = vec![Vector::default(); 16];
    SpawnPlaces::get_wander_points(Vector::new(-50.0, 7.0, 900.0), 100.0, 2000.0, &mut wander);
    for point in &wander {
        let _ = writeln!(out, "wander {}", v(*point));
    }
    for _ in 0..30 {
        let translation = random_vector(10000.0);
        let angles = random_vector(3.0);
        let origin = Transform::new(OrientationMatrices::from_euler_angles(angles), translation);
        let angle = GameRandom::between(0.0, 6.3);
        let distance = GameRandom::between(100.0, 5000.0);
        let mut placement = Transform::identity();
        SpaceGeometry::get_random_placement(origin, angle, distance, &mut placement);
        let _ = writeln!(out, "placement {}", t(placement));
        let position = random_vector(6000.0);
        let range = GameRandom::between(1000.0, 8000.0);
        let view_angle = GameRandom::between(10.0, 180.0);
        let _ = writeln!(
            out,
            "view {} {}",
            b(NpcGroups::is_in_view_cone(
                position, origin, range, view_angle
            )),
            b(NpcGroups::is_in_view(position, origin, range, view_angle))
        );
        let target = random_vector(6000.0);
        let _ = writeln!(
            out,
            "facing {}",
            m(NpcArrivals::facing_orientation(position, target))
        );
    }
    for index in 0..40 {
        let distance = index as f32 * index as f32 * 40000.0;
        let _ = writeln!(
            out,
            "despawn {} {}",
            f(distance),
            f(SystemInfo::get_despawn_rate(distance))
        );
    }
    for price in [
        0u32, 1, 99, 100, 101, 149, 150, 151, 999, 1000, 1234, 4567, 5499, 5500, 9999, 12345,
        45678, 55555, 99999, 123456, 987654, 1000000, 4294967295,
    ] {
        let _ = writeln!(out, "price {} {}", price, TraderCargo::round_price(price));
    }
    for _ in 0..20 {
        let price = GameRandom::next(2000000) as u32;
        let _ = writeln!(out, "price {} {}", price, TraderCargo::round_price(price));
    }
    for system in systems() {
        let paths = system.patrol_paths.borrow().clone();
        for path in paths.iter().take(2) {
            if path.points.is_empty() {
                continue;
            }
            let object = ObjectId::new(0x1234_0000 + system.system_id.value % 0x1000);
            path.add_object(object, path.points[0] + Vector::new(10.0, 0.0, 0.0));
            let last = path.points.len() as i32 - 1;
            path.add_object(object, path.points[last as usize]);
            let _ = writeln!(
                out,
                "pick {:08x} {} {} {} {}",
                system.system_id.value,
                NpcArrivals::pick_object_point(path, object, 0, last, -7),
                NpcArrivals::pick_object_point(path, object, 1, last - 1, -7),
                NpcArrivals::pick_object_point(path, ObjectId::new(99), 0, last, -7),
                NpcArrivals::pick_object_point(path, object, last + 1, last + 2, -7)
            );
        }
        let lanes = system.get_trade_lanes();
        for lane in lanes.iter().take(2) {
            let rings = lane.rings.base.borrow().clone();
            for index in 0..rings.len() as u32 {
                let position = rings[index as usize].position.get();
                let mut forward_found = 0u32;
                let mut forward_previous = 0;
                let forward = LaneRingFinder::find_ring_away(
                    &rings,
                    index,
                    liberty_game::content::PathDirection::Forward,
                    position,
                    &mut forward_found,
                    &mut forward_previous,
                );
                let mut backward_found = 0u32;
                let mut backward_previous = 0;
                let backward = LaneRingFinder::find_ring_away(
                    &rings,
                    index,
                    liberty_game::content::PathDirection::Backward,
                    position,
                    &mut backward_found,
                    &mut backward_previous,
                );
                let _ = writeln!(
                    out,
                    "away {} {} {} {} {} {} {}",
                    index,
                    b(forward),
                    forward_found,
                    forward_previous,
                    b(backward),
                    backward_found,
                    backward_previous
                );
            }
        }
        let zones = system.zone_list.borrow().clone();
        for zone in zones.iter().take(3) {
            let population = ZonePopulation::new();
            *population.system.borrow_mut() = Some(system.clone());
            population.density.set(GameRandom::next(8) as u32);
            population
                .repopulation_time
                .set(GameRandom::between(1.0, 60.0));
            let place = Transform::from_translation(Zones::get_position(zone.zone));
            let scale = GameRandom::between(0.5, 2.0);
            let _ = writeln!(
                out,
                "check {} {} {}",
                b(population.check_spawn(place, scale, u32::MAX)),
                b(population.check_spawn(place, 1.0, 3)),
                b(population.check_spawn(place, scale, 0))
            );
        }
    }
    let _ = writeln!(out, "next {}", GameRandom::next(1000000));
}

fn dump_spawn(out: &mut String) {
    out.push_str("[h1_spawn]\n");
    GameRandom::seed(11);
    for system in systems() {
        let _ = writeln!(out, "system {:08x}", system.system_id.value);
        let zones = system.zone_list.borrow().clone();
        for zone in &zones {
            let position = Zones::get_position(zone.zone);
            let mut inside = Vec::new();
            let mut fields = Vec::new();
            let mut ahead = Vec::new();
            let mut empty = false;
            SpacePop::get_zones_at(
                &system,
                Transform::from_translation(position),
                &mut inside,
                &mut fields,
                &mut ahead,
                &mut empty,
            );
            let list = |zones: &[Rc<liberty_game::content::SystemZone>]| {
                zones
                    .iter()
                    .map(|zone| format!("{:08x}", zone.zone))
                    .collect::<Vec<_>>()
                    .join(" ")
            };
            let smallest = system
                .find_smallest_zone(position)
                .map_or(0, |zone| zone.zone);
            let _ = writeln!(
                out,
                "at {:08x} {} [{}] [{}] [{}] {:08x}",
                zone.zone,
                b(empty),
                list(&inside),
                list(&fields),
                list(&ahead),
                smallest
            );
        }
        let paths = system.patrol_paths.borrow().clone();
        for path in paths.iter().take(3) {
            if path.points.len() < 2 {
                continue;
            }
            let origin = path.points[0];
            let destination = path.points[1];
            let position = origin + (destination - origin) * 0.5 + Vector::new(300.0, 0.0, 0.0);
            let avoid = vec![SpawnObstacle::new_position_radius(position, 400.0)];
            let mut place = Vector::default();
            let mut target = Vector::default();
            let mut direction = liberty_game::content::PathDirection::None;
            let found = SpawnPlaces::find_path_spawn_place(
                SpawnArea {
                    system: &system,
                    avoid: Some(&avoid),
                    within: None,
                    exclusions: None,
                    zones: None,
                    max_distance: -1.0,
                },
                position,
                origin,
                destination,
                &mut place,
                &mut target,
                &mut direction,
            );
            let _ = writeln!(
                out,
                "path {} {} {} {}",
                b(found),
                v(place),
                v(target),
                direction.0
            );
            let found = SpawnPlaces::find_open_spawn_place(
                SpawnArea {
                    system: &system,
                    avoid: Some(&avoid),
                    within: None,
                    exclusions: None,
                    zones: None,
                    max_distance: -1.0,
                },
                position,
                2500.0,
                SpawnCylinder {
                    center: origin,
                    radius: 2000.0,
                    height: 500.0,
                },
                &mut place,
                &mut target,
            );
            let _ = writeln!(out, "open {} {} {}", b(found), v(place), v(target));
            let mut near = Vector::default();
            let near_found =
                SpawnPlaces::find_near_object(system.system_id, origin, 1000.0, &mut near);
            let _ = writeln!(
                out,
                "clear {} {} {} {} {}",
                b(SpawnPlaces::is_way_clear(origin, destination, &system)),
                b(SpawnPlaces::has_objects_near(&system, origin)),
                b(SpawnPlaces::is_clear_of_objects(origin, &system)),
                b(near_found),
                v(near)
            );
        }
    }
    let _ = writeln!(out, "next {}", GameRandom::next(1000000));
}

fn dump_voices(out: &mut String) {
    out.push_str("[h1_voices]\n");
    let lengths = ContentModule::current().voice_lines.borrow().clone();
    for length in &lengths {
        let _ = writeln!(
            out,
            "length {:08x} {:08x} {} {}",
            length.voice,
            length.line,
            f(VoiceLines::get_length(length.voice, length.line)),
            f(VoiceLines::get_length(
                length.voice,
                length.line.wrapping_add(1)
            ))
        );
    }
    for info in VoiceProperties::census() {
        let lines: Vec<(u32, u32)> = info
            .lines
            .borrow()
            .iter()
            .map(|(&line, &count)| (line, count))
            .collect();
        let mut flags = Vec::new();
        for bit in 0..16 {
            flags.push(b(info.has(VoiceFlags(1 << bit))).to_string());
        }
        let _ = writeln!(
            out,
            "voice {:08x} {} [{}] {}",
            info.voice.get(),
            info.flags.get().0,
            flags.join(""),
            lines.len()
        );
        for (line, _) in lines {
            let _ = writeln!(
                out,
                "count {:08x} {} {}",
                line,
                info.get_line_count(line),
                info.get_line_count(line.wrapping_add(1))
            );
        }
        let found = VoiceProperties::find_voice(info.voice.get())
            .is_some_and(|found| Rc::ptr_eq(&found, &info));
        let _ = writeln!(out, "find {}", b(found));
    }
}

fn read_data(file: &str, reader: &mut dyn FnMut(&mut IniReader)) {
    let mut ini = IniReader::new();
    if ContentData::open_ini(Some(file), &mut ini) {
        reader(&mut ini);
    }
    ini.close();
}

fn dump_tables(out: &mut String) {
    out.push_str("[h1_tables]\n");
    GameRandom::seed(23);
    let properties = ContentModule::current().loot_properties.borrow().clone();
    for property in &properties {
        let found = LootProperties::find(property.nickname.get()).expect("listed");
        let _ = writeln!(
            out,
            "loot {:08x} {} {} {} {} {} {} {}",
            property.nickname.get().value,
            f(found.drop_chance.get()),
            found.min_worth.get(),
            found.worth_multiplier.get(),
            found.min_drop.get(),
            found.max_drop.get(),
            found.max_drop_large.get(),
            b(Rc::ptr_eq(&found, property))
        );
    }
    let _ = writeln!(
        out,
        "defaults {:08x} {:08x} {}",
        LootProperties::find_default_commodity_loot()
            .nickname
            .get()
            .value,
        LootProperties::find_default_equipment_loot()
            .nickname
            .get()
            .value,
        b(LootProperties::find(GoodId::new(12345)).is_none())
    );
    for toughness in -1..=30 {
        let mut loot = Vec::new();
        PhantomLoot::get(toughness, &mut loot);
        let names: Vec<String> = loot
            .iter()
            .map(|entry| {
                format!(
                    "{:08x}:{}:{}:{}",
                    entry.nickname.get().id,
                    f(entry.chance.get()),
                    entry.min_drop.get(),
                    entry.max_drop.get()
                )
            })
            .collect();
        let _ = writeln!(out, "phantom {} [{}]", toughness, names.join(" "));
    }
    ContentModule::current().bonus_loot.borrow_mut().clear();
    read_data("RandomMissions\\RMLootInfo.ini", &mut BonusLoot::read);
    let bonus = BonusLoot::census();
    let _ = writeln!(out, "bonus {} {}", f(BonusLoot::get_chance()), bonus.len());
    for (group, loots) in &bonus {
        for (loot, weight) in loots {
            let _ = writeln!(
                out,
                "bonus_loot {} {} {} {} {} {} {}",
                group.value,
                loot.archetype.get().value,
                loot.min_count.get(),
                loot.max_count.get(),
                f(loot.min_difficulty.get()),
                f(loot.max_difficulty.get()),
                f(*weight)
            );
        }
    }
    let mut groups: Vec<ReputationGroupId> = bonus.keys().copied().collect();
    groups.push(ReputationGroupId::new(77));
    for group in &groups {
        for step in 0..=10 {
            let difficulty = step as f32 * 10.0;
            let picked =
                BonusLoot::pick(*group, difficulty).map_or(0, |loot| loot.archetype.get().value);
            let _ = writeln!(
                out,
                "bonus_pick {} {} {}",
                group.value,
                f(difficulty),
                picked
            );
        }
    }
    ContentModule::current()
        .killable_solars
        .borrow_mut()
        .clear();
    read_data(
        "RandomMissions\\KillableSolars.ini",
        &mut KillableSolar::read_all,
    );
    let solars = KillableSolar::census();
    let _ = writeln!(out, "solars {}", solars.len());
    let mut factions: Vec<ReputationGroupId> = Vec::new();
    for (id, solar) in &solars {
        let solar_factions: Vec<String> = solar
            .factions
            .base
            .borrow()
            .iter()
            .map(|group| group.value.to_string())
            .collect();
        for group in solar.factions.base.borrow().iter() {
            if !factions.contains(group) {
                factions.push(*group);
            }
        }
        let _ = writeln!(
            out,
            "solar {:08x} {} {} {} [{}] {} {} {} {} {} {} {} {}",
            id,
            solar.kind.get() as i32,
            solar.description_index.get(),
            b(solar.all_factions.get()),
            solar_factions.join(" "),
            solar.archetype.get().value,
            solar.loadout.get(),
            f(solar.min_hit_points.get()),
            f(solar.max_hit_points.get()),
            f(solar.min_difficulty.get()),
            f(solar.max_difficulty.get()),
            solar.zone_types.get().0,
            solar.pilot_choices.get()
        );
    }
    factions.push(ReputationGroupId::new(77));
    let kinds = [
        SolarKind::None,
        SolarKind::Big,
        SolarKind::Defensive,
        SolarKind::KillableNeutral,
        SolarKind::Background,
    ];
    for faction in &factions {
        for kind in kinds {
            for properties in [
                ZoneProperties::None,
                ZoneProperties::Rock,
                ZoneProperties(ZoneProperties::Debris.0 | ZoneProperties::Ice.0),
            ] {
                for step in 0..=8 {
                    let difficulty = step as f32 * 0.5;
                    let picked = KillableSolar::pick(*faction, kind, properties, difficulty)
                        .map_or(0, |solar| solar.nickname.get().id);
                    let _ = writeln!(
                        out,
                        "solar_pick {} {} {} {} {:08x}",
                        faction.value,
                        kind as i32,
                        properties.0,
                        f(difficulty),
                        picked
                    );
                }
            }
        }
    }
    ContentModule::current().critical_loots.borrow_mut().clear();
    read_data(
        "RandomMissions\\VignetteCriticalLoot.ini",
        &mut CriticalLoot::read,
    );
    let critical = CriticalLoot::census();
    let _ = writeln!(out, "critical {}", critical.len());
    for loot in &critical {
        let goals: Vec<String> = loot
            .goals
            .base
            .borrow()
            .iter()
            .map(|goal| (*goal as i32).to_string())
            .collect();
        let loot_factions: Vec<String> = loot
            .factions
            .base
            .borrow()
            .iter()
            .map(|group| group.value.to_string())
            .collect();
        let _ = writeln!(
            out,
            "critical_loot {} {} {} [{}] [{}]",
            loot.archetype.get().value,
            loot.description_index.get(),
            b(loot.all_factions.get()),
            goals.join(" "),
            loot_factions.join(" ")
        );
    }
    for faction in &factions {
        for goal in [LootGoal::Destroy, LootGoal::Tractor, LootGoal::Return] {
            let picked =
                CriticalLoot::find(*faction, goal).map_or(0, |loot| loot.archetype.get().value);
            let _ = writeln!(
                out,
                "critical_pick {} {} {}",
                faction.value, goal as i32, picked
            );
        }
    }
    let classes = ShipClasses::census();
    for (id, members) in &classes {
        let values = members.base.borrow().clone();
        let mut picked = IdString::new();
        ShipClasses::pick(&mut picked, &values);
        let found = ShipClasses::find(*id).map_or(-1, |found| found.base.borrow().len() as i32);
        let _ = writeln!(out, "class {:08x} {} {:08x}", id, found, picked.id);
    }
    for (archetype, _) in ShipClasses::census_properties() {
        let classes = VectorSet::<u32>::new();
        let found = ShipClasses::get(archetype, &classes);
        let list: Vec<String> = classes
            .base
            .borrow()
            .iter()
            .map(|class| format!("{:08x}", class))
            .collect();
        let _ = writeln!(
            out,
            "properties {} {} [{}]",
            archetype.value,
            b(found),
            list.join(" ")
        );
    }
    let _ = writeln!(
        out,
        "class_ids {:08x} {:08x} {:08x} {:08x} {:08x}",
        ShipClasses::fighters(),
        ShipClasses::large_ships(),
        ShipClasses::can_use_berths(),
        ShipClasses::can_use_medium_moors(),
        ShipClasses::can_use_large_moors()
    );
    for text in [
        Some("FALSE"),
        Some("false"),
        Some("true"),
        Some(""),
        None,
        Some("FALSEx"),
    ] {
        let _ = writeln!(out, "bool {}", b(PersonalityBlocks::string_to_bool(text)));
    }
    let _ = writeln!(
        out,
        "split [{}]",
        PersonalityBlocks::split_list(" a, b\tc\n,,d  e ").join("|")
    );
    for text in [
        "LT_ALL",
        "LT_NONE",
        "LT_COMMODITIES",
        "LT_EQUIPMENT LT_POTIONS",
        "LT_COMMODITIES, LT_POTIONS",
        "lt_all",
        "",
    ] {
        let preference = PersonalityBlocks::read_loot_preference(text);
        let _ = writeln!(
            out,
            "loot_pref {} {} {}",
            b(preference.commodities),
            b(preference.equipment),
            b(preference.potions)
        );
    }
    let _ = writeln!(out, "next {}", GameRandom::next(1000000));
}

fn dump_names(out: &mut String) {
    out.push_str("[h1_names]\n");
    GameRandom::seed(31);
    let mad_libs = [
        NpcNamesNameMadLib::NAME_FIGHTER,
        NpcNamesNameMadLib::CALL_SIGN_FIGHTER,
        NpcNamesNameMadLib::NAME_LARGE_SHIP,
        NpcNamesNameMadLib::CALL_SIGN_LARGE_SHIP,
        NpcNamesNameMadLib::NAME_LARGE_SHIP_WING,
        NpcNamesNameMadLib::CALL_SIGN_LARGE_SHIP_WING,
        NpcNamesNameMadLib::NAME_FIGHTER_NUMBERED,
        NpcNamesNameMadLib::CALL_SIGN_FIGHTER_NUMBERED,
        NpcNamesNameMadLib::NAME_FIGHTER_WING,
        NpcNamesNameMadLib::CALL_SIGN_FIGHTER_WING,
        NpcNamesNameMadLib::CALL_SIGN_RANKED,
        NpcNamesNameMadLib::CALL_SIGN_PLAIN,
        NpcNamesNameMadLib::NAME_PERSONAL,
        StringId(5),
    ];
    for mad_lib in mad_libs {
        let text = FormattedText::new();
        text.begin_mad_lib(mad_lib);
        text.append_string(StringId(101));
        text.append_string(StringId(202));
        text.append_string(StringId(303));
        text.append_int(4004);
        text.append_string(StringId(505));
        let mut first = StringId::None;
        let mut last = StringId::None;
        NpcNames::get_call_sign(&text, &mut first, &mut last);
        let mut ship_name = StringId::None;
        NpcNames::get_large_ship_name(&text, &mut ship_name);
        let mut designation = StringId::None;
        let has_designation = NpcNames::get_formation_designation(&text, &mut designation);
        let mut number = 0;
        let has_number = NpcNames::get_formation_number(&text, &mut number);
        let _ = writeln!(
            out,
            "madlib {} {} {} {} {} {} {} {}",
            mad_lib.0,
            first.0,
            last.0,
            ship_name.0,
            b(has_designation),
            designation.0,
            b(has_number),
            number
        );
    }
    for _ in 0..10 {
        let mut wing = 0;
        NpcNames::get_wing_number(&mut wing);
        let _ = writeln!(out, "wing {}", wing);
    }
    let _ = writeln!(out, "next {}", GameRandom::next(1000000));
}

const SPACE_ATTACK_TEXT: &str = "[RandomEncounter]\r\nlabel = rand_attack\r\nlabel = other\r\nactivation_type = location, 100.5, -200, 3000, 2500\r\nactivation_type = time, 10, 20\r\ntarget_ship_name = Player\r\nformation = fighter_basic, 2.5, 1, 3, fighters, 1.0, class_fighter, 0.5, nothing, 2\r\nformation = freighter_basic, 1, 2, 2, large_ships, 0.0078125\r\nformation_position = 1, 2, 3\r\nformation_position = -4, 5.5, -6\r\nformation_position = 0.0078125, 2.4140625, -0.0234375\r\norientation = 45, 3000\r\nradius = 9\r\nattacker_rep_name = li_n_grp\r\npilot = pilot_military_hard\r\nnum_forms = 2, 4\r\narrival_obj = 0\r\n";

const TIME_ATTACK_TEXT: &str = "[MsnRandEnc]\r\nactivation_type = time, 30.5, 45.25\r\nformation = fighter_basic, 1, 1, 1, fighters, 1\r\nattacker_rep = 12345\r\npilot_id = 999\r\n";

const LANE_ATTACK_TEXT: &str = "[RandomEncounter]\r\ntarget_tradelane_name = Li01_Trade_Lane_Ring_1\r\ntarget_ship_name = Player\r\nattacker_rep_name = li_n_grp\r\npilot = pilot_military_hard\r\ntl_attack_chance = 35\r\ntl_attack_chance_read_in = 25\r\nformation = fighter_basic, 2, 1, 3, fighters, 1.5, class_fighter\r\nsaved_formation = 123456, 0.0234375, 2, 4, large_ships, 2.4140625\r\norientation = 30\r\nradius = 6.7\r\nlabel = lane\r\nnum_forms = 1, 3\r\n";

fn read_parameters(
    text: &str,
    parameterizer: &dyn RandomEncounterParameterizer,
    parameters: &Rc<dyn RandomEncounterParameters>,
    out: &mut String,
) {
    let mut ini = IniReader::new();
    ini.open_text(text.as_bytes());
    ini.read_header();
    parameterizer.read(parameters, &mut ini);
    let base = parameters.random_encounter_parameters_base();
    let labels: Vec<String> = base
        .labels
        .borrow()
        .iter()
        .map(|label| format!("{:08x}", label))
        .collect();
    let _ = writeln!(
        out,
        "read [{}] {} {} {} {} {} {} {} {} {} {}",
        labels.join(" "),
        base.faction.get().value,
        base.pilot.get().id,
        base.encounters.get(),
        base.min_encounters.get(),
        base.max_encounters.get(),
        f(base.spawn_angle.get()),
        f(base.spawn_distance.get()),
        base.empty_radius.get(),
        base.launch_object.get().value,
        parameters.target_name()
    );
    for (group, weight) in base.groups.base.borrow().iter() {
        let choices: Vec<String> = group
            .choices
            .base
            .borrow()
            .iter()
            .map(|(classes, weight)| format!("{}:{}", classes.base.borrow().len(), f(*weight)))
            .collect();
        let _ = writeln!(
            out,
            "group {:08x} {} {} {} {} {} [{}]",
            group.name.get().id,
            b(group.formation.borrow().is_some()),
            f(group.weight.get()),
            group.min_ships.get(),
            group.max_ships.get(),
            f(*weight),
            choices.join(" ")
        );
    }
    for (spawn, weight) in base.spawns.base.borrow().iter() {
        let _ = writeln!(out, "spawn {} {}", v(*spawn), f(*weight));
    }
    let mut dump = String::new();
    parameters.dump(&mut dump);
    for line in dump.split("\r\n") {
        let _ = writeln!(out, "dump {}", line);
    }
}

fn dump_params(out: &mut String) {
    out.push_str("[h1_params]\n");
    GameRandom::seed(41);
    let space = SpaceAttackParameters::new();
    let space_parameters: Rc<dyn RandomEncounterParameters> = space.clone();
    read_parameters(
        SPACE_ATTACK_TEXT,
        &*SpaceAttackParameterizer::new(),
        &space_parameters,
        out,
    );
    let _ = writeln!(
        out,
        "space {} {} {} {} {} {}",
        space.activation.get() as i32,
        v(space.location.get()),
        space.location_radius_squared.get(),
        f(space.time_min.get()),
        f(space.time_max.get()),
        f(space.time.get())
    );
    let time = SpaceAttackParameters::new();
    let time_parameters: Rc<dyn RandomEncounterParameters> = time.clone();
    let time_parameterizer = SpaceAttackParameterizer::new();
    read_parameters(
        TIME_ATTACK_TEXT,
        &*time_parameterizer,
        &time_parameters,
        out,
    );
    let _ = writeln!(
        out,
        "time {} {} {} {}",
        time.activation.get() as i32,
        f(time.time_min.get()),
        f(time.time_max.get()),
        f(time.time.get())
    );
    time_parameterizer.reset(&time_parameters);
    let _ = writeln!(
        out,
        "reset {} {}",
        time.base.target.get().value,
        f(time.time.get())
    );
    let lane = TradeLaneAttackParameters::new();
    let lane_parameters: Rc<dyn RandomEncounterParameters> = lane.clone();
    let lane_parameterizer = TradeLaneAttackParameterizer::new();
    read_parameters(
        LANE_ATTACK_TEXT,
        &*lane_parameterizer,
        &lane_parameters,
        out,
    );
    let _ = writeln!(
        out,
        "lane {} {} {} {}",
        lane.target_ring.get().value,
        lane.attack_chance.get(),
        lane.attack_chance_read_in.get(),
        lane.direction.get().0
    );
    lane.attack_chance.set(70);
    lane_parameterizer.reset(&lane_parameters);
    let _ = writeln!(
        out,
        "reset {} {} {}",
        lane.attack_chance.get(),
        lane.target_ring.get().value,
        b(lane_parameterizer.attack_waiting.get())
    );
    let _ = writeln!(out, "next {}", GameRandom::next(1000000));
}
