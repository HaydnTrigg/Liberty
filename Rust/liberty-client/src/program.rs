#[cfg(not(target_arch = "wasm32"))]
use crate::ClientEntry;
use crate::ClientMainApplicationHandler;
use crate::bases::HotspotMouseLocalHandler;
use crate::screens::ChatChatHandler;
pub struct Program;

impl Program {
    #[cfg(not(target_arch = "wasm32"))]
    pub fn run(command_line: Option<&str>) -> i32 {
        let command_line = command_line.map_or_else(
            || Self::skip_program_name(&Self::command_line()),
            str::to_string,
        );
        let pipeline = pollster::block_on(ClientEntry::create_pipeline());
        if ClientEntry::start(&command_line, pipeline) {
            while ClientEntry::frame() {}
        }
        ClientEntry::stop()
    }
    #[cfg(not(target_arch = "wasm32"))]
    fn command_line() -> String {
        let quote = |word: String| {
            if word.is_empty() || word.contains([' ', '\t']) {
                format!("\"{word}\"")
            } else {
                word
            }
        };
        std::env::args_os()
            .map(|word| quote(word.to_string_lossy().into_owned()))
            .collect::<Vec<_>>()
            .join(" ")
    }
    pub fn register_event_handlers() {
        ClientMainApplicationHandler::new();
        ChatChatHandler::new();
        HotspotMouseLocalHandler::new();
    }
    pub fn skip_program_name(line: &str) -> String {
        let units: Vec<u16> = line.encode_utf16().collect();
        let blank = |unit: u16| unit == b' ' as u16 || unit == b'\t' as u16;
        let mut position = 0usize;
        let mut quoted = false;
        while position < units.len() && (quoted || !blank(units[position])) {
            if units[position] == b'"' as u16 {
                quoted = !quoted;
            }
            position += 1;
        }
        while position < units.len() && blank(units[position]) {
            position += 1;
        }
        String::from_utf16_lossy(&units[position..])
    }
}
