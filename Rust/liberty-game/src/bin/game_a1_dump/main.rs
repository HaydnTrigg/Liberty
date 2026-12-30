mod archetypes;
mod characters;
mod rich_text;
mod universe;
mod world;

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
use liberty_game::common::CommonCensus;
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
use liberty_game::server::StateGraphs;
use liberty_platform::Log;
use liberty_platform::LogSeverity;
use std::rc::Rc;

pub const TABLES: [&str; 7] = [
    "Resources.txt",
    "InfoCards.txt",
    "MiscText.txt",
    "NameResources.txt",
    "EquipResources.txt",
    "OfferBribeResources.txt",
    "MiscTextInfo2.txt",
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
    liberty_game::common::Side::Server.run(run);
}

fn run() {
    let arguments: Vec<String> = std::env::args().collect();
    if arguments.len() != 4 && arguments.len() != 6 {
        eprintln!(
            "usage: liberty-game-a1-dump <data folder> <exe folder> <output folder> [<load keys|all> <sections|all>]"
        );
        std::process::exit(2);
    }
    let (data, exe, output) = (&arguments[1], &arguments[2], &arguments[3]);
    let keys = arguments
        .get(4)
        .cloned()
        .unwrap_or_else(|| "all".to_string());
    let sections = arguments
        .get(5)
        .cloned()
        .unwrap_or_else(|| "all".to_string());
    let wanted = |list: &str, name: &str| {
        list == "all" || list.split(',').any(|item| item.eq_ignore_ascii_case(name))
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

    let mut out = String::new();
    if wanted(&sections, "rich_text") {
        rich_text::dump_before_load(&mut out);
    }
    load(&FileSystem::join(exe, "Liberty.ini"), &|key| {
        wanted(&keys, key)
    });
    if wanted(&keys, "state_graphs") {
        let file = StateGraphs::with_state_graph_file(|cell| cell.borrow().clone());
        StateGraphs::load_state_graphs(file.as_deref());
    }

    let census = CensusWriter::create(&FileSystem::join(output, "census.txt"))
        .expect("cannot create the census");
    if wanted(&sections, "archetypes") {
        CommonCensus::write_archetypes(&census);
    }
    if wanted(&sections, "loadouts") {
        CommonCensus::write_loadouts(&census);
    }
    if wanted(&sections, "explosions") {
        CommonCensus::write_explosions(&census);
    }
    if wanted(&sections, "goods") {
        CommonCensus::write_goods(&census);
    }
    if wanted(&sections, "universe") {
        CommonCensus::write_universe(&census);
    }
    if wanted(&sections, "bases") {
        CommonCensus::write_bases(&census);
    }
    if wanted(&sections, "reputation") {
        CommonCensus::write_reputation(&census);
    }
    if wanted(&sections, "costumes") {
        CommonCensus::write_costumes(&census);
    }
    if wanted(&sections, "newchars") {
        CommonCensus::write_new_characters(&census);
    }
    if wanted(&sections, "petals") {
        CommonCensus::write_petals(&census);
    }
    if wanted(&sections, "weaponmods") {
        CommonCensus::write_weapon_modifiers_and_constants(&census);
    }
    if wanted(&sections, "state_graphs") {
        CommonCensus::write_state_graphs(&census);
    }
    census.close();

    if wanted(&sections, "world") {
        world::dump(&mut out);
    }
    if wanted(&sections, "archetypes_extra") {
        archetypes::dump(&mut out);
    }
    if wanted(&sections, "universe_extra") {
        universe::dump(&mut out);
    }
    if wanted(&sections, "rich_text") {
        rich_text::dump(&mut out);
    }
    if wanted(&sections, "characters_extra") {
        characters::dump(&mut out);
    }
    FileSystem::write_all_bytes(&FileSystem::join(output, "extra.txt"), out.as_bytes())
        .expect("cannot write the dump");
}

fn load(file: &str, wanted: &dyn Fn(&str) -> bool) {
    let mut ini = IniReader::new();
    if !ini.open(file) {
        panic!("cannot open {file}");
    }
    while ini.read_header() {
        if !ini.is_header("Data") {
            continue;
        }
        while ini.read_value() {
            if !wanted(ini.name()) {
                continue;
            }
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
