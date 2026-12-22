use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct SplineSpan {
    pub this: Weak<Self>,
    pub constant: f32,
    pub linear: f32,
    pub quadratic: f32,
    pub cubic: f32,
}

impl SplineSpan {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            constant: Default::default(),
            linear: Default::default(),
            quadratic: Default::default(),
            cubic: Default::default(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn evaluate(&self, fraction: f32) -> f32 {
        ((self.cubic * fraction + self.quadratic) * fraction + self.linear) * fraction
            + self.constant
    }
}
