use liberty_engine::mathematics::Vector;
use liberty_game::common::BaseDataList;
use liberty_game::common::BaseId;
use liberty_game::common::CacheString;
use liberty_game::common::GoodList;
use liberty_game::common::IdString;
use liberty_game::common::MarketGoodInfo;
use liberty_game::common::PetalCategory;
use liberty_game::common::PetalDatabase;
use liberty_game::common::PetalInterfaceDatabase;
use liberty_game::common::ReputationGroupId;
use liberty_game::common::SetpointProperties;
use liberty_game::common::SolarReputations;
use liberty_game::common::SystemId;
use liberty_game::common::Universe;
use liberty_game::common::UniverseStarSystem;
use liberty_game::common::UniverseStarSystemSystemObject;
use liberty_game::common::UniverseZone;
use std::fmt::Write;
use std::rc::Rc;

fn f(value: f32) -> String {
    format!("{:08x}", value.to_bits())
}

fn b(value: bool) -> i32 {
    value as i32
}

fn v(value: Vector) -> String {
    format!("{} {} {}", f(value.x), f(value.y), f(value.z))
}

fn text(value: Option<&str>) -> String {
    value
        .map(|value| format!("\"{value}\""))
        .unwrap_or_else(|| "null".to_string())
}

fn dump_zone(out: &mut String, zone: &Rc<dyn UniverseZone>) {
    let center = zone.get_position();
    let orientation = zone.get_orientation();
    let radius = zone.get_radius();
    let size = zone.get_size();
    let found = Universe::get_zone(zone.get_id());
    let _ = writeln!(
        out,
        "  zone {:08x} shape {} radius {} size {} lookup {}",
        zone.get_id(),
        zone.get_shape() as i32,
        f(radius),
        v(size),
        b(found.is_some_and(|found| std::ptr::addr_eq(Rc::as_ptr(&found), Rc::as_ptr(zone))))
    );
    let offsets = [
        Vector::new(0.0, 0.0, 0.0),
        Vector::new(radius * 0.5, 0.0, 0.0),
        Vector::new(0.0, radius * 0.5, 0.0),
        Vector::new(0.0, 0.0, radius * 0.5),
        Vector::new(radius * 0.9, 0.0, 0.0),
        Vector::new(0.0, 0.0, radius * 1.1),
        Vector::new(radius * 0.3, radius * 0.3, radius * 0.3),
        Vector::new(radius * 2.0, radius, 0.0),
        Vector::new(size.x * 0.45, size.y * 0.45, size.z * 0.45),
    ];
    for offset in offsets {
        let point = center + orientation * offset;
        let _ = writeln!(
            out,
            "    point {} in {} {} xz {} distance {} classify {} immersion {} edge {}",
            v(point),
            b(zone.in_zone(point, 0.0)),
            b(zone.in_zone(point, 10.0)),
            b(zone.in_zone_xz(point, 0.0)),
            f(zone.get_distance(point)),
            f(zone.classify_point(point)),
            f(zone.get_immersion(point)),
            v(zone.get_edge_point(point))
        );
    }
    for direction in [
        Vector::new(1.0, 0.0, 0.0),
        Vector::new(0.0, 1.0, 0.0),
        Vector::new(0.0, 0.0, 1.0),
        Vector::new(0.6, 0.8, 0.0),
    ] {
        let _ = writeln!(
            out,
            "    edge {} {}",
            v(direction),
            f(zone.get_edge_distance(direction))
        );
    }
    let segments = [
        (
            center + orientation * Vector::new(radius * 2.0, 0.0, 0.0),
            center - orientation * Vector::new(radius * 2.0, 0.0, 0.0),
        ),
        (
            center + orientation * Vector::new(0.0, radius * 2.0, radius * 0.1),
            center + orientation * Vector::new(0.0, -radius * 2.0, radius * 0.1),
        ),
        (
            center + orientation * Vector::new(radius * 3.0, radius * 3.0, 0.0),
            center + orientation * Vector::new(radius * 3.0, -radius * 3.0, 0.0),
        ),
    ];
    for (start, end) in segments {
        let mut intersection = Vector::new(0.0, 0.0, 0.0);
        let hit = zone.intersect(start, end, &mut intersection);
        let _ = writeln!(out, "    intersect {} {}", b(hit), v(intersection));
    }
    let count = zone.get_faction_count();
    let mut factions = String::new();
    for index in -1..=count as i32 {
        let mut faction = ReputationGroupId::default();
        let mut weight = -1.0;
        let found = zone.get_faction(index, &mut faction, &mut weight);
        let _ = write!(
            factions,
            " {}:{:08x}:{}",
            b(found),
            faction.value,
            f(weight)
        );
    }
    let mut spacedust = CacheString::new();
    let mut max_particles = -1;
    let dust = zone.get_spacedust(&mut spacedust, &mut max_particles);
    let _ = writeln!(
        out,
        "    factions {count}{factions} dust {} {} {} music {:08x} path {} visit {} name {} info {} flight {}",
        b(dust),
        spacedust.value(),
        max_particles,
        zone.get_music().id,
        b(zone.has_path_label()),
        zone.get_visit().0,
        zone.get_name().0,
        zone.get_ids_info().0,
        b(zone.changes_flight())
    );
}

pub fn dump(out: &mut String) {
    let _ = writeln!(out, "[universe_ids]");
    let _ = writeln!(
        out,
        "systems {} bases {}",
        Universe::get_system_count(),
        Universe::get_base_count()
    );
    let mut systems: Vec<Rc<dyn UniverseStarSystem>> = Vec::new();
    let mut system = Universe::get_first_system();
    while let Some(current) = system {
        systems.push(current);
        system = Universe::get_next_system();
    }
    for system in &systems {
        let nickname = system.get_nickname();
        let id = Universe::get_system_id(nickname.as_deref());
        let found = Universe::get_system(id);
        let _ = writeln!(
            out,
            "system {} {:08x} lookup {} prefix {} music {:08x} scale {} position {} visit {} objects {} connections {}",
            text(nickname.as_deref()),
            id.value,
            b(
                found
                    .is_some_and(|found| std::ptr::addr_eq(Rc::as_ptr(&found), Rc::as_ptr(system)))
            ),
            system.get_message_id_prefix(),
            system.get_music(),
            f(system.get_nav_map_scale()),
            v(system.get_position()),
            system.get_visit().0,
            system.get_object_count(),
            system.get_connection_count()
        );
        let object = UniverseStarSystemSystemObject::new();
        let mut index = 0;
        while system.get_object(index, &object) {
            let nickname = object.nickname.borrow().clone();
            let vibe = SolarReputations::find(IdString::new_name(Some(&nickname)));
            let _ = writeln!(out, "  object {index} {nickname} vibe {vibe}");
            index += 1;
        }
        let missing = system.get_object(-1, &object);
        let _ = writeln!(out, "  object -1 {}", b(missing));
    }
    let _ = writeln!(
        out,
        "missing system {:08x} {}",
        Universe::get_system_id(Some("no_such_system")).value,
        b(Universe::get_system(SystemId::new(1)).is_some())
    );
    let mut base = Universe::get_first_base();
    while let Some(current) = base {
        let nickname = current.get_nickname();
        let id = Universe::get_base_id(nickname.as_deref());
        let found = Universe::get_base(id);
        let _ = writeln!(
            out,
            "base {} {:08x} lookup {} system {:08x} file {} run_by {} name {} object {:08x} visit {} autosave {} ships {:08x} {:08x} {:08x} terrain {:08x} {:08x}",
            text(nickname.as_deref()),
            id.value,
            b(found
                .is_some_and(|found| std::ptr::addr_eq(Rc::as_ptr(&found), Rc::as_ptr(&current)))),
            current.get_system().value,
            current.get_file(),
            current.get_base_run_by(),
            current.get_name().0,
            current.get_space_object().value,
            current.get_visit().0,
            b(current.is_autosave_forbidden()),
            current.get_small_ship1().value,
            current.get_medium_ship1().value,
            current.get_large_ship1().value,
            current.get_terrain_tiny().value,
            current.get_terrain_dynamic2().value
        );
        base = Universe::get_next_base();
    }
    let _ = writeln!(
        out,
        "missing base {:08x} {}",
        Universe::get_base_id(Some("no_such_base")).value,
        b(Universe::get_base(BaseId::new(1)).is_some())
    );
    let _ = writeln!(
        out,
        "missing zone {} {}",
        b(Universe::get_zone(1).is_some()),
        b(Universe::get_zone_nickname(Some("no_such_zone")).is_some())
    );

    let _ = writeln!(out, "[universe_zones]");
    for system in &systems {
        let _ = writeln!(out, "system {:08x}", system.get_id().value);
        for entry in system.get_zones() {
            let _ = writeln!(
                out,
                "  state {} {} {}",
                entry.state.section,
                entry.state.entry,
                b(entry.state.at_end)
            );
            dump_zone(out, &entry.zone);
        }
    }

    let _ = writeln!(out, "[universe_goods]");
    let goods = GoodList::get().goods.borrow().clone();
    for good in &goods {
        let id = good.good_id.get();
        let archetype = good.archetype_id.get();
        let by_id = GoodList::find_by_id(id);
        let by_archetype = GoodList::find_by_archetype(archetype);
        let by_ship = GoodList::get().find_by_ship_archetype(good.ship_archetype_id.get());
        let _ = writeln!(
            out,
            "good {:08x} lookup {} archetype {:08x} by_archetype {:08x} archetype_of {:08x} good_of {:08x} combinable {} by_ship {:08x} visual {} addons {} {} loadout {}",
            id.value,
            b(by_id.is_some_and(|found| Rc::ptr_eq(&found, good))),
            archetype.value,
            by_archetype
                .map(|found| found.good_id.get().value)
                .unwrap_or(0),
            GoodList::get_archetype_id(id).value,
            GoodList::get_good_id(archetype).value,
            b(GoodList::is_combinable(archetype)),
            by_ship.map(|found| found.good_id.get().value).unwrap_or(0),
            b(good.has_visual_attachment()),
            good.addons_mid.borrow().len(),
            good.addons_high.borrow().len(),
            good.loadout.equip.borrow().len()
        );
    }

    let _ = writeln!(out, "[universe_bases]");
    if let Some(bases) = BaseDataList::get() {
        let list = bases.bases.borrow().clone();
        for base in &list {
            let found = bases.get_base_data(base.base_id.get());
            let _ = writeln!(
                out,
                "base {:08x} lookup {} market {}",
                base.base_id.get().value,
                b(found.is_some_and(|found| Rc::ptr_eq(&found, base))),
                base.get_market().len()
            );
            for (id, good) in base.get_market() {
                let _ = writeln!(
                    out,
                    "  good {:08x} sold {} bought {}",
                    id.value,
                    b(MarketGoodInfo::is_sold_by_base(&good)),
                    b(MarketGoodInfo::is_bought_by_base(&good))
                );
            }
            for room in base.get_const_room_data_list() {
                room.load();
                let found = bases.get_unloaded_room_data(room.room_id.get());
                let _ = writeln!(
                    out,
                    "  room {:08x} lookup {} cameras {} setpoints {} placements {} camera {}",
                    room.room_id.get().value,
                    b(found.is_some_and(|found| Rc::ptr_eq(&found, &room))),
                    room.cameras.count(),
                    room.setpoints.count(),
                    room.placements.count(),
                    text(room.camera_name.borrow().as_deref())
                );
                for index in 0..room.cameras.count() {
                    let camera = room.cameras.get(index);
                    let name = camera.name.borrow().clone();
                    let by_name = room.find_camera(Some(&name), Some("dump"));
                    let generic = room.find_camera_generic(&name, Some("dump"));
                    let _ = writeln!(
                        out,
                        "    camera {name} find {} generic {}",
                        b(by_name.is_some_and(|found| Rc::ptr_eq(&found, &camera))),
                        b(generic.is_some_and(|found| Rc::ptr_eq(&found, &camera)))
                    );
                }
                for index in 0..room.setpoints.count() {
                    let setpoint = room.setpoints.get(index);
                    let name = setpoint.name.borrow().clone();
                    let by_name = room.find_setpoint(name.as_deref(), Some("dump"));
                    let generic = name
                        .as_deref()
                        .and_then(|name| room.find_setpoint_generic(name, Some("dump")));
                    let properties = &setpoint.properties;
                    let _ = writeln!(
                        out,
                        "    setpoint {} find {} generic {} valid {} special {} occupancy {} role {} zone {} segment {} posture {} combined {}",
                        text(name.as_deref()),
                        b(by_name.is_some_and(|found| Rc::ptr_eq(&found, &setpoint))),
                        b(generic.is_some_and(|found| Rc::ptr_eq(&found, &setpoint))),
                        b(properties.valid.get()),
                        b(properties.special.get()),
                        properties.occupancy.get() as i32,
                        properties.role.borrow(),
                        properties.zone.get(),
                        properties.segment.borrow(),
                        properties.posture.get() as i32,
                        text(properties.combine_to_name().as_deref())
                    );
                }
                for index in 0..room.placements.count() {
                    let placement = room.placements.get(index);
                    let name = placement.name.borrow().clone();
                    let _ = writeln!(
                        out,
                        "    placement {} named {} upper {}",
                        text(name.as_deref()),
                        b(placement.is_named(name.as_deref())),
                        b(placement.is_named(name.as_deref().map(str::to_uppercase).as_deref()))
                    );
                }
                let missing = room.find_setpoint(Some("no_such_setpoint"), Some("dump"));
                let missing_camera = room.find_camera(Some("no_such_camera"), Some("dump"));
                let _ = writeln!(
                    out,
                    "    missing {} {}",
                    b(missing.is_some()),
                    b(missing_camera.is_some())
                );
            }
        }
    }

    let _ = writeln!(out, "[universe_petals]");
    for name in [
        "Room",
        "Spaceship",
        "Solar",
        "Asteroid",
        "Equipment",
        "Equipment Cart",
        "Prop",
        "room",
        "",
    ] {
        let _ = writeln!(
            out,
            "category {} {}",
            text(Some(name)),
            PetalInterfaceDatabase::get_category(Some(name)).0
        );
    }
    let _ = writeln!(
        out,
        "category null {}",
        PetalInterfaceDatabase::get_category(None).0
    );
    let petals = PetalDatabase::get();
    for category in [
        PetalCategory::Room,
        PetalCategory::EquipmentCart,
        PetalCategory::Prop,
        PetalCategory::Ship,
    ] {
        for (id, record) in petals.get_records(category) {
            let found = petals.find_record(category, id);
            let _ = writeln!(
                out,
                "record {} {id:08x} {} lookup {} hardpoints {}",
                category.0,
                record.name.borrow(),
                b(found.is_some_and(|found| Rc::ptr_eq(&found, &record))),
                record.hardpoints.borrow().len()
            );
        }
    }

    let _ = writeln!(out, "[universe_setpoints]");
    for name in [
        "Zg/PC/player/01/A/stand",
        "Zs/NPC/bartender/02/b_long_segment_name/sitlow",
        "Zg/RPC/x/-3/A/sithigh",
        "Zg/none/x/7/A/weird",
        "zg//a//b",
        "Zg/pc/a/z9/A/stand",
        "Zg/alien/a/1/A/stand",
        "Other/thing",
        "Zg/pc",
        " Zs/npc/role/ +4/seg",
        "Zs/npc/role/ +4/seg",
        "Zs/npc/role/\t-12/seg",
        "Zg/pc/a/9z/A/stand",
        "Zg/pc/a/99999999999/A/stand",
    ] {
        let properties = SetpointProperties::new();
        properties.extract_from_name(name);
        let _ = writeln!(
            out,
            "{} valid {} special {} occupancy {} role {} zone {} segment {} posture {} combined {}",
            text(Some(name)),
            b(properties.valid.get()),
            b(properties.special.get()),
            properties.occupancy.get() as i32,
            properties.role.borrow(),
            properties.zone.get(),
            properties.segment.borrow(),
            properties.posture.get() as i32,
            text(properties.combine_to_name().as_deref())
        );
    }
}
