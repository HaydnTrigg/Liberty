use crate::arrays::Arrays;
use crate::common::BehaviorStateGraph;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static STATE_GRAPH_LIST_LOADED: RefCell<Rc<StateGraphList>> = RefCell::new(StateGraphList::initial_loaded());
}

#[derive(Default)]
pub struct StateGraphList {
    pub this: Weak<Self>,
    pub count: Cell<i32>,
    pub graphs: RefCell<Vec<Rc<BehaviorStateGraph>>>,
}

impl StateGraphList {
    fn initial_loaded() -> Rc<StateGraphList> {
        StateGraphList::new()
    }
    pub fn with_loaded<R>(f: impl FnOnce(&RefCell<Rc<StateGraphList>>) -> R) -> R {
        STATE_GRAPH_LIST_LOADED.with(f)
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            count: Cell::new(0),
            graphs: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn clear(&self) {
        *self.graphs.borrow_mut() = Vec::new();
        self.count.set(0);
    }
    pub fn allocate(&self, count: i32) {
        self.count.set(count);
        *self.graphs.borrow_mut() = Arrays::new_make(count, &mut BehaviorStateGraph::new);
    }
}
