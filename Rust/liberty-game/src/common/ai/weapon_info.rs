use crate::common::ai::WeaponKind;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct WeaponInfo {
    pub this: Weak<Self>,
    pub id: Cell<u16>,
    pub auto_turret: Cell<bool>,
    pub seeker: Cell<bool>,
    pub ready: Cell<bool>,
    pub kind: Cell<WeaponKind>,
    pub interval: Cell<f32>,
    pub burst: Cell<f32>,
    pub cycle: Cell<f32>,
    pub timer: Cell<f32>,
}

impl WeaponInfo {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            interval: Cell::new(3.0),
            burst: Cell::new(1.5),
            cycle: Cell::new(0.5),
            ..Default::default()
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn update(&self, delta_time: f32) {
        if self.kind.get() != WeaponKind::Gun {
            self.ready.set(true);
            self.timer.set(self.timer.get() + delta_time);
        } else {
            if self.cycle.get() > 0.0 {
                let next = (self.timer.get() + delta_time) % self.cycle.get();
                let last = self.timer.get() % self.cycle.get();
                self.ready.set(next < last);
            } else {
                self.ready.set(true);
            }
            self.timer.set(self.timer.get() + delta_time);
            if self.timer.get() > self.interval.get() {
                self.timer.set(-self.burst.get());
            }
        }
    }
}
