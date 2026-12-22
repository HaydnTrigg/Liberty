use crate::flight::SplineValues;
use crate::flight::SplineValuesBase;
use liberty_game::GameRandom;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct GateTunnelSpline {
    pub this: Weak<Self>,
    pub base: SplineValuesBase,
    pub min_value: Cell<f32>,
    pub max_value: Cell<f32>,
}

impl GateTunnelSpline {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: SplineValuesBase::new(),
            min_value: Cell::new(0.0),
            max_value: Cell::new(1.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn draw_value(min: f32, max: f32) -> f32 {
        GameRandom::next_single_minimum_limit(min, max)
    }
    pub fn init(&self, count: i32, min: f32, max: f32, zero_first: i32, zero_last: i32) {
        self.min_value.set(min);
        self.max_value.set(max);
        let mut drawn: Vec<f32> = (0..count).map(|_| Self::draw_value(min, max)).collect();
        for value_index in 0..zero_first {
            drawn[value_index as usize] = 0.0;
        }
        for value_index in count - zero_last..count {
            drawn[value_index as usize] = 0.0;
        }
        self.set(count, &drawn, 1);
    }
    pub fn shift(&self, keep: i32) {
        let mut values = self.base.values.borrow_mut();
        let count = values.len() as i32;
        if keep < 8 || count < 8 {
            return;
        }

        for value_index in 0..keep {
            values[value_index as usize] = values[(count - keep + value_index) as usize];
        }
        for value_index in keep..count {
            values[value_index as usize] =
                Self::draw_value(self.min_value.get(), self.max_value.get());
        }
        SplineValuesBase::build_spans(&values, count - 1, &mut self.base.spans.borrow_mut());
    }
}

impl SplineValues for GateTunnelSpline {
    fn spline_values_base(&self) -> &SplineValuesBase {
        &self.base
    }
    fn spline_values_rc(&self) -> Rc<dyn SplineValues> {
        self.rc()
    }
}
