mod archetypes;
mod engine;
mod text;

use liberty_files::DataFolder;
use liberty_files::file_systems::FileSystem;
use liberty_files::ini::IniReader;
use liberty_platform::Log;
use liberty_platform::LogSeverity;

pub struct Setup {
    pub exe: String,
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

type Section = fn(&Setup, &mut String);

const SECTIONS: [(&str, Section); 3] = [
    ("archetypes", archetypes::dump),
    ("text", text::dump),
    ("engine", engine::dump),
];

fn main() {
    let arguments: Vec<String> = std::env::args().collect();
    if arguments.len() != 4 && arguments.len() != 5 {
        eprintln!(
            "usage: client-c1-check <data folder> <exe folder> <output folder> [<sections|all>]"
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
    let setup = Setup {
        exe: exe.clone(),
        output: output.clone(),
        data: read_data(&FileSystem::join(exe, "Liberty.ini")),
    };
    for (name, dump) in SECTIONS {
        if !wanted(name) {
            continue;
        }
        let mut out = String::new();
        dump(&setup, &mut out);
        FileSystem::write_all_bytes(&setup.path(&format!("{name}.txt")), out.as_bytes())
            .expect("cannot write the dump");
    }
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
