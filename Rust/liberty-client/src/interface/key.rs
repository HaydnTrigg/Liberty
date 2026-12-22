use crate::interface::KeyMap;
use crate::interface::KeyModifiers;
use liberty_files::ini::IniReader;
use liberty_files::ini::Numbers;
use liberty_platform::Log;
use liberty_platform::VirtualKey;
use liberty_platform::starts_with_ignore_case;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct Key {
    pub this: Weak<Self>,
    pub code: Cell<VirtualKey>,
    pub modifiers: Cell<KeyModifiers>,
}

impl Key {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            code: Cell::new(Default::default()),
            modifiers: Cell::new(Default::default()),
        })
    }
    pub fn new_key_modifiers(key: VirtualKey, modifiers: KeyModifiers) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            code: Cell::new(key),
            modifiers: Cell::new(modifiers),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn equal(&self, other: &Rc<Key>) -> bool {
        self.code.get() == other.code.get() && self.modifiers.get() == other.modifiers.get()
    }
    pub fn copy_from(&self, other: &Rc<Key>) {
        self.code.set(other.code.get());
        self.modifiers.set(other.modifiers.get());
    }
    pub fn read(&self, reader: &mut IniReader) -> bool {
        self.code.set(VirtualKey::None);
        self.modifiers.set(KeyModifiers::default());

        let value = reader.get_string(0);
        if value.starts_with('"') {
            self.code.set(
                value
                    .encode_utf16()
                    .nth(1)
                    .map_or(VirtualKey::None, |character| {
                        VirtualKey(character as i8 as i32)
                    }),
            );
        } else if value.starts_with('0') {
            self.code.set(VirtualKey(
                Numbers::parse_clamped_hexadecimal(&value, false) as i32,
            ));
        } else {
            let code = VirtualKey(Numbers::parse_clamped_int(&value));
            if code < KeyMap::KEY_WHEEL || code.0 >= 256 {
                Log::error(&format!("invalid KeyMap key value ({value})"));
                return false;
            }
            self.code.set(code);
        }

        let mut value_index = 1;
        while !reader.is_empty(value_index) {
            let value = reader.get_string(value_index);
            if value.is_empty() {
                break;
            }
            let mut modifiers = self.modifiers.get();
            if starts_with_ignore_case(&value, "shift") {
                modifiers.shift = true;
            } else if starts_with_ignore_case(&value, "control") {
                modifiers.control = true;
            } else if starts_with_ignore_case(&value, "alt") {
                modifiers.alt = true;
            } else {
                return false;
            }
            self.modifiers.set(modifiers);
            value_index += 1;
        }
        true
    }
}
