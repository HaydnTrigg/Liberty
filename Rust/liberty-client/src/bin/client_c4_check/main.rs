mod extras;
mod more;
mod parts;
mod scenarios;
mod world;

use liberty_files::DataFolder;
use liberty_files::file_systems::FileSystem;
use liberty_files::ini::IniReader;
use liberty_platform::Log;
use liberty_platform::LogSeverity;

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
}

fn main() {
    let arguments: Vec<String> = std::env::args().collect();
    if arguments.len() != 6 {
        eprintln!(
            "usage: client-c4-check <data folder> <exe folder> <systems folder> <output folder> <section>"
        );
        std::process::exit(2);
    }
    let section = arguments[5].clone();
    Log::set_max_severity(LogSeverity::Fatal);
    DataFolder::open(&arguments[1]);
    let setup = Setup {
        exe: arguments[2].clone(),
        systems: arguments[3].clone(),
        output: arguments[4].clone(),
        data: read_data(&FileSystem::join(&arguments[2], "Liberty.ini")),
    };
    let result = std::panic::catch_unwind(std::panic::AssertUnwindSafe(|| {
        world::dump(&setup, &section)
    }));
    FileSystem::write_all_bytes(
        &FileSystem::join(&setup.output, &format!("{section}.txt")),
        world::take_output().as_bytes(),
    )
    .expect("cannot write the dump");
    std::process::exit(if result.is_ok() { 0 } else { 1 });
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
