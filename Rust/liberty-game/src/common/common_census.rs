use crate::common::Archetype;
use crate::common::ArchetypeArmor;
use crate::common::ArchetypeAsteroid;
use crate::common::ArchetypeAttachedEquipment;
use crate::common::ArchetypeClassType;
use crate::common::ArchetypeCloakingDevice;
use crate::common::ArchetypeCollisionGroup;
use crate::common::ArchetypeCommodity;
use crate::common::ArchetypeCounterMeasure;
use crate::common::ArchetypeCounterMeasureDropper;
use crate::common::ArchetypeDamageObjectInfoList;
use crate::common::ArchetypeEngine;
use crate::common::ArchetypeEquipment;
use crate::common::ArchetypeEquippedObject;
use crate::common::ArchetypeFuseIgnitionList;
use crate::common::ArchetypeGun;
use crate::common::ArchetypeIArchetypeEnumerator;
use crate::common::ArchetypeId;
use crate::common::ArchetypeInternalFxEquip;
use crate::common::ArchetypeLauncher;
use crate::common::ArchetypeLight;
use crate::common::ArchetypeMine;
use crate::common::ArchetypeMunition;
use crate::common::ArchetypePower;
use crate::common::ArchetypeProjectile;
use crate::common::ArchetypeRepairDroid;
use crate::common::ArchetypeRepairKit;
use crate::common::ArchetypeRoot;
use crate::common::ArchetypeScanner;
use crate::common::ArchetypeShieldBattery;
use crate::common::ArchetypeShieldGenerator;
use crate::common::ArchetypeShip;
use crate::common::ArchetypeSolar;
use crate::common::ArchetypeThruster;
use crate::common::ArchetypeTractor;
use crate::common::BaseDataList;
use crate::common::BaseId;
use crate::common::CacheString;
use crate::common::CensusScope;
use crate::common::CensusWriter;
use crate::common::Costume;
use crate::common::CostumeDescriptions;
use crate::common::EquipmentItem;
use crate::common::FlashLightSetInfo;
use crate::common::GameConstants;
use crate::common::GoodId;
use crate::common::GoodInfo;
use crate::common::GoodList;
use crate::common::HardpointType;
use crate::common::Loadout;
use crate::common::NewCharacterOptions;
use crate::common::PetalCategory;
use crate::common::PetalDatabase;
use crate::common::Reputation;
use crate::common::ReputationGroupCallback;
use crate::common::ReputationGroupCallbackBase;
use crate::common::ReputationGroupId;
use crate::common::RoomData;
use crate::common::Universe;
use crate::common::UniverseStarSystemConnection;
use crate::common::UniverseStarSystemSystemObject;
use crate::common::UniverseZone;
use crate::common::WeaponModifierDatabase;
use crate::common::ai::BehaviorTypes;
use crate::common::archetype_as_attached_equipment;
use crate::common::archetype_as_equipment;
use crate::common::archetype_as_equipped_object;
use crate::common::archetype_as_launcher;
use crate::common::archetype_as_projectile;
use crate::server::StateGraphs;
use liberty_thorn::D3DLight;
use std::any::Any;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::collections::BTreeSet;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static COMMON_CENSUS_CLASS_NAMES: RefCell<Vec<Option<String>>> = RefCell::new(["root", "eqobj", "solar", "ship", "asteroid", "dynamic_asteroid", "equipment", "attached_equipment", "loot_crate", "cargo_pod", "commodity", "power", "engine", "shield", "shield_generator", "thruster", "launcher", "gun", "mine_dropper", "counter_measure_dropper", "scanner", "light", "tractor", "attached_fx_equip", "internal_fx_equip", "repair_droid", "repair_kit", "shield_battery", "cloaking_device", "trade_lane_equip", "projectile", "munition", "mine", "counter_measure", "armor"].iter().map(|name| Some(name.to_string())).collect());
    static COMMON_CENSUS_BODY_PART_KEYS: RefCell<Vec<Option<String>>> = RefCell::new(["body", "head", "left_hand", "right_hand"].iter().map(|name| Some(name.to_string())).collect());
}

pub struct CommonCensus;

fn cast<T: 'static>(archetype: &Rc<dyn ArchetypeRoot>) -> Rc<T> {
    (archetype.clone() as Rc<dyn Any>)
        .downcast::<T>()
        .unwrap_or_else(|_| panic!("Specified cast is not valid."))
}

fn equipped(archetype: &Rc<dyn ArchetypeRoot>) -> Rc<dyn ArchetypeEquippedObject> {
    archetype_as_equipped_object(archetype)
        .unwrap_or_else(|| panic!("Specified cast is not valid."))
}

impl CommonCensus {
    pub fn with_class_names<R>(f: impl FnOnce(&RefCell<Vec<Option<String>>>) -> R) -> R {
        COMMON_CENSUS_CLASS_NAMES.with(f)
    }
    pub fn with_body_part_keys<R>(f: impl FnOnce(&RefCell<Vec<Option<String>>>) -> R) -> R {
        COMMON_CENSUS_BODY_PART_KEYS.with(f)
    }
    pub fn write(census: &Rc<CensusWriter>) {
        CommonCensus::write_archetypes(census);
        CommonCensus::write_loadouts(census);
        CommonCensus::write_explosions(census);
        CommonCensus::write_goods(census);
        CommonCensus::write_universe(census);
        CommonCensus::write_bases(census);
        CommonCensus::write_reputation(census);
        CommonCensus::write_costumes(census);
        CommonCensus::write_new_characters(census);
        CommonCensus::write_petals(census);
        CommonCensus::write_state_graphs(census);
        CommonCensus::write_weapon_modifiers_and_constants(census);
    }
    pub fn d3d_light_words(light: D3DLight) -> Vec<u32> {
        let mut words = vec![light.r#type.0 as u32];
        for color in [light.diffuse, light.specular, light.ambient] {
            words.push(color.r.to_bits());
            words.push(color.g.to_bits());
            words.push(color.b.to_bits());
            words.push(color.a.to_bits());
        }
        for value in [
            light.position.x,
            light.position.y,
            light.position.z,
            light.direction.x,
            light.direction.y,
            light.direction.z,
            light.range,
            light.falloff,
            light.constant_attenuation,
            light.linear_attenuation,
            light.quadratic_attenuation,
            light.theta,
            light.phi,
        ] {
            words.push(value.to_bits());
        }
        words
    }
    pub fn class_name(r#type: ArchetypeClassType) -> Option<String> {
        let index = r#type as u32;
        COMMON_CENSUS_CLASS_NAMES.with(|names| {
            let names = names.borrow();
            if (index as usize) < names.len() {
                names[index as usize].clone()
            } else {
                Some("unknown".to_string())
            }
        })
    }
    pub fn archetype_id_of(archetype: Option<&Rc<dyn ArchetypeRoot>>) -> ArchetypeId {
        match archetype {
            Some(archetype) => archetype.get_id(),
            None => ArchetypeId::none(),
        }
    }
    pub fn write_equipment_item(census: &Rc<CensusWriter>, item: &Rc<EquipmentItem>) {
        census.integer(Some("id"), item.id.get() as i64);
        census.hex(Some("arch"), item.archetype_id.get().value);
        census.text(Some("hardpoint"), Some(&item.hardpoint.borrow().value()));
        census.flag(Some("equipped"), item.equipped.get());
        census.real(Some("status"), item.status.get());
        census.integer(Some("count"), item.count.get() as i64);
        census.flag(Some("temporary"), item.temporary.get());
        census.integer(Some("owner"), item.owner.get() as i64);
        census.flag(Some("selected"), item.selected.get());
    }
    pub fn write_equipment_list(census: &Rc<CensusWriter>, key: &str, items: &[Rc<EquipmentItem>]) {
        let _scope = CensusScope::new(census.clone(), key);
        census.integer(Some("count"), items.len() as i64);
        for (index, item) in items.iter().enumerate() {
            let _element = CensusScope::new(census.clone(), &format!("[{}]", index));
            CommonCensus::write_equipment_item(census, item);
        }
    }
    pub fn write_fuse_ignitions(
        census: &Rc<CensusWriter>,
        key: &str,
        fuses: &Rc<ArchetypeFuseIgnitionList>,
    ) {
        let _scope = CensusScope::new(census.clone(), key);
        let list = fuses.base.borrow().clone();
        census.integer(Some("count"), list.len() as i64);
        for (index, fuse) in list.iter().enumerate() {
            let _element = CensusScope::new(census.clone(), &format!("[{}]", index));
            census.hex(Some("fuse"), fuse.fuse.get().get_id());
            census.real(Some("fuse_t"), fuse.start_time.get());
            census.real(Some("hit_pts"), fuse.hit_points.get());
        }
    }
    pub fn write_damage_objects(
        census: &Rc<CensusWriter>,
        key: &str,
        objects: &Rc<ArchetypeDamageObjectInfoList>,
    ) {
        let _scope = CensusScope::new(census.clone(), key);
        let list = objects.base.borrow().clone();
        census.integer(Some("count"), list.len() as i64);
        for (index, object) in list.iter().enumerate() {
            let _element = CensusScope::new(census.clone(), &format!("[{}]", index));
            census.text(Some("hp"), Some(&object.hardpoint.borrow().value()));
            census.hex(Some("obj"), object.archetype_nickname.get().get_id());
        }
    }
    pub fn write_hardpoint_types(census: &Rc<CensusWriter>, key: &str, types: &[HardpointType]) {
        let _scope = CensusScope::new(census.clone(), key);
        census.integer(Some("count"), types.len() as i64);
        for (index, r#type) in types.iter().enumerate() {
            census.integer(Some(&format!("[{}]", index)), *r#type as i64);
        }
    }
    pub fn write_strings(census: &Rc<CensusWriter>, key: &str, strings: &[CacheString]) {
        let _scope = CensusScope::new(census.clone(), key);
        census.integer(Some("count"), strings.len() as i64);
        for (index, text) in strings.iter().enumerate() {
            census.text(Some(&format!("[{}]", index)), Some(&text.value()));
        }
    }
    pub fn write_string_list(census: &Rc<CensusWriter>, key: &str, strings: &[String]) {
        let _scope = CensusScope::new(census.clone(), key);
        census.integer(Some("count"), strings.len() as i64);
        for (index, text) in strings.iter().enumerate() {
            census.text(Some(&format!("[{}]", index)), Some(text));
        }
    }
    pub fn write_ids(census: &Rc<CensusWriter>, key: &str, ids: &[u32]) {
        let _scope = CensusScope::new(census.clone(), key);
        census.integer(Some("count"), ids.len() as i64);
        for (index, id) in ids.iter().enumerate() {
            census.hex(Some(&format!("[{}]", index)), *id);
        }
    }
    pub fn write_collision_group(census: &Rc<CensusWriter>, group: &Rc<ArchetypeCollisionGroup>) {
        census.integer(Some("id"), group.id.get() as i64);
        census.text(Some("obj"), Some(&group.part.borrow().value()));
        census.hex(Some("type"), group.r#type.get() as u32);
        census.integer(Some("hit_pts"), group.hit_points.get() as i64);
        census.flag(Some("separable"), group.separable.get());
        census.flag(Some("destroy_parent"), group.destroy_parent.get());
        census.flag(Some("root_health_proxy"), group.root_health_proxy.get());
        census.real(Some("parent_impulse"), group.parent_impulse.get());
        census.real(Some("child_impulse"), group.child_impulse.get());
        census.real(Some("mass"), group.mass.get());
        census.flag(
            Some("has_rotation_inertia"),
            group.has_rotation_inertia.get(),
        );
        if group.has_rotation_inertia.get() {
            census.vector(Some("rotation_inertia"), group.rotation_inertia.get());
        }
        census.hex(
            Some("separation_explosion"),
            group.separation_explosion.get().get_id(),
        );
        census.hex(Some("debris_type"), group.debris_type.get().get_id());
        census.real(
            Some("explosion_resistance"),
            group.explosion_resistance.get(),
        );
        CommonCensus::write_damage_objects(census, "dmg_obj", &group.parent_damage_objects);
        CommonCensus::write_damage_objects(census, "group_dmg_obj", &group.group_damage_objects);
        CommonCensus::write_fuse_ignitions(census, "fuse", &group.fuses);
        census.hex(
            Some("linked_equip_type"),
            group.linked_equipment_type.get().0,
        );
        census.real(
            Some("linked_equip_damage"),
            group.linked_equipment_damage.get(),
        );
    }
    pub fn write_root(census: &Rc<CensusWriter>, archetype: &Rc<dyn ArchetypeRoot>) {
        let base = archetype.archetype_root_base();
        census.text(
            Some("class"),
            CommonCensus::class_name(archetype.get_class_type()).as_deref(),
        );
        census.text(
            Some("archetype"),
            Some(&base.archetype_file.borrow().value()),
        );
        census.hex(Some("type"), base.r#type.get().0);
        census.integer_value(Some("ids_name"), base.ids_name.get());
        census.integer_value(Some("ids_info"), base.ids_info.get());
        census.real(Some("hit_pts"), base.hit_points.get());
        census.real(Some("mass"), base.mass.get());
        census.hex(
            Some("explosion_arch"),
            base.explosion_archetype.get().get_id(),
        );
        census.real(
            Some("explosion_resistance"),
            base.explosion_resistance.get(),
        );
        census.flag(
            Some("has_rotation_inertia"),
            base.has_rotation_inertia.get(),
        );
        if base.has_rotation_inertia.get() {
            census.vector(Some("rotation_inertia"), base.rotation_inertia.get());
        }
        census.flag(Some("phantom_physics"), base.phantom_physics.get());
    }
    pub fn write_equipped_object(
        census: &Rc<CensusWriter>,
        archetype: &Rc<dyn ArchetypeEquippedObject>,
    ) {
        {
            let _scope = CensusScope::new(census.clone(), "collision_group");
            let mut index = 0;
            let mut group: Option<Rc<ArchetypeCollisionGroup>> = None;
            while archetype.traverse_groups(&mut group) {
                let _element = CensusScope::new(census.clone(), &format!("[{}]", index));
                index += 1;
                CommonCensus::write_collision_group(
                    census,
                    group.as_ref().expect("The traversal returned a group."),
                );
            }
            census.integer(Some("count"), index);
        }
        let base = archetype.archetype_equipped_object_base();
        let mut maker = base.shield_id_maker.get();
        census.integer(Some("next_shield_id"), maker.create_shield_id() as i64);
        {
            let _scope = CensusScope::new(census.clone(), "shield_link");
            let links = base.shield_links.borrow().clone();
            census.integer(Some("count"), links.len() as i64);
            for (link_index, link) in links.iter().enumerate() {
                let _element =
                    CensusScope::new(census.clone(), &format!("[{}]", link_index as u32));
                census.hex(Some("arch"), link.shield_archetype.get().get_id());
                census.integer(Some("id"), link.shield_id.get() as i64);
                census.text(Some("hardpoint"), Some(&link.hardpoint.borrow().value()));
                CommonCensus::write_strings(census, "linked", &link.linked_hardpoints.borrow());
            }
        }
        CommonCensus::write_fuse_ignitions(census, "fuse", &base.fuse_ignitions);
        census.flag(Some("nomad"), base.nomad.get());
        census.flag(Some("docking_camera"), base.docking_camera.get());
        {
            let _scope = CensusScope::new(census.clone(), "docking_sphere");
            let docks = base.dock_info.borrow().clone();
            census.integer(Some("count"), docks.len() as i64);
            for (dock_index, dock) in docks.iter().enumerate() {
                let _element =
                    CensusScope::new(census.clone(), &format!("[{}]", dock_index as u32));
                census.integer(Some("type"), dock.r#type.get() as i64);
                census.text(Some("hardpoint"), Some(&dock.hardpoint.borrow().value()));
                census.real(Some("radius"), dock.radius.get());
                census.text(Some("animation"), Some(&dock.animation.borrow().value()));
            }
        }
    }
    pub fn write_ship(census: &Rc<CensusWriter>, ship: &Rc<ArchetypeShip>) {
        census.text(
            Some("msg_id_prefix"),
            Some(&ship.comm_referrable_state.message_id_prefix.borrow()),
        );
        census.text(
            Some("bay_door_anim"),
            Some(&ship.bay_door_animation.borrow().value()),
        );
        census.text(
            Some("hp_bay_surface"),
            Some(&ship.bay_surface_hardpoint.borrow().value()),
        );
        census.text(
            Some("hp_bay_external"),
            Some(&ship.bay_external_hardpoint.borrow().value()),
        );
        census.text(
            Some("hp_tractor_source"),
            Some(&ship.tractor_source_hardpoint.borrow().value()),
        );
        census.integer_value(Some("ids_info1"), ship.ids_info1.get());
        census.integer_value(Some("ids_info2"), ship.ids_info2.get());
        census.integer_value(Some("ids_info3"), ship.ids_info3.get());
        census.integer(Some("ship_class"), ship.ship_class.get() as i64);
        census.integer(
            Some("num_exhaust_nozzles"),
            ship.exhaust_nozzle_count.get() as i64,
        );
        census.real(Some("hold_size"), ship.hold_size.get());
        census.real(Some("linear_drag"), ship.linear_drag.get());
        census.vector(Some("angular_drag"), ship.angular_drag.get());
        census.vector(Some("steering_torque"), ship.steering_torque.get());
        census.real(Some("nudge_force"), ship.nudge_force.get());
        census.real(Some("strafe_force"), ship.strafe_force.get());
        census.real(Some("strafe_power_usage"), ship.strafe_power_usage.get());
        census.real(Some("max_bank_angle"), ship.max_bank_angle.get());
        {
            let _scope = CensusScope::new(census.clone(), "hp_type");
            let types = ship.hardpoint_types.borrow().clone();
            census.integer(Some("count"), types.len() as i64);
            for (type_index, entry) in types.iter().enumerate() {
                let _element =
                    CensusScope::new(census.clone(), &format!("[{}]", type_index as u32));
                census.integer(Some("type"), entry.r#type.get() as i64);
                CommonCensus::write_strings(census, "hardpoints", &entry.hardpoints.borrow());
            }
        }
        census.integer(Some("nanobot_limit"), ship.nanobot_limit.get() as i64);
        census.integer(
            Some("shield_battery_limit"),
            ship.shield_battery_limit.get() as i64,
        );
    }
    pub fn write_solar(census: &Rc<CensusWriter>, solar: &Rc<ArchetypeSolar>) {
        census.flag(Some("destructible"), solar.destructible.get());
        census.real(Some("solar_radius"), solar.solar_radius.get());
        census.integer(Some("toughness"), solar.toughness.get() as i64);
        census.text(
            Some("open_anim"),
            Some(&solar.open_animation.borrow().value()),
        );
        census.text(
            Some("jump_out_hp"),
            Some(&solar.jump_out_hardpoint.borrow().value()),
        );
        census.hex(Some("loadout"), solar.loadout_id.get().get_id());
    }
    pub fn write_attached(
        census: &Rc<CensusWriter>,
        equipment: &Rc<dyn ArchetypeAttachedEquipment>,
    ) {
        let base = equipment.archetype_attached_equipment_base();
        census.hex(
            Some("separation_explosion"),
            base.separation_explosion.get().get_id(),
        );
        census.hex(Some("debris_type"), base.debris_type.get().get_id());
        census.real(Some("child_impulse"), base.child_impulse.get());
        census.real(Some("parent_impulse"), base.parent_impulse.get());
        census.text(
            Some("hp_child"),
            Some(&base.child_hardpoint.borrow().value()),
        );
        census.integer(Some("toughness"), base.toughness.get() as i64);
    }
    pub fn write_launcher(census: &Rc<CensusWriter>, launcher: &Rc<dyn ArchetypeLauncher>) {
        let base = launcher.archetype_launcher_base();
        census.real(Some("power_usage"), base.power_usage.get());
        census.real(Some("refire_delay"), base.refire_delay.get());
        census.real(Some("muzzle_velocity"), base.muzzle_velocity.get());
        census.hex(
            Some("projectile_archetype"),
            base.projectile_archetype.get().get_id(),
        );
        census.text(
            Some("use_animation"),
            Some(&base.use_animation.borrow().value()),
        );
    }
    pub fn write_projectile(census: &Rc<CensusWriter>, projectile: &Rc<dyn ArchetypeProjectile>) {
        let base = projectile.archetype_projectile_base();
        census.real(Some("lifetime"), base.life_time.get());
        census.real(Some("owner_safe_time"), base.owner_safe_time.get());
        census.flag(Some("requires_ammo"), base.requires_ammo.get());
        census.flag(Some("force_gun_ori"), base.force_gun_orientation.get());
        let loot = base
            .loot_appearance
            .borrow()
            .clone()
            .map(|loot| loot.archetype_root_rc());
        census.hex(
            Some("loot_appearance"),
            CommonCensus::archetype_id_of(loot.as_ref()).value,
        );
    }
    pub fn write_equipment(
        census: &Rc<CensusWriter>,
        equipment: &Rc<dyn ArchetypeEquipment>,
        motors: &mut BTreeSet<ArchetypeId>,
    ) {
        let base = equipment.archetype_equipment_base();
        census.real(Some("volume"), base.volume.get());
        census.integer(
            Some("units_per_container"),
            base.units_per_container.get() as i64,
        );
        census.hex(
            Some("tractored_explosion"),
            base.tractored_explosion.get().get_id(),
        );
        census.flag(Some("lootable"), base.lootable.get());
        census.integer(Some("hp_type"), equipment.get_hardpoint_type() as i64);
        let root = equipment.archetype_root_rc();
        let attached = || {
            archetype_as_attached_equipment(&root)
                .unwrap_or_else(|| panic!("Specified cast is not valid."))
        };
        let launcher = || {
            archetype_as_launcher(&root).unwrap_or_else(|| panic!("Specified cast is not valid."))
        };
        let projectile = || {
            archetype_as_projectile(&root).unwrap_or_else(|| panic!("Specified cast is not valid."))
        };
        let loot_id = |loot: Option<Rc<dyn ArchetypeEquipment>>| {
            CommonCensus::archetype_id_of(loot.map(|loot| loot.archetype_root_rc()).as_ref()).value
        };
        match equipment.get_class_type() {
            ArchetypeClassType::Commodity => {
                let commodity = cast::<ArchetypeCommodity>(&root);
                census.real(Some("decay_per_second"), commodity.decay_per_second.get());
                census.hex(
                    Some("loot_appearance"),
                    loot_id(commodity.loot_appearance.borrow().clone()),
                );
                let pod = commodity
                    .pod_appearance
                    .borrow()
                    .clone()
                    .map(|pod| pod as Rc<dyn ArchetypeRoot>);
                census.hex(
                    Some("pod_appearance"),
                    CommonCensus::archetype_id_of(pod.as_ref()).value,
                );
            }
            ArchetypeClassType::Power => {
                let power = cast::<ArchetypePower>(&root);
                census.real(Some("capacity"), power.capacity.get());
                census.real(Some("charge_rate"), power.charge_rate.get());
                census.real(Some("thrust_capacity"), power.thrust_capacity.get());
                census.real(Some("thrust_charge_rate"), power.thrust_charge_rate.get());
            }
            ArchetypeClassType::Scanner => {
                let scanner = cast::<ArchetypeScanner>(&root);
                census.real(Some("power_usage"), scanner.power_usage.get());
                census.real(Some("range"), scanner.range.get());
                census.real(Some("cargo_scan_range"), scanner.cargo_scan_range.get());
            }
            ArchetypeClassType::Light => {
                let light = cast::<ArchetypeLight>(&root);
                census.flag(Some("always_on"), light.always_on.get());
                census.flag(Some("docking_light"), light.docking_light.get());
            }
            ArchetypeClassType::Tractor => {
                let tractor = cast::<ArchetypeTractor>(&root);
                census.real(Some("max_length"), tractor.max_length.get());
                census.real(Some("reach_speed"), tractor.reach_speed.get());
            }
            ArchetypeClassType::RepairDroid => {
                census.real(
                    Some("repair_rate"),
                    cast::<ArchetypeRepairDroid>(&root).repair_rate.get(),
                );
            }
            ArchetypeClassType::RepairKit => {
                census.hex(
                    Some("loot_appearance"),
                    loot_id(
                        cast::<ArchetypeRepairKit>(&root)
                            .loot_appearance
                            .borrow()
                            .clone(),
                    ),
                );
            }
            ArchetypeClassType::ShieldBattery => {
                census.hex(
                    Some("loot_appearance"),
                    loot_id(
                        cast::<ArchetypeShieldBattery>(&root)
                            .loot_appearance
                            .borrow()
                            .clone(),
                    ),
                );
            }
            ArchetypeClassType::InternalFxEquip => {
                census.text(
                    Some("use_animation"),
                    Some(
                        &cast::<ArchetypeInternalFxEquip>(&root)
                            .use_animation
                            .borrow()
                            .value(),
                    ),
                );
            }
            ArchetypeClassType::Engine => {
                let engine = cast::<ArchetypeEngine>(&root);
                census.real(Some("max_force"), engine.max_force.get());
                census.real(Some("linear_drag"), engine.linear_drag.get());
                census.real(Some("power_usage"), engine.power_usage.get());
                census.real(Some("cruise_power_usage"), engine.cruise_power_usage.get());
                census.real(Some("cruise_charge_time"), engine.cruise_charge_time.get());
                census.flag(Some("indestructible"), engine.indestructible.get());
                census.real(Some("reverse_fraction"), engine.reverse_fraction.get());
            }
            ArchetypeClassType::Armor => {
                census.real(
                    Some("hit_pts_scale"),
                    cast::<ArchetypeArmor>(&root).hit_points_scale.get(),
                );
            }
            ArchetypeClassType::AttachedEquipment
            | ArchetypeClassType::CargoPod
            | ArchetypeClassType::Shield => {
                CommonCensus::write_attached(census, &attached());
            }
            ArchetypeClassType::CloakingDevice => {
                let cloak = cast::<ArchetypeCloakingDevice>(&root);
                CommonCensus::write_attached(census, &attached());
                census.real(Some("cloakin_time"), cloak.cloakin_time.get());
                census.real(Some("cloakout_time"), cloak.cloakout_time.get());
                census.hex(Some("cloakin_fx"), cloak.cloakin_fx.get().get_id());
                census.hex(Some("cloakout_fx"), cloak.cloakout_fx.get().get_id());
            }
            ArchetypeClassType::ShieldGenerator => {
                let shield = cast::<ArchetypeShieldGenerator>(&root);
                CommonCensus::write_attached(census, &attached());
                census.hex(Some("shield_type"), shield.shield_type.get().get_id());
                census.real(Some("regeneration_rate"), shield.regeneration_rate.get());
                census.real(Some("max_capacity"), shield.max_capacity.get());
                census.real(
                    Some("constant_power_draw"),
                    shield.constant_power_draw.get(),
                );
                census.real(Some("rebuild_power_draw"), shield.rebuild_power_draw.get());
                census.real(Some("offline_threshold"), shield.offline_threshold.get());
                census.real(
                    Some("offline_rebuild_time"),
                    shield.offline_rebuild_time.get(),
                );
                CommonCensus::write_hardpoint_types(
                    census,
                    "hp_shield_type",
                    &shield.shield_hardpoint_types.borrow(),
                );
            }
            ArchetypeClassType::Thruster => {
                let thruster = cast::<ArchetypeThruster>(&root);
                CommonCensus::write_attached(census, &attached());
                census.real(Some("power_usage"), thruster.power_usage.get());
                census.real(Some("max_force"), thruster.max_force.get());
            }
            ArchetypeClassType::Launcher | ArchetypeClassType::MineDropper => {
                CommonCensus::write_attached(census, &attached());
                CommonCensus::write_launcher(census, &launcher());
            }
            ArchetypeClassType::Gun => {
                let gun = cast::<ArchetypeGun>(&root);
                CommonCensus::write_attached(census, &attached());
                CommonCensus::write_launcher(census, &launcher());
                census.real(Some("dispersion_angle"), gun.dispersion_angle.get());
                census.real(Some("turn_rate"), gun.turn_rate.get());
                for limit_index in 0..4 {
                    let key = format!("turret_limits[{}]", limit_index);
                    census.real(Some(&key), gun.turret_limits.borrow()[limit_index]);
                }
                census.flag(Some("auto_turret"), gun.auto_turret.get());
                CommonCensus::write_hardpoint_types(
                    census,
                    "hp_gun_type",
                    &gun.gun_hardpoint_types.borrow(),
                );
            }
            ArchetypeClassType::CounterMeasureDropper => {
                let dropper = cast::<ArchetypeCounterMeasureDropper>(&root);
                CommonCensus::write_attached(census, &attached());
                CommonCensus::write_launcher(census, &launcher());
                census.real(Some("ai_range_sq"), dropper.ai_range_squared.get());
            }
            ArchetypeClassType::Projectile => {
                CommonCensus::write_projectile(census, &projectile());
            }
            ArchetypeClassType::Munition => {
                let munition = cast::<ArchetypeMunition>(&root);
                CommonCensus::write_projectile(census, &projectile());
                census.real(Some("hull_damage"), munition.hull_damage.get());
                census.real(Some("energy_damage"), munition.energy_damage.get());
                census.hex(Some("weapon_type"), munition.weapon_type.get().get_id());
                census.hex(Some("motor"), munition.motor_id.get().get_id());
                census.integer(Some("seeker"), munition.seeker.get() as i32 as i64);
                census.real(Some("time_to_lock"), munition.time_to_lock.get());
                census.real(Some("seeker_range"), munition.seeker_range.get());
                census.real(Some("seeker_fov_deg"), munition.seeker_fov_cosine.get());
                census.real(
                    Some("max_angular_velocity"),
                    munition.max_angular_velocity.get(),
                );
                census.real(
                    Some("detonation_dist"),
                    munition.detonation_distance_squared.get(),
                );
                census.integer(
                    Some("munition_hp_type"),
                    munition.hardpoint_type.get() as i64,
                );
                census.flag(Some("cruise_disruptor"), munition.cruise_disruptor.get());
                if munition.motor_id.get().get_id() != 0 {
                    motors.insert(ArchetypeId::new(munition.motor_id.get().get_id()));
                }
            }
            ArchetypeClassType::Mine => {
                let mine = cast::<ArchetypeMine>(&root);
                CommonCensus::write_projectile(census, &projectile());
                census.real(Some("linear_drag"), mine.linear_drag.get());
                census.real(Some("detonation_dist"), mine.detonation_distance.get());
                census.real(Some("seek_dist"), mine.seek_distance.get());
                census.real(Some("acceleration"), mine.acceleration.get());
                census.real(Some("top_speed"), mine.top_speed.get());
            }
            ArchetypeClassType::CounterMeasure => {
                let measure = cast::<ArchetypeCounterMeasure>(&root);
                CommonCensus::write_projectile(census, &projectile());
                census.real(Some("linear_drag"), measure.linear_drag.get());
                census.real(Some("range"), measure.range.get());
                census.integer(
                    Some("diversion_pctg"),
                    measure.diversion_percentage.get() as i64,
                );
            }
            _ => {}
        }
    }
    pub fn for_each_archetype(
        enumerate: &mut dyn FnMut(&Rc<dyn ArchetypeIArchetypeEnumerator>),
        function: &mut dyn FnMut(&Rc<dyn ArchetypeRoot>),
    ) {
        let collected: Rc<RefCell<Vec<Rc<dyn ArchetypeRoot>>>> = Rc::new(RefCell::new(Vec::new()));
        let sink = collected.clone();
        let enumerator: Rc<dyn ArchetypeIArchetypeEnumerator> =
            CommonCensusForEachArchetypeEnumerator::new(Rc::new(
                move |archetype: &Rc<dyn ArchetypeRoot>| sink.borrow_mut().push(archetype.clone()),
            ));
        enumerate(&enumerator);
        let archetypes = collected.borrow().clone();
        for archetype in &archetypes {
            function(archetype);
        }
    }
    pub fn write_archetypes(census: &Rc<CensusWriter>) {
        census.section(Some("common.archetype"));
        let mut motors: BTreeSet<ArchetypeId> = BTreeSet::new();
        let kinds = [
            CommonCensusArchetypeKind {
                name: Some("simple".to_string()),
                enumerate: Rc::new(Archetype::enumerate_simples),
            },
            CommonCensusArchetypeKind {
                name: Some("equipment".to_string()),
                enumerate: Rc::new(Archetype::enumerate_equipment),
            },
            CommonCensusArchetypeKind {
                name: Some("ship".to_string()),
                enumerate: Rc::new(Archetype::enumerate_ships),
            },
            CommonCensusArchetypeKind {
                name: Some("solar".to_string()),
                enumerate: Rc::new(Archetype::enumerate_solars),
            },
            CommonCensusArchetypeKind {
                name: Some("asteroid".to_string()),
                enumerate: Rc::new(Archetype::enumerate_asteroids),
            },
            CommonCensusArchetypeKind {
                name: Some("dynamic_asteroid".to_string()),
                enumerate: Rc::new(Archetype::enumerate_dynamic_asteroids),
            },
        ];
        for kind in &kinds {
            let name = kind.name.clone().unwrap_or_default();
            let mut count = 0;
            CommonCensus::for_each_archetype(
                &mut |enumerator| (kind.enumerate)(enumerator),
                &mut |archetype| {
                    count += 1;
                    let _scope = CensusScope::new(
                        census.clone(),
                        &format!("archetype.{} 0x{:08x}", name, archetype.get_id().value),
                    );
                    CommonCensus::write_root(census, archetype);
                    match archetype.get_class_type() {
                        ArchetypeClassType::EquippedObject => {
                            CommonCensus::write_equipped_object(census, &equipped(archetype));
                        }
                        ArchetypeClassType::Ship => {
                            CommonCensus::write_equipped_object(census, &equipped(archetype));
                            CommonCensus::write_ship(census, &cast::<ArchetypeShip>(archetype));
                        }
                        ArchetypeClassType::Solar => {
                            CommonCensus::write_equipped_object(census, &equipped(archetype));
                            CommonCensus::write_solar(census, &cast::<ArchetypeSolar>(archetype));
                        }
                        ArchetypeClassType::Asteroid => {
                            let asteroid = cast::<ArchetypeAsteroid>(archetype);
                            census.real(Some("detect_radius"), asteroid.detect_radius.get());
                            census.real(Some("explosion_offset"), asteroid.explosion_offset.get());
                            census.real(Some("recharge_time"), asteroid.recharge_time.get());
                        }
                        ArchetypeClassType::Root | ArchetypeClassType::DynamicAsteroid => {}
                        _ => {
                            let equipment = archetype_as_equipment(archetype)
                                .unwrap_or_else(|| panic!("Specified cast is not valid."));
                            CommonCensus::write_equipment(census, &equipment, &mut motors);
                        }
                    }
                },
            );
            let _count_scope = CensusScope::new(census.clone(), &format!("archetype.{}", name));
            census.integer(Some("count"), count);
        }
        for id in &motors {
            let _scope = CensusScope::new(
                census.clone(),
                &format!("archetype.motor 0x{:08x}", id.value),
            );
            let motor = Archetype::get_motor(*id);
            census.flag(Some("found"), motor.is_some());
            if let Some(motor) = motor {
                census.real(Some("delay"), motor.delay.get());
                census.real(Some("accel"), motor.acceleration.get());
                census.real(Some("lifetime"), motor.lifetime.get());
            }
        }
        let _small_id_scope = CensusScope::new(census.clone(), "archetype.small_id");
        let mut small_id: u32 = 1;
        while small_id < 0x10000 {
            let id = Archetype::small_id_to_large_id(small_id as u16);
            if id == ArchetypeId::none() {
                break;
            }
            census.hex(Some(&format!("[{}]", small_id)), id.value);
            small_id += 1;
        }
        census.integer(Some("count"), (small_id - 1) as i64);
    }
    pub fn write_loadouts(census: &Rc<CensusWriter>) {
        census.section(Some("common.loadout"));
        let loadouts = Loadout::census_loadouts();
        for (id, loadout) in &loadouts {
            let _scope = CensusScope::new(census.clone(), &format!("loadout 0x{:08x}", id));
            census.hex(Some("nickname"), loadout.nickname.get().get_id());
            CommonCensus::write_equipment_list(census, "equip", &loadout.equipment.equip.borrow());
            let maker = loadout.maker.clone();
            census.integer(Some("next_equip_id"), maker.create_equipment_id() as i64);
        }
        let _count_scope = CensusScope::new(census.clone(), "loadout");
        census.integer(Some("count"), loadouts.len() as i64);
    }
    pub fn write_explosions(census: &Rc<CensusWriter>) {
        census.section(Some("common.explosion"));
        let explosions = Archetype::census_explosions();
        for (id, explosion) in &explosions {
            let _scope = CensusScope::new(census.clone(), &format!("explosion 0x{:08x}", id));
            census.hex(Some("nickname"), explosion.id.get().get_id());
            census.real(Some("radius"), explosion.radius.get());
            census.real(Some("impulse"), explosion.impulse.get());
            census.real(Some("hull_damage"), explosion.hull_damage.get());
            census.real(Some("energy_damage"), explosion.energy_damage.get());
            census.integer(Some("process"), explosion.process.get() as i32 as i64);
            census.real(Some("lifetime_min"), explosion.lifetime_min.get());
            census.real(Some("lifetime_max"), explosion.lifetime_max.get());
            {
                let _list = CensusScope::new(census.clone(), "effect");
                let effects = explosion.effects.borrow().clone();
                census.integer(Some("count"), effects.len() as i64);
                for (index, effect) in effects.iter().enumerate() {
                    let _element = CensusScope::new(census.clone(), &format!("[{}]", index));
                    census.hex(Some("effect"), effect.effect_id.get_id());
                    census.real(Some("time"), effect.time);
                }
            }
            census.integer(
                Some("num_child_pieces"),
                explosion.child_piece_count.get() as i64,
            );
            census.real(Some("debris_impulse"), explosion.debris_impulse.get());
            census.real(
                Some("innards_debris_start_time"),
                explosion.innards_debris_start_time.get(),
            );
            census.real(
                Some("innards_debris_num"),
                explosion.innards_debris_count.get(),
            );
            census.real(
                Some("innards_debris_radius"),
                explosion.innards_debris_radius.get(),
            );
            let objects: Vec<u32> = explosion
                .innards_debris_objects
                .borrow()
                .iter()
                .map(|object| object.get_id())
                .collect();
            CommonCensus::write_ids(census, "innards_debris_object", &objects);
            {
                let _list = CensusScope::new(census.clone(), "debris");
                let debris = explosion.debris_types.borrow().clone();
                census.integer(Some("count"), debris.len() as i64);
                for (debris_index, entry) in debris.iter().enumerate() {
                    let _element =
                        CensusScope::new(census.clone(), &format!("[{}]", debris_index as u32));
                    census.hex(Some("type"), entry.r#type.get_id());
                    census.real(Some("count"), entry.count.get());
                }
            }
        }
        let _count_scope = CensusScope::new(census.clone(), "explosion");
        census.integer(Some("count"), explosions.len() as i64);
    }
    pub fn write_good_map<TKey: 'static>(
        census: &Rc<CensusWriter>,
        key: &str,
        goods: &BTreeMap<TKey, Rc<GoodInfo>>,
    ) {
        let _scope = CensusScope::new(census.clone(), key);
        census.integer(Some("count"), goods.len() as i64);
        for (id, good) in goods {
            let any: &dyn Any = id;
            let value = if let Some(id) = any.downcast_ref::<GoodId>() {
                id.value
            } else if let Some(id) = any.downcast_ref::<ArchetypeId>() {
                id.value
            } else {
                panic!("The census writes good maps keyed on GoodId or ArchetypeId.")
            };
            let name = format!("0x{:08x}", value);
            census.hex(Some(&name), good.good_id.get().value);
        }
    }
    pub fn write_goods(census: &Rc<CensusWriter>) {
        census.section(Some("common.good"));
        let goods = GoodList::get();
        let mut index = 0;
        let list = goods.goods.borrow().clone();
        for good in &list {
            let _scope = CensusScope::new(census.clone(), &format!("good[{}]", index));
            index += 1;
            census.hex(Some("id"), good.good_id.get().value);
            census.text(
                Some("msg_id_prefix"),
                Some(&good.comm_referrable_state.message_id_prefix.borrow()),
            );
            census.integer(Some("category"), good.r#type.get() as i64);
            census.hex(Some("arch"), good.archetype_id.get().value);
            census.hex(Some("ship_good"), good.ship_archetype_id.get().value);
            census.real(Some("price"), good.price.get());
            census.real(Some("good_buy_price"), good.good_buy_price.get());
            census.real(Some("bad_buy_price"), good.bad_buy_price.get());
            census.real(Some("good_sell_price"), good.good_sell_price.get());
            census.real(Some("bad_sell_price"), good.bad_sell_price.get());
            census.flag(Some("combinable"), good.multi_count.get());
            census.text(
                Some("shop_archetype"),
                Some(&good.shop_archetype.borrow().value()),
            );
            census.text(Some("item_icon"), Some(&good.item_icon.borrow().value()));
            census.text(
                Some("material_library"),
                Some(&good.material_library.borrow().value()),
            );
            census.text(
                Some("hp_child"),
                Some(&good.child_hardpoint.borrow().value()),
            );
            census.text(
                Some("attachment_archetype"),
                Some(&good.attachment_archetype.borrow().value()),
            );
            census.integer_value(Some("ids_name"), good.ids_name.get());
            census.integer_value(Some("ids_info"), good.ids_info.get());
            census.hex(Some("hull"), good.hull_good_id.get().value);
            CommonCensus::write_equipment_list(census, "loadout", &good.loadout.equip.borrow());
            CommonCensus::write_equipment_list(census, "addon_mid", &good.addons_mid.borrow());
            CommonCensus::write_equipment_list(census, "addon_high", &good.addons_high.borrow());
            census.hex(Some("free_ammo_arch"), good.free_ammo_archetype.get().value);
            census.integer(Some("free_ammo_count"), good.free_ammo_count.get() as i64);
        }
        {
            let _scope = CensusScope::new(census.clone(), "good");
            census.integer(Some("count"), index);
        }
        CommonCensus::write_good_map(census, "good_by_id", &goods.by_id.borrow());
        CommonCensus::write_good_map(census, "good_by_archetype", &goods.by_archetype.borrow());
    }
    pub fn write_room(census: &Rc<CensusWriter>, room: &Rc<RoomData>) {
        room.load();
        census.hex(Some("base"), room.base_id.get().value);
        census.hex(Some("room"), room.room_id.get().value);
        census.text(Some("nickname"), room.nickname.borrow().as_deref());
        census.text(Some("file"), room.ini_file.borrow().as_deref());
        census.flag(Some("loaded"), room.loaded.get());
        {
            let _scope = CensusScope::new(census.clone(), "script");
            census.integer(Some("count"), room.animation_script_count.get() as i64);
            for script_index in 0..room.animation_script_count.get() {
                let _element = CensusScope::new(census.clone(), &format!("[{}]", script_index));
                census.text(
                    Some("name"),
                    room.animation_scripts.borrow()[script_index as usize].as_deref(),
                );
                census.flag(
                    Some("loops"),
                    room.animation_loops.borrow()[script_index as usize],
                );
            }
        }
        census.text(
            Some("goodscart_script"),
            room.goodscart_script.borrow().as_deref(),
        );
        census.hex(Some("goodscart"), room.goodscart_priority.get());
        census.hex(Some("music"), room.music.get().get_id());
        census.hex(Some("ambient_sound"), room.ambient_sound.get().get_id());
        census.flag(Some("music_looped"), room.music_looped.get());
        census.flag(
            Some("ambient_sound_looped"),
            room.ambient_sound_looped.get(),
        );
        census.vector(Some("ambient_color"), room.ambient_color.get());
        census.flag(Some("has_shadow_source"), room.has_shadow_source.get());
        census.flag(Some("has_glare_source"), room.has_glare_source.get());
        census.flag(
            Some("glare_source_directional"),
            room.glare_source_directional.get(),
        );
        census.vector(
            Some("glare_source_position"),
            room.glare_source_position.get(),
        );
        census.vector(
            Some("glare_source_direction"),
            room.glare_source_direction.get(),
        );
        {
            let _scope = CensusScope::new(census.clone(), "camera");
            census.integer(Some("count"), room.cameras.count() as i64);
            for camera_index in 0..room.cameras.count() {
                let camera = room.cameras.get(camera_index);
                let _element = CensusScope::new(census.clone(), &format!("[{}]", camera_index));
                census.text(Some("name"), Some(&camera.name.borrow()));
                census.csys("csys", &camera.csys);
                census.real(Some("fov"), camera.fov.get());
                census.real(Some("znear"), camera.near_plane.get());
                census.real(Some("zfar"), camera.far_plane.get());
            }
        }
        {
            let _scope = CensusScope::new(census.clone(), "light");
            census.integer(Some("count"), room.lights.count() as i64);
            for light_index in 0..room.lights.count() {
                let light = room.lights.get(light_index);
                let _element = CensusScope::new(census.clone(), &format!("[{}]", light_index));
                census.csys("csys", &light.csys);
                census.vector(Some("dir"), light.direction.get());
                let words: Vec<String> = CommonCensus::d3d_light_words(light.d3d_light.get())
                    .iter()
                    .map(|word| format!("{:08x}", word))
                    .collect();
                census.text(Some("d3d_light"), Some(&words.join(" ")));
                census.integer(Some("light_group"), light.light_group.get() as i64);
            }
        }
        {
            let _scope = CensusScope::new(census.clone(), "prop");
            census.integer(Some("count"), room.props.count() as i64);
            for prop_index in 0..room.props.count() {
                let room_prop = room.props.get(prop_index);
                let _element = CensusScope::new(census.clone(), &format!("[{}]", prop_index));
                census.text(
                    Some("template"),
                    room_prop.template_name.borrow().as_deref(),
                );
                census.text(Some("name"), room_prop.name.borrow().as_deref());
                census.integer(Some("category"), room_prop.category.get().0 as i64);
                census.csys("csys", &room_prop.csys);
                census.flag(Some("thorn_flag2"), room_prop.lit_ambient.get());
                census.flag(Some("thorn_flag4"), room_prop.lit_dynamic.get());
                census.flag(Some("fog"), room_prop.fog.get());
                census.flag(Some("hardpoint"), room_prop.hardpoint.get());
                census.integer(Some("light_group"), room_prop.light_group.get() as i64);
                census.integer(Some("sort_group"), room_prop.sort_group.get() as i64);
                census.hex(Some("render_type"), room_prop.render_type.get() as u32);
                census.text(Some("loadout"), room_prop.loadout.borrow().as_deref());
                census.hex(Some("priority"), room_prop.priority.get());
                census.flag(Some("running_lights"), room_prop.running_lights.get());
            }
        }
        {
            let _scope = CensusScope::new(census.clone(), "setpoint");
            census.integer(Some("count"), room.setpoints.count() as i64);
            for setpoint_index in 0..room.setpoints.count() {
                let setpoint = room.setpoints.get(setpoint_index);
                let _element = CensusScope::new(census.clone(), &format!("[{}]", setpoint_index));
                census.text(Some("name"), setpoint.name.borrow().as_deref());
                census.csys("csys", &setpoint.csys);
                let properties = setpoint.properties.clone();
                census.flag(Some("valid"), properties.valid.get());
                census.flag(Some("special"), properties.special.get());
                census.integer(Some("occupancy"), properties.occupancy.get() as i32 as i64);
                census.text(Some("role"), Some(&properties.role.borrow()));
                census.integer(Some("zone"), properties.zone.get() as i64);
                census.text(Some("segment"), Some(&properties.segment.borrow()));
                census.integer(Some("posture"), properties.posture.get() as i32 as i64);
            }
        }
        {
            let _scope = CensusScope::new(census.clone(), "character_placement");
            census.integer(Some("count"), room.placements.count() as i64);
            for placement_index in 0..room.placements.count() {
                let placement = room.placements.get(placement_index);
                let _element = CensusScope::new(census.clone(), &format!("[{}]", placement_index));
                census.text(Some("name"), placement.name.borrow().as_deref());
                census.csys("csys", &placement.csys);
                census.hex(Some("occupancy"), placement.occupancy.get() as i32 as u32);
                census.integer(Some("posture"), placement.posture.get() as i32 as i64);
                census.text(
                    Some("start_script"),
                    placement.start_script.borrow().as_deref(),
                );
            }
        }
        {
            let _scope = CensusScope::new(census.clone(), "ship_placement");
            census.integer(Some("count"), room.ship_placements.count() as i64);
            for placement_index in 0..room.ship_placements.count() {
                let placement = room.ship_placements.get(placement_index);
                let _element = CensusScope::new(census.clone(), &format!("[{}]", placement_index));
                census.text(Some("name"), placement.setpoint_name.borrow().as_deref());
                census.csys("csys", &placement.csys);
                census.flag(Some("player"), placement.player.get());
                census.flag(Some("for_sale"), placement.for_sale.get());
                census.text(
                    Some("landing_script"),
                    placement.landing_script.borrow().as_deref(),
                );
                census.text(
                    Some("launching_script"),
                    placement.launching_script.borrow().as_deref(),
                );
            }
        }
        {
            let _scope = CensusScope::new(census.clone(), "hotspot");
            census.integer(Some("count"), room.hotspots.count() as i64);
            for hotspot_index in 0..room.hotspots.count() {
                let hotspot = room.hotspots.get(hotspot_index);
                let _element = CensusScope::new(census.clone(), &format!("[{}]", hotspot_index));
                census.text(Some("name"), hotspot.name.borrow().as_deref());
                census.text(Some("room_switch"), hotspot.room_switch.borrow().as_deref());
                census.text(
                    Some("virtual_room"),
                    hotspot.virtual_room.borrow().as_deref(),
                );
                census.text(
                    Some("set_virtual_room"),
                    hotspot.set_virtual_room.borrow().as_deref(),
                );
                census.integer(Some("behavior"), hotspot.behavior.get() as i32 as i64);
                census.hex(Some("state_read"), hotspot.state_read.get());
                for transition_index in 0..4 {
                    let key = format!("state_transition[{}]", transition_index);
                    census.text(
                        Some(&key),
                        hotspot.state_transitions.borrow()[transition_index].as_deref(),
                    );
                }
            }
        }
        {
            let _scope = CensusScope::new(census.clone(), "flashlight_set");
            census.integer(Some("count"), room.flashlight_sets.count() as i64);
            for set_index in 0..room.flashlight_sets.count() {
                let set = room.flashlight_sets.get(set_index);
                let _element = CensusScope::new(census.clone(), &format!("[{}]", set_index));
                census.vector(Some("color"), set.color.get());
                census.real(Some("scale"), set.scale.get());
                census.real(Some("gap"), set.gap.get());
                census.real(Some("blink"), set.blink.get());
                census.real(Some("end_pause"), set.end_pause.get());
                census.integer(Some("kind"), set.kind.get() as i64);
                census.integer(Some("point_count"), set.point_count.get() as i64);
                census.integer(Some("line_lights"), set.line_lights.get() as i64);
                let mut point_index = 0;
                while point_index < set.point_count.get()
                    && point_index < FlashLightSetInfo::MAX_POINTS
                {
                    let _point =
                        CensusScope::new(census.clone(), &format!("point[{}]", point_index));
                    census.text(
                        Some("hardpoint"),
                        set.hardpoints.borrow()[point_index as usize].as_deref(),
                    );
                    census.text(
                        Some("setpoint"),
                        set.setpoints.borrow()[point_index as usize].as_deref(),
                    );
                    point_index += 1;
                }
            }
        }
        {
            let _scope = CensusScope::new(census.clone(), "ambient_script");
            census.integer(Some("count"), room.ambient_scripts.count() as i64);
            for script_index in 0..room.ambient_scripts.count() {
                let script = room.ambient_scripts.get(script_index);
                let _element = CensusScope::new(census.clone(), &format!("[{}]", script_index));
                census.integer(Some("type"), script.r#type.get() as i64);
                census.text(Some("name"), script.name.borrow().as_deref());
                census.hex(Some("priority"), script.priority.get());
            }
        }
        census.text(Some("camera_name"), room.camera_name.borrow().as_deref());
    }
    pub fn write_bases(census: &Rc<CensusWriter>) {
        census.section(Some("common.base"));
        let bases = BaseDataList::required();
        let mut index = 0;
        let list = bases.bases.borrow().clone();
        for base in &list {
            let _scope = CensusScope::new(census.clone(), &format!("base[{}]", index));
            index += 1;
            census.hex(Some("id"), base.base_id.get().value);
            census.hex(Some("start_location"), base.start_location.get().value);
            census.real(Some("price_variance"), base.price_variance.get());
            census.real(Some("ship_repair_cost"), base.ship_repair_cost.get());
            {
                let _market = CensusScope::new(census.clone(), "market");
                let market = base.market.borrow().clone();
                census.integer(Some("count"), market.len() as i64);
                for (id, good) in &market {
                    let _element = CensusScope::new(census.clone(), &format!("0x{:08x}", id.value));
                    census.hex(Some("good"), good.good_id.get().value);
                    census.real(Some("price"), good.price.get());
                    census.integer(Some("min"), good.minimum.get() as i64);
                    census.integer(Some("stock"), good.stock.get() as i64);
                    census.integer(Some("trans_type"), good.transaction.get().0 as i64);
                    census.real(Some("rep"), good.required_level.get());
                    census.real(Some("rank"), good.required_reputation.get());
                }
            }
            let _rooms = CensusScope::new(census.clone(), "room");
            let rooms = base.room_data_list.borrow().clone();
            census.integer(Some("count"), rooms.len() as i64);
            for (room_index, room) in rooms.iter().enumerate() {
                let _element = CensusScope::new(census.clone(), &format!("[{}]", room_index));
                CommonCensus::write_room(census, room);
            }
        }
        {
            let _scope = CensusScope::new(census.clone(), "base");
            census.integer(Some("count"), index);
        }
        let _room_map_scope = CensusScope::new(census.clone(), "room_map");
        let room_map = bases.room_map.borrow().clone();
        census.integer(Some("count"), room_map.len() as i64);
        for (id, room) in &room_map {
            let key = format!("0x{:08x}", id.value);
            census.hex(Some(&key), room.base_id.get().value);
        }
    }
    pub fn write_zone(census: &Rc<CensusWriter>, zone: &Rc<dyn UniverseZone>) {
        census.hex(Some("id"), zone.get_id());
        census.hex(Some("system"), zone.get_system().value);
        census.vector(Some("pos"), zone.get_position());
        census.matrix(Some("orient"), zone.get_orientation());
        census.integer(Some("shape"), zone.get_shape() as i64);
        census.hex(Some("properties"), zone.get_properties().0);
        census.flag(Some("has_fog"), zone.has_fog());
        census.vector(Some("fog_color"), zone.get_fog_color());
        census.vector(Some("size"), zone.get_size());
        census.real(Some("radius"), zone.get_radius());
        census.real(Some("edge_fraction"), zone.get_edge_fraction());
        census.flag(Some("changes_flight"), zone.changes_flight());
        census.real(Some("drag_modifier"), zone.get_drag_modifier());
        census.real(Some("damage"), zone.get_damage());
        census.real(Some("interference"), zone.get_interference());
        {
            let population = zone.get_population();
            let _scope = CensusScope::new(census.clone(), "population");
            census.integer(
                Some("count"),
                population
                    .as_ref()
                    .map(|population| population.base.borrow().len() as i64)
                    .unwrap_or(-1),
            );
            if let Some(population) = population {
                let entries = population.base.borrow().clone();
                for (population_index, (value, weight)) in entries.iter().enumerate() {
                    let _element =
                        CensusScope::new(census.clone(), &format!("[{}]", population_index as u32));
                    census.hex(Some("value"), value.value);
                    census.real(Some("weight"), *weight);
                }
            }
        }
        census.flag(Some("path_label"), zone.has_path_label());
        census.hex(Some("music"), zone.get_music().get_id());
        let mut spacedust = CacheString::new();
        let mut max_particles = 0;
        let has_spacedust = zone.get_spacedust(&mut spacedust, &mut max_particles);
        census.flag(Some("has_spacedust"), has_spacedust);
        census.text(Some("spacedust"), Some(&spacedust.value()));
        census.integer(Some("spacedust_maxparticles"), max_particles as i64);
        census.integer(Some("visit"), zone.get_visit().0 as i64);
        census.integer_value(Some("ids_name"), zone.get_name());
        census.integer_value(Some("ids_info"), zone.get_ids_info());
    }
    pub fn write_universe(census: &Rc<CensusWriter>) {
        census.section(Some("common.universe"));
        let mut system_count = 0;
        let mut system = Universe::get_first_system();
        while let Some(current) = system {
            system_count += 1;
            {
                let _scope = CensusScope::new(
                    census.clone(),
                    &format!("system 0x{:08x}", current.get_id().value),
                );
                census.text(Some("nickname"), current.get_nickname().as_deref());
                census.text(
                    Some("msg_id_prefix"),
                    Some(&current.get_message_id_prefix()),
                );
                census.integer_value(Some("strid_name"), current.get_name());
                census.integer_value(Some("ids_info"), current.get_ids_info());
                census.text(Some("file"), Some(&current.get_file()));
                census.vector(Some("pos"), current.get_position());
                census.integer(Some("visit"), current.get_visit().0 as i64);
                census.real(Some("nav_map_scale"), current.get_nav_map_scale());
                census.hex(Some("music"), current.get_music());
                {
                    let _list = CensusScope::new(census.clone(), "connection");
                    let count = current.get_connection_count();
                    census.integer(Some("count"), count as i64);
                    for connection_index in 0..count {
                        let connection = UniverseStarSystemConnection::new();
                        connection.zero();
                        current.get_connection(connection_index, &connection);
                        let _element =
                            CensusScope::new(census.clone(), &format!("[{}]", connection_index));
                        census.hex(Some("system"), connection.destination_system.get().value);
                        census.hex(Some("destination"), connection.gate_nickname.get().get_id());
                        census.hex(Some("gate"), connection.gate.get().value);
                        census.vector(Some("pos"), connection.position.get());
                        census.integer(Some("visit"), connection.visit.get().0 as i64);
                        census.integer(Some("type"), connection.r#type.get() as i64);
                    }
                }
                {
                    let _list = CensusScope::new(census.clone(), "zone");
                    let zones = current.get_zones();
                    census.integer(Some("count"), zones.len() as i64);
                    for (index, zone) in zones.iter().enumerate() {
                        let _element = CensusScope::new(census.clone(), &format!("[{}]", index));
                        CommonCensus::write_zone(census, &zone.zone);
                    }
                }
                {
                    let _list = CensusScope::new(census.clone(), "object");
                    let count = current.get_object_count();
                    census.integer(Some("count"), count as i64);
                    for object_index in 0..count {
                        let object = UniverseStarSystemSystemObject::new();
                        if !current.get_object(object_index as i32, &object) {
                            continue;
                        }
                        let _element =
                            CensusScope::new(census.clone(), &format!("[{}]", object_index));
                        census.text(Some("nickname"), Some(&object.nickname.borrow()));
                        census.vector(Some("pos"), object.position.get());
                        census.hex(Some("arch"), object.archetype_id.get().value);
                        census.integer_value(Some("ids_name"), object.ids_name.get());
                        census.integer_value(Some("ids_info"), object.ids_info.get());
                        census.text(Some("reputation"), Some(&object.reputation.borrow()));
                        census.hex(Some("dock_with"), object.dock_with.get().value);
                        census.hex(Some("goto_system"), object.goto_system.get().value);
                        census.hex(Some("base"), object.base_id.get().value);
                        census.text(Some("next_ring"), Some(&object.next_ring.borrow()));
                        census.text(Some("prev_ring"), Some(&object.previous_ring.borrow()));
                        census.integer(Some("visit"), object.visit.get().0 as i64);
                    }
                }
            }
            system = Universe::get_next_system();
        }
        {
            let _scope = CensusScope::new(census.clone(), "system");
            census.integer(Some("count"), system_count);
            census.integer(Some("num_systems"), Universe::get_system_count() as i64);
        }
        let mut base_count = 0;
        let mut base = Universe::get_first_base();
        while let Some(current) = base {
            base_count += 1;
            {
                let _scope = CensusScope::new(
                    census.clone(),
                    &format!("base 0x{:08x}", current.get_id().value),
                );
                census.text(Some("nickname"), current.get_nickname().as_deref());
                census.integer_value(Some("strid_name"), current.get_name());
                census.text(Some("file"), Some(&current.get_file()));
                census.hex(Some("system"), current.get_system().value);
                census.text(Some("bgcs_base_run_by"), Some(&current.get_base_run_by()));
                census.hex(Some("ship_sml_01"), current.get_small_ship1().value);
                census.hex(Some("ship_sml_02"), current.get_small_ship2().value);
                census.hex(Some("ship_sml_03"), current.get_small_ship3().value);
                census.hex(Some("ship_mdm_01"), current.get_medium_ship1().value);
                census.hex(Some("ship_mdm_02"), current.get_medium_ship2().value);
                census.hex(Some("ship_mdm_03"), current.get_medium_ship3().value);
                census.hex(Some("ship_lrg_01"), current.get_large_ship1().value);
                census.hex(Some("ship_lrg_02"), current.get_large_ship2().value);
                census.hex(Some("ship_lrg_03"), current.get_large_ship3().value);
                census.hex(Some("terrain_tiny"), current.get_terrain_tiny().value);
                census.hex(Some("terrain_sml"), current.get_terrain_small().value);
                census.hex(Some("terrain_mdm"), current.get_terrain_medium().value);
                census.hex(Some("terrain_lrg"), current.get_terrain_large().value);
                census.hex(
                    Some("terrain_dyna_01"),
                    current.get_terrain_dynamic1().value,
                );
                census.hex(
                    Some("terrain_dyna_02"),
                    current.get_terrain_dynamic2().value,
                );
                census.flag(Some("autosave_forbidden"), current.is_autosave_forbidden());
                census.hex(Some("space_object"), current.get_space_object().value);
                census.integer(Some("visit"), current.get_visit().0 as i64);
            }
            base = Universe::get_next_base();
        }
        let _base_count_scope = CensusScope::new(census.clone(), "base");
        census.integer(Some("count"), base_count);
        census.integer(Some("num_bases"), Universe::get_base_count() as i64);
    }
    pub fn write_reputation(census: &Rc<CensusWriter>) {
        census.section(Some("common.reputation"));
        let collect = CommonCensusGroupCollector::new();
        Reputation::enumerate(&(collect.clone() as Rc<dyn ReputationGroupCallback>));
        let groups = collect.groups.borrow().clone();
        for group in &groups {
            let _scope = CensusScope::new(census.clone(), &format!("group 0x{:08x}", group.value));
            let mut nickname = String::new();
            Reputation::get_nickname(&mut nickname, *group);
            census.text(Some("nickname"), Some(&nickname));
            census.integer_value(Some("ids_name"), Reputation::get_name(*group));
            census.integer_value(Some("ids_short_name"), Reputation::get_short_name(*group));
            census.integer_value(Some("ids_info"), Reputation::get_info_card(*group));
            census.flag(Some("story_faction"), Reputation::is_story_faction(*group));
            let feelings = Reputation::group_feelings(*group);
            let _list = CensusScope::new(census.clone(), "rep");
            census.integer(
                Some("count"),
                feelings
                    .as_ref()
                    .map(|feelings| feelings.len() as i64)
                    .unwrap_or(-1),
            );
            if let Some(feelings) = feelings {
                for (other, feeling) in &feelings {
                    census.real(Some(&format!("0x{:08x}", other.value)), *feeling);
                }
            }
        }
        let _group_count_scope = CensusScope::new(census.clone(), "group");
        census.integer(Some("count"), groups.len() as i64);
        census.integer(Some("group_count"), Reputation::group_count() as i64);
    }
    pub fn index_in<T: ?Sized + 'static>(list: &[Rc<T>], element: Option<&Rc<T>>) -> i32 {
        list.iter()
            .position(|item| element.is_some_and(|element| Rc::ptr_eq(item, element)))
            .map_or(-1, |index| index as i32)
    }
    pub fn write_costumes(census: &Rc<CensusWriter>) {
        census.section(Some("common.costume"));
        let Some(costumes) = CostumeDescriptions::get() else {
            census.flag(Some("costumes.loaded"), false);
            return;
        };
        CommonCensus::write_string_list(census, "animation", &costumes.animations.borrow());
        CommonCensus::write_string_list(census, "preload", &costumes.preloads.borrow());
        let switch_tables = costumes.switch_tables.borrow().clone();
        {
            let _scope = CensusScope::new(census.clone(), "switch_table");
            census.integer(Some("count"), switch_tables.len() as i64);
            for (index, table) in switch_tables.iter().enumerate() {
                let _element = CensusScope::new(census.clone(), &format!("[{}]", index));
                census.real(Some("fov"), table.fov.get());
                let entries = table.table.borrow().clone();
                census.integer(Some("entries"), entries.len() as i64);
                for (entry_index, (distance, value)) in entries.iter().enumerate() {
                    let _entry =
                        CensusScope::new(census.clone(), &format!("entry[{}]", entry_index as u32));
                    census.real(Some("distance"), *distance);
                    census.real(Some("value"), *value);
                }
            }
        }
        let keys = COMMON_CENSUS_BODY_PART_KEYS.with(|keys| keys.borrow().clone());
        for (r#type, key) in keys.iter().enumerate() {
            let key = key.clone().unwrap_or_default();
            let _scope = CensusScope::new(census.clone(), &format!("bodypart.{}", key));
            let parts = costumes.bodyparts.borrow()[r#type].clone();
            census.integer(Some("count"), parts.len() as i64);
            for (id, part) in &parts {
                let _element = CensusScope::new(census.clone(), &format!("0x{:08x}", id));
                census.hex(Some("id"), part.id.get());
                census.text(Some("mesh"), Some(&part.mesh.borrow()));
                census.integer(Some("gender"), part.gender.get() as i32 as i64);
                census.integer(
                    Some("switch_table"),
                    CommonCensus::index_in(&switch_tables, part.switch_table.borrow().as_ref())
                        as i64,
                );
            }
        }
        {
            let _scope = CensusScope::new(census.clone(), "accessory");
            let accessories = costumes.accessories.borrow().clone();
            census.integer(Some("count"), accessories.len() as i64);
            for (id, item) in &accessories {
                let _element = CensusScope::new(census.clone(), &format!("0x{:08x}", id));
                census.hex(Some("id"), item.id.get());
                census.text(Some("mesh"), Some(&item.mesh.borrow()));
                census.text(Some("hardpoint"), Some(&item.accessory_hardpoint.borrow()));
                census.text(
                    Some("body_hardpoint"),
                    Some(&item.character_hardpoint.borrow()),
                );
                CommonCensus::write_string_list(census, "material", &item.materials.borrow());
            }
        }
        {
            let _scope = CensusScope::new(census.clone(), "costume");
            let list = costumes.costumes.borrow().clone();
            census.integer(Some("count"), list.len() as i64);
            for (id, item) in &list {
                let _element = CensusScope::new(census.clone(), &format!("0x{:08x}", id));
                census.hex(Some("id"), item.id.get());
                census.integer(Some("gender"), item.gender.get() as i32 as i64);
                for (r#type, key) in keys.iter().enumerate() {
                    let part = item.parts.borrow()[r#type].clone();
                    census.hex(key.as_deref(), part.map(|part| part.id.get()).unwrap_or(0));
                }
                census.integer(Some("accessories"), item.accessory_count.get() as i64);
                let mut accessory_index = 0;
                while accessory_index < item.accessory_count.get()
                    && accessory_index < Costume::MAX_ACCESSORIES
                {
                    let key = format!("accessory[{}]", accessory_index);
                    let accessory = item.accessories.borrow()[accessory_index as usize].clone();
                    census.hex(
                        Some(&key),
                        accessory.map(|accessory| accessory.id.get()).unwrap_or(0),
                    );
                    accessory_index += 1;
                }
            }
        }
    }
    pub fn write_new_characters(census: &Rc<CensusWriter>) {
        census.section(Some("common.newchar"));
        let mut packages: BTreeSet<u32> = BTreeSet::new();
        let mut pilots: BTreeSet<u32> = BTreeSet::new();
        let mut bases: BTreeSet<BaseId> = BTreeSet::new();
        let database = NewCharacterOptions::with_the_database(|database| database.borrow().clone());
        let factions = database.factions();
        for faction in &factions {
            let _scope = CensusScope::new(
                census.clone(),
                &format!("faction 0x{:08x}", faction.id.get()),
            );
            census.hex(Some("id"), faction.id.get());
            census.text(Some("nickname"), Some(&faction.reputation_group.borrow()));
            let faction_bases: Vec<u32> = faction
                .bases
                .borrow()
                .iter()
                .map(|base| base.value)
                .collect();
            CommonCensus::write_ids(census, "base", &faction_bases);
            let faction_packages: Vec<u32> = faction.packages.borrow().iter().copied().collect();
            CommonCensus::write_ids(census, "package", &faction_packages);
            let faction_pilots: Vec<u32> = faction.pilots.borrow().iter().copied().collect();
            CommonCensus::write_ids(census, "pilot", &faction_pilots);
            packages.extend(faction_packages);
            pilots.extend(faction_pilots);
            bases.extend(faction.bases.borrow().iter().copied());
        }
        {
            let _scope = CensusScope::new(census.clone(), "faction");
            census.integer(Some("count"), factions.len() as i64);
        }
        for id in &packages {
            let package = database.find_package(*id);
            let _scope = CensusScope::new(census.clone(), &format!("package 0x{:08x}", id));
            census.flag(Some("found"), package.is_some());
            if let Some(package) = package {
                census.integer_value(Some("strid_desc"), package.description_string_id.get());
                census.text(Some("ship"), Some(&package.ship.borrow()));
                census.text(Some("loadout"), Some(&package.loadout.borrow()));
                census.integer(Some("money"), package.money.get() as i64);
            }
        }
        for id in &pilots {
            let pilot = database.find_pilot(*id);
            let _scope = CensusScope::new(census.clone(), &format!("pilot 0x{:08x}", id));
            census.flag(Some("found"), pilot.is_some());
            if let Some(pilot) = pilot {
                census.text(Some("body"), Some(&pilot.base_costume.borrow()));
                CommonCensus::write_string_list(census, "body_anim", &pilot.body_anims.borrow());
                census.text(Some("comm"), Some(&pilot.comm_costume.borrow()));
                CommonCensus::write_string_list(census, "comm_anim", &pilot.comm_anims.borrow());
                census.text(Some("voice"), Some(&pilot.voice.borrow()));
            }
        }
        for id in &bases {
            let base = database.find_base(*id);
            let _scope = CensusScope::new(census.clone(), &format!("base 0x{:08x}", id.value));
            census.flag(Some("found"), base.is_some());
            if let Some(base) = base {
                census.text(Some("nickname"), Some(&base.nickname.borrow()));
            }
        }
    }
    pub fn write_petals(census: &Rc<CensusWriter>) {
        census.section(Some("common.petal"));
        let petals = PetalDatabase::get();
        let mut category = PetalCategory::Room;
        while category.0 <= PetalCategory::Prop.0 {
            let records = petals.get_records(category);
            let _scope = CensusScope::new(census.clone(), &format!("petal[{}]", category.0));
            census.integer(Some("count"), records.len() as i64);
            for (id, record) in &records {
                let _element = CensusScope::new(census.clone(), &format!("0x{:08x}", id));
                census.text(Some("name"), Some(&record.name.borrow()));
                let hardpoints: Vec<CacheString> = record
                    .hardpoints
                    .borrow()
                    .iter()
                    .map(|hardpoint| CacheString {
                        value: hardpoint.value(),
                    })
                    .collect();
                CommonCensus::write_strings(census, "hardpoint", &hardpoints);
            }
            category = PetalCategory(category.0 + 1);
        }
    }
    pub fn write_state_graphs(census: &Rc<CensusWriter>) {
        census.section(Some("common.state_graph"));
        let mut count = 0;
        while let Some(graph) = StateGraphs::find_state_graph(count) {
            let _scope = CensusScope::new(census.clone(), &format!("state_graph[{}]", count));
            census.integer(Some("id"), graph.id.get() as i64);
            census.integer(Some("escort"), graph.kind.get() as i64);
            census.text(Some("name"), Some(&graph.name.borrow()));
            let weights = graph.weights.borrow();
            for from_state in 0..BehaviorTypes::COUNT as usize {
                for (to_state, &weight) in weights[from_state][..BehaviorTypes::COUNT as usize]
                    .iter()
                    .enumerate()
                {
                    if weight != 0.0 {
                        let key = format!("weight[{}][{}]", from_state, to_state);
                        census.real(Some(&key), weight);
                    }
                }
            }
            count += 1;
        }
        let _count_scope = CensusScope::new(census.clone(), "state_graph");
        census.integer(Some("count"), count as i64);
    }
    pub fn write_weapon_modifiers_and_constants(census: &Rc<CensusWriter>) {
        census.section(Some("common.weapon_mod"));
        let modifiers = WeaponModifierDatabase::census_weapon_modifiers();
        for (weapon, shields) in &modifiers {
            let _scope = CensusScope::new(census.clone(), &format!("weapon_type 0x{:08x}", weapon));
            census.integer(Some("count"), shields.len() as i64);
            for (shield, modifier) in shields {
                let key = format!("shield 0x{:08x}", shield);
                census.real(Some(&key), *modifier);
            }
        }
        {
            let _scope = CensusScope::new(census.clone(), "weapon_type");
            census.integer(Some("count"), modifiers.len() as i64);
        }
        census.section(Some("common.constants"));
        GameConstants::write_census(census);
    }
}

pub type ArchetypeVisitor = Rc<dyn Fn(&Rc<dyn ArchetypeRoot>)>;
pub type EnumeratorVisitor = Rc<dyn Fn(&Rc<dyn ArchetypeIArchetypeEnumerator>)>;

pub struct CommonCensusForEachArchetypeEnumerator {
    pub this: Weak<Self>,
    pub function: ArchetypeVisitor,
}

impl CommonCensusForEachArchetypeEnumerator {
    pub fn new(function: ArchetypeVisitor) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            function,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ArchetypeIArchetypeEnumerator for CommonCensusForEachArchetypeEnumerator {
    fn enumerate(&self, archetype: &Rc<dyn ArchetypeRoot>) -> bool {
        (self.function)(archetype);
        true
    }
}

#[derive(Clone)]
pub struct CommonCensusArchetypeKind {
    pub name: Option<String>,
    pub enumerate: EnumeratorVisitor,
}

#[derive(Default)]
pub struct CommonCensusGroupCollector {
    pub this: Weak<Self>,
    pub base: ReputationGroupCallbackBase,
    pub groups: RefCell<Vec<ReputationGroupId>>,
}

impl CommonCensusGroupCollector {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ReputationGroupCallbackBase::new(),
            groups: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ReputationGroupCallback for CommonCensusGroupCollector {
    fn reputation_group_callback_base(&self) -> &ReputationGroupCallbackBase {
        &self.base
    }
    fn reputation_group_callback_rc(&self) -> Rc<dyn ReputationGroupCallback> {
        self.rc()
    }
    fn process(&self, group: ReputationGroupId) -> bool {
        self.groups.borrow_mut().push(group);
        true
    }
}
