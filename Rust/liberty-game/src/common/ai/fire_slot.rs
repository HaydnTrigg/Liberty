use crate::common::ObjectId;
use crate::common::SubObjectIds;

#[derive(Clone, Copy, Default)]
pub struct FireSlot {
    pub in_use: bool,
    pub target: ObjectId,
    pub gun: u16,
    pub time_since_check: f32,
    pub recheck_timer: f32,
    pub check_due: bool,
    pub blocked: bool,
}

impl FireSlot {
    pub const CHECK_INTERVAL: f32 = 1.0;
    pub const LIFETIME: f32 = 10.0;
    pub fn new() -> Self {
        Self {
            in_use: false,
            target: ObjectId::none(),
            gun: SubObjectIds::NONE,
            check_due: true,
            time_since_check: 0.0,
            recheck_timer: 0.0,
            blocked: false,
        }
    }
    pub fn set(&mut self, target: ObjectId, gun: u16) {
        self.check_due = true;
        self.time_since_check = 0.0;
        self.recheck_timer = 0.0;
        self.blocked = false;
        self.in_use = true;
        self.target = target;
        self.gun = gun;
    }
    pub fn update(&mut self, delta_time: f32) {
        if !self.in_use {
            return;
        }
        self.time_since_check += delta_time;
        if !self.check_due {
            self.recheck_timer += delta_time;
            if self.recheck_timer >= Self::CHECK_INTERVAL {
                self.recheck_timer = 0.0;
                self.check_due = true;
            }
        }
        if self.time_since_check > Self::LIFETIME {
            self.in_use = false;
            self.target = ObjectId::none();
            self.gun = SubObjectIds::NONE;
            self.check_due = true;
            self.time_since_check = 0.0;
            self.recheck_timer = 0.0;
            self.blocked = false;
        }
    }
}
