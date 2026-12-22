use liberty_game::common::IdString;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct JumpShipEffectDescriptor {
    pub this: Weak<Self>,
    pub jump_out_effect: Cell<IdString>,
    pub jump_in_effect: Cell<IdString>,
    pub jump_done_effect_player: Cell<IdString>,
    pub jump_done_effect_nonplayer: Cell<IdString>,
}

impl JumpShipEffectDescriptor {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            jump_out_effect: Cell::new(Default::default()),
            jump_in_effect: Cell::new(Default::default()),
            jump_done_effect_player: Cell::new(Default::default()),
            jump_done_effect_nonplayer: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
