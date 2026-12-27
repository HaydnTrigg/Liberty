use crate::common::Archetype;
use crate::common::ArchetypeIClientObjectFactory;
use crate::common::BaseDataList;
use crate::common::CostumeDescriptions;
use crate::common::FuseDatabaseBase;
use crate::common::GameConstants;
use crate::common::GoodList;
use crate::common::JumpOutTimes;
use crate::common::Loadout;
use crate::common::NewCharacterOptions;
use crate::common::PetalDatabase;
use crate::common::Reputation;
use crate::common::RtcSlider;
use crate::common::Universe;
use crate::common::WeaponModifierDatabase;
use crate::server::StateGraphs;
use liberty_files::DataFolder;
use liberty_files::ini::IniReader;
use liberty_platform::Log;
use std::any::Any;
use std::cell::Cell;
use std::rc::Rc;

thread_local! {
    static DATA_CONFIG_STARTUP_COUNT: Cell<i32> = const { Cell::new(0) };
}

pub struct DataConfig;

impl DataConfig {
    pub fn startup_count() -> i32 {
        DATA_CONFIG_STARTUP_COUNT.with(Cell::get)
    }
    pub fn set_startup_count(value: i32) {
        DATA_CONFIG_STARTUP_COUNT.with(|cell| cell.set(value));
    }
    pub fn startup(
        file: &str,
        factory: Option<&Rc<dyn ArchetypeIClientObjectFactory>>,
        progress: Option<&Rc<dyn DataConfigProgressCallback>>,
    ) -> bool {
        let mut canceled = false;
        let count = DataConfig::startup_count();
        DataConfig::set_startup_count(count + 1);
        if count != 0 {
            return true;
        }
        let mut ini = IniReader::new();
        if !ini.open(file) {
            return true;
        }
        let mut path: String;
        while ini.read_header() && !canceled {
            if !ini.is_header("Data") {
                continue;
            }
            while ini.read_value() && !canceled {
                if progress.is_some_and(|progress| !progress.progress()) {
                    canceled = true;
                } else if ini.is_value("universe") {
                    Universe::startup(Some(&ini.value()));
                } else if ini.is_value("constants") {
                    GameConstants::read(Some(&ini.value()));
                } else if ini.is_value("equipment") {
                    path = DataFolder::path(&ini.value());
                    DataConfig::warn_if_nothing_new(
                        Archetype::load_equipment(&path, false, factory) != 0,
                        Some("EQUIPMENT"),
                        Some(&path),
                    );
                } else if ini.is_value("solar") {
                    path = DataFolder::path(&ini.value());
                    DataConfig::warn_if_nothing_new(
                        Archetype::load_solar(&path, false, factory) != 0,
                        Some("SOLAR"),
                        Some(&path),
                    );
                } else if ini.is_value("ships") {
                    path = DataFolder::path(&ini.value());
                    DataConfig::warn_if_nothing_new(
                        Archetype::load_ships(&path, false, factory) != 0,
                        Some("SHIPS"),
                        Some(&path),
                    );
                } else if ini.is_value("asteroids") {
                    path = DataFolder::path(&ini.value());
                    DataConfig::warn_if_nothing_new(
                        Archetype::load_asteroids(&path, factory) != 0,
                        Some("ASTEROIDS"),
                        Some(&path),
                    );
                } else if ini.is_value("loadouts") {
                    path = DataFolder::path(&ini.value());
                    DataConfig::warn_if_nothing_new(
                        Loadout::load(&path) != 0,
                        Some("LOADOUTS"),
                        Some(&path),
                    );
                } else if ini.is_value("bodyparts") {
                    path = DataFolder::path(&ini.value());
                    CostumeDescriptions::load_bodypart_file(&path);
                } else if ini.is_value("costumes") {
                    path = DataFolder::path(&ini.value());
                    CostumeDescriptions::load_costume_file(&path);
                } else if ini.is_value("bases") {
                    BaseDataList::load_bases();
                } else if ini.is_value("goods") {
                    GoodList::load(Some(&ini.value()));
                } else if ini.is_value("markets") {
                    BaseDataList::load_markets(Some(&ini.value()));
                } else if ini.is_value("PetalDB") {
                    PetalDatabase::load(Some(&ini.value()));
                } else if ini.is_value("Groups") {
                    path = DataFolder::path(&ini.value());
                    Reputation::startup(&path);
                } else if ini.is_value("explosions") {
                    path = DataFolder::path(&ini.value());
                    DataConfig::warn_if_nothing_new(
                        Archetype::load_simples(&path, false, factory) != 0,
                        Some("Explosion"),
                        Some(&path),
                    );
                } else if ini.is_value("fuses") {
                    path = DataFolder::path(&ini.value());
                    FuseDatabaseBase::add_fuse_ini_file(Some(&path));
                } else if ini.is_value("WeaponModDB") {
                    path = DataFolder::path(&ini.value());
                    WeaponModifierDatabase::load(&path);
                } else if ini.is_value("NewCharDB") {
                    path = DataFolder::path(&ini.value());
                    NewCharacterOptions::with_the_database(|database| database.borrow().clone())
                        .load(&path);
                } else if ini.is_value("RtcSlider") {
                    path = DataFolder::path(&ini.value());
                    RtcSlider::load(&path);
                } else if ini.is_value("jump_effect") {
                    path = DataFolder::path(&ini.value());
                    JumpOutTimes::load(&path);
                }
            }
        }
        let state_graph_file = StateGraphs::with_state_graph_file(|file| file.borrow().clone());
        StateGraphs::load_state_graphs(state_graph_file.as_deref());
        !canceled
    }
    pub fn shutdown() {
        let count = DataConfig::startup_count() - 1;
        DataConfig::set_startup_count(count);
        if count != 0 {
            return;
        }
        StateGraphs::free_state_graphs();
        Loadout::free();
        Archetype::free();
        Archetype::free_explosions();
        CostumeDescriptions::free();
        GoodList::destroy();
        PetalDatabase::destroy();
        BaseDataList::destroy();
        Universe::shutdown();
        Reputation::shutdown();
        FuseDatabaseBase::shutdown();
        WeaponModifierDatabase::destroy();
        JumpOutTimes::free();
        NewCharacterOptions::with_the_database(|database| database.borrow().clone()).clear();
    }
    pub fn warn_if_nothing_new(loaded: bool, kind: Option<&str>, path: Option<&str>) {
        if !loaded {
            Log::warning(&format!(
                "{} file '{}' contains no new definitions.",
                kind.unwrap_or(""),
                path.unwrap_or("")
            ));
        }
    }
}

#[derive(Default)]
pub struct DataConfigProgressCallbackBase;

impl DataConfigProgressCallbackBase {
    pub fn new() -> Self {
        Self
    }
}

pub trait DataConfigProgressCallback: Any {
    fn data_config_progress_callback_base(&self) -> &DataConfigProgressCallbackBase;
    fn data_config_progress_callback_rc(&self) -> Rc<dyn DataConfigProgressCallback>;
    fn progress(&self) -> bool;
}
