#[derive(Clone, Copy, Default, PartialEq, Eq, Hash)]
pub struct KeyModifiers {
    pub shift: bool,
    pub control: bool,
    pub alt: bool,
}

impl KeyModifiers {
    pub fn new(shift: bool, control: bool, alt: bool) -> Self {
        Self {
            shift,
            control,
            alt,
        }
    }
    pub fn shift(&self) -> bool {
        self.shift
    }
    pub fn set_shift(&mut self, value: bool) {
        self.shift = value;
    }
    pub fn control(&self) -> bool {
        self.control
    }
    pub fn set_control(&mut self, value: bool) {
        self.control = value;
    }
    pub fn alt(&self) -> bool {
        self.alt
    }
    pub fn set_alt(&mut self, value: bool) {
        self.alt = value;
    }
    pub fn includes(&self, other: KeyModifiers) -> bool {
        (self.shift || !other.shift) && (self.control || !other.control) && (self.alt || !other.alt)
    }
    pub fn census_value(&self) -> u32 {
        (if self.shift { 0x01 } else { 0 })
            + (if self.control { 0x04 } else { 0 })
            + (if self.alt { 0x10 } else { 0 })
    }
}
