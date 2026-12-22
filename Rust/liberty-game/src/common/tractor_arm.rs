use crate::common::BaseWatcher;
use crate::common::Equip;
use crate::common::Loot;
use crate::common::TractorEquip;
use crate::common::TractorFailureCode;
use crate::common::Watcher;
use crate::common::notifications::Notification;
use crate::common::notifications::TractorArmFailedNotification;
use crate::common::notifications::TractorArmHoldingNotification;
use crate::common::notifications::TractoredLootArrivedNotification;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::IInstanceHandler;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct TractorArm {
    pub this: Weak<Self>,
    pub tractor: Weak<TractorEquip>,
    pub mode: Cell<TractorArmArmMode>,
    pub target: Rc<Watcher<Rc<Loot>>>,
    pub reach: Cell<Vector>,
    pub hold_time_left: Cell<f32>,
    pub error_code: Cell<TractorFailureCode>,
}

impl TractorArm {
    pub const ACQUIRE_DELAY: f32 = 1.0;
    pub fn new(owner: Rc<TractorEquip>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            tractor: Rc::downgrade(&owner),
            mode: Cell::new(TractorArmArmMode::Off),
            target: Watcher::new(None),
            reach: Cell::new(Vector::default()),
            hold_time_left: Cell::new(0.0),
            error_code: Cell::new(TractorFailureCode::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn tractor(&self) -> Rc<TractorEquip> {
        self.tractor
            .upgrade()
            .expect("The tractor arm's tractor is gone.")
    }
    pub fn is_on(&self) -> bool {
        self.mode.get() != TractorArmArmMode::Off
    }
    pub fn get_target(&self) -> Option<Rc<Loot>> {
        self.target.get()
    }
    fn required_target(&self) -> Rc<Loot> {
        self.get_target().expect("The tractor arm has no loot.")
    }
    pub fn destruct(&self) {
        self.turn_off();
        BaseWatcher::delete(&*self.target);
    }
    pub fn delete(&self) {
        self.destruct()
    }
    pub fn update(&self, delta: f32) {
        if self.mode.get() == TractorArmArmMode::Off {
            return;
        }
        let tractor = self.tractor();
        let code = tractor.verify_target(self.get_target().as_ref());
        if code != TractorFailureCode::Ok {
            self.error_code.set(code);
            let notification: Rc<dyn Notification> = TractorArmFailedNotification::new(&self.rc());
            tractor.notify(&notification);
            self.turn_off();
            return;
        }
        match self.mode.get() {
            TractorArmArmMode::Reaching => {
                let source = tractor.get_source_position();
                let target_position = self.required_target().get_position();
                let mut step_vector = target_position - (source + self.reach.get());
                let step = delta * tractor.tractor_archetype().reach_speed.get();
                let distance_squared = step_vector.magnitude_squared();
                if distance_squared > step * step {
                    step_vector *= step / (distance_squared as f64).sqrt() as f32;
                    self.reach.set(self.reach.get() + step_vector);
                } else {
                    self.reach.set(target_position - source);
                    let notification: Rc<dyn Notification> =
                        TractorArmHoldingNotification::new(&self.rc());
                    tractor.notify(&notification);
                    self.mode.set(TractorArmArmMode::Holding);
                    self.hold_time_left.set(Self::ACQUIRE_DELAY);
                }
            }
            TractorArmArmMode::Holding => {
                self.hold_time_left.set(self.hold_time_left.get() - delta);
                if self.hold_time_left.get() < 0.0 {
                    let notification: Rc<dyn Notification> =
                        TractoredLootArrivedNotification::new(&self.rc());
                    tractor.notify(&notification);
                }
            }
            _ => {}
        }
    }
    pub fn turn_off(&self) {
        self.target.set_t(None);
        self.mode.set(TractorArmArmMode::Off);
        self.reach.set(Vector::default());
        self.hold_time_left.set(0.0);
        self.error_code.set(TractorFailureCode::Ok);
    }
    pub fn set_target(&self, loot: Option<&Rc<Loot>>) {
        self.target.set_t(loot);
        self.reach.set(Vector::default());
        self.hold_time_left.set(0.0);
        self.mode.set(TractorArmArmMode::Reaching);
        self.error_code.set(TractorFailureCode::Ok);
    }
    pub fn get_tip_position(&self) -> Vector {
        match self.mode.get() {
            TractorArmArmMode::Reaching => self.tractor().get_source_position() + self.reach.get(),
            TractorArmArmMode::Holding => {
                if let Some(loot) = self.get_target() {
                    return loot.get_position();
                }
                self.tractor().get_source_position()
            }
            _ => self.tractor().get_source_position(),
        }
    }
}

#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum TractorArmArmMode {
    #[default]
    Off = 0,
    Reaching = 1,
    Holding = 2,
}
