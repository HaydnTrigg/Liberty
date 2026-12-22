use crate::common::Sound;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct CommDucking {
    pub this: Weak<Self>,
    pub target_level: Cell<f32>,
    pub level: Cell<f32>,
    pub fade_time_left: Cell<f32>,
    pub voice_count: Cell<i32>,
}

impl CommDucking {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            target_level: Cell::new(Default::default()),
            level: Cell::new(Default::default()),
            fade_time_left: Cell::new(-1.0),
            voice_count: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn reset(&self) {
        self.target_level.set(0.0);
        self.level.set(0.0);
        self.fade_time_left.set(-1.0);
        self.voice_count.set(0);
    }
    pub fn hold(&self) {
        if self.voice_count.get() == 0 {
            self.target_level.set(Sound::ducking_comm_down_by());
            self.fade_time_left.set(Sound::ducking_comm_down_time());
        }
        self.voice_count.set(self.voice_count.get() + 1);
    }
    pub fn release(&self) {
        self.voice_count.set(self.voice_count.get() - 1);
        if self.voice_count.get() == 0 {
            self.target_level.set(0.0);
            self.fade_time_left.set(Sound::ducking_comm_up_time());
        }
    }
    pub fn fade(&self, delta: f32) -> f32 {
        let mut time_left = self.fade_time_left.get();
        let mut level = self.level.get();
        Sound::fade_step(
            self.level.get(),
            self.target_level.get(),
            delta,
            &mut time_left,
            &mut level,
        );
        self.fade_time_left.set(time_left);
        self.level.set(level);
        level
    }
}
