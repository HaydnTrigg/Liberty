use crate::interface::Key;
use crate::interface::KeyMap;
use crate::interface::KeyMapState;
use crate::interface::UserCommand;
use liberty_files::ini::IniReader;
use liberty_game::common::StringId;
use liberty_platform::FloatConversion;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct KeyCommand {
    pub this: Weak<Self>,
    pub id: Cell<UserCommand>,
    pub ids_name: Cell<StringId>,
    pub ids_info: Cell<StringId>,
    pub on_key_down: Cell<bool>,
    pub on_key_up: Cell<bool>,
    pub on_repeat: Cell<bool>,
    pub ignores_modifiers: Cell<bool>,
    pub keys: RefCell<Vec<Rc<Key>>>,
}

impl KeyCommand {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            id: Cell::new(Default::default()),
            ids_name: Cell::new(Default::default()),
            ids_info: Cell::new(Default::default()),
            on_key_down: Cell::new(true),
            on_key_up: Cell::new(Default::default()),
            on_repeat: Cell::new(Default::default()),
            ignores_modifiers: Cell::new(Default::default()),
            keys: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn is_valid(&self) -> bool {
        self.id.get() != UserCommand::None
    }
    pub fn r#match(&self, key: &Rc<Key>, event: &Rc<dyn KeyMapState>) -> bool {
        let event = event.key_map_state_base();
        if !(if event.down.get() {
            self.on_key_down.get()
        } else {
            self.on_key_up.get()
        }) {
            return false;
        }
        if event.repeat.get() && !self.on_repeat.get() {
            return false;
        }
        if self.ignores_modifiers.get() {
            return true;
        }
        key.modifiers.get() == event.modifiers.get()
    }
    pub fn read(&self, reader: &mut IniReader) -> bool {
        self.id.set(UserCommand::None);
        while reader.read_value() {
            if reader.is_value("nickname") {
                self.id.set(KeyMap::find_event(Some(&reader.value())));
                if self.id.get() == UserCommand::None {
                    return false;
                }
            } else if reader.is_value("ids_name") {
                self.ids_name.set(StringId(
                    FloatConversion::float_to_int(reader.get_float(0)) as u32
                ));
            } else if reader.is_value("ids_info") {
                self.ids_info.set(StringId(
                    FloatConversion::float_to_int(reader.get_float(0)) as u32
                ));
            } else if reader.is_value("state") {
                self.on_key_down.set(false);
                self.on_key_up.set(false);
                self.on_repeat.set(false);
                self.ignores_modifiers.set(false);
                let mut value_index = 0;
                while !reader.is_empty(value_index) {
                    let value = reader.get_string(value_index);
                    if eq_ignore_case(&value, "keydown") {
                        self.on_key_down.set(true);
                    } else if eq_ignore_case(&value, "keyup") {
                        self.on_key_up.set(true);
                    } else if eq_ignore_case(&value, "repeat") {
                        self.on_repeat.set(true);
                    } else if eq_ignore_case(&value, "shift_ignore") {
                        self.ignores_modifiers.set(true);
                    }
                    value_index += 1;
                }
                if !(self.on_key_down.get()
                    || self.on_key_up.get()
                    || self.on_repeat.get()
                    || self.ignores_modifiers.get())
                {
                    self.on_key_down.set(true);
                }
            } else if reader.is_value("key") {
                let key = Key::new();
                if key.read(reader) {
                    self.keys.borrow_mut().push(key);
                }
            }
        }
        self.is_valid()
    }
}
