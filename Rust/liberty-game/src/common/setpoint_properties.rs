use crate::common::Occupancy;
use crate::common::Posture;
use liberty_files::ini::Numbers;
use liberty_platform::Log;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct SetpointProperties {
    pub this: Weak<Self>,
    pub valid: Cell<bool>,
    pub special: Cell<bool>,
    pub occupancy: Cell<Occupancy>,
    pub role: RefCell<String>,
    pub zone: Cell<i32>,
    pub segment: RefCell<String>,
    pub posture: Cell<Posture>,
}

fn try_parse_int(text: &str) -> Option<i32> {
    let trimmed = text.trim_start_matches(|character: char| {
        character == ' ' || ('\u{9}'..='\u{d}').contains(&character)
    });
    let (negative, digits) = match trimmed.as_bytes().first() {
        Some(b'-') => (true, &trimmed[1..]),
        Some(b'+') => (false, &trimmed[1..]),
        _ => (false, trimmed),
    };
    if digits.is_empty() || !digits.bytes().all(|byte| byte.is_ascii_digit()) {
        return None;
    }
    let mut value: i64 = 0;
    for byte in digits.bytes() {
        value = value * 10 + (byte - b'0') as i64;
        if value > i32::MAX as i64 + 1 {
            return None;
        }
    }
    let value = if negative { -value } else { value };
    i32::try_from(value).ok()
}

impl SetpointProperties {
    pub fn new() -> Rc<Self> {
        let properties = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            ..Default::default()
        });
        properties.clear();
        properties
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn clear(&self) {
        self.valid.set(false);
        self.special.set(false);
        self.occupancy.set(Occupancy::None);
        *self.role.borrow_mut() = String::new();
        self.zone.set(-1);
        *self.segment.borrow_mut() = String::new();
        self.posture.set(Posture::None);
    }
    pub fn set_segment(&self, text: &str) {
        let units: Vec<u16> = text.encode_utf16().collect();
        let truncated = if units.len() > 15 {
            String::from_utf16_lossy(&units[..15])
        } else {
            text.to_string()
        };
        *self.segment.borrow_mut() = truncated.to_uppercase();
    }
    pub fn extract_from_name(&self, name: &str) {
        let lower = name.to_lowercase();
        let parts: Vec<&str> = lower.split('/').filter(|part| !part.is_empty()).collect();
        let part = |index: usize| parts.get(index).copied();
        let prefix = part(0);
        let occupancy_part = part(1);
        let role_part = part(2);
        let zone_part = part(3);
        let segment_part = part(4);
        let posture_part = part(5).unwrap_or("");

        if !matches!(prefix, Some("zs") | Some("zg")) {
            self.valid.set(false);
            return;
        }
        let (Some(occupancy_part), Some(role_part), Some(zone_part), Some(segment_part)) =
            (occupancy_part, role_part, zone_part, segment_part)
        else {
            Log::error(&format!(
                "setpoint name {name} does not match naming convention"
            ));
            self.valid.set(false);
            return;
        };

        self.valid.set(true);
        self.special.set(prefix == Some("zs"));
        match occupancy_part {
            "pc" => self.occupancy.set(Occupancy::Player),
            "npc" => self.occupancy.set(Occupancy::Npc),
            "none" => self.occupancy.set(Occupancy::None),
            "rpc" => self.occupancy.set(Occupancy::OtherPlayer),
            _ => Log::error(&format!(
                "setpoint character type {occupancy_part} (of {name}) is not pc, npc, none, or rpc"
            )),
        }
        *self.role.borrow_mut() = role_part.to_string();
        match try_parse_int(zone_part) {
            Some(zone) => self.zone.set(zone),
            None => {
                self.zone.set(Numbers::parse_clamped_int(zone_part));
                Log::error(&format!(
                    "setpoint zone number {zone_part} (of {name}) is not a number"
                ));
            }
        }
        self.set_segment(segment_part);
        match posture_part {
            "stand" => self.posture.set(Posture::Stand),
            "sitlow" => self.posture.set(Posture::SitLow),
            "sithigh" => self.posture.set(Posture::SitHigh),
            _ => {
                if !self.special.get() {
                    Log::error(&format!(
                        "invalid posture {posture_part} in setpoint marker {name} - if this is a special relocation marker, mark it with Zs"
                    ));
                }
                self.posture.set(Posture::Special);
            }
        }
    }
    pub fn required_combined_name(&self) -> String {
        self.combine_to_name()
            .expect("The properties are not those of a setpoint name.")
    }
    pub fn combine_to_name(&self) -> Option<String> {
        if !self.valid.get() {
            return None;
        }

        let mut name = String::from(if self.special.get() { "Zs/" } else { "Zg/" });
        match self.occupancy.get() {
            Occupancy::Player => name.push_str("pc/"),
            Occupancy::OtherPlayer => name.push_str("rpc/"),
            Occupancy::Npc => name.push_str("npc/"),
            _ => Log::error("Invalid occupancy value for setpoint"),
        }
        name.push_str(&self.role.borrow());
        name.push('/');
        let zone = self.zone.get();
        if zone < 0 {
            name.push_str(&format!("{zone}"));
        } else {
            name.push_str(&format!("{zone:02}"));
        }
        name.push('/');
        name.push_str(&self.segment.borrow());
        name.push('/');
        match self.posture.get() {
            Posture::Stand => name.push_str("stand"),
            Posture::SitLow => name.push_str("sitlow"),
            Posture::SitHigh => name.push_str("sithigh"),
            Posture::Special => name.push_str("special"),
            _ => Log::error("Invalid posture value for setpoint"),
        }
        Some(name)
    }
}
