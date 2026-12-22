use crate::common::ObjectId;
use crate::common::WeightedVector;
use crate::content::TradeLaneRings;
use crate::content::TradeLaneTarget;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct TradeLane {
    pub this: Weak<Self>,
    pub rings: Rc<TradeLaneRings>,
    pub start: Cell<Vector>,
    pub end: Cell<Vector>,
    pub orientation: Cell<Transform>,
    pub forward_ships: RefCell<Vec<ObjectId>>,
    pub backward_ships: RefCell<Vec<ObjectId>>,
    pub forward_time: Cell<f32>,
    pub backward_time: Cell<f32>,
    pub attack_chance: Cell<f32>,
    pub attack_time: Cell<f32>,
    pub targets: Rc<WeightedVector<Rc<TradeLaneTarget>>>,
}

impl TradeLane {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            rings: TradeLaneRings::new(),
            start: Cell::new(Vector::default()),
            end: Cell::new(Vector::default()),
            orientation: Cell::new(Transform::identity()),
            forward_ships: RefCell::new(Vec::new()),
            backward_ships: RefCell::new(Vec::new()),
            forward_time: Cell::new(-1.0),
            backward_time: Cell::new(-1.0),
            attack_chance: Cell::new(0.0),
            attack_time: Cell::new(0.0),
            targets: WeightedVector::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn find_ring(&self, ring: ObjectId) -> i32 {
        let rings = self.rings.base.borrow();
        match rings.iter().position(|entry| entry.ring.get() == ring) {
            Some(index) => index as i32,
            None => rings.len() as i32,
        }
    }
}
