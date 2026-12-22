use liberty_files::file_systems::FileSystem;
use liberty_platform::Log;
use liberty_platform::UserFolder;
use liberty_platform::UserFolders;
use liberty_platform::eq_ignore_case;
use liberty_platform::starts_with_ignore_case;
use std::io;

#[derive(Clone, PartialEq, Eq, Debug)]
pub enum RegistryValue {
    String(String),
    DWord(i32),
    Binary(Vec<u8>),
}

struct RegistryEntry {
    path: String,
    values: Vec<(String, RegistryValue)>,
}

pub struct RegistryStore;

impl RegistryStore {
    pub const CURRENT_USER: &str = "HKEY_CURRENT_USER";
    pub const LOCAL_MACHINE: &str = "HKEY_LOCAL_MACHINE";
    const FILE_NAME: &str = "Registry.ini";
    pub fn open_key(path: &str) -> bool {
        if !path.contains('\\') {
            return true;
        }
        Self::read().is_ok_and(|entries| find(&entries, path).is_some())
    }
    pub fn create_key(path: &str) -> bool {
        Self::open_key(path)
            || Self::change(|entries| {
                add(entries, path);
            })
    }
    pub fn delete_key(path: &str) -> io::Result<bool> {
        let mut entries = Self::read()?;
        let Some(index) = find(&entries, path) else {
            return Ok(false);
        };
        let children = format!("{path}\\");
        if entries
            .iter()
            .any(|entry| starts_with_ignore_case(&entry.path, &children))
        {
            return Err(io::Error::other(
                "Registry key has subkeys and recursive removes are not supported by this method.",
            ));
        }
        entries.remove(index);
        Self::write(&entries)?;
        Ok(true)
    }
    pub fn get_value(path: &str, name: &str) -> Option<RegistryValue> {
        let entries = Self::read().ok()?;
        let entry = &entries[find(&entries, path)?];
        entry
            .values
            .iter()
            .find(|(value_name, _)| eq_ignore_case(value_name, name))
            .map(|(_, value)| value.clone())
    }
    pub fn set_value(path: &str, name: &str, value: RegistryValue) {
        Self::change(|entries| {
            let index = add(entries, path);
            let values = &mut entries[index].values;
            match values
                .iter_mut()
                .find(|(value_name, _)| eq_ignore_case(value_name, name))
            {
                Some((_, old_value)) => *old_value = value,
                None => values.push((name.to_string(), value)),
            }
        });
    }
    fn change(change: impl FnOnce(&mut Vec<RegistryEntry>)) -> bool {
        let result = Self::read().and_then(|mut entries| {
            change(&mut entries);
            Self::write(&entries)
        });
        if let Err(error) = &result {
            Log::error(&format!(
                "{} could not be changed: {error}",
                Self::FILE_NAME
            ));
        }
        result.is_ok()
    }
    fn folder() -> io::Result<String> {
        UserFolders::get(UserFolder::LocalData)
            .ok_or_else(|| io::Error::other("There is no local data folder."))
    }
    fn read() -> io::Result<Vec<RegistryEntry>> {
        let path = FileSystem::join(&Self::folder()?, Self::FILE_NAME);
        if !FileSystem::file_exists(&path) {
            return Ok(Vec::new());
        }
        Ok(parse(&String::from_utf8_lossy(
            &FileSystem::read_all_bytes(&path)?,
        )))
    }
    fn write(entries: &[RegistryEntry]) -> io::Result<()> {
        let folder = Self::folder()?;
        FileSystem::create_directory(&folder)?;
        FileSystem::replace_all_bytes(
            &FileSystem::join(&folder, Self::FILE_NAME),
            format(entries).as_bytes(),
        )
    }
}

fn find(entries: &[RegistryEntry], path: &str) -> Option<usize> {
    entries
        .iter()
        .position(|entry| eq_ignore_case(&entry.path, path))
}

fn add(entries: &mut Vec<RegistryEntry>, path: &str) -> usize {
    let parents = path
        .match_indices('\\')
        .skip(1)
        .map(|(end, _)| &path[..end]);
    for key in parents.chain([path]) {
        if find(entries, key).is_none() {
            entries.push(RegistryEntry {
                path: key.to_string(),
                values: Vec::new(),
            });
        }
    }
    find(entries, path).unwrap_or_default()
}

fn format(entries: &[RegistryEntry]) -> String {
    let mut text = String::new();
    for entry in entries {
        if !text.is_empty() {
            text.push('\n');
        }
        text.push_str(&format!("[{}]\n", entry.path));
        for (name, value) in &entry.values {
            text.push_str(&escape(name));
            text.push('=');
            text.push_str(&match value {
                RegistryValue::String(value) => format!("sz:{}", escape(value)),
                RegistryValue::DWord(value) => format!("dword:{value:08x}"),
                RegistryValue::Binary(value) => format!(
                    "hex:{}",
                    value
                        .iter()
                        .map(|byte| format!("{byte:02x}"))
                        .collect::<String>()
                ),
            });
            text.push('\n');
        }
    }
    text
}

fn parse(text: &str) -> Vec<RegistryEntry> {
    let mut entries: Vec<RegistryEntry> = Vec::new();
    for line in text.trim_start_matches('\u{feff}').split('\n') {
        let line = line.strip_suffix('\r').unwrap_or(line);
        if let Some(path) = line
            .strip_prefix('[')
            .and_then(|line| line.strip_suffix(']'))
        {
            entries.push(RegistryEntry {
                path: path.to_string(),
                values: Vec::new(),
            });
        } else if let Some(entry) = entries.last_mut()
            && let Some((name, value)) = line.split_once('=')
            && let Some(value) = parse_value(value)
        {
            entry.values.push((unescape(name), value));
        }
    }
    entries
}

fn parse_value(text: &str) -> Option<RegistryValue> {
    let (kind, value) = text.split_once(':')?;
    match kind {
        "sz" => Some(RegistryValue::String(unescape(value))),
        "dword" => u32::from_str_radix(value, 16)
            .ok()
            .map(|value| RegistryValue::DWord(value as i32)),
        "hex" if value.is_ascii() && value.len().is_multiple_of(2) => (0..value.len())
            .step_by(2)
            .map(|index| u8::from_str_radix(&value[index..index + 2], 16).ok())
            .collect::<Option<Vec<u8>>>()
            .map(RegistryValue::Binary),
        _ => None,
    }
}

fn escape(text: &str) -> String {
    let mut escaped = String::new();
    for character in text.chars() {
        match character {
            '\\' => escaped.push_str("\\\\"),
            '\n' => escaped.push_str("\\n"),
            '\r' => escaped.push_str("\\r"),
            '=' => escaped.push_str("\\e"),
            '[' => escaped.push_str("\\b"),
            _ => escaped.push(character),
        }
    }
    escaped
}

fn unescape(text: &str) -> String {
    let mut unescaped = String::new();
    let mut characters = text.chars();
    while let Some(character) = characters.next() {
        unescaped.push(match character {
            '\\' => match characters.next() {
                Some('n') => '\n',
                Some('r') => '\r',
                Some('e') => '=',
                Some('b') => '[',
                Some(other) => other,
                None => '\\',
            },
            _ => character,
        });
    }
    unescaped
}
