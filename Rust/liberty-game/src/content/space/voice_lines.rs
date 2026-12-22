use crate::common::CensusScope;
use crate::common::CensusWriter;
use crate::common::ObjectId;
use crate::common::StringId;
use crate::content::ContentModule;
use crate::content::space::VoiceLineLength;
use crate::server::GameApi;
use crate::server::space::CommSpeaker;
use crate::server::space::SpaceObjects;
use liberty_files::ini::IniReader;
use liberty_platform::ListSort;
use std::rc::Rc;

pub struct VoiceLines;

impl VoiceLines {
    pub fn send_npc_comm(
        sender: ObjectId,
        receiver: ObjectId,
        lines: &[u32],
        speaker: CommSpeaker,
        text: StringId,
        delay: f32,
        global: bool,
    ) {
        SpaceObjects::send_comm(sender, receiver, speaker, lines, text, delay, global);
    }
    pub fn get_length(voice: u32, line: u32) -> f32 {
        let key = VoiceLineLength::new(voice, line, 0.0);
        let module = ContentModule::current();
        let voice_lines = module.voice_lines.borrow();
        let mut low = 0usize;
        let mut high = voice_lines.len();
        while low < high {
            let middle = low + (high - low) / 2;
            if Self::voice_line_less(voice_lines[middle], key) {
                low = middle + 1;
            } else {
                high = middle;
            }
        }
        if low != voice_lines.len()
            && voice_lines[low].line == line
            && voice_lines[low].voice == voice
        {
            return voice_lines[low].length;
        }
        -1.0
    }
    pub fn load_lengths(ini: &mut IniReader) {
        let mut voice: u32 = 0;
        while ini.read_header() {
            if ini.is_header("Voice") {
                while ini.read_value() {
                    if ini.is_value("nickname") {
                        GameApi::get_voice_id(&mut voice, Some(&ini.value()));
                    }
                }
            } else if ini.is_header("Sound") {
                let mut line: u32 = 0;
                let mut duration: f64 = -1.0;
                while ini.read_value() {
                    if ini.is_value("msg") {
                        line = GameApi::get_nickname_id(Some(&ini.value()));
                    } else if ini.is_value("duration") {
                        duration = ini.get_float(0) as f64;
                    }
                }
                if duration != -1.0 {
                    ContentModule::current()
                        .voice_lines
                        .borrow_mut()
                        .push(VoiceLineLength::new(voice, line, duration as f32));
                }
            }
        }
        ListSort::sort_as_visual_cpp(
            &mut ContentModule::current().voice_lines.borrow_mut(),
            |first, second| Self::voice_line_less(*first, *second),
        );
    }
    pub fn census(census: &Rc<CensusWriter>) {
        let voice_lines = ContentModule::current().voice_lines.borrow().clone();
        let _scope = CensusScope::new(census.clone(), "voice_line");
        census.integer(Some("count"), voice_lines.len() as i64);
        for (voice_line_index, voice_line) in voice_lines.iter().enumerate() {
            let _element =
                CensusScope::new(census.clone(), &format!("[{}]", voice_line_index as u32));
            census.hex(Some("voice"), voice_line.voice);
            census.hex(Some("line"), voice_line.line);
            census.real(Some("length"), voice_line.length);
        }
    }
    pub fn voice_line_less(first: VoiceLineLength, second: VoiceLineLength) -> bool {
        if first.voice != second.voice {
            return first.voice < second.voice;
        }
        first.line < second.line
    }
}
