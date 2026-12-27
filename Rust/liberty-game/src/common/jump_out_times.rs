use crate::common::IdString;
use crate::common::NicknameId;
use liberty_files::ini::IniReader;
use std::cell::RefCell;
use std::collections::HashMap;

thread_local! {
    static JUMP_OUT_TIMES: RefCell<HashMap<u32, f32>> = RefCell::new(HashMap::new());
}

pub struct JumpOutTimes;

impl JumpOutTimes {
    pub const DEFAULT_EFFECT: &str = "jump_effect_default";
    pub fn load(file_name: &str) {
        let mut ini = IniReader::new();
        if !ini.open(file_name) {
            return;
        }
        while ini.read_header() {
            if !ini.is_header("JumpGateEffect") {
                continue;
            }
            let mut nickname = 0;
            let mut time = 0.0;
            while ini.read_value() {
                if ini.is_value("nickname") {
                    nickname = NicknameId::create(Some(&ini.value()));
                } else if ini.is_value("jump_out_time") {
                    time = ini.get_float(0);
                }
            }
            JUMP_OUT_TIMES.with(|times| times.borrow_mut().insert(nickname, time));
        }
    }
    pub fn free() {
        JUMP_OUT_TIMES.with(|times| times.borrow_mut().clear());
    }
    pub fn get(effect: IdString) -> f32 {
        JUMP_OUT_TIMES.with(|times| times.borrow().get(&effect.id).copied().unwrap_or(0.0))
    }
}
