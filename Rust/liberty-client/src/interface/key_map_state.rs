use crate::interface::KeyModifiers;
use liberty_platform::VirtualKey;
use std::any::Any;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct KeyMapStateBase {
    pub this: Weak<Self>,
    pub key: Cell<VirtualKey>,
    pub modifiers: Cell<KeyModifiers>,
    pub from_keyboard: Cell<bool>,
    pub character: Cell<u16>,
    pub down: Cell<bool>,
    pub repeat: Cell<bool>,
    pub double_click: Cell<bool>,
}

impl KeyMapStateBase {
    pub fn new() -> Self {
        Self {
            this: Weak::new(),
            key: Cell::new(Default::default()),
            modifiers: Cell::new(Default::default()),
            from_keyboard: Cell::new(Default::default()),
            character: Cell::new(Default::default()),
            down: Cell::new(Default::default()),
            repeat: Cell::new(Default::default()),
            double_click: Cell::new(Default::default()),
        }
    }
    pub fn new_rc() -> Rc<Self> {
        Rc::new_cyclic(|this| {
            let mut value = Self::new();
            value.this = this.clone();
            value
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

pub trait KeyMapState: Any {
    fn key_map_state_base(&self) -> &KeyMapStateBase;
    fn key_map_state_rc(&self) -> Rc<dyn KeyMapState>;
    fn copy_from(&self, other: &Rc<dyn KeyMapState>) {
        let base = self.key_map_state_base();
        let other = other.key_map_state_base();
        base.key.set(other.key.get());
        base.modifiers.set(other.modifiers.get());
        base.from_keyboard.set(other.from_keyboard.get());
        base.character.set(other.character.get());
        base.down.set(other.down.get());
        base.repeat.set(other.repeat.get());
        base.double_click.set(other.double_click.get());
    }
    fn zero(&self) {
        let base = self.key_map_state_base();
        base.key.set(VirtualKey::None);
        base.modifiers.set(KeyModifiers::default());
        base.from_keyboard.set(false);
        base.character.set(0);
        base.down.set(false);
        base.repeat.set(false);
        base.double_click.set(false);
    }
}

impl KeyMapState for KeyMapStateBase {
    fn key_map_state_base(&self) -> &KeyMapStateBase {
        self
    }
    fn key_map_state_rc(&self) -> Rc<dyn KeyMapState> {
        self.rc()
    }
}
