use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct GraphBase;

impl GraphBase {
    pub fn new() -> Self {
        Self
    }
}

pub trait Graph: Any {
    fn graph_base(&self) -> &GraphBase;
    fn graph_rc(&self) -> Rc<dyn Graph>;
    fn get_name(&self) -> String;
    fn set_curve(&self, curve: &Rc<GraphCurveData>);
    fn get_value(&self, input: f32, range: Option<&Rc<GraphRange>>) -> f32;
    fn get_packed(&self, input: f32, range: Option<&Rc<GraphRange>>) -> u32;
    fn add_ref(&self);
    fn release(&self);
}

#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum GraphElementType {
    #[default]
    None = 0,
    Integer = 1,
    Float = 2,
    Color = 3,
}

#[derive(Default)]
pub struct GraphRange {
    pub this: Weak<Self>,
    pub clamp: bool,
    pub low: Cell<f32>,
    pub high: Cell<f32>,
}

impl GraphRange {
    pub fn new(clamp: bool, low: f32, high: f32) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            clamp,
            low: Cell::new(low),
            high: Cell::new(high),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn wrap(&self, input: f32) -> f32 {
        let mut input = input;
        if self.clamp {
            input = if input < self.low.get() {
                self.low.get()
            } else {
                input
            };
            let upper_limit = f64::from(self.high.get()) - 0.001;
            input = (if upper_limit < f64::from(input) {
                upper_limit
            } else {
                f64::from(input)
            }) as f32;
        } else {
            let length = self.high.get() - self.low.get();
            let cycles = f64::from((input - self.low.get()) / length);
            input = ((cycles - cycles.floor()).abs() * f64::from(length)) as f32;
        }
        input
    }
    pub fn normalize(&self, input: f32) -> f32 {
        (input - self.low.get()) / (self.high.get() - self.low.get())
    }
}

#[derive(Clone, Copy, Default)]
pub struct GraphPoint {
    pub input: f32,
    bits: u32,
}

impl GraphPoint {
    pub fn value(&self) -> f32 {
        f32::from_bits(self.bits)
    }
    pub fn set_value(&mut self, value: f32) {
        self.bits = value.to_bits();
    }
    pub fn packed(&self) -> u32 {
        self.bits
    }
    pub fn set_packed(&mut self, value: u32) {
        self.bits = value;
    }
}

#[derive(Default)]
pub struct GraphCurveData {
    pub this: Weak<Self>,
    pub r#type: Cell<GraphElementType>,
    pub count: Cell<u32>,
    pub points: RefCell<Option<Vec<GraphPoint>>>,
}

impl GraphCurveData {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            r#type: Cell::new(Default::default()),
            count: Cell::new(Default::default()),
            points: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn required_points(&self) -> Vec<GraphPoint> {
        self.points
            .borrow()
            .clone()
            .expect("The curve has no points.")
    }
}
