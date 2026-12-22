use crate::common::Rgb;
use crate::flight::JumpGateGlowDescriptor;
use liberty_game::common::IdString;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct JumpGateEffectDescriptor {
    pub this: Weak<Self>,
    pub nickname: Cell<IdString>,
    pub glows: Vec<Rc<JumpGateGlowDescriptor>>,
    pub glow_count: Cell<i32>,
    pub jump_out_time: Cell<f32>,
    pub jump_out_tunnel_time: Cell<f32>,
    pub jump_in_tunnel_time: Cell<f32>,
    pub jump_in_time: Cell<f32>,
    pub kill_time_before_done: Cell<f32>,
    pub jump_tunnel_effect: Cell<IdString>,
    pub jump_tunnel: Cell<IdString>,
    pub jump_ambient: Cell<Rgb>,
    pub jump_background_color: Cell<Rgb>,
}

impl JumpGateEffectDescriptor {
    pub const MAX_GLOWS: i32 = 5;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            glows: (0..Self::MAX_GLOWS)
                .map(|_| JumpGateGlowDescriptor::new())
                .collect(),
            ..Default::default()
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
