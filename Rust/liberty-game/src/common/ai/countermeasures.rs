use crate::common::ClientId;
use crate::common::EquipStatus;
use crate::common::EquipType;
use crate::common::ObjectResult;
use crate::common::ai::PilotState;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct Countermeasures {
    pub this: Weak<Self>,
    pub pilot: Weak<PilotState>,
    pub cycle_time: Cell<f32>,
    pub active: Cell<bool>,
    pub dropper_count: Cell<i32>,
    pub dropper_ids: RefCell<Vec<u16>>,
}

impl Countermeasures {
    pub const MAX_DROPPERS: i32 = 8;
    pub fn new(pilot: Weak<PilotState>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            pilot,
            cycle_time: Cell::new(0.0),
            active: Cell::new(false),
            dropper_count: Cell::new(0),
            dropper_ids: RefCell::new(vec![0; Self::MAX_DROPPERS as usize]),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn pilot(&self) -> Rc<PilotState> {
        self.pilot.upgrade().expect("The pilot is gone.")
    }
    pub fn initialize(&self) {
        let pilot = self.pilot();
        if !pilot.own_ship.is_player() {
            self.active.set(false);
            self.cycle_time.set(0.0);
            self.dropper_count.set(0);
            let mut ids = self.dropper_ids.borrow().clone();
            let result = pilot.required_ship().find_equipment(
                &mut ids,
                Self::MAX_DROPPERS as u32,
                EquipType::CountermeasureDropper,
            );
            *self.dropper_ids.borrow_mut() = ids;
            if result == ObjectResult::Ok {
                let mut dropper_index = 0usize;
                while dropper_index < Self::MAX_DROPPERS as usize
                    && self.dropper_ids.borrow()[dropper_index] != 0
                {
                    self.dropper_count.set(self.dropper_count.get() + 1);
                    dropper_index += 1;
                }
            }
            self.activate(true);
        }
    }
    pub fn update(&self, delta_time: f32) {
        let pilot = self.pilot();
        if pilot.own_ship.is_player() {
            return;
        }

        let countermeasure = &pilot.personality.countermeasure;
        self.cycle_time.set(self.cycle_time.get() + delta_time);
        if self.cycle_time.get() >= countermeasure.countermeasure_unactive_time.get() {
            self.cycle_time.set(0.0);
        }
        if self.cycle_time.get() < countermeasure.countermeasure_active_time.get() {
            self.activate(true);
        } else if self.cycle_time.get() < countermeasure.countermeasure_unactive_time.get()
            && !pilot.required_ship().is_player()
        {
            self.activate(false);
        }
    }
    pub fn activate(&self, enable: bool) {
        if self.active.get() == enable {
            return;
        }
        let pilot = self.pilot();
        for dropper_index in 0..self.dropper_count.get().max(0) as usize {
            let mut status = EquipStatus::default();
            let id = self.dropper_ids.borrow()[dropper_index];
            if pilot.required_ship().get_equipment_status(&mut status, id) == ObjectResult::Ok
                && status.active != enable
            {
                pilot
                    .required_ship()
                    .toggle_item(id, enable, ClientId::local());
            }
        }
        self.active.set(enable);
    }
}
