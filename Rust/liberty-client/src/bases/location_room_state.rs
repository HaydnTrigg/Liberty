use crate::bases::MirrorDatabase;
use liberty_game::common::AmbientScriptProperties;
use liberty_game::common::CharacterProperties;
use liberty_game::common::ScriptBehavior;
use std::rc::Rc;
use std::rc::Weak;

pub struct LocationRoomState {
    pub this: Weak<Self>,
    pub characters: Rc<MirrorDatabase<CharacterProperties>>,
    pub behaviors: Rc<MirrorDatabase<ScriptBehavior>>,
    pub ambients: Rc<MirrorDatabase<AmbientScriptProperties>>,
}

impl LocationRoomState {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            characters: MirrorDatabase::new(),
            behaviors: MirrorDatabase::new(),
            ambients: MirrorDatabase::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
