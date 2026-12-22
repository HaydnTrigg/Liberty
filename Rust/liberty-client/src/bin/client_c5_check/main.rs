#[path = "../client_c4_check/extras.rs"]
mod extras;
mod hud;
#[path = "../client_c4_check/more.rs"]
mod more;
#[path = "../client_c4_check/parts.rs"]
mod parts;
#[path = "../client_c4_check/scenarios.rs"]
mod scenarios;
mod scenery;
#[path = "../client_c2_check/window_dump.rs"]
mod window_dump;
#[path = "../client_c4_check/world.rs"]
mod world;

use liberty_files::DataFolder;
use liberty_files::file_systems::FileSystem;
use liberty_files::ini::IniReader;
use liberty_platform::Log;
use liberty_platform::LogSeverity;
pub use world::{f, v};

pub struct Setup {
    pub exe: String,
    pub systems: String,
    pub output: String,
    pub data: Vec<(String, String)>,
}

impl Setup {
    pub fn values(&self, key: &str) -> Vec<String> {
        self.data
            .iter()
            .filter(|(name, _)| name.eq_ignore_ascii_case(key))
            .map(|(_, value)| value.clone())
            .collect()
    }
    pub fn path(&self, name: &str) -> String {
        FileSystem::join(&self.output, name)
    }
}

fn main() {
    let arguments: Vec<String> = std::env::args().collect();
    if arguments.len() != 4 && arguments.len() != 5 {
        eprintln!(
            "usage: client-c5-check <data folder> <exe folder> <output folder> [scenery|hud<scenario>|<client-c4-check scenario>]"
        );
        std::process::exit(2);
    }
    let (data, exe, output) = (&arguments[1], &arguments[2], &arguments[3]);
    let section = arguments
        .get(4)
        .cloned()
        .unwrap_or_else(|| "scenery".to_string());
    Log::set_max_severity(LogSeverity::Fatal);
    DataFolder::open(data);
    let systems = std::env::var("C5_SYSTEMS").unwrap_or_default();
    let setup = Setup {
        exe: exe.clone(),
        systems,
        output: output.clone(),
        data: read_data(&FileSystem::join(exe, "Liberty.ini")),
    };
    let mut out = String::new();
    if section == "scenery" {
        scenery::dump(&setup, &mut out);
    } else if section.starts_with("hud") {
        hud::run(&setup, &section, &mut out);
    } else {
        world::dump(&setup, &section);
        out = world::take_output();
    }
    FileSystem::write_all_bytes(&setup.path(&format!("{section}.txt")), out.as_bytes())
        .expect("cannot write the dump");
    std::process::exit(0);
}

fn read_data(file: &str) -> Vec<(String, String)> {
    let mut values = Vec::new();
    let mut ini = IniReader::new();
    if !ini.open(file) {
        return values;
    }
    while ini.read_header() {
        if !ini.is_header("Data") {
            continue;
        }
        while ini.read_value() {
            values.push((ini.name().to_string(), ini.value()));
        }
    }
    ini.close();
    values
}
