use liberty_files::DataFolder;
use liberty_files::utf::UtfArchive;
use liberty_platform::Log;

pub struct DataFiles;

impl DataFiles {
    pub fn read(name: Option<&str>, content: &mut String) -> bool {
        let bytes = DataFolder::read_all_bytes(name.unwrap_or(""));
        *content = match &bytes {
            Some(bytes) => bytes.iter().map(|&byte| byte as char).collect(),
            None => String::new(),
        };
        bytes.is_some()
    }
    pub fn read_text_lines(content: &str, size: i32) -> Vec<String> {
        const CARRIAGE_RETURN: u16 = 0x0D;
        const LINE_FEED: u16 = 0x0A;
        const END_OF_TEXT: u16 = 0x1A;
        let content: Vec<u16> = content.encode_utf16().collect();
        let mut all: Vec<u16> = Vec::with_capacity(content.len());
        for index in 0..content.len() {
            let character = content[index];
            if character == END_OF_TEXT {
                break;
            }
            if character == CARRIAGE_RETURN
                && index + 1 < content.len()
                && content[index + 1] == LINE_FEED
            {
                continue;
            }
            all.push(character);
        }
        let mut lines = Vec::new();
        let mut start = 0usize;
        while start < all.len() {
            let mut end = match all[start..].iter().position(|&unit| unit == LINE_FEED) {
                Some(offset) => start + offset + 1,
                None => all.len(),
            };
            if end as i64 - start as i64 > size as i64 - 1 {
                end = (start as i64 + size as i64 - 1) as usize;
            }
            lines.push(String::from_utf16_lossy(&all[start..end]));
            start = end;
        }
        lines
    }
    pub fn open_archive(path: Option<&str>) -> Option<UtfArchive> {
        let archive = DataFolder::open_archive(path.unwrap_or(""));
        if archive.is_none() && path.is_some_and(|path| !path.is_empty()) {
            Log::error(&format!("Could not load file {}", path.unwrap_or("")));
        }
        archive
    }
}
