use liberty_files::file_systems::FileSystem;
use liberty_files::ini::IniReader;
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeClassType;
use liberty_game::common::ArchetypeCommodity;
use liberty_game::common::ArchetypeEquippedObject;
use liberty_game::common::ArchetypeGun;
use liberty_game::common::ArchetypeIArchetypeEnumerator;
use liberty_game::common::ArchetypeId;
use liberty_game::common::ArchetypeMine;
use liberty_game::common::ArchetypeMunition;
use liberty_game::common::ArchetypeProjectile;
use liberty_game::common::ArchetypeRoot;
use liberty_game::common::ArchetypeShieldGenerator;
use liberty_game::common::ArchetypeShip;
use liberty_game::common::ArchetypeSolar;
use liberty_game::common::CacheString;
use liberty_game::common::CollisionGroupState;
use liberty_game::common::DetailSwitchTable;
use liberty_game::common::EquipmentItem;
use liberty_game::common::EquipmentItemList;
use liberty_game::common::EquipmentItemVector;
use liberty_game::common::FlashLightSetInfo;
use liberty_game::common::HardpointType;
use liberty_game::common::IdString;
use liberty_game::common::Loadout;
use liberty_game::common::OwnerVector;
use liberty_game::common::PhysicsArchetype;
use liberty_game::common::WeaponModifierDatabase;
use liberty_game::common::archetype_as_equipment;
use liberty_game::common::archetype_as_launcher;
use std::any::Any;
use std::cell::RefCell;
use std::fmt::Write;
use std::rc::Rc;

struct Collector {
    list: RefCell<Vec<Rc<dyn ArchetypeRoot>>>,
}

impl ArchetypeIArchetypeEnumerator for Collector {
    fn enumerate(&self, archetype: &Rc<dyn ArchetypeRoot>) -> bool {
        self.list.borrow_mut().push(archetype.clone());
        true
    }
}

fn f(value: f32) -> String {
    format!("{:08x}", value.to_bits())
}

fn b(value: bool) -> i32 {
    value as i32
}

fn collect(enumerate: fn(&Rc<dyn ArchetypeIArchetypeEnumerator>)) -> Vec<Rc<dyn ArchetypeRoot>> {
    let collector = Rc::new(Collector {
        list: RefCell::new(Vec::new()),
    });
    enumerate(&(collector.clone() as Rc<dyn ArchetypeIArchetypeEnumerator>));
    collector.list.borrow().clone()
}

fn same(left: Option<Rc<dyn ArchetypeRoot>>, right: &Rc<dyn ArchetypeRoot>) -> i32 {
    b(left.is_some_and(|left| std::ptr::addr_eq(Rc::as_ptr(&left), Rc::as_ptr(right))))
}

fn dump_equipped(out: &mut String, archetype: &Rc<dyn ArchetypeEquippedObject>) {
    let base = archetype.archetype_equipped_object_base();
    let docks = base.dock_info.borrow().len() as i32;
    let mut valid = String::new();
    for terminal in -1..=docks {
        let _ = write!(valid, "{}", b(archetype.dock_terminal_valid(terminal)));
    }
    let _ = writeln!(out, "  docks {docks} valid {valid}");
    let mut groups: Vec<CollisionGroupState> = vec![CollisionGroupState::default()];
    archetype.get_undamaged_collision_group_list(&mut groups);
    for state in &groups {
        let by_id = archetype.get_group_by_id(state.id);
        let by_name = by_id
            .as_ref()
            .and_then(|group| archetype.get_group_by_name(&group.part.borrow()));
        let _ = writeln!(
            out,
            "  group {} health {} by_id {} by_name {}",
            state.id,
            f(state.health),
            by_id.map(|group| group.id.get() as i32).unwrap_or(-1),
            by_name.map(|group| group.id.get() as i32).unwrap_or(-1)
        );
    }
    let missing = archetype.get_group_by_name(&CacheString::new_text(Some("no_such_group")));
    let _ = writeln!(out, "  group missing {}", b(missing.is_some()));
}

fn dump_loaded(out: &mut String, archetype: &Rc<dyn ArchetypeRoot>) {
    let loaded = archetype.load();
    let base = archetype.archetype_root_base();
    let _ = writeln!(
        out,
        "  load {} loaded {} refs {} script {}",
        b(loaded),
        b(archetype.is_loaded()),
        archetype.get_reference_count(),
        b(archetype.get_script_set().is_some())
    );
    if let Some(engine) = archetype.engine_archetype() {
        let _ = writeln!(
            out,
            "  engine {} crc {:08x} parts {} joints {} compound {} hardpoints {}",
            engine.name(),
            engine.crc(),
            engine.parts().len(),
            engine.joints().len(),
            b(engine.is_compound()),
            engine.hardpoint_names().join(",")
        );
    }
    let parts: Vec<(u32, Rc<liberty_game::common::PhysicsArchetypePart>)> = base
        .physical_parts
        .borrow()
        .iter()
        .map(|(id, part)| (*id, part.clone()))
        .collect();
    for (id, part) in &parts {
        let minimum = part.extents_min.get();
        let maximum = part.extents_max.get();
        let hardpoints: Vec<String> = part
            .hardpoints
            .borrow()
            .iter()
            .map(|hardpoint| format!("{hardpoint:08x}"))
            .collect();
        let _ = writeln!(
            out,
            "  part {id:08x} fixed {} surface {} min {} {} {} max {} {} {} hardpoints {}",
            b(part.fixed.get()),
            b(part.surface.borrow().is_some()),
            f(minimum.x),
            f(minimum.y),
            f(minimum.z),
            f(maximum.x),
            f(maximum.y),
            f(maximum.z),
            hardpoints.join(",")
        );
        let found = archetype.get_physical_part(*id);
        let _ = writeln!(
            out,
            "  part lookup {}",
            b(found.is_some_and(|found| Rc::ptr_eq(&found, part)))
        );
    }
    archetype.release();
    let _ = writeln!(
        out,
        "  released loaded {} refs {}",
        b(archetype.is_loaded()),
        archetype.get_reference_count()
    );
}

fn dump_kind(
    out: &mut String,
    name: &str,
    archetypes: &[Rc<dyn ArchetypeRoot>],
    lookup: &dyn Fn(IdString) -> Option<Rc<dyn ArchetypeRoot>>,
) {
    let _ = writeln!(out, "[{name}] {}", archetypes.len());
    for archetype in archetypes {
        let id = archetype.get_id();
        let base = archetype.archetype_root_base();
        let _ = writeln!(
            out,
            "{:08x} class {} small {} large {:08x} maxhp {} refs {} lookup {} file {}",
            id.value,
            archetype.get_class_type() as i32,
            Archetype::large_id_to_small_id(id),
            Archetype::small_id_to_large_id(Archetype::large_id_to_small_id(id)).value,
            Archetype::get_max_hit_points(id),
            archetype.get_reference_count(),
            same(lookup(base.nickname.get()), archetype),
            base.archetype_file.borrow().value()
        );
        if let Some(equipment) = archetype_as_equipment(archetype) {
            let loot = equipment
                .get_loot_appearance()
                .map(|loot| loot.get_id().value)
                .unwrap_or(0);
            let pod = equipment
                .get_pod_appearance()
                .map(|pod| pod.get_id().value)
                .unwrap_or(0);
            let _ = writeln!(
                out,
                "  hardpoint_type {} attached {} loot {loot:08x} pod {pod:08x}",
                equipment.get_hardpoint_type() as i32,
                b(equipment.is_attached())
            );
            let any = archetype.clone() as Rc<dyn Any>;
            if let Ok(commodity) = any.clone().downcast::<ArchetypeCommodity>() {
                let _ = writeln!(out, "  decay {}", f(commodity.get_decay_per_second()));
            }
            if let Ok(gun) = any.clone().downcast::<ArchetypeGun>() {
                let count = gun.get_hardpoint_type_count();
                let types: Vec<String> = (-1..=count)
                    .map(|index| (gun.get_hardpoint_type_by_index(index) as i32).to_string())
                    .collect();
                let _ = writeln!(
                    out,
                    "  gun types {count} {} range {}",
                    types.join(","),
                    f(gun.get_munition_range())
                );
            }
            if let Ok(generator) = any.downcast::<ArchetypeShieldGenerator>() {
                let count = generator.get_hardpoint_type_count();
                let types: Vec<String> = (-1..=count)
                    .map(|index| (generator.get_hardpoint_type_by_index(index) as i32).to_string())
                    .collect();
                let _ = writeln!(out, "  shield types {count} {}", types.join(","));
            }
        }
        let any = archetype.clone() as Rc<dyn Any>;
        if let Ok(ship) = any.clone().downcast::<ArchetypeShip>() {
            let types: Vec<HardpointType> = Archetype::with_hardpoint_types(|table| {
                table.borrow().iter().map(|entry| entry.value).collect()
            });
            for r#type in types {
                if let Some(hardpoints) = ship.get_legal_hardpoints(r#type) {
                    let names: Vec<String> = hardpoints
                        .iter()
                        .map(|hardpoint| hardpoint.value())
                        .collect();
                    let _ = writeln!(out, "  legal {} {}", r#type as i32, names.join(","));
                }
            }
            dump_equipped(out, &(ship as Rc<dyn ArchetypeEquippedObject>));
        } else if let Ok(solar) = any.downcast::<ArchetypeSolar>() {
            dump_equipped(out, &(solar as Rc<dyn ArchetypeEquippedObject>));
        }
    }
}

const EQUIPMENT_INI: &str = "[Motor]\nnickname = missile01_mark01_rtc_motor\naccel = 77\nlifetime = 2.5\ndelay = 0.25\n[Motor]\nnickname = arch_test_motor\naccel = 12\n[Explosion]\nnickname = mine01_mark01_explosion\nradius = 33\neffect = arch_test_effect, 0.5\ndebris_type = arch_test_debris, 3\nprocess = shatter\n[Gun]\nnickname = li_gun01_mark01\ndispersion_angle = 7\nturn_rate = 45\npower_usage = 9\nmuzzle_velocity = 1234\nprojectile_archetype = li_gun01_mark01_ammo\nhit_pts = 55\n[Gun]\nnickname = arch_test_gun\ninherit = li_gun01_mark01\ngun_azimuth = -30, 30\nhp_gun_type = hp_gun_special_2, hp_turret_special_3\n[ShieldGenerator]\nnickname = arch_test_shield\ninherit = shield01_mark01_lf\nhp_shield_type = hp_elite_shield_special_1\n[Munition]\nnickname = li_gun01_mark01_ammo\nhull_damage = 99\nseeker = LOCK\nmotor = arch_test_motor\nlifetime = 3\n[Mine]\nnickname = arch_test_mine\ninherit = mine01_mark01_ammo\ntop_speed = 50\n[MineDropper]\nnickname = arch_test_dropper\ninherit = mine01_mark01\n[Commodity]\nnickname = arch_test_commodity\ndecay_per_second = 9\nhit_pts = 20\npod_appearance = arch_test_missing\n[Gun]\nnickname = arch_test_gun\nturn_rate = 1\n";

const SHIPS_INI: &str = "[Ship]\nnickname = arch_test_ship\ninherit = li_fighter\nhold_size = 77\n[CollisionGroup]\nobj = arch_test_part\ntype = Port_Wing\nhit_pts = 50\ndmg_hp = HpTest\ndmg_obj = arch_test_debris\nfuse = arch_test_fuse, 0, 10\nlinked_equip = engine, 0.5\n[Ship]\nnickname = li_fighter\nhold_size = 12\nlinear_drag = 3\n[Simple]\nnickname = arch_test_simple\nmass = 3\n[Simple]\nnickname = arch_test_simple\nmass = 4\nhit_pts = 9\n";

const SOLAR_INI: &str = "[Solar]\nnickname = arch_test_solar\ninherit = docking_ring\ntoughness = 4\n[CollisionGroup]\nobj = arch_test_solar_part\n[Solar]\nnickname = docking_ring\ntoughness = 9\n";

fn dump_test_archetype(out: &mut String, name: &str) {
    let id = IdString::new_name(Some(name));
    let archetype: Option<Rc<dyn ArchetypeRoot>> = Archetype::get_equipment_by_name(id)
        .map(|archetype| archetype as Rc<dyn ArchetypeRoot>)
        .or_else(|| {
            Archetype::get_ship_by_name(id).map(|archetype| archetype as Rc<dyn ArchetypeRoot>)
        })
        .or_else(|| {
            Archetype::get_solar_by_name(id).map(|archetype| archetype as Rc<dyn ArchetypeRoot>)
        })
        .or_else(|| Archetype::get_simple_by_name(id));
    let Some(archetype) = archetype else {
        let _ = writeln!(out, "{name} missing");
        return;
    };
    let base = archetype.archetype_root_base();
    let _ = writeln!(
        out,
        "{name} {:08x} class {} hp {} mass {} file {} type {:08x} refs {}",
        archetype.get_id().value,
        archetype.get_class_type() as i32,
        f(base.hit_points.get()),
        f(base.mass.get()),
        base.archetype_file.borrow().value(),
        base.r#type.get().0,
        archetype.get_reference_count()
    );
    let any = archetype.clone() as Rc<dyn Any>;
    if let Some(equipment) = archetype_as_equipment(&archetype) {
        let equipment_base = equipment.archetype_equipment_base();
        let _ = writeln!(
            out,
            "  volume {} units {} lootable {} hardpoint {}",
            f(equipment_base.volume.get()),
            equipment_base.units_per_container.get(),
            b(equipment_base.lootable.get()),
            equipment.get_hardpoint_type() as i32
        );
    }
    if let Some(launcher) = archetype_as_launcher(&archetype) {
        let launcher_base = launcher.archetype_launcher_base();
        let _ = writeln!(
            out,
            "  power {} refire {} muzzle {} projectile {:08x}",
            f(launcher_base.power_usage.get()),
            f(launcher_base.refire_delay.get()),
            f(launcher_base.muzzle_velocity.get()),
            launcher_base.projectile_archetype.get().id
        );
    }
    if let Ok(gun) = any.clone().downcast::<ArchetypeGun>() {
        let limits: Vec<String> = gun
            .turret_limits
            .borrow()
            .iter()
            .map(|limit| f(*limit))
            .collect();
        let types: Vec<String> = gun
            .gun_hardpoint_types
            .borrow()
            .iter()
            .map(|r#type| (*r#type as i32).to_string())
            .collect();
        let _ = writeln!(
            out,
            "  gun dispersion {} turn {} limits {} types {} range {}",
            f(gun.dispersion_angle.get()),
            f(gun.turn_rate.get()),
            limits.join(","),
            types.join(","),
            f(gun.get_munition_range())
        );
    }
    if let Ok(munition) = any.clone().downcast::<ArchetypeMunition>() {
        let projectile = munition.archetype_projectile_base();
        let _ = writeln!(
            out,
            "  munition hull {} seeker {} guided {} motor {:08x} lifetime {} fov {}",
            f(munition.hull_damage.get()),
            munition.seeker.get() as i32,
            b(munition.is_guided()),
            munition.motor_id.get().id,
            f(projectile.life_time.get()),
            f(munition.seeker_fov_cosine.get())
        );
    }
    if let Ok(mine) = any.clone().downcast::<ArchetypeMine>() {
        let _ = writeln!(
            out,
            "  mine top {} accel {} ammo {} safe {}",
            f(mine.top_speed.get()),
            f(mine.acceleration.get()),
            b(mine.base.requires_ammo.get()),
            f(mine.base.owner_safe_time.get())
        );
    }
    if let Ok(generator) = any.clone().downcast::<ArchetypeShieldGenerator>() {
        let types: Vec<String> = generator
            .shield_hardpoint_types
            .borrow()
            .iter()
            .map(|r#type| (*r#type as i32).to_string())
            .collect();
        let _ = writeln!(
            out,
            "  shield capacity {} regeneration {} types {}",
            f(generator.max_capacity.get()),
            f(generator.regeneration_rate.get()),
            types.join(",")
        );
    }
    if let Ok(commodity) = any.clone().downcast::<ArchetypeCommodity>() {
        let _ = writeln!(
            out,
            "  commodity decay {} pod {}",
            f(commodity.get_decay_per_second()),
            b(commodity.pod_appearance.borrow().is_some())
        );
    }
    if let Ok(ship) = any.clone().downcast::<ArchetypeShip>() {
        let _ = writeln!(
            out,
            "  ship hold {} drag {} nozzles {} tractor {} types {}",
            f(ship.hold_size.get()),
            f(ship.linear_drag.get()),
            ship.exhaust_nozzle_count.get(),
            ship.tractor_source_hardpoint.borrow().value(),
            ship.hardpoint_types.borrow().len()
        );
    }
    if let Ok(solar) = any.clone().downcast::<ArchetypeSolar>() {
        let _ = writeln!(
            out,
            "  solar toughness {} radius {} loadout {:08x}",
            solar.toughness.get(),
            f(solar.solar_radius.get()),
            solar.loadout_id.get().id
        );
    }
    let equipped: Option<Rc<dyn ArchetypeEquippedObject>> =
        match any.clone().downcast::<ArchetypeShip>() {
            Ok(ship) => Some(ship),
            Err(any) => any
                .downcast::<ArchetypeSolar>()
                .ok()
                .map(|solar| solar as Rc<dyn ArchetypeEquippedObject>),
        };
    if let Some(equipped) = equipped {
        let base = equipped.archetype_equipped_object_base();
        let _ = writeln!(
            out,
            "  links {} fuses {} docks {} camera {}",
            base.shield_links.borrow().len(),
            base.fuse_ignitions.base.borrow().len(),
            base.dock_info.borrow().len(),
            b(base.docking_camera.get())
        );
        let mut group = base.collision_groups.borrow().clone();
        while let Some(current) = group {
            let _ = writeln!(
                out,
                "  group {} {} type {} hp {} parent {} self {} fuses {} linked {:08x} {}",
                current.id.get(),
                current.part.borrow().value(),
                current.r#type.get() as u32,
                current.hit_points.get(),
                current.parent_damage_objects.base.borrow().len(),
                current.group_damage_objects.base.borrow().len(),
                current.fuses.base.borrow().len(),
                current.linked_equipment_type.get().0,
                f(current.linked_equipment_damage.get())
            );
            group = current.next.borrow().clone();
        }
    }
}

fn dump_redefine(out: &mut String) {
    let _ = writeln!(out, "[redefine]");
    let folder = std::env::args().nth(3).unwrap_or_default();
    let files = [
        ("arch_equipment.ini", EQUIPMENT_INI),
        ("arch_ships.ini", SHIPS_INI),
        ("arch_solar.ini", SOLAR_INI),
    ];
    for (name, text) in files {
        let _ = FileSystem::write_all_bytes(&FileSystem::join(&folder, name), text.as_bytes());
    }
    let equipment =
        Archetype::load_equipment(&FileSystem::join(&folder, "arch_equipment.ini"), true, None);
    let ships = Archetype::load_ships(&FileSystem::join(&folder, "arch_ships.ini"), true, None);
    let solars = Archetype::load_solar(&FileSystem::join(&folder, "arch_solar.ini"), true, None);
    let _ = writeln!(out, "loaded {equipment} {ships} {solars}");
    for name in [
        "li_gun01_mark01",
        "arch_test_gun",
        "arch_test_shield",
        "shield01_mark01_lf",
        "li_gun01_mark01_ammo",
        "arch_test_mine",
        "arch_test_dropper",
        "arch_test_commodity",
        "arch_test_ship",
        "li_fighter",
        "arch_test_solar",
        "docking_ring",
        "arch_test_simple",
    ] {
        dump_test_archetype(out, name);
    }
    for name in ["missile01_mark01_rtc_motor", "arch_test_motor"] {
        let motor = Archetype::get_motor(ArchetypeId::new(IdString::new_name(Some(name)).id));
        match motor {
            Some(motor) => {
                let _ = writeln!(
                    out,
                    "motor {name} delay {} accel {} lifetime {}",
                    f(motor.delay.get()),
                    f(motor.acceleration.get()),
                    f(motor.lifetime.get())
                );
            }
            None => {
                let _ = writeln!(out, "motor {name} missing");
            }
        }
    }
    if let Some(explosion) =
        Archetype::get_explosion(IdString::new_name(Some("mine01_mark01_explosion")))
    {
        let effects: Vec<String> = explosion
            .effects
            .borrow()
            .iter()
            .map(|effect| format!("{:08x}:{}", effect.effect_id.id, f(effect.time)))
            .collect();
        let debris: Vec<String> = explosion
            .debris_types
            .borrow()
            .iter()
            .map(|debris| format!("{:08x}:{}", debris.r#type.id, f(debris.count.get())))
            .collect();
        let _ = writeln!(
            out,
            "explosion radius {} process {} effects {} debris {}",
            f(explosion.radius.get()),
            explosion.process.get() as i32,
            effects.join(","),
            debris.join(",")
        );
    }
    let small_to_large = Archetype::with_small_to_large(|list| list.borrow().len());
    let _ = writeln!(out, "ids {small_to_large}");
}

pub fn dump(out: &mut String) {
    let _ = writeln!(out, "[archetype_ids]");
    let small_to_large = Archetype::with_small_to_large(|list| list.borrow().clone());
    let _ = writeln!(out, "count {}", small_to_large.len());
    for (index, id) in small_to_large.iter().enumerate() {
        let _ = writeln!(
            out,
            "{} {:08x} {}",
            index + 1,
            id.value,
            Archetype::large_id_to_small_id(*id)
        );
    }
    let _ = writeln!(
        out,
        "small 0 {:08x} past {:08x} large none {}",
        Archetype::small_id_to_large_id(0).value,
        Archetype::small_id_to_large_id(small_to_large.len() as u16 + 1).value,
        Archetype::large_id_to_small_id(ArchetypeId::new(1))
    );

    let simples = collect(Archetype::enumerate_simples);
    let equipment = collect(Archetype::enumerate_equipment);
    let ships = collect(Archetype::enumerate_ships);
    let solars = collect(Archetype::enumerate_solars);
    let asteroids = collect(Archetype::enumerate_asteroids);
    let dynamic_asteroids = collect(Archetype::enumerate_dynamic_asteroids);
    dump_kind(out, "simples", &simples, &|name| {
        Archetype::get_simple_by_name(name)
    });
    dump_kind(out, "equipment", &equipment, &|name| {
        Archetype::get_equipment_by_name(name).map(|archetype| archetype as Rc<dyn ArchetypeRoot>)
    });
    dump_kind(out, "ships", &ships, &|name| {
        Archetype::get_ship_by_name(name).map(|archetype| archetype as Rc<dyn ArchetypeRoot>)
    });
    dump_kind(out, "solars", &solars, &|name| {
        Archetype::get_solar_by_name(name).map(|archetype| archetype as Rc<dyn ArchetypeRoot>)
    });
    dump_kind(out, "asteroids", &asteroids, &|name| {
        Archetype::get_asteroid_by_name(name).map(|archetype| archetype as Rc<dyn ArchetypeRoot>)
    });
    dump_kind(out, "dynamic_asteroids", &dynamic_asteroids, &|name| {
        Archetype::get_dynamic_asteroid(ArchetypeId::new(name.id))
            .map(|archetype| archetype as Rc<dyn ArchetypeRoot>)
    });

    let _ = writeln!(out, "[motors]");
    let motors: Vec<_> = Archetype::with_motors(|database| {
        database.borrow().map.borrow().values().cloned().collect()
    });
    for motor in &motors {
        let found = Archetype::get_motor(ArchetypeId::new(motor.nickname.get().id));
        let _ = writeln!(
            out,
            "{:08x} delay {} accel {} lifetime {} lookup {}",
            motor.nickname.get().id,
            f(motor.delay.get()),
            f(motor.acceleration.get()),
            f(motor.lifetime.get()),
            b(found.is_some_and(|found| Rc::ptr_eq(&found, motor)))
        );
    }

    let _ = writeln!(out, "[names]");
    for name in ["NONE", "moon", "Fighter", "bullet", "not_a_type"] {
        let _ = writeln!(
            out,
            "type {name} {:08x}",
            Archetype::decode_type(Some(name)).0
        );
    }
    for name in [
        "hp_gun",
        "HP_TURRET_SPECIAL_10",
        "hp_freighter_shield_special_10",
        "hp_torpedo_special_1",
        "nothing",
    ] {
        let _ = writeln!(
            out,
            "hardpoint {name} {}",
            Archetype::decode_hardpoint_type(Some(name)) as i32
        );
    }
    let _ = writeln!(
        out,
        "hardpoint null {}",
        Archetype::decode_hardpoint_type(None) as i32
    );

    let _ = writeln!(out, "[explosion_lookup]");
    for (id, explosion) in Archetype::census_explosions() {
        let found = Archetype::get_explosion(explosion.id.get());
        let _ = writeln!(
            out,
            "{id:08x} lookup {}",
            b(found.is_some_and(|found| Rc::ptr_eq(&found, &explosion)))
        );
    }

    let _ = writeln!(out, "[weapon_modifiers]");
    let modifiers = WeaponModifierDatabase::census_weapon_modifiers();
    for (weapon, shields) in &modifiers {
        for (shield, modifier) in shields {
            let lookup = WeaponModifierDatabase::get_modifier(
                IdString { id: *weapon },
                IdString { id: *shield },
            );
            let _ = writeln!(
                out,
                "{weapon:08x} {shield:08x} {} {}",
                f(*modifier),
                f(lookup)
            );
        }
    }
    let _ = writeln!(
        out,
        "missing {}",
        f(WeaponModifierDatabase::get_modifier(
            IdString { id: 1 },
            IdString { id: 2 }
        ))
    );

    let _ = writeln!(out, "[loadout_lists]");
    let loadouts = Loadout::census_loadouts();
    for (id, loadout) in &loadouts {
        let found = Loadout::get(*id);
        let list = EquipmentItemList::new_source(&loadout.equipment);
        let copy = EquipmentItemList::duplicate(&list);
        let vector = EquipmentItemVector::new_list(&copy);
        vector.append(&loadout.equipment);
        let first = list.equip.borrow().first().cloned();
        let mut matches = String::new();
        if let Some(first) = &first {
            let archetype_id = first.get_archetype_id();
            let mut item: Option<Rc<EquipmentItem>> = None;
            loop {
                item = list.next_of_archetype(archetype_id, item.as_ref());
                let Some(current) = &item else {
                    break;
                };
                let _ = write!(matches, "{},", current.get_id());
            }
            let matching = list
                .find_matching_cargo(archetype_id, 1, 0.5)
                .map(|item| item.get_id() as i32)
                .unwrap_or(-1);
            let by_hardpoint = list
                .find_equipment_item(&first.get_hardpoint())
                .map(|item| item.get_id() as i32)
                .unwrap_or(-1);
            let _ = write!(matches, " match {matching} hardpoint {by_hardpoint}");
            let added = EquipmentItem::duplicate(first);
            added.status.set(0.75);
            let combined = list.add_equipment_item(&added, true);
            let _ = write!(
                matches,
                " combined {} count {} status {}",
                b(combined),
                first.get_count(),
                f(first.get_status())
            );
            let removed = list.remove_equipment_item(first.get_id(), 1);
            let _ = write!(matches, " removed {}", removed.0);
        }
        let _ = writeln!(
            out,
            "{id:08x} lookup {} items {} space {} copy {} vector {} {}",
            b(found.is_some_and(|found| Rc::ptr_eq(&found, loadout))),
            list.equip.borrow().len(),
            f(copy.get_cargo_space_occupied()),
            copy.equip.borrow().len(),
            vector.equip.borrow().len(),
            matches
        );
        for item in loadout.equipment.equip.borrow().iter() {
            let _ = writeln!(
                out,
                "  item {} internal {} space {} equipped {} owner {} hardpoint {}",
                item.get_id(),
                b(item.is_internal()),
                f(item.get_cargo_space_occupied()),
                b(item.is_equipped()),
                item.get_owner(),
                item.get_hardpoint().value()
            );
        }
    }

    let _ = writeln!(out, "[equipment_item]");
    let item = EquipmentItem::new();
    let _ = writeln!(
        out,
        "new id {} count {} status {} internal {} hardpoint {}",
        item.get_id(),
        item.get_count(),
        f(item.get_status()),
        b(item.is_internal()),
        item.get_hardpoint().value()
    );
    item.set_hardpoint(&CacheString::new_text(Some("HpWeapon01")));
    let _ = writeln!(
        out,
        "set internal {} hardpoint {}",
        b(item.is_internal()),
        item.get_hardpoint().value()
    );
    item.make_internal();
    item.set_count(3);
    item.set_owner(7);
    let _ = writeln!(
        out,
        "internal {} hardpoint {} count {} owner {}",
        b(item.is_internal()),
        item.get_hardpoint().value(),
        item.get_count(),
        item.get_owner()
    );

    let _ = writeln!(out, "[physics_default]");
    let part = PhysicsArchetype::get_default_part();
    let minimum = part.extents_min.get();
    let maximum = part.extents_max.get();
    let _ = writeln!(
        out,
        "fixed {} surface {} min {} {} {} max {} {} {}",
        b(part.fixed.get()),
        b(part.surface.borrow().is_some()),
        f(minimum.x),
        f(minimum.y),
        f(minimum.z),
        f(maximum.x),
        f(maximum.y),
        f(maximum.z)
    );
    let copy = liberty_game::common::PhysicsArchetypePart::duplicate(&part);
    copy.clear();
    let _ = writeln!(
        out,
        "cleared fixed {} surface {} same {}",
        b(copy.fixed.get()),
        b(copy.surface.borrow().is_some()),
        b(Rc::ptr_eq(&PhysicsArchetype::get_default_part(), &part))
    );

    let _ = writeln!(out, "[detail_switch]");
    let table = DetailSwitchTable::new();
    let mut ini = IniReader::new();
    ini.open_text(b"[LOD]\nswitch = 1000, 4\nswitch = 500, 2.5\nswitch = 100, 1\nfovx = 54.432\n");
    ini.read_header();
    table.read_from_ini(&mut ini);
    let _ = writeln!(
        out,
        "fov {} entries {}",
        f(table.fov.get()),
        table.table.borrow().len()
    );
    for distance in [2000.0f32, 1000.0, 750.0, 500.0, 300.0, 100.0, 50.0] {
        let _ = writeln!(
            out,
            "distance {} switch {} adjust {}",
            f(distance),
            f(table.get_switch_distance(distance)),
            f(table.adjust_distance(distance, 35.0))
        );
    }
    let empty = DetailSwitchTable::new();
    let _ = writeln!(
        out,
        "empty fov {} switch {}",
        f(empty.fov.get()),
        f(empty.get_switch_distance(10.0))
    );

    let _ = writeln!(out, "[flash_lights]");
    let sets: Rc<OwnerVector<FlashLightSetInfo>> = OwnerVector::new();
    let light = sets.add();
    let color = light.color.get();
    let _ = writeln!(
        out,
        "count {} color {} {} {} scale {} gap {} blink {} pause {} kind {} points {}",
        sets.count(),
        f(color.x),
        f(color.y),
        f(color.z),
        f(light.scale.get()),
        f(light.gap.get()),
        f(light.blink.get()),
        f(light.end_pause.get()),
        light.kind.get(),
        light.points.len()
    );
    light.hardpoints.borrow_mut()[0] = Some("HpLight01".to_string());
    light.light_count.set(3);
    light.unfixup();
    let _ = writeln!(
        out,
        "unfixup {} same {}",
        light.light_count.get(),
        b(Rc::ptr_eq(&sets.get(0), &light))
    );
    sets.destroy();
    let _ = writeln!(
        out,
        "destroyed {} hardpoint {}",
        sets.count(),
        b(light.hardpoints.borrow()[0].is_some())
    );

    let _ = writeln!(out, "[loaded]");
    let kinds: [(&str, &Vec<Rc<dyn ArchetypeRoot>>); 6] = [
        ("simples", &simples),
        ("equipment", &equipment),
        ("ships", &ships),
        ("solars", &solars),
        ("asteroids", &asteroids),
        ("dynamic_asteroids", &dynamic_asteroids),
    ];
    for (name, archetypes) in kinds {
        let _ = writeln!(out, "kind {name}");
        for archetype in archetypes.iter() {
            if archetype.get_class_type() == ArchetypeClassType::Root
                && archetype
                    .archetype_root_base()
                    .archetype_file
                    .borrow()
                    .value()
                    .is_empty()
            {
                continue;
            }
            let _ = writeln!(out, "{:08x}", archetype.get_id().value);
            dump_loaded(out, archetype);
        }
    }
    dump_redefine(out);
}
