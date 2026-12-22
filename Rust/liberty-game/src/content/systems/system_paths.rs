use crate::common::ClientId;
use crate::common::GamePaths;
use crate::common::ObjectId;
use crate::common::SystemId;
use crate::content::ContentData;
use crate::content::ContentModule;
use crate::content::docking::GateLocks;
use crate::content::systems::SystemInfo;
use crate::server::ConnectionType;
use crate::server::GameApi;
use crate::server::space::StarSystems;
use crate::server::space::StarSystemsConnectionEnumerator;
use indexmap::IndexMap;
use liberty_engine::mathematics::Vector;
use liberty_files::DataFolder;
use liberty_files::file_systems::FileSystem;
use liberty_files::ini::IniReader;
use liberty_platform::latin1_bytes;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;

type PathTable = BTreeMap<SystemId, BTreeMap<SystemId, Vec<SystemId>>>;

thread_local! {
    static SYSTEM_PATHS_FILES: RefCell<Vec<String>> = RefCell::new(SystemPaths::initial_files());
}

pub struct SystemPaths;

impl SystemPaths {
    fn initial_files() -> Vec<String> {
        vec![
            "systems_shortest_path.ini".to_string(),
            "shortest_legal_path.ini".to_string(),
            "shortest_illegal_path.ini".to_string(),
        ]
    }
    pub fn with_files<R>(f: impl FnOnce(&RefCell<Vec<String>>) -> R) -> R {
        SYSTEM_PATHS_FILES.with(f)
    }
    fn file(r#type: ConnectionType) -> String {
        Self::with_files(|files| files.borrow()[r#type.0 as usize].clone())
    }
    pub fn compute(save: bool) {
        if ContentModule::current().system_paths_computed.get() {
            return;
        }
        Self::with_required_table(ConnectionType::JumpHole, |table| table.borrow_mut().clear());
        Self::with_required_table(ConnectionType::JumpGate, |table| table.borrow_mut().clear());
        Self::with_required_table(ConnectionType::Any, |table| table.borrow_mut().clear());
        ContentModule::current().system_paths_computed.set(true);
        let systems: Vec<SystemId> = SystemInfo::get_all().keys().copied().collect();
        Self::compute_table(&systems, ConnectionType::Any);
        Self::compute_table(&systems, ConnectionType::JumpGate);
        Self::compute_table(&systems, ConnectionType::JumpHole);
        if save {
            Self::save();
        }
    }
    pub fn get_connected_systems(
        system: SystemId,
        systems: &mut Vec<SystemId>,
        r#type: ConnectionType,
    ) {
        let connections = StarSystemsConnectionEnumerator::new();
        if !StarSystems::enumerate_connections(system, &connections, r#type) {
            return;
        }
        for connection_index in 0..connections.count.get() {
            let gate = connections.gates.borrow()[connection_index as usize];
            if !GateLocks::is_gate_locked(ClientId::all(), gate) {
                systems.push(connections.destination_systems.borrow()[connection_index as usize]);
            }
        }
    }
    pub fn get_shortest_path(paths: &[Vec<SystemId>]) -> Vec<SystemId> {
        let mut shortest = &paths[0];
        for path in paths {
            if path.len() < shortest.len() {
                shortest = path;
            }
        }
        shortest.clone()
    }
    pub fn compute_table(systems: &[SystemId], r#type: ConnectionType) {
        for &system in systems {
            let mut queue: Vec<Vec<SystemId>> = Vec::new();
            let mut neighbors = Vec::new();
            Self::get_connected_systems(system, &mut neighbors, r#type);
            for neighbor in neighbors {
                queue.push(vec![system, neighbor]);
            }
            while !queue.is_empty() {
                let path = Self::get_shortest_path(&queue);
                let last = path[path.len() - 1];
                queue.retain(|ids| *ids != path);
                if SystemInfo::get(last).is_none() {
                    continue;
                }
                Self::with_required_table(r#type, |table| {
                    let mut table = table.borrow_mut();
                    let paths = table.entry(system).or_default();
                    paths.entry(system).or_insert_with(|| vec![system]);
                });
                let length = Self::get_path_length(system, last, r#type);
                if length >= 0 && length <= path.len() as i32 {
                    continue;
                }
                Self::with_required_table(r#type, |table| {
                    table
                        .borrow_mut()
                        .get_mut(&system)
                        .expect("The path table has no entry for the system.")
                        .insert(last, path.clone());
                });
                let mut next = Vec::new();
                Self::get_connected_systems(last, &mut next, r#type);
                for neighbor in next {
                    let mut longer = path.clone();
                    longer.push(neighbor);
                    queue.push(longer);
                }
            }
        }
    }
    pub fn get_system_name(names: &IndexMap<SystemId, String>, system: SystemId) -> String {
        names.get(&system).cloned().unwrap_or_default()
    }
    pub fn write(
        file: &mut String,
        table: &BTreeMap<SystemId, BTreeMap<SystemId, Vec<SystemId>>>,
        names: &IndexMap<SystemId, String>,
    ) {
        for (&start, paths) in table {
            file.push_str("[SystemConnections]\r\n");
            file.push_str("\r\n");
            for (&destination, path) in paths {
                let destination_name = Self::get_system_name(names, destination);
                let from = Self::get_system_name(names, start);
                file.push_str(&format!("Path = {from}, {destination_name}"));
                for &system in path {
                    file.push_str(&format!(", {}", Self::get_system_name(names, system)));
                }
                file.push_str("\r\n");
            }
            file.push_str("\r\n");
        }
    }
    pub fn save() {
        let mut names: IndexMap<SystemId, String> = IndexMap::new();
        let mut ini = IniReader::new();
        ContentData::open_ini(Some("Universe\\universe.ini"), &mut ini);
        while ini.read_header() {
            if !ini.is_header("System") {
                continue;
            }
            while ini.read_value() {
                if ini.is_value("nickname") {
                    let nickname = ini.get_string(0);
                    let mut id = SystemId::none();
                    GameApi::get_system_id(&mut id, Some(&nickname));
                    names.entry(id).or_insert(nickname);
                }
            }
        }
        ini.close();
        let mut folder = String::new();
        if !GamePaths::get_user_local_data_path(&mut folder) {
            return;
        }
        for r#type in [
            ConnectionType::Any,
            ConnectionType::JumpGate,
            ConnectionType::JumpHole,
        ] {
            let path = FileSystem::join(&folder, &Self::file(r#type));
            let mut text = String::new();
            Self::write(&mut text, &Self::require_table(r#type), &names);
            let _ = FileSystem::write_all_bytes(&path, &latin1_bytes(&text));
        }
    }
    fn with_required_table<R>(
        r#type: ConnectionType,
        f: impl FnOnce(&RefCell<PathTable>) -> R,
    ) -> R {
        Self::with_table(r#type, f).expect("No path table has this connection type.")
    }
    fn with_table<R>(
        r#type: ConnectionType,
        f: impl FnOnce(&RefCell<PathTable>) -> R,
    ) -> Option<R> {
        let module = ContentModule::current();
        match r#type {
            ConnectionType::Any => Some(f(&module.shortest_paths)),
            ConnectionType::JumpGate => Some(f(&module.legal_paths)),
            ConnectionType::JumpHole => Some(f(&module.illegal_paths)),
            _ => None,
        }
    }
    fn require_table(
        r#type: ConnectionType,
    ) -> BTreeMap<SystemId, BTreeMap<SystemId, Vec<SystemId>>> {
        Self::with_required_table(r#type, |table| table.borrow().clone())
    }
    pub fn get_table(
        r#type: ConnectionType,
    ) -> Option<BTreeMap<SystemId, BTreeMap<SystemId, Vec<SystemId>>>> {
        Self::with_table(r#type, |table| table.borrow().clone())
    }
    pub fn initialize() {
        let mut folder = String::new();
        let file = FileSystem::join("Universe", &Self::file(ConnectionType::Any));
        if DataFolder::exists(&file) {
            folder = FileSystem::join(&DataFolder::root(), "Universe");
            Self::load(&folder);
            return;
        }
        if GamePaths::get_user_local_data_path(&mut folder) {
            let file = FileSystem::join(&folder, &Self::file(ConnectionType::Any));
            if FileSystem::exists(&file) {
                Self::load(&folder);
                return;
            }
        }
        Self::compute(true);
    }
    pub fn get_path_length(origin: SystemId, destination: SystemId, r#type: ConnectionType) -> i32 {
        Self::with_table(r#type, |table| {
            table
                .borrow()
                .get(&origin)
                .and_then(|paths| paths.get(&destination))
                .map(|path| path.len() as i32)
        })
        .flatten()
        .unwrap_or(-1)
    }
    pub fn get_path(
        origin: SystemId,
        destination: SystemId,
        r#type: ConnectionType,
    ) -> Vec<SystemId> {
        Self::find_path(origin, destination, r#type).unwrap_or_default()
    }
    pub fn get_next_jump(
        origin: SystemId,
        destination: SystemId,
        r#type: ConnectionType,
    ) -> ObjectId {
        let path = Self::find_path(origin, destination, r#type);
        let next = match path {
            Some(path) if path.len() > 1 => path[1],
            _ => SystemId::none(),
        };
        Self::find_jump(origin, next, r#type)
    }
    pub fn get_jump_position(system: SystemId, jump: ObjectId, position: &mut Vector) {
        let connections = StarSystemsConnectionEnumerator::new();
        let index = Self::find_connection(system, jump, &connections);
        if index < 0 {
            return;
        }
        *position = connections.position.borrow()[index as usize];
    }
    pub fn get_jump_destination(
        system: SystemId,
        jump: ObjectId,
        destination: &mut SystemId,
    ) -> bool {
        let connections = StarSystemsConnectionEnumerator::new();
        let index = Self::find_connection(system, jump, &connections);
        if index < 0 {
            return false;
        }
        *destination = connections.destination_systems.borrow()[index as usize];
        true
    }
    pub fn read(
        ini: &mut IniReader,
        table: &mut BTreeMap<SystemId, BTreeMap<SystemId, Vec<SystemId>>>,
    ) {
        let mut from = SystemId::none();
        let mut destination = SystemId::none();
        let mut path = Vec::new();
        let mut paths: BTreeMap<SystemId, Vec<SystemId>> = BTreeMap::new();
        while ini.read_value() {
            if ini.is_value("Path") {
                GameApi::get_system_id(&mut from, Some(&ini.get_string(0)));
                GameApi::get_system_id(&mut destination, Some(&ini.get_string(1)));
                let mut value_index: u32 = 2;
                while !ini.is_empty(value_index) {
                    let mut system = SystemId::none();
                    GameApi::get_system_id(&mut system, Some(&ini.get_string(value_index)));
                    path.push(system);
                    value_index += 1;
                }
            }
            paths.entry(destination).or_insert(path);
            path = Vec::new();
        }
        if from.is_valid() {
            table.entry(from).or_insert(paths);
        }
    }
    pub fn read_file(
        folder: &str,
        file: &str,
        table: &mut BTreeMap<SystemId, BTreeMap<SystemId, Vec<SystemId>>>,
    ) {
        let path = FileSystem::join(folder, file);
        let mut ini = IniReader::new();
        ini.open(&path);
        while ini.read_header() {
            if ini.is_header("SystemConnections") {
                Self::read(&mut ini, table);
            }
        }
        ini.close();
    }
    pub fn load(folder: &str) {
        let module = ContentModule::current();
        module.shortest_paths.borrow_mut().clear();
        module.legal_paths.borrow_mut().clear();
        module.illegal_paths.borrow_mut().clear();
        Self::read_file(
            folder,
            &Self::file(ConnectionType::Any),
            &mut module.shortest_paths.borrow_mut(),
        );
        Self::read_file(
            folder,
            &Self::file(ConnectionType::JumpGate),
            &mut module.legal_paths.borrow_mut(),
        );
        Self::read_file(
            folder,
            &Self::file(ConnectionType::JumpHole),
            &mut module.illegal_paths.borrow_mut(),
        );
    }
    pub fn find_path(
        origin: SystemId,
        destination: SystemId,
        r#type: ConnectionType,
    ) -> Option<Vec<SystemId>> {
        Self::with_table(r#type, |table| {
            table
                .borrow()
                .get(&origin)
                .and_then(|paths| paths.get(&destination))
                .cloned()
        })
        .flatten()
    }
    pub fn find_jump(system: SystemId, next: SystemId, r#type: ConnectionType) -> ObjectId {
        if !system.is_valid() || !next.is_valid() {
            return ObjectId::none();
        }
        let connections = StarSystemsConnectionEnumerator::new();
        if StarSystems::enumerate_connections(system, &connections, r#type) {
            for connection_index in 0..connections.count.get() {
                if connections.destination_systems.borrow()[connection_index as usize] == next {
                    return connections.gates.borrow()[connection_index as usize];
                }
            }
        }
        ObjectId::none()
    }
    pub fn find_connection(
        system: SystemId,
        jump: ObjectId,
        connections: &Rc<StarSystemsConnectionEnumerator>,
    ) -> i32 {
        if StarSystems::enumerate_connections(system, connections, ConnectionType::Any) {
            for connection_index in 0..connections.count.get() {
                if connections.gates.borrow()[connection_index as usize] == jump {
                    return connection_index as i32;
                }
            }
        }
        -1
    }
}
