use crate::Text;
use crate::common::GamePaths;
use crate::common::StringId;
use crate::common::TextConversions;
use crate::server::Saves;
use crate::server::SessionSettings;
use crate::server::players::ListKind;
use liberty_files::file_systems::FileSystem;
use liberty_files::ini::Numbers;
use std::cell::RefCell;

thread_local! {
    static PLAYER_FILES_CRC_TABLE: RefCell<Vec<u32>> = RefCell::new(Default::default());
}

pub struct PlayerFiles;

impl PlayerFiles {
    pub const ACCOUNTS_FOLDER: &str = "Accts";
    pub const ACCOUNTS_FOLDER_MULTIPLAYER: &str = "Accts\\MultiPlayer";
    pub const CRC_WIDTH: i32 = 31;
    pub const CRC_POLYNOMIAL: u32 = 32773;
    pub const CRC_TOP_BIT: u32 = 1073741824;
    pub const CRC_MASK: u32 = 2147483647;
    pub fn with_crc_table<R>(f: impl FnOnce(&RefCell<Vec<u32>>) -> R) -> R {
        PLAYER_FILES_CRC_TABLE.with(f)
    }
    const TAG_SIZE: i32 = 4;
    const END_OF_FILE_BYTE: u8 = 26;
    pub const SAVE_GAME_KEY: &str =
        "Genesis - In the beginning Yahweh created the heavens and the earth.";
    pub const RESTART_NAME: &str = "Restart";
    pub const FREEPLAY_NAME: &str = "Freeplay";
    pub const AUTOSAVE_NAME: &str = "AutoSave";
    pub const FILE_EXTENSION: &str = "fl";
    pub const AUTOSAVE_STRING_ID: StringId = StringId(1628);
    pub const NAME_KEY: &str = "AKL!8167fGBA0712";
    pub fn start_name(story: bool) -> &'static str {
        if story {
            Self::RESTART_NAME
        } else {
            Self::FREEPLAY_NAME
        }
    }
    pub fn reflect(value: u32, count: i32) -> u32 {
        let mut value = value;
        let mut bits = value;
        for bit_index in 0..count {
            let bit = 1u32 << (count - 1 - bit_index);
            if (bits & 1) != 0 {
                value |= bit;
            } else {
                value &= !bit;
            }
            bits >>= 1;
        }
        value
    }
    pub fn make_crc_table() -> Vec<u32> {
        let mut table = vec![0u32; 256];
        for index in 0..256u32 {
            let mut value = Self::reflect(index, 8) << (Self::CRC_WIDTH - 8);
            for _ in 0..8 {
                value = if (value & Self::CRC_TOP_BIT) != 0 {
                    (value << 1) ^ Self::CRC_POLYNOMIAL
                } else {
                    value << 1
                };
            }
            table[index as usize] = Self::reflect(value, Self::CRC_WIDTH) & Self::CRC_MASK;
        }
        table
    }
    pub fn name_checksum(data: &[u8]) -> u32 {
        Self::with_crc_table(|cell| {
            if cell.borrow().is_empty() {
                *cell.borrow_mut() = Self::make_crc_table();
            }
            let table = cell.borrow();
            let mut crc = 0u32;
            for &value in data {
                crc = (crc >> 8) ^ table[((crc & 0xFF) ^ value as u32) as usize];
            }
            (crc & Self::CRC_MASK).swap_bytes()
        })
    }
    pub fn scramble_mask(key: &str) -> u16 {
        Self::name_checksum(&Text::to_utf16(key)) as u16
    }
    pub fn make_path(
        directory: Option<&str>,
        name: Option<&str>,
        extension: Option<&str>,
    ) -> String {
        let file = match extension {
            Some(extension) => format!("{}.{}", name.unwrap_or(""), extension),
            None => name.unwrap_or("").to_string(),
        };
        FileSystem::join(directory.unwrap_or(""), &file)
    }
    pub fn list_folder(
        folder: Option<&str>,
        name: Option<&str>,
        extension: Option<&str>,
        kind: ListKind,
    ) -> Vec<String> {
        let mut names = Vec::new();
        let search = Self::make_path(folder, name, extension);
        let Some(directory) = directory_name(&search) else {
            return names;
        };
        if !FileSystem::directory_exists(&directory) {
            return names;
        }
        let entries = FileSystem::enumerate_file_system_entries(&directory, &file_name(&search))
            .unwrap_or_default();
        for entry in entries {
            let found_name = file_name(&entry);
            let is_folder = FileSystem::directory_exists(&entry);
            if kind == ListKind::All
                || (!found_name.starts_with('.') && is_folder == (kind == ListKind::Folders))
            {
                names.push(found_name);
            }
        }
        names
    }
    pub fn ascii_lower(text: &str) -> String {
        text.chars()
            .map(|character| {
                if character.is_ascii_uppercase() {
                    character.to_ascii_lowercase()
                } else {
                    character
                }
            })
            .collect()
    }
    pub fn delete_file(path: &str) {
        let _ = FileSystem::delete_file(path);
    }
    pub fn get_accounts_path() -> String {
        let mut user_data = String::new();
        GamePaths::get_user_data_path(&mut user_data);
        Self::make_path(
            Some(&user_data),
            Some(if SessionSettings::current().saves == Saves::Accounts {
                Self::ACCOUNTS_FOLDER_MULTIPLAYER
            } else {
                Self::ACCOUNTS_FOLDER
            }),
            None,
        )
    }
    pub fn encode_name(name: &str) -> String {
        let lower = Self::ascii_lower(name);
        let checksum = Self::name_checksum(&Text::to_utf16(&lower));
        format!(
            "{:02x}-{:08x}",
            lower.encode_utf16().count() as u32,
            checksum
        )
    }
    pub fn read_save_game(path: &str) -> Option<Vec<u8>> {
        let mut bytes = FileSystem::read_all_bytes(path).ok()?;
        let magic = &bytes[..bytes.len().min(Self::TAG_SIZE as usize)];
        if magic == b"FLS1" {
            let mut text = bytes[Self::TAG_SIZE as usize..].to_vec();
            let key = Self::SAVE_GAME_KEY.as_bytes();
            for (byte_index, byte) in text.iter_mut().enumerate() {
                let index = byte_index as i32;
                *byte ^= (index.wrapping_add(key[(index & 3) as usize] as i32) | 0x80) as u8;
            }
            return Some(text);
        }
        if magic == b"FLSG" {
            return None;
        }
        Some(Self::text_mode_bytes(&mut bytes))
    }
    pub fn get_account_path(account: &str) -> String {
        let accounts = Self::get_accounts_path();
        if SessionSettings::current().saves == Saves::Accounts {
            Self::make_path(Some(&accounts), Some(&Self::encode_name(account)), None)
        } else {
            Self::make_path(Some(&accounts), Some(account), None)
        }
    }
    pub fn get_character_file(folder: &str, character: &str) -> String {
        Self::make_path(
            Some(folder),
            Some(&Self::encode_name(character)),
            Some(Self::FILE_EXTENSION),
        )
    }
    pub fn scramble(text: &str, key: &str) -> String {
        let mask = Self::scramble_mask(key);
        let units: Vec<u16> = text.encode_utf16().map(|unit| unit ^ mask).collect();
        String::from_utf16_lossy(&units)
    }
    pub fn unscramble(scrambled: &str, key: &str) -> String {
        Self::scramble(scrambled, key)
    }
    pub fn read_account_name_file(file: &str) -> Option<String> {
        let bytes = FileSystem::read_all_bytes(file).ok()?;
        Some(Self::unscramble(&Text::from_utf16(&bytes), Self::NAME_KEY))
    }
    pub fn save_number(value: f64) -> String {
        Numbers::format_g(value)
    }
    pub fn text_to_hex(text: &str) -> String {
        let mut hex = String::new();
        TextConversions::to_hex(text, &mut hex);
        hex
    }
    pub fn hex_to_text(hex: &str) -> String {
        let mut buffer = String::new();
        TextConversions::from_hex(hex, &mut buffer);
        buffer
    }
    pub fn text_mode_bytes(bytes: &mut [u8]) -> Vec<u8> {
        let end = bytes
            .iter()
            .position(|&byte| byte == Self::END_OF_FILE_BYTE)
            .unwrap_or(bytes.len());
        let mut text = Vec::with_capacity(end);
        for byte_index in 0..end {
            if bytes[byte_index] != b'\r' || byte_index + 1 >= end || bytes[byte_index + 1] != b'\n'
            {
                text.push(bytes[byte_index]);
            }
        }
        text
    }
}

fn is_separator(byte: u8) -> bool {
    byte == b'\\' || byte == b'/'
}

fn root_length(path: &str) -> usize {
    let bytes = path.as_bytes();
    if bytes.len() >= 2 && bytes[1] == b':' && bytes[0].is_ascii_alphabetic() {
        return if bytes.len() > 2 && is_separator(bytes[2]) {
            3
        } else {
            2
        };
    }
    if !bytes.is_empty() && is_separator(bytes[0]) {
        if bytes.len() >= 2 && is_separator(bytes[1]) {
            let mut index = 2;
            let mut separators = 0;
            while index < bytes.len() {
                if is_separator(bytes[index]) {
                    separators += 1;
                    if separators == 2 {
                        return index + 1;
                    }
                }
                index += 1;
            }
            return bytes.len();
        }
        return 1;
    }
    0
}

pub(crate) fn directory_name(path: &str) -> Option<String> {
    if path.is_empty() {
        return None;
    }
    let bytes = path.as_bytes();
    let root = root_length(path);
    let mut end = bytes.len();
    if end <= root {
        return None;
    }
    while end > root {
        end -= 1;
        if is_separator(bytes[end]) {
            break;
        }
    }
    while end > root && is_separator(bytes[end - 1]) {
        end -= 1;
    }
    Some(path[..end].to_string())
}

pub(crate) fn file_name(path: &str) -> String {
    let bytes = path.as_bytes();
    let root = root_length(path);
    let mut index = bytes.len();
    while index > 0 {
        index -= 1;
        if index < root || is_separator(bytes[index]) {
            return path[index + 1..].to_string();
        }
    }
    path.to_string()
}

pub(crate) fn exe_folder() -> String {
    liberty_platform::Host::base_directory()
        .to_string_lossy()
        .into_owned()
}
