mod extra;
mod extra_a7;
mod extra_h1;
mod extra_h2;
mod extra_h3;

use liberty_engine::components::EngineHost;
use liberty_engine::meshes::MeshBoundsComponent;
use liberty_engine::scene::EngineArchetypeRef;
use liberty_engine::scene::EngineInstanceRef;
use liberty_engine::scene::IEngineComponent;
use liberty_engine::scene::SceneEngine;
use liberty_files::DataFolder;
use liberty_files::file_systems::FileSystem;
use liberty_files::ini::IniReader;
use liberty_files::text::TextLibrary;
use liberty_files::utf::UtfEntry;
use liberty_game::common::Archetype;
use liberty_game::common::BaseDataList;
use liberty_game::common::CensusWriter;
use liberty_game::common::CostumeDescriptions;
use liberty_game::common::FuseDatabaseBase;
use liberty_game::common::GameConstants;
use liberty_game::common::GoodList;
use liberty_game::common::Loadout;
use liberty_game::common::NewCharacterOptions;
use liberty_game::common::PetalDatabase;
use liberty_game::common::Reputation;
use liberty_game::common::RtcSlider;
use liberty_game::common::Universe;
use liberty_game::common::WeaponModifierDatabase;
use liberty_game::content::ContentCensus;
use liberty_game::content::ContentData;
use liberty_game::content::ContentModule;
use liberty_game::content::bases::BaseInfo;
use liberty_game::content::bases::GenericScripts;
use liberty_game::content::systems::SystemInfo;
use liberty_game::content::systems::SystemPaths;
use liberty_platform::Log;
use liberty_platform::LogSeverity;
use std::rc::Rc;

const TABLES: [&str; 7] = [
    "Resources.txt",
    "InfoCards.txt",
    "MiscText.txt",
    "NameResources.txt",
    "EquipResources.txt",
    "OfferBribeResources.txt",
    "MiscTextInfo2.txt",
];

const SECTIONS: [&str; 14] = [
    "voice",
    "empathy",
    "formation",
    "pilot",
    "npc",
    "faction",
    "ship_class",
    "loot",
    "generic_script",
    "rank",
    "news",
    "mbase",
    "system",
    "vignette",
];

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

fn main() {
    let arguments: Vec<String> = std::env::args().collect();
    if arguments.len() != 4 && arguments.len() != 5 {
        eprintln!(
            "usage: game-a8-check <data folder> <exe folder> <output folder> [<sections|all>]"
        );
        std::process::exit(2);
    }
    let (data, exe, output) = (&arguments[1], &arguments[2], &arguments[3]);
    let sections = arguments
        .get(4)
        .cloned()
        .unwrap_or_else(|| "all".to_string());
    let wanted = |name: &str| {
        sections == "all"
            || sections
                .split(',')
                .any(|item| item.eq_ignore_ascii_case(name))
    };
    Log::set_max_severity(LogSeverity::Fatal);
    DataFolder::open(data);
    let engine = SceneEngine::new();
    engine.add_component(Rc::new(ServerRenderManager {
        bounds: MeshBoundsComponent::new(),
    }));
    EngineHost::set_engine(engine);
    for name in TABLES {
        TextLibrary::add_module(&format!("Text\\{name}"));
    }
    load(&FileSystem::join(exe, "Liberty.ini"));
    load_content();

    let census = CensusWriter::create(&FileSystem::join(output, "census.txt"))
        .expect("cannot create the census");
    let chosen: Vec<&str> = SECTIONS
        .iter()
        .copied()
        .filter(|name| wanted(name))
        .collect();
    ContentCensus::write_sections(&census, &chosen);
    census.close();

    let mut out = String::new();
    extra::dump(&mut out, &wanted);
    FileSystem::write_all_bytes(&FileSystem::join(output, "extra.txt"), out.as_bytes())
        .expect("cannot write the dump");
}

fn load_content() {
    ContentModule::load();
    ContentData::load();
    GenericScripts::load(Some("scripts\\gcs\\genericScripts.ini"));
    BaseInfo::load_all();
    SystemInfo::load_all();
    SystemPaths::initialize();
}

fn load(file: &str) {
    let mut ini = IniReader::new();
    if !ini.open(file) {
        panic!("cannot open {file}");
    }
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
            } else if ini.is_value("asteroids") {
                Archetype::load_asteroids(&DataFolder::path(&value), None);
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
            } else if ini.is_value("PetalDB") {
                PetalDatabase::load(Some(&value));
            } else if ini.is_value("Groups") {
                Reputation::startup(&DataFolder::path(&value));
            } else if ini.is_value("explosions") {
                Archetype::load_simples(&DataFolder::path(&value), false, None);
            } else if ini.is_value("fuses") {
                FuseDatabaseBase::add_fuse_ini_file(Some(&DataFolder::path(&value)));
            } else if ini.is_value("WeaponModDB") {
                WeaponModifierDatabase::load(&DataFolder::path(&value));
            } else if ini.is_value("NewCharDB") {
                let path = DataFolder::path(&value);
                NewCharacterOptions::with_the_database(|database| database.borrow().clone())
                    .load(&path);
            } else if ini.is_value("RtcSlider") {
                RtcSlider::load(&DataFolder::path(&value));
            }
        }
    }
}
