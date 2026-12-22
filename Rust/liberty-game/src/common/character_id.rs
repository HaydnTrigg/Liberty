use liberty_files::text::AsciiLowerCaseComparer;
use liberty_platform::latin1_bytes;
use std::hash::Hash;
use std::hash::Hasher;

#[derive(Clone, Default)]
pub struct CharacterId {
    file_name: Option<String>,
}

impl CharacterId {
    pub const MAX_FILE_NAME_LENGTH: i32 = 511;
    pub fn new() -> Self {
        Self {
            file_name: Some(String::new()),
        }
    }
    pub fn new_name(name: Option<&str>) -> Self {
        let text: String = latin1_bytes(name.unwrap_or(""))
            .iter()
            .map(|&byte| byte as char)
            .collect();
        let text = match text.find('\0') {
            Some(end) => text[..end].to_string(),
            None => text,
        };
        let file_name = if text.chars().count() > CharacterId::MAX_FILE_NAME_LENGTH as usize {
            text.chars()
                .take(CharacterId::MAX_FILE_NAME_LENGTH as usize)
                .collect()
        } else {
            text
        };
        Self {
            file_name: Some(file_name),
        }
    }
    pub fn from_bytes(bytes: &[u8]) -> CharacterId {
        let text: String = bytes.iter().map(|&byte| byte as char).collect();
        CharacterId::new_name(Some(&text))
    }
    pub fn file_name(&self) -> String {
        self.file_name.clone().unwrap_or_default()
    }
    pub fn get_bytes(&self) -> Vec<u8> {
        latin1_bytes(&self.file_name())
    }
    pub fn is_valid(&self) -> bool {
        !self.file_name().is_empty()
    }
    pub fn invalidate(&mut self) {
        self.file_name = Some(String::new());
    }
    pub fn compare_to(&self, other: &CharacterId) -> i32 {
        AsciiLowerCaseComparer::compare(&self.file_name(), &other.file_name())
    }
}

impl PartialEq for CharacterId {
    fn eq(&self, other: &Self) -> bool {
        AsciiLowerCaseComparer::equals(&self.file_name(), &other.file_name())
    }
}

impl Eq for CharacterId {}

impl Hash for CharacterId {
    fn hash<H: Hasher>(&self, state: &mut H) {
        AsciiLowerCaseComparer::hash(&self.file_name(), state);
    }
}
