use std::any::Any;
use std::cell::{Cell, Ref, RefCell};
use std::collections::BTreeMap;

pub trait ParameterCurve: Any {
    fn base(&self) -> &ParameterCurveBase;

    fn evaluate(&self, time: f32) -> f32;

    fn update(&self) {
        self.base().sort_keys();
    }

    fn add_key(&self, time: f32, value: f32, in_tangent: f32, out_tangent: f32) {
        if time < 0.0 || time > 1.0 {
            return;
        }

        let base = self.base();
        let mut id = base.next_id.get();
        if time == 0.0 {
            id = 0;
            set_key(self, id, time, value, in_tangent, out_tangent);
        } else if time == 1.0 {
            id = 1;
            set_key(self, id, time, value, in_tangent, out_tangent);
        } else {
            base.keys.borrow_mut().insert(
                id,
                ParameterCurveKey {
                    time,
                    value,
                    in_tangent,
                    out_tangent,
                    id,
                },
            );
            loop {
                base.next_id.set(base.next_id.get().wrapping_add(1));
                if !matches!(base.next_id.get(), -1..=1) {
                    break;
                }
            }
        }

        self.update();
    }

    fn evaluate_step(&self, step: i32, step_count: i32) -> f32 {
        if step_count == 0 {
            return self.evaluate(0.0);
        }
        self.evaluate((step % step_count) as f32 / step_count as f32)
    }
}

fn set_key<T: ParameterCurve + ?Sized>(
    curve: &T,
    id: i32,
    mut time: f32,
    value: f32,
    in_tangent: f32,
    out_tangent: f32,
) {
    let base = curve.base();
    if !base.keys.borrow().contains_key(&id) {
        return;
    }

    time = match id {
        0 => 0.0,
        1 => 1.0,
        _ => time.clamp(0.0, 1.0),
    };

    if (time == 0.0 && id != 0) || (time == 1.0 && id != 1) {
        return;
    }

    base.keys.borrow_mut().insert(
        id,
        ParameterCurveKey {
            time,
            value,
            in_tangent,
            out_tangent,
            id,
        },
    );
    curve.update();
}

#[derive(Clone, Copy, Debug, PartialEq)]
pub struct ParameterCurveKey {
    pub time: f32,
    pub value: f32,
    pub in_tangent: f32,
    pub out_tangent: f32,
    pub id: i32,
}

pub struct ParameterCurveBase {
    keys: RefCell<BTreeMap<i32, ParameterCurveKey>>,
    sorted_keys: RefCell<Vec<ParameterCurveKey>>,
    next_id: Cell<i32>,
}

impl ParameterCurveBase {
    pub(crate) fn new() -> ParameterCurveBase {
        let base = ParameterCurveBase {
            keys: RefCell::new(BTreeMap::new()),
            sorted_keys: RefCell::new(Vec::new()),
            next_id: Cell::new(2),
        };
        base.keys.borrow_mut().insert(
            0,
            ParameterCurveKey {
                time: 0.0,
                value: 0.0,
                in_tangent: 0.0,
                out_tangent: 0.0,
                id: 0,
            },
        );
        base.keys.borrow_mut().insert(
            1,
            ParameterCurveKey {
                time: 1.0,
                value: 1.0,
                in_tangent: 0.0,
                out_tangent: 0.0,
                id: 1,
            },
        );
        base.sort_keys();
        base
    }

    pub fn keys(&self) -> Ref<'_, BTreeMap<i32, ParameterCurveKey>> {
        self.keys.borrow()
    }

    pub fn sorted_keys(&self) -> Ref<'_, Vec<ParameterCurveKey>> {
        self.sorted_keys.borrow()
    }

    pub(crate) fn sort_keys(&self) {
        let keys = self.keys.borrow();
        let mut sorted_keys = self.sorted_keys.borrow_mut();
        sorted_keys.clear();
        for key in keys.values() {
            let mut hole = sorted_keys.len();
            sorted_keys.push(*key);
            while hole > 0 && key.time < sorted_keys[hole - 1].time {
                sorted_keys[hole] = sorted_keys[hole - 1];
                hole -= 1;
            }
            sorted_keys[hole] = *key;
        }
    }
}
