use std::cell::{Cell, RefCell};

use super::{FxEasing, FxKeys, IFxTimedKey};

#[derive(Clone, Copy)]
struct Key<TValue> {
    time: f32,
    value: TValue,
}

impl<TValue> IFxTimedKey for Key<TValue> {
    fn time(&self) -> f32 {
        self.time
    }
}

pub(crate) struct FxLeafRamp<TValue> {
    keys: RefCell<Vec<Key<TValue>>>,
    inverse_length: Cell<f32>,
    segment: Cell<i32>,
    easing: Cell<FxEasing>,
}

impl<TValue: Copy> FxLeafRamp<TValue> {
    pub fn new() -> FxLeafRamp<TValue> {
        FxLeafRamp {
            keys: RefCell::new(Vec::new()),
            inverse_length: Cell::new(0.0),
            segment: Cell::new(0),
            easing: Cell::new(FxEasing::Smooth),
        }
    }

    pub fn easing(&self) -> FxEasing {
        self.easing.get()
    }

    pub fn set_easing(&self, value: FxEasing) {
        self.easing.set(value);
    }

    pub fn key_count(&self) -> i32 {
        self.keys.borrow().len() as i32
    }

    pub fn clear(&self) {
        self.keys.borrow_mut().clear();
    }

    pub fn key_value(&self, index: i32) -> TValue {
        self.keys.borrow()[index as usize].value
    }

    pub fn add_value(&self, time: f32, value: TValue) {
        FxKeys::insert(&mut self.keys.borrow_mut(), Key { time, value });
        self.reset_segment();
    }

    pub fn find(&self, time: f32) -> (bool, i32, f32, TValue) {
        let keys = self.keys.borrow();
        let last = keys.len() - 1;
        if time <= keys[0].time {
            return (false, 0, 0.0, keys[0].value);
        }
        if time >= keys[last].time {
            return (false, 0, 0.0, keys[last].value);
        }
        let mut segment = self.segment.get();
        if time < keys[segment as usize].time {
            segment -= 1;
            while time < keys[segment as usize].time {
                segment -= 1;
            }
            self.segment.set(segment);
            self.update_length(&keys);
        } else if keys[segment as usize + 1].time < time {
            segment += 1;
            while keys[segment as usize + 1].time < time {
                segment += 1;
            }
            self.segment.set(segment);
            self.update_length(&keys);
        }
        let fraction = (time - keys[segment as usize].time) * self.inverse_length.get();
        (true, segment, fraction, keys[segment as usize].value)
    }

    fn reset_segment(&self) {
        self.segment.set(0);
        self.inverse_length.set(0.0);
        let keys = self.keys.borrow();
        if keys.len() > 1 {
            let length = keys[1].time - keys[0].time;
            if length != 0.0 {
                self.inverse_length.set(1.0 / length);
            }
        }
    }

    fn update_length(&self, keys: &[Key<TValue>]) {
        let segment = self.segment.get() as usize;
        let length = keys[segment + 1].time - keys[segment].time;
        self.inverse_length
            .set(if length != 0.0 { 1.0 / length } else { 0.0 });
    }
}
