use crate::flight::SplineSpan;
use liberty_platform::FloatConversion;
use std::any::Any;
use std::cell::RefCell;
use std::rc::Rc;

#[derive(Default)]
pub struct SplineValuesBase {
    pub values: RefCell<Vec<f32>>,
    pub spans: RefCell<Vec<Rc<SplineSpan>>>,
}

impl SplineValuesBase {
    pub fn new() -> Self {
        Self {
            values: RefCell::new(Default::default()),
            spans: RefCell::new(Default::default()),
        }
    }
    pub fn build_spans(values: &[f32], span_count: i32, spans: &mut Vec<Rc<SplineSpan>>) {
        spans.clear();

        let span_count = span_count as usize;
        let mut gamma = vec![0.0f32; span_count + 1];
        let mut delta = vec![0.0f32; span_count + 1];
        let mut derivatives = vec![0.0f32; span_count + 1];

        gamma[0] = 0.5;
        for point_index in 1..span_count {
            gamma[point_index] = 1.0 / (4.0 - gamma[point_index - 1]);
        }
        gamma[span_count] = 1.0 / (2.0 - gamma[span_count - 1]);

        delta[0] = (values[1] - values[0]) * gamma[0] * 3.0;
        for point_index in 1..span_count {
            delta[point_index] = ((values[point_index + 1] - values[point_index - 1]) * 3.0
                - delta[point_index - 1])
                * gamma[point_index];
        }
        delta[span_count] = ((values[span_count] - values[span_count - 1]) * 3.0
            - delta[span_count - 1])
            * gamma[span_count];

        derivatives[span_count] = delta[span_count];
        for point_index in (0..span_count).rev() {
            derivatives[point_index] =
                delta[point_index] - gamma[point_index] * derivatives[point_index + 1];
        }

        for point_index in 0..span_count {
            spans.push(Rc::new_cyclic(|this| SplineSpan {
                this: this.clone(),
                constant: values[point_index],
                linear: derivatives[point_index],
                quadratic: (values[point_index + 1] - values[point_index]) * 3.0
                    - derivatives[point_index] * 2.0
                    - derivatives[point_index + 1],
                cubic: (values[point_index] - values[point_index + 1]) * 2.0
                    + derivatives[point_index]
                    + derivatives[point_index + 1],
            }));
        }
    }
}

pub trait SplineValues: Any {
    fn spline_values_base(&self) -> &SplineValuesBase;
    fn spline_values_rc(&self) -> Rc<dyn SplineValues>;
    fn set(&self, count: i32, source: &[f32], stride: i32) {
        let base = self.spline_values_base();
        let values: Vec<f32> = (0..count)
            .map(|value_index| source[(value_index * stride) as usize])
            .collect();
        SplineValuesBase::build_spans(&values, count - 1, &mut base.spans.borrow_mut());
        *base.values.borrow_mut() = values;
    }
    fn evaluate(&self, fraction: f32) -> f32 {
        let base = self.spline_values_base();
        let spans = base.spans.borrow();
        let count = spans.len();
        if fraction == 1.0 {
            return base.values.borrow()[count];
        }

        let product = f64::from(count as f32 * fraction);
        let whole = product.trunc();
        let span_fraction = (product - whole) as f32;
        spans[FloatConversion::double_to_int(whole) as usize].evaluate(span_fraction)
    }
}
