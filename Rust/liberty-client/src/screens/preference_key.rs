use crate::interface::KeyBinding;
use crate::interface::UserCommand;
use crate::screens::BoundKeys;
use liberty_game::common::StringId;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct PreferenceKey {
    pub this: Weak<Self>,
    pub first_key: Rc<KeyBinding>,
    pub second_key: Rc<KeyBinding>,
    pub name_ids: Cell<StringId>,
    pub description_ids: Cell<StringId>,
    pub command_id: Cell<UserCommand>,
    pub bound_keys: Cell<BoundKeys>,
    pub changeable: Cell<bool>,
}

impl PreferenceKey {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            first_key: KeyBinding::new(),
            second_key: KeyBinding::new(),
            name_ids: Cell::new(StringId::None),
            description_ids: Cell::new(StringId::None),
            command_id: Cell::new(UserCommand::None),
            bound_keys: Cell::new(BoundKeys::default()),
            changeable: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<PreferenceKey> {
        let copy = Self::new();
        copy.copy_from(&self.rc());
        copy
    }
    pub fn copy_from(&self, other: &Rc<PreferenceKey>) {
        self.first_key.key.set(other.first_key.key.get());
        self.first_key
            .modifiers
            .set(other.first_key.modifiers.get());
        self.second_key.key.set(other.second_key.key.get());
        self.second_key
            .modifiers
            .set(other.second_key.modifiers.get());
        self.name_ids.set(other.name_ids.get());
        self.description_ids.set(other.description_ids.get());
        self.command_id.set(other.command_id.get());
        self.bound_keys.set(other.bound_keys.get());
        self.changeable.set(other.changeable.get());
    }
}
