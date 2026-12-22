use crate::common::ai::BehaviorTypes;
use crate::server::StateGraphsGraphType;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct BehaviorStateGraph {
    pub this: Weak<Self>,
    pub id: Cell<i32>,
    pub kind: Cell<StateGraphsGraphType>,
    pub name: RefCell<String>,
    pub weights: RefCell<Vec<Vec<f32>>>,
}

impl BehaviorStateGraph {
    pub fn new() -> Rc<Self> {
        let count = BehaviorTypes::COUNT as usize;
        let graph = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            id: Cell::new(0),
            kind: Cell::new(StateGraphsGraphType::default()),
            name: RefCell::new(String::new()),
            weights: RefCell::new(vec![vec![0.0; count]; count]),
        });
        for row in graph.weights.borrow_mut().iter_mut() {
            row.fill(0.0);
        }
        graph.id.set(-1);
        graph
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
