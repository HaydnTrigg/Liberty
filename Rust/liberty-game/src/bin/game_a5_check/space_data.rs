use crate::out::{Out, b, f, m, v};
use liberty_engine::components::EngineHost;
use liberty_engine::mathematics::{Matrix3, Vector};
use liberty_engine::meshes::MeshBoundsComponent;
use liberty_engine::scene::{EngineArchetypeRef, EngineInstanceRef, IEngineComponent, SceneEngine};
use liberty_files::DataFolder;
use liberty_files::file_systems::FileSystem;
use liberty_files::ini::IniReader;
use liberty_files::utf::UtfEntry;
use liberty_game::GameRandom;
use liberty_game::common::{
    Archetype, BaseDataList, CostumeDescriptions, EquipmentItemVector, Fuse, FuseAction,
    GameConstants, GoodId, GoodList, HardpointType, IdString, Loadout, Reputation, StringId,
    SubObjectIdsEquipmentIdMaker, SystemId, Universe, ZoneProperties, ZoneShape,
};
use liberty_game::server::ConnectionType;
use liberty_game::server::ServerModule;
use liberty_game::server::space::{
    DamageGroupAction, DamageHardpointAttachmentAction, DamageRootAction, DestroyGroupAction,
    DestroyHardpointAttachmentAction, DestroyRootAction, DumpCargoAction, IgniteFuseAction,
    ImpulseAction, MakeInvincibleAction, ServerFuse, SpaceObjects, SpaceObjectsCargoDescription,
    StarSystems, StarSystemsConnectionEnumerator, StarSystemsSystemObject,
    StarSystemsSystemObjectEnumerator, StarSystemsSystemObjectEnumeratorBase,
    StarSystemsZoneEnumerator, StarSystemsZoneEnumeratorBase, SystemDatabase, TumbleAction, Zones,
};
use liberty_platform::{Log, LogSeverity};
use std::any::Any;
use std::cell::{Cell, RefCell};
use std::rc::{Rc, Weak};

const EXE: &str = "A:\\Liberty\\Exe-rustref-game-a5-x64-Release";

struct ServerRenderManager {
    bounds: MeshBoundsComponent,
}

impl IEngineComponent for ServerRenderManager {
    fn create_archetype(&self, archetype: &EngineArchetypeRef, root: &UtfEntry) {
        self.bounds.create_archetype(archetype, root);
    }
    fn destroy_archetype(&self, archetype: &EngineArchetypeRef) {
        self.bounds.destroy_archetype(archetype);
    }
    fn create_instance(&self, instance: &EngineInstanceRef) {
        self.bounds.create_instance(instance);
    }
}

fn liberty_ini() -> IniReader {
    let mut ini = IniReader::new();
    if !ini.open(&FileSystem::join(EXE, "Liberty.ini")) {
        panic!("cannot open Liberty.ini");
    }
    ini
}

fn ensure_data() {
    if Universe::get_first_system().is_some() {
        return;
    }
    Log::set_max_severity(LogSeverity::Fatal);
    DataFolder::open("A:\\Liberty\\DATA");
    let engine = SceneEngine::new();
    engine.add_component(Rc::new(ServerRenderManager {
        bounds: MeshBoundsComponent::new(),
    }));
    EngineHost::set_engine(engine);
    let mut ini = liberty_ini();
    while ini.read_header() {
        if !ini.is_header("Data") {
            continue;
        }
        while ini.read_value() {
            let value = ini.value();
            if ini.is_value("universe") {
                Universe::startup(Some(&value));
            } else if ini.is_value("constants") {
                GameConstants::read(Some(&value));
            } else if ini.is_value("equipment") {
                Archetype::load_equipment(&DataFolder::path(&value), false, None);
            } else if ini.is_value("solar") {
                Archetype::load_solar(&DataFolder::path(&value), false, None);
            } else if ini.is_value("ships") {
                Archetype::load_ships(&DataFolder::path(&value), false, None);
            } else if ini.is_value("loadouts") {
                Loadout::load(&DataFolder::path(&value));
            } else if ini.is_value("bodyparts") {
                CostumeDescriptions::load_bodypart_file(&DataFolder::path(&value));
            } else if ini.is_value("costumes") {
                CostumeDescriptions::load_costume_file(&DataFolder::path(&value));
            } else if ini.is_value("bases") {
                BaseDataList::load_bases();
            } else if ini.is_value("goods") {
                GoodList::load(Some(&value));
            } else if ini.is_value("markets") {
                BaseDataList::load_markets(Some(&value));
            } else if ini.is_value("Groups") {
                Reputation::startup(&DataFolder::path(&value));
            }
        }
    }
}

fn fate_text(fate: liberty_game::common::DamageEntrySubObjectFate) -> i32 {
    fate.0
}

fn action_text(action: &Rc<dyn FuseAction>) -> String {
    let times = super::action_times(&**action);
    let any = action.clone() as Rc<dyn Any>;
    if let Some(action) = any.downcast_ref::<IgniteFuseAction>() {
        return format!(
            "ignite {} {} {}",
            times,
            action.fuse.get().id,
            f(action.fuse_start_time.get())
        );
    }
    if any.downcast_ref::<DestroyRootAction>().is_some() {
        return format!("destroy_root {}", times);
    }
    if let Some(action) = any.downcast_ref::<DamageRootAction>() {
        return format!(
            "damage_root {} {} {}",
            times,
            action.hitpoints.get(),
            b(action.relative.get())
        );
    }
    if let Some(action) = any.downcast_ref::<DestroyGroupAction>() {
        return format!(
            "destroy_group {} '{}' {}",
            times,
            action.group_name.borrow().value(),
            fate_text(action.fate.get())
        );
    }
    if let Some(action) = any.downcast_ref::<DamageGroupAction>() {
        return format!(
            "damage_group {} '{}' {} {}",
            times,
            action.group_name.borrow().value(),
            action.hitpoints.get(),
            b(action.relative.get())
        );
    }
    if let Some(action) = any.downcast_ref::<DestroyHardpointAttachmentAction>() {
        return format!(
            "destroy_hp {} '{}' {}",
            times,
            action.hardpoint.borrow().value(),
            fate_text(action.fate.get())
        );
    }
    if let Some(action) = any.downcast_ref::<DamageHardpointAttachmentAction>() {
        return format!(
            "damage_hp {} '{}' {} {}",
            times,
            action.hardpoint.borrow().value(),
            action.hitpoints.get(),
            b(action.relative.get())
        );
    }
    if let Some(action) = any.downcast_ref::<ImpulseAction>() {
        return format!(
            "impulse {} '{}' {} {} {} {}",
            times,
            action.hardpoint.borrow().value(),
            f(action.force.get()),
            f(action.radius.get()),
            f(action.damage.get()),
            v(action.position_offset.get())
        );
    }
    if let Some(action) = any.downcast_ref::<TumbleAction>() {
        return format!("tumble {}", super::tumble_text(action));
    }
    if let Some(action) = any.downcast_ref::<MakeInvincibleAction>() {
        return format!("make_invincible {} {}", times, b(action.turn_on.get()));
    }
    if let Some(action) = any.downcast_ref::<DumpCargoAction>() {
        return format!(
            "dump_cargo {} '{}'",
            times,
            action.origin_hardpoint.borrow().value()
        );
    }
    "unknown".to_string()
}

fn fuse_text(out: &mut Out, fuse: &ServerFuse) {
    let base = fuse.fuse_base();
    out.line(&format!(
        "fuse {} life {} death {} root {} random {} burning {} actions {}",
        base.name.get().id,
        f(base.lifetime.get()),
        b(base.death_fuse.get()),
        b(fuse.destroys_root()),
        b(base.randomize.get()),
        b(fuse.is_burning()),
        base.actions.borrow().len()
    ));
    let actions = base.actions.borrow().clone();
    for (time, action) in &actions {
        out.line(&format!("  {} {}", f(*time), action_text(action)));
    }
}

const FUSE_TEXT: &str = "[fuse]\nname = test_fuse_one\nlifetime = 3.5\ndeath_fuse = true\n\
[ignite_fuse]\nat_t = 0.1\nfuse = other_fuse\nfuse_t = 0.5\n\
[destroy_group]\nat_t = 0.2, 0.4\ngroup_name = Random\nfate = disappear\n\
[unknown_header]\nfoo = 1\n\
[destroy_hp_attachment]\nat_t = 0.3\nhardpoint = HpTurret01\nfate = loot\n\
[damage_hp_attachment]\nhardpoint = hpmount\ndamage_type = Absolute\nhitpoints = 20\n\
[damage_group]\ngroup_name = port_wing\ndamage_type = absolute\nhitpoints = 5\n\
[impulse]\nat_t = 0.6\nhardpoint = HpFx01\nforce = 1000\nradius = 50\ndamage = 10\npos_offset = 1, 2, 3\n\
[dump_cargo]\norigin_hardpoint = HpCargo, extra\n\
[make_invincible]\nat_t = 0.05\nturn_on = false\n\
[tumble]\nat_t = 0.7, 0.9\nthrottle = 0.5, 1\n\
[damage_root]\nat_t = 0.8\nhitpoints = 300\ndamage_type = ABSOLUTE\n\
[destroy_root]\nat_t = 1\n\
[fuse]\nname = second_fuse\nlifetime = 0\n\
[destroy_root]\nat_t = 0.5\n\
[ignite_fuse]\nfuse = test_fuse_one\n";

pub fn fuse_read(out: &mut Out) {
    let mut ini = IniReader::new();
    assert!(
        ini.open_text(FUSE_TEXT.as_bytes()),
        "the fuse text did not open"
    );
    ini.read_header();
    let first = ServerFuse::new();
    out.line(&format!(
        "read {} at '{}' end {}",
        b(first.read(&mut ini)),
        ini.header(),
        b(ini.is_end())
    ));
    fuse_text(out, &first);
    let second = ServerFuse::new();
    out.line(&format!(
        "read {} end {}",
        b(second.read(&mut ini)),
        b(ini.is_end())
    ));
    fuse_text(out, &second);
    let third = ServerFuse::new();
    out.line(&format!(
        "read again {} end {}",
        b(third.read(&mut ini)),
        b(ini.is_end())
    ));
    fuse_text(out, &third);

    GameRandom::seed(77);
    for round in 0..3 {
        let copy = ServerFuse::duplicate(&first);
        copy.randomize_actions();
        out.line(&format!("randomized {}", round));
        fuse_text(out, &copy);
    }
    out.line(&format!("next {}", GameRandom::next(1000)));
}

pub fn fuse_database(out: &mut Out) {
    let module = ServerModule::load();
    DataFolder::open("A:\\Liberty\\DATA");
    let mut files = Vec::new();
    let mut ini = liberty_ini();
    while ini.read_header() {
        if !ini.is_header("Data") {
            continue;
        }
        while ini.read_value() {
            if ini.is_value("fuses") {
                files.push(DataFolder::path(&ini.value()));
            }
        }
    }
    out.line(&format!("files {}", files.len()));
    for file in &files {
        let before = module.fuse_database.fuses.borrow().len();
        module.fuse_database.load_file(file);
        out.line(&format!(
            "loaded {} +{}",
            file.rsplit(['\\', '/'])
                .next()
                .unwrap_or_default()
                .to_lowercase(),
            module.fuse_database.fuses.borrow().len() - before
        ));
    }
    module.fuse_database.load_file("missing\\fuse_file.ini");
    let fuses: Vec<Rc<ServerFuse>> = module
        .fuse_database
        .fuses
        .borrow()
        .values()
        .cloned()
        .collect();
    out.line(&format!("fuses {}", fuses.len()));
    for fuse in &fuses {
        fuse_text(out, fuse);
    }
    module.fuse_database.fuses.borrow_mut().clear();
    module.free();
}

fn item_list(equipment: &EquipmentItemVector) -> String {
    let mut text = String::new();
    for item in equipment.equip.borrow().iter() {
        text.push_str(&format!(
            " [{} {} {} {} '{}' {} {}]",
            item.id.get(),
            item.archetype_id.get().value,
            item.count.get(),
            f(item.status.get()),
            item.hardpoint.borrow().value(),
            b(item.equipped.get()),
            b(item.is_internal())
        ));
    }
    text
}

pub fn cargo_loadout(out: &mut Out) {
    ensure_data();
    let ships = [
        "ge_transport",
        "ge_large_train",
        "ge_train",
        "ge_large_transport",
        "li_elite",
        "li_freighter",
    ];
    let cargo_sets: [&[(&str, u32)]; 7] = [
        &[("commodity_gold", 10)],
        &[
            ("commodity_water", 7),
            ("commodity_food", 100),
            ("commodity_gold", 3),
        ],
        &[("commodity_gold", 0)],
        &[("no_such_good", 5), ("commodity_gold", 1)],
        &[],
        &[("li_gun01_mark01", 2)],
        &[("commodity_gold", u32::MAX)],
    ];
    for ship_name in ships {
        let Some(ship) = Archetype::get_ship_by_name(IdString::new_name(Some(ship_name))) else {
            out.line(&format!("{} missing", ship_name));
            continue;
        };
        let legal = ship.get_legal_hardpoints(HardpointType::CargoPod);
        let names: Vec<String> = legal
            .iter()
            .flatten()
            .map(|hardpoint| hardpoint.value())
            .collect();
        out.line(&format!(
            "{} pods {} [{}]",
            ship_name,
            names.len(),
            names.join(" ")
        ));
        for cargo in cargo_sets {
            let descriptions: Vec<Rc<SpaceObjectsCargoDescription>> = cargo
                .iter()
                .map(|(good, count)| {
                    Rc::new_cyclic(|this| SpaceObjectsCargoDescription {
                        this: this.clone(),
                        good: Cell::new(GoodId::from_nickname(Some(good))),
                        count: Cell::new(*count),
                    })
                })
                .collect();
            let maker = SubObjectIdsEquipmentIdMaker::new();
            let equipment = EquipmentItemVector::new();
            SpaceObjects::add_cargo_to_loadout(&ship, &maker, &descriptions, &equipment);
            let goods: Vec<String> = cargo
                .iter()
                .map(|(good, count)| format!("{}x{}", good, count))
                .collect();
            out.line(&format!(
                "  {} ->{}",
                goods.join(","),
                item_list(&equipment)
            ));
        }
    }
}

struct ObjectCollector {
    base: StarSystemsSystemObjectEnumeratorBase,
    this: Weak<Self>,
    objects: RefCell<Vec<Rc<StarSystemsSystemObject>>>,
    limit: usize,
}

impl StarSystemsSystemObjectEnumerator for ObjectCollector {
    fn star_systems_system_object_enumerator_base(&self) -> &StarSystemsSystemObjectEnumeratorBase {
        &self.base
    }
    fn star_systems_system_object_enumerator_rc(
        &self,
    ) -> Rc<dyn StarSystemsSystemObjectEnumerator> {
        self.this.upgrade().expect("The collector is shared.")
    }
    fn invoke(&self, object: &Rc<StarSystemsSystemObject>) -> bool {
        self.objects.borrow_mut().push(object.clone());
        self.objects.borrow().len() < self.limit
    }
}

struct ZoneCollector {
    base: StarSystemsZoneEnumeratorBase,
    this: Weak<Self>,
    zones: RefCell<Vec<String>>,
    ids: RefCell<Vec<u32>>,
}

impl StarSystemsZoneEnumerator for ZoneCollector {
    fn star_systems_zone_enumerator_base(&self) -> &StarSystemsZoneEnumeratorBase {
        &self.base
    }
    fn star_systems_zone_enumerator_rc(&self) -> Rc<dyn StarSystemsZoneEnumerator> {
        self.this.upgrade().expect("The collector is shared.")
    }
    fn zone(&self, id: u32, ini: &mut IniReader) {
        let header = ini.header().to_string();
        let mut count = 0;
        let mut nickname = String::new();
        while ini.read_value() {
            count += 1;
            if ini.is_value("nickname") {
                nickname = ini.value();
            }
        }
        self.ids.borrow_mut().push(id);
        self.zones
            .borrow_mut()
            .push(format!("{}:{}:{}:{}", id, header, nickname, count));
    }
}

fn systems() -> Vec<SystemId> {
    let mut ids = Vec::new();
    let mut system = Universe::get_first_system();
    while let Some(current) = system {
        ids.push(current.get_id());
        system = Universe::get_next_system();
    }
    ids
}

fn zone_collector() -> Rc<ZoneCollector> {
    Rc::new_cyclic(|this| ZoneCollector {
        base: StarSystemsZoneEnumeratorBase::new(),
        this: this.clone(),
        zones: RefCell::new(Vec::new()),
        ids: RefCell::new(Vec::new()),
    })
}

pub fn star_systems(out: &mut Out) {
    ensure_data();
    let ids = systems();
    out.line(&format!("systems {}", ids.len()));
    for id in ids.iter().copied().chain([SystemId::new(12345)]) {
        let collector = Rc::new_cyclic(|this| ObjectCollector {
            base: StarSystemsSystemObjectEnumeratorBase::new(),
            this: this.clone(),
            objects: RefCell::new(Vec::new()),
            limit: usize::MAX,
        });
        let found = StarSystems::enumerate_objects(
            id,
            &(collector.clone() as Rc<dyn StarSystemsSystemObjectEnumerator>),
        );
        let objects = collector.objects.borrow().clone();
        let mut name = StringId::default();
        StarSystems::get_name(id, &mut name);
        out.line(&format!(
            "system {} {} name {} objects {}",
            id.value,
            b(found),
            name.0,
            objects.len()
        ));
        for (index, object) in objects.iter().enumerate() {
            let nickname = object.nickname.borrow().clone();
            if index < 2 || nickname.encode_utf16().count() >= 31 {
                out.line(&format!(
                    "  {} '{}' {} {}",
                    index,
                    nickname,
                    v(object.position.get()),
                    object.dock_with.get().value
                ));
            }
        }
        let limited = Rc::new_cyclic(|this| ObjectCollector {
            base: StarSystemsSystemObjectEnumeratorBase::new(),
            this: this.clone(),
            objects: RefCell::new(Vec::new()),
            limit: 3,
        });
        StarSystems::enumerate_objects(
            id,
            &(limited.clone() as Rc<dyn StarSystemsSystemObjectEnumerator>),
        );
        out.line(&format!("  limited {}", limited.objects.borrow().len()));
        for r#type in [
            ConnectionType::Any,
            ConnectionType::JumpGate,
            ConnectionType::JumpHole,
            ConnectionType(3),
        ] {
            let connections = StarSystemsConnectionEnumerator::new();
            let found = StarSystems::enumerate_connections(id, &connections, r#type);
            let mut text = format!(
                "  connections {} {} {}",
                r#type.0,
                b(found),
                connections.count.get()
            );
            for index in 0..connections.count.get() as usize {
                text.push_str(&format!(
                    " [{} {} {}]",
                    connections.destination_systems.borrow()[index].value,
                    connections.gates.borrow()[index].value,
                    v(connections.position.borrow()[index])
                ));
            }
            out.line(&text);
        }
        let zones = zone_collector();
        StarSystems::enumerate_zones(id, &(zones.clone() as Rc<dyn StarSystemsZoneEnumerator>));
        let list = zones.zones.borrow().clone();
        out.line(&format!(
            "  zones {} {}",
            list.len(),
            list.iter().take(3).cloned().collect::<Vec<_>>().join(" ")
        ));
        for (position, radius) in [
            (Vector::new(0.0, 0.0, 0.0), 1000.0),
            (Vector::new(-30000.0, 0.0, 15000.0), 5000.0),
            (Vector::new(0.0, 0.0, 0.0), -1.0),
        ] {
            let mut found = vec![0u32; 8];
            let mut count = 99;
            StarSystems::in_zones(id, position, radius, &mut found, 8, &mut count);
            let mut properties = ZoneProperties::default();
            StarSystems::get_nested_properties(id, position, &mut properties);
            out.line(&format!(
                "  in {} {} -> {} [{}] nested {}",
                v(position),
                f(radius),
                count,
                found
                    .iter()
                    .take(count.min(8) as usize)
                    .map(|zone| zone.to_string())
                    .collect::<Vec<_>>()
                    .join(" "),
                properties.0
            ));
        }
    }
}

pub fn zones(out: &mut Out) {
    ensure_data();
    let ids = systems();
    for id in ids.iter().take(4) {
        let collector = zone_collector();
        StarSystems::enumerate_zones(
            *id,
            &(collector.clone() as Rc<dyn StarSystemsZoneEnumerator>),
        );
        let zone_ids = collector.ids.borrow().clone();
        out.line(&format!("system {} zones {}", id.value, zone_ids.len()));
        for zone in zone_ids.iter().take(25).copied().chain([0u32, 0xFFFF_FFFF]) {
            let mut orientation = Matrix3::identity();
            Zones::get_orientation(zone, &mut orientation);
            let mut size = Vector::new(-1.0, -1.0, -1.0);
            Zones::get_size(zone, &mut size);
            let mut shape = ZoneShape::None;
            Zones::get_shape(zone, &mut shape);
            let mut properties = ZoneProperties::default();
            Zones::get_properties(zone, &mut properties);
            let mut name = StringId::default();
            let named = Zones::get_name(zone, &mut name);
            let mut population = None;
            Zones::get_population(zone, &mut population);
            let probe = Vector::new(1000.0, -500.0, 2500.0);
            out.line(&format!(
                "  {} sys {} pos {} rot {} r {} size {} shape {} props {} name {} {} pop {} dist {} class {}",
                zone,
                Zones::get_system(zone).value,
                v(Zones::get_position(zone)),
                m(orientation),
                f(Zones::get_radius(zone)),
                v(size),
                shape as i32,
                properties.0,
                b(named),
                name.0,
                b(population.is_some()),
                f(Zones::get_distance(zone, probe)),
                f(Zones::classify_point(zone, probe))
            ));
        }
    }
}

pub fn system_database(out: &mut Out) {
    ensure_data();
    let module = ServerModule::load();
    SystemDatabase::startup();
    let systems: Vec<(SystemId, Rc<liberty_game::server::StarSystem>)> = module
        .system_map
        .borrow()
        .iter()
        .map(|(id, system)| (*id, system.clone()))
        .collect();
    out.line(&format!("started {}", systems.len()));
    for (id, system) in systems.iter().take(6) {
        out.line(&format!(
            "  {} {} started {}",
            id.value,
            system.get_id().value,
            b(system.started.get())
        ));
    }
    SystemDatabase::startup();
    out.line(&format!("again {}", module.system_map.borrow().len()));
    SystemDatabase::shutdown();
    out.line(&format!(
        "shutdown {} {} {}",
        module.system_map.borrow().len(),
        module.global_solar_map.borrow().len(),
        module.global_non_solar_map.borrow().len()
    ));
    module.free();
}
