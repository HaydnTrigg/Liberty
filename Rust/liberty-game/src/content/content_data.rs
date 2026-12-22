use crate::content::ContentModule;
use crate::content::Formation;
use crate::content::LootProperties;
use crate::content::NpcShipArchetype;
use crate::content::PhantomLoot;
use crate::content::ShipClasses;
use crate::content::VoiceProperties;
use crate::content::bases::BaseInfo;
use crate::content::bases::GenericScripts;
use crate::content::bases::News;
use crate::content::personalities::Pilots;
use crate::content::players::ContentPlayerStats;
use crate::content::random_missions::Empathy;
use crate::content::random_missions::FactionProperties;
use crate::content::random_missions::MissionDifficulty;
use crate::content::space::VoiceLines;
use crate::content::systems::SystemInfo;
use liberty_files::DataFolder;
use liberty_files::file_systems::FileSystem;
use liberty_files::ini::IniReader;
use std::cell::RefCell;

thread_local! {
    static CONTENT_DATA_PILOT_FILES: RefCell<Vec<String>> = RefCell::new(vec!["missions\\pilots_population.ini".to_string(), "missions\\pilots_story.ini".to_string()]);
    static CONTENT_DATA_NPC_SHIP_FILES: RefCell<Vec<String>> = RefCell::new(vec!["missions\\npcships.ini".to_string(), "missions\\npcships_test.ini".to_string()]);
}

pub struct ContentData;

impl ContentData {
    pub fn with_pilot_files<R>(f: impl FnOnce(&RefCell<Vec<String>>) -> R) -> R {
        CONTENT_DATA_PILOT_FILES.with(f)
    }
    pub fn with_npc_ship_files<R>(f: impl FnOnce(&RefCell<Vec<String>>) -> R) -> R {
        CONTENT_DATA_NPC_SHIP_FILES.with(f)
    }
    pub fn load() {
        Self::read_ini("audio\\voices_space_male.ini", &mut Self::read_voices);
        Self::read_ini("audio\\voices_space_female.ini", &mut Self::read_voices);
        Self::read_ini("audio\\voices_recognizable.ini", &mut Self::read_voices);

        Empathy::load(Some("missions\\empathy.ini"));

        Self::read_ini("missions\\voice_properties.ini", &mut VoiceProperties::load);
        Self::read_ini("missions\\formations.ini", &mut Self::read_formations);
        let pilot_files = Self::with_pilot_files(|files| files.borrow().clone());
        for file in &pilot_files {
            Self::read_ini(file, &mut Self::read_pilots);
        }
        let npc_ship_files = Self::with_npc_ship_files(|files| files.borrow().clone());
        for file in &npc_ship_files {
            Self::read_ini(file, &mut Self::read_npc_ship_archetypes);
        }
        Self::read_ini("missions\\faction_prop.ini", &mut FactionProperties::load);
        Self::read_ini(
            "equipment\\commodities_per_faction.ini",
            &mut FactionProperties::load_goods,
        );
        Self::read_ini("missions\\shipclasses.ini", &mut ShipClasses::load);
        Self::read_ini("ships\\shiparch.ini", &mut ShipClasses::load_properties);
        Self::read_ini("missions\\lootprops.ini", &mut Self::read_loot);

        GenericScripts::load_gcs_exclusions(Some("scripts\\GCS\\GCSExcl.ini"));

        Self::read_ini(
            "missions\\PTough.ini",
            &mut ContentPlayerStats::read_toughness_scale,
        );
        Self::read_ini(
            "missions\\RankDiff.ini",
            &mut MissionDifficulty::load_rank_difficulties,
        );
        Self::read_ini("missions\\news.ini", &mut News::load);
    }
    pub fn clear() {
        MissionDifficulty::clear_rank_difficulties();
        BaseInfo::clear_all();
        SystemInfo::clear_all();
        ShipClasses::clear();
        Empathy::clear();
        FactionProperties::clear();
        NpcShipArchetype::clear_all();
        Pilots::clear();
        Formation::clear_all();
    }
    fn read_ini(file: &str, reader: &mut dyn FnMut(&mut IniReader)) {
        let mut ini = IniReader::new();
        Self::open_ini(Some(file), &mut ini);
        reader(&mut ini);
        ini.close();
    }
    fn read_voices(ini: &mut IniReader) {
        VoiceLines::load_lengths(ini);
        ini.reset();
        VoiceProperties::load(ini);
    }
    fn read_formations(ini: &mut IniReader) {
        while ini.read_header() {
            if ini.is_header("Formation") {
                Formation::read(ini);
            }
        }
    }
    fn read_pilots(ini: &mut IniReader) {
        Pilots::load(ini);
    }
    fn read_npc_ship_archetypes(ini: &mut IniReader) {
        NpcShipArchetype::load_all(ini, &ContentModule::current().npc_ship_archetypes);
    }
    fn read_loot(ini: &mut IniReader) {
        LootProperties::read_all(ini);
        ini.reset();
        PhantomLoot::read_all(ini);
    }
    pub fn open_ini(file: Option<&str>, ini: &mut IniReader) -> bool {
        ini.open(&FileSystem::join(&DataFolder::root(), file.unwrap_or("")))
    }
}
