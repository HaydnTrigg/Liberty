use crate::common::Gender;
use crate::common::Posture;
use crate::content::ContentData;
use crate::content::ContentModule;
use crate::content::ScriptSegment;
use crate::game_random::GameRandom;
use crate::server::GameApi;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::cell::RefCell;
use std::collections::BTreeMap;

thread_local! {
    static GENERIC_SCRIPTS_SCRIPT_SEGMENT_NAMES: RefCell<Vec<Option<String>>> = RefCell::new(initial_script_segment_names());
}

fn initial_script_segment_names() -> Vec<Option<String>> {
    [
        "FIDGET", "A01aG", "A02aG", "A02cG", "A02dG", "A02eB", "A03aG", "A04aG", "C01aR", "D01aN",
        "D01bG", "D01cG", "D01dG", "D01fG", "D01fGm", "D01hG", "D01kG", "D01kGm", "D02aP",
        "D02aPm", "D02bP", "D02dP", "D02eP", "D03aN", "D04aG", "D04bB", "D05aP", "D05bP", "D06aG",
        "D07aG", "D07bG", "F01aB", "F01bB", "F01dG", "F01eG", "F01fG", "F01jG", "F02aP", "F03aR",
        "F03bR", "F03cR", "F03dR", "F04aG", "F04dG", "F04fG", "F04gP", "F05aG", "F05bG", "F05cG",
        "F06aP", "F07aP", "F07bP", "F07cP", "F08dR", "F08bR", "F08cR", "F09bP", "F10aR", "F10bR",
        "F10bRm", "W01cG", "W01bB", "W02aF", "W03bB", "W04bP", "W04cP",
    ]
    .iter()
    .map(|name| Some(name.to_string()))
    .collect()
}

pub struct GenericScripts;

impl GenericScripts {
    pub const GENDER_COUNT: i32 = 2;
    pub const POSTURE_COUNT: i32 = 2;
    pub fn with_script_segment_names<R>(f: impl FnOnce(&RefCell<Vec<Option<String>>>) -> R) -> R {
        GENERIC_SCRIPTS_SCRIPT_SEGMENT_NAMES.with(f)
    }
    pub fn clear() {
        let module = ContentModule::current();
        let mut scripts = module.generic_scripts.borrow_mut();
        for segment in 0..ScriptSegment::Count.0 {
            for gender in 0..GenericScripts::GENDER_COUNT {
                for posture in 0..GenericScripts::POSTURE_COUNT {
                    scripts[segment as usize][gender as usize][posture as usize].clear();
                }
            }
        }
    }
    pub fn load(file: Option<&str>) {
        let mut ini = IniReader::new();
        if !ContentData::open_ini(file, &mut ini) {
            return;
        }

        while ini.read_header() {
            if !ini.is_header("GenericScripts") {
                continue;
            }

            let mut gender = GenericScripts::GENDER_COUNT;
            let mut posture = GenericScripts::POSTURE_COUNT;
            let mut segment = ScriptSegment::Count;

            while ini.read_value() {
                if ini.is_value("set_gender") {
                    gender = if !eq_ignore_case(&ini.value(), "male") {
                        1
                    } else {
                        0
                    };
                } else if ini.is_value("set_posture") {
                    posture = if !eq_ignore_case(&ini.value(), "stand") {
                        1
                    } else {
                        0
                    };
                } else if ini.is_value("set_segment") {
                    segment = GenericScripts::find_script_segment(Some(&ini.value()));
                } else if ini.is_value("script")
                    && gender < GenericScripts::GENDER_COUNT
                    && posture < GenericScripts::POSTURE_COUNT
                    && segment.0 < ScriptSegment::Count.0
                {
                    ContentModule::current().generic_scripts.borrow_mut()[segment.0 as usize]
                        [gender as usize][posture as usize]
                        .push(ini.value());
                }
            }
        }
    }
    pub fn get_posture(gender: Gender, posture: Posture) -> Option<String> {
        GenericScripts::get(ScriptSegment::Fidget, gender, posture, 0)
    }
    pub fn get(
        segment: ScriptSegment,
        gender: Gender,
        posture: Posture,
        voice: u32,
    ) -> Option<String> {
        let module = ContentModule::current();
        let mut scripts = module.generic_scripts.borrow()[segment.0 as usize]
            [if gender != Gender::Male { 1 } else { 0 }]
            [if posture != Posture::Stand { 1 } else { 0 }]
        .clone();
        if let Some(excluded) = module.gcs_exclusions.borrow().get(&voice) {
            scripts.retain(|script| !GenericScripts::is_excluded(script, excluded));
        }

        let index = GameRandom::element_index(&scripts);
        if index >= 0 {
            Some(scripts[index as usize].clone())
        } else {
            None
        }
    }
    pub fn load_gcs_exclusions(file: Option<&str>) {
        let module = ContentModule::current();
        module.gcs_exclusions.borrow_mut().clear();

        let mut ini = IniReader::new();
        if !ContentData::open_ini(file, &mut ini) {
            return;
        }

        while ini.read_header() {
            if !ini.is_header("GCS_Exclusions") {
                continue;
            }

            let mut exclusions: Option<u32> = None;
            while ini.read_value() {
                if ini.is_value("voice") {
                    let mut voice = 0;
                    GameApi::get_voice_id(&mut voice, Some(&ini.value()));
                    module.gcs_exclusions.borrow_mut().entry(voice).or_default();
                    exclusions = Some(voice);
                } else if ini.is_value("script")
                    && let Some(voice) = exclusions
                {
                    module
                        .gcs_exclusions
                        .borrow_mut()
                        .get_mut(&voice)
                        .expect("exclusions")
                        .push(ini.value());
                }
            }
        }
    }
    pub fn census(segment: i32, gender: i32, posture: i32) -> Vec<String> {
        ContentModule::current().generic_scripts.borrow()[segment as usize][gender as usize]
            [posture as usize]
            .clone()
    }
    pub fn census_gcs_exclusions() -> BTreeMap<u32, Vec<String>> {
        ContentModule::current().gcs_exclusions.borrow().clone()
    }
    pub fn find_script_segment(name: Option<&str>) -> ScriptSegment {
        GenericScripts::with_script_segment_names(|names| {
            let names = names.borrow();
            for segment_index in 0..ScriptSegment::Count.0 {
                if let (Some(segment_name), Some(name)) =
                    (names[segment_index as usize].as_deref(), name)
                    && eq_ignore_case(segment_name, name)
                {
                    return ScriptSegment(segment_index);
                }
            }
            ScriptSegment::Count
        })
    }
    pub fn is_excluded(script: &str, excluded: &[String]) -> bool {
        for exclusion in excluded {
            if eq_ignore_case(script, exclusion) {
                return true;
            }
        }
        false
    }
}
