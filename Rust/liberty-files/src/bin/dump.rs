use std::fmt::Write as _;

use liberty_files::DataFolder;
use liberty_files::file_systems::FileSystem;
use liberty_files::ini::IniReader;
use liberty_files::profile::ProfileFile;
use liberty_files::text::TextLibrary;
use liberty_files::utf::{UtfArchive, UtfEntry};
use liberty_platform::{Log, LogSeverity};

const TABLES: [&str; 7] = [
    "Resources.txt",
    "InfoCards.txt",
    "MiscText.txt",
    "NameResources.txt",
    "EquipResources.txt",
    "OfferBribeResources.txt",
    "MiscTextInfo2.txt",
];

fn main() {
    let arguments: Vec<String> = std::env::args().collect();
    if arguments.len() != 4 {
        eprintln!("usage: liberty-files-dump <data folder> <exe folder> <output>");
        std::process::exit(2);
    }
    let (data, exe, output) = (&arguments[1], &arguments[2], &arguments[3]);
    let mut out = String::new();
    Log::set_max_severity(LogSeverity::Fatal);

    DataFolder::open(data);
    let root = DataFolder::root();
    let mut files = Vec::new();
    collect(&root, "", &mut files);
    files.sort();
    for relative in &files {
        let path = DataFolder::path(relative);
        let lower = relative.to_ascii_lowercase();
        if lower.ends_with(".ini") || lower.ends_with(".thn") {
            dump_text(&mut out, relative, &path);
        }
        if lower.ends_with(".ini") {
            dump_ini(&mut out, relative, &path);
        } else if let Some(archive) = UtfArchive::open(&path) {
            let _ = writeln!(out, "UTF {}", escape(relative));
            dump_utf(&mut out, &archive.root(), &archive.root(), "", 1);
        }
    }

    for name in ["dacom.ini", "Liberty.ini"] {
        let path = FileSystem::join(exe, name);
        dump_ini(&mut out, name, &path);
        dump_profile(&mut out, name, &path);
    }

    for name in TABLES {
        TextLibrary::add_module(&format!("Text\\{name}"));
    }
    for (module, name) in TABLES.iter().enumerate() {
        let _ = writeln!(out, "TEXT {name}");
        for id in 0..=u16::MAX as u32 {
            let ids = (module as u32) << 16 | id;
            if let Some(text) = TextLibrary::try_find_string(ids) {
                let _ = writeln!(out, "S {id} {}", escape(&text));
            }
            if let Some(text) = TextLibrary::try_find_infocard(ids) {
                let _ = writeln!(out, "H {id} {}", escape(&text));
            }
        }
    }

    if let Err(error) = std::fs::write(output, out) {
        eprintln!("{output}: {error}");
        std::process::exit(1);
    }
}

fn collect(folder: &str, prefix: &str, files: &mut Vec<String>) {
    for entry in FileSystem::enumerate_file_system_entries(folder, "*").unwrap_or_default() {
        let name = entry
            .rsplit(['\\', '/'])
            .next()
            .unwrap_or(&entry)
            .to_string();
        let relative = if prefix.is_empty() {
            name
        } else {
            format!("{prefix}\\{name}")
        };
        if FileSystem::directory_exists(&entry) {
            collect(&entry, &relative, files);
        } else {
            files.push(relative);
        }
    }
}

fn dump_ini(out: &mut String, relative: &str, path: &str) {
    let mut ini = IniReader::new();
    let opened = ini.open(path);
    let _ = writeln!(out, "INI {} {}", escape(relative), opened as i32);
    if opened {
        dump_reader(out, &mut ini);
    }
}

fn dump_text(out: &mut String, relative: &str, path: &str) {
    let Ok(bytes) = FileSystem::read_all_bytes(path) else {
        return;
    };
    let mut ini = IniReader::new();
    let opened = ini.open_text(&bytes);
    let _ = writeln!(out, "RAW {} {}", escape(relative), opened as i32);
    if opened {
        dump_reader(out, &mut ini);
    }
    let mut ini = IniReader::new();
    if !ini.open(path) {
        return;
    }
    let mut text = String::new();
    while ini.read_value() {
        let _ = writeln!(text, "{} = {}", ini.name(), ini.value());
    }
    while ini.read_header() {
        let _ = writeln!(text, "[{}]", ini.header());
        while ini.read_value() {
            let _ = writeln!(text, "{} = {}", ini.name(), ini.value());
        }
    }
    let bytes: Vec<u8> = text
        .chars()
        .map(|character| character as u32 as u8)
        .collect();
    let mut ini = IniReader::new();
    let opened = ini.open_text(&bytes);
    let _ = writeln!(out, "REWRITTEN {} {}", escape(relative), opened as i32);
    if opened {
        dump_reader(out, &mut ini);
    }
}

fn dump_reader(out: &mut String, ini: &mut IniReader) {
    dump_values(out, ini);
    while ini.read_header() {
        let _ = writeln!(out, "[{}] {}", escape(ini.header()), ini.is_end() as i32);
        dump_values(out, ini);
    }
    let _ = writeln!(out, "END {}", ini.is_end() as i32);
}

fn dump_values(out: &mut String, ini: &mut IniReader) {
    while ini.read_value() {
        let _ = writeln!(
            out,
            "{} = {} ({}) {}",
            escape(ini.name()),
            escape(&ini.value()),
            ini.parameter_count(),
            ini.is_end() as i32
        );
        for index in 0..ini.parameter_count() {
            let _ = writeln!(
                out,
                "  {index} s={} i={} f={:08X} b={} e={}",
                escape(&ini.get_string(index)),
                ini.get_int(index),
                ini.get_float(index).to_bits(),
                ini.get_bool(index) as i32,
                ini.is_empty(index) as i32
            );
        }
    }
}

fn dump_utf(out: &mut String, root: &UtfEntry, directory: &UtfEntry, path: &str, depth: usize) {
    for entry in directory.children() {
        let name = entry.name();
        let full = format!("{path}\\{name}");
        let found = root.child(&full).map_or(-1, |found| found.offset());
        let indent = " ".repeat(depth * 2);
        if entry.is_directory() {
            let _ = writeln!(
                out,
                "{indent}{} a={:X} find={found}",
                escape(&name),
                entry.attributes()
            );
            dump_utf(out, root, &entry, &full, depth + 1);
            continue;
        }
        let mut data = vec![0u8; entry.size() as usize];
        let read = entry.read(&mut data, 0);
        let _ = writeln!(
            out,
            "{indent}{} a={:X} size={} read={read} hash={:016X} find={found}",
            escape(&name),
            entry.attributes(),
            entry.size(),
            fnv(&data)
        );
        if let Some(nested) = entry.open_directory() {
            let _ = writeln!(out, "{indent}  NESTED");
            dump_utf(out, &nested, &nested, "", depth + 2);
        }
    }
}

fn dump_profile(out: &mut String, name: &str, path: &str) {
    let opened = ProfileFile::open_dacom(path);
    let _ = writeln!(out, "PROFILE {name} {}", opened as i32);
    let Ok(bytes) = FileSystem::read_all_bytes(path) else {
        return;
    };
    let text: String = bytes.iter().map(|&byte| byte as char).collect();
    let dacom = ProfileFile::dacom();
    for line in text.split('\n') {
        let line = line.trim_matches([' ', '\t', '\r']);
        if !line.starts_with('[') {
            continue;
        }
        let Some(end) = line.find(']') else {
            continue;
        };
        let section_name = &line[1..end];
        let section = dacom.section(section_name);
        let _ = writeln!(out, "[{}] {}", escape(section_name), section.lines().len());
        for line in section.lines() {
            let _ = writeln!(out, "  {}", escape(line));
            let Some(equals) = line.find('=') else {
                continue;
            };
            let key = line[..equals].trim_matches([' ', '\t']);
            if key.is_empty() {
                continue;
            }
            let value = section.get_value(key);
            let _ = writeln!(
                out,
                "  > {} v={} u={} b={} f={:08X}",
                escape(key),
                value.as_deref().map_or("<null>".to_string(), escape),
                section.get_unsigned(key, 7),
                section.get_bool(key, true) as i32,
                section.get_float(key, 0.5).to_bits()
            );
        }
    }
}

fn fnv(data: &[u8]) -> u64 {
    let mut hash: u64 = 0xCBF29CE484222325;
    for &byte in data {
        hash ^= byte as u64;
        hash = hash.wrapping_mul(0x100000001B3);
    }
    hash
}

fn escape(text: &str) -> String {
    let mut escaped = String::with_capacity(text.len());
    for unit in text.encode_utf16() {
        match unit {
            0x5C => escaped.push_str("\\\\"),
            0x20..=0x7E => escaped.push(unit as u8 as char),
            _ => {
                let _ = write!(escaped, "\\u{unit:04X}");
            }
        }
    }
    escaped
}
